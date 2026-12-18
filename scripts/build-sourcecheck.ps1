# Builds the proof console tool SourceCheck.exe and copies it to dist\.
# The tool reads the Windows media session through typed WinRT (.NET Framework 4.7.2) and
# shares the plugin's Core files unchanged.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "tools\SourceCheck\SourceCheck.csproj"
$out = Join-Path $root "tools\SourceCheck\bin\Release\net472\SourceCheck.exe"
$dist = Join-Path $root "dist"

& dotnet build $project -c Release --nologo -v:minimal
if ($LASTEXITCODE -ne 0) {
    Write-Host "SourceCheck build failed. Install the .NET 8 SDK (or Visual Studio 2022) and run this again." -ForegroundColor Red
    exit 1
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
Copy-Item -LiteralPath $out -Destination (Join-Path $dist "SourceCheck.exe") -Force
Write-Host ("OK  " + (Join-Path $dist "SourceCheck.exe")) -ForegroundColor Green
Write-Host "Put it in the game root, double-click it, play a song, and send sourcecheck.txt."
exit 0
