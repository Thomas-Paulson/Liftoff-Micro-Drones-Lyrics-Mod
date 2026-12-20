# Liftoff Lyrics 1.53.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.53.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Press `F10`. Check the panel shows 9 lines with PASS or FAIL, the total at the bottom (`9 of 9 passed`), and each line plus the `Limits:` line shows `limits 1-15 m, area 4 m, fade 0.25 s`.
2. Press `F7` during a song. Check the report has `PASS  Placement limits` and `PASS  Word fade` lines.
3. Place a line on a wall, then turn until the wall is behind you and turn back. Check the words do not pop out or pop back in, and every letter stays in the same spot.
4. Watch a new word arrive and leave. Check it fades in over about 0.25 s, stays solid while its window is open, then fades out when the window ends or the line is over.
5. On a narrow wall, check a wrapped line reads left to right, then starts at the left on the row below, never above or to the right. Check a wall 20 m away gets no word and every placed word is between 1 m and 15 m from you.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt` and `logs\report-<song>-<time>.txt`.
