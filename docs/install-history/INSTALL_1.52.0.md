# Liftoff Lyrics 1.52.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.52.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Press `F10`. Check the panel in front of you shows 9 lines with PASS or FAIL and the total at the bottom, for example `9 of 9 passed`.
2. Press `Numpad Enter` on the self-test screen. Check the screen shows the saved file name and `BepInEx\plugins\LiftoffLyrics\logs\selftest-<time>.txt` exists.
3. Press `F10` again. Check the panel and its words clear and the song still plays.
4. Play a song, then press `F10` during it. Check the self-test does not change the lyric timing or the words on the walls. Close it with `Esc` and check the words carry on.
5. Fly close to a wall and look level at the floor. Check the F10 result still says no floor word at level and PASS.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt` and `logs\report-<song>-<time>.txt`.
