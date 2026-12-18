# Liftoff Lyrics 1.59.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.59.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.59.0 makes the song picker stay smooth with a big library. With 520 songs, one frame
measures open median 0.198 ms, scroll 0.003 ms, typing to search 0.038 ms and select
0.031 ms. Every one stays under the 0.5 ms budget.

Search matches title or artist. The last 10 songs played sit at the top of the list,
newest first, and stay there after a restart. The picker look and keys are unchanged.

The offline suite prints `2973 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Press `F8` to open the song picker. Type part of a title or artist, use `Tab` to sort,
`Enter` to play and `Esc` to close. Pick a few songs, close the game and start it again:
the last 10 picked songs are at the top of the list.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
