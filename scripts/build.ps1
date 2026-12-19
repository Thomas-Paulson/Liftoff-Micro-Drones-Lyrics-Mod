# Builds the Liftoff Lyrics plugin against the game's own DLLs and the companion app.
# Use:  scripts\build.bat        (or: scripts\build.bat -GameDir "X:\path\to\game")

param(
    [string]$GameDir = "T:\SteamLibrary\steamapps\common\Liftoff Micro Drones",
    [switch]$AllowNoTmp
)

$ErrorActionPreference = "Stop"
$root   = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root "src\LiftoffLyrics\LiftoffLyrics.csproj"
$dist   = Join-Path $root "dist"

# One clear red line, then stop. No stack trace.
function Fail([string]$text) {
    Write-Host $text -ForegroundColor Red
    exit 1
}

# 1. Find the game, its managed folder and BepInEx before starting the build.
if (-not (Test-Path -LiteralPath $GameDir)) {
    Fail "Game folder not found: $GameDir  --  pass your path:  build.bat -GameDir ""T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"""
}
$dataDir = Get-ChildItem -LiteralPath $GameDir -Directory -Filter "*_Data" -ErrorAction SilentlyContinue |
           Select-Object -First 1
if (-not $dataDir) {
    Fail "No *_Data folder inside $GameDir  --  that folder must be the game root (the one with Liftoff Micro Drones.exe)"
}
$managed = Join-Path $dataDir.FullName "Managed"

$engineDll = Join-Path $managed "UnityEngine.dll"
if (-not (Test-Path -LiteralPath $engineDll)) {
    Fail "Missing UnityEngine.dll. Expected at: $engineDll  --  fix the game files in Steam (Properties > Installed Files > Verify integrity), then run build.bat again."
}

$tmpDll = Join-Path $managed "Unity.TextMeshPro.dll"
if (-not (Test-Path -LiteralPath $tmpDll)) {
    if (-not $AllowNoTmp) {
        Fail "Missing Unity.TextMeshPro.dll. Expected at: $tmpDll  --  start the game once with BepInEx installed, close it, then run build.bat again. (To build without TextMeshPro, run build.bat -AllowNoTmp)"
    }
}

$bepDll = Join-Path $GameDir "BepInEx\core\BepInEx.dll"
if (-not (Test-Path -LiteralPath $bepDll)) {
    Fail "Missing BepInEx.dll. Expected at: $bepDll  --  install BepInEx 5.4.23.3 into the game folder, then run build.bat again."
}

if (-not (Test-Path -LiteralPath $csproj)) {
    Fail "Project file missing: $csproj"
}

# 2. Find a build tool. Visual Studio users can also just press Build in VS.
$buildExe = $null
$buildArgs = @()
$gameArg = "-p:GameDir=$GameDir"
$tmpArg  = $null
if ($AllowNoTmp) { $tmpArg = "-p:AllowNoTmp=true" }

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnet) {
    $buildExe = $dotnet.Source
    $buildArgs = @("build", $csproj, "-c", "Release", $gameArg)
    if ($tmpArg) { $buildArgs += $tmpArg }
} else {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path -LiteralPath $vswhere) {
        $msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" |
                   Select-Object -First 1
        if ($msbuild) {
            $buildExe = $msbuild
            $buildArgs = @($csproj, "/c:Release", "/p:GameDir=$GameDir")
            if ($AllowNoTmp) { $buildArgs += "/p:AllowNoTmp=true" }
        }
    }
}
if (-not $buildExe) {
    Fail "No dotnet SDK and no MSBuild found  --  install the .NET 8 SDK, or open LiftoffLyrics.sln in Visual Studio and press Build."
}

# 3. Build.
Write-Host "Building with: $buildExe"
& $buildExe @buildArgs
if ($LASTEXITCODE -ne 0) {
    Fail "Build failed  --  read the first error line above. A missing game DLL is named by the build script itself."
}

# 4. Collect the result.
$outDir = Join-Path $root "src\LiftoffLyrics\bin\Release\netstandard2.1"
$dll    = Join-Path $outDir "LiftoffLyrics.dll"
if (-not (Test-Path -LiteralPath $dll)) {
    $releaseRoot = Join-Path $root "src\LiftoffLyrics\bin\Release"
    $found = Get-ChildItem -LiteralPath $releaseRoot -Recurse -Filter "LiftoffLyrics.dll" -ErrorAction SilentlyContinue |
             Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $found) { Fail "Build reported success but LiftoffLyrics.dll is missing from $releaseRoot" }
    $outDir = $found.DirectoryName
    $dll    = $found.FullName
}
New-Item -ItemType Directory -Force -Path $dist | Out-Null
Copy-Item -LiteralPath $dll -Destination (Join-Path $dist "LiftoffLyrics.dll") -Force
$pdb = Join-Path $outDir "LiftoffLyrics.pdb"
if (Test-Path -LiteralPath $pdb) {
    Copy-Item -LiteralPath $pdb -Destination (Join-Path $dist "LiftoffLyrics.pdb") -Force
}
$size = [math]::Round((Get-Item -LiteralPath (Join-Path $dist "LiftoffLyrics.dll")).Length / 1KB, 1)
Write-Host "OK  dist\LiftoffLyrics.dll  ($size KB)" -ForegroundColor Green

# 5. Build the companion app too. package.ps1, install.ps1 and check.ps1 need it.
$appProject = Join-Path $root "app\LiftoffLyricsControl\LiftoffLyricsControl.csproj"
if (-not (Test-Path -LiteralPath $appProject)) {
    Fail "Companion app project missing: $appProject"
}
Write-Host "Building the companion app with: $buildExe"
if ($dotnet) {
    & $buildExe build $appProject -c Release
} else {
    & $buildExe $appProject /p:Configuration=Release /restore
}
if ($LASTEXITCODE -ne 0) {
    Fail "Companion app build failed  --  read the first error line above."
}
$appExe = Join-Path $root "app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe"
if (-not (Test-Path -LiteralPath $appExe)) {
    Fail "Companion app build reported success but LiftoffLyricsControl.exe is missing from $appExe"
}
Write-Host "OK  app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe" -ForegroundColor Green
Write-Host "Next: scripts\build-sourcecheck.bat, scripts\package.bat, then scripts\install.bat and scripts\check.bat"
exit 0
