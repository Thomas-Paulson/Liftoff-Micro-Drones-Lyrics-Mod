# Liftoff Lyrics 1.64.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.64.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.64.0 fixes the long queue wait from 1.63.0 with a catch up rule. The arrival stays
smooth.

- If the oldest waiting line is more than 1.5 s behind its cue, it is dropped. The queue
  moves to the next waiting line and repeats until the oldest waiting line is within
  1.5 s of its cue. Only stale lines are dropped. The line currently due is never
  dropped.
- The limit is a new setting, `Line catch up (s)` in section `3 - Timing`. It goes from
  0.5 to 3.0 s and the default is 1.5 s.
- Each word still fades in over 0.12 s at its own cue. No more than one new line starts
  every 0.6 s, in order.
- The F10 self-test file (`logs\selftest-<time>.txt`) still lists spot changes, overlap
  frames, dropped lines, worst frame and longest queue wait, and now also prints the
  catch up limit.
- A full 4 minute song at 90 fps with a dense sheet (350 lines cued every 0.5 s): 21600
  frames, 294 lines started, 56 stale lines dropped, longest queue wait 1.500 s (must be
  at or under 1.5 s plus one gate), 0 spot changes, 0 overlap frames, 0 frames with more
  than one line fading in, worst frame 0.1076 ms (budget 0.5 ms).
- `docs/SMOOTH-SPAWN.md` explains the catch up rule and the queue limit in plain words.

The offline suite prints `3031 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch the words: each fades in over a short 0.12 s at its
own cue. Watch two lines that are cued close together: the second waits in order and
starts no sooner than 0.6 s after the first. If a line is more than 1.5 s late, it is
dropped so the next line can show in time. Press `F10` to open the self-test, then
`Numpad Enter` to write `logs\selftest-<time>.txt`; the file lists the smoothness
numbers and the catch up limit.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
