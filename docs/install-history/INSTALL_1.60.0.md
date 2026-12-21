# Liftoff Lyrics 1.60.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.60.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.60.0 is a reading-comfort round.

- A line stays fully up until the next line is due, then fades out in 1.2 s. A line never
  vanishes in the middle of its own time.
- A long line that cannot fit in the 4 m line area at the current size and distance breaks
  at the best word and places the second part on the next valid spot. Text is never shrunk
  below the size setting to force a fit.
- The current word is a little brighter than the rest of the line. Turn `Bright current
  word` off in section `3 - Timing` to keep the whole line even.
- A skip jumps to the next line cleanly with one hard cut, no old fade and no ghost. Pause
  finishes any half-written word and holds the line.

The offline suite prints `2995 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch one line: it stays up through its own time, then
fades over 1.2 s as the next line appears. On a long line, the second part appears on the
next clear spot at the same text size. Watch the bright word move from word to word, then
turn `Bright current word` off and check the whole line is even. Skip to the next line and
check no old word or ghost stays behind.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
