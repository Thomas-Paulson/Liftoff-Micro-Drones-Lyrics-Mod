# Checks an installed copy of Liftoff Lyrics. Reads only: it changes nothing.
# Use:  scripts\check.bat        (or: scripts\check.bat -GameDir "X:\path\to\game")

param(
    [string]$GameDir = "T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
)

$ErrorActionPreference = "Continue"
$expectedVersion = "1.154.0"
$versionFile = Join-Path (Split-Path -Parent $PSScriptRoot) "src\LiftoffLyrics\LiftoffLyrics.csproj"
if (Test-Path -LiteralPath $versionFile) {
    $versionMatch = [regex]::Match((Get-Content -LiteralPath $versionFile -Raw), '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>')
    if ($versionMatch.Success) { $expectedVersion = $versionMatch.Groups[1].Value }
}
$problems = 0

function Pass([string]$text) {
    Write-Host ("PASS  " + $text) -ForegroundColor Green
}

function Fail([string]$text, [string]$fix) {
    $script:problems = $script:problems + 1
    Write-Host ("FAIL  " + $text) -ForegroundColor Red
    if ($fix) { Write-Host ("      Fix: " + $fix) -ForegroundColor Yellow }
}

function Info([string]$text) {
    Write-Host ("INFO  " + $text) -ForegroundColor DarkGray
}

Write-Host ("Liftoff Lyrics " + $expectedVersion + " - install check")
Write-Host ("Game folder: " + $GameDir)
Write-Host ""

# 1. Game folder and exe.
$exe = Join-Path $GameDir "Liftoff Micro Drones.exe"
if ((Test-Path -LiteralPath $GameDir) -and (Test-Path -LiteralPath $exe)) {
    Pass ("game folder and " + '"Liftoff Micro Drones.exe"')
} else {
    Fail ("game not found at " + $GameDir) ("pass the right folder:  check.bat -GameDir ""T:\SteamLibrary\steamapps\common\Liftoff Micro Drones""")
}

# 2. BepInEx.
$bepDll = Join-Path $GameDir "BepInEx\core\BepInEx.dll"
if (Test-Path -LiteralPath $bepDll) {
    $bepVersion = (Get-Item -LiteralPath $bepDll).VersionInfo.FileVersion
    Pass ("BepInEx installed" + $(if ($bepVersion) { " (" + $bepVersion + ")" } else { "" }))
} else {
    Fail ("BepInEx.dll missing at " + $bepDll) "install BepInEx 5.4.23.3 into the game folder (unzip it into the game root), then run check.bat again"
}

# 3. Plugin DLL and its version.
$pluginDir = Join-Path $GameDir "BepInEx\plugins\LiftoffLyrics"
$pluginDll = Join-Path $pluginDir "LiftoffLyrics.dll"
if (Test-Path -LiteralPath $pluginDll) {
    $pluginVersion = (Get-Item -LiteralPath $pluginDll).VersionInfo.FileVersion
    if ($pluginVersion -and $pluginVersion.StartsWith($expectedVersion)) {
        Pass ("plugin installed (" + $pluginVersion + ")")
    } else {
        Fail ("plugin version is " + $pluginVersion + ", expected " + $expectedVersion) "copy the new dist\LiftoffLyrics.dll into BepInEx\plugins\LiftoffLyrics\ (run scripts\install.bat)"
    }
} else {
    Fail ("plugin DLL missing at " + $pluginDll) "run scripts\install.bat, or copy dist\LiftoffLyrics.dll into that folder"
}

# 4. Watcher script for the song name.
$watcher = Join-Path $pluginDir "MediaWatcher.ps1"
if (Test-Path -LiteralPath $watcher) {
    Pass "MediaWatcher.ps1 next to the plugin"
} else {
    Fail ("MediaWatcher.ps1 missing at " + $watcher) "run scripts\install.bat again, or copy src\LiftoffLyrics\MediaWatcher.ps1 into that folder"
}

# 4b. The outline font every sign style reads at start.
$font = Join-Path $pluginDir "ArchivoBlack-Regular.ttf"
if (Test-Path -LiteralPath $font) {
    Pass "ArchivoBlack-Regular.ttf next to the plugin"
} else {
    Fail ("ArchivoBlack-Regular.ttf missing at " + $font) "run scripts\install.bat again; without the font no sign style can draw"
}

# 4c. The old neon stroke table, used only when the font is missing.
$glyphs = Join-Path $pluginDir "NeonGlyphs.txt"
if (Test-Path -LiteralPath $glyphs) {
    $shapeCount = (Get-Content -LiteralPath $glyphs |
                   Where-Object { $_ -match "^[^#\s]" -and $_ -match ":" }).Count
    Pass ("NeonGlyphs.txt next to the plugin (" + $shapeCount + " tube shapes)")
} else {
    Fail ("NeonGlyphs.txt missing at " + $glyphs) "run scripts\install.bat again; without the table the old Neon fallback is unavailable, but the font styles still work"
}

# 4d. The companion app.
$control = Join-Path $pluginDir "LiftoffLyricsControl.exe"
if (Test-Path -LiteralPath $control) {
    $controlVersion = (Get-Item -LiteralPath $control).VersionInfo.FileVersion
    if ($controlVersion -and $controlVersion.StartsWith($expectedVersion)) {
        Pass ("companion app next to the plugin (" + $controlVersion + ")")
    } else {
        Fail ("companion app version is " + $controlVersion + ", expected " + $expectedVersion) "run scripts\install.bat again"
    }
} else {
    Fail ("LiftoffLyricsControl.exe missing at " + $control) "run scripts\install.bat again"
}

# 5. Lyrics folder with at least one file.
$lyricsDir = Join-Path $pluginDir "lyrics"
$lyricFiles = @()
if (Test-Path -LiteralPath $lyricsDir) {
    $lyricFiles = Get-ChildItem -LiteralPath $lyricsDir -File -ErrorAction SilentlyContinue |
                  Where-Object { $_.Extension -in ".lrc", ".srt", ".txt" }
}
if ($lyricFiles.Count -gt 0) {
    Pass ("lyrics folder has " + $lyricFiles.Count + " file(s)")
} else {
    Fail ("no lyric files in " + $lyricsDir) "put a timed file there named after the song, for example:  Daft Punk - Get Lucky.lrc"
}

# 6. Log from the last game start.
$log = Join-Path $GameDir "BepInEx\LogOutput.log"
$wanted = "Liftoff Lyrics " + $expectedVersion + " loaded"
if (-not (Test-Path -LiteralPath $log)) {
    Fail ("no BepInEx log yet at " + $log) "start the game once, close it, then run check.bat again"
} else {
    $text = Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue
    if ($text -and $text.Contains($wanted)) {
        Pass ("log says: " + $wanted)
    } else {
        Fail ("log has no line: " + $wanted) "the plugin is not loading. Open BepInEx\LogOutput.log and look near the top for a line that starts with [Error; that line says what stopped it."
    }
}

# 7. Things that are only information.
$goggles = Join-Path $GameDir "BepInEx\plugins\LiftoffMonoGoggles"
if (Test-Path -LiteralPath $goggles) {
    Info "LiftoffMonoGoggles is installed too; this check never touches it."
}

$running = Get-Process -Name "Liftoff Micro Drones" -ErrorAction SilentlyContinue
if ($running) {
    Info "Liftoff Micro Drones is running now. Close it before you install a new DLL."
}

Write-Host ""
if ($problems -eq 0) {
    Write-Host "PASS" -ForegroundColor Green
    Write-Host "Next: start the game and your music. Words paint themselves; Numpad 1 turns them off and on."
    exit 0
}

Write-Host ("FAIL (" + $problems + " problems)") -ForegroundColor Red
Write-Host "Fix the lines above, then run check.bat again."
exit 1
