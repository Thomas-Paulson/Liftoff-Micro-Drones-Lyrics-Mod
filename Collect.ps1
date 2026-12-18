param(
    [string]$GameRoot = "",
    [string]$Desktop = ""
)

# Collect the first run evidence into one zip: send-me.zip.
# The zip holds the BepInEx log, liftofflyrics-report.txt, liftofflyrics-state.json,
# every cached .lrc file, the config file and machine.txt.
# A missing file is listed in missing.txt; it never stops the zip.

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
        (Join-Path $plugins "LiftoffLyrics.dll"),
        (Join-Path (Join-Path $plugins "LiftoffLyrics") "LiftoffLyrics.dll")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return ""
}

function Find-ConfigFile([string]$root) {
    $configDir = Join-Path (Join-Path $root "BepInEx") "config"
    $candidates = @(
        (Join-Path $configDir "com.freebuff.liftofflyrics.cfg"),
        (Join-Path $configDir "LiftoffLyrics.cfg")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    if (Test-Path -LiteralPath $configDir -PathType Container) {
        $found = Get-ChildItem -LiteralPath $configDir -Filter "*liftofflyrics*.cfg" -File -ErrorAction SilentlyContinue |
                 Sort-Object Name | Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return ""
}

function Get-FileVersion([string]$path) {
    if ([string]::IsNullOrEmpty($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return "not found"
    }
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path)
        if (-not [string]::IsNullOrWhiteSpace($info.FileVersion)) { return $info.FileVersion.Trim() }
        if (-not [string]::IsNullOrWhiteSpace($info.ProductVersion)) { return $info.ProductVersion.Trim() }
    }
    catch {
    }
    return "version not read"
}

function Get-Sha256([string]$path) {
    if ([string]::IsNullOrEmpty($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return "not found"
    }
    try {
        return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    catch {
        return "hash not read"
    }
}

function Get-OsText {
    $version = [System.Environment]::OSVersion.Version
    $build = "{0}.{1}.{2}" -f $version.Major, $version.Minor, $version.Build
    $name = ""
    try {
        $key = Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion" -ErrorAction Stop
        if (-not [string]::IsNullOrWhiteSpace($key.ProductName)) {
            $name = [string]$key.ProductName
            if (-not [string]::IsNullOrWhiteSpace($key.DisplayVersion)) { $name = $name + " " + [string]$key.DisplayVersion }
        }
        if ($null -ne $key.UBR -and [string]$key.UBR -ne "") {
            $build = "{0}.{1}" -f $build, [string]$key.UBR
        }
    }
    catch {
    }
    if ([string]::IsNullOrWhiteSpace($name)) { $name = "Windows" }
    return @{ Name = $name; Build = $build }
}

function Get-GpuName {
    $names = @()
    try {
        $names = @(Get-CimInstance -ClassName Win32_VideoController -ErrorAction Stop |
            ForEach-Object { $_.Name } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }
    catch {
        try {
            $names = @(Get-WmiObject -Class Win32_VideoController -ErrorAction Stop |
                ForEach-Object { $_.Name } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
        }
        catch {
            $names = @()
        }
    }
    if ($names.Count -eq 0) { return "not found" }
    $unique = @($names | Select-Object -Unique)
    return ($unique -join "; ")
}

function Get-GameExe([string]$root) {
    $named = Join-Path $root "Liftoff Micro Drones.exe"
    if (Test-Path -LiteralPath $named -PathType Leaf) { return $named }
    try {
        $found = Get-ChildItem -LiteralPath $root -Filter "*.exe" -File -ErrorAction SilentlyContinue |
                 Sort-Object Name | Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    catch {
    }
    return ""
}

function Get-ConfigValue([string]$path, [string]$key) {
    if ([string]::IsNullOrEmpty($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) { return "" }
    try {
        $text = Get-Content -LiteralPath $path -Raw -ErrorAction Stop
        $match = [regex]::Match($text, "(?im)^\s*" + [regex]::Escape($key) + "\s*=\s*(.+?)\s*$")
        if ($match.Success) { return $match.Groups[1].Value.Trim() }
    }
    catch {
    }
    return ""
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

function New-ZipFile([string]$source, [string]$destination) {
    if (Test-Path -LiteralPath $destination -PathType Leaf) {
        Remove-Item -LiteralPath $destination -Force -ErrorAction SilentlyContinue
    }

    # .NET Framework 4.5 and Windows PowerShell 5.1 have this assembly.
    try {
        Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
        [System.IO.Compression.ZipFile]::CreateFromDirectory($source, $destination)
        if ((Test-Path -LiteralPath $destination -PathType Leaf) -and
            ((Get-Item -LiteralPath $destination).Length -gt 0)) {
            return "Framework ZipFile"
        }
    }
    catch {
    }

    # Windows 10 and 11 also ship tar.exe. -a picks the zip format.
    try {
        $tar = Get-Command tar.exe -ErrorAction SilentlyContinue
        if ($tar) {
            if (Test-Path -LiteralPath $destination -PathType Leaf) {
                Remove-Item -LiteralPath $destination -Force -ErrorAction SilentlyContinue
            }
            & $tar.Source -a -c -f $destination -C $source .
            if ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $destination -PathType Leaf) -and
                ((Get-Item -LiteralPath $destination).Length -gt 0)) {
                return "tar.exe"
            }
        }
    }
    catch {
    }

    return ""
}

function Write-PlainFile([string]$path, [string[]]$lines) {
    $parent = Split-Path -Parent $path
    if (-not [string]::IsNullOrEmpty($parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($path, $lines, $encoding)
}

if ([string]::IsNullOrEmpty($GameRoot)) {
    if (Test-Path -LiteralPath $gameFinder -PathType Leaf) {
        $found = Find-LiftoffGame -Requested "" -StartDir $scriptDir -SteamRoot ""
        if (-not [string]::IsNullOrEmpty($found.Path)) { $GameRoot = $found.Path }
    }
    if ([string]::IsNullOrEmpty($GameRoot)) { $GameRoot = Find-GameRoot $scriptDir }
}
if ([string]::IsNullOrEmpty($GameRoot) -or -not (Test-Path -LiteralPath $GameRoot -PathType Container)) {
    $GameRoot = $scriptDir
}
if ([string]::IsNullOrEmpty($Desktop)) {
    $Desktop = Get-DesktopPath
}
try {
    New-Item -ItemType Directory -Force -Path $Desktop | Out-Null
}
catch {
}

$zipRoot = Join-Path $GameRoot "send-me.zip"
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("liftoff-collect-" + [Guid]::NewGuid().ToString("N"))
$missing = New-Object System.Collections.Generic.List[string]
$script:lrcSeen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

function Add-Missing([string]$name) {
    if (-not $missing.Contains($name)) { $missing.Add($name) }
}

function Copy-One([string]$source, [string]$relative) {
    try {
        $dest = Join-Path $stage $relative
        $parent = Split-Path -Parent $dest
        if (-not [string]::IsNullOrEmpty($parent)) {
            New-Item -ItemType Directory -Force -Path $parent | Out-Null
        }
        Copy-Item -LiteralPath $source -Destination $dest -Force -ErrorAction Stop
    }
    catch {
        Add-Missing ($relative + " (copy failed)")
    }
}

function Add-LrcFolder([string]$folder, [string]$prefix) {
    if ([string]::IsNullOrEmpty($folder) -or -not (Test-Path -LiteralPath $folder -PathType Container)) {
        return 0
    }
    $count = 0
    $base = [System.IO.Path]::GetFullPath($folder).TrimEnd('\', '/')
    try {
        $files = @(Get-ChildItem -LiteralPath $base -Recurse -Filter "*.lrc" -File -ErrorAction SilentlyContinue |
                   Sort-Object FullName)
    }
    catch {
        return 0
    }
    foreach ($file in $files) {
        if (-not $script:lrcSeen.Add($file.FullName)) { continue }
        $relative = $file.FullName.Substring($base.Length).TrimStart('\', '/')
        $zipPath = "lyrics"
        if (-not [string]::IsNullOrEmpty($prefix)) { $zipPath = $zipPath + "/" + $prefix }
        if (-not [string]::IsNullOrEmpty($relative)) { $zipPath = $zipPath + "/" + $relative.Replace('\', '/') }
        Copy-One $file.FullName $zipPath
        $count++
    }
    return $count
}

try {
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    $bep = Join-Path $GameRoot "BepInEx"
    $plugins = Join-Path $bep "plugins"
    $pluginDir = Join-Path $plugins "LiftoffLyrics"
    $plugin = Find-PluginDll $GameRoot
    $configPath = Find-ConfigFile $GameRoot

    # 1. The BepInEx log.
    $log = Join-Path $bep "LogOutput.log"
    if (Test-Path -LiteralPath $log -PathType Leaf) {
        Copy-One $log "BepInEx/LogOutput.log"
    }
    else {
        Add-Missing "BepInEx/LogOutput.log"
    }

    # 2. The report and 3. the state file written by F7.
    $report = Join-Path $GameRoot "liftofflyrics-report.txt"
    if (Test-Path -LiteralPath $report -PathType Leaf) {
        Copy-One $report "liftofflyrics-report.txt"
    }
    else {
        Add-Missing "liftofflyrics-report.txt"
    }

    $state = Join-Path $GameRoot "liftofflyrics-state.json"
    if (Test-Path -LiteralPath $state -PathType Leaf) {
        Copy-One $state "liftofflyrics-state.json"
    }
    else {
        $pluginState = Join-Path $pluginDir "liftofflyrics-state.json"
        if (Test-Path -LiteralPath $pluginState -PathType Leaf) {
            Copy-One $pluginState "liftofflyrics-state.json"
        }
        else {
            Add-Missing "liftofflyrics-state.json"
        }
    }

    # The one-key demo proof file: six PASS or FAIL lines. It is listed in missing.txt
    # when the key has not been pressed yet.
    $proof = Join-Path $GameRoot "liftofflyrics-proof.txt"
    if (Test-Path -LiteralPath $proof -PathType Leaf) {
        Copy-One $proof "liftofflyrics-proof.txt"
    }
    else {
        Add-Missing "liftofflyrics-proof.txt"
    }

    # 4. Every cached .lrc file. The default cache and lyric folder is the lyrics
    # folder beside the plugin. A config can point to another folder.
    $lrcCount = 0
    $defaultLyrics = Join-Path $pluginDir "lyrics"
    $lrcCount += Add-LrcFolder $defaultLyrics ""
    $lyricsValue = Get-ConfigValue $configPath "Lyrics folder"
    if (-not [string]::IsNullOrEmpty($lyricsValue)) {
        $lyricsDir = if ([System.IO.Path]::IsPathRooted($lyricsValue)) { $lyricsValue } else { Join-Path $pluginDir $lyricsValue }
        if ([System.IO.Path]::GetFullPath($lyricsDir) -ne [System.IO.Path]::GetFullPath($defaultLyrics)) {
            $lrcCount += Add-LrcFolder $lyricsDir "configured-lyrics"
        }
    }
    $cacheValue = Get-ConfigValue $configPath "Cache folder"
    if (-not [string]::IsNullOrEmpty($cacheValue)) {
        $cacheDir = if ([System.IO.Path]::IsPathRooted($cacheValue)) { $cacheValue } else { Join-Path $pluginDir $cacheValue }
        if ([System.IO.Path]::GetFullPath($cacheDir) -ne [System.IO.Path]::GetFullPath($defaultLyrics)) {
            $lrcCount += Add-LrcFolder $cacheDir "configured-cache"
        }
    }
    if (Test-Path -LiteralPath $pluginDir -PathType Container) {
        $extra = @(Get-ChildItem -LiteralPath $pluginDir -Filter "*.lrc" -File -ErrorAction SilentlyContinue |
                   Sort-Object FullName)
        foreach ($file in $extra) {
            if (-not $script:lrcSeen.Add($file.FullName)) { continue }
            Copy-One $file.FullName ("lyrics/" + $file.Name)
            $lrcCount++
        }
    }
    if ($lrcCount -eq 0) {
        Add-Missing "lyrics/*.lrc (no cached lyric file found)"
    }

    # 5. The plugin config file.
    if (-not [string]::IsNullOrEmpty($configPath)) {
        Copy-One $configPath ("BepInEx/config/" + (Split-Path -Leaf $configPath))
    }
    else {
        Add-Missing "BepInEx/config/com.freebuff.liftofflyrics.cfg"
    }

    # 6. machine.txt: OS build, GPU name, game version, BepInEx version, plugin DLL hash.
    $os = Get-OsText
    $gameExe = Get-GameExe $GameRoot
    $bepDll = Join-Path $bep (Join-Path "core" "BepInEx.dll")
    $machine = @(
        "Liftoff Lyrics machine",
        ("OS: " + $os.Name),
        ("OS build: " + $os.Build),
        ("GPU: " + (Get-GpuName)),
        ("Game exe: " + $(if ([string]::IsNullOrEmpty($gameExe)) { "not found" } else { Split-Path -Leaf $gameExe })),
        ("Game version: " + (Get-FileVersion $gameExe)),
        ("BepInEx version: " + (Get-FileVersion $bepDll)),
        ("Plugin DLL: " + $(if ([string]::IsNullOrEmpty($plugin)) { "not found" } else { $plugin })),
        ("Plugin DLL SHA-256: " + (Get-Sha256 $plugin)),
        ("Game folder: " + $GameRoot)
    )
    Write-PlainFile (Join-Path $stage "machine.txt") $machine

    $missingLines = @()
    if ($missing.Count -eq 0) {
        $missingLines = @("No files are missing.")
    }
    else {
        $missingLines = $missing.ToArray()
    }
    Write-PlainFile (Join-Path $stage "missing.txt") $missingLines

    $method = New-ZipFile $stage $zipRoot
    if (-not [string]::IsNullOrEmpty($method)) {
        $onDesktop = $false
        try {
            $desktopZip = Join-Path $Desktop "send-me.zip"
            Copy-Item -LiteralPath $zipRoot -Destination $desktopZip -Force -ErrorAction Stop
            $onDesktop = Test-Path -LiteralPath $desktopZip -PathType Leaf
        }
        catch {
            $onDesktop = $false
        }
        if ($onDesktop) {
            Write-Host ("send-me.zip is on the Desktop: " + $desktopZip)
        }
        else {
            Write-Host ("send-me.zip is in the game folder, not the Desktop: " + $zipRoot)
        }
    }
    else {
        Write-Host ("send-me.zip could not be made in the game folder: " + $GameRoot)
    }
}
catch {
    Write-Host ("send-me.zip could not be made: " + $_.Exception.Message)
}
finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}
exit 0
