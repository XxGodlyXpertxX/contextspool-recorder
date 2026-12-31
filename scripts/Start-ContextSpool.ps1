#Requires -Version 5.1
[CmdletBinding()]
param([string]$InstallationPath,[switch]$OpenSample)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'ContextSpool.Setup.psm1') -Force
try {
    if (-not $InstallationPath) { $InstallationPath=Find-ContextSpoolInstallation }
    $root=Assert-ContextSpoolPath $InstallationPath
    if (-not (Test-Path -LiteralPath (Join-Path $root '.contextspool-source-install.json') -PathType Leaf)) { throw 'Select a completed source installation.' }
    $record=Get-Content -LiteralPath (Join-Path $root '.contextspool-source-install.json') -Raw | ConvertFrom-Json
    $sums=Join-Path $root '.contextspool-installed-sums.txt'
    if ($record.Method -ne 'source' -or (Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash -ne $record.InventorySha256) { throw 'Installation record mismatch.' }
    $exe=Join-Path $root 'desktop\ContextSpool.Studio\bin\Release\net10.0-windows\ContextSpool.Studio.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Studio executable is missing.' }
    $native=Join-Path (Split-Path -Parent $exe) 'contextspool.dll'
    if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $record.StudioSha256 -or
        (Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash -ne $record.NativeSha256) { throw 'Studio files no longer match the installation.' }
    if ($OpenSample) {
        $sample=Join-Path $root 'docs\tutorials\sample-synthetic.zip'
        if (-not (Test-Path -LiteralPath $sample -PathType Leaf)) { throw 'Synthetic sample is missing.' }
        $entry=@(Read-ContextSpoolManifest (Join-Path $root 'SOURCE-SHA256SUMS.txt') | Where-Object Path -eq 'docs/tutorials/sample-synthetic.zip')
        if ($entry.Count -ne 1 -or (Get-FileHash -LiteralPath $sample -Algorithm SHA256).Hash -ne $entry[0].Hash) { throw 'Sample checksum mismatch.' }
        Start-Process -FilePath $exe -ArgumentList @('--open', ('"' + $sample + '"'))
    } else { Start-Process -FilePath $exe }
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
