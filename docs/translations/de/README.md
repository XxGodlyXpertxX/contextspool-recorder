<p align="center"><img src="../../../docs/branding/readme-banner.png" alt="ContextSpool" width="900"></p>

<p align="center">
  <a href="../../../README.md">English</a> ·
  <a href="../fa/README.md">فارسی</a> ·
  <a href="../es/README.md">Español</a> ·
  <a href="../zh-Hans/README.md">简体中文</a> ·
  <a href="../ru/README.md">Русский</a> ·
  <a href="../ar/README.md">العربية</a> ·
  <a href="../de/README.md">Deutsch</a> ·
  <a href="../fr/README.md">Français</a> ·
  <a href="../pt-BR/README.md">Português</a> ·
  <a href="../ja/README.md">日本語</a> ·
  <a href="../ko/README.md">한국어</a> ·
  <a href="../tr/README.md">Türkçe</a>
</p>

<p align="center">
  <img src="../../../docs/branding/source-badge.svg" alt="Source">
  <img src="../../../docs/branding/platform-badge.svg" alt="Windows x64">
  <img src="../../../docs/branding/license-badge.svg" alt="Apache-2.0">
</p>

# ContextSpool

Ein Offline-Flugschreiber für Anwendungen. Zeichnen Sie strukturierte Ereignisse begrenzt auf, prüfen Sie einen Snapshot mit dem Benutzer und öffnen Sie das exportierte Paket in Studio.

## Installation

Der Desktop-Build richtet sich an Windows x64. Sie benötigen Git und Zugriff auf dieses Repository. Führen Sie die Befehle in PowerShell aus.

**Quellcode klonen**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Repository öffnen**

```powershell
cd contextspool-publication
```

**Lokal bauen und installieren**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

Das Setup prüft Werkzeuge, Quellcode-Hashes und freien Speicher. Für jede fehlende Abhängigkeit wird vor der Installation über winget um Zustimmung gebeten. Bei manueller Installation verwenden Sie die folgende Alternative.

**Manuell installierte Abhängigkeiten**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Voraussetzungen und CMD</summary>

Benötigt werden Rust 1.89+ mit MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK und .NET SDK 8 und 10. Python 3.11 dient optionalen Prüfungen. PowerShell-Ausführungsrichtlinien bleiben aktiv.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Ohne Build prüfen**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Installation](../../../docs/INSTALLATION.md)

</details>

## Starten

Führen Sie die Befehle nach dem Setup im Quellverzeichnis aus. Der Starter wählt die zuletzt abgeschlossene Standardinstallation.

**Studio starten**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Beispiel

Öffnen Sie den mitgelieferten synthetischen Bericht in Studio.

**Beispiel öffnen**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Aktualisieren

Aktualisieren Sie das Repository und erstellen Sie eine separate Installation. Vorhandene Installationen und Benutzerberichte bleiben erhalten.

**Quellcode aktualisieren**

```powershell
git pull --ff-only
```

**Neue Installation bauen**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Deinstallation

Schließen Sie Studio zuerst. Nur Dateien mit passenden Hashes werden entfernt; geänderte und hinzugefügte Dateien bleiben erhalten. Eigene Pfade und Wiederherstellung erläutert die Installationsanleitung.

**Entfernung prüfen**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Installation entfernen**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## Warum ich ContextSpool entwickelt habe

Ich wollte nachvollziehen können, was unmittelbar vor einem Fehler in einer Desktop-Anwendung passiert ist, und Nutzern die Möglichkeit geben, Diagnosedaten vor dem Teilen zu prüfen. Die Suche in langen Textprotokollen kostet Zeit und kann mehr Daten offenlegen als nötig.

ContextSpool hält einen begrenzten Verlauf strukturierter Ereignisse vor. Die Anwendung legt Codes, Schweregrade und Ganzzahlwerte fest. Studio zeigt die Reihenfolge, Reporter ermöglicht die Prüfung eines Snapshots vor dem Export. Textprotokolle bleiben für ausführliche Meldungen nützlich. Bezeichnungen und Werte können sensibel sein und sollten vor dem Teilen geprüft werden.

## Von der Aufzeichnung zur Prüfung

1. Zeichnen Sie Ereignisse über das Rust SDK oder die versionierte C ABI auf.
2. Prüfen Sie den unveränderlichen Snapshot in der Anwendung oder im Reporter.
3. Wählen Sie nach Zustimmung zu diesem Snapshot ein neues lokales ZIP-Ziel.
4. Öffnen Sie das Paket schreibgeschützt in Studio und prüfen Sie Hashes und Sitzungen.

![Architektur](../../../docs/branding/architecture.png)

Die Demonstration verwendet synthetische Daten. [Beispiel](../../../docs/tutorials/images/contextspool-workflow.gif) · [Beispiel öffnen](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio öffnet lokale Pakete schreibgeschützt. Die Übersicht zeigt Ereignisse, Schweregrade und Zähler. Wählen Sie ein Diagrammintervall zur Detailansicht.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. Die Leiste zeigt den Offline-Status und Open bundle.
2. Klappen Sie die Sitzungsnavigation ein.
3. Prüfen Sie Ereignisse, Warnungen, Fehler und Sitzungen.
4. Wählen Sie ein Intervall; die Farbe zeigt den höchsten Schweregrad.
5. Prüfen Sie Anwendungs- und Berichtsmetadaten.

### Ereignisse untersuchen

Suchen Sie Ereignisse, filtern Sie nach Schweregrad oder Typ und prüfen Sie Felder sowie Original-JSON.

![Ereignisse untersuchen](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Suchen und filtern Sie nach Stufe oder Typ; Reset löscht die Filter.
2. Lesen Sie Dichtekurve und Legende.
3. Wechseln Sie zwischen Fehlern oder zeigen Sie Kontext an; der Selektor bestimmt den Umfang.
4. Wählen Sie eine Zeile zur Prüfung.
5. Wechseln Sie zwischen Details und Raw JSON.

### Paketinhalt prüfen

Die Details zeigen Manifest, Hashes und Datenangaben. Übereinstimmende Hashes belegen Konsistenz und bestätigen keine Absenderidentität.

![Paketinhalt prüfen](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Lesen Sie das Prüfergebnis.
2. Prüfen Sie Dateigrößen, Hashes und Status.
3. Prüfen Sie Metadaten und Datenangaben.
4. Wechseln Sie zwischen Manifest, Ereignissen, Zeitachse und Statistik.
5. Suchen Sie in der Vorschau und nutzen Sie die Kopierfunktionen.

## Reporter

Reporter ist ein eingebettetes Steuerelement zur Prüfung mit Ereignis-, Statistik- und Rohdatenansicht. Vor dem Export sind ein lokales Ziel und ausdrückliche Zustimmung erforderlich. Es erfolgt kein automatischer Upload.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Lesen Sie Datenhinweise und Zusammenfassung.
2. Prüfen Sie Tabs und Filter.
3. Wählen Sie ein neues lokales ZIP-Ziel.
4. Bestätigen Sie die Prüfung des Snapshots.
5. Exportieren Sie den freigegebenen Bericht oder brechen Sie ab.

<details>
<summary>Helles Design</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## SDK-Integration

Das SDK funktioniert ohne WPF. Der Interop-Leitfaden enthält Beispiele für Rust, C, C++ und C#, native Einrichtung und Handle-Besitz. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Lokales SDK-Paket**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

Erstellen Sie nach der Quellinstallation ein lokales NuGet-Paket mit Prüfsummen. Der Paketleitfaden erklärt die Nutzung. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Manuell bauen

Der Build-Leitfaden nennt Toolversionen, native und Desktop-Builds sowie Prüfungen. Nicht qualifizierte MSI- und portable Binärdateien werden nicht verteilt. [BUILD.md](../../../docs/BUILD.md)

## Architektur

Die Architektur beschreibt begrenzte Speicherung, Rotation und Snapshot-Eigentum. Berichte sind unverschlüsselt; prüfen Sie Bezeichnungen und Werte vor dem Teilen. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

Die Qualifikationsnotizen trennen frühere Ergebnisse von offenen Prüfungen. Unabhängige Prüfung und geschützte Windows-11-Installertests stehen noch aus. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Mitwirken und Sicherheit

GodlyXpert pflegt das Projekt. Lesen Sie die Beitrags- und Sicherheitsrichtlinien. Keine echten Berichte an öffentliche Issues anhängen. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

Der eigene ContextSpool-Quellcode steht unter Apache-2.0. Beachten Sie die Lizenzhinweise der Abhängigkeiten. Marken und Screenshots bedürfen weiterhin der Zustimmung des Eigentümers. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Übersetzungen

<p align="center">
  <a href="../../../README.md">English</a> ·
  <a href="../fa/README.md">فارسی</a> ·
  <a href="../es/README.md">Español</a> ·
  <a href="../zh-Hans/README.md">简体中文</a> ·
  <a href="../ru/README.md">Русский</a> ·
  <a href="../ar/README.md">العربية</a> ·
  <a href="../de/README.md">Deutsch</a> ·
  <a href="../fr/README.md">Français</a> ·
  <a href="../pt-BR/README.md">Português</a> ·
  <a href="../ja/README.md">日本語</a> ·
  <a href="../ko/README.md">한국어</a> ·
  <a href="../tr/README.md">Türkçe</a>
</p>

<p>Englische Quelle: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Übersetzungsleitfaden](../../../docs/translations/README.md)</p>

