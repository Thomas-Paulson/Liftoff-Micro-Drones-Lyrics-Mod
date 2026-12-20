# Liftoff Lyrics 1.156.42 - Tuesday check

Short check for Tuesday, after Windows is back.

## Install

- Use `LiftoffLyrics-1.156.42.zip`.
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
