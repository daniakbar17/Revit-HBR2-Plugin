<#
.SYNOPSIS
    Builds and deploys the HBR 2 Rebar Builder add-in for Autodesk Revit 2025,
    2026 and/or 2027.

.DESCRIPTION
    Non-interactive, multi-version deployment script that is safe for CI
    pipelines and AI agents. It never prompts (no Read-Host, no confirmation
    prompts), prints deterministic [ OK ] / [WARN] / [FAIL] lines and always
    finishes with a machine-readable DEPLOYMENT SUMMARY block plus a process
    exit code.

    Build contract (BoredpileRebarBuilder.csproj):
        2025 -> net8.0-windows   -> %APPDATA%\Autodesk\Revit\Addins\2025
        2026 -> net8.0-windows   -> %APPDATA%\Autodesk\Revit\Addins\2026
        2027 -> net10.0-windows  -> %APPDATA%\Autodesk\Revit\Addins\2027

        dotnet build <csproj> -p:RevitYear=<Year> [-p:RevitDir=<path>]
        output: bin\<Configuration>\Revit<Year>\<TargetFramework>\

    Installed files per year:
        %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder.addin
        %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder\BoredpileRebarBuilder.dll
        %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder\presets\*.json

    Safety: the compiled assembly is inspected before it is copied. A
    net10.0-windows build can never be deployed into the Revit 2025/2026
    Addins folder (and a net8 build can never reach Revit 2027). Other add-ins
    are never removed; a leftover legacy manifest is only reported.

.PARAMETER RevitYear
    Target year: 2025, 2026, 2027 or All (default). With All, only the years
    that are installed on this machine are built and deployed; missing years
    are skipped with a [WARN]. Preflight fails with exit code 2 only when none
    of Revit 2025/2026/2027 is installed.

.PARAMETER RevitDir
    Program folder that contains RevitAPI.dll (usually
    C:\Program Files\Autodesk\Revit <Year>). When omitted every year is
    auto-detected (default path, registry, uninstall entries, drives C-G).
    With -RevitYear All the path is used for the year it mentions and the other
    years are auto-detected.

.PARAMETER Configuration
    Build configuration to deploy (Release by default).

.PARAMETER SkipBuild
    Deploy the existing build output without running dotnet build first.

.OUTPUTS
    Exit codes:
      0  Success (at least one year deployed, nothing failed).
      1  Unexpected error (build failure, missing build output, verification failure).
      2  Preflight failure (project/manifest/.NET 10 SDK, no supported Revit installed).
      3  Install folder locked or not writable (close Revit and retry).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2026

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear All -SkipBuild

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2027 -RevitDir 'D:\Program Files\Autodesk\Revit 2027'
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [string]$RevitDir = '',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

# Never block on a prompt, even if the caller passes -Confirm / -Debug.
$ConfirmPreference = 'None'
$DebugPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'

# Deterministic child-process behaviour (no first-run banners, no telemetry).
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

$script:SummaryConfiguration = $Configuration
$script:SummaryRequested = $RevitYear
$script:Results = New-Object 'System.Collections.Generic.List[object]'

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

function Write-DeploymentSummary {
    param(
        [Parameter(Mandatory = $true)][string]$Status,
        [Parameter(Mandatory = $true)][int]$ExitCode,
        [string]$Reason = '',
        [string]$Hint = ''
    )

    Write-Host ''
    Write-Host '===== DEPLOYMENT SUMMARY ====='
    Write-Host ('STATUS: {0}' -f $Status)
    Write-Host ('EXITCODE: {0}' -f $ExitCode)
    Write-Host ('CONFIGURATION: {0}' -f $script:SummaryConfiguration)
    Write-Host ('REQUESTED: {0}' -f $script:SummaryRequested)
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
        Write-Host ('  TFM: {0}' -f $result.TargetFramework)
        if ([string]::IsNullOrWhiteSpace($result.RevitDir)) {
            Write-Host '  REVITDIR: (not detected)'
        }
        else {
            Write-Host ('  REVITDIR: {0}' -f $result.RevitDir)
            Write-Host ('  REVITDIR_SOURCE: {0}' -f $result.RevitDirSource)
        }
        Write-Host ('  BUILD: {0}' -f $result.Build)
        if (-not [string]::IsNullOrWhiteSpace($result.Message)) {
            Write-Host ('  MESSAGE: {0}' -f $result.Message)
        }
        Write-Host ('  MANIFEST: {0}' -f $result.Manifest)
        Write-Host ('  ASSEMBLY: {0}' -f (Join-Path $result.InstallDir $script:RevitAssemblyFileName))
        Write-Host ('  PRESETS: {0}' -f $result.PresetsInstalled)
        Write-Host ('  FILES_INSTALLED: {0}' -f $result.FilesInstalled)
        Write-Host ('  REVIT_RUNNING: {0}' -f $result.RevitRunning)
        Write-Host ('  RESTART_REQUIRED: {0}' -f $result.RestartRequired)
    }

    Write-Host ''
}

function Fail {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [string]$Hint = '',
        [int]$Code = 1
    )

    Write-Host ''
    Write-Host '[FAIL] Deployment aborted.' -ForegroundColor Red
    Write-Host ('       Reason : {0}' -f $Message) -ForegroundColor Red
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('       Action : {0}' -f $Hint) -ForegroundColor Yellow
    }

    Write-DeploymentSummary -Status 'FAILED' -ExitCode $Code -Reason $Message -Hint $Hint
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
    Fail -Code 2 -Message ('Shared helper not found: {0}' -f $helperPath) -Hint 'Restore the repository scripts folder (git checkout) and retry.'
}

. $helperPath

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
$repoRoot = Split-Path -Parent $PSScriptRoot
$projectDir = Join-Path $repoRoot 'src\BoredpileRebarBuilder'
$projectPath = Join-Path $projectDir 'BoredpileRebarBuilder.csproj'
$addinSource = Join-Path $repoRoot $script:RevitManifestFileName
$presetsSourceDir = Join-Path $repoRoot $script:RevitPresetsFolderName

$requestedYears = @(Resolve-RevitYears -RevitYear $RevitYear)

$providedYear = ''
if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
    $providedYear = Get-RevitYearFromPath -Path $RevitDir
}

Write-Host ''
if ($RevitYear -eq 'All') {
    Write-Host ('{0} - multi-version deployment (Revit 2025/2026/2027)' -f $script:RevitProductName) -ForegroundColor Cyan
}
else {
    Write-Host ('{0} - Revit {1} deployment' -f $script:RevitProductName, $RevitYear) -ForegroundColor Cyan
}
Write-Host ('  Project : {0}' -f $projectPath)
if ($RevitYear -eq 'All') {
    Write-Host '  Target  : every installed Revit among 2025, 2026 and 2027'
}
else {
    Write-Host ('  Target  : Revit {0}' -f $RevitYear)
}
if ($SkipBuild) {
    Write-Host '  Mode    : deploy existing build (-SkipBuild)'
}
else {
    Write-Host '  Mode    : build + deploy'
}
Write-Host ''

# ---------------------------------------------------------------------------
# 1. Preflight
# ---------------------------------------------------------------------------
Write-Step '1/4 Preflight checks'

if (-not (Test-Path -LiteralPath $projectPath)) {
    Fail -Code 2 -Message ('Project file not found: {0}' -f $projectPath) -Hint 'Run the script from a checkout of the repository: .\scripts\Deploy-Revit.ps1'
}

if (-not (Test-Path -LiteralPath $addinSource)) {
    Fail -Code 2 -Message ('Add-in manifest not found: {0}' -f $addinSource) -Hint 'Restore the repository files (git checkout) and retry.'
}

Write-Ok ('Project file found: {0}' -f $projectPath)
Write-Ok ('Manifest found: {0}' -f $addinSource)

$presetFiles = @()
if (Test-Path -LiteralPath $presetsSourceDir) {
    $presetFiles = @(Get-ChildItem -LiteralPath $presetsSourceDir -Filter '*.json' -File -ErrorAction SilentlyContinue | Sort-Object -Property Name)
}

if ($presetFiles.Count -eq 0) {
    Write-Warn ('No preset JSON files found in {0}; the add-in is deployed without shipped presets.' -f $presetsSourceDir)
}
else {
    Write-Ok ('Presets found: {0} file(s) in {1}' -f $presetFiles.Count, $presetsSourceDir)
}

if ($SkipBuild) {
    Write-Info 'Skipping .NET SDK check (-SkipBuild).'
}
else {
    $dotnetCommand = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
    if ($null -eq $dotnetCommand) {
        Fail -Code 2 -Message 'The .NET SDK was not found: "dotnet" is not on PATH.' -Hint 'Install the .NET 10 SDK, then reopen the terminal: winget install Microsoft.DotNet.SDK.10'
    }

    $dotnetSdks = @(& dotnet --list-sdks)
    if ($LASTEXITCODE -ne 0) {
        Fail -Code 2 -Message ('"dotnet --list-sdks" failed with exit code {0}.' -f $LASTEXITCODE) -Hint 'Repair the .NET SDK installation, or reinstall it: winget install Microsoft.DotNet.SDK.10'
    }

    # SDK 10 can build net8.0-windows and net10.0-windows; no .NET 8 SDK needed.
    $sdk10 = $dotnetSdks | Where-Object { $_ -match '^\s*10\.' } | Select-Object -First 1
    if (-not $sdk10) {
        if ($dotnetSdks.Count -gt 0) {
            $detected = $dotnetSdks -join '; '
        }
        else {
            $detected = '(none)'
        }

        Fail -Code 2 -Message ('.NET 10 SDK not found. Detected SDKs: {0}' -f $detected) -Hint 'Install it with: winget install Microsoft.DotNet.SDK.10   (then reopen the terminal)'
    }

    Write-Ok ('Found .NET 10 SDK: {0}' -f $sdk10.Trim())
}

# ---------------------------------------------------------------------------
# 2. Resolve target deliveries
# ---------------------------------------------------------------------------
Write-Step '2/4 Resolving target Revit versions'

if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
    if ($RevitYear -eq 'All') {
        if ($providedYear -eq '') {
            Write-Warn ('-RevitDir does not mention a Revit year ({0}); auto-detecting every year instead.' -f $RevitDir.Trim())
        }
        else {
            Write-Info ('-RevitDir will be used for Revit {0}; the other years are auto-detected.' -f $providedYear)
        }
    }
    elseif ($providedYear -ne '' -and $providedYear -ne $RevitYear) {
        Write-Warn ('-RevitDir looks like Revit {0} but -RevitYear is {1}; the folder is used as-is.' -f $providedYear, $RevitYear)
    }
}

$planned = New-Object 'System.Collections.Generic.List[object]'

foreach ($year in $requestedYears) {
    $usePath = ''
    if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
        if ($RevitYear -ne 'All') {
            $usePath = $RevitDir
        }
        elseif ($providedYear -eq $year) {
            $usePath = $RevitDir
        }
    }

    $resolved = Resolve-RevitInstallDir -Year $year -RequestedPath $usePath

    if (-not [string]::IsNullOrWhiteSpace($resolved.Error)) {
        Fail -Code 2 -Message $resolved.Error -Hint ('Pass the folder that contains RevitAPI.dll for Revit {0}, e.g. -RevitDir "C:\Program Files\Autodesk\Revit {0}".' -f $year)
    }

    if ([string]::IsNullOrWhiteSpace($resolved.Path)) {
        if ($RevitYear -eq 'All') {
            Write-Warn ('Revit {0} is not installed - skipped.' -f $year)
            $planned.Add([pscustomobject]@{
                    Year   = $year
                    Status = 'SKIPPED'
                    Path   = ''
                    Source = 'not-installed'
                    Info   = (Get-RevitVersionInfo -Year $year)
                })
            continue
        }

        $searchedText = ''
        if ($resolved.Candidates.Count -gt 0) {
            $searchedText = [Environment]::NewLine + (($resolved.Candidates | ForEach-Object { '  - ' + $_ }) -join [Environment]::NewLine) + [Environment]::NewLine + ('  - registry: HKLM\SOFTWARE\Autodesk\Revit\{0} and Uninstall entries' -f $year) + [Environment]::NewLine + ('  - common paths: <drive>\Program Files\Autodesk\Revit {0}' -f $year)
        }

        Fail -Code 2 -Message ('Revit {0} was not found: no RevitAPI.dll in any known location.{1}' -f $year, $searchedText) -Hint ('Install Revit {0}, or pass the program folder explicitly: -RevitYear {0} -RevitDir "D:\Program Files\Autodesk\Revit {0}"' -f $year)
    }

    Write-Ok ('Revit {0} detected: {1} ({2})' -f $year, $resolved.Path, $resolved.Source)
    $planned.Add([pscustomobject]@{
            Year   = $year
            Status = 'PLANNED'
            Path   = $resolved.Path
            Source = $resolved.Source
            Info   = (Get-RevitVersionInfo -Year $year)
        })
}

$installable = @($planned | Where-Object { $_.Status -eq 'PLANNED' })
if ($installable.Count -eq 0) {
    Fail -Code 2 -Message 'No supported Revit installation was found: none of Revit 2025, 2026 or 2027 is installed on this machine.' -Hint 'Install Revit 2025, 2026 or 2027 (x64). If Revit is installed in a non-default folder, pass -RevitYear <year> -RevitDir "<folder with RevitAPI.dll>".'
}

# ---------------------------------------------------------------------------
# 3. Build and install, year by year
# ---------------------------------------------------------------------------
function Invoke-RevitYearDeployment {
    param(
        [Parameter(Mandatory = $true)][string]$Year,
        [Parameter(Mandatory = $true)][string]$YearRevitDir,
        [Parameter(Mandatory = $true)][string]$YearRevitDirSource,
        [Parameter(Mandatory = $true)][string]$Configuration,
        [switch]$SkipBuild
    )

    $info = Get-RevitVersionInfo -Year $Year
    $tfm = $info.TargetFramework
    $addinsRoot = Get-RevitAddinsRoot -Year $Year
    $installDir = Get-RevitAddinAssemblyDir -Year $Year
    $addinTarget = Get-RevitAddinManifestPath -Year $Year

    $result = [pscustomobject]@{
        Year             = $Year
        Status           = 'FAILED'
        Code             = 1
        Message          = ''
        Hint             = ''
        TargetFramework  = $tfm
        RevitDir         = $YearRevitDir
        RevitDirSource   = $YearRevitDirSource
        Build            = 'skipped'
        BuildOutput      = ''
        InstallDir       = $installDir
        Manifest         = $addinTarget
        PresetsInstalled = 0
        FilesInstalled   = 0
        RevitRunning     = 'No'
        RestartRequired  = 'No'
    }

    Write-Step ('3/4 Deploying Revit {0} ({1})' -f $Year, $tfm)

    # --- running process of exactly this year ---------------------------------
    $processes = @(Get-RevitProcessesForYear -Year $Year)
    if ($processes.Count -gt 0) {
        $result.RevitRunning = 'Yes'
        $processIds = ($processes | ForEach-Object { [string]$_.Id }) -join ', '
        Write-Warn ('Revit {0} is running (PID: {1}).' -f $Year, $processIds)
        Write-Warn ('If the add-in folder is locked, close Revit {0} (all instances) and run this script again.' -f $Year)
    }
    else {
        Write-Ok ('Revit {0} is not running.' -f $Year)

        $unknownPathProcesses = @(Get-RevitProcessesWithoutPath)
        if ($unknownPathProcesses.Count -gt 0) {
            $unknownIds = ($unknownPathProcesses | ForEach-Object { [string]$_.Id }) -join ', '
            Write-Warn ('Revit process(es) {0} are running but their executable path could not be read; they may belong to this version.' -f $unknownIds)
        }
    }

    # --- build ----------------------------------------------------------------
    if (-not $SkipBuild) {
        $buildArguments = @(
            'build', $projectPath, '-c', $Configuration, '--nologo',
            ('-p:RevitYear={0}' -f $Year)
        )
        if (-not [string]::IsNullOrWhiteSpace($YearRevitDir)) {
            $buildArguments += ('-p:RevitDir={0}' -f $YearRevitDir)
            # BoredpileRebarBuilder.csproj still resolves the API from RevitApiDir.
            $buildArguments += ('-p:RevitApiDir={0}' -f $YearRevitDir)
        }

        Write-Host ('Building {0} for Revit {1} ({2})...' -f [System.IO.Path]::GetFileName($projectPath), $Year, $tfm) -ForegroundColor DarkGray
        & dotnet @buildArguments
        $buildExitCode = $LASTEXITCODE
        if ($buildExitCode -ne 0) {
            $result.Code = 1
            $result.Message = ('dotnet build failed with exit code {0} for Revit {1} ({2}).' -f $buildExitCode, $Year, $tfm)
            $result.Hint = 'Fix the compile errors above, then re-run. Use -SkipBuild only if bin\ already contains a good build for this year.'
            return $result
        }

        $result.Build = 'ok'
        Write-Ok ('Build succeeded for Revit {0}.' -f $Year)
    }
    else {
        Write-Info ('Skipping build (-SkipBuild) for Revit {0}.' -f $Year)
    }

    # --- locate build output ---------------------------------------------------
    $outputDir = Get-RevitBuildOutputDir -ProjectDir $projectDir -Configuration $Configuration -Year $Year
    if ([string]::IsNullOrWhiteSpace($outputDir)) {
        $yearRoot = Get-RevitBuildYearRoot -ProjectDir $projectDir -Configuration $Configuration -Year $Year
        $result.Code = 1
        $result.Message = ('Build output not found for Revit {0}: expected {1}\{2} (or bin\{3} for a single-target build).' -f $Year, $yearRoot, $tfm, $Configuration)
        $result.Hint = 'Run the script without -SkipBuild so the project is compiled first.'
        return $result
    }

    $result.BuildOutput = $outputDir

    # --- refuse a wrong target framework --------------------------------------
    $frameworkCheck = Test-RevitBuildOutputMatchesYear -OutputDir $outputDir -Year $Year
    if (-not $frameworkCheck.Ok) {
        $result.Code = 1
        $result.Message = $frameworkCheck.Message
        $result.Hint = ('Rebuild Revit {0} with: dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c {1} -p:RevitYear={0}. Never copy assemblies between Addins year folders.' -f $Year, $Configuration)
        return $result
    }

    if (-not [string]::IsNullOrWhiteSpace($frameworkCheck.Warning)) {
        Write-Warn $frameworkCheck.Warning
    }

    Write-Ok ('Using build output: {0}' -f $outputDir)
    Write-Ok ('Target framework verified for Revit {0}: {1}' -f $Year, $tfm)

    # --- install ---------------------------------------------------------------
    if (-not (Test-Path -LiteralPath $addinsRoot)) {
        New-Item -ItemType Directory -Path $addinsRoot -Force | Out-Null
    }

    $lockedTargets = @(Get-RevitLockedFiles -Path @($addinTarget, $installDir))
    if ($lockedTargets.Count -gt 0) {
        $lockedText = ($lockedTargets | ForEach-Object { '  - ' + $_ }) -join [Environment]::NewLine
        $result.Code = 3
        $result.Message = ('These files are locked by another process (usually a running Revit {0}):{1}{2}' -f $Year, [Environment]::NewLine, $lockedText)
        $result.Hint = ('Close Revit {0} (all instances), wait a few seconds, then run this script again.' -f $Year)
        return $result
    }

    $sourceFiles = @(Get-ChildItem -LiteralPath $outputDir -File | Where-Object { $_.Extension -ne '.addin' })
    $copiedFiles = 0

    try {
        if (Test-Path -LiteralPath $installDir) {
            Remove-Item -LiteralPath $installDir -Recurse -Force -Confirm:$false
        }

        New-Item -ItemType Directory -Path $installDir -Force | Out-Null

        foreach ($file in $sourceFiles) {
            $lowerName = $file.Name.ToLowerInvariant()
            if ($lowerName -eq 'revitapi.dll' -or $lowerName -eq 'revitapiui.dll') {
                Write-Warn ('Skipping {0}: Revit assemblies are supplied by Revit {1} itself.' -f $file.Name, $Year)
                continue
            }

            if ($file.Extension.ToLowerInvariant() -eq '.pdb') {
                Write-Info ('Skipping debug symbols: {0}' -f $file.Name)
                continue
            }

            Copy-Item -LiteralPath $file.FullName -Destination $installDir -Force -Confirm:$false
            $copiedFiles++
        }

        if ($presetFiles.Count -gt 0) {
            $presetsTargetDir = Join-Path $installDir $script:RevitPresetsFolderName
            New-Item -ItemType Directory -Path $presetsTargetDir -Force | Out-Null
            foreach ($preset in $presetFiles) {
                Copy-Item -LiteralPath $preset.FullName -Destination $presetsTargetDir -Force -Confirm:$false
            }
            $result.PresetsInstalled = $presetFiles.Count
        }

        Copy-Item -LiteralPath $addinSource -Destination $addinTarget -Force -Confirm:$false
    }
    catch {
        $result.Code = 3
        $result.Message = ('Could not update "{0}": {1}' -f $installDir, $_.Exception.Message)
        $result.Hint = ('Close Revit {0} (all instances) and re-run. If the error persists, delete the add-in folder manually and retry.' -f $Year)
        return $result
    }

    Write-Ok ('Assemblies copied to {0} ({1} file(s))' -f $installDir, $copiedFiles)
    if ($result.PresetsInstalled -gt 0) {
        Write-Ok ('Presets copied to {0} ({1} file(s))' -f (Join-Path $installDir $script:RevitPresetsFolderName), $result.PresetsInstalled)
    }
    Write-Ok ('Manifest copied to {0}' -f $addinTarget)

    if ($processes.Count -gt 0) {
        $result.RestartRequired = 'Yes'
        Write-Warn ('Revit {0} was running during the copy: RESTART Revit {0} so the add-in is loaded.' -f $Year)
    }

    # --- verify ----------------------------------------------------------------
    $installedDll = Join-Path $installDir $script:RevitAssemblyFileName
    $verificationErrors = @()

    if (-not (Test-Path -LiteralPath $installedDll)) {
        $verificationErrors += ('Missing assembly: {0}' -f $installedDll)
    }

    if (-not (Test-Path -LiteralPath $addinTarget)) {
        $verificationErrors += ('Missing manifest: {0}' -f $addinTarget)
    }

    if ($presetFiles.Count -gt 0) {
        $installedPresets = @(Get-ChildItem -LiteralPath (Join-Path $installDir $script:RevitPresetsFolderName) -Filter '*.json' -File -ErrorAction SilentlyContinue)
        if ($installedPresets.Count -ne $presetFiles.Count) {
            $verificationErrors += ('Expected {0} preset file(s), found {1} in {2}.' -f $presetFiles.Count, $installedPresets.Count, (Join-Path $installDir $script:RevitPresetsFolderName))
        }
    }

    if ($verificationErrors.Count -gt 0) {
        $result.Code = 1
        $result.Message = ($verificationErrors -join '; ')
        $result.Hint = 'Delete the add-in folder and re-run the script. If Revit is running, close it first.'
        return $result
    }

    try {
        [xml]$manifestXml = Get-Content -LiteralPath $addinTarget -Raw -ErrorAction Stop
        $assemblyNode = $manifestXml.SelectSingleNode('/RevitAddIns/AddIn/Assembly')
        if ($null -ne $assemblyNode) {
            $declaredAssembly = [string]$assemblyNode.InnerText
            if ($declaredAssembly -ne $script:RevitManifestAssembly) {
                Write-Warn ("Manifest Assembly is '{0}' (expected '{1}')." -f $declaredAssembly, $script:RevitManifestAssembly)
            }
        }
    }
    catch {
        Write-Warn ('Could not parse the manifest XML: {0}' -f $_.Exception.Message)
    }

    $legacyAddin = Join-Path $addinsRoot ($script:RevitLegacyAddinBaseName + '.addin')
    $legacyFolder = Join-Path $addinsRoot $script:RevitLegacyAddinBaseName
    if ((Test-Path -LiteralPath $legacyAddin) -or (Test-Path -LiteralPath $legacyFolder)) {
        Write-Warn ('A legacy "{0}" add-in is still installed for Revit {1}; it was left untouched.' -f $script:RevitLegacyAddinBaseName, $Year)
        Write-Warn ('Remove it manually or with Uninstall-Revit.ps1 if it is no longer wanted.')
    }

    $installedFiles = @(Get-ChildItem -LiteralPath $installDir -File | Sort-Object -Property Name)
    $result.FilesInstalled = $installedFiles.Count

    Write-Host ('Installed files for Revit {0}:' -f $Year) -ForegroundColor Cyan
    foreach ($file in $installedFiles) {
        Write-Host ('  {0,-42} {1,8:N0} KB' -f $file.Name, ($file.Length / 1KB))
    }

    Write-Ok ('Revit {0} add-in verified.' -f $Year)
    $result.Status = 'OK'
    $result.Code = 0
    return $result
}

$results = New-Object 'System.Collections.Generic.List[object]'
foreach ($item in $planned) {
    if ($item.Status -ne 'PLANNED') {
        $results.Add([pscustomobject]@{
                Year             = $item.Year
                Status           = 'SKIPPED'
                Code             = 0
                Message          = ('Revit {0} is not installed.' -f $item.Year)
                Hint             = ''
                TargetFramework  = $item.Info.TargetFramework
                RevitDir         = ''
                RevitDirSource   = 'not-installed'
                Build            = 'skipped'
                BuildOutput      = ''
                InstallDir       = (Get-RevitAddinAssemblyDir -Year $item.Year)
                Manifest         = (Get-RevitAddinManifestPath -Year $item.Year)
                PresetsInstalled = 0
                FilesInstalled   = 0
                RevitRunning     = 'No'
                RestartRequired  = 'No'
            })
        continue
    }

    $deployment = Invoke-RevitYearDeployment -Year $item.Year -YearRevitDir $item.Path -YearRevitDirSource $item.Source -Configuration $Configuration -SkipBuild:$SkipBuild
    $results.Add($deployment)

    if ($deployment.Status -ne 'OK') {
        Write-Host ''
        Write-Host ('[FAIL] Revit {0}: {1}' -f $item.Year, $deployment.Message) -ForegroundColor Red
        if (-not [string]::IsNullOrWhiteSpace($deployment.Hint)) {
            Write-Host ('       Action : {0}' -f $deployment.Hint) -ForegroundColor Yellow
        }
    }
}

$script:Results = $results

# ---------------------------------------------------------------------------
# 4. Summary
# ---------------------------------------------------------------------------
Write-Step '4/4 Deployment summary'

$okCount = @($results | Where-Object { $_.Status -eq 'OK' }).Count
$failedCount = @($results | Where-Object { $_.Status -eq 'FAILED' }).Count
$skippedCount = @($results | Where-Object { $_.Status -eq 'SKIPPED' }).Count

if ($failedCount -gt 0) {
    $exitCode = 1
    if (@($results | Where-Object { $_.Status -eq 'FAILED' -and $_.Code -eq 3 }).Count -gt 0) {
        $exitCode = 3
    }

    $failedYears = (@($results | Where-Object { $_.Status -eq 'FAILED' } | ForEach-Object { $_.Year }) -join ', ')
    $reason = ('Deployment failed for Revit {0}.' -f $failedYears)
    $hint = 'Close Revit (all instances) if the files were locked, fix build errors, then re-run this script.'
    if ($exitCode -eq 3) {
        $hint = 'Close the affected Revit version (all instances), wait a few seconds, then re-run this script. The script never kills Revit.'
    }

    Write-Host ''
    Write-Host ('Revit {0} deployment FAILED.' -f $failedYears) -ForegroundColor Red
    Write-DeploymentSummary -Status 'FAILED' -ExitCode $exitCode -Reason $reason -Hint $hint
    exit $exitCode
}

Write-Host ''
if ($okCount -gt 0) {
    Write-Host ('Deployment complete for {0} target(s).' -f $okCount) -ForegroundColor Green
}
else {
    Write-Host 'Deployment complete: nothing was installed.' -ForegroundColor Yellow
}

if ($skippedCount -gt 0) {
    Write-Warn ('Skipped (not installed): {0}' -f ((@($results | Where-Object { $_.Status -eq 'SKIPPED' } | ForEach-Object { $_.Year })) -join ', '))
}

Write-DeploymentSummary -Status 'SUCCESS' -ExitCode 0
Write-Host ('Start (or restart) Revit and use the "{0}" tab.' -f $script:RevitProductName) -ForegroundColor Cyan
Write-Host ''

exit 0
