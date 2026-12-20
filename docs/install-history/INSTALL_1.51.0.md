# Liftoff Lyrics 1.51.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.51.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Fly one song on one map for a minute. Press `F9` and check the box shows the word score and the model cell, direction, confidence and why.
2. Play the same song and map again, with the same turns. Check `F9` shows a predicted spot when confidence is high; fly straight and check it says normal placement.
3. Open `BepInEx\plugins\LiftoffLyrics\prediction` and check one `.pred` file exists for that song and map.
4. Set `Ghost line = true` in `BepInEx\config\com.freebuff.liftofflyrics.cfg`, then restart. Check a faint outline shows before the real line and vanishes when the real line appears. Set it back to `false`.
5. Press `F8` for the song picker, then `F7` and open the newest report. Check the report has a Prediction section with cell, direction, confidence and why.

If a line is missing or wrong, send the newest report file in `BepInEx\plugins\LiftoffLyrics\logs\`.
