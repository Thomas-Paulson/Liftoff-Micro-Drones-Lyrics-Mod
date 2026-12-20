param(
    [string]$GameRoot = "",
    [string]$Desktop = ""
)

# Check one installed copy of Liftoff Lyrics.
# verify.txt is written in the game root first, then copied to the Desktop if it can be.
# Double-click Verify.bat. This script only reads the install; it changes nothing.

$ErrorActionPreference = "Continue"
$scriptDir = $PSScriptRoot
if ([string]::IsNullOrEmpty($scriptDir)) {
    $scriptDir = (Get-Location).Path
}

$gameFinder = Join-Path $scriptDir "FindGame.ps1"
if (Test-Path -LiteralPath $gameFinder -PathType Leaf) { . $gameFinder }

function Find-GameRoot([string]$start) {
    $dir = $start
    for ($i = 0; $i -lt 8; $i++) {
        if ([string]::IsNullOrEmpty($dir)) { break }
        if (Test-Path -LiteralPath (Join-Path $dir "winhttp.dll") -PathType Leaf) { return $dir }
        if (Test-Path -LiteralPath (Join-Path $dir "BepInEx") -PathType Container) { return $dir }
        $parent = Split-Path -Parent $dir
        if ([string]::IsNullOrEmpty($parent)) { break }
        if ($parent -eq $dir) { break }
        $dir = $parent
    }
    return ""
}

function Find-PluginDll([string]$root) {
    $plugins = Join-Path (Join-Path $root "BepInEx") "plugins"
    $candidates = @(
        (Join-Path (Join-Path $plugins "LiftoffLyrics") "LiftoffLyrics.dll"),
        (Join-Path $plugins "LiftoffLyrics.dll")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return ""
}

function Find-PackageDll([string]$dir) {
    $candidates = @(
        (Join-Path (Join-Path (Join-Path $dir "BepInEx") "plugins") (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll")),
        (Join-Path $dir "LiftoffLyrics.dll")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return ""
}

function Find-PackageApp([string]$dir) {
    $candidates = @(
        (Join-Path (Join-Path (Join-Path $dir "BepInEx") "plugins") (Join-Path "LiftoffLyrics" "LiftoffLyricsControl.exe")),
        (Join-Path $dir "LiftoffLyricsControl.exe")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return ""
}

function Find-ShaderBundle([string]$root) {
    $plugins = Join-Path (Join-Path $root "BepInEx") "plugins"
    $candidates = @(
        (Join-Path $plugins "LiftoffLyricsShaders.bundle"),
        (Join-Path (Join-Path $plugins "LiftoffLyrics") "LiftoffLyricsShaders.bundle")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return ""
}

function Find-LyricFolder([string]$root) {
    $plugins = Join-Path (Join-Path $root "BepInEx") "plugins"
    $candidates = @(
        (Join-Path (Join-Path $plugins "LiftoffLyrics") "Lyrics"),
        (Join-Path $plugins "Lyrics")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Container) { return $candidate }
    }
    return ""
}

function Find-SourceCheck([string]$root) {
    $bep = Join-Path $root "BepInEx"
    $plugins = Join-Path $bep "plugins"
    $pluginDir = Join-Path $plugins "LiftoffLyrics"
    $candidates = @(
        (Join-Path $root "sourcecheck.txt"),
        (Join-Path $plugins "sourcecheck.txt"),
        (Join-Path $pluginDir "sourcecheck.txt")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    if (Test-Path -LiteralPath $bep -PathType Container) {
        $found = Get-ChildItem -LiteralPath $bep -Recurse -Filter "sourcecheck.txt" -File -ErrorAction SilentlyContinue |
                 Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return ""
}

function Get-FileVersion([string]$path) {
    if ([string]::IsNullOrEmpty($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return ""
    }
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path)
        if (-not [string]::IsNullOrWhiteSpace($info.FileVersion)) { return $info.FileVersion }
        if (-not [string]::IsNullOrWhiteSpace($info.ProductVersion)) { return $info.ProductVersion }
    }
    catch {
    }
    return ""
}

function Get-NormalizedVersion([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return "" }
    $parts = @($text.Trim().Split('.'))
    while ($parts.Count -gt 3 -and $parts[$parts.Count - 1] -eq "0") {
        $parts = @($parts[0..($parts.Count - 2)])
    }
    return ($parts -join ".")
}

function Get-DesktopPath {
    $path = ""
    try {
        $path = [System.Environment]::GetFolderPath("Desktop")
    }
    catch {
    }
    if ([string]::IsNullOrEmpty($path)) {
        if (-not [string]::IsNullOrEmpty($env:USERPROFILE)) {
            $path = Join-Path $env:USERPROFILE "Desktop"
        }
        elseif (-not [string]::IsNullOrEmpty($HOME)) {
            $path = Join-Path $HOME "Desktop"
        }
        else {
            $path = $scriptDir
        }
    }
    return $path
}

if ([string]::IsNullOrEmpty($GameRoot)) {
    if (Test-Path -LiteralPath $gameFinder -PathType Leaf) {
        $found = Find-LiftoffGame -Requested "" -StartDir $scriptDir -SteamRoot ""
        if (-not [string]::IsNullOrEmpty($found.Path)) { $GameRoot = $found.Path }
    }
    if ([string]::IsNullOrEmpty($GameRoot)) { $GameRoot = Find-GameRoot $scriptDir }
}
if ([string]::IsNullOrEmpty($GameRoot)) {
    $GameRoot = $scriptDir
}
$rootFound = $false
if (Test-Path -LiteralPath $GameRoot -PathType Container) {
    $rootFound = (Test-Path -LiteralPath (Join-Path $GameRoot "winhttp.dll") -PathType Leaf) -or
                 (Test-Path -LiteralPath (Join-Path $GameRoot "BepInEx") -PathType Container)
}

$lines = New-Object System.Collections.Generic.List[string]
$script:failures = 0

function Add-Check([bool]$ok, [string]$name, [string]$detail) {
    $state = "FAIL"
    if ($ok) { $state = "PASS" }
    if (-not $ok) { $script:failures++ }
    $line = $state + "  " + $name
    if (-not [string]::IsNullOrEmpty($detail)) { $line = $line + ": " + $detail }
    $lines.Add($line)
    Write-Host $line
}

if ($rootFound) {
    Add-Check $true "Game root" $GameRoot
}
else {
    Add-Check $false "Game root" ("not found; put the scripts in the game folder (" + $GameRoot + ")")
}

$winhttp = Join-Path $GameRoot "winhttp.dll"
if (Test-Path -LiteralPath $winhttp -PathType Leaf) {
    Add-Check $true "winhttp.dll" "present"
}
else {
    Add-Check $false "winhttp.dll" "missing"
}

$core = Join-Path (Join-Path $GameRoot "BepInEx") "core"
$coreFound = Test-Path -LiteralPath $core -PathType Container
if ($coreFound) {
    Add-Check $true "BepInEx/core" "present"
}
else {
    Add-Check $false "BepInEx/core" "missing"
}

$bepDll = Join-Path $core "BepInEx.dll"
if (-not (Test-Path -LiteralPath $bepDll -PathType Leaf)) {
    $bepDll = Join-Path $core "BepInEx.Preloader.dll"
}
$bepVersion = Get-FileVersion $bepDll
if ([string]::IsNullOrEmpty($bepVersion)) {
    Add-Check $false "BepInEx version" "BepInEx.dll not found in BepInEx/core"
}
else {
    Add-Check $true "BepInEx version" $bepVersion
}

$plugin = Find-PluginDll $GameRoot
$pluginVersion = Get-FileVersion $plugin
if (-not [string]::IsNullOrEmpty($plugin)) {
    if ([string]::IsNullOrEmpty($pluginVersion)) {
        Add-Check $false "LiftoffLyrics.dll" ("found at " + $plugin + "; version not read")
    }
    else {
        Add-Check $true "LiftoffLyrics.dll" ($pluginVersion + " at " + $plugin)
    }
}
else {
    Add-Check $false "LiftoffLyrics.dll" "not found in BepInEx/plugins"
}

$pluginsRoot = Join-Path (Join-Path $GameRoot "BepInEx") "plugins"
$pluginFolder = Join-Path $pluginsRoot "LiftoffLyrics"
$controlApp = Join-Path $pluginFolder "LiftoffLyricsControl.exe"
if (Test-Path -LiteralPath $controlApp -PathType Leaf) {
    Add-Check $true "Control app" ("present at " + $controlApp)
}
else {
    Add-Check $false "Control app" "LiftoffLyricsControl.exe not found in BepInEx/plugins/LiftoffLyrics"
}

$requiredFiles = @("LiftoffLyrics.dll", "LiftoffLyricsControl.exe", "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt", "MediaWatcher.ps1", "SourceCheck.exe")
$missingFiles = @()
foreach ($name in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $pluginFolder $name) -PathType Leaf)) { $missingFiles += $name }
}
if ($missingFiles.Count -eq 0) {
    Add-Check $true "Plugin files" ("all six present in " + $pluginFolder)
}
else {
    Add-Check $false "Plugin files" ("missing: " + ($missingFiles -join ", "))
}

$legacyNames = @("LiftoffLyrics.dll", "SourceCheck.exe", "LiftoffLyricsControl.exe", "MediaWatcher.ps1", "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt")
$legacyFound = @()
foreach ($name in $legacyNames) {
    if (Test-Path -LiteralPath (Join-Path $pluginsRoot $name) -PathType Leaf) { $legacyFound += $name }
}
if ($legacyFound.Count -eq 0) {
    Add-Check $true "Old root files" "none"
}
else {
    Add-Check $false "Old root files" ("found: " + ($legacyFound -join ", ") + "; run INSTALL.bat again to move them to backup")
}

$packageDll = Find-PackageDll $scriptDir
$packageVersion = Get-FileVersion $packageDll
$packageApp = Find-PackageApp $scriptDir
$packageAppVersion = Get-FileVersion $packageApp
if ([string]::IsNullOrEmpty($packageVersion)) {
    Add-Check $false "Package version" ("package LiftoffLyrics.dll not found next to Verify.ps1 (" + $scriptDir + ")")
}
else {
    Add-Check $true "Package version" $packageVersion
}

$installedDllVersion = Get-FileVersion (Join-Path $pluginFolder "LiftoffLyrics.dll")
if ([string]::IsNullOrEmpty($packageVersion)) {
    Add-Check $false "DLL version" "package version not known"
}
elseif ([string]::IsNullOrEmpty($installedDllVersion)) {
    Add-Check $false "DLL version" "installed LiftoffLyrics.dll version not read"
}
elseif ((Get-NormalizedVersion $installedDllVersion) -eq (Get-NormalizedVersion $packageVersion)) {
    Add-Check $true "DLL version" ($installedDllVersion + " matches package " + $packageVersion)
}
else {
    Add-Check $false "DLL version" ($installedDllVersion + " does not match package " + $packageVersion)
}

$installedAppVersion = Get-FileVersion $controlApp
if ([string]::IsNullOrEmpty($packageVersion)) {
    Add-Check $false "Control app version" "package version not known"
}
elseif ([string]::IsNullOrEmpty($installedAppVersion)) {
    Add-Check $false "Control app version" "installed LiftoffLyricsControl.exe version not read"
}
elseif ((Get-NormalizedVersion $installedAppVersion) -eq (Get-NormalizedVersion $packageVersion)) {
    Add-Check $true "Control app version" ($installedAppVersion + " matches package " + $packageVersion)
}
else {
    Add-Check $false "Control app version" ($installedAppVersion + " does not match package " + $packageVersion)
}

if ([string]::IsNullOrEmpty($packageVersion)) {
    Add-Check $false "Package app version" "package version not known"
}
elseif ([string]::IsNullOrEmpty($packageAppVersion)) {
    Add-Check $false "Package app version" ("package LiftoffLyricsControl.exe not found next to Verify.ps1 (" + $scriptDir + ")")
}
elseif ((Get-NormalizedVersion $packageAppVersion) -eq (Get-NormalizedVersion $packageVersion)) {
    Add-Check $true "Package app version" ($packageAppVersion + " matches package " + $packageVersion)
}
else {
    Add-Check $false "Package app version" ($packageAppVersion + " does not match package " + $packageVersion)
}

$installedSourceCheckVersion = Get-FileVersion (Join-Path $pluginFolder "SourceCheck.exe")
if ([string]::IsNullOrEmpty($packageVersion)) {
    Add-Check $false "SourceCheck version" "package version not known"
}
elseif ([string]::IsNullOrEmpty($installedSourceCheckVersion)) {
    Add-Check $false "SourceCheck version" "installed SourceCheck.exe version not read"
}
elseif ((Get-NormalizedVersion $installedSourceCheckVersion) -eq (Get-NormalizedVersion $packageVersion)) {
    Add-Check $true "SourceCheck version" ($installedSourceCheckVersion + " matches package " + $packageVersion)
}
else {
    Add-Check $false "SourceCheck version" ($installedSourceCheckVersion + " does not match package " + $packageVersion)
}

$shader = Find-ShaderBundle $GameRoot
if (-not [string]::IsNullOrEmpty($shader)) {
    Add-Check $true "Shader bundle" ("present at " + $shader)
}
else {
    Add-Check $true "Shader bundle" "absent (fine; the built-in shader is used)"
}

$lyrics = Find-LyricFolder $GameRoot
if (-not [string]::IsNullOrEmpty($lyrics)) {
    $files = @(Get-ChildItem -LiteralPath $lyrics -File -ErrorAction SilentlyContinue |
               Where-Object { $_.Extension -eq ".lrc" -or $_.Extension -eq ".srt" -or $_.Extension -eq ".vtt" -or $_.Extension -eq ".txt" })
    Add-Check $true "Lyrics folder" ($files.Count.ToString() + " file(s) at " + $lyrics)
}
else {
    # 1.121.0: the lyrics folder is optional; the mod creates it on first start.
    Add-Check $true "Lyrics folder" "not found (fine; the mod creates it on first start)"
}

$source = Find-SourceCheck $GameRoot
if (-not [string]::IsNullOrEmpty($source)) {
    $sourceResult = ""
    try {
        foreach ($line in Get-Content -LiteralPath $source -ErrorAction SilentlyContinue) {
            if ($line -match "Result:\s*(PASS|FAIL)") { $sourceResult = $matches[1] }
        }
    }
    catch {
    }
    if ($sourceResult -eq "PASS") {
        Add-Check $true "SourceCheck result" ("PASS at " + $source)
    }
    elseif ($sourceResult -eq "FAIL") {
        Add-Check $false "SourceCheck result" ("FAIL in " + $source + "; run Collect.bat and send sourcecheck.txt")
    }
    else {
        # 1.120.0: a file with no Result line is not a pass; SourceCheck may have stopped early.
        Add-Check $false "SourceCheck result" ("no Result line in " + $source + "; run Collect.bat and send sourcecheck.txt")
    }
    # 1.156.40: an old SourceCheck.exe wrote an old report; it is not trusted.
    $sourceVersion = ""
    try {
        $sourceFirstLine = Get-Content -LiteralPath $source -TotalCount 1 -ErrorAction SilentlyContinue
        if ($sourceFirstLine -match "Liftoff Lyrics SourceCheck\s+([^\s]+)") { $sourceVersion = $matches[1] }
    }
    catch {
    }
    if ([string]::IsNullOrEmpty($packageVersion)) {
        Add-Check $false "SourceCheck report version" "package version not known"
    }
    elseif ([string]::IsNullOrEmpty($sourceVersion)) {
        Add-Check $false "SourceCheck report version" ("no version line in " + $source + "; run the new SourceCheck.exe and send sourcecheck.txt")
    }
    elseif ((Get-NormalizedVersion $sourceVersion) -eq (Get-NormalizedVersion $packageVersion)) {
        Add-Check $true "SourceCheck report version" ($sourceVersion + " matches package " + $packageVersion)
    }
    else {
        Add-Check $false "SourceCheck report version" ("old report " + $sourceVersion + " does not match package " + $packageVersion + "; run the new SourceCheck.exe and send sourcecheck.txt")
    }
}
else {
    Add-Check $true "SourceCheck" "sourcecheck.txt not found (optional; not an install fault)"
}

$verifyPath = Join-Path $GameRoot "verify.txt"
try {
    Set-Content -LiteralPath $verifyPath -Value $lines.ToArray() -Encoding UTF8
}
catch {
    Write-Host ("FAIL  verify.txt: " + $_.Exception.Message)
    exit 1
}

if ([string]::IsNullOrEmpty($Desktop)) {
    $Desktop = Get-DesktopPath
}
$onDesktop = $false
try {
    $desktopVerify = Join-Path $Desktop "verify.txt"
    Copy-Item -LiteralPath $verifyPath -Destination $desktopVerify -Force -ErrorAction Stop
    $onDesktop = Test-Path -LiteralPath $desktopVerify -PathType Leaf
}
catch {
    $onDesktop = $false
}
if (-not $onDesktop) {
    # 1.121.0: the Desktop copy is a convenience, not an install fault.
    $note = "Note: verify.txt is in the game folder: " + $verifyPath
    Write-Host $note
}
if ($script:failures -gt 0) { exit 1 }
exit 0
