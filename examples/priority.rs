use contextspool::{Backpressure, Config, Error, Event, Kind, Level, Recorder};
use serde_json::json;
use std::time::{Duration, Instant};

fn main() {
    for run in 0..9 {
        for policy in if run % 2 == 0 {
            [Backpressure::DropNewest, Backpressure::PreservePriority]
        } else {
            [Backpressure::PreservePriority, Backpressure::DropNewest]
        } {
            let mut random = [0; 16];
            getrandom::fill(&mut random).unwrap();
            let root = std::env::temp_dir()
                .join(format!("cs-priority-{:032x}", u128::from_le_bytes(random)));
            let mut config = Config::new(&root, "priority-benchmark", "1");
            config.queue_capacity = 256;
            config.segment_bytes = 168 * 256;
            config.backpressure = policy;
            let r = Recorder::open(config).unwrap();
            let mut accepted = [0u64; 2];
            let mut dropped = [0u64; 2];
            let start = Instant::now();
            for i in 0..100_000 {
                let index = usize::from(i % 10 == 0);
                let level = if index == 1 { Level::Warn } else { Level::Info };
                match r.emit(Event::new(Kind::Event, level, 1, i)) {
                    Ok(()) => accepted[index] += 1,
                    Err(Error::Dropped) => dropped[index] += 1,
                    other => panic!("unexpected {other:?}"),
                }
            }
            let producer_ns = start.elapsed().as_nanos();
            let start = Instant::now();
            r.flush(Duration::from_secs(60)).unwrap();
            let flush_ns = start.elapsed().as_nanos();
            r.shutdown(Duration::from_secs(60)).unwrap();
            let stats = r.stats();
            assert_eq!(stats.accepted, accepted.iter().sum::<u64>());
            assert_eq!(stats.dropped, dropped.iter().sum::<u64>());
            assert_eq!(stats.accepted, stats.persisted);
            println!(
                "{}",
                json!({"run":run,"warmup":run<2,"policy":format!("{policy:?}"),
                "accepted_info_warn":accepted,"dropped_info_warn":dropped,
                "producer_ns":producer_ns as u64,"flush_ns":flush_ns as u64,"stats":stats})
            );
            drop(r);
            std::fs::remove_dir_all(root).unwrap();
        }
    }
}
