"""Exercise ABI error handling with valid allocated pointer arguments."""
import argparse
import ctypes as c
import json
import hashlib
from pathlib import Path
import tempfile
import zipfile

ap = argparse.ArgumentParser()
ap.add_argument("--dll", type=Path, required=True)
ap.add_argument("--out", type=Path, required=True)
args = ap.parse_args()
dll = c.CDLL(str(args.dll.resolve()))
class Slice(c.Structure):
    _fields_ = [("data", c.c_void_p), ("len", c.c_size_t)]
class Options(c.Structure):
    _fields_ = [("size", c.c_uint32), ("abi", c.c_uint32),
                ("directory", Slice), ("app_id", Slice), ("app_version", Slice),
                ("queue", c.c_uint32), ("segments", c.c_uint32), ("bytes", c.c_uint64),
                ("flush", c.c_uint32), ("pressure", c.c_uint32), ("durability", c.c_uint32)]
def bind(name, types, result=c.c_int32):
    f = getattr(dll, name)
    f.argtypes, f.restype = types, result
    return f
version = bind("cs_abi_version", [], c.c_uint32)
init = bind("cs_options_init", [c.c_uint32, c.POINTER(Options), c.c_size_t])
open_rec = bind("cs_open", [c.POINTER(Options), c.POINTER(c.c_void_p)])
emit = bind("cs_emit", [c.c_void_p, c.c_uint32, c.c_uint32, c.c_uint32, c.c_int64])
flush = bind("cs_flush", [c.c_void_p, c.c_uint32])
shutdown = bind("cs_shutdown", [c.c_void_p, c.c_uint32])
close = bind("cs_close", [c.c_void_p])
snapshot = bind("cs_snapshot", [c.c_void_p, c.c_uint32, c.POINTER(c.c_void_p)])
read = bind("cs_snapshot_read", [c.c_void_p, c.c_uint32, c.c_void_p, c.c_size_t, c.POINTER(c.c_size_t)])
approve = bind("cs_snapshot_approve", [c.c_void_p, Slice, c.POINTER(c.c_void_p)])
export = bind("cs_snapshot_export", [c.c_void_p, Slice])
free_snapshot = bind("cs_snapshot_free", [c.c_void_p])
free_approved = bind("cs_approved_free", [c.c_void_p])
dictionary_read = bind("cs_dictionary_read", [Slice,c.c_void_p,c.c_size_t,c.POINTER(c.c_size_t)])
bundle_open = bind("cs_bundle_open", [Slice,c.POINTER(c.c_void_p)])
bundle_open_compact = bind("cs_bundle_open_compact", [Slice,c.POINTER(c.c_void_p)])
bundle_range = bind("cs_bundle_read_range", [c.c_void_p,c.c_uint32,c.c_size_t,c.c_void_p,c.c_size_t,c.POINTER(c.c_size_t)])
bundle_free = bind("cs_bundle_free", [c.c_void_p])
results = {}
def check(name, actual, expected):
    results[name] = actual
    assert actual == expected, (name, actual, expected)
def sl(b):
    return Slice(c.cast(c.c_char_p(b), c.c_void_p), len(b))
check("version", version(), 1)
o = Options()
check("wrong_version", init(99, c.byref(o), c.sizeof(o)), 1)
check("wrong_size", init(1, c.byref(o), 1), 1)
check("init", init(1, c.byref(o), c.sizeof(o)), 0)
with tempfile.TemporaryDirectory(prefix="cs-abi-") as td:
    dictionary=Path(td)/"codes.json"
    dictionary.write_bytes(b'{"test":1}')
    buf=c.create_string_buffer(65536)
    size=c.c_size_t()
    check("dictionary_small_buffer",dictionary_read(sl(str(dictionary).encode()),buf,1,c.byref(size)),1)
    check("dictionary_read",dictionary_read(sl(str(dictionary).encode()),buf,len(buf),c.byref(size)),0)
    assert buf.raw[:size.value]==b'{"test":1}'
    dictionary.write_bytes(b"x"*65537)
    check("dictionary_oversize",dictionary_read(sl(str(dictionary).encode()),buf,len(buf),c.byref(size)),9)
    check("dictionary_relative",dictionary_read(sl(b"relative.json"),buf,len(buf),c.byref(size)),1)
    path = str(Path(td) / "storage").encode("utf8")
    o.directory, o.app_id, o.app_version = sl(path), sl(b"test"), sl(b"1.0")
    h = c.c_void_p()
    s, a = c.c_void_p(), c.c_void_p()
    o.app_id = sl(b"\xff")
    check("invalid_utf8", open_rec(c.byref(o), c.byref(h)), 1)
    o.app_id = sl(b"test")
    check("open", open_rec(c.byref(o), c.byref(h)), 0)
    try:
        check("invalid_kind", emit(h, 99, 1, 1, 0), 2)
        check("invalid_level", emit(h, 1, 99, 1, 0), 2)
        check("invalid_code", emit(h, 1, 1, 0, 0), 2)
        check("emit", emit(h, 1, 1, 1, 42), 0)
        check("flush", flush(h, 5000), 0)
        check("snapshot", snapshot(h, 5000, c.byref(s)), 0)
        def field(n):
            size = c.c_size_t()
            check("query_" + str(n), read(s, n, None, 0, c.byref(size)), 0)
            buf = c.create_string_buffer(size.value)
            check("read_" + str(n), read(s, n, buf, size.value, c.byref(size)), 0)
            return buf.raw
        manifest, timeline, digest, events, stats = [field(n) for n in range(1, 6)]
        assert hashlib.sha256(manifest).hexdigest().encode() == digest
        check("wrong_approval", approve(s, sl(b"wrong"), c.byref(a)), 10)
        check("approval", approve(s, sl(digest), c.byref(a)), 0)
        destination = Path(td) / "report.zip"
        check("export", export(a, sl(str(destination).encode("utf8"))), 0)
        with zipfile.ZipFile(destination) as z:
            assert [z.read(n) for n in ("manifest.json", "timeline.txt", "events.jsonl", "statistics.json")] == [
                manifest, timeline, events, stats]
        bundle=c.c_void_p()
        check("bundle_open",bundle_open(sl(str(destination).encode("utf8")),c.byref(bundle)),0)
        try:
            written=c.c_size_t(); part=c.create_string_buffer(17)
            check("range_copy",bundle_range(bundle,4,3,part,len(part),c.byref(written)),0)
            assert part.raw[:written.value]==events[3:3+len(part)]
            check("range_end",bundle_range(bundle,4,len(events),None,0,c.byref(written)),0)
            assert written.value==0
            check("range_past_end",bundle_range(bundle,4,len(events)+1,part,len(part),c.byref(written)),1)
            check("range_null_buffer",bundle_range(bundle,4,0,None,1,c.byref(written)),1)
            check("range_invalid_field",bundle_range(bundle,99,0,part,len(part),c.byref(written)),1)
        finally: check("bundle_free",bundle_free(bundle),0)
        bundle=c.c_void_p()
        check("compact_open",bundle_open_compact(sl(str(destination).encode("utf8")),c.byref(bundle)),0)
        try:
            check("compact_events",bundle_range(bundle,4,3,part,len(part),c.byref(written)),0)
            assert part.raw[:written.value]==events[3:3+len(part)]
            check("compact_timeline_unavailable",bundle_range(bundle,2,0,None,0,c.byref(written)),1)
        finally: check("compact_free",bundle_free(bundle),0)
        check("invalid_timeout", flush(h, 0), 1)
        check("shutdown", shutdown(h, 5000), 0)
        check("closed", emit(h, 1, 1, 1, 0), 5)
    finally:
        if a.value:
            check("free_approved", free_approved(a), 0)
        if s.value:
            check("free_snapshot", free_snapshot(s), 0)
        check("close", close(h), 0)
args.out.write_text(json.dumps(results, indent=2), encoding="utf8")
