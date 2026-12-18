# Liftoff Lyrics 1.122.0 - usage

This page points to the current guides. The old version history is in [CHANGELOG.md](CHANGELOG.md).

## Start

1. Install BepInEx 5.4 in the Liftoff Micro Drones game folder.
2. Unzip `LiftoffLyrics-1.122.0.zip` into one folder and double-click `INSTALL.bat`.
3. Start the game and play a song. The words show with no key press.

For local songs, put `.ogg`, `.wav` or `.mp3` files in
`BepInEx\plugins\LiftoffLyrics\Music`, and matching `.lrc`, `.srt`, `.vtt` or `.txt` files
in `BepInEx\plugins\LiftoffLyrics\lyrics` or beside the song. Press `F8` to pick a song.

## Keys and settings

- Every key, including `F3` align, `F2` control window, `Numpad 9` reset, `Numpad 0`
  settings menu and `Numpad +`, is in [docs/CONTROLS.md](docs/CONTROLS.md).
- Every setting and default is in [SETTINGS.md](SETTINGS.md). The config file is
  `BepInEx\config\com.freebuff.liftofflyrics.cfg`.
- The word style is LED by default. `F6` / `Numpad 4` steps through Neon, Channel, LED,
  Block and Metal; Shift with either changes the line colour. Your own `.ttf` font goes in
  the `Fonts` folder beside the plugin, or set `Outline font file`.
- Offsets are saved per audio recording as `artist|title|length` in `LyricOffsets.txt`.
  Old song-only lines still work as a fallback. `F3` aligns line one; `Numpad 9` clears
  the live and saved offset for this recording.
- The companion app is `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`. It works
  with the game closed and shows one quiet hint when audio and lyric lengths differ by
  more than 3 s.

## Problems

See [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md). For a report, press `Numpad 5`
for the corner panel, `Numpad .` for the proof and `F7` for the report, then run
`Collect.bat` to make `send-me.zip`.
