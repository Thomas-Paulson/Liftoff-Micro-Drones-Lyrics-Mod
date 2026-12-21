# Liftoff Lyrics 1.65.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.65.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.65.0 keeps spawning smooth when the frame rate is not steady, such as on Quest 3 when
the game drops frames for a moment.

- Every frame step is clamped to at most 0.5 s. A step over 0.1 s is a hitch. On a hitch
  frame the line fade and the word fade pause; they do not jump to their end.
- Fade and word timing still use the real time since the cue. The shown fade progress
  moves toward that target by at most 0.05 per frame, both in and out, so a hitch cannot
  pop a line in or cut it out. After the hitch the fade catches up smoothly.
- A placed line stays in its spot, so a hitch never makes the text jump or bunch up.
- Checks at 90, 72 and 60 fps, and with a forced 0.4 s hitch in the middle of a word fade:
  largest fade step 0.0500 per frame (limit 0.05), largest position change 0.000000 m,
  worst frame 0.0110 ms (budget 0.5 ms). After the hitch the line reads fully and fades
  out on time.
- The catch-up rule from 1.64.0 and the five smoothness numbers in the F10 self-test file
  are unchanged. The self-test file also still prints the catch-up limit.

The offline suite prints `3044 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch the words: each fades in smoothly and no line jumps
when frames drop. Press `F10` to open the self-test, then `Numpad Enter` to write
`logs\selftest-<time>.txt`; the file lists the smoothness numbers and the catch-up limit.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
