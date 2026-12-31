#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess,ConfirmImpact='High')]
param([string]$InstallationPath)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'ContextSpool.Setup.psm1') -Force
try {
    if (-not $InstallationPath) { $InstallationPath=Find-ContextSpoolInstallation }
    $root=Assert-ContextSpoolPath $InstallationPath
    $cwd=(Get-Location).ProviderPath
    if ($cwd -eq $root -or $cwd.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Run removal from outside the installation directory.' }
    $name=Split-Path -Leaf $root
    if ($name -notmatch '^ContextSpool-\d+\.\d+\.\d+-\d{8}-\d{6}-[a-f0-9]{8}$') { throw 'Select a named ContextSpool source installation.' }
    $marker=Join-Path $root '.contextspool-source-install.json'
    $sums=Join-Path $root '.contextspool-installed-sums.txt'
    $record=Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
    if ($record.Method -ne 'source' -or $record.InstallName -ne $name -or
        (Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash -ne $record.InventorySha256) { throw 'Installation identity or inventory does not match.' }
    $entries=@(Read-ContextSpoolManifest $sums)
    foreach ($entry in $entries) {
        if ($entry.Path -in @('.contextspool-source-install.json','.contextspool-installed-sums.txt','.contextspool-build-state.json')) { throw 'Invalid installed inventory.' }
    }
    $knownDirectories=@()
    if ($record.PSObject.Properties['Directories']) {
        foreach ($relative in @($record.Directories)) {
            if ($relative -isnot [string] -or -not $relative) { throw 'Invalid installed directory inventory.' }
            $checked=Resolve-ContextSpoolFile $root ($relative+'/__contextspool_directory_check__')
            $knownDirectories+=Split-Path -Parent $checked
        }
    }
    if (-not $PSCmdlet.ShouldProcess($root,'Remove inventoried files whose hashes still match; preserve changed and added files')) { return }
    $parents=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($dir in $knownDirectories) { $null=$parents.Add($dir) }
    $kept=0
    foreach ($entry in $entries) {
        try {
            $file=Resolve-ContextSpoolFile $root $entry.Path
            if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { continue }
            if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.Hash) { $kept++; continue }
            Remove-Item -LiteralPath $file
            $parent=Split-Path -Parent $file
            while ($parent -and $parent.Length -gt $root.Length) {
                $null=$parents.Add($parent)
                $parent=Split-Path -Parent $parent
            }
        } catch { $kept++; Write-Warning "Preserved $($entry.Path): $_" }
    }
    foreach ($dir in $parents | Sort-Object Length -Descending) {
        try {
            $null=Assert-ContextSpoolPath $dir
            if ((Test-Path -LiteralPath $dir -PathType Container) -and -not @(Get-ChildItem -LiteralPath $dir -Force).Count) {
                [IO.Directory]::Delete($dir,$false)
            }
        } catch { Write-Warning "Preserved directory $dir" }
    }
    $remaining=@(Get-ChildItem -LiteralPath $root -Force | Where-Object Name -notin @('.contextspool-source-install.json','.contextspool-installed-sums.txt'))
    if (-not $remaining.Count -and -not $kept) {
        Remove-Item -LiteralPath $sums,$marker
        [IO.Directory]::Delete($root,$false)
        Write-Host "Removed source installation $root"
    } else { Write-Host "Preserved changed or additional files in $root. Installation records remain for inspection." }
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
