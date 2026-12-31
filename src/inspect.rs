use crate::{secure, Error, Result};
use cap_fs_ext::{FollowSymlinks, OpenOptionsFollowExt};
use cap_std::fs::OpenOptions;
use serde::Deserialize;
use sha2::{Digest, Sha256};
use std::{
    borrow::Cow,
    collections::BTreeMap,
    fmt::{self, Write as _},
    io::{self, BufReader, Read, Seek, SeekFrom},
    path::Path,
};

const MAX_BUNDLE: u64 = 192 * 1024 * 1024;
const MAX_MANIFEST: u64 = 16 * 1024;
const MAX_EVENTS: usize = (32 * 1024 * 1024) / 168;
const NAMES: [&str; 4] = [
    "manifest.json",
    "timeline.txt",
    "events.jsonl",
    "statistics.json",
];

// Restrict both reads and seeks to the length observed on the opened handle.
// This avoids a second archive-sized allocation and bounds files that grow during inspection.
struct BoundedReader<R> {
    inner: R,
    length: u64,
    position: u64,
}
impl<R: Read> Read for BoundedReader<R> {
    fn read(&mut self, buf: &mut [u8]) -> io::Result<usize> {
        let limit = buf
            .len()
            .min(usize::try_from(self.length - self.position).unwrap_or(usize::MAX));
        let n = self.inner.read(&mut buf[..limit])?;
        self.position += n as u64;
        Ok(n)
    }
}
impl<R: Seek> Seek for BoundedReader<R> {
    fn seek(&mut self, from: SeekFrom) -> io::Result<u64> {
        let target = match from {
            SeekFrom::Start(n) => i128::from(n),
            SeekFrom::End(n) => i128::from(self.length) + i128::from(n),
            SeekFrom::Current(n) => i128::from(self.position) + i128::from(n),
        };
        if target < 0 || target > i128::from(self.length) {
            return Err(io::Error::new(
                io::ErrorKind::InvalidInput,
                "seek outside archive",
            ));
        }
        self.position = self.inner.seek(SeekFrom::Start(target as u64))?;
        Ok(self.position)
    }
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Manifest {
    schema: String,
    files: Vec<Entry>,
    included: Vec<String>,
    excluded: Vec<String>,
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Entry {
    name: String,
    bytes: u64,
    sha256: String,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct EventView<'a> {
    #[serde(borrow)]
    session: Cow<'a, str>,
    sequence: u64,
    ordinal: u64,
    monotonic_ns: u64,
    unix_ms: u64,
    #[serde(borrow)]
    app_id: Cow<'a, str>,
    #[serde(borrow)]
    app_version: Cow<'a, str>,
    #[serde(borrow)]
    kind: Cow<'a, str>,
    #[serde(borrow)]
    level: Cow<'a, str>,
    code: u32,
    value: i64,
}

// Canonical timeline lines have bounded labels and integer fields. Formatting
// into a stack buffer avoids an allocation per event during inspection.
struct TimelineLine {
    bytes: [u8; 512],
    len: usize,
}
impl fmt::Write for TimelineLine {
    fn write_str(&mut self, text: &str) -> fmt::Result {
        let end = self.len.checked_add(text.len()).ok_or(fmt::Error)?;
        let dest = self.bytes.get_mut(self.len..end).ok_or(fmt::Error)?;
        dest.copy_from_slice(text.as_bytes());
        self.len = end;
        Ok(())
    }
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct StatisticsView {
    accepted: u64,
    dropped: u64,
    rejected: u64,
    persisted: u64,
    overwritten: u64,
    recovered: u64,
    corrupt: u64,
    synced: u64,
}

struct HashingReader<R> {
    inner: R,
    hash: Sha256,
    length: u64,
}
impl<R: Read> Read for HashingReader<R> {
    fn read(&mut self, buffer: &mut [u8]) -> io::Result<usize> {
        let n = self.inner.read(buffer)?;
        self.hash.update(&buffer[..n]);
        self.length += n as u64;
        Ok(n)
    }
}

fn validate_payloads(events: &[u8], timeline: &[u8], statistics: &[u8]) -> Result<()> {
    if timeline.len() > 72 * 1024 * 1024 {
        return Err(Error::InvalidData);
    }
    validate_payload_reader(events, timeline, statistics)
}

fn validate_payload_reader(events: &[u8], timeline: impl Read, statistics: &[u8]) -> Result<()> {
    if statistics.len() > 4096 || events.len() > 112 * 1024 * 1024 {
        return Err(Error::InvalidData);
    }
    let stats: StatisticsView =
        serde_json::from_slice(statistics).map_err(|_| Error::InvalidData)?;
    if stats.synced > stats.persisted || stats.persisted > stats.accepted {
        return Err(Error::InvalidData);
    }
    // Read every counter as u64. Keeping the complete shape strict rejects duplicates and unknown fields.
    let _ = (
        stats.dropped,
        stats.rejected,
        stats.overwritten,
        stats.recovered,
        stats.corrupt,
    );
    if !events.is_empty() && !events.ends_with(b"\n") {
        return Err(Error::InvalidData);
    }
    let mut timeline = BufReader::with_capacity(65536, timeline);
    let mut actual = [0u8; 513];
    let mut last = 0;
    let mut count = 0;
    for line in events.split_inclusive(|&b| b == b'\n') {
        count += 1;
        if count > MAX_EVENTS || line.len() > 2048 {
            return Err(Error::InvalidData);
        }
        let e: EventView<'_> = serde_json::from_slice(line).map_err(|_| Error::InvalidData)?;
        if e.session.len() != 32
            || !e
                .session
                .bytes()
                .all(|b| b.is_ascii_digit() || (b'a'..=b'f').contains(&b))
            || e.sequence == 0
            || e.ordinal <= last
            || e.code == 0
            || !crate::format::valid_label(&e.app_id, 48)
            || !crate::format::valid_label(&e.app_version, 32)
            || !matches!(e.kind.as_ref(), "Event" | "Breadcrumb")
            || !matches!(
                e.level.as_ref(),
                "Trace" | "Info" | "Warn" | "Error" | "Fatal"
            )
        {
            return Err(Error::InvalidData);
        }
        last = e.ordinal;
        let mut expected = TimelineLine {
            bytes: [0; 512],
            len: 0,
        };
        write!(
            expected,
            "{} {} #{} {} {} code={} value={} app={} version={} session={}",
            e.unix_ms,
            e.monotonic_ns,
            e.sequence,
            e.kind,
            e.level,
            e.code,
            e.value,
            e.app_id,
            e.app_version,
            e.session
        )
        .map_err(|_| Error::InvalidData)?;
        timeline
            .read_exact(&mut actual[..expected.len + 1])
            .map_err(|_| Error::InvalidData)?;
        if actual[..expected.len] != expected.bytes[..expected.len] || actual[expected.len] != b'\n'
        {
            return Err(Error::InvalidData);
        }
    }
    if timeline
        .read(&mut actual[..1])
        .map_err(|_| Error::InvalidData)?
        != 0
    {
        return Err(Error::InvalidData);
    }
    Ok(())
}

/// Read-only, bounded inspection of a local version 1 export. No files are extracted.
/// Hash validation detects changes relative to the manifest, which is itself unauthenticated.
pub struct BundleInspection {
    files: BTreeMap<String, Vec<u8>>,
}

impl BundleInspection {
    /// Validates the complete bundle, then releases the timeline payload.
    /// Consumers must reconstruct the canonical timeline from the events and
    /// verify its manifest digest before presenting it.
    pub(crate) fn open_compact(path: &Path) -> Result<Self> {
        Self::open_mode(path, true)
    }

    pub(crate) fn has_timeline(&self) -> bool {
        self.files.contains_key("timeline.txt")
    }

    /// Opens an absolute local path without following directory or file links.
    pub fn open(path: &Path) -> Result<Self> {
        Self::open_mode(path, false)
    }

    fn open_mode(path: &Path, compact: bool) -> Result<Self> {
        let dir = secure::export_directory(path)?;
        let mut opts = OpenOptions::new();
        opts.read(true).follow(FollowSymlinks::No);
        let file = dir
            .open_with(path.file_name().ok_or(Error::InvalidConfig)?, &opts)?
            .into_std();
        let metadata = file.metadata()?;
        if !metadata.is_file() || metadata.len() > MAX_BUNDLE {
            return Err(Error::InvalidData);
        }
        #[cfg(windows)]
        {
            use std::os::windows::fs::MetadataExt;
            if metadata.file_attributes() & 0x400 != 0 {
                return Err(Error::InvalidData);
            }
        }
        let reader = BoundedReader {
            inner: file,
            length: metadata.len(),
            position: 0,
        };
        let mut zip = zip::ZipArchive::new(reader).map_err(|_| Error::InvalidData)?;
        if zip.len() != NAMES.len() {
            return Err(Error::InvalidData);
        }
        let mut files = BTreeMap::new();
        let mut names = std::collections::BTreeSet::new();
        let mut streamed_timeline = None;
        let mut total = 0u64;
        for i in 0..zip.len() {
            let mut entry = zip.by_index(i).map_err(|_| Error::InvalidData)?;
            let name = entry.name().map_err(|_| Error::InvalidData)?.into_owned();
            if !NAMES.contains(&name.as_str())
                || !names.insert(name.clone())
                || entry.compression() != zip::CompressionMethod::Stored
                || entry.is_dir()
                || entry.encrypted()
            {
                return Err(Error::InvalidData);
            }
            let size = entry.size();
            total = total.checked_add(size).ok_or(Error::InvalidData)?;
            let limit = match name.as_str() {
                "manifest.json" => MAX_MANIFEST,
                "statistics.json" => 4096,
                "events.jsonl" => 112 * 1024 * 1024,
                "timeline.txt" => 72 * 1024 * 1024,
                _ => return Err(Error::InvalidData),
            };
            if total > MAX_BUNDLE || size > limit {
                return Err(Error::InvalidData);
            }
            if compact && name == "timeline.txt" {
                streamed_timeline = Some((i, size));
                continue;
            }
            // Allocate exactly once. read_to_end may grow the buffer beyond the
            // declared size while checking EOF, doubling large payload capacity.
            let mut bytes = vec![0; size as usize];
            entry
                .read_exact(&mut bytes)
                .map_err(|_| Error::InvalidData)?;
            let mut extra = [0u8; 1];
            if entry.read(&mut extra).map_err(|_| Error::InvalidData)? != 0
                || std::str::from_utf8(&bytes).is_err()
            {
                return Err(Error::InvalidData);
            }
            files.insert(name, bytes);
        }
        let manifest: Manifest =
            serde_json::from_slice(&files["manifest.json"]).map_err(|_| Error::InvalidData)?;
        if manifest.schema != "contextspool.snapshot/1"
            || manifest.files.len() != 3
            || manifest.included
                != [
                    "timeline",
                    "structured events",
                    "loss and recovery counters",
                ]
            || manifest.excluded != ["raw memory", "environment variables", "arbitrary text"]
        {
            return Err(Error::InvalidData);
        }
        let mut seen = std::collections::BTreeSet::new();
        let mut timeline_digest = None;
        for entry in manifest.files {
            if !NAMES[1..].contains(&entry.name.as_str()) || !seen.insert(entry.name.clone()) {
                return Err(Error::InvalidData);
            }
            if compact && entry.name == "timeline.txt" {
                if streamed_timeline.map(|(_, size)| size) != Some(entry.bytes) {
                    return Err(Error::InvalidData);
                }
                timeline_digest = Some(entry.sha256);
                continue;
            }
            let bytes = &files[&entry.name];
            if bytes.len() as u64 != entry.bytes
                || crate::format::hex(&Sha256::digest(bytes)) != entry.sha256
            {
                return Err(Error::InvalidData);
            }
        }
        if let Some((index, size)) = streamed_timeline {
            let entry = zip.by_index(index).map_err(|_| Error::InvalidData)?;
            let mut reader = HashingReader {
                inner: entry,
                hash: Sha256::new(),
                length: 0,
            };
            validate_payload_reader(
                &files["events.jsonl"],
                &mut reader,
                &files["statistics.json"],
            )?;
            if reader.length != size
                || Some(crate::format::hex(&reader.hash.finalize())) != timeline_digest
            {
                return Err(Error::InvalidData);
            }
        } else {
            validate_payloads(
                &files["events.jsonl"],
                &files["timeline.txt"],
                &files["statistics.json"],
            )?;
        }
        Ok(Self { files })
    }

    pub fn manifest(&self) -> &[u8] {
        &self.files["manifest.json"]
    }
    pub fn timeline(&self) -> &[u8] {
        &self.files["timeline.txt"]
    }
    pub fn events(&self) -> &[u8] {
        &self.files["events.jsonl"]
    }
    pub fn statistics(&self) -> &[u8] {
        &self.files["statistics.json"]
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{Config, Event, Kind, Level, Recorder};
    use std::{io::Write, time::Duration};
    #[test]
    fn bounded_reader_cannot_read_growth_or_seek_outside_original_length() {
        let mut reader = BoundedReader {
            inner: std::io::Cursor::new(b"validEXTRA".to_vec()),
            length: 5,
            position: 0,
        };
        let mut data = Vec::new();
        reader.read_to_end(&mut data).unwrap();
        assert_eq!(data, b"valid");
        assert!(reader.seek(SeekFrom::End(1)).is_err());
        assert!(reader.seek(SeekFrom::Current(i64::MIN)).is_err());
        assert_eq!(reader.seek(SeekFrom::End(-2)).unwrap(), 3);
        let mut tail = [0; 4];
        assert_eq!(reader.read(&mut tail).unwrap(), 2);
        assert_eq!(&tail[..2], b"id");
    }

    #[test]
    fn rejects_semantically_invalid_content_even_with_matching_hashes() {
        let mut random = [0; 16];
        getrandom::fill(&mut random).unwrap();
        let root = std::env::temp_dir().join(format!("cs-strict-{}", crate::format::hex(&random)));
        std::fs::create_dir(&root).unwrap();
        let recorder = Recorder::open(Config::new(root.join("store"), "test", "1")).unwrap();
        recorder
            .emit(Event::new(Kind::Event, Level::Warn, 17, i64::MIN))
            .unwrap();
        let snapshot = recorder.snapshot(Duration::from_secs(5)).unwrap();
        recorder.shutdown(Duration::from_secs(5)).unwrap();
        drop(recorder);
        let event = std::str::from_utf8(snapshot.events()).unwrap().trim_end();
        let invalid = [
            event.replace("\"code\":17", "\"code\":17,\"code\":18"),
            event.replace("\"Warn\"", "\"Unknown\""),
            event.replace("-9223372036854775808", "9223372036854775808"),
            event.replace("\"code\":17", "\"code\":1e2"),
            event.replace("\"app_id\":\"test\"", "\"app_id\":\"<script>\""),
            "{}".to_string(),
        ];
        for (i, events) in invalid.iter().enumerate() {
            assert_ne!(events, event);
            let path = root.join(format!("bad-{i}.zip"));
            rewrite(
                &path,
                snapshot.manifest(),
                snapshot.timeline(),
                events.as_bytes(),
                snapshot.statistics(),
            );
            assert!(
                matches!(BundleInspection::open(&path), Err(Error::InvalidData)),
                "case {i}"
            );
        }
        let stats = std::str::from_utf8(snapshot.statistics())
            .unwrap()
            .replace("\"synced\": 1", "\"synced\": -1");
        assert_ne!(stats.as_bytes(), snapshot.statistics());
        let path = root.join("bad-stats.zip");
        rewrite(
            &path,
            snapshot.manifest(),
            snapshot.timeline(),
            snapshot.events(),
            stats.as_bytes(),
        );
        assert!(matches!(
            BundleInspection::open(&path),
            Err(Error::InvalidData)
        ));
        std::fs::remove_dir_all(root).unwrap();
    }

    #[test]
    fn deterministic_structured_fuzz_and_integer_boundaries() {
        let event = br#"{"session":"0123456789abcdef0123456789abcdef","sequence":18446744073709551615,"ordinal":18446744073709551615,"monotonic_ns":18446744073709551615,"unix_ms":18446744073709551615,"app_id":"app","app_version":"1","kind":"Event","level":"Fatal","code":4294967295,"value":-9223372036854775808}"#;
        let mut events = event.to_vec();
        events.push(b'\n');
        let timeline = b"18446744073709551615 18446744073709551615 #18446744073709551615 Event Fatal code=4294967295 value=-9223372036854775808 app=app version=1 session=0123456789abcdef0123456789abcdef\n";
        let stats = br#"{"accepted":18446744073709551615,"dropped":0,"rejected":0,"persisted":18446744073709551615,"overwritten":0,"recovered":0,"corrupt":0,"synced":18446744073709551615}"#;
        assert!(validate_payloads(&events, timeline, stats).is_ok());
        let mut seed = 0x9e3779b9u32;
        for _ in 0..20_000 {
            seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
            let mut mutated = events.clone();
            let i = (seed as usize) % mutated.len();
            mutated[i] ^= ((seed >> 24) as u8).max(1);
            let _ = validate_payloads(&mutated, timeline, stats);
        }
        let bad_stats = br#"{"accepted":0,"accepted":1,"dropped":0,"rejected":0,"persisted":0,"overwritten":0,"recovered":0,"corrupt":0,"synced":0}"#;
        assert!(validate_payloads(&[], &[], bad_stats).is_err());
    }

    fn rewrite(path: &Path, manifest: &[u8], timeline: &[u8], events: &[u8], stats: &[u8]) {
        let mut m: serde_json::Value = serde_json::from_slice(manifest).unwrap();
        let files = [
            ("timeline.txt", timeline),
            ("events.jsonl", events),
            ("statistics.json", stats),
        ];
        for entry in m["files"].as_array_mut().unwrap() {
            let name = entry["name"].as_str().unwrap();
            let bytes = files.iter().find(|(n, _)| *n == name).unwrap().1;
            entry["bytes"] = serde_json::json!(bytes.len());
            entry["sha256"] = serde_json::json!(crate::format::hex(&Sha256::digest(bytes)));
        }
        let manifest = serde_json::to_vec(&m).unwrap();
        let mut zip = zip::ZipWriter::new(std::fs::File::create(path).unwrap());
        let opt = zip::write::SimpleFileOptions::default()
            .compression_method(zip::CompressionMethod::Stored);
        for (name, bytes) in files
            .into_iter()
            .chain(std::iter::once(("manifest.json", manifest.as_slice())))
        {
            zip.start_file(name, opt).unwrap();
            zip.write_all(bytes).unwrap();
        }
        zip.finish().unwrap();
    }

    #[test]
    fn validates_export_and_rejects_tampered_or_unexpected_entries() {
        let mut random = [0; 16];
        getrandom::fill(&mut random).unwrap();
        let root = std::env::temp_dir().join(format!("cs-inspect-{}", crate::format::hex(&random)));
        std::fs::create_dir(&root).unwrap();
        let recorder = Recorder::open(Config::new(root.join("store"), "test", "1")).unwrap();
        recorder
            .emit(Event::new(Kind::Event, Level::Warn, 17, 42))
            .unwrap();
        let snapshot = recorder.snapshot(Duration::from_secs(5)).unwrap();
        recorder.shutdown(Duration::from_secs(5)).unwrap();
        drop(recorder);
        let report = root.join("report.zip");
        snapshot
            .approve(snapshot.digest())
            .unwrap()
            .export(&report)
            .unwrap();
        let inspected = BundleInspection::open(&report).unwrap();
        assert_eq!(inspected.events(), snapshot.events());
        assert_eq!(inspected.manifest(), snapshot.manifest());
        let compact = BundleInspection::open_compact(&report).unwrap();
        assert!(!compact.has_timeline());
        assert_eq!(compact.events(), inspected.events());
        assert_eq!(compact.manifest(), inspected.manifest());
        assert_eq!(compact.statistics(), inspected.statistics());
        let mut altered_timeline = snapshot.timeline().to_vec();
        altered_timeline[0] ^= 1;
        let altered_path = root.join("altered-timeline.zip");
        rewrite(
            &altered_path,
            snapshot.manifest(),
            &altered_timeline,
            snapshot.events(),
            snapshot.statistics(),
        );
        assert!(matches!(
            BundleInspection::open(&altered_path),
            Err(Error::InvalidData)
        ));
        assert!(matches!(
            BundleInspection::open_compact(&altered_path),
            Err(Error::InvalidData)
        ));
        for (name, altered) in [("../events.jsonl", false), ("events.jsonl", true)] {
            let bad = root.join("bad.zip");
            let mut zip = zip::ZipWriter::new(std::fs::File::create(&bad).unwrap());
            let opt = zip::write::SimpleFileOptions::default()
                .compression_method(zip::CompressionMethod::Stored);
            for (n, bytes) in [
                ("manifest.json", snapshot.manifest()),
                ("timeline.txt", snapshot.timeline()),
                (name, snapshot.events()),
                ("statistics.json", snapshot.statistics()),
            ] {
                zip.start_file(n, opt).unwrap();
                zip.write_all(bytes).unwrap();
                if n == name && altered {
                    zip.write_all(b"changed").unwrap();
                }
            }
            zip.finish().unwrap();
            assert!(matches!(
                BundleInspection::open(&bad),
                Err(Error::InvalidData)
            ));
            assert!(matches!(
                BundleInspection::open_compact(&bad),
                Err(Error::InvalidData)
            ));
        }
        std::fs::remove_dir_all(root).unwrap();
    }
}
