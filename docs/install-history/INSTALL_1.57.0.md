# Liftoff Lyrics 1.57.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.57.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Change song in the middle of a line. Check the old line, its words and any ghost line vanish at once, then the new song starts at its right place with no old word left on the wall.
2. Change map or restart the level while a line plays. Check old placed words are gone, and the new map loads only its own per-song per-map prediction cache. No word from the old map appears.
3. Pause during a line, then resume. Check no word is left half written. Seek forward or back and check all old words clear, then the line due at the new time appears.
4. Let a long session run for a while, changing songs and maps and opening and closing the song picker (`F8`). Check the session stays steady and the frame budget stays green on `F9`.
5. Press `F7` and check the report, then exit the game. Check `logs\` gets the shutdown report and the prediction cache is saved. Check no error is logged twice. A bad `.lrc`, font or cache file logs one clear line and the mod keeps running.

The 1.57 session checks print the caps and counts in the test log (`testout\long-session.txt`): at most 1024 meshes, 512 materials, 32 textures, 20000 prediction cells and 256 queued words. A fake 2 hour run at 90 fps with a song change, a map change, two seeks and a picker open and close stays under every cap, and shutdown leaves zero counts.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt` and the BepInEx log.
