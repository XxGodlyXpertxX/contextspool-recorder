use crate::{
    format::{hex, Record},
    secure, Error, Result, Stats,
};
use cap_fs_ext::{FollowSymlinks, OpenOptionsFollowExt};
use cap_std::fs::OpenOptions;
use serde::Serialize;
use sha2::{Digest, Sha256};
use std::{
    io::Write,
    path::{Path, PathBuf},
    sync::Arc,
};

#[derive(Serialize)]
struct View {
    session: String,
    sequence: u64,
    ordinal: u64,
    monotonic_ns: u64,
    unix_ms: u64,
    app_id: String,
    app_version: String,
    kind: String,
    level: String,
    code: u32,
    value: i64,
}
impl From<&Record> for View {
    fn from(r: &Record) -> Self {
        Self {
            session: hex(&r.session),
            sequence: r.sequence,
            ordinal: r.ordinal,
            monotonic_ns: r.mono_ns,
            unix_ms: r.unix_ms,
            app_id: r.app_id.clone(),
            app_version: r.app_version.clone(),
            kind: format!("{:?}", r.event.kind),
            level: format!("{:?}", r.event.level),
            code: r.event.code,
            value: r.event.value,
        }
    }
}
fn hash(bytes: &[u8]) -> String {
    hex(&Sha256::digest(bytes))
}
#[derive(Serialize)]
struct Entry<'a> {
    name: &'a str,
    bytes: usize,
    sha256: String,
}
#[derive(Serialize)]
struct Manifest<'a> {
    schema: &'static str,
    files: Vec<Entry<'a>>,
    included: [&'static str; 3],
    excluded: [&'static str; 3],
}
struct Data {
    files: Vec<(&'static str, Vec<u8>)>,
    manifest: Vec<u8>,
    digest: String,
    root: PathBuf,
}
/// An immutable, locally reviewable snapshot. It contains no memory dumps.
#[derive(Clone)]
pub struct Snapshot(Arc<Data>);
/// An immutable snapshot explicitly approved by its manifest digest.
pub struct ApprovedSnapshot(Snapshot);

impl Snapshot {
    pub(crate) fn build(records: Vec<Record>, stats: Stats, root: PathBuf) -> Result<Self> {
        let mut timeline = Vec::new();
        let mut events = Vec::new();
        for record in &records {
            let v = View::from(record);
            writeln!(
                &mut timeline,
                "{} {} #{} {} {} code={} value={} app={} version={} session={}",
                v.unix_ms,
                v.monotonic_ns,
                v.sequence,
                v.kind,
                v.level,
                v.code,
                v.value,
                v.app_id,
                v.app_version,
                v.session
            )?;
            serde_json::to_writer(&mut events, &v).map_err(|_| Error::InvalidData)?;
            events.push(b'\n');
        }
        let files = vec![
            ("timeline.txt", timeline),
            ("events.jsonl", events),
            (
                "statistics.json",
                serde_json::to_vec_pretty(&stats).map_err(|_| Error::InvalidData)?,
            ),
        ];
        let manifest = Manifest {
            schema: "contextspool.snapshot/1",
            files: files
                .iter()
                .map(|(name, b)| Entry {
                    name,
                    bytes: b.len(),
                    sha256: hash(b),
                })
                .collect(),
            included: [
                "timeline",
                "structured events",
                "loss and recovery counters",
            ],
            excluded: ["raw memory", "environment variables", "arbitrary text"],
        };
        let manifest = serde_json::to_vec_pretty(&manifest).map_err(|_| Error::InvalidData)?;
        let digest = hash(&manifest);
        Ok(Self(Arc::new(Data {
            files,
            manifest,
            digest,
            root,
        })))
    }
    pub fn manifest(&self) -> &[u8] {
        &self.0.manifest
    }
    pub fn timeline(&self) -> &[u8] {
        &self.0.files[0].1
    }
    /// UTF-8 JSON lines included in the reviewed archive.
    pub fn events(&self) -> &[u8] {
        &self.0.files[1].1
    }
    /// UTF-8 JSON loss and recovery statistics included in the archive.
    pub fn statistics(&self) -> &[u8] {
        &self.0.files[2].1
    }
    pub fn digest(&self) -> &str {
        &self.0.digest
    }
    pub fn approve(&self, digest: &str) -> Result<ApprovedSnapshot> {
        if digest != self.digest() {
            return Err(Error::ApprovalMismatch);
        }
        Ok(ApprovedSnapshot(self.clone()))
    }
}
impl ApprovedSnapshot {
    /// Writes a new ZIP atomically without replacing an existing destination.
    /// The parent must be a trusted local directory supporting hard links.
    pub fn export(&self, destination: &Path) -> Result<()> {
        self.export_with(destination, false)
    }
    fn export_with(&self, destination: &Path, interrupt: bool) -> Result<()> {
        let dir = secure::export_directory(destination)?;
        let leaf = destination.file_name().ok_or(Error::InvalidConfig)?;
        let parent = destination
            .parent()
            .ok_or(Error::InvalidConfig)?
            .canonicalize()?;
        if parent.starts_with(self.0 .0.root.canonicalize()?) {
            return Err(Error::InvalidConfig);
        }
        let mut random = [0u8; 16];
        getrandom::fill(&mut random).map_err(|_| Error::InvalidConfig)?;
        let temp = format!(".contextspool-{}.tmp", hex(&random));
        let mut opts = OpenOptions::new();
        opts.write(true).create_new(true).follow(FollowSymlinks::No);
        let file = dir.open_with(&temp, &opts)?.into_std();
        let result = (|| {
            let mut zip = zip::ZipWriter::new(file);
            let options = zip::write::SimpleFileOptions::default()
                .compression_method(zip::CompressionMethod::Stored);
            for (name, bytes) in self
                .0
                 .0
                .files
                .iter()
                .map(|(n, b)| (*n, b.as_slice()))
                .chain(std::iter::once(("manifest.json", self.0.manifest())))
            {
                zip.start_file(name, options)
                    .map_err(std::io::Error::other)?;
                zip.write_all(bytes)?;
                if interrupt {
                    return Err(Error::Io(std::io::Error::other(
                        "injected export interruption",
                    )));
                }
            }
            let file = zip.finish().map_err(std::io::Error::other)?;
            file.sync_all()?;
            drop(file);
            dir.hard_link(&temp, &dir, leaf)?;
            Ok(())
        })();
        let cleanup = dir.remove_file(&temp);
        result?;
        cleanup?;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn interrupted_export_leaves_no_destination_or_temporary_file() {
        let mut random = [0; 16];
        getrandom::fill(&mut random).unwrap();
        let parent = std::env::temp_dir().join(format!("cs-export-test-{}", hex(&random)));
        std::fs::create_dir(&parent).unwrap();
        let storage = parent.join("storage");
        let recorder = crate::Recorder::open(crate::Config::new(&storage, "test", "1.0")).unwrap();
        let snapshot = recorder
            .snapshot(std::time::Duration::from_secs(5))
            .unwrap();
        recorder
            .shutdown(std::time::Duration::from_secs(5))
            .unwrap();
        drop(recorder);
        let approved = snapshot.approve(snapshot.digest()).unwrap();
        let error = approved
            .export_with(&parent.join("report.zip"), true)
            .unwrap_err();
        assert!(
            matches!(error, Error::Io(ref e) if e.to_string() == "injected export interruption")
        );
        let entries: Vec<_> = std::fs::read_dir(&parent)
            .unwrap()
            .map(|e| e.unwrap().path())
            .collect();
        assert_eq!(entries, vec![storage]);
        std::fs::remove_dir_all(parent).unwrap();
    }
}
