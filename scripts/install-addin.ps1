<#
.SYNOPSIS
    Compatibility wrapper: installs the HBR 2 Rebar Builder add-in for Revit.

.DESCRIPTION
    Kept for existing shortcuts, docs and AI prompts that still call
    scripts\install-addin.ps1. Every argument is forwarded to the multi-version
    Deploy-Revit.ps1, which performs the build, the per-year TargetFramework
    validation, the assembly + presets + manifest copy and the post-install
    verification.

    Defaults: -RevitYear All (every installed year among 2025/2026/2027) and
    -Configuration Release, so the behaviour of one call has changed:
    previously only Revit 2027 was targeted.

    This wrapper never removes another add-in (including the legacy
    "BridgeRebarAutoTag" one). Deploy-Revit.ps1 only reports a leftover legacy
    manifest; remove it explicitly if it is no longer wanted.

.PARAMETER RevitYear
    Target year: 2025, 2026, 2027 or All (default).

.PARAMETER Configuration
    Build configuration to deploy (Release by default).

.PARAMETER RevitDir
    Optional Revit program folder that contains RevitAPI.dll.

.PARAMETER SkipBuild
    Deploy the existing build output without running dotnet build first.

.OUTPUTS
    Exit code of Deploy-Revit.ps1: 0 success, 1 error, 2 preflight, 3 locked.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\install-addin.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\install-addin.ps1 -RevitYear 2027
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$RevitDir = '',

    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

$deployScript = Join-Path $PSScriptRoot 'Deploy-Revit.ps1'
if (-not (Test-Path -LiteralPath $deployScript)) {
    Write-Host ('[FAIL] Deploy-Revit.ps1 was not found: {0}' -f $deployScript) -ForegroundColor Red
    Write-Host '       Restore the repository scripts folder (git checkout) and retry.' -ForegroundColor Yellow
    exit 2
}

$arguments = @{
    RevitYear     = $RevitYear
    Configuration = $Configuration
}

if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
    $arguments['RevitDir'] = $RevitDir
}

if ($SkipBuild) {
    $arguments['SkipBuild'] = $true
}

Write-Host ('[INFO] Delegating to Deploy-Revit.ps1 (RevitYear={0}, Configuration={1}).' -f $RevitYear, $Configuration) -ForegroundColor DarkGray

& $deployScript @arguments
$exitCode = $LASTEXITCODE
if ($null -eq $exitCode) {
    $exitCode = 0
}

exit $exitCode
