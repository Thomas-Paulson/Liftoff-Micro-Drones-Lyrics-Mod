@echo off
pushd "%~dp0.."
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package.ps1" %*
set "RC=%ERRORLEVEL%"
popd
pause
exit /b %RC%
