<#
.SYNOPSIS
    Builds the HBR 2 Rebar Builder add-in and packages it as a GitHub Release ZIP
    for Autodesk Revit 2025, 2026 and/or 2027.

.DESCRIPTION
    Non-interactive packaging script (no Read-Host, no confirmation prompts) that
    is safe for CI release jobs and AI agents. It ends with a machine-readable
    PACKAGING SUMMARY block plus a process exit code.

    Build contract (BoredpileRebarBuilder.csproj):
        2025 -> net8.0-windows   -> bin\<Configuration>\Revit2025\net8.0-windows
        2026 -> net8.0-windows   -> bin\<Configuration>\Revit2026\net8.0-windows
        2027 -> net10.0-windows  -> bin\<Configuration>\Revit2027\net10.0-windows

    -RevitYear All (default) produces one multi-version archive:

        HBR2RebarBuilder-Revit2025-2027-v<Version>.zip
          BoredpileRebarBuilder.addin
          presets\*.json
          Revit2025\BoredpileRebarBuilder\...   (net8.0-windows)
          Revit2026\BoredpileRebarBuilder\...   (net8.0-windows)
          Revit2027\BoredpileRebarBuilder\...   (net10.0-windows)
          Install-Revit.ps1
          Install.bat
          Uninstall-Revit.ps1
          Uninstall.bat
          INSTALL.txt

    A single year (-RevitYear 2025|2026|2027) produces that year's ZIP with the
    flat layout:

        HBR2RebarBuilder-Revit<Year>-v<Version>.zip
          BoredpileRebarBuilder.addin
          presets\*.json
          BoredpileRebarBuilder\BoredpileRebarBuilder.dll  (+ runtime dependencies)
          Install-Revit.ps1
          Install.bat
          Uninstall-Revit.ps1
          Uninstall.bat
          INSTALL.txt

    Every build is validated before packaging: a net10.0-windows assembly can
    never be shipped for Revit 2025/2026 (and net8 can never be shipped for
    2027). RevitAPI*.dll, .pdb files and duplicate .addin files are excluded.
    The ZIP entry separators are normalized to "/" for Windows PowerShell 5.1
    compatibility (its Compress-Archive writes backslashes).

.PARAMETER Version
    Release version used in the ZIP file name. A leading "v" is stripped, so both
    -Version 1.0.0 and -Version v1.0.0 produce ...-v1.0.0.zip.

.PARAMETER RevitYear
    Package target: 2025, 2026, 2027 or All (default multi-version ZIP).

.PARAMETER Configuration
    Build configuration to package (Release by default).

.PARAMETER OutputDir
    Folder that receives the ZIP. Relative paths are resolved against the
    repository root. Defaults to "dist".

.PARAMETER RevitDir
    Optional Revit program folder (the one containing RevitAPI.dll). With a
    single -RevitYear it is forwarded to that build; with All it is used for the
    year it mentions and the other years are auto-detected.

.PARAMETER SkipBuild
    Package the existing build output without running dotnet build first.

.OUTPUTS
    Exit codes:
      0  Success.
      1  Unexpected error (build failure, missing build output, archive failure).
      2  Preflight failure (project/manifest/presets/.NET 10 SDK, invalid -RevitDir).
      3  Could not write the output folder or ZIP (file locked / permission).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -Version 1.2.0 -SkipBuild

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -Version 1.2.0 -RevitYear 2026

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -RevitYear 2027 -RevitDir 'D:\Program Files\Autodesk\Revit 2027'
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Version = '1.0.0',

    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$OutputDir = 'dist',

    [string]$RevitDir = '',

    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

# Never block on a prompt, even if the caller passes -Confirm / -Debug.
$ConfirmPreference = 'None'
$DebugPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'
$WarningPreference = 'Continue'

# Deterministic child-process behaviour (no first-run banners, no telemetry).
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

$script:SummaryZipPath = ''
$script:SummaryStagedCount = 0
$script:SummaryBuilds = New-Object 'System.Collections.Generic.List[object]'

# ---------------------------------------------------------------------------
# Logging helpers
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

function Fail {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [string]$Hint = '',
        [int]$Code = 1
    )

    Write-Host ''
    Write-Host '[FAIL] Packaging aborted.' -ForegroundColor Red
    Write-Host ('       Reason : {0}' -f $Message) -ForegroundColor Red
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('       Action : {0}' -f $Hint) -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Host '===== PACKAGING SUMMARY ====='
    Write-Host 'STATUS: FAILED'
    Write-Host ('EXITCODE: {0}' -f $Code)
    Write-Host ('VERSION: {0}' -f $Version)
    Write-Host ('REVITYEAR: {0}' -f $RevitYear)
    Write-Host ('CONFIGURATION: {0}' -f $Configuration)
    if ([string]::IsNullOrEmpty($script:SummaryZipPath)) {
        Write-Host 'ZIP: (not created)'
    }
    else {
        Write-Host ('ZIP: {0}' -f $script:SummaryZipPath)
    }
    foreach ($build in $script:SummaryBuilds) {
        Write-Host ('BUILD_{0}: {1} ({2})' -f $build.Year, $build.Status, $build.TargetFramework)
    }
    Write-Host ''
    exit $Code
}

trap {
    Fail -Message ('Unexpected error: {0}' -f $_.Exception.Message) `
        -Hint 'Re-run the script from a normal PowerShell window to see the full error.' `
        -Code 1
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

if ([System.IO.Path]::IsPathRooted($OutputDir)) {
    $outputRoot = $OutputDir
}
else {
    $outputRoot = Join-Path $repoRoot $OutputDir
}

$stagingRoot = Join-Path $outputRoot '_staging'

$cleanVersion = $Version.Trim()
while ($cleanVersion.StartsWith('v') -or $cleanVersion.StartsWith('V')) {
    $cleanVersion = $cleanVersion.Substring(1)
}
if ([string]::IsNullOrWhiteSpace($cleanVersion)) {
    $cleanVersion = '0.0.0'
}

$isMultiVersion = ($RevitYear -eq 'All')
$packageYears = @(Resolve-RevitYears -RevitYear $RevitYear)

if ($isMultiVersion) {
    $zipName = 'HBR2RebarBuilder-Revit2025-2027-v{0}.zip' -f $cleanVersion
    $archiveYearsLabel = 'Revit 2025 / 2026 / 2027'
}
else {
    $zipName = ('HBR2RebarBuilder-Revit{0}-v{1}.zip' -f $RevitYear, $cleanVersion)
    $archiveYearsLabel = ('Revit {0}' -f $RevitYear)
}
$zipPath = Join-Path $outputRoot $zipName

$providedYear = ''
if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
    $providedYear = Get-RevitYearFromPath -Path $RevitDir
    if ($isMultiVersion -and $providedYear -eq '') {
        Write-Warn ('-RevitDir does not mention a Revit year ({0}); every year is auto-detected.' -f $RevitDir.Trim())
    }
}

Write-Host ''
Write-Host ('{0} - {1} release packaging' -f $script:RevitProductName, $archiveYearsLabel) -ForegroundColor Cyan
Write-Host ('  Version : v{0}' -f $cleanVersion)
Write-Host ('  Project : {0}' -f $projectPath)
Write-Host ('  Zip     : {0}' -f $zipPath)
if ($SkipBuild) {
    Write-Host '  Mode    : package existing build (-SkipBuild)'
}
else {
    Write-Host '  Mode    : build + package'
}
Write-Host ''

# ---------------------------------------------------------------------------
# 1. Preflight
# ---------------------------------------------------------------------------
Write-Step '1/7 Preflight checks'

if (-not (Test-Path -LiteralPath $projectPath)) {
    Fail -Code 2 `
        -Message ('Project file not found: {0}' -f $projectPath) `
        -Hint 'Run the script from a checkout of the repository: .\scripts\Package-Release.ps1'
}

if (-not (Test-Path -LiteralPath $addinSource)) {
    Fail -Code 2 `
        -Message ('Add-in manifest not found: {0}' -f $addinSource) `
        -Hint 'Restore the repository files (git checkout) and retry.'
}

Write-Ok ('Project file found: {0}' -f $projectPath)
Write-Ok ('Manifest found: {0}' -f $addinSource)

$presetFiles = @()
if (Test-Path -LiteralPath $presetsSourceDir) {
    $presetFiles = @(Get-ChildItem -LiteralPath $presetsSourceDir -Filter '*.json' -File -ErrorAction SilentlyContinue | Sort-Object -Property Name)
}

if ($presetFiles.Count -eq 0) {
    Fail -Code 2 `
        -Message ('No preset JSON files found in {0}.' -f $presetsSourceDir) `
        -Hint 'Restore the presets\*.json files (git checkout) and retry: the release ZIP must ship them.'
}

Write-Ok ('Presets found: {0} file(s) in {1}' -f $presetFiles.Count, $presetsSourceDir)

if ($SkipBuild) {
    Write-Info 'Skipping .NET SDK check (-SkipBuild).'
}
else {
    $dotnetCommand = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
    if ($null -eq $dotnetCommand) {
        Fail -Code 2 `
            -Message 'The .NET SDK was not found: "dotnet" is not on PATH.' `
            -Hint 'Install the .NET 10 SDK, then reopen the terminal: winget install Microsoft.DotNet.SDK.10'
    }

    $dotnetSdks = @(& dotnet --list-sdks)
    if ($LASTEXITCODE -ne 0) {
        Fail -Code 2 `
            -Message ('"dotnet --list-sdks" failed with exit code {0}.' -f $LASTEXITCODE) `
            -Hint 'Repair the .NET SDK installation, or reinstall it: winget install Microsoft.DotNet.SDK.10'
    }

    # SDK 10 builds net8.0-windows (2025/2026) and net10.0-windows (2027).
    $sdk10 = $dotnetSdks | Where-Object { $_ -match '^\s*10\.' } | Select-Object -First 1
    if (-not $sdk10) {
        if ($dotnetSdks.Count -gt 0) {
            $detected = $dotnetSdks -join '; '
        }
        else {
            $detected = '(none)'
        }

        Fail -Code 2 `
            -Message ('.NET 10 SDK not found. Detected SDKs: {0}' -f $detected) `
            -Hint 'Install it with: winget install Microsoft.DotNet.SDK.10   (then reopen the terminal)'
    }

    Write-Ok ('Found .NET 10 SDK: {0}' -f $sdk10.Trim())
}

# ---------------------------------------------------------------------------
# 2. Build every requested year
# ---------------------------------------------------------------------------
Write-Step ('2/7 Build ({0})' -f $Configuration)

$buildPlan = New-Object 'System.Collections.Generic.List[object]'

foreach ($year in $packageYears) {
    $info = Get-RevitVersionInfo -Year $year
    if ($null -eq $info) {
        Fail -Code 2 -Message ('Unsupported Revit year: {0}' -f $year) -Hint 'Use -RevitYear 2025, 2026, 2027 or All.'
    }

    $plan = [pscustomobject]@{
        Year            = $year
        TargetFramework = $info.TargetFramework
        RevitDir        = ''
        RevitDirSource  = 'not-detected'
        OutputDir       = ''
        Status          = 'PENDING'
        Message         = ''
    }

    $usePath = ''
    if (-not [string]::IsNullOrWhiteSpace($RevitDir)) {
        if (-not $isMultiVersion) {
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

    if (-not [string]::IsNullOrWhiteSpace($resolved.Path)) {
        $plan.RevitDir = $resolved.Path
        $plan.RevitDirSource = $resolved.Source
        Write-Ok ('Revit {0} API source: {1} ({2})' -f $year, $resolved.Path, $resolved.Source)
    }
    else {
        Write-Info ('Revit {0} was not detected; relying on the project default API reference.' -f $year)
    }

    if (-not $SkipBuild) {
        $buildArguments = @(
            'build', $projectPath, '-c', $Configuration, '--nologo',
            ('-p:RevitYear={0}' -f $year)
        )
        if (-not [string]::IsNullOrWhiteSpace($plan.RevitDir)) {
            $buildArguments += ('-p:RevitDir={0}' -f $plan.RevitDir)
            # BoredpileRebarBuilder.csproj still resolves the API from RevitApiDir.
            $buildArguments += ('-p:RevitApiDir={0}' -f $plan.RevitDir)
        }

        Write-Host ('Building Revit {0} ({1})...' -f $year, $info.TargetFramework) -ForegroundColor DarkGray
        & dotnet @buildArguments
        $buildExitCode = $LASTEXITCODE
        if ($buildExitCode -ne 0) {
            $plan.Status = 'FAILED'
            $plan.Message = ('dotnet build failed with exit code {0} for Revit {1} ({2}).' -f $buildExitCode, $year, $info.TargetFramework)
            $script:SummaryBuilds.Add($plan)
            Fail -Message $plan.Message -Hint 'Fix the compile errors above, then re-run. Use -SkipBuild only if bin\ contains a good build for every requested year.'
        }

        $plan.Status = 'BUILT'
        Write-Ok ('Build succeeded for Revit {0}.' -f $year)
    }
    else {
        $plan.Status = 'SKIPPED'
        Write-Info ('Skipping build (-SkipBuild) for Revit {0}.' -f $year)
    }

    $outputDir = Get-RevitBuildOutputDir -ProjectDir $projectDir -Configuration $Configuration -Year $year
    if ([string]::IsNullOrWhiteSpace($outputDir)) {
        $yearRoot = Get-RevitBuildYearRoot -ProjectDir $projectDir -Configuration $Configuration -Year $year
        $plan.Status = 'FAILED'
        $plan.Message = ('Build output not found for Revit {0}: expected {1}\{2} (or bin\{3} for a single-target build).' -f $year, $yearRoot, $info.TargetFramework, $Configuration)
        $script:SummaryBuilds.Add($plan)
        Fail -Message $plan.Message -Hint 'Run the script without -SkipBuild so the project is compiled first.'
    }

    $frameworkCheck = Test-RevitBuildOutputMatchesYear -OutputDir $outputDir -Year $year
    if (-not $frameworkCheck.Ok) {
        $plan.Status = 'FAILED'
        $plan.Message = $frameworkCheck.Message
        $script:SummaryBuilds.Add($plan)
        Fail -Message $plan.Message -Hint ('Rebuild Revit {0} with: dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c {1} -p:RevitYear={0}. Never package assemblies from another year folder.' -f $year, $Configuration)
    }

    if (-not [string]::IsNullOrWhiteSpace($frameworkCheck.Warning)) {
        Write-Warn $frameworkCheck.Warning
    }

    $plan.OutputDir = $outputDir
    Write-Ok ('Using build output for Revit {0}: {1}' -f $year, $outputDir)
    Write-Ok ('Target framework verified for Revit {0}: {1}' -f $year, $info.TargetFramework)
    $script:SummaryBuilds.Add($plan)
    $buildPlan.Add($plan)
}

# ---------------------------------------------------------------------------
# 3. Stage the build output
# ---------------------------------------------------------------------------
Write-Step '3/7 Collecting build output'

if (-not (Test-Path -LiteralPath $outputRoot)) {
    try {
        New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
    }
    catch {
        Fail -Code 3 `
            -Message ('Could not create the output folder {0}: {1}' -f $outputRoot, $_.Exception.Message) `
            -Hint 'Pick another location with -OutputDir, or close whatever is locking it.'
    }
}

if (Test-Path -LiteralPath $stagingRoot) {
    try {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force -Confirm:$false
    }
    catch {
        Fail -Code 3 `
            -Message ('Could not clean the staging folder {0}: {1}' -f $stagingRoot, $_.Exception.Message) `
            -Hint 'Close any editor or explorer window holding files in that folder and retry.'
    }
}

New-Item -ItemType Directory -Path $stagingRoot -Force | Out-Null

# Runtime dependencies are copied as-is; symbols, duplicate manifests, the
# Revit API assemblies (which Revit supplies itself) and any build-time presets
# copy (the repository presets\ folder is authoritative) are never shipped.
$excludedExtensions = @('.pdb', '.addin')
$excludedNames = @('revitapi.dll', 'revitapiui.dll')
$stagedFiles = New-Object 'System.Collections.Generic.List[string]'

function Copy-BuildOutputToStaging {
    param(
        [Parameter(Mandatory = $true)][string]$SourceDir,
        [Parameter(Mandatory = $true)][string]$DestinationDir
    )

    if (-not (Test-Path -LiteralPath $DestinationDir)) {
        New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null
    }

    $copied = 0
    foreach ($item in @(Get-ChildItem -LiteralPath $SourceDir -Recurse -File -ErrorAction SilentlyContinue)) {
        if ($excludedExtensions -contains $item.Extension.ToLowerInvariant()) {
            continue
        }

        if ($excludedNames -contains $item.Name.ToLowerInvariant()) {
            Write-Info ('Excluded Revit API assembly: {0}' -f $item.Name)
            continue
        }

        $relativePath = $item.FullName.Substring($SourceDir.Length).TrimStart('\')
        if ($relativePath -match ('(?i)^' + [regex]::Escape($script:RevitPresetsFolderName) + '(\\|/)')) {
            continue
        }

        $destinationPath = Join-Path $DestinationDir $relativePath
        $destinationParent = Split-Path -Parent $destinationPath

        if (-not (Test-Path -LiteralPath $destinationParent)) {
            New-Item -ItemType Directory -Path $destinationParent -Force | Out-Null
        }

        Copy-Item -LiteralPath $item.FullName -Destination $destinationPath -Force -Confirm:$false
        $stagedFiles.Add(($relativePath -replace '\\', '/'))
        $copied++
    }

    return $copied
}

$buildManifest = New-Object 'System.Collections.Generic.List[object]'

foreach ($plan in $buildPlan) {
    if ($isMultiVersion) {
        $addinDir = Join-Path (Join-Path $stagingRoot ('Revit' + $plan.Year)) $script:RevitAddinBaseName
        $archiveFolder = ('Revit{0}/{1}' -f $plan.Year, $script:RevitAddinBaseName)
    }
    else {
        $addinDir = Join-Path $stagingRoot $script:RevitAddinBaseName
        $archiveFolder = $script:RevitAddinBaseName
    }

    $copiedCount = Copy-BuildOutputToStaging -SourceDir $plan.OutputDir -DestinationDir $addinDir
    $stagedDll = Join-Path $addinDir $script:RevitAssemblyFileName
    if (-not (Test-Path -LiteralPath $stagedDll)) {
        Fail -Message ('{0} was not staged into {1}.' -f $script:RevitAssemblyFileName, $addinDir) `
            -Hint 'Check that the build output folder still contains the assembly and retry.'
    }

    Write-Ok ('Staged {0} file(s) for Revit {1} into {2}' -f $copiedCount, $plan.Year, $addinDir)

    $buildManifest.Add([pscustomobject]@{
            Year            = $plan.Year
            TargetFramework = $plan.TargetFramework
            Status          = $plan.Status
            ArchiveFolder   = $archiveFolder
            Files           = $copiedCount
        })
}

Copy-Item -LiteralPath $addinSource -Destination (Join-Path $stagingRoot $script:RevitManifestFileName) -Force -Confirm:$false
Write-Ok ('Manifest staged at the archive root: {0}' -f $script:RevitManifestFileName)

$stagedPresetsDir = Join-Path $stagingRoot $script:RevitPresetsFolderName
New-Item -ItemType Directory -Path $stagedPresetsDir -Force | Out-Null
foreach ($preset in $presetFiles) {
    Copy-Item -LiteralPath $preset.FullName -Destination $stagedPresetsDir -Force -Confirm:$false
    $stagedFiles.Add(('{0}/{1}' -f $script:RevitPresetsFolderName, $preset.Name))
}
Write-Ok ('Presets staged at the archive root: {0}\ ({1} file(s))' -f $script:RevitPresetsFolderName, $presetFiles.Count)

$script:SummaryStagedCount = $stagedFiles.Count

# ---------------------------------------------------------------------------
# 4. Generate the end-user installers
# ---------------------------------------------------------------------------
Write-Step '4/7 Generating installer scripts'

$installScript = @'
<#
.SYNOPSIS
    Installs the HBR 2 Rebar Builder add-in for Autodesk Revit 2025/2026/2027 (per-user, no admin).

.DESCRIPTION
    Copies BoredpileRebarBuilder.addin, the matching BoredpileRebarBuilder folder and
    the shared presets\*.json files from this extracted package into
    %APPDATA%\Autodesk\Revit\Addins\<Year>.

    Multi-version ZIPs contain Revit2025\, Revit2026\ and Revit2027\ build folders;
    single-version ZIPs contain one BoredpileRebarBuilder\ folder at the package
    root. This script understands both layouts and always installs the matching
    build: Revit 2025/2026 receive net8.0-windows assemblies, Revit 2027 receives
    the net10.0-windows build.

    Non-interactive: no prompts, no .NET SDK, no administrator rights required.

.PARAMETER RevitYear
    Target year to install: 2025, 2026, 2027 or All (default).
    With All, every year contained in this package that is installed on this PC
    is installed; when detection finds nothing, every year in the package is used.

.PARAMETER ForceAllYears
    Install for every year contained in this package, even when Revit is not detected.

.OUTPUTS
    Exit codes:
      0  Installed and verified.
      1  Unexpected error.
      2  Package incomplete or the requested year is not in this package.
      3  Target folder locked (close Revit and retry).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-Revit.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-Revit.ps1 -RevitYear 2026
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('2025', '2026', '2027', 'All')]
    [string]$RevitYear = 'All',

    [switch]$ForceAllYears
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0
$ConfirmPreference = 'None'
$ProgressPreference = 'SilentlyContinue'

# The packager replaces this marker: 'All' for the multi-version ZIP, the year for a single-version ZIP.
$PackageDefaultYear = '__PACKAGE_DEFAULT_YEAR__'
$KnownYears = @('2025', '2026', '2027')
$AddinBaseName = 'BoredpileRebarBuilder'
$ManifestFileName = 'BoredpileRebarBuilder.addin'
$AssemblyFileName = 'BoredpileRebarBuilder.dll'
$PresetsFolderName = 'presets'

function Stop-Install {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [string]$Hint = '',
        [int]$Code = 1
    )

    Write-Host ''
    Write-Host ('[FAIL] {0}' -f $Message) -ForegroundColor Red
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('       Action : {0}' -f $Hint) -ForegroundColor Yellow
    }
    Write-Host ''
    Write-Host '===== INSTALL SUMMARY ====='
    Write-Host 'STATUS: FAILED'
    Write-Host ('EXITCODE: {0}' -f $Code)
    Write-Host ''
    exit $Code
}

function Test-FileLocked {
    param([Parameter(Mandatory = $true)][string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        return $false
    }

    $stream = $null
    try {
        $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        return $false
    }
    catch [System.IO.IOException] {
        return $true
    }
    catch {
        return $false
    }
    finally {
        if ($null -ne $stream) {
            $stream.Dispose()
        }
    }
}

function Test-RevitInstalled {
    param([Parameter(Mandatory = $true)][string]$Year)

    $candidates = New-Object 'System.Collections.Generic.List[string]'

    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates.Add((Join-Path $env:ProgramFiles ('Autodesk\Revit ' + $Year)))
    }

    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates.Add((Join-Path ${env:ProgramFiles(x86)} ('Autodesk\Revit ' + $Year)))
    }

    $existingDrives = @()
    try {
        $existingDrives = @([System.IO.DriveInfo]::GetDrives() | ForEach-Object { ([string]$_.Name).Substring(0, 2).ToUpperInvariant() })
    }
    catch {
        $existingDrives = @('C:')
    }

    foreach ($drive in @('C:', 'D:', 'E:', 'F:', 'G:')) {
        if ($existingDrives -notcontains $drive) {
            continue
        }
        $candidates.Add([string]::Format('{0}\Program Files\Autodesk\Revit {1}', $drive, $Year))
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $candidate 'Revit.exe') -ErrorAction SilentlyContinue) {
            return $true
        }
        if (Test-Path -LiteralPath (Join-Path $candidate 'RevitAPI.dll') -ErrorAction SilentlyContinue) {
            return $true
        }
    }

    foreach ($key in @(('HKLM:\SOFTWARE\Autodesk\Revit\' + $Year), ('HKCU:\SOFTWARE\Autodesk\Revit\' + $Year))) {
        if (Test-Path -LiteralPath $key) {
            return $true
        }
    }

    return $false
}

function Get-AddinsRoot {
    param([Parameter(Mandatory = $true)][string]$Year)
    return (Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $Year))
}

$packageRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($packageRoot)) {
    Stop-Install -Message 'Cannot determine the package folder. Run Install.bat from the extracted ZIP.' -Code 1
}

if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
    Stop-Install -Message 'The APPDATA environment variable is not defined.' -Code 1
}

$sourceAddin = Join-Path $packageRoot $ManifestFileName
$sourcePresets = Join-Path $packageRoot $PresetsFolderName
$classicFolder = Join-Path $packageRoot $AddinBaseName

$packageYears = @()
foreach ($year in $KnownYears) {
    $nestedDll = Join-Path (Join-Path (Join-Path $packageRoot ('Revit' + $year)) $AddinBaseName) $AssemblyFileName
    if (Test-Path -LiteralPath $nestedDll) {
        $packageYears += $year
    }
}

$classicLayout = Test-Path -LiteralPath (Join-Path $classicFolder $AssemblyFileName)
if ($packageYears.Count -eq 0 -and $classicLayout) {
    if ($PackageDefaultYear -eq 'All') {
        Stop-Install -Message 'Package incomplete: no Revit2025\Revit2026\Revit2027 build folders were found.' `
            -Hint 'Extract the whole ZIP again, keeping every folder together.' -Code 2
    }

    $packageYears = @($PackageDefaultYear)
}

if (-not (Test-Path -LiteralPath $sourceAddin)) {
    Stop-Install -Message ('Package incomplete: {0} was not found.' -f $sourceAddin) `
        -Hint 'Extract the whole ZIP first, then run Install.bat from the extracted folder.' -Code 2
}

if ($packageYears.Count -eq 0) {
    Stop-Install -Message 'Package incomplete: no build output folder was found.' `
        -Hint 'Extract the whole ZIP again, keeping every folder together.' -Code 2
}

$sourcePresetFiles = @()
if (Test-Path -LiteralPath $sourcePresets) {
    $sourcePresetFiles = @(Get-ChildItem -LiteralPath $sourcePresets -Filter '*.json' -File -ErrorAction SilentlyContinue)
}

if ($packageYears.Count -gt 0 -and $sourcePresetFiles.Count -eq 0) {
    Write-Host ('[WARN] No preset JSON files were found in {0}; the add-in is installed without shipped presets.' -f $sourcePresets) -ForegroundColor Yellow
}

if ($RevitYear -eq 'All') {
    $requestedYears = @($packageYears)
}
else {
    $requestedYears = @($RevitYear)
    if ($packageYears -notcontains $RevitYear) {
        Stop-Install -Message ('This package does not contain a build for Revit {0} (available: {1}).' -f $RevitYear, ($packageYears -join ', ')) `
            -Hint 'Download the matching package or run without -RevitYear to install every year in this ZIP.' -Code 2
    }
}

$targetYears = @()
if ($RevitYear -eq 'All' -and -not $ForceAllYears) {
    foreach ($year in $requestedYears) {
        if (Test-RevitInstalled -Year $year) {
            $targetYears += $year
        }
    }
}
else {
    $targetYears = @($requestedYears)
}

if ($targetYears.Count -eq 0) {
    Write-Host '[WARN] No installed Revit 2025/2026/2027 was detected; installing for every year in this package.' -ForegroundColor Yellow
    $targetYears = @($requestedYears)
}

Write-Host ''
Write-Host 'HBR 2 Rebar Builder - Install for Autodesk Revit' -ForegroundColor Cyan
Write-Host ('  Package : {0}' -f $packageRoot)
Write-Host ('  Years   : {0}' -f ($targetYears -join ', '))
Write-Host ('  Presets : {0} file(s)' -f $sourcePresetFiles.Count)
Write-Host ''

$installed = New-Object 'System.Collections.Generic.List[object]'

foreach ($year in $targetYears) {
    $sourceFolder = Join-Path (Join-Path $packageRoot ('Revit' + $year)) $AddinBaseName
    if (-not (Test-Path -LiteralPath (Join-Path $sourceFolder $AssemblyFileName))) {
        if ($classicLayout -and $PackageDefaultYear -eq $year) {
            $sourceFolder = $classicFolder
        }
        else {
            Stop-Install -Message ('Package incomplete: no build for Revit {0} was found.' -f $year) `
                -Hint 'Extract the whole ZIP again, keeping every folder together.' -Code 2
        }
    }

    $addinsRoot = Get-AddinsRoot -Year $year
    $targetAddin = Join-Path $addinsRoot $ManifestFileName
    $targetFolder = Join-Path $addinsRoot $AddinBaseName
    $targetDll = Join-Path $targetFolder $AssemblyFileName
    $targetPresets = Join-Path $targetFolder $PresetsFolderName

    Write-Host ('== Installing Revit {0}' -f $year) -ForegroundColor Cyan
    Write-Host ('   Source : {0}' -f $sourceFolder)
    Write-Host ('   Target : {0}' -f $addinsRoot)

    $revitProcesses = @(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue)
    if ($revitProcesses.Count -gt 0) {
        $processIds = ($revitProcesses | ForEach-Object { [string]$_.Id }) -join ', '
        Write-Host ('[WARN] Revit is running (PID: {0}).' -f $processIds) -ForegroundColor Yellow
        Write-Host '       If the copy fails, close Revit and run Install.bat again.' -ForegroundColor Yellow
    }

    $lockedFiles = @()
    foreach ($target in @($targetAddin, $targetDll)) {
        if (Test-FileLocked -Path $target) {
            $lockedFiles += $target
        }
    }

    if (Test-Path -LiteralPath $targetFolder) {
        foreach ($file in @(Get-ChildItem -LiteralPath $targetFolder -Recurse -File -ErrorAction SilentlyContinue)) {
            if (Test-FileLocked -Path $file.FullName) {
                $lockedFiles += $file.FullName
            }
        }
    }

    $lockedFiles = @($lockedFiles | Select-Object -Unique)
    if ($lockedFiles.Count -gt 0) {
        $lockedText = ($lockedFiles | ForEach-Object { '  - ' + $_ }) -join [Environment]::NewLine
        Stop-Install -Message ("These files are locked by a running Revit {0}:{1}{2}" -f $year, [Environment]::NewLine, $lockedText) `
            -Hint 'Close Revit (all instances), wait a few seconds, then run Install.bat again.' -Code 3
    }

    try {
        if (-not (Test-Path -LiteralPath $addinsRoot)) {
            New-Item -ItemType Directory -Path $addinsRoot -Force | Out-Null
        }

        if (Test-Path -LiteralPath $targetFolder) {
            Remove-Item -LiteralPath $targetFolder -Recurse -Force -Confirm:$false
        }

        Copy-Item -LiteralPath $sourceFolder -Destination $addinsRoot -Recurse -Force -Confirm:$false
        Copy-Item -LiteralPath $sourceAddin -Destination $targetAddin -Force -Confirm:$false

        if ($sourcePresetFiles.Count -gt 0) {
            New-Item -ItemType Directory -Path $targetPresets -Force | Out-Null
            foreach ($preset in $sourcePresetFiles) {
                Copy-Item -LiteralPath $preset.FullName -Destination $targetPresets -Force -Confirm:$false
            }
        }
    }
    catch {
        Stop-Install -Message ('Could not copy the add-in into {0}: {1}' -f $addinsRoot, $_.Exception.Message) `
            -Hint 'Close Revit (all instances), wait a few seconds, then run Install.bat again.' -Code 3
    }

    if (-not (Test-Path -LiteralPath $targetAddin)) {
        Stop-Install -Message ('Verification failed: {0} is missing.' -f $targetAddin) `
            -Hint 'Run Install.bat again from the extracted package folder.' -Code 1
    }

    if (-not (Test-Path -LiteralPath $targetDll)) {
        Stop-Install -Message ('Verification failed: {0} is missing.' -f $targetDll) `
            -Hint 'Run Install.bat again from the extracted package folder.' -Code 1
    }

    if ($sourcePresetFiles.Count -gt 0) {
        $installedPresets = @(Get-ChildItem -LiteralPath $targetPresets -Filter '*.json' -File -ErrorAction SilentlyContinue)
        if ($installedPresets.Count -ne $sourcePresetFiles.Count) {
            Stop-Install -Message ('Verification failed: expected {0} preset file(s) in {1}, found {2}.' -f $sourcePresetFiles.Count, $targetPresets, $installedPresets.Count) `
                -Hint 'Run Install.bat again from the extracted package folder.' -Code 1
        }
    }

    $installedFiles = @(Get-ChildItem -LiteralPath $targetFolder -File -Recurse | Sort-Object -Property Name)
    Write-Host ('[ OK ] Revit {0} add-in installed and verified.' -f $year) -ForegroundColor Green

    $installed.Add([pscustomobject]@{
            Year     = $year
            Manifest = $targetAddin
            Assembly = $targetDll
            Presets  = $sourcePresetFiles.Count
            Files    = $installedFiles.Count
        })
}

Write-Host ''
Write-Host 'Installation complete.' -ForegroundColor Green
Write-Host 'Start (or restart) Autodesk Revit and open the "HBR 2 Rebar Builder" tab.' -ForegroundColor Cyan
Write-Host ''
Write-Host '===== INSTALL SUMMARY ====='
Write-Host 'STATUS: SUCCESS'
Write-Host 'EXITCODE: 0'

foreach ($item in $installed) {
    Write-Host ''
    Write-Host ('[Revit {0}]' -f $item.Year)
    Write-Host ('  MANIFEST: {0}' -f $item.Manifest)
    Write-Host ('  ASSEMBLY: {0}' -f $item.Assembly)
    Write-Host ('  PRESETS: {0}' -f $item.Presets)
    Write-Host ('  FILES_INSTALLED: {0}' -f $item.Files)
}

Write-Host ''
Write-Host 'RESTART_REQUIRED: Yes (close and reopen Revit if it was running)'
Write-Host ''

exit 0
'@

$uninstallScript = @'
<#
.SYNOPSIS
    Removes the HBR 2 Rebar Builder add-in from Autodesk Revit 2025/2026/2027 (per-user).

.DESCRIPTION
    Deletes %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder.addin and the
    matching BoredpileRebarBuilder folder for every targeted year. Non-interactive
    and idempotent. Other add-ins are never removed.

.PARAMETER RevitYear
    Year to clean: 2025, 2026, 2027 or All (default).

.PARAMETER RemoveUserSettings
    Also delete %APPDATA%\BoredpileRebarBuilder (presets and UI preferences).

.OUTPUTS
    Exit codes:
      0  Removed, or nothing was installed.
      1  Unexpected error.
      3  Files locked (close Revit and retry).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Uninstall-Revit.ps1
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
$ConfirmPreference = 'None'
$ProgressPreference = 'SilentlyContinue'

$AddinBaseName = 'BoredpileRebarBuilder'
$ManifestFileName = 'BoredpileRebarBuilder.addin'
$SettingsFolderName = 'BoredpileRebarBuilder'

function Stop-Uninstall {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [string]$Hint = '',
        [int]$Code = 1
    )

    Write-Host ''
    Write-Host ('[FAIL] {0}' -f $Message) -ForegroundColor Red
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        Write-Host ('       Action : {0}' -f $Hint) -ForegroundColor Yellow
    }
    Write-Host ''
    Write-Host '===== UNINSTALL SUMMARY ====='
    Write-Host 'STATUS: FAILED'
    Write-Host ('EXITCODE: {0}' -f $Code)
    Write-Host ''
    exit $Code
}

function Test-FileLocked {
    param([Parameter(Mandatory = $true)][string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        return $false
    }

    $stream = $null
    try {
        $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        return $false
    }
    catch [System.IO.IOException] {
        return $true
    }
    catch {
        return $false
    }
    finally {
        if ($null -ne $stream) {
            $stream.Dispose()
        }
    }
}

if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
    Stop-Uninstall -Message 'The APPDATA environment variable is not defined.' -Code 1
}

$settingsDir = Join-Path $env:APPDATA $SettingsFolderName

$years = @()
if ($RevitYear -eq 'All') {
    $years = @('2025', '2026', '2027')
}
else {
    $years = @($RevitYear)
}

Write-Host ''
if ($RevitYear -eq 'All') {
    Write-Host 'HBR 2 Rebar Builder - Uninstall from Autodesk Revit 2025/2026/2027' -ForegroundColor Cyan
}
else {
    Write-Host ('HBR 2 Rebar Builder - Uninstall from Autodesk Revit {0}' -f $RevitYear) -ForegroundColor Cyan
}
Write-Host ''

$revitProcesses = @(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue)
if ($revitProcesses.Count -gt 0) {
    Write-Host '[WARN] Revit is running. Close it if the removal fails.' -ForegroundColor Yellow
}

$removedItems = 0
$remaining = @()

foreach ($year in $years) {
    $addinsRoot = Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $year)
    $targetAddin = Join-Path $addinsRoot $ManifestFileName
    $targetFolder = Join-Path $addinsRoot $AddinBaseName

    Write-Host ('== Revit {0}' -f $year) -ForegroundColor Cyan

    $lockedFiles = @()
    foreach ($candidate in @($targetAddin, $targetFolder)) {
        if (-not (Test-Path -LiteralPath $candidate)) {
            continue
        }

        if (Test-Path -LiteralPath $candidate -PathType Container) {
            foreach ($file in @(Get-ChildItem -LiteralPath $candidate -Recurse -File -ErrorAction SilentlyContinue)) {
                if (Test-FileLocked -Path $file.FullName) {
                    $lockedFiles += $file.FullName
                }
            }
        }
        elseif (Test-FileLocked -Path $candidate) {
            $lockedFiles += $candidate
        }
    }

    if ($lockedFiles.Count -gt 0) {
        $lockedText = ($lockedFiles | ForEach-Object { '  - ' + $_ }) -join [Environment]::NewLine
        Stop-Uninstall -Message ("These files are locked by a running Revit {0}:{1}{2}" -f $year, [Environment]::NewLine, $lockedText) `
            -Hint 'Close Revit (all instances) and run Uninstall.bat again.' -Code 3
    }

    try {
        if (Test-Path -LiteralPath $targetFolder) {
            Remove-Item -LiteralPath $targetFolder -Recurse -Force -Confirm:$false
            $removedItems = $removedItems + 1
            Write-Host ('[ OK ] Removed folder : {0}' -f $targetFolder) -ForegroundColor Green
        }
        else {
            Write-Host ('[INFO] Not present    : {0}' -f $targetFolder) -ForegroundColor DarkGray
        }

        if (Test-Path -LiteralPath $targetAddin) {
            Remove-Item -LiteralPath $targetAddin -Force -Confirm:$false
            $removedItems = $removedItems + 1
            Write-Host ('[ OK ] Removed file   : {0}' -f $targetAddin) -ForegroundColor Green
        }
        else {
            Write-Host ('[INFO] Not present    : {0}' -f $targetAddin) -ForegroundColor DarkGray
        }
    }
    catch {
        Stop-Uninstall -Message ('Could not remove the Revit {0} add-in: {1}' -f $year, $_.Exception.Message) `
            -Hint 'Close Revit (all instances) and run Uninstall.bat again.' -Code 3
    }

    if ((Test-Path -LiteralPath $targetFolder) -or (Test-Path -LiteralPath $targetAddin)) {
        $remaining += $year
    }
}

if ($RemoveUserSettings) {
    if (Test-Path -LiteralPath $settingsDir) {
        try {
            Remove-Item -LiteralPath $settingsDir -Recurse -Force -Confirm:$false
            $removedItems = $removedItems + 1
            Write-Host ('[ OK ] Removed settings: {0}' -f $settingsDir) -ForegroundColor Green
        }
        catch {
            Stop-Uninstall -Message ('Could not remove user settings "{0}": {1}' -f $settingsDir, $_.Exception.Message) `
                -Hint 'Close Revit (all instances) and run Uninstall.bat again.' -Code 3
        }
    }
    else {
        Write-Host ('[INFO] Not present    : {0}' -f $settingsDir) -ForegroundColor DarkGray
    }
}

if ($remaining.Count -gt 0) {
    Stop-Uninstall -Message ('Add-in files are still present for Revit {0}.' -f ($remaining -join ', ')) `
        -Hint 'Close Revit (all instances) and run Uninstall.bat again.' -Code 3
}

Write-Host ''
Write-Host '===== UNINSTALL SUMMARY ====='
Write-Host 'STATUS: SUCCESS'
Write-Host 'EXITCODE: 0'
Write-Host ('ITEMS_REMOVED: {0}' -f $removedItems)
Write-Host 'RESTART_REQUIRED: Yes (restart Revit so the tab disappears)'
Write-Host ''

exit 0
'@

$installBat = @'
@echo off
setlocal EnableExtensions
title HBR 2 Rebar Builder - Install
set "SCRIPT=%~dp0Install-Revit.ps1"
set "NOPAUSE=0"
set "YEAR="

:parse_args
if "%~1"=="" goto run
if /i "%~1"=="--no-pause" (
    set "NOPAUSE=1"
) else (
    set "YEAR=%~1"
)
shift
goto parse_args

:run
echo Installing HBR 2 Rebar Builder for Autodesk Revit...
echo.

if defined YEAR (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -RevitYear "%YEAR%"
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
)
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo Installation finished successfully.
    echo Open or restart Autodesk Revit and use the "HBR 2 Rebar Builder" tab.
) else (
    echo Installation failed with exit code %RC%.
)

if "%NOPAUSE%"=="0" pause
exit /b %RC%
'@

$uninstallBat = @'
@echo off
setlocal EnableExtensions
title HBR 2 Rebar Builder - Uninstall
set "SCRIPT=%~dp0Uninstall-Revit.ps1"
set "NOPAUSE=0"
set "YEAR="

:parse_args
if "%~1"=="" goto run
if /i "%~1"=="--no-pause" (
    set "NOPAUSE=1"
) else (
    set "YEAR=%~1"
)
shift
goto parse_args

:run
echo Removing HBR 2 Rebar Builder from Autodesk Revit...
echo.

if defined YEAR (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -RevitYear "%YEAR%"
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
)
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo Uninstall finished successfully.
    echo Restart Autodesk Revit so the "HBR 2 Rebar Builder" tab disappears.
) else (
    echo Uninstall failed with exit code %RC%.
)

if "%NOPAUSE%"=="0" pause
exit /b %RC%
'@

if ($isMultiVersion) {
    $installTxtLines = @(
        ('HBR 2 Rebar Builder for Autodesk Revit 2025 / 2026 / 2027 - v{0}' -f $cleanVersion),
        '',
        'This ZIP contains three builds:',
        '  Revit2025\  -> net8.0-windows  (Revit 2025)',
        '  Revit2026\  -> net8.0-windows  (Revit 2026)',
        '  Revit2027\  -> net10.0-windows (Revit 2027)',
        '',
        '1. Extract the whole ZIP to any folder (keep every file together).',
        '2. Double-click Install.bat. It installs every year contained in this ZIP',
        '   that is installed on this PC.',
        '   Optional: "Install.bat 2026" installs one year only;',
        '             "Install.bat --no-pause" runs unattended (no pause at the end).',
        '3. Open or restart Autodesk Revit and use the "HBR 2 Rebar Builder" tab.',
        '',
        'Presets: the shared presets\*.json files are copied to',
        ('         %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder\presets\'),
        '',
        'Uninstall: double-click Uninstall.bat (removes 2025, 2026 and 2027).',
        'Manual install: copy BoredpileRebarBuilder.addin, the matching',
        '                Revit<Year>\BoredpileRebarBuilder folder and presets\*.json into',
        '                %APPDATA%\Autodesk\Revit\Addins\<Year>\BoredpileRebarBuilder',
        'Never copy the Revit2027 build into the 2025 or 2026 Addins folder.',
        'No .NET SDK and no administrator rights are required.'
    )
}
else {
    $installTxtLines = @(
        ('HBR 2 Rebar Builder for Autodesk Revit {0} - v{1}' -f $RevitYear, $cleanVersion),
        '',
        '1. Extract the whole ZIP to any folder (keep every file together).',
        ('2. Double-click Install.bat (or run: powershell -ExecutionPolicy Bypass -File .\Install-Revit.ps1 -RevitYear {0}).' -f $RevitYear),
        '   Optional: "Install.bat --no-pause" runs unattended (no pause at the end).',
        ('3. Open or restart Autodesk Revit {0}, then use the "HBR 2 Rebar Builder" tab.' -f $RevitYear),
        '',
        'Presets: the presets\*.json files are copied to',
        ('         %APPDATA%\Autodesk\Revit\Addins\{0}\BoredpileRebarBuilder\presets\' -f $RevitYear),
        '',
        'Uninstall: double-click Uninstall.bat.',
        'Manual install: copy BoredpileRebarBuilder.addin, the BoredpileRebarBuilder folder',
        '                and presets\*.json into',
        ('                %APPDATA%\Autodesk\Revit\Addins\{0}\BoredpileRebarBuilder' -f $RevitYear),
        ('This build targets {0} ({1}) and only works with Revit {0}.' -f $RevitYear, $buildManifest[0].TargetFramework),
        'No .NET SDK and no administrator rights are required.'
    )
}

$installTxt = $installTxtLines -join [Environment]::NewLine

$defaultYearToken = 'All'
if (-not $isMultiVersion) {
    $defaultYearToken = $RevitYear
}

$installScript = $installScript.Replace('__PACKAGE_DEFAULT_YEAR__', $defaultYearToken)

$generatedFiles = @(
    @{ Name = 'Install-Revit.ps1'; Content = $installScript },
    @{ Name = 'Install.bat'; Content = $installBat },
    @{ Name = 'Uninstall-Revit.ps1'; Content = $uninstallScript },
    @{ Name = 'Uninstall.bat'; Content = $uninstallBat },
    @{ Name = 'INSTALL.txt'; Content = $installTxt }
)

foreach ($generated in $generatedFiles) {
    $generatedPath = Join-Path $stagingRoot $generated.Name
    # ASCII keeps the .bat / .txt files free of a UTF-8 BOM that would break cmd.exe.
    Set-Content -LiteralPath $generatedPath -Value $generated.Content -Encoding ASCII -Force
    Write-Ok ('Generated {0}' -f $generated.Name)
}

# ---------------------------------------------------------------------------
# 5. Compress the staging folder
# ---------------------------------------------------------------------------
Write-Step '5/7 Creating the release ZIP'

if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force -Confirm:$false
}

try {
    Compress-Archive -Path (Join-Path $stagingRoot '*') -DestinationPath $zipPath -CompressionLevel Optimal -Force
}
catch {
    Fail -Code 3 `
        -Message ('Could not create the archive {0}: {1}' -f $zipPath, $_.Exception.Message) `
        -Hint ('Close any process holding the ZIP open, then retry. The staged files are kept in {0} for inspection.' -f $stagingRoot)
}

if (-not (Test-Path -LiteralPath $zipPath)) {
    Fail -Message ('Compress-Archive reported success but {0} does not exist.' -f $zipPath) `
        -Hint 'Check free disk space and the -OutputDir folder, then retry.'
}

$script:SummaryZipPath = $zipPath
Write-Ok ('Archive created: {0}' -f $zipPath)

# ---------------------------------------------------------------------------
# 6. Verify the archive contents
# ---------------------------------------------------------------------------
Write-Step '6/7 Verifying the archive'

Add-Type -AssemblyName System.IO.Compression -ErrorAction Stop
Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop

# Windows PowerShell 5.1 stores nested entries with backslashes ("Folder\File.dll").
# The ZIP specification requires forward slashes, so rewrite the archive when needed.
function Repair-ZipSeparators {
    param([Parameter(Mandatory = $true)][string]$Path)

    $needsRepair = $false
    $probe = [System.IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($entry in $probe.Entries) {
            if ($entry.FullName.Contains('\')) {
                $needsRepair = $true
                break
            }
        }
    }
    finally {
        $probe.Dispose()
    }

    if (-not $needsRepair) {
        return $false
    }

    $tempZip = '{0}.tmp' -f $Path
    if (Test-Path -LiteralPath $tempZip) {
        Remove-Item -LiteralPath $tempZip -Force -Confirm:$false
    }

    $source = [System.IO.Compression.ZipFile]::OpenRead($Path)
    $destinationStream = [System.IO.File]::Open($tempZip, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    try {
        $destination = New-Object System.IO.Compression.ZipArchive($destinationStream, [System.IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entry in $source.Entries) {
                if ($entry.FullName.EndsWith('/') -or $entry.FullName.EndsWith('\')) {
                    continue
                }

                $normalizedName = $entry.FullName.Replace('\', '/')
                $newEntry = $destination.CreateEntry($normalizedName, [System.IO.Compression.CompressionLevel]::Optimal)
                $inputStream = $entry.Open()
                $outputStream = $newEntry.Open()
                try {
                    $inputStream.CopyTo($outputStream)
                }
                finally {
                    $outputStream.Dispose()
                    $inputStream.Dispose()
                }
            }
        }
        finally {
            $destination.Dispose()
        }
    }
    finally {
        $destinationStream.Dispose()
        $source.Dispose()
    }

    Remove-Item -LiteralPath $Path -Force -Confirm:$false
    Move-Item -LiteralPath $tempZip -Destination $Path -Force -Confirm:$false
    return $true
}

if (Repair-ZipSeparators -Path $zipPath) {
    Write-Ok 'Normalized archive entry separators to "/" (Windows PowerShell 5.1 fix).'
}

$zipEntries = New-Object 'System.Collections.Generic.List[object]'
$archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    foreach ($entry in $archive.Entries) {
        if ($entry.FullName.EndsWith('/')) {
            continue
        }
        $zipEntries.Add([pscustomobject]@{
                Name             = $entry.FullName.Replace('\', '/')
                Length           = $entry.Length
                CompressedLength = $entry.CompressedLength
            })
    }
}
finally {
    $archive.Dispose()
}

$archiveNames = @($zipEntries | ForEach-Object { $_.Name })

$requiredEntries = @(
    $script:RevitManifestFileName,
    'Install-Revit.ps1',
    'Install.bat',
    'Uninstall-Revit.ps1',
    'Uninstall.bat',
    'INSTALL.txt'
)

foreach ($preset in $presetFiles) {
    $requiredEntries += ('{0}/{1}' -f $script:RevitPresetsFolderName, $preset.Name)
}

foreach ($build in $buildManifest) {
    $requiredEntries += ('{0}/{1}' -f $build.ArchiveFolder, $script:RevitAssemblyFileName)
}

$missingEntries = @()
foreach ($required in $requiredEntries) {
    if ($archiveNames -notcontains $required) {
        $missingEntries += $required
    }
}

if ($missingEntries.Count -gt 0) {
    Fail -Message ('The archive is missing required entries: {0}' -f ($missingEntries -join ', ')) `
        -Hint ('Inspect the staging folder {0} and re-run the packaging script.' -f $stagingRoot)
}

# A net10 build must never be packaged for 2025/2026 and the Revit API assemblies
# must never be shipped at all.
$leakedRevitApi = @($archiveNames | Where-Object { $_ -match '(?i)(^|/)RevitAPI(UI)?\.dll$' })
if ($leakedRevitApi.Count -gt 0) {
    Fail -Message ('The archive contains Revit API assemblies: {0}' -f ($leakedRevitApi -join ', ')) `
        -Hint 'They are supplied by Revit itself; check the build output and re-run the packager.'
}

$leakedSymbols = @($archiveNames | Where-Object { $_ -match '(?i)\.pdb$' })
if ($leakedSymbols.Count -gt 0) {
    Fail -Message ('The archive contains debug symbols: {0}' -f ($leakedSymbols -join ', ')) `
        -Hint 'The staging step should have excluded .pdb files.'
}

$duplicateManifests = @($archiveNames | Where-Object { $_ -match '(?i)\.addin$' -and $_ -ne $script:RevitManifestFileName })
if ($duplicateManifests.Count -gt 0) {
    Fail -Message ('The archive contains duplicate/extra .addin files: {0}' -f ($duplicateManifests -join ', ')) `
        -Hint 'Only the root BoredpileRebarBuilder.addin may be shipped.'
}

Write-Ok ('All {0} required entries are present.' -f $requiredEntries.Count)

# ---------------------------------------------------------------------------
# 7. Report
# ---------------------------------------------------------------------------
Write-Step '7/7 Packaging summary'

$zipInfo = Get-Item -LiteralPath $zipPath
$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash

Write-Host ''
Write-Host ('Archive : {0}' -f $zipInfo.FullName) -ForegroundColor Cyan
Write-Host ('Size    : {0:N2} MB ({1:N0} bytes)' -f ($zipInfo.Length / 1MB), $zipInfo.Length)
Write-Host ('SHA256  : {0}' -f $zipHash)
Write-Host ('Entries : {0}' -f $zipEntries.Count)
Write-Host ''
Write-Host 'Builds:' -ForegroundColor Cyan
foreach ($build in $buildManifest) {
    Write-Host ('  Revit {0}  {1,-18} {2,-6} {3} file(s)  -> {4}' -f $build.Year, $build.TargetFramework, $build.Status, $build.Files, $build.ArchiveFolder)
}
Write-Host ''
Write-Host 'Contents:' -ForegroundColor Cyan
foreach ($entry in @($zipEntries | Sort-Object -Property Name)) {
    Write-Host ('  {0,-58} {1,9:N1} KB -> {2,8:N1} KB' -f $entry.Name, ($entry.Length / 1KB), ($entry.CompressedLength / 1KB))
}

# Keep dist\ tidy: the archive is verified, so the staging copy is no longer needed.
try {
    Remove-Item -LiteralPath $stagingRoot -Recurse -Force -Confirm:$false
    Write-Host ''
    Write-Host ('Cleaned staging folder: {0}' -f $stagingRoot) -ForegroundColor DarkGray
}
catch {
    Write-Warn ('Could not remove the staging folder {0}: {1}' -f $stagingRoot, $_.Exception.Message)
}

Write-Host ''
Write-Host 'Packaging complete.' -ForegroundColor Green
Write-Host ''
Write-Host '===== PACKAGING SUMMARY ====='
Write-Host 'STATUS: SUCCESS'
Write-Host 'EXITCODE: 0'
Write-Host ('VERSION: {0}' -f $cleanVersion)
Write-Host ('REVITYEAR: {0}' -f $RevitYear)
Write-Host ('CONFIGURATION: {0}' -f $Configuration)
if ($SkipBuild) {
    Write-Host 'BUILD: skipped'
}
else {
    Write-Host 'BUILD: ok'
}
Write-Host ('REVIT_YEARS: {0}' -f (($buildManifest | ForEach-Object { $_.Year }) -join ','))
Write-Host ('PRESETS: {0}' -f $presetFiles.Count)
Write-Host ('FILES_STAGED: {0}' -f $script:SummaryStagedCount)
Write-Host ('ZIP_ENTRIES: {0}' -f $zipEntries.Count)
Write-Host ('ZIP_SIZE_BYTES: {0}' -f $zipInfo.Length)
Write-Host ('ZIP_SHA256: {0}' -f $zipHash)
Write-Host ('ZIP: {0}' -f $zipPath)
Write-Host ''
Write-Host 'Upload this ZIP to the GitHub Release; users extract it and run Install.bat.' -ForegroundColor Cyan
Write-Host ''

exit 0
