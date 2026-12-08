<#
.SYNOPSIS
    Removes the HBR 2 Rebar Builder add-in from Autodesk Revit 2025, 2026 and/or 2027.

.DESCRIPTION
    Non-interactive, multi-version uninstall script that is safe for CI pipelines
    and AI agents. It never prompts (no Read-Host, no confirmation prompts),
    prints deterministic [ OK ] / [WARN] / [FAIL] lines and always finishes with
    a machine-readable UNINSTALL SUMMARY block plus a process exit code.

    Removes (per-user, no admin required), for every targeted year:
        %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder.addin
        %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder\  (whole folder)

    User presets/preferences in %APPDATA%\BoredpileRebarBuilder are kept unless
    -RemoveUserSettings is passed. The legacy "BridgeRebarAutoTag" add-in is
    never deleted by this script: it belongs to another product and is only
    reported when it is still installed.

    The script is idempotent: running it twice is safe and reports the add-in as
    already removed. If Revit <Year> is running and holds the add-in files open,
    that year stops with exit code 3 and asks you to close Revit; it never kills
    Revit.

.PARAMETER RevitYear
    Year to clean: 2025, 2026, 2027 or All (default).

.PARAMETER RemoveUserSettings
    Also delete %APPDATA%\BoredpileRebarBuilder (presets and UI preferences).

.OUTPUTS
    Exit codes:
      0  Success, or nothing left to remove (already clean).
      1  Unexpected error.
      3  Add-in files are locked by another process (close Revit and retry).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear 2026

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear All -RemoveUserSettings
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [switch]$RemoveUserSettings
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

# Never block on a prompt, even if the caller passes -Confirm / -Debug.
$ConfirmPreference = 'None'
$DebugPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'

$script:Results = New-Object 'System.Collections.Generic.List[object]'
$script:SettingsRemoved = 'not-requested'
if ($RemoveUserSettings) {
    $script:SettingsRemoved = 'No (already absent)'
}

# ---------------------------------------------------------------------------
# Logging and failure helpers
# ---------------------------------------------------------------------------
function Write-Step {
    param([Parameter(Mandatory = $true)][string]$Message)
    Write-Host ''
    Write-Host ('== {0}' -f $Message) -ForegroundColor Cyan
}

function Write-Ok {
    param([Parameter(Mandatory = $true)][string]$Message)
    Write-Host ('[ OK ] {0}' -f $Message) -ForegroundColor Green
}

function Write-Warn {
    param([Parameter(Mandatory = $true)][string]$Message)
    Write-Host ('[WARN] {0}' -f $Message) -ForegroundColor Yellow
}

function Write-Info {
    param([Parameter(Mandatory = $true)][string]$Message)
    Write-Host ('[INFO] {0}' -f $Message) -ForegroundColor DarkGray
}

function Write-UninstallSummary {
    param(
        [Parameter(Mandatory = $true)][string]$Status,
        [Parameter(Mandatory = $true)][int]$ExitCode,
        [string]$Reason = '',
        [string]$Hint = ''
    )

    Write-Host ''
    Write-Host '===== UNINSTALL SUMMARY ====='
    Write-Host ('STATUS: {0}' -f $Status)
    Write-Host ('EXITCODE: {0}' -f $ExitCode)
    Write-Host ('TARGETS: {0}' -f $script:Results.Count)
    if (-not [string]::IsNullOrWhiteSpace($Reason)) {
        Write-Host ('REASON: {0}' -f $Reason)
    }
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('ACTION: {0}' -f $Hint)
    }

    foreach ($result in $script:Results) {
        Write-Host ''
        Write-Host ('[Revit {0}]' -f $result.Year)
        Write-Host ('  RESULT: {0}' -f $result.Status)
        Write-Host ('  MANIFEST: {0}' -f $result.Manifest)
        Write-Host ('  MANIFEST_REMOVED: {0}' -f $result.ManifestRemoved)
        Write-Host ('  FOLDER_REMOVED: {0}' -f $result.FolderRemoved)
        Write-Host ('  REVIT_RUNNING: {0}' -f $result.RevitRunning)
        Write-Host ('  RESTART_REQUIRED: {0}' -f $result.RestartRequired)
        if (-not [string]::IsNullOrWhiteSpace($result.Message)) {
            Write-Host ('  MESSAGE: {0}' -f $result.Message)
        }
    }

    Write-Host ''
    Write-Host ('SETTINGS_REMOVED: {0}' -f $script:SettingsRemoved)
    Write-Host ''
}

function Fail {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [string]$Hint = '',
        [int]$Code = 1
    )

    Write-Host ''
    Write-Host '[FAIL] Uninstall aborted.' -ForegroundColor Red
    Write-Host ('       Reason : {0}' -f $Message) -ForegroundColor Red
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('       Action : {0}' -f $Hint) -ForegroundColor Yellow
    }

    Write-UninstallSummary -Status 'FAILED' -ExitCode $Code -Reason $Message -Hint $Hint
    exit $Code
}

# Any unhandled terminating error becomes a structured failure with exit code 1.
trap {
    Fail -Message ('Unexpected error: {0}' -f $_.Exception.Message) -Code 1
}

# ---------------------------------------------------------------------------
# Shared multi-version helpers
# ---------------------------------------------------------------------------
$helperPath = Join-Path $PSScriptRoot 'RevitVersions.ps1'
if (-not (Test-Path -LiteralPath $helperPath)) {
    Fail -Code 1 -Message ('Shared helper not found: {0}' -f $helperPath) -Hint 'Restore the repository scripts folder (git checkout) and retry.'
}

. $helperPath

$settingsDir = Get-RevitUserSettingsDir
$years = @(Resolve-RevitYears -RevitYear $RevitYear)

Write-Host ''
if ($RevitYear -eq 'All') {
    Write-Host ('{0} - uninstall from Revit 2025/2026/2027' -f $script:RevitProductName) -ForegroundColor Cyan
}
else {
    Write-Host ('{0} - Revit {1} uninstall' -f $script:RevitProductName, $RevitYear) -ForegroundColor Cyan
}
foreach ($year in $years) {
    Write-Host ('  Revit {0} : {1}' -f $year, (Get-RevitAddinsRoot -Year $year))
}
if ($RemoveUserSettings) {
    Write-Host ('  Settings : {0} (will be deleted)' -f $settingsDir)
}
else {
    Write-Host ('  Settings : {0} (kept)' -f $settingsDir)
}
Write-Host ''

# ---------------------------------------------------------------------------
# 1. Check running Revit per year
# ---------------------------------------------------------------------------
Write-Step '1/3 Checking for a running Revit'

foreach ($year in $years) {
    $running = @(Get-RevitProcessesForYear -Year $year)
    if ($running.Count -gt 0) {
        $processIds = ($running | ForEach-Object { [string]$_.Id }) -join ', '
        Write-Warn ('Revit {0} is running (PID: {1}).' -f $year, $processIds)
    }
    else {
        Write-Ok ('Revit {0} is not running.' -f $year)
    }
}

$unknownPathProcesses = @(Get-RevitProcessesWithoutPath)
if ($unknownPathProcesses.Count -gt 0) {
    $unknownIds = ($unknownPathProcesses | ForEach-Object { [string]$_.Id }) -join ', '
    Write-Warn ('Revit process(es) {0} are running but their executable path could not be read; they may lock the add-in files.' -f $unknownIds)
}

# ---------------------------------------------------------------------------
# 2. Remove add-in files per year
# ---------------------------------------------------------------------------
Write-Step '2/3 Removing add-in files'

foreach ($year in $years) {
    $addinsRoot = Get-RevitAddinsRoot -Year $year
    $addinTarget = Get-RevitAddinManifestPath -Year $year
    $installDir = Get-RevitAddinAssemblyDir -Year $year

    $running = @(Get-RevitProcessesForYear -Year $year)

    $result = [pscustomobject]@{
        Year            = $year
        Status          = 'CLEAN'
        Code            = 0
        Message         = ''
        Manifest        = $addinTarget
        ManifestRemoved = 'No (already absent)'
        FolderRemoved   = 'No (already absent)'
        RevitRunning    = $(if ($running.Count -gt 0) { 'Yes' } else { 'No' })
        RestartRequired = 'No'
    }

    if ($running.Count -gt 0) {
        $result.RestartRequired = 'Yes'
    }

    $addinExists = Test-Path -LiteralPath $addinTarget
    $folderExists = Test-Path -LiteralPath $installDir

    if (-not $addinExists -and -not $folderExists) {
        Write-Info ('Revit {0}: add-in is already removed.' -f $year)
        $script:Results.Add($result)
        continue
    }

    # Check every file before deleting anything so a year is never half-cleaned.
    $lockedFiles = @(Get-RevitLockedFiles -Path @($addinTarget, $installDir))
    if ($lockedFiles.Count -gt 0) {
        $lockedText = ($lockedFiles | ForEach-Object { '  - ' + $_ }) -join [Environment]::NewLine
        $result.Status = 'LOCKED'
        $result.Code = 3
        $result.Message = ("Files are locked by another process (usually a running Revit {0}):{1}{2}" -f $year, [Environment]::NewLine, $lockedText)
        Write-Host ''
        Write-Host ('[FAIL] Revit {0}: add-in files are locked.' -f $year) -ForegroundColor Red
        $script:Results.Add($result)
        continue
    }

    try {
        if ($folderExists) {
            Remove-Item -LiteralPath $installDir -Recurse -Force -Confirm:$false
        }

        if ($addinExists) {
            Remove-Item -LiteralPath $addinTarget -Force -Confirm:$false
        }
    }
    catch {
        $result.Status = 'LOCKED'
        $result.Code = 3
        $result.Message = ('Could not remove the add-in for Revit {0}: {1}' -f $year, $_.Exception.Message)
        Write-Host ''
        Write-Host ('[FAIL] Revit {0}: {1}' -f $year, $result.Message) -ForegroundColor Red
        $script:Results.Add($result)
        continue
    }

    $stillThere = @()
    if (Test-Path -LiteralPath $addinTarget) {
        $stillThere += $addinTarget
    }
    if (Test-Path -LiteralPath $installDir) {
        $stillThere += $installDir
    }

    if ($stillThere.Count -gt 0) {
        $result.Status = 'FAILED'
        $result.Code = 1
        $result.Message = ('These paths still exist after removal: {0}' -f ($stillThere -join '; '))
        Write-Host ''
        Write-Host ('[FAIL] Revit {0}: {1}' -f $year, $result.Message) -ForegroundColor Red
        $script:Results.Add($result)
        continue
    }

    if ($addinExists) {
        $result.ManifestRemoved = 'Yes'
        Write-Ok ('Revit {0}: removed manifest {1}' -f $year, $addinTarget)
    }
    else {
        Write-Info ('Revit {0}: manifest was not installed.' -f $year)
    }

    if ($folderExists) {
        $result.FolderRemoved = 'Yes'
        Write-Ok ('Revit {0}: removed folder {1}' -f $year, $installDir)
    }
    else {
        Write-Info ('Revit {0}: add-in folder was not installed.' -f $year)
    }

    $legacyAddin = Join-Path $addinsRoot ($script:RevitLegacyAddinBaseName + '.addin')
    $legacyFolder = Join-Path $addinsRoot $script:RevitLegacyAddinBaseName
    if ((Test-Path -LiteralPath $legacyAddin) -or (Test-Path -LiteralPath $legacyFolder)) {
        Write-Warn ('Revit {0}: a legacy "{1}" add-in is still installed; it was left untouched.' -f $year, $script:RevitLegacyAddinBaseName)
    }

    if ($running.Count -gt 0) {
        Write-Warn ('Revit {0} is still running: restart it so the add-in is unloaded.' -f $year)
    }

    $result.Status = 'REMOVED'
    $result.Code = 0
    $script:Results.Add($result)
}

# ---------------------------------------------------------------------------
# 3. Optional user settings and verification
# ---------------------------------------------------------------------------
Write-Step '3/3 Verifying removal'

if ($RemoveUserSettings) {
    if (Test-Path -LiteralPath $settingsDir) {
        $settingsLocked = @(Get-RevitLockedFiles -Path @($settingsDir))
        if ($settingsLocked.Count -gt 0) {
            Fail -Code 3 -Message ('User settings are still in use: {0}' -f ($settingsLocked -join '; ')) -Hint 'Close Revit (all instances) and re-run. If the error persists, delete the folder manually.'
        }

        try {
            Remove-Item -LiteralPath $settingsDir -Recurse -Force -Confirm:$false
        }
        catch {
            Fail -Code 3 -Message ('Could not remove user settings "{0}": {1}' -f $settingsDir, $_.Exception.Message) -Hint 'Close Revit (all instances) and re-run. If the error persists, delete the folder manually.'
        }

        if (Test-Path -LiteralPath $settingsDir) {
            Fail -Code 3 -Message ('User settings are still present after removal: {0}' -f $settingsDir) -Hint 'Close Revit (all instances) and re-run. If the error persists, delete the folder manually.'
        }

        $script:SettingsRemoved = 'Yes'
        Write-Ok ('Removed user settings: {0}' -f $settingsDir)
    }
    else {
        $script:SettingsRemoved = 'No (already absent)'
        Write-Info 'User settings were not present (nothing to remove).'
    }
}

$remaining = @()
foreach ($year in $years) {
    $addinTarget = Get-RevitAddinManifestPath -Year $year
    $installDir = Get-RevitAddinAssemblyDir -Year $year
    if (Test-Path -LiteralPath $addinTarget) {
        $remaining += $addinTarget
    }
    if (Test-Path -LiteralPath $installDir) {
        $remaining += $installDir
    }
}

$blocked = @($script:Results | Where-Object { $_.Status -eq 'LOCKED' -or $_.Status -eq 'FAILED' })
$removedCount = @($script:Results | Where-Object { $_.Status -eq 'REMOVED' }).Count

if ($blocked.Count -gt 0) {
    $blockedYears = (@($blocked | ForEach-Object { $_.Year }) -join ', ')
    $exitCode = 1
    if (@($blocked | Where-Object { $_.Code -eq 3 }).Count -gt 0) {
        $exitCode = 3
    }

    Write-Host ''
    Write-Host ('Uninstall incomplete for Revit {0}.' -f $blockedYears) -ForegroundColor Red
    Write-UninstallSummary -Status 'FAILED' -ExitCode $exitCode -Reason ('Could not remove the add-in from Revit {0}.' -f $blockedYears) -Hint 'Close the affected Revit version (all instances), wait a few seconds and run this script again. The script never kills Revit.'
    exit $exitCode
}

if ($remaining.Count -gt 0) {
    Fail -Code 1 -Message ('These paths still exist after uninstall: {0}' -f ($remaining -join '; ')) -Hint 'Close Revit (all instances) and re-run, or delete the paths manually.'
}

Write-Host ''
Write-Host 'Uninstall complete.' -ForegroundColor Green
Write-UninstallSummary -Status 'SUCCESS' -ExitCode 0
if ($removedCount -eq 0) {
    Write-Host 'Nothing was installed: every targeted year was already clean.' -ForegroundColor DarkGray
}
Write-Host ('The "{0}" tab no longer appears after the targeted Revit version(s) are restarted.' -f $script:RevitProductName) -ForegroundColor Cyan
Write-Host ''

exit 0
