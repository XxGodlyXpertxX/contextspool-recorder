"""Run the managed source smoke test on the supported .NET 10 host."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
SDK_SCOPE = ROOT / "desktop"
env = dict(os.environ, DOTNET_ROLL_FORWARD="LatestPatch")
version = subprocess.check_output(["dotnet", "--version"], cwd=SDK_SCOPE, env=env, text=True).strip()
if not version.startswith("10."):
    raise SystemExit("A .NET 10 SDK is required.")
runtimes = subprocess.check_output(["dotnet", "--list-runtimes"], cwd=SDK_SCOPE, env=env, text=True)
patches = re.findall(r"^Microsoft\.NETCore\.App (10\.\d+\.\d+) ", runtimes, re.M)
if not patches:
    raise SystemExit("A supported .NET 10 runtime is required.")
runtime = max(patches, key=lambda v: tuple(map(int, v.split("."))))
native = ROOT / "target/release/contextspool.dll"
if not native.is_file():
    raise SystemExit("Build the release native library first.")
with tempfile.TemporaryDirectory(prefix="contextspool-managed-host-") as temp:
    root = Path(temp)
    output = root / "build"
    subprocess.run(["dotnet", "build", str(ROOT / "tests/interop/ManagedSmoke.csproj"),
        "-c", "Release", "-p:UseSharedCompilation=false",
        "-nodeReuse:false", "-o", str(output)], cwd=SDK_SCOPE, env=env, check=True)
    shutil.copy2(native, output / native.name)
    subprocess.run(["dotnet", "exec", "--fx-version", runtime, str(output / "ManagedSmoke.dll"), str(root / "store"),
        str(root / "report.zip")], cwd=SDK_SCOPE, env=env, check=True)
