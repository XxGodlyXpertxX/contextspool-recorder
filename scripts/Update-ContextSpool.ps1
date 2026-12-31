#Requires -Version 5.1
[CmdletBinding()]
param([switch]$InstallMissing,[switch]$OpenSample)
$ErrorActionPreference='Stop'
# Run from the desired updated source checkout. Existing installations are preserved.
& (Join-Path $PSScriptRoot 'Setup-ContextSpool.ps1') -Reinstall -InstallMissing:$InstallMissing -OpenSample:$OpenSample
