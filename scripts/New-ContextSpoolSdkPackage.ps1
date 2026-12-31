#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess)]
param([string]$InstallationPath,[string]$OutputRoot=(Join-Path $env:LOCALAPPDATA 'ContextSpool\Packages'))
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'ContextSpool.Setup.psm1') -Force
try {
    if (-not $InstallationPath) { $InstallationPath=Find-ContextSpoolInstallation }
    $root=Assert-ContextSpoolPath $InstallationPath
    $record=Get-Content -LiteralPath (Join-Path $root '.contextspool-source-install.json') -Raw | ConvertFrom-Json
    $native=Join-Path $root 'target\release\contextspool.dll'
    $sums=Join-Path $root '.contextspool-installed-sums.txt'
    if ($record.Method -ne 'source' -or (Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash -ne $record.InventorySha256 -or
        (Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash -ne $record.NativeSha256) { throw 'Source installation identity mismatch.' }
    $null=Test-ContextSpoolManifest $root (Join-Path $root 'SOURCE-SHA256SUMS.txt')
    $null=Assert-ContextSpoolSpace $OutputRoot 512MB
    $output=Join-Path (Assert-ContextSpoolPath $OutputRoot) ('ContextSpool-Sdk-'+$record.Version+'-'+[guid]::NewGuid().ToString('N'))
    if (-not $PSCmdlet.ShouldProcess($output,'Create a local, unpublished NuGet package')) { return }
    [IO.Directory]::CreateDirectory((Split-Path -Parent $output)) | Out-Null
    New-Item -ItemType Directory -Path $output | Out-Null
    Push-Location $root
    try {
        Invoke-ContextSpoolCommand dotnet @('pack','bindings/csharp/ContextSpool.csproj','-c','Release','--no-build','--no-restore',("-p:NativeLibraryPath="+$native),'-o',$output)
    } finally { Pop-Location }
    $packages=@(Get-ChildItem -LiteralPath $output -Filter '*.nupkg' -File)
    if ($packages.Count -ne 1) { throw 'Expected one NuGet package.' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
    try {
        $entry=$zip.GetEntry('runtimes/win-x64/native/contextspool.dll')
        if (-not $entry -or -not $zip.GetEntry('README.md') -or -not $zip.GetEntry('licenses/LICENSE')) { throw 'Package is missing native library or notices.' }
        $stream=$entry.Open(); $sha=[Security.Cryptography.SHA256]::Create()
        try { $hash=([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-','') } finally { $stream.Dispose(); $sha.Dispose() }
        if ($hash -ne $record.NativeSha256) { throw 'Packaged native library hash mismatch.' }
    } finally { $zip.Dispose() }
    $digest=(Get-FileHash -LiteralPath $packages[0].FullName -Algorithm SHA256).Hash
    Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Value "$digest  $($packages[0].Name)" -Encoding UTF8
    Write-Host "Verified local package: $($packages[0].FullName)"
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
