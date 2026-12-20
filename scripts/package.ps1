# Makes the release zip from the built plugin and the exact file list in RELEASE-FILES.txt.
# Run build.bat and build-sourcecheck.bat first.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Fail([string]$text) {
    Write-Host $text -ForegroundColor Red
    exit 1
}

function Get-NormalizedVersionText([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return "" }
    $parts = @($text.Trim().Split('.'))
    while ($parts.Count -gt 3 -and $parts[$parts.Count - 1] -eq "0") {
        $parts = @($parts[0..($parts.Count - 2)])
    }
    return ($parts -join ".")
}

function Get-BuiltVersion([string]$path) {
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path)
        if (-not [string]::IsNullOrWhiteSpace($info.FileVersion)) { return $info.FileVersion }
        if (-not [string]::IsNullOrWhiteSpace($info.ProductVersion)) { return $info.ProductVersion }
    }
    catch {
    }
    return ""
}

function Assert-BuiltVersion([string]$label, [string]$path, [string]$expected, [string]$rebuild) {
    $actual = Get-BuiltVersion $path
    if ((Get-NormalizedVersionText $actual) -ne (Get-NormalizedVersionText $expected)) {
        Fail ($label + " reports version " + $actual + ", expected " + $expected + ". Rebuild it first:  " + $rebuild)
    }
}

$manifestPath = Join-Path $root "RELEASE-FILES.txt"
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    Fail "RELEASE-FILES.txt not found in the project root."
}
$manifest = @(Get-Content -LiteralPath $manifestPath |
    ForEach-Object { $_.Trim() } |
    Where-Object { $_.Length -gt 0 })

# Version from the plugin csproj.
$version = "1.0.0"
$csproj  = Join-Path $root "src\LiftoffLyrics\LiftoffLyrics.csproj"
if (Test-Path -LiteralPath $csproj) {
    $text = Get-Content -LiteralPath $csproj -Raw
    $m = [regex]::Match($text, "<Version>\s*([^<\s]+)\s*</Version>")
    if ($m.Success) { $version = $m.Groups[1].Value }
}

# Built files that live outside the manifest names.
$dll = Join-Path $root "src\LiftoffLyrics\bin\Release\netstandard2.1\LiftoffLyrics.dll"
if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) {
    Fail "src\LiftoffLyrics\bin\Release\netstandard2.1\LiftoffLyrics.dll not found. Build it first:  scripts\build.bat"
}
$control = Join-Path $root "app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe"
if (-not (Test-Path -LiteralPath $control -PathType Leaf)) {
    Fail "app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe not found. Build it first:  scripts\build.bat"
}
$sourceCheck = Join-Path $root "tools\SourceCheck\bin\Release\net472\SourceCheck.exe"
if (-not (Test-Path -LiteralPath $sourceCheck -PathType Leaf)) {
    Fail "tools\SourceCheck\bin\Release\net472\SourceCheck.exe not found. Build it first:  scripts\build-sourcecheck.bat"
}

# A stale build from an older version would put mixed versions in the zip.
Assert-BuiltVersion "LiftoffLyrics.dll" $dll $version "scripts\build.bat"
Assert-BuiltVersion "LiftoffLyricsControl.exe" $control $version "scripts\build.bat"
Assert-BuiltVersion "SourceCheck.exe" $sourceCheck $version "scripts\build-sourcecheck.bat"

$plugin = "BepInEx/plugins/LiftoffLyrics"
$sources = @{
    "$plugin/LiftoffLyrics.dll"        = $dll
    "$plugin/LiftoffLyricsControl.exe" = $control
    "$plugin/MediaWatcher.ps1"         = (Join-Path $root "src\LiftoffLyrics\MediaWatcher.ps1")
    "$plugin/ArchivoBlack-Regular.ttf" = (Join-Path $root "tools\fonts\ArchivoBlack-Regular.ttf")
    "$plugin/NeonGlyphs.txt"           = (Join-Path $root "src\LiftoffLyrics\NeonGlyphs.txt")
    "$plugin/SourceCheck.exe"          = $sourceCheck
    "$plugin/lyrics/example.lrc"       = (Join-Path $root "samples\example.lrc")
    "SourceCheck.exe"                  = $sourceCheck
}

$staging = Join-Path ([System.IO.Path]::GetTempPath()) ("LiftoffLyrics_" + [guid]::NewGuid().ToString("N"))
try {
    foreach ($entry in $manifest) {
        $key = $entry.Replace('\', '/')
        $rel = $key.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
        $source = $null
        if ($sources.ContainsKey($key)) {
            $source = $sources[$key]
        } else {
            $source = Join-Path $root $rel
        }
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
            Fail ("release file missing: " + $entry + "  (looked in " + $source + ")")
        }
        $dest = Join-Path $staging $rel
        $parent = Split-Path -Parent $dest
        if (-not (Test-Path -LiteralPath $parent)) {
            New-Item -ItemType Directory -Force -Path $parent | Out-Null
        }
        Copy-Item -LiteralPath $source -Destination $dest -Force
    }

    $staged = @(Get-ChildItem -LiteralPath $staging -Recurse -File |
        ForEach-Object { $_.FullName.Substring($staging.Length + 1).Replace('\', '/') } |
        Sort-Object)
    $wanted = @($manifest | ForEach-Object { $_.Replace('\', '/') } | Sort-Object)
    if (($staged -join "`n") -ne ($wanted -join "`n")) {
        Fail ("staged files do not match RELEASE-FILES.txt.`nStaged: " + ($staged -join ", ") + "`nWanted: " + ($wanted -join ", "))
    }

    $outDir = Join-Path $root "dist"
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    $zip = Join-Path $outDir ("LiftoffLyrics-" + $version + ".zip")
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($staging, $zip)
} finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force
    }
}

$size = [math]::Round((Get-Item -LiteralPath $zip).Length / 1KB, 1)
Write-Host "OK  $zip  ($size KB, $($staged.Count) entries)" -ForegroundColor Green
Write-Host "Send this zip to the game PC. Unzip it into any folder and double-click INSTALL.bat."
exit 0
