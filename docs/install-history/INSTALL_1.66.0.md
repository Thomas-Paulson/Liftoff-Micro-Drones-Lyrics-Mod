# Liftoff Lyrics 1.66.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.66.0.zip` into a folder.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`.
   Copy only the zip files. Keep your existing `Music` and `lyrics` folders.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

`INSTALL.bat` keeps existing songs and lyric files. It checks the `Music` and `lyrics`
folders, never writes over them, adds the sample lyric only to an empty setup, and prints
how many files it kept.

## What this version adds

1.66.0 keeps your songs on a newer install and adds folder options.

- A newer install does not overwrite existing songs or lyric files. The zip has no
  `Music` or `lyrics` files. The installer checks both folders and leaves them alone.
- New setting `Song folder` in section `7 - Lyrics`, default `Music`. `Song folder` and
  `Lyrics folder` both take a folder name under the plugin folder or a full path, such as
  `D:\LiftoffLyrics\songs`.
- To keep songs and lyrics in one folder, set `Song folder` and `Lyrics folder` to the
  same folder. Lyrics beside the song files are found in either layout. The lookup cache
  follows the lyrics folder unless `Cache folder` is set to its own folder.
- An empty or bad folder value falls back to the default with one note in the log.
- The offline suite prints `3066 checks, 0 failed.` and the DLL in the zip is byte equal
  to the built DLL.

## Quick try

Play a song with timed lyrics. Watch the words: each fades in smoothly and no line jumps
when frames drop. To use your own folders, open
`BepInEx\config\com.freebuff.liftofflyrics.cfg`, set `Song folder` and `Lyrics folder` in
section `7 - Lyrics`, then restart the game.

Follow `READY_TO_TEST.md` for the short list, or `TEST-SHEET.md` in order. If a line fails,
send `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`, `logs\stage-costs.txt`
and the BepInEx log, with the line number and the song title.
