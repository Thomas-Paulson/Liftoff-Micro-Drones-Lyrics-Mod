# Liftoff Lyrics 1.56.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.56.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## Five things to try in game

1. Play a line with Neon style. Check each letter is a round tube with round joints and the same tube size across the word. Check the tube has a glass look that picks up the sky and room light, with a bright gas core inside.
2. Look at the sign from the front and from the side. Check the thin dark backing plate sits behind the letters with small standoffs to the wall, at the wall angle. On a curved wall the plate bends with the letters.
3. Check the wall shows a soft shadow from the plate and letters, and a faint glow spill around the sign. Move closer to a sign; the soft glow grows a little.
4. Open `BepInEx\config\LiftoffLyrics.cfg`, section `4 - Look`. Try `Neon tube thickness` (default 0.032), `Neon glow strength` (default 1.0), `Neon backing plate`, `Neon shadow and wall spill`, and `Neon look quality` (Low / Normal / High; each description states its cost: 0.15 / 0.25 / 0.30 ms per word).
5. Press `F6` and cycle through Channel, LED, Block and Off and back to Neon. Check the old styles still look and work as before. Press `F9` during a busy line and check the `Stage budget` line says `PASS` (0.5 ms average, 1.0 ms worst). Press `F7` and check the `Neon look` line in the report.

If a line is missing or wrong, send the newest `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt` and `logs\stage-costs.txt`.
