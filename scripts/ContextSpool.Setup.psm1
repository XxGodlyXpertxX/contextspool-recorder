Set-StrictMode -Version Latest
# Use the matching built-in utility module when PowerShell 5 inherits a PowerShell 7 module path.
if ($PSVersionTable.PSVersion.Major -eq 5) {
    Import-Module (Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1') -Global -ErrorAction Stop
}
function Get-ContextSpoolVersion([string]$Text) {
    if ($Text -match '\b(\d+\.\d+\.\d+)') { return [version]$Matches[1] }
    return $null
}
function Assert-ContextSpoolPath([string]$Path) {
    if ($Path -notmatch '^[A-Za-z]:[\\/]') { throw 'Use an absolute local drive path.' }
    $full=[IO.Path]::GetFullPath($Path)
    $cursor=$full
    while ($cursor) {
        if (Test-Path -LiteralPath $cursor) {
            $item=Get-Item -LiteralPath $cursor -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or -not $item.PSIsContainer) { throw "Unsafe directory: $cursor" }
        }
        $parent=[IO.Directory]::GetParent($cursor)
        if (-not $parent) { break }
        $cursor=$parent.FullName
    }
    return $full
}
function Resolve-ContextSpoolFile([string]$Root,[string]$Relative) {
    if (-not $Relative -or $Relative -match '[\\:<>|?*\x00-\x1f]' -or $Relative.StartsWith('/')) { throw "Invalid relative path: $Relative" }
    foreach ($part in $Relative.Split('/')) {
        if (-not $part -or $part -in @('.','..') -or $part.EndsWith('.') -or $part.EndsWith(' ') -or $part -match '^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)') { throw "Invalid path component: $Relative" }
    }
    $file=Join-Path $Root ($Relative.Replace('/','\'))
    $null=Assert-ContextSpoolPath (Split-Path -Parent $file)
    if (Test-Path -LiteralPath $file) {
        $item=Get-Item -LiteralPath $file -Force
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Unsafe file: $Relative" }
    }
    return $file
}
function Read-ContextSpoolManifest([string]$Path) {
    $seen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($line in Get-Content -LiteralPath $Path) {
        if ($line -notmatch '^([a-fA-F0-9]{64})  (.+)$') { throw 'Malformed SHA-256 manifest.' }
        $hash=$Matches[1].ToLowerInvariant(); $relative=$Matches[2]
        if (-not $seen.Add($relative)) { throw "Duplicate manifest entry: $relative" }
        [pscustomobject]@{Path=$relative;Hash=$hash}
    }
    if ($seen.Count -eq 0) { throw 'Empty SHA-256 manifest.' }
}
function Test-ContextSpoolManifest([string]$Root,[string]$Manifest) {
    $entries=@(Read-ContextSpoolManifest $Manifest)
    $bytes=[long]0
    foreach ($entry in $entries) {
        $file=Resolve-ContextSpoolFile $Root $entry.Path
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing source: $($entry.Path)" }
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.Hash) { throw "Checksum mismatch: $($entry.Path)" }
        $bytes+=(Get-Item -LiteralPath $file).Length
    }
    return $bytes
}
function Get-ContextSpoolSpaceRequirement([long]$SourceBytes) {
    if ($SourceBytes -lt 0) { throw 'Invalid source size.' }
    return [long](6GB + 2 * $SourceBytes)
}
function Assert-ContextSpoolSpace([string]$Path,[long]$Required) {
    $full=Assert-ContextSpoolPath $Path
    $drive=New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($full))
    if ($drive.DriveType -ne [IO.DriveType]::Fixed) { throw 'Use a local fixed drive.' }
    if (-not $drive.IsReady -or $drive.AvailableFreeSpace -lt $Required) { throw "Insufficient disk space. Need at least $([math]::Ceiling($Required/1GB)) GiB on $($drive.Name)." }
    return $drive.AvailableFreeSpace
}
function Copy-ContextSpoolSource([string]$Source,[string]$Destination) {
    $src=(Assert-ContextSpoolPath $Source).TrimEnd('\')
    $dst=(Assert-ContextSpoolPath $Destination).TrimEnd('\')
    if ($dst.Equals($src,[StringComparison]::OrdinalIgnoreCase) -or $dst.StartsWith($src+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Destination must be outside source.' }
    if (-not (Test-Path -LiteralPath $dst -PathType Container)) { throw 'Destination must exist.' }
    $existing=@(Get-ChildItem -LiteralPath $dst -Force | Where-Object { $_.Name -notin @('.contextspool-build-state.json','.contextspool-build.lock') })
    if ($existing.Count) { throw 'Destination must be empty except for its build journal.' }
    $manifest=Resolve-ContextSpoolFile $src 'SOURCE-SHA256SUMS.txt'
    $null=Test-ContextSpoolManifest $src $manifest
    foreach ($entry in @(Read-ContextSpoolManifest $manifest)) {
        if ($entry.Path -in @('SOURCE-SHA256SUMS.txt','.contextspool-build.lock','.contextspool-build-state.json','.contextspool-source-install.json','.contextspool-installed-sums.txt')) { throw 'Reserved source path.' }
        $from=Resolve-ContextSpoolFile $src $entry.Path
        $to=Resolve-ContextSpoolFile $dst $entry.Path
        [IO.Directory]::CreateDirectory((Split-Path -Parent $to)) | Out-Null
        Copy-Item -LiteralPath $from -Destination $to
    }
    Copy-Item -LiteralPath $manifest -Destination (Join-Path $dst 'SOURCE-SHA256SUMS.txt')
    $null=Test-ContextSpoolManifest $dst (Join-Path $dst 'SOURCE-SHA256SUMS.txt')
}
function Get-ContextSpoolTreeFiles([string]$Root) {
    $rootPath=(Assert-ContextSpoolPath $Root).TrimEnd('\')
    $stack=New-Object 'System.Collections.Generic.Stack[string]'
    $stack.Push($rootPath)
    while ($stack.Count) {
        $dir=$stack.Pop()
        foreach ($item in Get-ChildItem -LiteralPath $dir -Force) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            if ($item.PSIsContainer) { $stack.Push($item.FullName) }
            else { $item }
        }
    }
}
function Get-ContextSpoolTreeDirectories([string]$Root) {
    $rootPath=(Assert-ContextSpoolPath $Root).TrimEnd('\')
    $stack=New-Object 'System.Collections.Generic.Stack[string]'
    $stack.Push($rootPath)
    while ($stack.Count) {
        $dir=$stack.Pop()
        foreach ($item in Get-ChildItem -LiteralPath $dir -Directory -Force) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            $item.FullName.Substring($rootPath.Length+1).Replace('\','/')
            $stack.Push($item.FullName)
        }
    }
}
function Write-ContextSpoolInstalledManifest([string]$Root) {
    $lines=foreach ($file in Get-ContextSpoolTreeFiles $Root) {
        $rel=$file.FullName.Substring($Root.TrimEnd('\').Length+1).Replace('\','/')
        if ($rel -in @('.contextspool-build-state.json','.contextspool-build.lock','.contextspool-source-install.json','.contextspool-installed-sums.txt')) { continue }
        "$((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $rel"
    }
    $lines | Set-Content -LiteralPath (Join-Path $Root '.contextspool-installed-sums.txt') -Encoding UTF8
}
function Invoke-ContextSpoolCommand([string]$Command,[string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed with exit code $LASTEXITCODE." }
}


function Find-ContextSpoolInstallation {
    $base=Join-Path $env:LOCALAPPDATA 'ContextSpool\SourceBuilds'
    if (-not (Test-Path -LiteralPath $base -PathType Container)) { throw 'No source installation found. Run setup first.' }
    foreach ($dir in Get-ChildItem -LiteralPath $base -Directory -Filter 'ContextSpool-*' | Sort-Object CreationTimeUtc -Descending) {
        if ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        $marker=Join-Path $dir.FullName '.contextspool-source-install.json'
        if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) { continue }
        try {
            $record=Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json
            if ($record.Method -eq 'source' -and $record.InstallName -eq $dir.Name) {
                $exe=Join-Path $dir.FullName 'desktop\ContextSpool.Studio\bin\Release\net10.0-windows\ContextSpool.Studio.exe'
                if ((Test-Path -LiteralPath $exe -PathType Leaf) -and (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -eq $record.StudioSha256) { return $dir.FullName }
            }
        } catch { continue }
    }
    throw 'No completed source installation found. Run setup first.'
}

Export-ModuleMember -Function *-ContextSpool*
