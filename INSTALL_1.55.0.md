# Liftoff Lyrics 1.55.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.55.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Play a busy line on a Quest 3 or PC. Press `F9`. Check the overlay shows all seven stage lines (`scan surfaces`, `score letters`, `place a word`, `build a mesh`, `paint`, `prediction`, `overlay`) with avg, worst and p99, plus the `Stage budget` line and the `Closed UI` line.
2. Check the `Stage budget` line says `PASS`. If it says `FAIL`, it names the stage that went over 0.5 ms average or 1.0 ms worst.
3. Press `F7` during a song. Check `logs\stage-costs.txt` is written next to `report-*.txt`, and that the report has `== Stage costs ==`, the stage lines, the budget line and `PASS  Closed UI`.
4. Fly far from a wall word (past 10 m). Check the word uses the simpler mesh and changes detail only while it is fading, with no visible pop.
5. Watch a busy line. Press `F8` to open and close the song picker, and `F10` to open and close the self-test. Check the `F9` `Closed UI` line stays `PASS` with zero work calls while both are closed.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt` and `logs\stage-costs.txt`.
