# Liftoff Lyrics 1.61.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.61.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.61.0 makes text spawning smooth.

- One line, one spot. The spot is picked once when the line becomes due. It never moves or
  re-picks while the line is up, so there is no flicker between two spots.
- Smooth in. The line fades in place over 0.25 s with no pop and no snap to a new angle.
  Words of a line appear in place, in order, and never jump.
- No awkward spots. A spot is rejected if any part of the line is behind you, too close to
  your face, cut by a wall edge, or more than 60 degrees off where you look. Among the valid
  spots, the one nearest the centre of your view wins.
- Stable. Once placed, the spot stays valid for the whole line time. If you move so it would
  become invalid, the line stays where it is and fades out. It never teleports.
- Measured on the final run: 0 spot changes per line, largest per-frame position change
  0.000000 m, largest angle change 0.0000 deg, spawn frame 0.0219 ms (budget 0.5 ms).

The offline suite prints `3004 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch a line appear: it fades in place over 0.25 s and stays
in one spot. Turn your head away from a line: it stays where it is and fades out, then does
not jump to a new spot. On a long line, the second part appears on the next clear spot at
the same text size. Check that no line appears behind you, in your face, cut by a wall edge,
or more than 60 degrees off where you look.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
