# Source installation

ContextSpool builds locally on Windows x64. The [README quick start](../README.md#installation) covers cloning and setup. Use the sample launcher to open the synthetic report. The source method does not register an Installed Apps entry or install the deferred MSI.

## Requirements and checks

Use 64-bit PowerShell, Git, Rust 1.89+ with the x64 MSVC toolchain and Cargo, Visual Studio C++ Build Tools with the Windows SDK, and .NET SDKs 8 and 10. Python 3.11+ is needed for optional repository validation scripts. Dependency restore contacts configured package feeds.

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

The check validates source SHA-256 entries and available disk space as well as prerequisites. The reserve is 6 GiB plus twice the source size. Build caches and package feeds can require more space. Checksums establish consistency with the checkout manifest; verify the source revision through a trusted channel.

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing -OpenSample
```

Each missing dependency requires a YES response before winget runs. Review vendor prompts and terms. Existing incompatible Rust installations need manual correction. A new shell or restart may be needed. Setup does not change PowerShell execution policy.

## Repeat runs and recovery

Setup reuses a completed installation with the same source manifest when its recorded files still match. Use -Reinstall to create a separate build. The default root is Local AppData\ContextSpool\SourceBuilds. Use -InstallRoot for an absolute local directory outside the checkout.

A build journal identifies incomplete attempts. Setup preserves interrupted builds and starts a new directory on retry. To move an inactive incomplete build aside without deleting it, run `.\scripts\Recover-ContextSpool.ps1 -WhatIf` and then `.\scripts\Recover-ContextSpool.ps1`. Recovery refuses an active build lock. Inspect recovered files before removing them manually. A failed build does not replace a working installation. No automatic cleanup removes unknown data.

## Launch and upgrade

```powershell
.\scripts\Start-ContextSpool.ps1
.\scripts\Start-ContextSpool.ps1 -OpenSample
git pull --ff-only
if ($LASTEXITCODE) { throw 'Source update failed.' }
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

The launcher selects the latest completed default installation. For a custom root, use -InstallationPath with the directory printed by setup. Upgrades build a separate installation and preserve the previous one.

## Removal

Close Studio first. Preview removal, then review the confirmation.

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
.\scripts\Remove-ContextSpool.ps1
```

Removal checks the installed inventory and deletes only files that still match. Changed and added files remain, along with the records needed for inspection. Reports and Studio preferences outside the installation are untouched. Use -InstallationPath to select a specific completed installation. Incomplete builds require manual inspection and removal.

## Manual builds

See the [build guide](BUILD.md) for native and desktop commands, and [SDK packaging](SDK-PACKAGING.md) for local packages. Binary distribution remains deferred.
