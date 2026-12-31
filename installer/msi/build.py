"""Build only the MSI from an already qualified payload. Python 3.11+."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import tempfile
import uuid

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
NAMESPACE = uuid.UUID("7c3d1081-0a17-4bb9-9df3-993e55cf2588")
WIX_VERSION = "7.0.1"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--payload", type=Path, required=True)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--wix", type=Path, required=True)
    parser.add_argument("--ui-extension", type=Path, required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--accept-wix7-eula", action="store_true")
    args = parser.parse_args()
    if not args.accept_wix7_eula:
        parser.error("Read the WiX v7 OSMF EULA and explicitly pass --accept-wix7-eula if eligible.")
    if not re.fullmatch(r"\d+\.\d+\.\d+", args.version):
        parser.error("MSI version must have exactly three numeric fields.")
    major, minor, build = map(int, args.version.split("."))
    if major > 255 or minor > 255 or build > 65535:
        parser.error("MSI version exceeds Windows Installer limits.")
    wix = str(args.wix.resolve())
    actual = subprocess.check_output([wix, "--version"], text=True).strip()
    if not actual.startswith(WIX_VERSION + "+"):
        parser.error(f"Expected WiX {WIX_VERSION}, found {actual}")
    output = args.output.resolve()
    if output.exists():
        parser.error("Output already exists; choose a new candidate path.")
    output.parent.mkdir(parents=True, exist_ok=True)
    manifest = args.manifest.resolve()
    payload_id = hashlib.sha256(manifest.read_bytes()).hexdigest()
    digest = hashlib.sha256()
    for path in sorted([HERE / "package.wxs", HERE / "generate-payload.py", HERE / "build.py",
                        *(HERE / "assets").iterdir()], key=lambda p: p.as_posix()):
        digest.update(path.relative_to(HERE).as_posix().encode() + b"\0" + path.read_bytes())
    digest.update(args.version.encode() + b"\0" + payload_id.encode())
    build_id = digest.hexdigest()
    product_code = "{" + str(uuid.uuid5(NAMESPACE, "product:win-x64:" + args.version)).upper() + "}"
    with tempfile.TemporaryDirectory(prefix="contextspool-msi-") as temp:
        generated = Path(temp) / "payload.wxs"
        subprocess.run([__import__("sys").executable, str(HERE / "generate-payload.py"),
                        "--payload", str(args.payload.resolve()), "--manifest", str(manifest),
                        "--output", str(generated)], check=True)
        subprocess.run([wix, "build", str(HERE / "package.wxs"), str(generated),
                        "-arch", "x64", "-ext", str(args.ui_extension.resolve()),
                        "-acceptEula", "wix7", "-pdbtype", "none", "-dcl", "high",
                        "-intermediatefolder", temp,
                        "-d", "ProductVersion=" + args.version, "-d", "ProductCode=" + product_code,
                        "-d", "BuildIdentity=" + build_id, "-d", "PayloadIdentity=" + payload_id,
                        "-d", "PayloadRoot=" + str(args.payload.resolve()),
                        "-d", "AssetRoot=" + str(HERE / "assets"), "-o", str(output)], check=True)
    print(json.dumps({"version": args.version, "productCode": product_code, "buildIdentity": build_id,
                      "payloadManifestSha256": payload_id, "msiSha256": hashlib.sha256(output.read_bytes()).hexdigest(),
                      "wixVersion": actual}, indent=2))


if __name__ == "__main__":
    main()
