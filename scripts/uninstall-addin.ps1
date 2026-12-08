<#
.SYNOPSIS
    Compatibility wrapper: uninstalls the HBR 2 Rebar Builder add-in from Revit.

.DESCRIPTION
    Kept for existing shortcuts, docs and AI prompts that still call
    scripts\uninstall-addin.ps1. Every argument is forwarded to the
    multi-version Uninstall-Revit.ps1, which performs the lock pre-check, the
    idempotent removal of the manifest + add-in folder per year and the
    post-uninstall verification.

    Unlike the old script, this wrapper only removes BoredpileRebarBuilder for
    the targeted years. The legacy "BridgeRebarAutoTag" add-in is never deleted
    automatically.

.PARAMETER RevitYear
    Year to clean: 2025, 2026, 2027 or All (default).

.PARAMETER RemoveUserSettings
    Also delete %APPDATA%\BoredpileRebarBuilder (presets and UI preferences).

.OUTPUTS
    Exit code of Uninstall-Revit.ps1: 0 success/clean, 1 error, 3 locked.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-addin.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-addin.ps1 -RevitYear 2027

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-addin.ps1 -RevitYear All -RemoveUserSettings
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [switch]$RemoveUserSettings
)

$ErrorActionPreference = 'Stop'

$uninstallScript = Join-Path $PSScriptRoot 'Uninstall-Revit.ps1'
if (-not (Test-Path -LiteralPath $uninstallScript)) {
    Write-Host ('[FAIL] Uninstall-Revit.ps1 was not found: {0}' -f $uninstallScript) -ForegroundColor Red
    Write-Host '       Restore the repository scripts folder (git checkout) and retry.' -ForegroundColor Yellow
    exit 2
}

$arguments = @{
    RevitYear = $RevitYear
}

if ($RemoveUserSettings) {
    $arguments['RemoveUserSettings'] = $true
}

Write-Host ('[INFO] Delegating to Uninstall-Revit.ps1 (RevitYear={0}).' -f $RevitYear) -ForegroundColor DarkGray

& $uninstallScript @arguments
$exitCode = $LASTEXITCODE
if ($null -eq $exitCode) {
    $exitCode = 0
}

exit $exitCode
