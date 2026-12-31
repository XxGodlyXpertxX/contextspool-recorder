use crate::{Event, Kind, Level};
use sha2::{Digest, Sha256};

pub(crate) const SIZE: usize = 168;
pub(crate) fn valid_label(s: &str, max: usize) -> bool {
    !s.is_empty()
        && s.len() <= max
        && s.bytes()
            .all(|b| b.is_ascii_alphanumeric() || b"._-+".contains(&b))
}
#[derive(Clone, Debug)]
pub(crate) struct Record {
    pub session: [u8; 16],
    pub sequence: u64,
    pub ordinal: u64,
    pub mono_ns: u64,
    pub unix_ms: u64,
    pub event: Event,
    pub app_id: String,
    pub app_version: String,
}
impl Record {
    pub fn encode(&self) -> [u8; SIZE] {
        let mut b = [0u8; SIZE];
        b[..4].copy_from_slice(b"CSP2");
        b[4..6].copy_from_slice(&1u16.to_le_bytes());
        b[6..8].copy_from_slice(&(SIZE as u16).to_le_bytes());
        b[8..24].copy_from_slice(&self.session);
        for (offset, value) in [
            (24, self.sequence),
            (32, self.ordinal),
            (40, self.mono_ns),
            (48, self.unix_ms),
        ] {
            b[offset..offset + 8].copy_from_slice(&value.to_le_bytes());
        }
        b[56..60].copy_from_slice(&self.event.code.to_le_bytes());
        b[60] = self.event.kind as u8;
        b[61] = self.event.level as u8;
        b[64..72].copy_from_slice(&self.event.value.to_le_bytes());
        b[72..72 + self.app_id.len()].copy_from_slice(self.app_id.as_bytes());
        b[120..120 + self.app_version.len()].copy_from_slice(self.app_version.as_bytes());
        let hash = Sha256::digest(&b[..152]);
        b[152..].copy_from_slice(&hash[..16]);
        b
    }
    pub fn decode(b: &[u8; SIZE]) -> Option<Self> {
        if &b[..4] != b"CSP2"
            || b[4..6] != 1u16.to_le_bytes()
            || b[6..8] != (SIZE as u16).to_le_bytes()
            || b[62..64] != [0, 0]
            || Sha256::digest(&b[..152])[..16] != b[152..]
        {
            return None;
        }
        let u64at = |i| u64::from_le_bytes(b[i..i + 8].try_into().unwrap());
        let label = |s: &[u8], max| {
            let end = s.iter().position(|v| *v == 0).unwrap_or(s.len());
            if s[end..].iter().any(|v| *v != 0) {
                return None;
            }
            let text = std::str::from_utf8(&s[..end]).ok()?;
            valid_label(text, max).then(|| text.to_owned())
        };
        let kind = match b[60] {
            1 => Kind::Event,
            2 => Kind::Breadcrumb,
            _ => return None,
        };
        let level = match b[61] {
            0 => Level::Trace,
            1 => Level::Info,
            2 => Level::Warn,
            3 => Level::Error,
            4 => Level::Fatal,
            _ => return None,
        };
        let code = u32::from_le_bytes(b[56..60].try_into().ok()?);
        if code == 0 || u64at(24) == 0 || u64at(32) == 0 {
            return None;
        }
        Some(Self {
            session: b[8..24].try_into().ok()?,
            sequence: u64at(24),
            ordinal: u64at(32),
            mono_ns: u64at(40),
            unix_ms: u64at(48),
            event: Event {
                kind,
                level,
                code,
                value: i64::from_le_bytes(b[64..72].try_into().ok()?),
            },
            app_id: label(&b[72..120], 48)?,
            app_version: label(&b[120..152], 32)?,
        })
    }
}
pub(crate) fn hex(bytes: &[u8]) -> String {
    use std::fmt::Write;
    let mut s = String::with_capacity(bytes.len() * 2);
    for b in bytes {
        write!(&mut s, "{b:02x}").unwrap();
    }
    s
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn round_trip_and_reject_every_single_byte_mutation() {
        let r = Record {
            session: [7; 16],
            sequence: 1,
            ordinal: 2,
            mono_ns: 3,
            unix_ms: 4,
            event: Event::new(Kind::Breadcrumb, Level::Warn, 5, -6),
            app_id: "app".into(),
            app_version: "1.0".into(),
        };
        let bytes = r.encode();
        assert_eq!(Record::decode(&bytes).unwrap().event.value, -6);
        for i in 0..SIZE {
            let mut changed = bytes;
            changed[i] ^= 0x80;
            assert!(Record::decode(&changed).is_none(), "offset {i}");
        }
    }
    #[test]
    fn arbitrary_frames_never_panic() {
        let mut x = 0x7d09_1234u32;
        for _ in 0..20_000 {
            let mut b = [0; SIZE];
            for v in &mut b {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                *v = x as u8;
            }
            assert!(Record::decode(&b).is_none());
        }
    }
    #[test]
    fn valid_checksums_do_not_bypass_field_validation() {
        let record = Record {
            session: [1; 16],
            sequence: 1,
            ordinal: 1,
            mono_ns: 1,
            unix_ms: 1,
            event: Event::new(Kind::Event, Level::Info, 1, 0),
            app_id: "app".into(),
            app_version: "1".into(),
        };
        for (offset, value) in [
            (60, 255),
            (61, 255),
            (62, 1),
            (56, 0),
            (72, 255),
            (76, b'x'),
        ] {
            let mut b = record.encode();
            b[offset] = value;
            let hash = Sha256::digest(&b[..152]);
            b[152..].copy_from_slice(&hash[..16]);
            assert!(Record::decode(&b).is_none(), "offset {offset}");
        }
        let mut seed = 17u32;
        for _ in 0..20_000 {
            let mut b = record.encode();
            for byte in &mut b[8..152] {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                *byte = seed as u8;
            }
            let hash = Sha256::digest(&b[..152]);
            b[152..].copy_from_slice(&hash[..16]);
            if let Some(r) = Record::decode(&b) {
                assert!(r.sequence > 0 && r.ordinal > 0 && r.event.code > 0);
            }
        }
    }
}
