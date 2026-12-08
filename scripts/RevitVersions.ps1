<#
.SYNOPSIS
    Shared Revit version map and detection helpers for the HBR 2 Rebar Builder scripts.

.DESCRIPTION
    Dot-source this file from Deploy-Revit.ps1, Uninstall-Revit.ps1,
    Package-Release.ps1 and the compatibility wrappers:

        . (Join-Path $PSScriptRoot 'RevitVersions.ps1')

    It only defines variables and functions: it never writes to the host, never
    prompts and never calls exit, so it is safe to dot-source anywhere.

    Supported targets (build contract of BoredpileRebarBuilder.csproj):

        Year   TargetFramework     Add-in folder
        2025   net8.0-windows      %APPDATA%\Autodesk\Revit\Addins\2025\BoredpileRebarBuilder
        2026   net8.0-windows      %APPDATA%\Autodesk\Revit\Addins\2026\BoredpileRebarBuilder
        2027   net10.0-windows     %APPDATA%\Autodesk\Revit\Addins\2027\BoredpileRebarBuilder

    Build invocation:  dotnet build <csproj> -p:RevitYear=<Year> [-p:RevitDir=<path>]
    Build output:      bin\<Configuration>\Revit<Year>\<TargetFramework>\

    Compatible with Windows PowerShell 5.1 and PowerShell 7+.
#>

# ---------------------------------------------------------------------------
# Product constants (single source of truth for every script)
# ---------------------------------------------------------------------------
$script:RevitProductName = 'HBR 2 Rebar Builder'
$script:RevitProductShortName = 'HBR2 Rebar Builder'
$script:RevitAddinBaseName = 'BoredpileRebarBuilder'
$script:RevitAssemblyFileName = 'BoredpileRebarBuilder.dll'
$script:RevitManifestFileName = 'BoredpileRebarBuilder.addin'
$script:RevitManifestAssembly = 'BoredpileRebarBuilder\BoredpileRebarBuilder.dll'
$script:RevitUserSettingsFolderName = 'BoredpileRebarBuilder'
$script:RevitLegacyAddinBaseName = 'BridgeRebarAutoTag'
$script:RevitPresetsFolderName = 'presets'

function Get-RevitProductInfo {
    <#
    .SYNOPSIS
        Returns the product constants used by the deploy / uninstall / package scripts.
    #>
    return [pscustomobject]@{
        Name                 = $script:RevitProductName
        ShortName            = $script:RevitProductShortName
        AddinBaseName        = $script:RevitAddinBaseName
        AssemblyFileName     = $script:RevitAssemblyFileName
        ManifestFileName     = $script:RevitManifestFileName
        ManifestAssembly     = $script:RevitManifestAssembly
        UserSettingsFolder   = $script:RevitUserSettingsFolderName
        LegacyAddinBaseName  = $script:RevitLegacyAddinBaseName
        PresetsFolderName    = $script:RevitPresetsFolderName
    }
}

# ---------------------------------------------------------------------------
# Version map
# ---------------------------------------------------------------------------
function Get-RevitKnownYears {
    <#
    .SYNOPSIS
        Returns the supported Revit years in ascending order.
    #>
    return @('2025', '2026', '2027')
}

function Get-RevitVersionMap {
    <#
    .SYNOPSIS
        Returns a fresh hashtable that maps each Revit year to its build info.
    #>
    $map = @{}

    $map['2025'] = [pscustomobject]@{
        Year            = '2025'
        TargetFramework = 'net8.0-windows'
        DotNetMajor     = 8
        Runtime         = '.NET 8'
    }

    $map['2026'] = [pscustomobject]@{
        Year            = '2026'
        TargetFramework = 'net8.0-windows'
        DotNetMajor     = 8
        Runtime         = '.NET 8'
    }

    $map['2027'] = [pscustomobject]@{
        Year            = '2027'
        TargetFramework = 'net10.0-windows'
        DotNetMajor     = 10
        Runtime         = '.NET 10'
    }

    return $map
}

function Get-RevitVersionInfo {
    <#
    .SYNOPSIS
        Returns the version info object for a year, or $null when unsupported.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    $map = Get-RevitVersionMap
    $key = $Year.Trim()
    if (-not $map.ContainsKey($key)) {
        return $null
    }

    return $map[$key]
}

function Get-RevitTargetFramework {
    <#
    .SYNOPSIS
        Returns the TargetFramework used for a Revit year.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    $info = Get-RevitVersionInfo -Year $Year
    if ($null -eq $info) {
        throw ('Unsupported Revit year "{0}". Supported years: 2025, 2026, 2027.' -f $Year)
    }

    return $info.TargetFramework
}

function Test-RevitYearSupported {
    <#
    .SYNOPSIS
        True when the year is one of the supported multi-version targets.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    return ($null -ne (Get-RevitVersionInfo -Year $Year))
}

function Resolve-RevitYears {
    <#
    .SYNOPSIS
        Expands -RevitYear (2025|2026|2027|All) into a list of years.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$RevitYear
    )

    if ($RevitYear -eq 'All') {
        return @(Get-RevitKnownYears)
    }

    return @($RevitYear)
}

# ---------------------------------------------------------------------------
# Per-user add-in paths
# ---------------------------------------------------------------------------
function Get-RevitAddinsRoot {
    <#
    .SYNOPSIS
        %APPDATA%\Autodesk\Revit\Addins\<Year>
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
        throw 'The APPDATA environment variable is not defined.'
    }

    return (Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $Year))
}

function Get-RevitAddinManifestPath {
    <#
    .SYNOPSIS
        Full path of the BoredpileRebarBuilder.addin manifest for a year.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    return (Join-Path (Get-RevitAddinsRoot -Year $Year) $script:RevitManifestFileName)
}

function Get-RevitAddinAssemblyDir {
    <#
    .SYNOPSIS
        Full path of the BoredpileRebarBuilder assembly folder for a year.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    return (Join-Path (Get-RevitAddinsRoot -Year $Year) $script:RevitAddinBaseName)
}

function Get-RevitInstalledPresetsDir {
    <#
    .SYNOPSIS
        Full path of the presets folder inside the installed add-in folder.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    return (Join-Path (Get-RevitAddinAssemblyDir -Year $Year) $script:RevitPresetsFolderName)
}

function Get-RevitUserSettingsDir {
    <#
    .SYNOPSIS
        %APPDATA%\BoredpileRebarBuilder (user presets and UI preferences).
    #>
    if ([string]::IsNullOrWhiteSpace($env:APPDATA)) {
        throw 'The APPDATA environment variable is not defined.'
    }

    return (Join-Path $env:APPDATA $script:RevitUserSettingsFolderName)
}

# ---------------------------------------------------------------------------
# Installation discovery
# ---------------------------------------------------------------------------
function Get-StringProperty {
    <#
    .SYNOPSIS
        Reads a string property from a registry object without failing on null.
    #>
    param(
        $InputObject,
        [Parameter(Mandatory = $true)][string]$Name
    )

    if ($null -eq $InputObject) {
        return ''
    }

    $property = $InputObject.PSObject.Properties[$Name]
    if ($null -eq $property -or $null -eq $property.Value) {
        return ''
    }

    return [string]$property.Value
}

function Get-ExistingDriveLetters {
    <#
    .SYNOPSIS
        Returns the drive letters that exist on this machine (e.g. C:, D:).

    .DESCRIPTION
        Probing a non-existent drive with Test-Path throws "Cannot find drive"
        when $ErrorActionPreference is Stop, so every scan is limited to the
        drives that really exist.
    #>
    $letters = @()
    try {
        foreach ($drive in [System.IO.DriveInfo]::GetDrives()) {
            $name = [string]$drive.Name
            if ($name.Length -ge 2) {
                $letters += $name.Substring(0, 2).ToUpperInvariant()
            }
        }
    }
    catch {
        $letters = @('C:')
    }

    if ($letters.Count -eq 0) {
        $letters = @('C:')
    }

    return $letters
}

function Get-RevitInstallCandidates {
    <#
    .SYNOPSIS
        Collects candidate program folders for a Revit year.

    .DESCRIPTION
        Probes, in this order:
          1. The default install location (C:\Program Files\Autodesk\Revit <Year>).
          2. Autodesk product registry keys (HKLM/HKCU, WOW6432Node, Revit <Year>).
          3. Uninstall entries whose DisplayName mentions Revit <Year>.
          4. Common drive letters C: through G:.

        Every candidate is returned; callers decide which one contains RevitAPI.dll.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    $seen = @{}
    $candidates = New-Object 'System.Collections.Generic.List[object]'

    function Add-Candidate {
        param([string]$Path, [string]$Source)

        if ([string]::IsNullOrWhiteSpace($Path)) {
            return
        }

        $clean = $Path.Trim().Trim('"').Trim().TrimEnd('\')
        if ([string]::IsNullOrWhiteSpace($clean)) {
            return
        }

        $key = $clean.ToLowerInvariant()
        if ($seen.ContainsKey($key)) {
            return
        }

        $seen[$key] = $true
        $candidates.Add([pscustomobject]@{ Path = $clean; Source = $Source })
    }

    function Add-ValuesFromObject {
        param($InputObject)

        if ($null -eq $InputObject) {
            return
        }

        foreach ($valueName in @('InstallationLocation', 'InstallLocation', 'InstallPath', 'InstallDir', 'Location', 'ProductPath', 'InstallLocation_x64')) {
            $property = $InputObject.PSObject.Properties[$valueName]
            if ($null -eq $property -or $null -eq $property.Value) {
                continue
            }

            $text = [string]$property.Value
            if ([string]::IsNullOrWhiteSpace($text)) {
                continue
            }

            $text = $text.Trim().Trim('"').Trim()
            if ($text -match '\.exe$') {
                $text = Split-Path -Parent $text
            }

            Add-Candidate -Path $text -Source 'registry'
        }
    }

    function Add-KeyCandidates {
        param([string]$KeyPath)

        if (-not (Test-Path -LiteralPath $KeyPath)) {
            return
        }

        Add-ValuesFromObject -InputObject (Get-ItemProperty -LiteralPath $KeyPath -ErrorAction SilentlyContinue)

        foreach ($child in @(Get-ChildItem -LiteralPath $KeyPath -Recurse -ErrorAction SilentlyContinue)) {
            Add-ValuesFromObject -InputObject (Get-ItemProperty -LiteralPath $child.PSPath -ErrorAction SilentlyContinue)
        }
    }

    # 1. Default install location.
    Add-Candidate -Path ('C:\Program Files\Autodesk\Revit {0}' -f $Year) -Source 'default'

    # 2. Autodesk product registry keys.
    foreach ($root in @(
            'HKLM:\SOFTWARE\Autodesk\Revit',
            'HKLM:\SOFTWARE\WOW6432Node\Autodesk\Revit',
            'HKCU:\SOFTWARE\Autodesk\Revit')) {
        if (-not (Test-Path -LiteralPath $root)) {
            continue
        }

        Add-KeyCandidates -KeyPath (Join-Path $root $Year)

        foreach ($productKey in @(Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match $Year })) {
            Add-KeyCandidates -KeyPath $productKey.PSPath
        }
    }

    # 3. Uninstall entries mentioning Revit <Year>.
    foreach ($uninstallRoot in @(
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall',
            'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall')) {
        if (-not (Test-Path -LiteralPath $uninstallRoot)) {
            continue
        }

        foreach ($entry in @(Get-ChildItem -LiteralPath $uninstallRoot -ErrorAction SilentlyContinue)) {
            $entryProperties = Get-ItemProperty -LiteralPath $entry.PSPath -ErrorAction SilentlyContinue
            $displayName = Get-StringProperty -InputObject $entryProperties -Name 'DisplayName'
            if ([string]::IsNullOrWhiteSpace($displayName)) {
                continue
            }

            if ($displayName -notmatch '(?i)revit' -or $displayName -notmatch $Year) {
                continue
            }

            Add-ValuesFromObject -InputObject $entryProperties
        }
    }

    # 4. Common drive letters (only drives that exist on this machine).
    $existingDrives = @(Get-ExistingDriveLetters)
    foreach ($drive in @('C:', 'D:', 'E:', 'F:', 'G:')) {
        if ($existingDrives -notcontains $drive) {
            continue
        }
        Add-Candidate -Path ('{0}\Program Files\Autodesk\Revit {1}' -f $drive, $Year) -Source 'common-path'
    }

    return $candidates
}

function Resolve-RevitInstallDir {
    <#
    .SYNOPSIS
        Resolves the program folder (the one that contains RevitAPI.dll) for a year.

    .PARAMETER Year
        Revit year (2025, 2026 or 2027).

    .PARAMETER RequestedPath
        Optional explicit folder (-RevitDir). When set it is validated instead of
        the automatic discovery.

    .OUTPUTS
        Always returns an object with:
          Path        Resolved folder, or '' when nothing was found.
          Source      parameter | default | registry | common-path | not-detected
          Error       Human readable validation error for -RevitDir, or ''.
          Candidates  Strings describing every location that was probed.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year,
        [string]$RequestedPath = ''
    )

    $result = [pscustomobject]@{
        Year       = $Year
        Path       = ''
        Source     = 'not-detected'
        Error      = ''
        Candidates = @()
    }

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        $trimmed = $RequestedPath.Trim().Trim('"').Trim()
        if (-not (Test-Path -LiteralPath $trimmed)) {
            $result.Source = 'parameter'
            $result.Error = ('The folder passed via -RevitDir does not exist: {0}' -f $trimmed)
            return $result
        }

        $full = (Resolve-Path -LiteralPath $trimmed).Path
        if (-not (Test-Path -LiteralPath (Join-Path $full 'RevitAPI.dll'))) {
            $result.Source = 'parameter'
            $result.Error = ('RevitAPI.dll was not found in the -RevitDir folder: {0}' -f $full)
            return $result
        }

        $result.Path = $full
        $result.Source = 'parameter'
        return $result
    }

    $candidates = @(Get-RevitInstallCandidates -Year $Year)
    $result.Candidates = @($candidates | ForEach-Object { ('{0} ({1})' -f $_.Path, $_.Source) })

    # Prefer a folder literally named "Revit <Year>", then any folder with RevitAPI.dll.
    $yearFolderPattern = '(?i)\\Revit[ _-]*' + [regex]::Escape($Year) + '$'

    foreach ($candidate in @($candidates | Where-Object { $_.Path -match $yearFolderPattern })) {
        if (Test-Path -LiteralPath (Join-Path $candidate.Path 'RevitAPI.dll') -ErrorAction SilentlyContinue) {
            $result.Path = $candidate.Path
            $result.Source = $candidate.Source
            return $result
        }
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $candidate.Path 'RevitAPI.dll') -ErrorAction SilentlyContinue) {
            $result.Path = $candidate.Path
            $result.Source = $candidate.Source
            return $result
        }
    }

    return $result
}

function Test-RevitInstalled {
    <#
    .SYNOPSIS
        True when a Revit year appears to be installed on this machine.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    $resolved = Resolve-RevitInstallDir -Year $Year
    return (-not [string]::IsNullOrWhiteSpace($resolved.Path))
}

# ---------------------------------------------------------------------------
# Running processes (per year)
# ---------------------------------------------------------------------------
function Get-ProcessExecutablePath {
    <#
    .SYNOPSIS
        Best-effort executable path for a process object.
    #>
    param($Process)

    if ($null -eq $Process) {
        return ''
    }

    try {
        $path = $Process.Path
        if ($null -ne $path -and -not [string]::IsNullOrWhiteSpace([string]$path)) {
            return [string]$path
        }
    }
    catch {
        # Access denied on elevated processes; fall through.
    }

    try {
        $module = $Process.MainModule
        if ($null -ne $module -and -not [string]::IsNullOrWhiteSpace([string]$module.FileName)) {
            return [string]$module.FileName
        }
    }
    catch {
        # Ignored: the path stays unknown.
    }

    return ''
}

function Test-RevitExecutablePathMatchesYear {
    <#
    .SYNOPSIS
        True when an executable/folder path belongs to "Revit <Year>".

    .DESCRIPTION
        Matches ...\Autodesk\Revit 2025\Revit.exe and ...\Revit2026\... alike but
        never confuses 2025 with 20250 or 20251.
    #>
    param(
        [string]$Path,
        [Parameter(Mandatory = $true)][string]$Year
    )

    if ([string]::IsNullOrWhiteSpace($Path)) {
        return $false
    }

    $inFolder = '(?i)(\\|/)Revit[ _-]*' + [regex]::Escape($Year) + '(\\|/)'
    if ($Path -match $inFolder) {
        return $true
    }

    $asFolder = '(?i)(\\|/)Revit[ _-]*' + [regex]::Escape($Year) + '$'
    return ($Path -match $asFolder)
}

function Get-RevitYearFromPath {
    <#
    .SYNOPSIS
        Returns the Revit year mentioned in a path, or '' when none matches.
    #>
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($Path)) {
        return ''
    }

    foreach ($year in @(Get-RevitKnownYears)) {
        if (Test-RevitExecutablePathMatchesYear -Path $Path -Year $year) {
            return $year
        }
    }

    return ''
}

function Get-RevitProcessesForYear {
    <#
    .SYNOPSIS
        Returns the running Revit.exe processes that belong to one Revit year.

    .DESCRIPTION
        The executable path is matched against "\Revit <Year>\" so a running
        Revit 2026 is never mistaken for Revit 2025 or Revit 2027.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    $matched = @()
    foreach ($process in @(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue)) {
        $path = Get-ProcessExecutablePath -Process $process
        if (Test-RevitExecutablePathMatchesYear -Path $path -Year $Year) {
            $matched += $process
        }
    }

    return $matched
}

function Get-RevitProcessesWithoutPath {
    <#
    .SYNOPSIS
        Running Revit.exe processes whose executable path could not be read.
    #>
    $unknown = @()
    foreach ($process in @(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue)) {
        if ([string]::IsNullOrWhiteSpace((Get-ProcessExecutablePath -Process $process))) {
            $unknown += $process
        }
    }

    return $unknown
}

function Get-RevitRunningYears {
    <#
    .SYNOPSIS
        Returns the years of the running Revit.exe processes.
    #>
    $running = @()
    foreach ($year in @(Get-RevitKnownYears)) {
        if (@(Get-RevitProcessesForYear -Year $year).Count -gt 0) {
            $running += $year
        }
    }

    return $running
}

function Test-RevitRunningForYear {
    <#
    .SYNOPSIS
        True when Revit <Year> is running.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Year
    )

    return (@(Get-RevitProcessesForYear -Year $Year).Count -gt 0)
}

# ---------------------------------------------------------------------------
# File lock probe
# ---------------------------------------------------------------------------
function Test-FileLocked {
    <#
    .SYNOPSIS
        True when another process (usually Revit) holds the file open.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Path
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        return $false
    }

    $stream = $null
    try {
        $stream = [System.IO.File]::Open(
            $Path,
            [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None)
        return $false
    }
    catch [System.IO.IOException] {
        # Sharing violation: a running process holds the file.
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

function Get-RevitLockedFiles {
    <#
    .SYNOPSIS
        Returns every locked file under a path (file or folder), deduplicated.

    .DESCRIPTION
        Folder paths are walked recursively so a year is never half-updated or
        half-removed because a single dependency is still loaded by Revit.
    #>
    param(
        [Parameter(Mandatory = $true)][string[]]$Path
    )

    $locked = @()
    foreach ($candidate in $Path) {
        if ([string]::IsNullOrWhiteSpace($candidate)) {
            continue
        }

        if (-not (Test-Path -LiteralPath $candidate)) {
            continue
        }

        if (Test-Path -LiteralPath $candidate -PathType Container) {
            foreach ($file in @(Get-ChildItem -LiteralPath $candidate -Recurse -File -ErrorAction SilentlyContinue)) {
                if (Test-FileLocked -Path $file.FullName) {
                    $locked += $file.FullName
                }
            }
        }
        elseif (Test-FileLocked -Path $candidate) {
            $locked += $candidate
        }
    }

    return @($locked | Select-Object -Unique)
}

# ---------------------------------------------------------------------------
# Build output discovery and validation
# ---------------------------------------------------------------------------
function Get-RevitBuildYearRoot {
    <#
    .SYNOPSIS
        bin\<Configuration>\Revit<Year>
    #>
    param(
        [Parameter(Mandatory = $true)][string]$ProjectDir,
        [Parameter(Mandatory = $true)][string]$Configuration,
        [Parameter(Mandatory = $true)][string]$Year
    )

    $binRoot = Join-Path (Join-Path $ProjectDir 'bin') $Configuration
    return (Join-Path $binRoot ('Revit' + $Year))
}

function Test-RevitBuildFolderContainsAssembly {
    <#
    .SYNOPSIS
        True when a folder directly contains BoredpileRebarBuilder.dll.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Path
    )

    if ([string]::IsNullOrWhiteSpace($Path)) {
        return $false
    }

    return (Test-Path -LiteralPath (Join-Path $Path $script:RevitAssemblyFileName))
}

function Get-RevitBuildOutputDir {
    <#
    .SYNOPSIS
        Locates the folder that contains BoredpileRebarBuilder.dll for a Revit year.

    .DESCRIPTION
        Primary location (build contract):
            bin\<Configuration>\Revit<Year>\<TargetFramework>\
        Accepted fallbacks, in order:
            bin\<Configuration>\Revit<Year>\
            bin\x64\<Configuration>\Revit<Year>\<TargetFramework>\
            bin\x64\<Configuration>\Revit<Year>\
            bin\<Configuration>\            (legacy flat output)
            bin\x64\<Configuration>\         (legacy flat output)

        Folders that belong to another Revit<OtherYear> output are never used, so
        a Revit 2027 build can never be picked up for 2025 or 2026. obj\ folders
        are ignored. Returns '' when nothing is found.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$ProjectDir,
        [Parameter(Mandatory = $true)][string]$Configuration,
        [Parameter(Mandatory = $true)][string]$Year
    )

    $tfm = Get-RevitTargetFramework -Year $Year
    $binRoot = Join-Path (Join-Path $ProjectDir 'bin') $Configuration
    $binRootX64 = Join-Path (Join-Path (Join-Path $ProjectDir 'bin') 'x64') $Configuration
    $yearRoot = Get-RevitBuildYearRoot -ProjectDir $ProjectDir -Configuration $Configuration -Year $Year
    $yearRootX64 = Join-Path $binRootX64 ('Revit' + $Year)

    $directCandidates = @(
        (Join-Path $yearRoot $tfm),
        $yearRoot,
        (Join-Path $yearRootX64 $tfm),
        $yearRootX64,
        $binRoot,
        $binRootX64
    )

    foreach ($candidate in $directCandidates) {
        if (Test-RevitBuildFolderContainsAssembly -Path $candidate) {
            return $candidate
        }
    }

    # Deep search inside this year's build root only.
    foreach ($searchRoot in @($yearRoot, $yearRootX64)) {
        if (-not (Test-Path -LiteralPath $searchRoot)) {
            continue
        }

        $candidates = @(Get-ChildItem -LiteralPath $searchRoot -Recurse -File -Filter $script:RevitAssemblyFileName -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -notmatch '(?i)(\\|/)obj(\\|/)' })

        if ($candidates.Count -eq 0) {
            continue
        }

        $tfmFolderPattern = '(?i)\\' + [regex]::Escape($tfm) + '$'
        foreach ($candidate in $candidates) {
            if ($candidate.DirectoryName -match $tfmFolderPattern) {
                return $candidate.DirectoryName
            }
        }

        return $candidates[0].DirectoryName
    }

    return ''
}

function Get-AssemblyDotNetMajor {
    <#
    .SYNOPSIS
        Reads the target framework major version from a compiled assembly.

    .DESCRIPTION
        Scans the raw metadata for ".NETCoreApp,Version=v8.0" / "v10.0".
        Returns 8, 10, or 0 when the version could not be determined.

        This is the guard that keeps a net10.0-windows build from ever being
        copied into the Revit 2025/2026 Addins folder (and vice versa).
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Path
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        return 0
    }

    try {
        $bytes = [System.IO.File]::ReadAllBytes($Path)
    }
    catch {
        return 0
    }

    if ($bytes.Length -eq 0) {
        return 0
    }

    $text = [System.Text.Encoding]::ASCII.GetString($bytes)

    if ($text.Contains('.NETCoreApp,Version=v10.0')) {
        return 10
    }

    if ($text.Contains('.NETCoreApp,Version=v8.0')) {
        return 8
    }

    $match = [regex]::Match($text, '\.NETCoreApp,\s*Version=v([0-9]+)\.')
    if ($match.Success) {
        return [int]$match.Groups[1].Value
    }

    return 0
}

function Test-RevitBuildOutputMatchesYear {
    <#
    .SYNOPSIS
        Validates that a build folder contains the right TargetFramework for a year.

    .OUTPUTS
        Object with:
          Ok          True when the folder may be deployed for this year.
          Detected    Detected .NET major (0 = unknown).
          Expected    Expected .NET major.
          Message     Explanation when Ok is false.
          Warning     Non-fatal note ('' when none).
    #>
    param(
        [Parameter(Mandatory = $true)][string]$OutputDir,
        [Parameter(Mandatory = $true)][string]$Year
    )

    $info = Get-RevitVersionInfo -Year $Year
    if ($null -eq $info) {
        return [pscustomobject]@{
            Ok       = $false
            Detected = 0
            Expected = 0
            Message  = ('Unsupported Revit year: {0}' -f $Year)
            Warning  = ''
        }
    }

    $dllPath = Join-Path $OutputDir $script:RevitAssemblyFileName
    if (-not (Test-Path -LiteralPath $dllPath)) {
        return [pscustomobject]@{
            Ok       = $false
            Detected = 0
            Expected = $info.DotNetMajor
            Message  = ('{0} was not found in {1}.' -f $script:RevitAssemblyFileName, $OutputDir)
            Warning  = ''
        }
    }

    $expected = $info.DotNetMajor
    $detected = Get-AssemblyDotNetMajor -Path $dllPath
    $warning = ''

    $looksWrong = $false
    if ($OutputDir -match '(?i)net10\.0-windows' -and $expected -ne 10) {
        $looksWrong = $true
    }
    if ($OutputDir -match '(?i)net8\.0-windows' -and $expected -ne 8) {
        $looksWrong = $true
    }

    if ($detected -gt 0) {
        if ($detected -ne $expected) {
            return [pscustomobject]@{
                Ok       = $false
                Detected = $detected
                Expected = $expected
                Message  = ('Refusing to deploy a .NET {0} build into Revit {1} (requires {2} / {3}). Build output: {4}' -f $detected, $Year, $info.Runtime, $info.TargetFramework, $OutputDir)
                Warning  = ''
            }
        }
    }
    elseif ($looksWrong) {
        return [pscustomobject]@{
            Ok       = $false
            Detected = 0
            Expected = $expected
            Message  = ('Refusing to deploy {0} into Revit {1} (requires {2}). Build output: {3}' -f $OutputDir, $Year, $info.TargetFramework, $OutputDir)
            Warning  = ''
        }
    }
    else {
        $warning = ('Could not read the target framework of {0}; the folder name was used instead.' -f $dllPath)
    }

    return [pscustomobject]@{
        Ok       = $true
        Detected = $detected
        Expected = $expected
        Message  = ''
        Warning  = $warning
    }
}
