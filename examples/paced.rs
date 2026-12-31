use contextspool::{Config, Event, Kind, Level, Recorder};
use serde_json::json;
use std::{
    hint::black_box,
    time::{Duration, Instant},
};

fn main() {
    let mut random = [0; 16];
    for run in 0..7 {
        for sdk in [false, true] {
            getrandom::fill(&mut random).unwrap();
            let path =
                std::env::temp_dir().join(format!("cs-paced-{:032x}", u128::from_le_bytes(random)));
            let recorder = if sdk {
                Some(Recorder::open(Config::new(&path, "paced", "1.0")).unwrap())
            } else {
                None
            };
            let start = Instant::now();
            let mut samples = Vec::new();
            for batch in 0..200 {
                let due = start + Duration::from_millis(batch * 10);
                if let Some(wait) = due.checked_duration_since(Instant::now()) {
                    std::thread::sleep(wait);
                }
                for i in 0..10 {
                    let t = (i == 0).then(Instant::now);
                    let e = Event::new(Kind::Breadcrumb, Level::Info, 100 + i, batch as i64);
                    if let Some(r) = &recorder {
                        let _ = black_box(r.emit(black_box(e)));
                    } else {
                        black_box(e);
                    }
                    if let Some(t) = t {
                        samples.push(t.elapsed().as_nanos() as u64);
                    }
                }
            }
            let producer_ns = start.elapsed().as_nanos() as u64;
            samples.sort_unstable();
            let mut flush_ns = 0u64;
            let mut stats = None;
            let mut total_ns = producer_ns;
            if let Some(r) = recorder {
                let t = Instant::now();
                r.flush(Duration::from_secs(30)).unwrap();
                flush_ns = t.elapsed().as_nanos() as u64;
                total_ns = start.elapsed().as_nanos() as u64;
                stats = Some(r.stats());
                r.shutdown(Duration::from_secs(30)).unwrap();
                drop(r);
                std::fs::remove_dir_all(path).unwrap();
            }
            println!(
                "{}",
                json!({"run":run,"warmup":run<2,"mode":if sdk {"sdk"} else {"baseline"},
                "attempts":2000,"producer_ns":producer_ns,"total_ns":total_ns,"flush_ns":flush_ns,
                "sample_p50_ns":samples[99],"sample_p95_ns":samples[189],"stats":stats})
            );
        }
    }
}
