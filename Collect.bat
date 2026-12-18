@echo off
setlocal
cd /d "%~dp0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS%" set "PS=powershell"
if "%~1"=="" (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Collect.ps1"
) else (
    "%PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Collect.ps1" -GameRoot "%~1"
)
if errorlevel 1 echo PowerShell was blocked. Right-click Collect.ps1 and choose Run with PowerShell, or drag the game folder onto Collect.bat.
pause
