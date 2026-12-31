#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'ContextSpool\SourceBuilds'),
    [switch]$CheckOnly,
    [switch]$InstallMissing,
    [switch]$Reinstall,
    [switch]$Launch,
    [switch]$OpenSample
)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'ContextSpool.Setup.psm1') -Force
$source=Split-Path -Parent $PSScriptRoot
$stage=$null
$buildLock=$null
$lockPath=$null
function Get-Prerequisites {
    $rust=$null; $triple=''
    if (Get-Command rustc -ErrorAction SilentlyContinue) {
        $rust=Get-ContextSpoolVersion ((& rustc --version) -join ' ')
        $triple=(& rustc -vV) -join ' '
    }
    $rustOk=$rust -and $rust -ge [version]'1.89.0' -and (Get-Command cargo -ErrorAction SilentlyContinue) -and $triple -match 'host: x86_64-pc-windows-msvc'
    [pscustomobject]@{Name='Rust 1.89+ x64 MSVC and Cargo';Ok=[bool]$rustOk;Package='Rustlang.Rustup';Version="$rust"}
    $sdks=@()
    if (Get-Command dotnet -ErrorAction SilentlyContinue) { $sdks=@(& dotnet --list-sdks) }
    foreach ($major in @(8,10)) {
        $found=@($sdks | Where-Object { $_ -match "^$major\.\d+\.\d+" })
        [pscustomobject]@{Name=".NET SDK $major";Ok=($found.Count -gt 0);Package="Microsoft.DotNet.SDK.$major";Version=($found -join ', ')}
    }
    $pf=[Environment]::GetFolderPath('ProgramFilesX86')
    $vswhere=Join-Path $pf 'Microsoft Visual Studio\Installer\vswhere.exe'
    $vs=''
    if (Test-Path -LiteralPath $vswhere) {
        $vs=(& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath) -join ''
    }
    $kits=Join-Path $pf 'Windows Kits\10\Lib'
    $sdk=$false
    if (Test-Path -LiteralPath $kits) {
        $sdk=@(Get-ChildItem -LiteralPath $kits -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'um\x64\kernel32.lib') }).Count -gt 0
    }
    [pscustomobject]@{Name='MSVC x64 and Windows SDK';Ok=[bool]($vs -and $sdk);Package='Microsoft.VisualStudio.2022.BuildTools';Version=$vs}
}
function Test-SelectedSdks {
    foreach ($scope in @(@($source,8),@((Join-Path $source 'desktop'),10))) {
        Push-Location $scope[0]
        try {
            $selected=(& dotnet --version) -join ''
            if ($LASTEXITCODE -ne 0 -or $selected -notmatch ("^"+$scope[1]+"\.")) { throw "The required .NET SDK $($scope[1]) could not be selected." }
        } finally { Pop-Location }
    }
}
function Show-Prerequisites($Items) {
    foreach ($item in $Items) {
        $status=if ($item.Ok) {'OK'} else {'MISSING / INCOMPATIBLE'}
        Write-Host "[$status] $($item.Name) $($item.Version)"
    }
}
try {
    if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') { throw 'Use 64-bit PowerShell on Windows x64.' }
    if ([Environment]::OSVersion.Version.Major -lt 10) { throw 'A supported Windows 10 or 11 x64 environment is required.' }
    Write-Host 'Checking build prerequisites...'
    $items=@(Get-Prerequisites)
    Show-Prerequisites $items
    $missing=@($items | Where-Object { -not $_.Ok })
    $manifest=Resolve-ContextSpoolFile $source 'SOURCE-SHA256SUMS.txt'
    $sourceBytes=Test-ContextSpoolManifest $source $manifest
    $sourceHash=(Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash
    $required=Get-ContextSpoolSpaceRequirement $sourceBytes
    $free=Assert-ContextSpoolSpace $InstallRoot $required
    Write-Host "Source checksums verified. Disk free $([math]::Round($free/1GB,1)) GiB; planning reserve $([math]::Ceiling($required/1GB)) GiB."
    if (-not $missing.Count) { Test-SelectedSdks }
    if ($CheckOnly) { if ($missing.Count) { exit 1 }; exit 0 }
    if ($missing.Count -and $InstallMissing) {
        if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw 'Install dependencies manually; winget is unavailable.' }
        foreach ($item in $missing) {
            if ($item.Package -eq 'Rustlang.Rustup' -and $item.Version) {
                Write-Host 'Update the existing Rust x64 MSVC toolchain manually.'; continue
            }
            Write-Host "Official winget package: $($item.Package)"
            if ((Read-Host 'Type YES to install this dependency') -cne 'YES') { continue }
            if ($PSCmdlet.ShouldProcess($item.Package,'Install with winget')) {
                $a=@('install','--exact','--id',$item.Package,'--source','winget')
                if ($item.Package -eq 'Microsoft.VisualStudio.2022.BuildTools') {
                    $a+=@('--override','--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended')
                }
                Invoke-ContextSpoolCommand winget $a
            }
        }
        $env:Path="$env:Path;$([Environment]::GetEnvironmentVariable('Path','Machine'));$([Environment]::GetEnvironmentVariable('Path','User'))"
        $items=@(Get-Prerequisites); Show-Prerequisites $items
        $missing=@($items | Where-Object { -not $_.Ok })
    }
    if ($missing.Count) { throw 'Prerequisites incomplete. Install manually or rerun with -InstallMissing. A new shell may be needed.' }
    Test-SelectedSdks
    $root=Assert-ContextSpoolPath $InstallRoot
    $src=[IO.Path]::GetFullPath($source).TrimEnd('\')
    if ($root.Equals($src,[StringComparison]::OrdinalIgnoreCase) -or $root.StartsWith($src+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'InstallRoot must be outside the source tree.' }
    if (Test-Path -LiteralPath $root) {
        foreach ($dir in Get-ChildItem -LiteralPath $root -Directory -Filter 'ContextSpool-*') {
            if ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            $stateFile=Join-Path $dir.FullName '.contextspool-build-state.json'
            if (Test-Path -LiteralPath $stateFile) { Write-Warning "Incomplete build retained at $($dir.FullName). A new build will use a separate directory." }
            $marker=Join-Path $dir.FullName '.contextspool-source-install.json'
            if ($Reinstall -or -not (Test-Path -LiteralPath $marker -PathType Leaf)) { continue }
            try {
                $record=Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
                $nativeFile=Join-Path $dir.FullName 'target\release\contextspool.dll'
                $studioFile=Join-Path $dir.FullName 'desktop\ContextSpool.Studio\bin\Release\net10.0-windows\ContextSpool.Studio.exe'
                $sums=Join-Path $dir.FullName '.contextspool-installed-sums.txt'
                if ($record.SourceSha256 -eq $sourceHash -and
                    (Get-FileHash -LiteralPath $nativeFile -Algorithm SHA256).Hash -eq $record.NativeSha256 -and
                    (Get-FileHash -LiteralPath $studioFile -Algorithm SHA256).Hash -eq $record.StudioSha256 -and
                    (Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash -eq $record.InventorySha256) {
                    $null=Test-ContextSpoolManifest $dir.FullName $sums
                    Write-Host "Reusing verified source installation: $($dir.FullName)"
                    if (($Launch -or $OpenSample) -and $PSCmdlet.ShouldProcess($dir.FullName,'Launch Studio')) {
                        & (Join-Path $dir.FullName 'scripts\Start-ContextSpool.ps1') -InstallationPath $dir.FullName -OpenSample:$OpenSample
                    }
                    return
                }
            } catch { Write-Warning "Cannot reuse $($dir.FullName); it will be preserved." }
        }
    }
    $cargoText=Get-Content -LiteralPath (Join-Path $source 'Cargo.toml') -Raw
    if ($cargoText -notmatch '(?m)^version\s*=\s*"(\d+\.\d+\.\d+)"') { throw 'Cannot determine source version.' }
    $version=$Matches[1]
    $name='ContextSpool-'+$version+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8)
    $stage=Join-Path $root $name
    if (-not $PSCmdlet.ShouldProcess($stage,'Create and build a new source installation')) { $stage=$null; return }
    [IO.Directory]::CreateDirectory($root) | Out-Null
    $null=Assert-ContextSpoolPath $root
    New-Item -ItemType Directory -Path $stage | Out-Null
    $lockPath=Join-Path $stage '.contextspool-build.lock'
    $buildLock=[IO.File]::Open($lockPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    @{Method='source';Stage='copy';SourceSha256=$sourceHash;StartedUtc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $stage '.contextspool-build-state.json') -Encoding UTF8
    Write-Host "Copying verified source to $stage"
    Copy-ContextSpoolSource $source $stage
    @{Method='source';Stage='build';SourceSha256=$sourceHash} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $stage '.contextspool-build-state.json') -Encoding UTF8
    Push-Location $stage
    try {
        Write-Progress -Activity 'ContextSpool setup' -Status 'Building native SDK' -PercentComplete 30
        Invoke-ContextSpoolCommand cargo @('build','--locked','--release','--lib')
        Invoke-ContextSpoolCommand dotnet @('build','bindings/csharp/ContextSpool.csproj','-c','Release','-nodeReuse:false')
        Push-Location (Join-Path $stage 'desktop')
        try {
            Write-Progress -Activity 'ContextSpool setup' -Status 'Building desktop' -PercentComplete 65
            foreach ($project in @('ContextSpool.Studio','ContextSpool.Reporter','ContextSpool.Demo')) {
                Invoke-ContextSpoolCommand dotnet @('build',$project,'-c','Release','-nodeReuse:false')
            }
        } finally { Pop-Location }
    } finally { Pop-Location; Write-Progress -Activity 'ContextSpool setup' -Completed }
    $studio=Join-Path $stage 'desktop\ContextSpool.Studio\bin\Release\net10.0-windows'
    $native=Join-Path $stage 'target\release\contextspool.dll'
    $sample=Join-Path $stage 'docs\tutorials\sample-synthetic.zip'
    foreach ($file in @((Join-Path $studio 'ContextSpool.Studio.exe'),(Join-Path $studio 'contextspool.dll'),$native,$sample,(Join-Path $stage 'bindings\csharp\bin\Release\net8.0\ContextSpool.Managed.dll'))) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Verification failed: $file" }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead($sample)
    try {
        foreach ($entry in @('manifest.json','events.jsonl','timeline.txt','statistics.json')) {
            if (-not $zip.GetEntry($entry)) { throw "Sample missing $entry" }
        }
    } finally { $zip.Dispose() }
    Write-Host 'Recording installed file checksums...'
    Write-ContextSpoolInstalledManifest $stage
    $studioExe=Join-Path $studio 'ContextSpool.Studio.exe'
    $inventory=Join-Path $stage '.contextspool-installed-sums.txt'
    $directories=@(Get-ContextSpoolTreeDirectories $stage)
    @{Version=$version;Method='source';Directories=$directories;BuiltUtc=[DateTime]::UtcNow.ToString('o');InstallName=$name;SourceSha256=$sourceHash;
      NativeSha256=(Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash;
      StudioSha256=(Get-FileHash -LiteralPath $studioExe -Algorithm SHA256).Hash;
      InventorySha256=(Get-FileHash -LiteralPath $inventory -Algorithm SHA256).Hash} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $stage '.contextspool-source-install.json') -Encoding UTF8
    Remove-Item -LiteralPath (Join-Path $stage '.contextspool-build-state.json')
    $launchScript=Join-Path $stage 'scripts\Start-ContextSpool.ps1'
    Write-Host "Verified source installation: $stage" -ForegroundColor Green
    Write-Host "Launch: & '$($launchScript.Replace("'","''"))'"
    Write-Host "Sample: & '$($launchScript.Replace("'","''"))' -OpenSample"
    if ($Launch -or $OpenSample) { & $launchScript -InstallationPath $stage -OpenSample:$OpenSample }
} catch {
    Write-Error $_ -ErrorAction Continue
    if ($stage -and (Test-Path -LiteralPath (Join-Path $stage '.contextspool-build-state.json'))) { Write-Host "Incomplete build retained at $stage. Existing installations were unchanged." }
    exit 1
}
finally {
    if ($buildLock) {
        $buildLock.Dispose()
        try { if (Test-Path -LiteralPath $lockPath) { Remove-Item -LiteralPath $lockPath } }
        catch { Write-Warning "Could not remove the build lock: $lockPath" }
    }
}
