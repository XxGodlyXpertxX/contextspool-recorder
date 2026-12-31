use crate::{
    ApprovedSnapshot, Backpressure, BundleInspection, Config, Durability, Error, Event, Kind,
    Level, Recorder, Result, Snapshot, Stats, ABI_VERSION,
};
use std::{
    panic::{catch_unwind, AssertUnwindSafe},
    path::PathBuf,
    ptr,
    time::Duration,
};

#[repr(C)]
#[derive(Clone, Copy)]
pub struct CsSlice {
    data: *const u8,
    len: usize,
}
#[repr(C)]
#[derive(Clone, Copy)]
pub struct CsOptions {
    size: u32,
    abi_version: u32,
    directory: CsSlice,
    app_id: CsSlice,
    app_version: CsSlice,
    queue_capacity: u32,
    segments: u32,
    segment_bytes: u64,
    flush_ms: u32,
    backpressure: u32,
    durability: u32,
}
#[repr(C)]
#[derive(Default)]
pub struct CsStats {
    accepted: u64,
    dropped: u64,
    rejected: u64,
    persisted: u64,
    overwritten: u64,
    recovered: u64,
    corrupt: u64,
    synced: u64,
}
impl From<Stats> for CsStats {
    fn from(s: Stats) -> Self {
        Self {
            accepted: s.accepted,
            dropped: s.dropped,
            rejected: s.rejected,
            persisted: s.persisted,
            overwritten: s.overwritten,
            recovered: s.recovered,
            corrupt: s.corrupt,
            synced: s.synced,
        }
    }
}
fn status(e: Error) -> i32 {
    match e {
        Error::InvalidConfig => 1,
        Error::InvalidEvent => 2,
        Error::Dropped => 3,
        Error::QueueFull => 4,
        Error::Closed => 5,
        Error::WorkerFailed => 6,
        Error::Timeout => 7,
        Error::Busy => 8,
        Error::InvalidData => 9,
        Error::ApprovalMismatch => 10,
        Error::BufferTooSmall => 11,
        Error::Io(_) => 12,
    }
}
fn boundary(f: impl FnOnce() -> Result<()>) -> i32 {
    match catch_unwind(AssertUnwindSafe(f)) {
        Ok(Ok(())) => 0,
        Ok(Err(e)) => status(e),
        Err(_) => 6,
    }
}
unsafe fn text(s: CsSlice, max: usize) -> Result<String> {
    if s.data.is_null() || s.len == 0 || s.len > max {
        return Err(Error::InvalidConfig);
    }
    let bytes = unsafe { std::slice::from_raw_parts(s.data, s.len) };
    let s = std::str::from_utf8(bytes).map_err(|_| Error::InvalidConfig)?;
    if s.contains('\0') {
        return Err(Error::InvalidConfig);
    }
    Ok(s.to_owned())
}
fn timeout(ms: u32) -> Result<Duration> {
    if ms == 0 || ms > 60_000 {
        return Err(Error::InvalidConfig);
    }
    Ok(Duration::from_millis(ms.into()))
}

#[no_mangle]
pub extern "C" fn cs_abi_version() -> u32 {
    ABI_VERSION
}
/// All pointers must be valid for the indicated sizes. See the C header.
#[no_mangle]
pub unsafe extern "C" fn cs_options_init(abi: u32, out: *mut CsOptions, size: usize) -> i32 {
    boundary(|| {
        if abi != ABI_VERSION || out.is_null() || size != std::mem::size_of::<CsOptions>() {
            return Err(Error::InvalidConfig);
        }
        let empty = CsSlice {
            data: ptr::null(),
            len: 0,
        };
        unsafe {
            out.write(CsOptions {
                size: size as u32,
                abi_version: abi,
                directory: empty,
                app_id: empty,
                app_version: empty,
                queue_capacity: 1024,
                segments: 4,
                segment_bytes: 256 * 1024,
                flush_ms: 1000,
                backpressure: 0,
                durability: 1,
            });
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_open(options: *const CsOptions, out: *mut *mut Recorder) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        unsafe {
            out.write(ptr::null_mut());
        }
        if options.is_null() {
            return Err(Error::InvalidConfig);
        }
        // Read the fixed prefix before accessing the complete structure.
        let size = unsafe { (options as *const u32).read() };
        if size as usize != std::mem::size_of::<CsOptions>() {
            return Err(Error::InvalidConfig);
        }
        let o = unsafe { &*options };
        if o.abi_version != ABI_VERSION {
            return Err(Error::InvalidConfig);
        }
        let mut config = Config::new(
            PathBuf::from(unsafe { text(o.directory, 32768)? }),
            unsafe { text(o.app_id, 48)? },
            unsafe { text(o.app_version, 32)? },
        );
        config.queue_capacity = o.queue_capacity as usize;
        config.segments = o.segments as usize;
        config.segment_bytes = o.segment_bytes;
        config.flush_interval = Duration::from_millis(o.flush_ms.into());
        config.backpressure = match o.backpressure {
            0 => Backpressure::DropNewest,
            1 => Backpressure::Reject,
            2 => Backpressure::PreservePriority,
            _ => return Err(Error::InvalidConfig),
        };
        config.durability = match o.durability {
            0 => Durability::OnDemand,
            1 => Durability::Interval,
            _ => return Err(Error::InvalidConfig),
        };
        let recorder = Recorder::open(config)?;
        unsafe {
            out.write(Box::into_raw(Box::new(recorder)));
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_emit(
    handle: *const Recorder,
    kind: u32,
    level: u32,
    code: u32,
    value: i64,
) -> i32 {
    boundary(|| {
        let r = unsafe { handle.as_ref() }.ok_or(Error::InvalidConfig)?;
        let kind = match kind {
            1 => Kind::Event,
            2 => Kind::Breadcrumb,
            _ => return r.invalid_event(),
        };
        let level = match level {
            0 => Level::Trace,
            1 => Level::Info,
            2 => Level::Warn,
            3 => Level::Error,
            4 => Level::Fatal,
            _ => return r.invalid_event(),
        };
        r.emit(Event::new(kind, level, code, value))
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_flush(handle: *const Recorder, timeout_ms: u32) -> i32 {
    boundary(|| {
        unsafe { handle.as_ref() }
            .ok_or(Error::InvalidConfig)?
            .flush(timeout(timeout_ms)?)
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_shutdown(handle: *const Recorder, timeout_ms: u32) -> i32 {
    boundary(|| {
        unsafe { handle.as_ref() }
            .ok_or(Error::InvalidConfig)?
            .shutdown(timeout(timeout_ms)?)
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_stats(handle: *const Recorder, out: *mut CsStats) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        let r = unsafe { handle.as_ref() }.ok_or(Error::InvalidConfig)?;
        unsafe {
            out.write(r.stats().into());
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_snapshot(
    handle: *const Recorder,
    timeout_ms: u32,
    out: *mut *mut Snapshot,
) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        unsafe {
            out.write(ptr::null_mut());
        }
        let s = unsafe { handle.as_ref() }
            .ok_or(Error::InvalidConfig)?
            .snapshot(timeout(timeout_ms)?)?;
        unsafe {
            out.write(Box::into_raw(Box::new(s)));
        }
        Ok(())
    })
}
/// Query the required byte count with a null buffer and zero capacity. No NUL is appended.
#[no_mangle]
pub unsafe extern "C" fn cs_snapshot_read(
    s: *const Snapshot,
    field: u32,
    buffer: *mut u8,
    capacity: usize,
    required: *mut usize,
) -> i32 {
    boundary(|| {
        let s = unsafe { s.as_ref() }.ok_or(Error::InvalidConfig)?;
        if required.is_null() {
            return Err(Error::InvalidConfig);
        }
        let b = match field {
            1 => s.manifest(),
            2 => s.timeline(),
            3 => s.digest().as_bytes(),
            4 => s.events(),
            5 => s.statistics(),
            _ => return Err(Error::InvalidConfig),
        };
        unsafe {
            required.write(b.len());
        }
        if buffer.is_null() && capacity == 0 {
            return Ok(());
        }
        if buffer.is_null() || capacity < b.len() {
            return Err(Error::BufferTooSmall);
        }
        unsafe {
            ptr::copy_nonoverlapping(b.as_ptr(), buffer, b.len());
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_snapshot_approve(
    s: *const Snapshot,
    digest: CsSlice,
    out: *mut *mut ApprovedSnapshot,
) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        unsafe {
            out.write(ptr::null_mut());
        }
        let a = unsafe { s.as_ref() }
            .ok_or(Error::InvalidConfig)?
            .approve(&unsafe { text(digest, 64)? })?;
        unsafe {
            out.write(Box::into_raw(Box::new(a)));
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_snapshot_export(a: *const ApprovedSnapshot, path: CsSlice) -> i32 {
    boundary(|| {
        let a = unsafe { a.as_ref() }.ok_or(Error::InvalidConfig)?;
        a.export(&PathBuf::from(unsafe { text(path, 32768)? }))
    })
}
/// Free calls require exclusive ownership and must not race with any other call.
#[no_mangle]
pub unsafe extern "C" fn cs_close(handle: *mut Recorder) -> i32 {
    boundary(|| {
        if handle.is_null() {
            return Err(Error::InvalidConfig);
        }
        drop(unsafe { Box::from_raw(handle) });
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_snapshot_free(handle: *mut Snapshot) -> i32 {
    boundary(|| {
        if handle.is_null() {
            return Err(Error::InvalidConfig);
        }
        drop(unsafe { Box::from_raw(handle) });
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_approved_free(handle: *mut ApprovedSnapshot) -> i32 {
    boundary(|| {
        if handle.is_null() {
            return Err(Error::InvalidConfig);
        }
        drop(unsafe { Box::from_raw(handle) });
        Ok(())
    })
}

#[no_mangle]
pub unsafe extern "C" fn cs_bundle_open(path: CsSlice, out: *mut *mut BundleInspection) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        unsafe {
            out.write(ptr::null_mut());
        }
        let bundle = BundleInspection::open(&PathBuf::from(unsafe { text(path, 32768)? }))?;
        unsafe {
            out.write(Box::into_raw(Box::new(bundle)));
        }
        Ok(())
    })
}
/// Validate a complete bundle and release its timeline. Only for consumers
/// that reconstruct and verify the canonical timeline from the events.
#[no_mangle]
pub unsafe extern "C" fn cs_bundle_open_compact(
    path: CsSlice,
    out: *mut *mut BundleInspection,
) -> i32 {
    boundary(|| {
        if out.is_null() {
            return Err(Error::InvalidConfig);
        }
        unsafe {
            out.write(ptr::null_mut());
        }
        let bundle = BundleInspection::open_compact(&PathBuf::from(unsafe { text(path, 32768)? }))?;
        unsafe {
            out.write(Box::into_raw(Box::new(bundle)));
        }
        Ok(())
    })
}
/// Read-only fields 1=manifest, 2=timeline, 4=events, 5=statistics.
#[no_mangle]
pub unsafe extern "C" fn cs_bundle_read(
    bundle: *const BundleInspection,
    field: u32,
    buffer: *mut u8,
    capacity: usize,
    required: *mut usize,
) -> i32 {
    boundary(|| {
        let b = unsafe { bundle.as_ref() }.ok_or(Error::InvalidConfig)?;
        if required.is_null() {
            return Err(Error::InvalidConfig);
        }
        let bytes = match field {
            1 => b.manifest(),
            2 if b.has_timeline() => b.timeline(),
            4 => b.events(),
            5 => b.statistics(),
            _ => return Err(Error::InvalidConfig),
        };
        unsafe {
            required.write(bytes.len());
        }
        if buffer.is_null() && capacity == 0 {
            return Ok(());
        }
        if buffer.is_null() || capacity < bytes.len() {
            return Err(Error::BufferTooSmall);
        }
        unsafe {
            ptr::copy_nonoverlapping(bytes.as_ptr(), buffer, bytes.len());
        }
        Ok(())
    })
}
#[no_mangle]
pub unsafe extern "C" fn cs_bundle_free(handle: *mut BundleInspection) -> i32 {
    boundary(|| {
        if handle.is_null() {
            return Err(Error::InvalidConfig);
        }
        drop(unsafe { Box::from_raw(handle) });
        Ok(())
    })
}

/// Copy a bounded slice of a bundle field. The destination must be writable,
/// nonoverlapping with the bundle, and valid for capacity bytes.
#[no_mangle]
pub unsafe extern "C" fn cs_bundle_read_range(
    bundle: *const BundleInspection,
    field: u32,
    offset: usize,
    buffer: *mut u8,
    capacity: usize,
    written: *mut usize,
) -> i32 {
    boundary(|| {
        let b = unsafe { bundle.as_ref() }.ok_or(Error::InvalidConfig)?;
        if written.is_null() || (capacity != 0 && buffer.is_null()) {
            return Err(Error::InvalidConfig);
        }
        let bytes = match field {
            1 => b.manifest(),
            2 if b.has_timeline() => b.timeline(),
            4 => b.events(),
            5 => b.statistics(),
            _ => return Err(Error::InvalidConfig),
        };
        let tail = bytes.get(offset..).ok_or(Error::InvalidConfig)?;
        let n = tail.len().min(capacity);
        unsafe {
            if n != 0 {
                ptr::copy_nonoverlapping(tail.as_ptr(), buffer, n);
            }
            written.write(n);
        }
        Ok(())
    })
}

/// Read a local dictionary in one call. The caller owns a writable buffer and
/// required length pointer, neither of which may overlap the borrowed path.
#[no_mangle]
pub unsafe extern "C" fn cs_dictionary_read(
    path: CsSlice,
    buffer: *mut u8,
    capacity: usize,
    required: *mut usize,
) -> i32 {
    boundary(|| {
        if buffer.is_null() || required.is_null() || capacity < 65536 {
            return Err(Error::InvalidConfig);
        }
        let path = PathBuf::from(unsafe { text(path, 32768)? });
        let bytes = crate::secure::read_dictionary(&path)?;
        unsafe {
            required.write(bytes.len());
            ptr::copy_nonoverlapping(bytes.as_ptr(), buffer, bytes.len());
        }
        Ok(())
    })
}
