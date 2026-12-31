#Requires -Version 5.1
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $repo 'scripts\ContextSpool.Setup.psm1') -Force
if (-not (Get-Command Find-ContextSpoolInstallation -Module ContextSpool.Setup -ErrorAction SilentlyContinue)) { throw 'Installation discovery was not exported.' }
function Assert-Test([bool]$Condition,[string]$Message) { if (-not $Condition) { throw $Message } }
function Assert-Fails([scriptblock]$Action,[string]$Message) {
    $failed=$false
    try { & $Action | Out-Null } catch { $failed=$true }
    Assert-Test $failed $Message
}
Assert-Test ((Get-ContextSpoolVersion 'rustc 1.89.2 (abc)') -eq [version]'1.89.2') 'Version parsing failed.'
Assert-Test ($null -eq (Get-ContextSpoolVersion 'unavailable')) 'Invalid version accepted.'
Assert-Test ((Get-ContextSpoolSpaceRequirement 1GB) -eq 8GB) 'Space estimate incorrect.'
Assert-Fails { Get-ContextSpoolSpaceRequirement -1 } 'Negative size accepted.'
Assert-Fails { Assert-ContextSpoolSpace $env:LOCALAPPDATA ([long]::MaxValue) } 'Insufficient space accepted.'
$base=Join-Path ([IO.Path]::GetTempPath()) ('ContextSpool-setup-test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $base | Out-Null
try {
    $src=Join-Path $base 'source'; $dst=Join-Path $base 'destination'
    New-Item -ItemType Directory -Path $src,$dst | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $src 'src') | Out-Null
    $file=Join-Path $src 'src\example.txt'
    Set-Content -LiteralPath $file -Value 'synthetic'
    $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $manifest=Join-Path $src 'SOURCE-SHA256SUMS.txt'
    Set-Content -LiteralPath $manifest -Value "$hash  src/example.txt"
    $null=Test-ContextSpoolManifest $src $manifest
    Copy-ContextSpoolSource $src $dst
    Assert-Test (Test-Path -LiteralPath (Join-Path $dst 'src\example.txt')) 'Verified source not copied.'
    Assert-Fails { Copy-ContextSpoolSource $src $dst } 'Nonempty destination accepted.'
    Assert-Fails { Copy-ContextSpoolSource $src (Join-Path $src 'nested') } 'Nested destination accepted.'
    Assert-Fails { Resolve-ContextSpoolFile $src '../outside' } 'Traversal accepted.'
    Assert-Fails { Resolve-ContextSpoolFile $src 'src\outside' } 'Backslash path accepted.'
    Assert-Fails { Resolve-ContextSpoolFile $src 'src/CON.txt' } 'Device path accepted.'
    Set-Content -LiteralPath $file -Value 'changed'
    Assert-Fails { Test-ContextSpoolManifest $src $manifest } 'Tampered source accepted.'
    Set-Content -LiteralPath $manifest -Value @("$hash  src/example.txt","$hash  SRC/example.txt")
    Assert-Fails { Read-ContextSpoolManifest $manifest } 'Duplicate path accepted.'
    Set-Content -LiteralPath $manifest -Value 'invalid'
    Assert-Fails { Read-ContextSpoolManifest $manifest } 'Malformed manifest accepted.'
    $install=Join-Path $base 'ContextSpool-0.1.0-20260101-010101-1234abcd'
    New-Item -ItemType Directory -Path $install | Out-Null
    Set-Content -LiteralPath (Join-Path $install 'owned.txt') -Value 'owned'
    Set-Content -LiteralPath (Join-Path $install 'edited.txt') -Value 'original'
    Write-ContextSpoolInstalledManifest $install
    $sums=Join-Path $install '.contextspool-installed-sums.txt'
    [IO.Directory]::CreateDirectory((Join-Path $install 'empty\nested')) | Out-Null
    @{Method='source';InstallName=(Split-Path -Leaf $install);Directories=@('empty','empty/nested');InventorySha256=(Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $install '.contextspool-source-install.json')
    Set-Content -LiteralPath (Join-Path $install 'edited.txt') -Value 'user edit'
    Set-Content -LiteralPath (Join-Path $install 'report.txt') -Value 'user data'
    & (Join-Path $repo 'scripts\Remove-ContextSpool.ps1') -InstallationPath $install -WhatIf
    Assert-Test (Test-Path -LiteralPath (Join-Path $install 'owned.txt')) 'WhatIf removed a file.'
    & (Join-Path $repo 'scripts\Remove-ContextSpool.ps1') -InstallationPath $install -Confirm:$false
    Assert-Test (-not (Test-Path -LiteralPath (Join-Path $install 'owned.txt'))) 'Owned file was not removed.'
    Assert-Test (Test-Path -LiteralPath (Join-Path $install 'edited.txt')) 'Edited file was removed.'
    Assert-Test (Test-Path -LiteralPath (Join-Path $install 'report.txt')) 'User file was removed.'
    Assert-Test (-not (Test-Path -LiteralPath (Join-Path $install 'empty'))) 'Inventoried empty directories were not removed.'
    $partial=Join-Path $base 'ContextSpool-0.1.0-20260101-020202-1234abcd'
    New-Item -ItemType Directory -Path $partial | Out-Null
    Set-Content -LiteralPath (Join-Path $partial '.contextspool-build-state.json') -Value '{"Method":"source","Stage":"copy"}'
    Set-Content -LiteralPath (Join-Path $partial 'partial.txt') -Value 'synthetic partial'
    $lockPath=Join-Path $partial '.contextspool-build.lock'
    $active=[IO.File]::Open($lockPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    try {
        & (Join-Path $repo 'scripts\Recover-ContextSpool.ps1') -InstallationPath $partial -WhatIf 2>$null
        Assert-Test ($LASTEXITCODE -eq 1 -and (Test-Path -LiteralPath $partial)) 'Active build was not protected.'
    } finally { $active.Dispose() }
    & (Join-Path $repo 'scripts\Recover-ContextSpool.ps1') -InstallationPath $partial -Confirm:$false
    Assert-Test (-not (Test-Path -LiteralPath $partial)) 'Incomplete build was not moved.'
    $recovered=@(Get-ChildItem -LiteralPath $base -Directory -Filter 'Recovered-ContextSpool-*')
    Assert-Test ($recovered.Count -eq 1 -and (Test-Path -LiteralPath (Join-Path $recovered[0].FullName 'partial.txt'))) 'Recovery lost data.'
    Write-Host 'PASS: versions, space checks, integrity, copy, path rejection, tampering, and preservation on removal.'
} finally {
    if ($base.StartsWith(([IO.Path]::GetTempPath()+'ContextSpool-setup-test-'),[StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $base -Recurse -Force
    }
}
exit 0
