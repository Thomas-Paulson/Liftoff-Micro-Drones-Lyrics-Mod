# Liftoff Lyrics 1.63.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.63.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version is

1.63.0 makes the arrival of words and lines calm, and proves it over a whole song.

- Each word fades in over 0.12 s. The fade starts when the word is sung. Words inside a
  line appear in place, in order, and never pop on.
- No more than one new line starts every 0.6 s. If the song cues lines faster, they wait
  in order in the queue. No line is dropped.
- A full 4 minute song at 90 fps with a dense sheet (350 lines cued every 0.5 s) waits in
  order and starts every line. Longest queue wait: 34.900 s. Frames with more than one
  line fading in: 0. Worst frame: 0.0949 ms (budget 0.5 ms).
- The F10 self-test file (`logs\selftest-<time>.txt`) now lists the smoothness numbers:
  spot changes, overlap frames, dropped lines, worst frame and longest queue wait.
- `docs/SMOOTH-SPAWN.md` explains the spot rules, the reject list, the fade times and the
  queue limit in plain words.

The offline suite prints `3023 checks, 0 failed.` and the DLL in the zip is byte equal
to the built DLL.

## Quick try

Play a song with timed lyrics. Watch the words: each fades in over a short 0.12 s at its
own cue. Watch two lines that are cued close together: the second waits in order and
starts no sooner than 0.6 s after the first, at the same text size. Press `F10` to open
the self-test, then `Numpad Enter` to write `logs\selftest-<time>.txt`; the file now ends
with the smoothness numbers.

Follow `TEST-SHEET.md` in order. It takes about 10 minutes. If a line fails, send
`logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
