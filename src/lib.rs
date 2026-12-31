//! Offline-first application flight recorder.
mod ffi;
mod format;
mod inspect;
mod secure;
mod snapshot;
mod storage;

use format::Record;
pub use inspect::BundleInspection;
pub use snapshot::{ApprovedSnapshot, Snapshot};
use std::path::PathBuf;
use std::sync::{
    atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering},
    mpsc, Arc, Mutex, RwLock,
};
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

/// Version of the C ABI implemented by this library.
pub const ABI_VERSION: u32 = 1;

#[derive(Debug)]
pub enum Error {
    InvalidConfig,
    InvalidEvent,
    QueueFull,
    Dropped,
    Closed,
    WorkerFailed,
    Timeout,
    Busy,
    InvalidData,
    ApprovalMismatch,
    BufferTooSmall,
    Io(std::io::Error),
}
impl From<std::io::Error> for Error {
    fn from(e: std::io::Error) -> Self {
        Self::Io(e)
    }
}
impl std::fmt::Display for Error {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Io(e) => write!(f, "storage error: {e}"),
            other => write!(f, "{other:?}"),
        }
    }
}
impl std::error::Error for Error {}
pub type Result<T> = std::result::Result<T, Error>;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Backpressure {
    DropNewest,
    Reject,
    PreservePriority,
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Durability {
    OnDemand,
    Interval,
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum Kind {
    Event = 1,
    Breadcrumb = 2,
}
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
#[repr(u8)]
pub enum Level {
    Trace = 0,
    Info = 1,
    Warn = 2,
    Error = 3,
    Fatal = 4,
}
#[derive(Clone, Copy, Debug)]
pub struct Event {
    pub kind: Kind,
    pub level: Level,
    pub code: u32,
    pub value: i64,
}
impl Event {
    pub fn new(kind: Kind, level: Level, code: u32, value: i64) -> Self {
        Self {
            kind,
            level,
            code,
            value,
        }
    }
}

#[derive(Clone, Debug)]
pub struct Config {
    pub directory: PathBuf,
    pub app_id: String,
    pub app_version: String,
    pub queue_capacity: usize,
    pub segment_bytes: u64,
    pub segments: usize,
    pub flush_interval: Duration,
    pub backpressure: Backpressure,
    pub durability: Durability,
}
impl Config {
    pub fn new(
        directory: impl Into<PathBuf>,
        app_id: impl Into<String>,
        app_version: impl Into<String>,
    ) -> Self {
        Self {
            directory: directory.into(),
            app_id: app_id.into(),
            app_version: app_version.into(),
            queue_capacity: 1024,
            segment_bytes: 256 * 1024,
            segments: 4,
            flush_interval: Duration::from_secs(1),
            backpressure: Backpressure::DropNewest,
            durability: Durability::Interval,
        }
    }
    fn validate(&self) -> Result<()> {
        if !format::valid_label(&self.app_id, 48)
            || !format::valid_label(&self.app_version, 32)
            || !self.directory.is_absolute()
            || !(1..=65536).contains(&self.queue_capacity)
            || !(2..=16).contains(&self.segments)
            || self.segment_bytes < (format::SIZE * 8) as u64
            || self.segment_bytes > 4 * 1024 * 1024
            || self.segment_bytes.saturating_mul(self.segments as u64) > 32 * 1024 * 1024
            || self.flush_interval < Duration::from_millis(10)
            || self.flush_interval > Duration::from_secs(60)
        {
            return Err(Error::InvalidConfig);
        }
        Ok(())
    }
}

#[derive(Clone, Copy, Debug, Default, serde::Serialize)]
pub struct Stats {
    pub accepted: u64,
    pub dropped: u64,
    pub rejected: u64,
    pub persisted: u64,
    pub overwritten: u64,
    pub recovered: u64,
    pub corrupt: u64,
    pub synced: u64,
}
#[derive(Default)]
struct Counters {
    accepted: AtomicU64,
    dropped: AtomicU64,
    rejected: AtomicU64,
    persisted: AtomicU64,
    overwritten: AtomicU64,
    recovered: AtomicU64,
    corrupt: AtomicU64,
    synced: AtomicU64,
}
impl Counters {
    fn read(&self) -> Stats {
        let get = |a: &AtomicU64| a.load(Ordering::Relaxed);
        Stats {
            accepted: get(&self.accepted),
            dropped: get(&self.dropped),
            rejected: get(&self.rejected),
            persisted: get(&self.persisted),
            overwritten: get(&self.overwritten),
            recovered: get(&self.recovered),
            corrupt: get(&self.corrupt),
            synced: get(&self.synced),
        }
    }
}
enum Message {
    Event(Event, u64),
    Flush(mpsc::Sender<Result<()>>),
    Snapshot(mpsc::Sender<Result<Snapshot>>, Stats),
    WakeShutdown,
    #[cfg(test)]
    Pause(mpsc::Sender<()>, mpsc::Receiver<()>),
}
struct Shared {
    stopping: AtomicBool,
    failed: AtomicBool,
    pending: AtomicUsize,
    snapshot_waiters: AtomicUsize,
    counters: Counters,
}
struct AdmissionPause<'a>(&'a AtomicUsize);
impl Drop for AdmissionPause<'_> {
    fn drop(&mut self) {
        self.0.fetch_sub(1, Ordering::Release);
    }
}
fn reserve(pending: &AtomicUsize, capacity: usize, level: Level) -> bool {
    let reserved = if capacity > 1 {
        (capacity / 8).max(1)
    } else {
        0
    };
    let limit = if level >= Level::Warn {
        capacity
    } else {
        capacity - reserved
    };
    let mut n = pending.load(Ordering::Relaxed);
    for _ in 0..4 {
        if n >= limit {
            return false;
        }
        match pending.compare_exchange_weak(n, n + 1, Ordering::AcqRel, Ordering::Relaxed) {
            Ok(_) => return true,
            Err(actual) => n = actual,
        }
    }
    false
}

/// Thread-safe producer and control handle. Control calls may wait up to their timeout.
pub struct Recorder {
    tx: mpsc::SyncSender<Message>,
    shared: Arc<Shared>,
    gate: RwLock<()>,
    start: Instant,
    policy: Backpressure,
    capacity: usize,
    done: Mutex<mpsc::Receiver<()>>,
    worker: Mutex<Option<std::thread::JoinHandle<()>>>,
}
impl Recorder {
    pub fn open(config: Config) -> Result<Self> {
        config.validate()?;
        let mut session = [0u8; 16];
        getrandom::fill(&mut session).map_err(|_| Error::InvalidConfig)?;
        let start = Instant::now();
        let unix_ms = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .map_err(|_| Error::InvalidConfig)?
            .as_millis()
            .min(u64::MAX as u128) as u64;
        let shared = Arc::new(Shared {
            stopping: AtomicBool::new(false),
            failed: AtomicBool::new(false),
            pending: AtomicUsize::new(0),
            snapshot_waiters: AtomicUsize::new(0),
            counters: Counters::default(),
        });
        let store = storage::Store::open(&config, &shared.counters)?;
        let (tx, rx) = mpsc::sync_channel(config.queue_capacity);
        let (done_tx, done_rx) = mpsc::channel();
        let state = Arc::clone(&shared);
        let policy = config.backpressure;
        let capacity = config.queue_capacity;
        let worker = std::thread::Builder::new()
            .name("contextspool-writer".into())
            .spawn(move || {
                let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
                    run_worker(store, rx, &state, &config, session, unix_ms)
                }));
                if !matches!(result, Ok(Ok(()))) {
                    state.failed.store(true, Ordering::Release);
                }
                let _ = done_tx.send(());
            })?;
        Ok(Self {
            tx,
            shared,
            gate: RwLock::new(()),
            start,
            policy,
            capacity,
            done: Mutex::new(done_rx),
            worker: Mutex::new(Some(worker)),
        })
    }

    /// Never waits for disk or queue space. Accepted events may be lost before a successful flush.
    pub fn emit(&self, event: Event) -> Result<()> {
        let reject = |err| {
            self.shared
                .counters
                .rejected
                .fetch_add(1, Ordering::Relaxed);
            Err(err)
        };
        if event.code == 0 {
            return reject(Error::InvalidEvent);
        }
        if self.shared.snapshot_waiters.load(Ordering::Acquire) != 0 {
            return reject(Error::Busy);
        }
        let _gate = match self.gate.try_read() {
            Ok(g) => g,
            Err(_) => return reject(Error::Busy),
        };
        if self.shared.snapshot_waiters.load(Ordering::Acquire) != 0 {
            return reject(Error::Busy);
        }
        if self.shared.failed.load(Ordering::Acquire) {
            return reject(Error::WorkerFailed);
        }
        if self.shared.stopping.load(Ordering::Acquire) {
            return reject(Error::Closed);
        }
        let ns = self.start.elapsed().as_nanos().min(u64::MAX as u128) as u64;
        let priority = self.policy == Backpressure::PreservePriority;
        if priority && !reserve(&self.shared.pending, self.capacity, event.level) {
            self.shared.counters.dropped.fetch_add(1, Ordering::Relaxed);
            return Err(Error::Dropped);
        }
        let result = self.tx.try_send(Message::Event(event, ns));
        if priority && result.is_err() {
            self.shared.pending.fetch_sub(1, Ordering::Release);
        }
        match result {
            Ok(()) => {
                self.shared
                    .counters
                    .accepted
                    .fetch_add(1, Ordering::Relaxed);
                Ok(())
            }
            Err(mpsc::TrySendError::Full(_)) if self.policy != Backpressure::Reject => {
                self.shared.counters.dropped.fetch_add(1, Ordering::Relaxed);
                Err(Error::Dropped)
            }
            Err(mpsc::TrySendError::Full(_)) => reject(Error::QueueFull),
            Err(mpsc::TrySendError::Disconnected(_)) => reject(Error::WorkerFailed),
        }
    }

    pub(crate) fn invalid_event(&self) -> Result<()> {
        self.shared
            .counters
            .rejected
            .fetch_add(1, Ordering::Relaxed);
        Err(Error::InvalidEvent)
    }

    fn control<T>(
        &self,
        make: impl FnOnce(mpsc::Sender<Result<T>>) -> Message,
        timeout: Duration,
    ) -> Result<T> {
        let deadline = Instant::now()
            .checked_add(timeout)
            .ok_or(Error::InvalidConfig)?;
        let (tx, rx) = mpsc::channel();
        let mut msg = make(tx);
        loop {
            let gate = self.gate.read().map_err(|_| Error::WorkerFailed)?;
            if self.shared.failed.load(Ordering::Acquire) {
                return Err(Error::WorkerFailed);
            }
            if self.shared.stopping.load(Ordering::Acquire) {
                return Err(Error::Closed);
            }
            match self.tx.try_send(msg) {
                Ok(()) => break,
                Err(mpsc::TrySendError::Full(m)) => {
                    if Instant::now() >= deadline {
                        return Err(Error::Timeout);
                    }
                    msg = m;
                    drop(gate);
                    std::thread::sleep(Duration::from_millis(1));
                }
                Err(mpsc::TrySendError::Disconnected(_)) => return Err(Error::WorkerFailed),
            }
        }
        rx.recv_timeout(deadline.saturating_duration_since(Instant::now()))
            .map_err(|e| match e {
                mpsc::RecvTimeoutError::Timeout => Error::Timeout,
                _ => Error::WorkerFailed,
            })?
    }
    /// Waits for earlier accepted events and requests an OS durability sync.
    pub fn flush(&self, timeout: Duration) -> Result<()> {
        self.control(Message::Flush, timeout)
    }
    /// Flushes earlier events and freezes a local review snapshot.
    pub fn snapshot(&self, timeout: Duration) -> Result<Snapshot> {
        let deadline = Instant::now()
            .checked_add(timeout)
            .ok_or(Error::InvalidConfig)?;
        let (tx, rx) = mpsc::channel();
        self.shared.snapshot_waiters.fetch_add(1, Ordering::AcqRel);
        let pause = AdmissionPause(&self.shared.snapshot_waiters);
        loop {
            // Exclude admissions while capturing the queue barrier and its counters.
            if let Ok(gate) = self.gate.try_write() {
                if self.shared.failed.load(Ordering::Acquire) {
                    return Err(Error::WorkerFailed);
                }
                if self.shared.stopping.load(Ordering::Acquire) {
                    return Err(Error::Closed);
                }
                let stats = self.shared.counters.read();
                match self.tx.try_send(Message::Snapshot(tx.clone(), stats)) {
                    Ok(()) => break,
                    Err(mpsc::TrySendError::Disconnected(_)) => return Err(Error::WorkerFailed),
                    Err(mpsc::TrySendError::Full(_)) => {}
                }
                drop(gate);
            }
            if Instant::now() >= deadline {
                return Err(Error::Timeout);
            }
            std::thread::sleep(Duration::from_millis(1));
        }
        drop(pause);
        rx.recv_timeout(deadline.saturating_duration_since(Instant::now()))
            .map_err(|e| match e {
                mpsc::RecvTimeoutError::Timeout => Error::Timeout,
                _ => Error::WorkerFailed,
            })?
    }
    pub fn stats(&self) -> Stats {
        self.shared.counters.read()
    }
    /// Stops admission, drains accepted events and syncs. A timeout does not cancel the worker.
    pub fn shutdown(&self, timeout: Duration) -> Result<()> {
        {
            let _gate = self.gate.write().map_err(|_| Error::WorkerFailed)?;
            self.shared.stopping.store(true, Ordering::Release);
            // Wake an idle worker. A full queue already guarantees it can make progress.
            let _ = self.tx.try_send(Message::WakeShutdown);
        }
        let rx = self.done.try_lock().map_err(|_| Error::Busy)?;
        match rx.recv_timeout(timeout) {
            Ok(()) | Err(mpsc::RecvTimeoutError::Disconnected) => {}
            Err(mpsc::RecvTimeoutError::Timeout) => return Err(Error::Timeout),
        }
        if let Some(t) = self.worker.lock().map_err(|_| Error::WorkerFailed)?.take() {
            t.join().map_err(|_| Error::WorkerFailed)?;
        }
        if self.shared.failed.load(Ordering::Acquire) {
            Err(Error::WorkerFailed)
        } else {
            Ok(())
        }
    }
}
impl Drop for Recorder {
    fn drop(&mut self) {
        let _ = self.shutdown(Duration::from_secs(1));
    }
}

fn run_worker(
    mut store: storage::Store,
    rx: mpsc::Receiver<Message>,
    state: &Shared,
    config: &Config,
    session: [u8; 16],
    unix_ms: u64,
) -> Result<()> {
    let mut sequence = 0u64;
    let mut last_ns = 0u64;
    let mut last_sync_count = 0u64;
    let mut next_sync = Instant::now() + config.flush_interval;
    let mut deferred = None;
    let sync = |store: &mut storage::Store, last: &mut u64| -> Result<()> {
        store.sync()?;
        *last = state.counters.persisted.load(Ordering::Relaxed);
        state.counters.synced.store(*last, Ordering::Relaxed);
        Ok(())
    };
    loop {
        if Instant::now() >= next_sync {
            if config.durability == Durability::Interval
                && last_sync_count != state.counters.persisted.load(Ordering::Relaxed)
            {
                sync(&mut store, &mut last_sync_count)?;
            }
            next_sync = Instant::now() + config.flush_interval;
        }
        let message = match deferred.take() {
            Some(m) => Ok(m),
            None if state.stopping.load(Ordering::Acquire) => match rx.try_recv() {
                Ok(m) => Ok(m),
                Err(_) => break,
            },
            None if config.durability == Durability::OnDemand => {
                rx.recv().map_err(|_| mpsc::RecvTimeoutError::Disconnected)
            }
            None => rx.recv_timeout(next_sync.saturating_duration_since(Instant::now())),
        };
        match message {
            Ok(Message::Event(event, ns)) => {
                let mut batch = Vec::with_capacity(64);
                let first_ordinal = store.next_ordinal()?;
                let mut add = |event, ns| -> Result<()> {
                    if config.backpressure == Backpressure::PreservePriority {
                        state.pending.fetch_sub(1, Ordering::Release);
                    }
                    sequence = sequence.checked_add(1).ok_or(Error::InvalidData)?;
                    last_ns = last_ns.max(ns);
                    let ordinal = first_ordinal
                        .checked_add(batch.len() as u64)
                        .ok_or(Error::InvalidData)?;
                    batch.push(Record {
                        session,
                        sequence,
                        ordinal,
                        mono_ns: last_ns,
                        unix_ms: unix_ms.saturating_add(last_ns / 1_000_000),
                        event,
                        app_id: config.app_id.clone(),
                        app_version: config.app_version.clone(),
                    });
                    Ok(())
                };
                add(event, ns)?;
                for _ in 1..64 {
                    match rx.try_recv() {
                        Ok(Message::Event(event, ns)) => add(event, ns)?,
                        Ok(control) => {
                            deferred = Some(control);
                            break;
                        }
                        Err(_) => break,
                    }
                }
                store.append_batch(&batch, &state.counters)?;
            }
            Ok(Message::Flush(reply)) => {
                let result = sync(&mut store, &mut last_sync_count);
                let failed = result.is_err();
                let _ = reply.send(result);
                if failed {
                    return Err(Error::WorkerFailed);
                }
            }
            Ok(Message::Snapshot(reply, admission)) => {
                if let Err(e) = sync(&mut store, &mut last_sync_count) {
                    let _ = reply.send(Err(e));
                    return Err(Error::WorkerFailed);
                }
                let result = store.records().and_then(|records| {
                    let mut stats = state.counters.read();
                    stats.accepted = admission.accepted;
                    stats.dropped = admission.dropped;
                    stats.rejected = admission.rejected;
                    Snapshot::build(records, stats, config.directory.clone())
                });
                let _ = reply.send(result);
            }
            Ok(Message::WakeShutdown) => {}
            #[cfg(test)]
            Ok(Message::Pause(ready, resume)) => {
                let _ = ready.send(());
                let _ = resume.recv();
            }
            Err(mpsc::RecvTimeoutError::Timeout) if !state.stopping.load(Ordering::Acquire) => {}
            Err(_) => break,
        }
    }
    sync(&mut store, &mut last_sync_count)
}

#[cfg(test)]
mod failure_tests {
    use super::*;
    #[test]
    fn shutdown_wakes_idle_workers_with_long_flush_intervals() {
        for durability in [Durability::OnDemand, Durability::Interval] {
            let mut random = [0; 16];
            getrandom::fill(&mut random).unwrap();
            let path = std::env::temp_dir().join(format!("cs-wake-test-{}", format::hex(&random)));
            let mut config = Config::new(&path, "test", "1.0");
            config.durability = durability;
            config.flush_interval = Duration::from_secs(60);
            let recorder = Recorder::open(config).unwrap();
            recorder.shutdown(Duration::from_secs(3)).unwrap();
            assert!(matches!(
                recorder.emit(Event::new(Kind::Event, Level::Info, 1, 0)),
                Err(Error::Closed)
            ));
            drop(recorder);
            std::fs::remove_dir_all(path).unwrap();
        }
    }
    #[test]
    fn timeout_does_not_cancel_shutdown_or_queued_flush() {
        let mut random = [0; 16];
        getrandom::fill(&mut random).unwrap();
        let path = std::env::temp_dir().join(format!("cs-pause-test-{}", format::hex(&random)));
        let r = Recorder::open(Config::new(&path, "test", "1.0")).unwrap();
        let (ready_tx, ready_rx) = mpsc::channel();
        let (resume_tx, resume_rx) = mpsc::channel();
        assert!(r.tx.send(Message::Pause(ready_tx, resume_rx)).is_ok());
        ready_rx.recv_timeout(Duration::from_secs(5)).unwrap();
        assert!(matches!(
            r.flush(Duration::from_millis(5)),
            Err(Error::Timeout)
        ));
        assert!(matches!(
            r.shutdown(Duration::from_millis(5)),
            Err(Error::Timeout)
        ));
        resume_tx.send(()).unwrap();
        r.shutdown(Duration::from_secs(5)).unwrap();
        r.shutdown(Duration::from_secs(5)).unwrap();
        drop(r);
        std::fs::remove_dir_all(path).unwrap();
    }
    #[test]
    fn priority_reserves_slots_for_warnings() {
        let pending = AtomicUsize::new(0);
        for _ in 0..7 {
            assert!(reserve(&pending, 8, Level::Info));
        }
        assert!(!reserve(&pending, 8, Level::Info));
        assert!(reserve(&pending, 8, Level::Warn));
        assert!(!reserve(&pending, 8, Level::Fatal));
    }
    #[test]
    fn simulated_storage_exhaustion_stops_writer_and_preserves_valid_prefix() {
        let mut random = [0; 16];
        getrandom::fill(&mut random).unwrap();
        let path = std::env::temp_dir().join(format!("cs-full-test-{}", format::hex(&random)));
        let config = Config::new(&path, "test", "1.0");
        let state = Shared {
            stopping: AtomicBool::new(false),
            failed: AtomicBool::new(false),
            pending: AtomicUsize::new(0),
            snapshot_waiters: AtomicUsize::new(0),
            counters: Counters::default(),
        };
        let mut store = storage::Store::open(&config, &state.counters).unwrap();
        store.limit_writes_for_test(1);
        let (tx, rx) = mpsc::sync_channel(4);
        for _ in 0..2 {
            assert!(tx
                .send(Message::Event(
                    Event::new(Kind::Event, Level::Info, 1, 0),
                    0
                ))
                .is_ok());
        }
        let result = run_worker(store, rx, &state, &config, random, 1);
        assert!(matches!(result, Err(Error::Io(e)) if e.kind() == std::io::ErrorKind::StorageFull));
        assert_eq!(state.counters.read().persisted, 1);
        let r = Recorder::open(config).unwrap();
        assert_eq!(r.stats().recovered, 1);
        r.shutdown(Duration::from_secs(5)).unwrap();
        drop(r);
        std::fs::remove_dir_all(path).unwrap();
    }
}
