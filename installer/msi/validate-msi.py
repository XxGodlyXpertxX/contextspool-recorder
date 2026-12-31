"""Read-only MSI database and embedded-cabinet verification. Never installs."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile

msi = c.WinDLL("msi", use_last_error=True)
HANDLE = w.UINT


def api(name, restype, *types):
    f = getattr(msi, name)
    f.restype, f.argtypes = restype, types
    return f


open_db = api("MsiOpenDatabaseW", w.UINT, w.LPCWSTR, w.LPCWSTR, c.POINTER(HANDLE))
open_view = api("MsiDatabaseOpenViewW", w.UINT, HANDLE, w.LPCWSTR, c.POINTER(HANDLE))
execute = api("MsiViewExecute", w.UINT, HANDLE, HANDLE)
fetch = api("MsiViewFetch", w.UINT, HANDLE, c.POINTER(HANDLE))
count = api("MsiRecordGetFieldCount", w.UINT, HANDLE)
get_string = api("MsiRecordGetStringW", w.UINT, HANDLE, w.UINT, w.LPWSTR, c.POINTER(w.DWORD))
read_stream = api("MsiRecordReadStream", w.UINT, HANDLE, w.UINT, c.c_void_p, c.POINTER(w.DWORD))
close = api("MsiCloseHandle", w.UINT, HANDLE)
summary_open = api("MsiGetSummaryInformationW", w.UINT, HANDLE, w.LPCWSTR, w.UINT, c.POINTER(HANDLE))
summary_get = api("MsiSummaryInfoGetPropertyW", w.UINT, HANDLE, w.UINT, c.POINTER(w.UINT),
                  c.POINTER(c.c_int), c.POINTER(w.FILETIME), w.LPWSTR, c.POINTER(w.DWORD))


def check(code):
    if code:
        raise OSError(f"Windows Installer API error {code}")


def string(record, field):
    size = w.DWORD(0)
    result = get_string(record, field, None, c.byref(size))
    if result not in (0, 234):
        check(result)
    buffer = c.create_unicode_buffer(size.value + 1)
    size.value += 1
    check(get_string(record, field, buffer, c.byref(size)))
    return buffer.value


class Database:
    def __init__(self, path):
        self.handle = HANDLE()
        check(open_db(str(path), None, c.byref(self.handle)))

    def records(self, sql):
        view = HANDLE()
        check(open_view(self.handle, sql, c.byref(view)))
        try:
            check(execute(view, 0))
            while True:
                record = HANDLE()
                result = fetch(view, c.byref(record))
                if result == 259:
                    break
                check(result)
                try:
                    yield record
                finally:
                    close(record)
        finally:
            close(view)

    def rows(self, sql):
        return [[string(r, i) for i in range(1, count(r) + 1)] for r in self.records(sql)]

    def save_stream(self, name, output):
        safe = name.replace("'", "''")
        found = False
        for record in self.records(f"SELECT Data FROM _Streams WHERE Name = '{safe}'"):
            found = True
            with output.open("wb") as dest:
                while True:
                    buf = c.create_string_buffer(1024 * 1024)
                    size = w.DWORD(len(buf))
                    check(read_stream(record, 1, buf, c.byref(size)))
                    if not size.value:
                        break
                    dest.write(buf.raw[:size.value])
        if not found:
            raise ValueError("Embedded cabinet stream not found")


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def summary_template(path):
    handle = HANDLE()
    check(summary_open(0, str(path), 0, c.byref(handle)))
    try:
        kind, number, stamp, size = w.UINT(), c.c_int(), w.FILETIME(), w.DWORD(512)
        value = c.create_unicode_buffer(size.value)
        check(summary_get(handle, 7, c.byref(kind), c.byref(number), c.byref(stamp),
                          value, c.byref(size)))
        return value.value
    finally:
        close(handle)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--msi", type=Path, required=True)
    p.add_argument("--manifest", type=Path, required=True)
    p.add_argument("--report", type=Path, required=True)
    a = p.parse_args()
    expected = json.loads(a.manifest.read_text(encoding="utf-8"))["files"]
    db = Database(a.msi.resolve())
    checks = {}
    try:
        tables = {r[0] for r in db.rows("SELECT `Name` FROM `_Tables`")}
        properties = dict(db.rows("SELECT `Property`, `Value` FROM `Property`"))
        files = db.rows("SELECT `File`, `Component_`, `FileName`, `FileSize` FROM `File`")
        components = {r[0]: r[1:] for r in db.rows("SELECT `Component`, `Attributes`, `KeyPath` FROM `Component`")}
        registry = {r[0]: r[1:] for r in db.rows("SELECT `Registry`, `Root`, `Key`, `Name` FROM `Registry`")}
        custom = db.rows("SELECT `Action`, `Type`, `Source`, `Target` FROM `CustomAction`") if "CustomAction" in tables else []
        sequence = {r[0]: r[1:] for r in db.rows("SELECT `Action`, `Condition`, `Sequence` FROM `InstallExecuteSequence`")}
        features = db.rows("SELECT `Feature`, `Feature_Parent`, `Level` FROM `Feature`")
        shortcuts = db.rows("SELECT `Shortcut`, `Target`, `Arguments` FROM `Shortcut`")
        upgrade = db.rows("SELECT `UpgradeCode`, `VersionMin`, `VersionMax`, `Attributes`, `ActionProperty` FROM `Upgrade`")
        template = summary_template(a.msi.resolve())
        checks["x64Template"] = template.split(";")[0].lower() == "x64"
        checks["selectableApplications"] = {"Studio", "Reporter", "StudioMenu", "ReporterMenu",
                                             "StudioDesktop", "ReporterDesktop"} <= {r[0] for r in features}
        checks["desktopOptIn"] = all(r[2] == "2" for r in features if r[0] in ("StudioDesktop", "ReporterDesktop"))
        folder = "[ContextSpoolMSITestFolder]" if "ContextSpoolMSITestFolder" in str(shortcuts) else "[ContextSpoolFolder]"
        checks["fourLocalShortcuts"] = len(shortcuts) == 4 and all(
            r[1] == folder + "runtime\\dotnet.exe" and r[2].startswith('"' + folder) for r in shortcuts)
        checks["upgradeFamily"] = bool(upgrade) and all(r[0].upper() == properties["UpgradeCode"].upper() for r in upgrade)
        checks["transactionalUpgradeSequence"] = (
            int(sequence["InstallInitialize"][1]) < int(sequence["RemoveExistingProducts"][1]) <
            int(sequence["InstallFinalize"][1]))
        checks["perUser"] = not properties.get("ALLUSERS")
        checks["fileCount"] = len(files) == len(expected)
        checks["uniqueComponentGuids"] = len({r[0] for r in db.rows("SELECT `ComponentId` FROM `Component`")}) == len(components)
        checks["fileComponentsHave64BitHKCUKeypaths"] = all(
            int(components[r[1]][0]) & 256 and int(components[r[1]][0]) & 4
            and registry[components[r[1]][1]][0] == "1" for r in files)
        checks["noCustomActionsInExecuteSequence"] = not any(r[0] in sequence for r in custom)
        checks["noRecursiveRemovalPatterns"] = True
        # RemoveFile rows authored here must be empty-directory removals only.
        if "RemoveFile" in tables:
            checks["noRecursiveRemovalPatterns"] = all(
                r[0] == "" for r in db.rows("SELECT `FileName` FROM `RemoveFile`"))
        media = db.rows("SELECT `Cabinet` FROM `Media`")
        checks["singleEmbeddedCabinet"] = len(media) == 1 and media[0][0].startswith("#")
        checks["rollbackNotDisabled"] = not any("DisableRollback" in str(x) for x in sequence)
        # WiX file identifiers are deterministic hashes of the manifest-relative path.
        id_to_name = {"F" + hashlib.sha256(n.encode()).hexdigest()[:28]: n for n in expected}
        checks["fileIdsMatchManifest"] = {r[0] for r in files} == set(id_to_name)
        with tempfile.TemporaryDirectory(prefix="contextspool-cab-verify-") as temp:
            root = Path(temp)
            cab, extracted = root / "payload.cab", root / "files"
            extracted.mkdir()
            db.save_stream(media[0][0][1:], cab)
            subprocess.run(["expand.exe", "-F:*", str(cab), str(extracted)], check=True,
                           capture_output=True, text=True)
            extracted_files = {f.name: f for f in extracted.iterdir() if f.is_file()}
            checks["cabinetFileSet"] = set(extracted_files) == set(id_to_name)
            mismatches = [name for fid, name in id_to_name.items()
                          if fid not in extracted_files or sha(extracted_files[fid]) != expected[name]]
            checks["embeddedPayloadHashes"] = not mismatches
        report = {"msiSha256": sha(a.msi), "fileCount": len(files), "checks": checks,
                  "summaryTemplate": template, "features": features, "shortcuts": shortcuts, "upgrade": upgrade,
                  "customActions": custom, "executeSequenceCustomActions": [r for r in custom if r[0] in sequence],
                  "properties": {k: properties.get(k) for k in ("ProductCode", "ProductVersion", "UpgradeCode",
                      "ALLUSERS", "CONTEXTSPOOL_BUILD_ID", "CONTEXTSPOOL_PAYLOAD_ID")},
                  "payloadMismatches": mismatches}
    finally:
        close(db.handle)
    a.report.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report, indent=2))
    if not all(checks.values()):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
