[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [string]$EvidenceDirectory = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:MSBUILDDISABLENODEREUSE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if ([IO.Path]::IsPathRooted($Dotnet)) {
    $env:DOTNET_ROOT = Split-Path -Parent $Dotnet
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
}
function Invoke-CheckedCommand([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable failed with exit code $LASTEXITCODE." }
}
Push-Location $root
try {
    Invoke-CheckedCommand cargo @('build','--locked','--release','--lib')
    Push-Location (Join-Path $root 'desktop')
    try {
        $version = & $Dotnet --version
        if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') { throw 'A .NET 10 SDK is required.' }
        foreach ($project in @('ContextSpool.Studio','ContextSpool.Reporter','ContextSpool.Demo','ContextSpool.CustomHost','ContextSpool.Qualification')) {
            Invoke-CheckedCommand $Dotnet @('build',$project,'-c','Release','-p:UseSharedCompilation=false','-nodeReuse:false')
        }
        $result = if ($EvidenceDirectory) {
            [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($EvidenceDirectory)) | Out-Null
            Join-Path ([IO.Path]::GetFullPath($EvidenceDirectory)) 'managed-tests.json'
        } else { Join-Path ([IO.Path]::GetTempPath()) ('contextspool-test-' + [guid]::NewGuid().ToString('N') + '.json') }
        try {
            Invoke-CheckedCommand $Dotnet @('run','-c','Release','--no-build','--project','ContextSpool.Qualification','--','--test',$result)
        } finally {
            if (-not $EvidenceDirectory -and (Test-Path -LiteralPath $result)) { Remove-Item -LiteralPath $result }
        }
    } finally { Pop-Location }
} finally { Pop-Location }
