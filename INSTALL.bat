@echo off
setlocal
cd /d "%~dp0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS%" set "PS=powershell"
if "%~1"=="" (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
) else (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" -GameDir "%~1"
)
if errorlevel 1 (
    echo.
    echo Install failed or PowerShell was blocked. Read the FAIL line above.
    echo If PowerShell was blocked, right-click Install.ps1 and choose Run with PowerShell.
    pause
    exit /b 1
)
echo Then double-click Verify.bat to check every file passed.
echo.
pause
