# One step before the first flight: put the built plugin into the game folder and
# print the three keys to press. It does not start the game.
#
# Use:
#   powershell -ExecutionPolicy Bypass -File scripts\first-run.ps1
#   powershell -ExecutionPolicy Bypass -File scripts\first-run.ps1 -GameDir "X:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
#
# The game is found from the Steam library list when -GameDir is not given. Nothing is
# written outside the game folder.

param(
    [string]$GameDir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$gameName = "Liftoff Micro Drones"

function Fail([string]$text) {
    Write-Host $text -ForegroundColor Red
    exit 1
}

function Find-GameFolder {
    if ($GameDir -ne "") {
        return $GameDir
    }

    $candidates = New-Object System.Collections.Generic.List[string]
    try {
        $steam = (Get-ItemProperty -Path "HKCU:\Software\Valve\Steam" -ErrorAction Stop).SteamPath
        if ($steam) {
            $candidates.Add($steam)
            $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
            if (Test-Path -LiteralPath $vdf) {
                $text = Get-Content -LiteralPath $vdf -Raw
                foreach ($match in [regex]::Matches($text, '"path"\s+"([^"]+)"')) {
                    $candidates.Add($match.Groups[1].Value.Replace("\\", "\"))
                }
            }
        }
    }
    catch {
        # No Steam key: the -GameDir path is the only way. The message below says so.
    }

    foreach ($library in $candidates) {
        $path = Join-Path $library ("steamapps\common\" + $gameName)
        if (Test-Path -LiteralPath $path) {
            return $path
        }
    }

    return ""
}

if ($GameDir -eq "") {
    $GameDir = Find-GameFolder
}
if ($GameDir -eq "" -or -not (Test-Path -LiteralPath $GameDir)) {
    Write-Host "Game folder not found." -ForegroundColor Red
    Write-Host "Pass it: scripts\first-run.ps1 -GameDir `"X:\SteamLibrary\steamapps\common\$gameName`""
    exit 1
}

$exe = Join-Path $GameDir ($gameName + ".exe")
if (-not (Test-Path -LiteralPath $exe)) {
    Fail "This is not the game folder: no $gameName.exe in $GameDir"
}

$bepInEx = Join-Path $GameDir "BepInEx\plugins"
if (-not (Test-Path -LiteralPath $bepInEx)) {
    Fail "BepInEx\plugins is missing from $GameDir. Install BepInEx 5.4.23.3 into the game first."
}

if (Get-Process -Name $gameName -ErrorAction SilentlyContinue) {
    Fail "$gameName is running. Close the game, then run this script again."
}

$dll = Join-Path $root "dist\LiftoffLyrics.dll"
if (-not (Test-Path -LiteralPath $dll)) {
    $built = Join-Path $root "src\LiftoffLyrics\bin\Release\netstandard2.1\LiftoffLyrics.dll"
    if (Test-Path -LiteralPath $built) {
        $dll = $built
    }
    else {
        $release = Join-Path $root "src\LiftoffLyrics\bin\Release"
        $found = $null
        if (Test-Path -LiteralPath $release) {
            $found = Get-ChildItem -LiteralPath $release -Recurse -Filter "LiftoffLyrics.dll" -ErrorAction SilentlyContinue |
                     Sort-Object LastWriteTime -Descending | Select-Object -First 1
        }
        if (-not $found) {
            Fail "No built LiftoffLyrics.dll found. Run scripts\build.bat first, then run this script again."
        }

        $dll = $found.FullName
    }
}

$target = Join-Path $bepInEx "LiftoffLyrics"
New-Item -ItemType Directory -Force -Path $target | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $target "Lyrics") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $target "Music") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $target "Songs") | Out-Null

$written = Join-Path $target "LiftoffLyrics.dll"
Copy-Item -LiteralPath $dll -Destination $written -Force

$font = Join-Path $root "tools\fonts\ArchivoBlack-Regular.ttf"
if (Test-Path -LiteralPath $font) {
    Copy-Item -LiteralPath $font -Destination (Join-Path $target "ArchivoBlack-Regular.ttf") -Force
}
$glyphs = Join-Path $root "src\LiftoffLyrics\NeonGlyphs.txt"
if (Test-Path -LiteralPath $glyphs) {
    Copy-Item -LiteralPath $glyphs -Destination (Join-Path $target "NeonGlyphs.txt") -Force
}

$watcher = Join-Path $root "src\LiftoffLyrics\MediaWatcher.ps1"
if (Test-Path -LiteralPath $watcher) {
    Copy-Item -LiteralPath $watcher -Destination (Join-Path $target "MediaWatcher.ps1") -Force
}

$sourceCheck = Join-Path $root "dist\SourceCheck.exe"
if (Test-Path -LiteralPath $sourceCheck) {
    Copy-Item -LiteralPath $sourceCheck -Destination (Join-Path $target "SourceCheck.exe") -Force
}

$info = (Get-Item -LiteralPath $written).VersionInfo
$version = $info.FileVersion
if ([string]::IsNullOrWhiteSpace($version)) {
    $version = $info.ProductVersion
}
if ([string]::IsNullOrWhiteSpace($version)) {
    $version = "unknown"
}

Write-Host ""
Write-Host ("Liftoff Lyrics " + $version + " written to:") -ForegroundColor Green
Write-Host ("  " + $written)
Write-Host ""
Write-Host "Start the game and load a level. Then press:"
Write-Host "  Numpad 1  words on the level (on by default; press it if you see none)"
Write-Host "  Numpad 5  the diagnostic panel"
Write-Host "  Numpad 0  the settings menu"
Write-Host ""
Write-Host ("The first-run report is here: " + (Join-Path $target "report.txt"))
Write-Host "Read it after the run: it says what the plugin found, line by line."
exit 0
