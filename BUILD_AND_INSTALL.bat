@echo off
rem Builds the plugin against the game DLLs, copies it into BepInEx, then checks every file.
rem Optional: BUILD_AND_INSTALL.bat -GameDir "X:\path\to\Liftoff Micro Drones"
pushd "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\build.ps1" %*
if errorlevel 1 goto failed
powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\install.ps1" %*
if errorlevel 1 goto failed
echo.
echo All done. Checking every file:
call "scripts\check.bat" %*
goto end
:failed
echo.
echo Something failed. Read the one line above, fix that file, then run this again.
pause
:end
