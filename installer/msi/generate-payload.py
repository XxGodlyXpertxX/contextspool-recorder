"""Generate declarative WiX components from the qualified payload manifest."""
import argparse
import hashlib
import json
import pathlib
import stat
import uuid
import xml.etree.ElementTree as ET

NS = "http://wixtoolset.org/schemas/v4/wxs"
NAMESPACE = uuid.UUID("7c3d1081-0a17-4bb9-9df3-993e55cf2588")
ET.register_namespace("", NS)


def element(parent, tag, **attrs):
    return ET.SubElement(parent, f"{{{NS}}}{tag}", attrs)


def identifier(prefix, value):
    return prefix + hashlib.sha256(value.encode("utf-8")).hexdigest()[:28]


def guid(value):
    return "{" + str(uuid.uuid5(NAMESPACE, value)).upper() + "}"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--payload", type=pathlib.Path, required=True)
    parser.add_argument("--manifest", type=pathlib.Path, required=True)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    args = parser.parse_args()
    manifest = json.loads(args.manifest.read_text(encoding="utf-8"))["files"]
    root = args.payload.resolve()
    if args.payload.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise ValueError("Payload root is redirected")
    actual = set()
    for path in root.rglob("*"):
        if path.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f"Redirected payload entry: {path}")
        if path.is_file():
            actual.add(path.relative_to(root).as_posix())
    if actual != set(manifest):
        raise ValueError("Payload file set differs from the qualified manifest")
    for name, expected in manifest.items():
        parts = pathlib.PurePosixPath(name).parts
        if not parts or parts[0] not in ("Studio", "Reporter", "runtime", "Notices") or ".." in parts:
            raise ValueError(f"Invalid payload path: {name}")
        if hashlib.file_digest((root / name).open("rb"), "sha256").hexdigest() != expected:
            raise ValueError(f"Payload hash mismatch: {name}")
    wix = ET.Element(f"{{{NS}}}Wix")
    fragment = element(wix, "Fragment")
    directory_root = element(fragment, "DirectoryRef", Id="ContextSpoolFolder")
    dirs = {"": directory_root}
    dir_ids = {"": "ContextSpoolFolder"}
    groups = {name: element(fragment, "ComponentGroup", Id=name + "Files")
              for name in ("Core", "Studio", "Reporter")}
    removed = set()
    for name in sorted(manifest):
        parts = name.split("/")
        parent = ""
        for part in parts[:-1]:
            current = f"{parent}/{part}".lstrip("/")
            if current not in dirs:
                dir_ids[current] = identifier("D", current)
                dirs[current] = element(dirs[parent], "Directory", Id=dir_ids[current], Name=part)
            parent = current
        group = parts[0] if parts[0] in ("Studio", "Reporter") else "Core"
        cid, fid = identifier("C", name), identifier("F", name)
        component = element(fragment, "Component", Id=cid, Directory=dir_ids[parent],
                            Guid=guid("file:" + name), Bitness="always64")
        element(component, "File", Id=fid, Source="$(var.PayloadRoot)\\" + name.replace("/", "\\"),
                KeyPath="no")
        element(component, "RegistryValue", Root="HKCU",
                Key="Software\\ContextSpool\\Installer\\Components",
                Name=cid, Type="integer", Value="1", KeyPath="yes")
        if parent not in removed:
            element(component, "RemoveFolder", Id=identifier("R", parent), Directory=dir_ids[parent], On="uninstall")
            removed.add(parent)
        element(groups[group], "ComponentRef", Id=cid)
    cleanup = element(fragment, "Component", Id="EmptyFolderCleanup", Directory="ContextSpoolFolder",
                      Guid=guid("empty-folder-cleanup"), Bitness="always64")
    element(cleanup, "RegistryValue", Root="HKCU", Key="Software\\ContextSpool\\Installer\\Components",
            Name="EmptyFolderCleanup", Type="integer", Value="1", KeyPath="yes")
    for directory in sorted(set(dir_ids) - removed):
        element(cleanup, "RemoveFolder", Id=identifier("R", directory), Directory=dir_ids[directory], On="uninstall")
    element(groups["Core"], "ComponentRef", Id="EmptyFolderCleanup")
    for app, dll in (("Studio", "ContextSpool.Studio.dll"), ("Reporter", "ContextSpool.Demo.dll")):
        for location, directory in (("Menu", "ProgramMenuFolder"), ("Desktop", "DesktopFolder")):
            cid = app + location + "Link"
            component = element(fragment, "Component", Id=cid, Directory=directory,
                                Guid=guid("shortcut:" + cid), Bitness="always64")
            element(component, "Shortcut", Id=cid + "Shortcut", Name="ContextSpool " + app,
                    Target="[ContextSpoolFolder]runtime\\dotnet.exe",
                    Arguments='"[ContextSpoolFolder]' + app + "\\" + dll + '"',
                    WorkingDirectory=dir_ids[app], Icon="ContextSpoolIcon",
                    Description="Open ContextSpool " + app)
            element(component, "RegistryValue", Root="HKCU",
                    Key="Software\\ContextSpool\\Installer\\Shortcuts",
                    Name=cid, Type="integer", Value="1", KeyPath="yes")
    ET.indent(wix)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    ET.ElementTree(wix).write(args.output, encoding="utf-8", xml_declaration=True)


if __name__ == "__main__":
    main()
