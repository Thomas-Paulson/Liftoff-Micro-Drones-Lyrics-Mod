# Liftoff Lyrics 1.54.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.54.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Press `F10`. Check the panel shows 11 lines with PASS or FAIL, the total at the bottom (`11 of 11 passed`), and each line plus the `Limits:` line shows `limits 1-15 m, area 4 m, fade 0.25 s, gaps 0.25/0.5 m, face 1.5 m/40 deg, curve 10/25 deg`.
2. Press `F7` during a song. Check the report has `PASS  Placement limits`, `PASS  Word fade`, `PASS  Clutter gaps` and `PASS  Curve and face limits` lines.
3. Face a curved wall. Check each letter follows the local curve and the word stays level. Check a surface that bends more than 25 degrees over a word is refused.
4. Face a cluttered wall with props. Check each word keeps 0.25 m clear around it and 0.5 m from other words, no word overlaps another word, and no word overlaps the ghost outline when `Ghost line` is on. Look at a wall closer than 1.5 m straight ahead: no word appears there.
5. Watch a wrapped line on a narrow wall. Check the next word never appears left of or above the start of the previous row.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt` and `logs\report-<song>-<time>.txt`.
