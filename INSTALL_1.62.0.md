# Liftoff Lyrics 1.62.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.62.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.62.0 makes the moment a new line takes over from the old one smooth.

- A new line never appears on top of the line that is fading out. The fading line's
  rectangle is a blocked area for the new line's spot pick.
- If no clean spot exists, the old line fades out faster, over 0.35 s, so the new line can
  take its place. The new line is never dropped and never shrinks.
- The line anchor stays smooth when you turn fast. The spot is chosen once, and the line
  stays put while you turn. Only the next line uses your new view.
- Wrap parts of the same line share one smooth fade-in. The second part never pops in later
  than 0.05 s after the first.
- Measured on the final run: the 30 s soak at 90 fps has 600 line spawns, 600 placed, 0 spot
  changes, 0 overlap frames and 0 dropped lines. Worst soak frame: 0.0066 ms. The blocked
  spot is rejected as `over fading line`; the old line fades over 0.35 s; the wrap fade skew
  is 0.000 s.

The offline suite prints `3013 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch the change from one line to the next: the new line
does not land on the old fading line. If the old line is in the way, it fades faster over
0.35 s and the new line appears in a clean spot at the same text size. Turn your head fast:
the line already up stays where it is and only the next line uses your new view. On a long
line, both wrap parts fade in together.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
