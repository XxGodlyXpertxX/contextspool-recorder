# MSI authoring

The WiX source describes a per-user Windows x64 MSI with selectable Studio and Reporter features and optional shortcuts. Windows Installer handles standard install, repair, upgrade and removal. The authoring uses no custom executable actions. A fixed UpgradeCode identifies the product family. Increment the three-part version for a new release and review component rules before changing payload layout.

## Build inputs

Use Python 3.11+, WiX CLI 7.0.1 and the matching WixToolset.UI.wixext extension. Review the [WiX licensing terms](https://docs.firegiant.com/wix/osmf/) before accepting the binary EULA. The CLI and extension are not redistributed here.

Prepare a reviewed Windows x64 payload in four directories named `Studio`, `Reporter`, `runtime` and `Notices`. The Studio and Reporter directories contain their framework-dependent published outputs, including `ContextSpool.Studio.dll` and `ContextSpool.Demo.dll` respectively. The runtime directory contains the matching official .NET x64 runtime, including `dotnet.exe` and its host/shared files. Include all applicable runtime and dependency notices. Build the native library first so the desktop publish outputs contain it. See [build guide](../../docs/BUILD.md).

Generate a JSON manifest with a `files` object mapping each relative forward-slash path to its lowercase SHA-256.

```powershell
python installer/msi/make-manifest.py --payload <payload-directory> --output <new-manifest.json>
```

Independently review this inventory before building. The generator rejects missing, extra, redirected and changed payload files. Keep the manifest outside the payload directory.

```powershell
python installer/msi/build.py --payload <payload-directory> --manifest <manifest.json> --wix <wix.exe> --ui-extension <WixToolset.UI.wixext.dll> --version 0.1.0 --output <new-candidate.msi> --accept-wix7-eula
python installer/msi/validate-msi.py --msi <new-candidate.msi> --manifest <manifest.json> --report <new-report.json>
wix msi validate <new-candidate.msi> -acceptEula wix7
```

Replace angle-bracket arguments with local paths. The output must be new. The static validator reads the MSI database and cabinet without installing. ICE91 may be reported for the intentional per-user scope.

Standard MSI operations do not prove resistance to same-user filesystem redirection or every interrupted operation. An authored filename may be replaced or removed during maintenance. Legacy installations require a separately reviewed migration procedure. Protected Windows 11 runtime qualification and independent review remain required before binary distribution.
