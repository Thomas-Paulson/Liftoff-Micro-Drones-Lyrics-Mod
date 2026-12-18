# Liftoff Lyrics 1.58.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.58.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.58.0 is a proof-of-quality round. It adds no new features. `docs/QUALITY.md` has
one concrete bar for placement, look, song picker, performance and stability, with
the measured number and proof for each. `TEST-SHEET.md` is now a 10 minute in-game
checklist, one line per check with a pass or fail box and the key to press.

The weakest area was performance. The Neon warm word build was over its stated
costs. Cached split glyph parts, one mesh copy instead of two and a one-pass wall
shadow brought the measured warm word build to Low 0.089 ms, Normal 0.133 ms and
High 0.123 ms (stated 0.15 / 0.25 / 0.30 ms). Before the fix the same warm 24-word
run measured Low 0.304 ms, Normal 0.405 ms and High 0.482 ms.

The offline suite prints `2952 checks, 0 failed.` Three runs gave the same total,
and the DLL in the zip is byte equal to the built DLL.

## Quick try

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
