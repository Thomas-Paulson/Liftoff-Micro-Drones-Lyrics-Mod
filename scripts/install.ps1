# Installs or removes the built plugin in the game's BepInEx folder.
#
#   scripts\install.ps1
#   scripts\install.ps1 -GameDir "X:\path\to\Liftoff Micro Drones"
#   scripts\install.ps1 -Uninstall
#
# It never deletes your lyric, song or cache files. A previous DLL is copied to
# BepInEx\LiftoffLyrics-backup before it is replaced. That folder is outside
# BepInEx\plugins, so BepInEx does not scan or load the old DLL.

param(
    [switch]$Uninstall,
    [string]$GameDir = "T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Fail([string]$text) {
    Write-Host $text -ForegroundColor Red
    exit 1
}

function VersionOf([string]$path) {
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path)
        if (-not [string]::IsNullOrWhiteSpace($info.ProductVersion)) { return $info.ProductVersion }
        if (-not [string]::IsNullOrWhiteSpace($info.FileVersion)) { return $info.FileVersion }
    } catch {
        return "unknown"
    }
    return "unknown"
}

# Old installers kept the previous DLL inside BepInEx\plugins, where BepInEx scans
# and loads it. Move those files to the backup folder outside the scan path.
function MoveOldBackups([string]$pluginDir, [string]$newBackup) {
    $old = Join-Path $pluginDir "backup"
    if (-not (Test-Path -LiteralPath $old)) { return }

    New-Item -ItemType Directory -Force -Path $newBackup | Out-Null
    $files = Get-ChildItem -LiteralPath $old -File -ErrorAction SilentlyContinue
    foreach ($file in $files) {
        Move-Item -LiteralPath $file.FullName -Destination (Join-Path $newBackup $file.Name) -Force
    }

    $left = Get-ChildItem -LiteralPath $old -Force -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $left) {
        Remove-Item -LiteralPath $old -Force
    }
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    Fail "Game folder not found: $GameDir`nPass your path:  scripts\install.bat -GameDir ""T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"""
}

$bepinex = Join-Path $GameDir "BepInEx\plugins"
if (-not (Test-Path -LiteralPath $bepinex)) {
    Fail "BepInEx\plugins not found in $GameDir. Install BepInEx 5 into the game first."
}

$target = Join-Path $bepinex "LiftoffLyrics"
$backupRoot = Join-Path $GameDir "BepInEx\LiftoffLyrics-backup"

if (Get-Process -Name "Liftoff Micro Drones" -ErrorAction SilentlyContinue) {
    Fail "Liftoff Micro Drones is running. Close the game, then run the script again."
}

MoveOldBackups $target $backupRoot

if ($Uninstall) {
    if (-not (Test-Path -LiteralPath $target)) {
        Write-Host "Liftoff Lyrics is not installed in: $bepinex" -ForegroundColor Yellow
        exit 0
    }

    $programFiles = @("LiftoffLyrics.dll", "LiftoffLyrics.pdb", "LiftoffLyricsControl.exe", "MediaWatcher.ps1", "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt", "SourceCheck.exe")
    foreach ($name in $programFiles) {
        $file = Join-Path $target $name
        if (Test-Path -LiteralPath $file) {
            Remove-Item -LiteralPath $file -Force
            Write-Host "Removed $name"
        }
    }

    Write-Host "Uninstalled Liftoff Lyrics from: $target" -ForegroundColor Green
    Write-Host "Your Lyrics, Music and Songs folders were left in place."
    if (Test-Path -LiteralPath $backupRoot) {
        Write-Host "The older DLL backups are in: $backupRoot"
    }
    exit 0
}

$dll = Join-Path $root "dist\LiftoffLyrics.dll"
if (-not (Test-Path -LiteralPath $dll)) {
    Fail "dist\LiftoffLyrics.dll not found. Build it first:  scripts\build.bat"
}
$newVersion = VersionOf $dll
$control = Join-Path $root "app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe"
if (-not (Test-Path -LiteralPath $control)) {
    Fail "app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe not found. Build it first:  scripts\build.bat"
}

$lyrics = Join-Path $target "Lyrics"
$music = Join-Path $target "Music"
New-Item -ItemType Directory -Force -Path $lyrics | Out-Null
New-Item -ItemType Directory -Force -Path $music | Out-Null

# Keep the DLL that is already installed before it is replaced.
$installedDll = Join-Path $target "LiftoffLyrics.dll"
if (Test-Path -LiteralPath $installedDll) {
    $oldVersion = VersionOf $installedDll
    New-Item -ItemType Directory -Force -Path $backupRoot | Out-Null
    $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
    $copy = Join-Path $backupRoot ("LiftoffLyrics-" + $stamp + ".dll")
    Copy-Item -LiteralPath $installedDll -Destination $copy -Force
    Write-Host "Backed up installed version $oldVersion to: $copy"
} else {
    Write-Host "No earlier LiftoffLyrics.dll to back up."
}

# One song file and its lyric file of the same name: the mod plays the song itself, so the
# words follow that audio exactly. This note is only written when the folder is empty.
$songs = Get-ChildItem -LiteralPath $music -File -ErrorAction SilentlyContinue |
         Where-Object { $_.Extension -in ".ogg", ".wav", ".mp3" }
if (-not $songs) {
    $note = @"
Put one song file here: .ogg, .wav or .mp3.

Name it after the song, so the lyric file is found:
    Music\Artist - Title.ogg
    Lyrics\Artist - Title.lrc

The mod plays this file and takes the song time from that audio, so the words
and the voice line up to the frame. Press Numpad - to play or pause, Numpad 6
for the next song in this folder.

Without a song file here, the mod follows the Windows media session: YouTube in a
browser, YouTube Music, Spotify, VLC, any player. Numpad - then starts it from 0:00.
SourceCheck.exe (in the zip root) prints what the mod sees, without the game.
"@
    Set-Content -LiteralPath (Join-Path $music "PUT YOUR SONG HERE.txt") -Value $note -Encoding UTF8
}

Copy-Item -LiteralPath $dll -Destination $installedDll -Force
$pdb = Join-Path $root "dist\LiftoffLyrics.pdb"
if (Test-Path -LiteralPath $pdb) {
    Copy-Item -LiteralPath $pdb -Destination (Join-Path $target "LiftoffLyrics.pdb") -Force
}
$watcher = Join-Path $root "src\LiftoffLyrics\MediaWatcher.ps1"
if (Test-Path -LiteralPath $watcher) {
    Copy-Item -LiteralPath $watcher -Destination (Join-Path $target "MediaWatcher.ps1") -Force
}
$sourceCheck = Join-Path $root "dist\SourceCheck.exe"
if (Test-Path -LiteralPath $sourceCheck) {
    Copy-Item -LiteralPath $sourceCheck -Destination (Join-Path $target "SourceCheck.exe") -Force
}
Copy-Item -LiteralPath $control -Destination (Join-Path $target "LiftoffLyricsControl.exe") -Force

# The outline font and the old stroke table: data, so shapes can be edited without a rebuild.
$font = Join-Path $root "tools\fonts\ArchivoBlack-Regular.ttf"
if (Test-Path -LiteralPath $font) {
    Copy-Item -LiteralPath $font -Destination (Join-Path $target "ArchivoBlack-Regular.ttf") -Force
}
$glyphs = Join-Path $root "src\LiftoffLyrics\NeonGlyphs.txt"
if (Test-Path -LiteralPath $glyphs) {
    Copy-Item -LiteralPath $glyphs -Destination (Join-Path $target "NeonGlyphs.txt") -Force
}

# Keep his own lyric files. Only add the sample when the folder is empty of lyrics.
$existing = Get-ChildItem -LiteralPath $lyrics -File -ErrorAction SilentlyContinue |
            Where-Object { $_.Extension -in ".lrc", ".srt", ".txt" }
if (-not $existing) {
    $sample = Join-Path $root "samples\example.lrc"
    if (Test-Path -LiteralPath $sample) {
        Copy-Item -LiteralPath $sample -Destination (Join-Path $lyrics "example.lrc") -Force
    }
}

$writtenVersion = VersionOf $installedDll
Write-Host ("Installed Liftoff Lyrics {0} to: {1}" -f $writtenVersion, $target) -ForegroundColor Green
Write-Host ("The DLL reports version {0}; the source built version is {1}." -f $writtenVersion, $newVersion)
Write-Host "Put your lyric files (.lrc, .srt, .txt) in: $lyrics"
Write-Host "Next: run scripts\check.bat to confirm every file is in place."
Write-Host "To remove the plugin later: scripts\install.bat -Uninstall"
Write-Host "Keys and setup: README.md in the project folder."
exit 0
