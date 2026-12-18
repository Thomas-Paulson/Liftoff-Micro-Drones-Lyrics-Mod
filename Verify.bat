@echo off
setlocal
cd /d "%~dp0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS%" set "PS=powershell"
if "%~1"=="" (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Verify.ps1"
) else (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Verify.ps1" -GameRoot "%~1"
)
if errorlevel 1 (
    echo.
    echo Verify failed or PowerShell was blocked. Read verify.txt and the lines above.
    echo If PowerShell was blocked, right-click Verify.ps1 and choose Run with PowerShell, or drag the game folder onto Verify.bat.
    pause
    exit /b 1
)
echo.
pause
