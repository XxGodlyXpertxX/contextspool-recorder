use contextspool::{Config, Event, Kind, Level, Recorder};
use std::{path::PathBuf, time::Duration};

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let path = PathBuf::from(
        std::env::args_os()
            .nth(1)
            .ok_or("pass an absolute private directory")?,
    );
    let recorder = Recorder::open(Config::new(path, "example", "1.0"))?;
    recorder.emit(Event::new(Kind::Breadcrumb, Level::Info, 1001, 42))?;
    let snapshot = recorder.snapshot(Duration::from_secs(5))?;
    print!("{}", std::str::from_utf8(snapshot.timeline())?);
    println!("Review digest: {}", snapshot.digest());
    recorder.shutdown(Duration::from_secs(5))?;
    Ok(())
}
