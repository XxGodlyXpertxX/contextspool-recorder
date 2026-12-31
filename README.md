<p align="center"><img src="docs/branding/readme-banner.png" alt="ContextSpool — offline-first application flight recorder" width="900"></p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="docs/translations/fa/README.md">فارسی</a> ·
  <a href="docs/translations/es/README.md">Español</a> ·
  <a href="docs/translations/zh-Hans/README.md">简体中文</a> ·
  <a href="docs/translations/ru/README.md">Русский</a> ·
  <a href="docs/translations/ar/README.md">العربية</a> ·
  <a href="docs/translations/de/README.md">Deutsch</a> ·
  <a href="docs/translations/fr/README.md">Français</a> ·
  <a href="docs/translations/pt-BR/README.md">Português</a> ·
  <a href="docs/translations/ja/README.md">日本語</a> ·
  <a href="docs/translations/ko/README.md">한국어</a> ·
  <a href="docs/translations/tr/README.md">Türkçe</a>
</p>
<p align="center">
  <img src="docs/branding/source-badge.svg" alt="Distribution: source">
  <img src="docs/branding/platform-badge.svg" alt="Desktop target: Windows x64">
  <img src="docs/branding/license-badge.svg" alt="License: Apache-2.0">
</p>

<p align="center">
  <a href="#installation">⚙ Installation</a> ·
  <a href="#launching">▶ Launching</a> ·
  <a href="#sample-usage">Sample usage</a> ·
  <a href="#updating">Updating</a> ·
  <a href="#uninstalling">Uninstalling</a> ·
  <a href="#sdk-integration">SDK integration</a><br>
  <a href="#studio">Studio</a> ·
  <a href="#reporter">Reporter</a> ·
  <a href="#design-and-project-status">Architecture</a>
</p>

# ContextSpool

An offline-first application flight recorder. Capture bounded, structured events, review a snapshot with the user, and inspect the exported bundle in Studio.

## Installation

The desktop source build targets Windows x64. You need Git and access to the repository. Run these commands in PowerShell.

**Clone the source**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Enter the checkout**

```powershell
cd contextspool-publication
```

**Build and install locally**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

Setup checks the toolchain, source hashes and available disk space. It offers to install missing prerequisites through winget and asks for consent for each dependency.

**Use manually installed dependencies instead**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>CMD, prerequisites and setup options</summary>

In 64-bit CMD, after cloning and entering the checkout

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

The build requires Rust 1.89+ with the x64 MSVC toolchain, Cargo, Visual Studio C++ Build Tools, the Windows SDK, and .NET SDKs 8 and 10. Python 3.11+ is used by optional validation scripts. Dependency installation prompts for consent and uses vendor installers. PowerShell execution policies remain in effect.

**Check without building**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

See the [installation guide](docs/INSTALLATION.md) for custom locations and interrupted builds.

</details>

## Launching

Run these commands from the source checkout after setup. The launcher selects the latest completed default source installation.

**Launch Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Sample usage

Open the bundled synthetic report in Studio.

**Open the synthetic sample report**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Updating

Update the checkout and build a separate source installation.

**Update the source**

```powershell
git pull --ff-only
```

**Build a new installation**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Uninstalling

Close Studio first. Preview removal before deleting the latest source installation.

**Preview removal**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Remove the latest source installation**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

Close Studio before removal. Changed and added files are preserved. Existing installations and user reports are kept during upgrades. See [installation and recovery](docs/INSTALLATION.md) for custom paths.

## Why I created ContextSpool

I wanted a practical way to see what happened just before a desktop application failed, and to let the person using it review the diagnostic context before sharing it. Searching long text logs can be slow, and a full log may contain more than the investigation needs.

ContextSpool keeps a bounded history of structured events. Applications choose the codes, severity and integer values; Studio lets developers inspect the sequence, and Reporter helps users review a snapshot before exporting it. Text logs still have a place for detailed messages. ContextSpool adds a compact, local view of the events around a problem. Labels and values can still be sensitive, so review them before sharing.

## From recording to inspection

1. **Record** application events through the Rust SDK or versioned C ABI. The bounded queue can drop or reject events under pressure.
2. **Review** an immutable snapshot in the host application or with the embeddable Reporter control.
3. **Export** only after the user approves that snapshot and chooses a new local ZIP destination.
4. **Inspect** the bundle read-only in Studio. Verify payload consistency, select sessions and explore events.

![Local recording, review, export and inspection](docs/branding/architecture.png)

The [workflow demonstration](docs/tutorials/images/contextspool-workflow.gif) uses synthetic data. The [sample bundle](docs/tutorials/sample-synthetic.zip) can be opened directly in Studio.

## Studio

Studio opens local bundles read-only. Its overview summarizes retained events, severity and recording counters. Select a session or inspect all sessions, then select a density interval to move into the event view.

![Studio overview with numbered controls](docs/tutorials/images/studio-overview-dark-annotated.png)

1. The top bar shows offline status and provides **Open bundle**.
2. Collapse the session navigation pane.
3. Review retained events, warnings, errors and session counts.
4. Select an interval in the event-density chart. Each bucket is colored by its highest severity.
5. Check the application and other report metadata in the summary.

### Explore events

Search or filter by severity and kind, navigate failures and inspect exact event values. The inspector provides structured fields and the original JSON.

![Studio event explorer with numbered controls](docs/tutorials/images/studio-events-dark-annotated.png)

1. Search events and apply level or kind filters; reset clears the filters.
2. Read the density chart and severity legend.
3. Move between failures or show nearby context; the selector controls the context size.
4. Select a table row to inspect that event.
5. Switch between the inspector's Details and Raw JSON views.

### Inspect bundle contents

Report details show the supplied manifest, payload hashes and data declarations. Matching hashes establish consistency with the manifest and cannot authenticate the sender.

![Studio report details with numbered controls](docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Read the payload verification result.
2. Review file sizes, hashes and verification status.
3. Check report metadata and declared data disclosures.
4. Switch between manifest, events, timeline and statistics.
5. Inspect or search the text preview and use the copy controls.

## Reporter

Reporter is a host-integrated review control. It shows the exact snapshot, offers event, statistics and raw-data views, and requires a local destination and explicit consent before export. No upload happens automatically.

![Reporter review with numbered controls](docs/tutorials/images/reporter-dark-annotated.png)

1. Read the included-data disclosure and report summary.
2. Review the tabs and event filters.
3. Browse for a new local ZIP destination.
4. Confirm that you reviewed this snapshot.
5. Export the approved report or cancel.

<details>
<summary>Light theme previews</summary>

![Studio overview in light theme](docs/screenshots/light/studio-overview-light.png)

![Studio event inspector in light theme](docs/screenshots/light/studio-events-light.png)

![Reporter in light theme](docs/screenshots/light/reporter-light.png)
</details>

## SDK integration

The SDK works without WPF. The [interop guide](INTEROP.md) covers Rust, C, C++ and C# examples, native library setup and handle ownership.

**Record a Rust example**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

Queue acceptance does not guarantee persistence. Check status and counters, and shut down the recorder explicitly to observe durability errors. See the [SDK guide](docs/tutorials/SDK.md) and [desktop integration guide](docs/DESKTOP.md).

**Create a local managed SDK package**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

This requires a completed source installation and creates a local NuGet package with checksums. See [SDK packaging](docs/SDK-PACKAGING.md) for consumption instructions.

## Build from source manually

See the [build guide](docs/BUILD.md) for toolchain versions, native and desktop builds, and validation commands. This repository provides source installation. The unqualified MSI and portable binaries are not distributed here.

## Design and project status

The [architecture](ARCHITECTURE.md) covers bounded storage, rotation, synchronization and snapshot ownership. The [UI architecture](UI_ARCHITECTURE.md) describes the desktop layers and data contract. Reports are unencrypted, and application labels and numeric values can contain sensitive information. Review them before sharing.

The [changelog](CHANGELOG.md) and [roadmap](ROADMAP.md) describe the source candidate and planned work. [Qualification notes](docs/QUALIFICATION.md) distinguish prior results from outstanding checks. Independent review and protected Windows 11 installer testing remain open.

## Contributing and security

GodlyXpert maintains ContextSpool. Read [CONTRIBUTING.md](CONTRIBUTING.md) for checks and submission guidance. Report vulnerabilities privately using the route in [SECURITY.md](SECURITY.md); do not attach real diagnostic bundles to public issues.

Original ContextSpool source code is licensed under Apache-2.0. See [LICENSE](LICENSE), [NOTICE.md](NOTICE.md) and [dependency notices](docs/DEPENDENCIES.md). Branding and screenshots remain subject to owner approval.

## Translations

English is the authoritative version. Translation updates and revision tracking are documented in the [translation guide](docs/translations/README.md).

<p align="center">
  <a href="README.md">English</a> ·
  <a href="docs/translations/fa/README.md">فارسی</a> ·
  <a href="docs/translations/es/README.md">Español</a> ·
  <a href="docs/translations/zh-Hans/README.md">简体中文</a> ·
  <a href="docs/translations/ru/README.md">Русский</a> ·
  <a href="docs/translations/ar/README.md">العربية</a> ·
  <a href="docs/translations/de/README.md">Deutsch</a> ·
  <a href="docs/translations/fr/README.md">Français</a> ·
  <a href="docs/translations/pt-BR/README.md">Português</a> ·
  <a href="docs/translations/ja/README.md">日本語</a> ·
  <a href="docs/translations/ko/README.md">한국어</a> ·
  <a href="docs/translations/tr/README.md">Türkçe</a>
</p>
