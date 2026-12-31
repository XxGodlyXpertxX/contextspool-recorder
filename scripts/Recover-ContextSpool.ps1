#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess,ConfirmImpact='High')]
param([string]$InstallationPath)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'ContextSpool.Setup.psm1') -Force
try {
    if (-not $InstallationPath) {
        $base=Join-Path $env:LOCALAPPDATA 'ContextSpool\SourceBuilds'
        $candidate=Get-ChildItem -LiteralPath $base -Directory -Filter 'ContextSpool-*' |
            Where-Object { -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -and
                (Test-Path -LiteralPath (Join-Path $_.FullName '.contextspool-build-state.json')) -and
                -not (Test-Path -LiteralPath (Join-Path $_.FullName '.contextspool-source-install.json')) } |
            Sort-Object CreationTimeUtc -Descending | Select-Object -First 1
        if (-not $candidate) { throw 'No incomplete default build found.' }
        $InstallationPath=$candidate.FullName
    }
    $root=Assert-ContextSpoolPath $InstallationPath
    $name=Split-Path -Leaf $root
    if ($name -notmatch '^ContextSpool-\d+\.\d+\.\d+-\d{8}-\d{6}-[a-f0-9]{8}$') { throw 'Invalid build directory name.' }
    $journal=Resolve-ContextSpoolFile $root '.contextspool-build-state.json'
    $marker=Resolve-ContextSpoolFile $root '.contextspool-source-install.json'
    if (-not (Test-Path -LiteralPath $journal -PathType Leaf) -or (Test-Path -LiteralPath $marker)) { throw 'Only incomplete builds can be moved.' }
    $lockPath=Resolve-ContextSpoolFile $root '.contextspool-build.lock'
    $lock=$null
    try {
        if (Test-Path -LiteralPath $lockPath) {
            $lock=[IO.File]::Open($lockPath,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
        }
        $destination=Join-Path (Split-Path -Parent $root) ('Recovered-'+$name+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
        if (-not $PSCmdlet.ShouldProcess($root,"Move incomplete build to $destination")) { return }
    } finally { if ($lock) { $lock.Dispose() } }
    [IO.Directory]::Move($root,$destination)
    Write-Host "Preserved incomplete build at $destination"
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
