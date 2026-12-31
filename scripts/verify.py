"""Run Windows qualification checks and retain sanitized logs."""
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
evidence = root / "evidence"
evidence.mkdir(exist_ok=True)
def sanitize(s):
    s = s.replace(str(root), "<workspace>")
    s = re.sub(r"(?i)[a-z]:\\Users\\[^\\\s]+", "<user-home>", s)
    return s
checks = [
    ("format", ["cargo", "fmt", "--check"]),
    ("lint", ["cargo", "clippy", "--locked", "--all-targets", "--", "-D", "warnings"]),
    ("tests", ["cargo", "test", "--locked", "--", "--nocapture"]),
    ("interop-build", ["cmd", "/c", "scripts\\build-interop.cmd"]),
    ("abi", ["python", "scripts/test-abi.py", "--dll", "target/release/contextspool.dll",
             "--out", "evidence/abi.json"]),
]
results = []
logs = []
for name, cmd in checks:
    p = subprocess.run(cmd, cwd=root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                       text=True, errors="replace")
    logs.append("=== " + name + " ===\n" + sanitize(p.stdout))
    results.append({"check": name, "exit": p.returncode})
    if p.returncode:
        break
if all(r["exit"] == 0 for r in results):
    with tempfile.TemporaryDirectory(prefix="cs-interop-") as td:
        for name in ("example-c", "example-csharp"):
            p = subprocess.run([str(root / "target/interop" / (name + ".exe")), str(Path(td)/name)],
                               cwd=root, capture_output=True, text=True, errors="replace")
            results.append({"check": name, "exit": p.returncode})
            logs.append("=== " + name + " ===\n" + sanitize(p.stdout + p.stderr))
        p = subprocess.run([str(root / "target/interop/managed-smoke.exe"),
                            str(Path(td)/"managed"), str(Path(td)/"report.zip")],
                           cwd=root, capture_output=True, text=True, errors="replace")
        results.append({"check": "managed-snapshot", "exit": p.returncode})
        logs.append("=== managed-snapshot ===\n" + sanitize(p.stdout + p.stderr))
(evidence / "verification.txt").write_text("\n".join(logs), encoding="utf8")
(evidence / "verification.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")
if any(r["exit"] for r in results):
    raise SystemExit(1)
