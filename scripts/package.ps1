# Makes an install zip from the built plugin. Run build.bat first.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Fail([string]$text) {
    Write-Host $text -ForegroundColor Red
    exit 1
}

$dll = Join-Path $root "src\LiftoffLyrics\bin\Release\netstandard2.1\LiftoffLyrics.dll"
if (-not (Test-Path -LiteralPath $dll)) {
    Fail "src\LiftoffLyrics\bin\Release\netstandard2.1\LiftoffLyrics.dll not found. Build it first:  scripts\build.bat"
}

# Version from the plugin csproj.
$version = "1.0.0"
$csproj  = Join-Path $root "src\LiftoffLyrics\LiftoffLyrics.csproj"
if (Test-Path -LiteralPath $csproj) {
    $text = Get-Content -LiteralPath $csproj -Raw
    $m = [regex]::Match($text, "<Version>\s*([^<\s]+)\s*</Version>")
    if ($m.Success) { $version = $m.Groups[1].Value }
}

$requiredRoot = @("INSTALL.bat", "UNINSTALL.bat", "Install.ps1", "Uninstall.ps1", "FindGame.ps1", "START-HERE.txt",
    "README.md", "USAGE.md", "SETTINGS.md", "QUICKSTART.md", "TEST-SHEET.md", "REPORT.md",
    "Collect.bat", "Collect.ps1", "Verify.bat", "Verify.ps1")
foreach ($name in $requiredRoot) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)) {
        Fail ("required release file missing: " + $name)
    }
}
$requiredDocs = @("audit-1to1.md", "source-routes.md", "look-parity.md", "placement-parity.md", "lyrics-lookup.md", "hooks.md", "safety.md")
foreach ($name in $requiredDocs) {
    if (-not (Test-Path -LiteralPath (Join-Path $root (Join-Path "docs" $name)) -PathType Leaf)) {
        Fail ("required doc missing: docs\" + $name)
    }
}

$staging = Join-Path ([System.IO.Path]::GetTempPath()) ("LiftoffLyrics_" + [guid]::NewGuid().ToString("N"))
$inner   = Join-Path $staging "BepInEx\plugins\LiftoffLyrics"
New-Item -ItemType Directory -Force -Path (Join-Path $inner "lyrics") | Out-Null

Copy-Item -LiteralPath $dll -Destination (Join-Path $inner "LiftoffLyrics.dll") -Force
$watcher = Join-Path $root "src\LiftoffLyrics\MediaWatcher.ps1"
if (Test-Path -LiteralPath $watcher) {
    Copy-Item -LiteralPath $watcher -Destination (Join-Path $inner "MediaWatcher.ps1") -Force
}
# SourceCheck.exe: the proof tool, at the zip root and next to the plugin.
$sourceCheck = Join-Path $root "tools\SourceCheck\bin\Release\net472\SourceCheck.exe"
if (-not (Test-Path -LiteralPath $sourceCheck)) {
    Fail "tools\SourceCheck\bin\Release\net472\SourceCheck.exe not found. Build it first:  scripts\build-sourcecheck.bat"
}
Copy-Item -LiteralPath $sourceCheck -Destination (Join-Path $staging "SourceCheck.exe") -Force
Copy-Item -LiteralPath $sourceCheck -Destination (Join-Path $inner "SourceCheck.exe") -Force
$font = Join-Path $root "tools\fonts\ArchivoBlack-Regular.ttf"
if (Test-Path -LiteralPath $font) {
    Copy-Item -LiteralPath $font -Destination (Join-Path $inner "ArchivoBlack-Regular.ttf") -Force
}
$glyphs = Join-Path $root "src\LiftoffLyrics\NeonGlyphs.txt"
if (Test-Path -LiteralPath $glyphs) {
    Copy-Item -LiteralPath $glyphs -Destination (Join-Path $inner "NeonGlyphs.txt") -Force
}
$sample = Join-Path $root "samples\example.lrc"
if (Test-Path -LiteralPath $sample) {
    Copy-Item -LiteralPath $sample -Destination (Join-Path $inner "lyrics\example.lrc") -Force
}
$readme = Join-Path $root "README.md"
if (Test-Path -LiteralPath $readme) {
    Copy-Item -LiteralPath $readme -Destination (Join-Path $staging "README.md") -Force
}
$usage = Join-Path $root "USAGE.md"
if (Test-Path -LiteralPath $usage) {
    Copy-Item -LiteralPath $usage -Destination (Join-Path $staging "USAGE.md") -Force
}
$settings = Join-Path $root "SETTINGS.md"
if (Test-Path -LiteralPath $settings) {
    Copy-Item -LiteralPath $settings -Destination (Join-Path $staging "SETTINGS.md") -Force
}
$quickstart = Join-Path $root "QUICKSTART.md"
if (Test-Path -LiteralPath $quickstart) {
    Copy-Item -LiteralPath $quickstart -Destination (Join-Path $staging "QUICKSTART.md") -Force
}
$testSheet = Join-Path $root "TEST-SHEET.md"
if (Test-Path -LiteralPath $testSheet) {
    Copy-Item -LiteralPath $testSheet -Destination (Join-Path $staging "TEST-SHEET.md") -Force
}
$reportNote = Join-Path $root "REPORT.md"
if (Test-Path -LiteralPath $reportNote) {
    Copy-Item -LiteralPath $reportNote -Destination (Join-Path $staging "REPORT.md") -Force
}
foreach ($toolName in @("Collect.ps1", "Collect.bat", "Verify.ps1", "Verify.bat", "INSTALL.bat", "UNINSTALL.bat", "Install.ps1", "Uninstall.ps1", "FindGame.ps1", "START-HERE.txt")) {
    $tool = Join-Path $root $toolName
    if (Test-Path -LiteralPath $tool) {
        Copy-Item -LiteralPath $tool -Destination (Join-Path $staging $toolName) -Force
    }
}
$audit = Join-Path $root "docs\audit-1to1.md"
if (Test-Path -LiteralPath $audit) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $audit -Destination (Join-Path $staging "docs\audit-1to1.md") -Force
}
$routes = Join-Path $root "docs\source-routes.md"
if (Test-Path -LiteralPath $routes) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $routes -Destination (Join-Path $staging "docs\source-routes.md") -Force
}
$parity = Join-Path $root "docs\look-parity.md"
if (Test-Path -LiteralPath $parity) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $parity -Destination (Join-Path $staging "docs\look-parity.md") -Force
}
$placementDoc = Join-Path $root "docs\placement-parity.md"
if (Test-Path -LiteralPath $placementDoc) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $placementDoc -Destination (Join-Path $staging "docs\placement-parity.md") -Force
}
$lookupDoc = Join-Path $root "docs\lyrics-lookup.md"
if (Test-Path -LiteralPath $lookupDoc) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $lookupDoc -Destination (Join-Path $staging "docs\lyrics-lookup.md") -Force
}
$hooksDoc = Join-Path $root "docs\hooks.md"
if (Test-Path -LiteralPath $hooksDoc) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $hooksDoc -Destination (Join-Path $staging "docs\hooks.md") -Force
}
$safetyDoc = Join-Path $root "docs\safety.md"
if (Test-Path -LiteralPath $safetyDoc) {
    New-Item -ItemType Directory -Force -Path (Join-Path $staging "docs") | Out-Null
    Copy-Item -LiteralPath $safetyDoc -Destination (Join-Path $staging "docs\safety.md") -Force
}
$shaderProject = Join-Path $root "unity-shader"
if (Test-Path -LiteralPath $shaderProject) {
    Copy-Item -LiteralPath $shaderProject -Destination (Join-Path $staging "unity-shader") -Recurse -Force
}

$outDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$zip = Join-Path $outDir ("LiftoffLyrics-" + $version + ".zip")
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($staging, $zip)
Remove-Item -LiteralPath $staging -Recurse -Force

$size = [math]::Round((Get-Item -LiteralPath $zip).Length / 1KB, 1)
Write-Host "OK  $zip  ($size KB)" -ForegroundColor Green
Write-Host "Send this zip to the game PC. Unzip it into any folder and double-click INSTALL.bat."
exit 0
