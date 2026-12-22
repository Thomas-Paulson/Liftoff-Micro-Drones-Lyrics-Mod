# Liftoff Lyrics 1.161.15 - Tuesday check

Short check for Tuesday, after Windows is back.

## Install

- Use `LiftoffLyrics-1.161.15.zip`.
- Unzip it into a new empty folder.
- Double-click `INSTALL.bat` in that folder.
- It copies the plugin to
  `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
- Your songs go in `Music`, and your lyric files go in `lyrics`,
  inside that folder.
- Start Liftoff Micro Drones normally. Do not start the mod by itself.
- Open the companion app:
  `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`.

## Ten checks

1. Start a song. For a local song, press `Numpad -` or pick it with `F8`.
   The song plays and does not stop on its own.

2. Play a song with an `.lrc` file. The words appear in the world with no
   key press and follow the song.

3. Play a song with an `.emph.json` file. The marked words show their
   effect, and no word moves.

4. Press `F6` a few times. The look steps through Neon, Channel, LED,
   Block, Metal and Off. `Shift+F6` changes the line colour.

5. Press `Numpad /`. The preset steps Small, Medium, Large. Press
   `Numpad 0` to open settings. `Numpad 8` goes next, `Numpad 7` goes
   back, and `Numpad +` changes a value.

6. Keep the game open and run `LiftoffLyricsControl.exe`. It connects
   and shows the current song and look.

7. In the app, check that `AI emphasis (uses Groq)` starts off. Leave it
   off. Only turn it on and press `Make AI marks` if you want AI marks.

8. Press `Numpad 8` once. The words move 0.1 s later. Press `Numpad 7`
   once. They move 0.1 s earlier. Press `F3` at the first sung line to
   fix a long intro. Press `Numpad 9` to reset. Replay the song to check
   a saved offset comes back.

9. Play one full long song. Watch for stutter while words appear, change
   lines or reach the end.

10. If something is wrong, send `BepInEx\LogOutput.log`,
    `BepInEx\plugins\LiftoffLyrics\logs\LiftoffLyrics.log`, and
    `logs\report.txt` after pressing `F10`. Or run `Collect.bat` in the
    unzipped folder to make `send-me.zip`. Add the song title and what
    you saw. Never send `%APPDATA%\LiftoffLyrics\groq.key`.

## Rooftop floor, Painted at distance and AI emphasis

- `Rooftop` on a real floor: open `LiftoffLyricsControl.exe`, go to the `Look` tab and
  pick `Rooftop` in the `Sign style (default Neon):` list. Start a song on a map with
  a flat open floor. Look down a little at an empty floor spot near you. The sign
  stands upright on the floor, with its posts and feet flat on the floor. On a wall
  or in the air it never appears. If there is no floor spot near you, that cue is
  skipped and the log says `Rooftop skipped: no valid floor spot near the player`.
  Pick `Neon` to go back.
- Painted at distance: in the same `Sign style` list pick `Painted`. Start a song with
  a long line. Look at a word close: you see weathered blue paint, a raised painted
  rim and an off-white plastic face. Move or fly back until the words are far away
  (about 30 to 50 m). Check that the blue paint looks even on every letter, with no
  stretched or smeared texture on narrow (`I`, `l`) or wide (`W`, `M`) letters.
- AI emphasis toggle: the `AI emphasis (uses Groq) (default off)` tick box is on the
  `Look` tab, below `Most recent word colour` and left of `Make AI marks`. It starts
  off. Leave it off for normal play. Only tick it and press `Make AI marks` when you
  want AI marks. A missing key or failed call shows one short plain line under the
  buttons and rule-based emphasis keeps working.
