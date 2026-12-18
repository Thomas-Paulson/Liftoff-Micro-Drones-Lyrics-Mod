@echo off
setlocal
cd /d "%~dp0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS%" set "PS=powershell"
if "%~1"=="" (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Uninstall.ps1"
) else (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Uninstall.ps1" -GameDir "%~1"
)
if errorlevel 1 (
    echo.
    echo Uninstall failed or PowerShell was blocked. Read the FAIL line above.
    echo If PowerShell was blocked, right-click Uninstall.ps1 and choose Run with PowerShell, or drag the game folder onto UNINSTALL.bat.
    pause
    exit /b 1
)
echo.
pause
