use contextspool::{Backpressure, Config, Durability, Error, Event, Kind, Level, Recorder};
use sha2::{Digest, Sha256};
use std::{path::PathBuf, sync::Arc, time::Duration};

fn unique() -> PathBuf {
    let mut b = [0u8; 16];
    getrandom::fill(&mut b).unwrap();
    std::env::temp_dir().join(format!("contextspool-test-{:032x}", u128::from_le_bytes(b)))
}
fn config(path: PathBuf) -> Config {
    let mut c = Config::new(path, "test-app", "1.0");
    c.segment_bytes = 168 * 8;
    c.segments = 2;
    c.queue_capacity = 64;
    c.durability = Durability::OnDemand;
    c
}
fn event(n: u32) -> Event {
    Event::new(Kind::Event, Level::Info, n, i64::from(n))
}
fn timeout() -> Duration {
    Duration::from_secs(10)
}
fn digest(b: &[u8]) -> String {
    format!("{:x}", Sha256::digest(b))
}

#[test]
fn rotation_recovery_and_immutable_export() {
    let root = unique();
    let export = unique().with_extension("zip");
    let r = Recorder::open(config(root.clone())).unwrap();
    assert!(matches!(
        Recorder::open(config(root.clone())),
        Err(Error::Busy)
    ));
    for n in 1..=40 {
        loop {
            match r.emit(event(n)) {
                Ok(()) => break,
                Err(Error::Dropped) => std::thread::yield_now(),
                other => panic!("{other:?}"),
            }
        }
    }
    r.flush(timeout()).unwrap();
    let s = r.snapshot(timeout()).unwrap();
    assert!(r.stats().overwritten > 0);
    assert_eq!(r.stats().persisted, 40);
    assert_eq!(r.stats().synced, 40);
    let frozen = s.timeline().to_vec();
    assert!(matches!(s.approve("wrong"), Err(Error::ApprovalMismatch)));
    let approved = s.approve(s.digest()).unwrap();
    r.emit(event(999)).unwrap();
    r.flush(timeout()).unwrap();
    assert_eq!(s.timeline(), frozen);
    approved.export(&export).unwrap();
    let bytes = std::fs::read(&export).unwrap();
    assert!(approved.export(&export).is_err());
    assert_eq!(std::fs::read(&export).unwrap(), bytes);
    let mut zip = zip::ZipArchive::new(std::io::Cursor::new(bytes)).unwrap();
    let mut read = |name: &str| {
        use std::io::Read;
        let mut b = Vec::new();
        zip.by_name(name).unwrap().read_to_end(&mut b).unwrap();
        b
    };
    let manifest = read("manifest.json");
    assert_eq!(digest(&manifest), s.digest());
    assert_eq!(read("timeline.txt"), frozen);
    assert_eq!(read("events.jsonl"), s.events());
    assert_eq!(read("statistics.json"), s.statistics());
    let m: serde_json::Value = serde_json::from_slice(&manifest).unwrap();
    for f in m["files"].as_array().unwrap() {
        let b = read(f["name"].as_str().unwrap());
        assert_eq!(digest(&b), f["sha256"].as_str().unwrap());
    }
    r.shutdown(timeout()).unwrap();
    assert!(matches!(r.emit(event(1)), Err(Error::Closed)));
    drop(r);
    let r = Recorder::open(config(root.clone())).unwrap();
    assert!(r.stats().recovered > 0);
    r.shutdown(timeout()).unwrap();
    drop(r);
    std::fs::remove_file(export).unwrap();
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn overload_and_concurrent_shutdown_accounting() {
    let root = unique();
    let mut c = config(root.clone());
    c.queue_capacity = 1;
    c.backpressure = Backpressure::Reject;
    let r = Arc::new(Recorder::open(c).unwrap());
    let mut threads = Vec::new();
    for _ in 0..4 {
        let r = Arc::clone(&r);
        threads.push(std::thread::spawn(move || {
            for _ in 0..5000 {
                match r.emit(event(1)) {
                    Ok(()) | Err(Error::QueueFull) => {}
                    other => panic!("{other:?}"),
                }
            }
        }));
    }
    for t in threads {
        t.join().unwrap();
    }
    r.shutdown(timeout()).unwrap();
    let s = r.stats();
    assert_eq!(s.accepted + s.rejected + s.dropped, 20_000);
    assert_eq!(s.accepted, s.persisted);
    assert_eq!(s.persisted, s.synced);
    assert!(s.rejected > 0);
    drop(r);
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn torn_and_corrupt_records_are_skipped() {
    use std::io::{Seek, SeekFrom, Write};
    let root = unique();
    let r = Recorder::open(config(root.clone())).unwrap();
    for n in 1..=3 {
        r.emit(event(n)).unwrap();
    }
    r.shutdown(timeout()).unwrap();
    drop(r);
    let mut f = std::fs::OpenOptions::new()
        .write(true)
        .open(root.join("segment-00.bin"))
        .unwrap();
    f.seek(SeekFrom::Start(168 + 10)).unwrap();
    f.write_all(&[0xff]).unwrap();
    f.seek(SeekFrom::End(0)).unwrap();
    f.write_all(&[1, 2, 3]).unwrap();
    drop(f);
    let r = Recorder::open(config(root.clone())).unwrap();
    assert_eq!(r.stats().recovered, 2);
    assert_eq!(r.stats().corrupt, 2);
    r.shutdown(timeout()).unwrap();
    drop(r);
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn rejects_invalid_config_layout_and_hardlinks() {
    let root = unique();
    let mut c = config(root.clone());
    c.app_id = "secret@example.com".into();
    assert!(matches!(Recorder::open(c), Err(Error::InvalidConfig)));
    let r = Recorder::open(config(root.clone())).unwrap();
    r.emit(event(1)).unwrap();
    assert!(matches!(r.emit(event(0)), Err(Error::InvalidEvent)));
    r.shutdown(timeout()).unwrap();
    drop(r);
    let mut c = config(root.clone());
    c.segments = 3;
    assert!(matches!(
        Recorder::open(c),
        Err(Error::InvalidData) | Err(Error::InvalidConfig)
    ));
    let link = unique();
    std::fs::hard_link(root.join("segment-00.bin"), &link).unwrap();
    assert!(Recorder::open(config(root.clone())).is_err());
    std::fs::remove_file(link).unwrap();
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn abrupt_process_exit_recovers_flushed_events() {
    let root = unique();
    let status = std::process::Command::new(std::env::current_exe().unwrap())
        .args(["--exact", "crash_child", "--nocapture"])
        .env("CONTEXTSPOOL_TEST_CHILD", &root)
        .status()
        .unwrap();
    assert_eq!(status.code(), Some(73));
    let r = Recorder::open(config(root.clone())).unwrap();
    assert_eq!(r.stats().recovered, 3);
    r.shutdown(timeout()).unwrap();
    drop(r);
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn crash_child() {
    let Some(root) = std::env::var_os("CONTEXTSPOOL_TEST_CHILD") else {
        return;
    };
    let r = Recorder::open(config(root.into())).unwrap();
    for n in 1..=3 {
        r.emit(event(n)).unwrap();
    }
    r.flush(timeout()).unwrap();
    std::process::exit(73);
}

#[test]
fn no_automatic_environment_collection() {
    let root = unique();
    let secret = "SYNTHETIC_CREDENTIAL_8f94e0d2";
    let status = std::process::Command::new(std::env::current_exe().unwrap())
        .args(["--exact", "privacy_child"])
        .env("CONTEXTSPOOL_PRIVACY_ROOT", &root)
        .env("SYNTHETIC_SECRET", secret)
        .status()
        .unwrap();
    assert!(status.success());
    for entry in std::fs::read_dir(&root).unwrap() {
        let bytes = std::fs::read(entry.unwrap().path()).unwrap();
        assert!(!bytes.windows(secret.len()).any(|w| w == secret.as_bytes()));
    }
    std::fs::remove_dir_all(root).unwrap();
}
#[test]
fn privacy_child() {
    let Some(root) = std::env::var_os("CONTEXTSPOOL_PRIVACY_ROOT") else {
        return;
    };
    let r = Recorder::open(config(root.into())).unwrap();
    r.emit(event(1)).unwrap();
    let s = r.snapshot(timeout()).unwrap();
    let secret = std::env::var("SYNTHETIC_SECRET").unwrap();
    assert!(!String::from_utf8_lossy(s.timeline()).contains(&secret));
    assert!(!String::from_utf8_lossy(s.manifest()).contains(&secret));
    r.shutdown(timeout()).unwrap();
}

#[cfg(windows)]
#[test]
fn writer_failure_is_observable() {
    let root = unique();
    let r = Recorder::open(config(root.clone())).unwrap();
    let segment = root.join("segment-00.bin");
    std::fs::write(&segment, []).unwrap();
    let original_permissions = std::fs::metadata(&segment).unwrap().permissions();
    let mut permissions = original_permissions.clone();
    permissions.set_readonly(true);
    std::fs::set_permissions(&segment, permissions).unwrap();
    r.emit(event(1)).unwrap();
    assert!(matches!(r.flush(timeout()), Err(Error::WorkerFailed)));
    assert!(matches!(r.shutdown(timeout()), Err(Error::WorkerFailed)));
    drop(r);
    std::fs::set_permissions(&segment, original_permissions).unwrap();
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn linked_directory_is_rejected_when_supported() {
    let root = unique();
    let link = unique();
    let r = Recorder::open(config(root.clone())).unwrap();
    r.shutdown(timeout()).unwrap();
    drop(r);
    #[cfg(windows)]
    let result = std::os::windows::fs::symlink_dir(&root, &link);
    #[cfg(unix)]
    let result = std::os::unix::fs::symlink(&root, &link);
    match result {
        Ok(()) => {
            assert!(Recorder::open(config(link.clone())).is_err());
            #[cfg(windows)]
            std::fs::remove_dir(&link).unwrap();
            #[cfg(unix)]
            std::fs::remove_file(&link).unwrap();
        }
        Err(e)
            if e.kind() == std::io::ErrorKind::PermissionDenied
                || e.raw_os_error() == Some(1314) =>
        {
            eprintln!("symlink privilege unavailable")
        }
        Err(e) => panic!("{e}"),
    }
    std::fs::remove_dir_all(root).unwrap();
}

#[cfg(windows)]
#[test]
fn rejects_broad_directory_acl() {
    let root = unique();
    let r = Recorder::open(config(root.clone())).unwrap();
    r.shutdown(timeout()).unwrap();
    drop(r);
    let status = std::process::Command::new("icacls")
        .arg(&root)
        .args(["/grant", "*S-1-1-0:(OI)(CI)F"])
        .stdout(std::process::Stdio::null())
        .status()
        .unwrap();
    assert!(status.success());
    assert!(Recorder::open(config(root.clone())).is_err());
    std::fs::remove_dir_all(root).unwrap();
}

#[cfg(windows)]
#[test]
fn junction_and_path_swap_cannot_modify_external_file() {
    let root = unique();
    let link = unique();
    let external = unique();
    let r = Recorder::open(config(root.clone())).unwrap();
    r.emit(event(1)).unwrap();
    r.shutdown(timeout()).unwrap();
    drop(r);
    std::fs::write(&external, b"external sentinel").unwrap();
    let status = std::process::Command::new("powershell")
        .args(["-NoProfile", "-NonInteractive", "-Command",
            "$ErrorActionPreference='Stop'; $null=New-Item -ItemType Junction -Path $env:CS_TEST_LINK -Target $env:CS_TEST_ROOT"])
        .env("CS_TEST_LINK", &link).env("CS_TEST_ROOT", &root)
        .stdout(std::process::Stdio::null()).status().unwrap();
    assert!(status.success());
    assert!(Recorder::open(config(link.clone())).is_err());
    std::fs::remove_dir(&link).unwrap(); // Removes the junction itself.
    let segment = root.join("segment-00.bin");
    let backup = root.join("backup.tmp");
    let target = external.clone();
    let thread = std::thread::spawn(move || {
        for _ in 0..100 {
            if std::fs::rename(&segment, &backup).is_ok() {
                if std::fs::hard_link(&target, &segment).is_ok() {
                    let _ = std::fs::remove_file(&segment);
                }
                std::fs::rename(&backup, &segment).unwrap();
            }
            std::thread::yield_now();
        }
    });
    for _ in 0..100 {
        if let Ok(r) = Recorder::open(config(root.clone())) {
            let _ = r.emit(event(2));
            let _ = r.shutdown(timeout());
        }
    }
    thread.join().unwrap();
    assert_eq!(std::fs::read(&external).unwrap(), b"external sentinel");
    std::fs::remove_file(external).unwrap();
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn producers_overlap_shutdown_and_reconcile() {
    use std::sync::Barrier;
    for policy in [
        Backpressure::DropNewest,
        Backpressure::Reject,
        Backpressure::PreservePriority,
    ] {
        let root = unique();
        let mut c = config(root.clone());
        c.queue_capacity = 8;
        c.backpressure = policy;
        let r = Arc::new(Recorder::open(c).unwrap());
        let barrier = Arc::new(Barrier::new(5));
        let mut threads = Vec::new();
        for _ in 0..4 {
            let (r, barrier) = (Arc::clone(&r), Arc::clone(&barrier));
            threads.push(std::thread::spawn(move || {
                r.emit(event(1)).unwrap();
                let mut attempts = 1u64;
                barrier.wait();
                loop {
                    attempts += 1;
                    match r.emit(event(2)) {
                        Ok(()) | Err(Error::Dropped | Error::QueueFull | Error::Busy) => {}
                        Err(Error::Closed) => break,
                        other => panic!("{other:?}"),
                    }
                }
                attempts
            }));
        }
        barrier.wait();
        r.shutdown(timeout()).unwrap();
        let attempts: u64 = threads.into_iter().map(|t| t.join().unwrap()).sum();
        let s = r.stats();
        assert_eq!(attempts, s.accepted + s.dropped + s.rejected);
        assert_eq!(s.accepted, s.persisted);
        assert_eq!(s.persisted, s.synced);
        assert!(s.rejected >= 4);
        r.shutdown(timeout()).unwrap();
        drop(r);
        std::fs::remove_dir_all(root).unwrap();
    }
}

#[test]
fn concurrent_snapshots_have_barrier_consistent_counters() {
    use std::sync::{
        atomic::{AtomicBool, Ordering},
        Barrier,
    };
    let root = unique();
    let r = Arc::new(Recorder::open(config(root.clone())).unwrap());
    let start = Arc::new(Barrier::new(5));
    let stop = Arc::new(AtomicBool::new(false));
    let mut threads = Vec::new();
    for _ in 0..4 {
        let (r, start, stop) = (Arc::clone(&r), Arc::clone(&start), Arc::clone(&stop));
        threads.push(std::thread::spawn(move || {
            start.wait();
            while !stop.load(Ordering::Acquire) {
                match r.emit(event(1)) {
                    Ok(()) | Err(Error::Dropped | Error::Busy) => {}
                    other => panic!("{other:?}"),
                }
            }
        }));
    }
    start.wait();
    for _ in 0..30 {
        let s = r.snapshot(timeout()).unwrap();
        let stats: serde_json::Value = serde_json::from_slice(s.statistics()).unwrap();
        assert_eq!(stats["accepted"], stats["persisted"]);
        assert_eq!(stats["persisted"], stats["synced"]);
    }
    stop.store(true, Ordering::Release);
    for t in threads {
        t.join().unwrap();
    }
    r.shutdown(timeout()).unwrap();
    drop(r);
    std::fs::remove_dir_all(root).unwrap();
}

#[test]
fn concurrent_flush_and_repeated_shutdown() {
    use std::sync::Barrier;
    let root = unique();
    let r = Arc::new(Recorder::open(config(root.clone())).unwrap());
    r.emit(event(1)).unwrap();
    let start = Arc::new(Barrier::new(5));
    let mut threads = Vec::new();
    for _ in 0..4 {
        let (r, start) = (Arc::clone(&r), Arc::clone(&start));
        threads.push(std::thread::spawn(move || {
            start.wait();
            for _ in 0..20 {
                match r.flush(timeout()) {
                    Ok(()) => {}
                    Err(Error::Closed | Error::Busy) => break,
                    other => panic!("{other:?}"),
                }
            }
        }));
    }
    start.wait();
    r.shutdown(timeout()).unwrap();
    for t in threads {
        t.join().unwrap();
    }
    r.shutdown(timeout()).unwrap();
    assert_eq!(r.stats().accepted, r.stats().synced);
    drop(r);
    std::fs::remove_dir_all(root).unwrap();
}
