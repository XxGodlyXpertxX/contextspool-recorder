use crate::{
    format::{Record, SIZE},
    secure, Config, Counters, Error, Result,
};
use cap_fs_ext::{FollowSymlinks, OpenOptionsFollowExt};
use cap_std::fs::{Dir, File, OpenOptions};
use std::io::{Read, Seek, SeekFrom, Write};
use std::sync::atomic::Ordering;

pub(crate) struct Store {
    dir: Dir,
    _lock: std::fs::File,
    segments: usize,
    slots: u64,
    current: usize,
    slot: u64,
    ordinal: u64,
    counts: Vec<u64>,
    active: Option<File>,
    #[cfg(test)]
    writes_remaining: Option<u64>,
}
fn name(i: usize) -> String {
    format!("segment-{i:02}.bin")
}
fn options() -> OpenOptions {
    let mut o = OpenOptions::new();
    o.read(true).write(true).follow(FollowSymlinks::No);
    o
}
fn open_file(dir: &Dir, name: &str, create: bool) -> Result<File> {
    let mut o = options();
    o.create(create);
    let file = dir.open_with(name, &o)?;
    secure::check_file(&file)?;
    Ok(file)
}
fn scan(file: &mut File, slots: u64) -> Result<(Vec<(u64, Record)>, u64)> {
    let len = file.metadata()?.len();
    if len > slots * SIZE as u64 {
        return Err(Error::InvalidData);
    }
    file.seek(SeekFrom::Start(0))?;
    let mut records = Vec::new();
    let mut corrupt = 0;
    for slot in 0..len.div_ceil(SIZE as u64) {
        let mut b = [0; SIZE];
        match file.read_exact(&mut b) {
            Ok(()) => match Record::decode(&b) {
                Some(r) => records.push((slot, r)),
                None => corrupt += 1,
            },
            Err(e) if e.kind() == std::io::ErrorKind::UnexpectedEof => corrupt += 1,
            Err(e) => return Err(e.into()),
        }
    }
    Ok((records, corrupt))
}
impl Store {
    pub fn open(config: &Config, counters: &Counters) -> Result<Self> {
        let dir = secure::open_directory(&config.directory)?;
        let lock = open_file(&dir, ".lock", true)?.into_std();
        lock.try_lock().map_err(|_| Error::Busy)?;
        let slots = config.segment_bytes / SIZE as u64;
        let mut layout = [0u8; 16];
        layout[..4].copy_from_slice(b"CSL1");
        layout[4..8].copy_from_slice(&(config.segments as u32).to_le_bytes());
        layout[8..16].copy_from_slice(&slots.to_le_bytes());
        for entry in dir.entries()? {
            let n = entry?.file_name();
            let n = n.to_str().ok_or(Error::InvalidData)?;
            if n != ".lock" && n != "layout.v1" && !(0..config.segments).any(|i| name(i) == n) {
                return Err(Error::InvalidData);
            }
        }
        match dir.open_with("layout.v1", options().create_new(true)) {
            Ok(mut f) => {
                secure::check_file(&f)?;
                f.write_all(&layout)?;
                f.sync_all()?;
            }
            Err(e) if e.kind() == std::io::ErrorKind::AlreadyExists => {
                let mut f = open_file(&dir, "layout.v1", false)?;
                let mut actual = [0; 16];
                if f.metadata()?.len() != 16 {
                    return Err(Error::InvalidData);
                }
                f.read_exact(&mut actual)?;
                if actual != layout {
                    return Err(Error::InvalidConfig);
                }
            }
            Err(e) => return Err(e.into()),
        }
        let mut counts = vec![0; config.segments];
        let mut latest = (0, 0usize, 0u64);
        for (i, count) in counts.iter_mut().enumerate() {
            let mut f = match open_file(&dir, &name(i), false) {
                Ok(f) => f,
                Err(Error::Io(e)) if e.kind() == std::io::ErrorKind::NotFound => continue,
                Err(e) => return Err(e),
            };
            let (records, bad) = scan(&mut f, slots)?;
            counters.corrupt.fetch_add(bad, Ordering::Relaxed);
            *count = records.len() as u64;
            counters.recovered.fetch_add(*count, Ordering::Relaxed);
            for (slot, r) in records {
                if r.ordinal > latest.0 {
                    latest = (r.ordinal, i, slot + 1);
                }
            }
        }
        // Append after the latest valid record. A torn trailing slot is overwritten.
        Ok(Self {
            dir,
            _lock: lock,
            segments: config.segments,
            slots,
            current: latest.1,
            slot: latest.2,
            ordinal: latest.0,
            counts,
            active: None,
            #[cfg(test)]
            writes_remaining: None,
        })
    }
    #[cfg(test)]
    pub fn limit_writes_for_test(&mut self, count: u64) {
        self.writes_remaining = Some(count);
    }
    pub fn next_ordinal(&self) -> Result<u64> {
        self.ordinal.checked_add(1).ok_or(Error::InvalidData)
    }
    pub fn append_batch(&mut self, mut records: &[Record], counters: &Counters) -> Result<()> {
        while !records.is_empty() {
            #[cfg(test)]
            if self.writes_remaining == Some(0) {
                return Err(std::io::Error::from(std::io::ErrorKind::StorageFull).into());
            }
            if self.slot == self.slots {
                self.active = None;
                self.current = (self.current + 1) % self.segments;
                let f = open_file(&self.dir, &name(self.current), true)?;
                f.set_len(0)?;
                counters
                    .overwritten
                    .fetch_add(self.counts[self.current], Ordering::Relaxed);
                self.counts[self.current] = 0;
                self.slot = 0;
            }
            if self.active.is_none() {
                self.active = Some(open_file(&self.dir, &name(self.current), true)?);
            }
            let count = records.len().min((self.slots - self.slot) as usize);
            #[cfg(test)]
            let count = self
                .writes_remaining
                .map_or(count, |n| count.min(n as usize));
            let mut bytes = Vec::with_capacity(count * SIZE);
            for r in &records[..count] {
                bytes.extend_from_slice(&r.encode());
            }
            let f = self.active.as_mut().ok_or(Error::InvalidData)?;
            f.seek(SeekFrom::Start(self.slot * SIZE as u64))?;
            f.write_all(&bytes)?;
            self.slot += count as u64;
            self.ordinal = records[count - 1].ordinal;
            self.counts[self.current] += count as u64;
            counters
                .persisted
                .fetch_add(count as u64, Ordering::Relaxed);
            #[cfg(test)]
            if let Some(remaining) = &mut self.writes_remaining {
                *remaining -= count as u64;
            }
            records = &records[count..];
        }
        Ok(())
    }
    pub fn sync(&self) -> Result<()> {
        for i in 0..self.segments {
            match open_file(&self.dir, &name(i), false) {
                Ok(f) => f.sync_data()?,
                Err(Error::Io(e)) if e.kind() == std::io::ErrorKind::NotFound => {}
                Err(e) => return Err(e),
            }
        }
        Ok(())
    }
    pub fn records(&self) -> Result<Vec<Record>> {
        let mut all = Vec::new();
        for i in 0..self.segments {
            let mut f = match open_file(&self.dir, &name(i), false) {
                Ok(f) => f,
                Err(Error::Io(e)) if e.kind() == std::io::ErrorKind::NotFound => continue,
                Err(e) => return Err(e),
            };
            all.extend(scan(&mut f, self.slots)?.0.into_iter().map(|(_, r)| r));
        }
        all.sort_unstable_by_key(|r| r.ordinal);
        Ok(all)
    }
}
