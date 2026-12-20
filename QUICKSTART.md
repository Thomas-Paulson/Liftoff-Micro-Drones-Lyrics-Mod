# Liftoff Lyrics 1.156.17 - quick start

1. Install BepInEx 5.4 in the Liftoff Micro Drones game folder.
2. Unzip the whole `LiftoffLyrics-1.156.17.zip` into one folder and double-click `INSTALL.bat`.
   If it cannot find the game, drag the game folder onto `INSTALL.bat`. It keeps your
   `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and `control` files.
3. Start Liftoff and play a song. The mod follows YouTube (Chrome), YouTube Music, Spotify
   and other players that report to Windows. If a song has no lyric file, the online lookup
   fetches timed lyrics into `BepInEx\plugins\LiftoffLyrics\lyrics`.
4. To use your own audio, put `.ogg`, `.wav` or `.mp3` files in
   `BepInEx\plugins\LiftoffLyrics\Music`, and matching `.lrc`, `.srt`, `.vtt` or `.txt`
   files in `BepInEx\plugins\LiftoffLyrics\lyrics` (or beside the song). Press `F8` to pick
   a local song. A fresh install gets one sample lyric, `example.lrc`, only when your
   `Music` and `lyrics` folders are empty.

The words show with no key press. Press `Numpad 1` to turn level words on or off. The
word style is LED by default; press `F6` to step through Neon, Channel, LED, Block,
Metal and Off. Put your own `.ttf` font in `Fonts` beside the plugin to change the letters.

## Common keys

- `F3` - align the first sung line to now for a song with a long or video intro. With
  `Remember timing per song` on, it saves the offset for this audio length; with it off,
  it applies live only and is not saved. `Numpad 9` or `Reset to 0.0 s` undoes it.
- `Numpad 7` / `Numpad 8` - move the words 0.1 s earlier / later.
- `Numpad 9` - forget the timing for this recording: clears the live and saved offset and
  the old song-only fallback.
- `F2` - open or close the in-game control window.
- `Numpad 0` - open the settings menu.
- `F1` - tap sync. `Ctrl+F1` forgets the tap shift for this song.
- `F6` / `Numpad 4` - step through Neon, Channel, LED, Block, Metal and Off. Shift with
  either key changes the line colour.
- `F8` - song picker. `F7` or `Numpad Enter` - write the report files.
- `Numpad 6` - next lyric set or file. Hold it for 0.7 s, or press it twice within 0.8 s,
  to fetch fresh lyrics online.
- `Numpad -` - play or pause a local song; with no local song, start the words at 0:00.
- `Numpad +` - this song starts now: move the whole song so line one starts now.

Every key, the control app buttons and all install steps are in
[docs/CONTROLS.md](docs/CONTROLS.md). Every setting and default is in
[SETTINGS.md](SETTINGS.md). Fixes for common problems are in
[docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md).

## Folders and config

To use your own folders, open `BepInEx\config\com.freebuff.liftofflyrics.cfg` and set
`Song folder` or `Lyrics folder` in section `7 - Lyrics`. Both take a folder name under
the plugin folder or a full path. Set both to the same folder to keep songs and lyrics
together. Restart the game after a change. Installer upgrades keep your existing folders.

## Desktop control app and uninstall

Double-click `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe` to open the desktop
control app. It works with the game closed. If the app shows `Length differs; align if
line one is off.` under the timing status, press `F3` once at the first sung line if the
words start early.

To remove the mod, double-click `UNINSTALL.bat` in the unzipped release folder. If you
copied the `BepInEx` folder by hand instead, delete `BepInEx\plugins\LiftoffLyrics`
yourself and keep your `Music`, `lyrics` and `LyricOffsets.txt` if you want them.

## If something looks wrong

Press `Numpad 5` for the in-game corner panel and read the problem line. Press `Numpad .`
for the proof and `F7` for the report, then double-click `Collect.bat` in the release
folder to make `send-me.zip`. Send that zip with the song title and what you saw.
