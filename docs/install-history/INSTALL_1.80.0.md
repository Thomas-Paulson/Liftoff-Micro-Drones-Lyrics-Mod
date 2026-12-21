# Liftoff Lyrics 1.80.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.78.0. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control`
and BepInEx config.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.80.0.zip` into a folder.
3. Double-click `INSTALL.bat` in the unzipped folder. It copies the six plugin files to
   `<game folder>\BepInEx\plugins\LiftoffLyrics\` and keeps your songs, lyrics,
   offsets, logs, control files and config.
4. Before copying, the installer copies the existing plugin folder to
   `<game folder>\BepInEx\LiftoffLyrics-backup-<date>\plugin`. If that name exists, it
   adds `-2`, `-3` and so on. The end report shows the exact backup folder path.
5. Check that these six files are in `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`,
   `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`.
6. Run `Verify.bat` from the unzipped package folder. It must show PASS for all six
   plugin files, no old root files, and matching package, DLL and control app versions.
7. Start the game. Start `LiftoffLyricsControl.exe` for the desktop control app.
   The control app can show `Game not running` when the game is closed.

## What changed in 1.80.0

- Offline checks now prove that one song gets the same clean artist, song title, key,
  lyric file and per-song offset from every music source: YouTube in Chrome, YouTube
  Music, Spotify and local files. The clean key is `artist|song`, for example
  `rick astley|never gonna give you up`.
- The tests use realistic titles: `Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster)`,
  `Never Gonna Give You Up - Rick Astley | Spotify`,
  `Never Gonna Give You Up - Rick Astley` (YouTube Music) and
  `Rick Astley - Never Gonna Give You Up.mp3` (local file).
- Fix: the song key used for lyric lookup and `LyricOffsets.txt` now comes from the same
  clean artist and title pair. Before this, the raw YouTube media title could put the
  artist in the key twice, and the Spotify title could keep `spotify` in the artist.
  The same song from Chrome and from a local file could miss its lyric file or its offset.
- Fix: `TitleClean.ArtistAndTitle` now handles song-first titles from Spotify and
  YouTube Music, even when the player gives no artist. `TitleClean.RemoveEmoji` keeps
  `|` as a separator, so the trailing `| Spotify` is removed.
- The conductor now stores the clean artist and title and uses the source label. The
  saved offset is loaded once and applied once, including after several polls and when
  the same song switches from Chrome to Spotify.
- New stability checks: two open players keep one source across 12, 10 and 8 polls and
  do not flip back and forth.
- Includes `docs/CONTROLS.md`, the full key and control app reference.
- Earlier features still work: installer backup and protected paths, F10 rule lines and
  `logs\report.txt`, `Game not running` when the game is closed, and the source labels
  `YouTube (Chrome)`, `YouTube Music`, `Spotify` and `Local file`.

## Checks

- Offline tests: `3440 checks, 0 failed.` New `MusicSourceCheck` adds 23 checks for the
  four sources, clean keys, lookup URL, cache name, lyric file match, offset save and
  read, offset applied once, source switch and two-player stability.
- Control app self-check: `22 checks, 0 failed.`
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The in-game media session, window titles, local
  playback and control app still need your run on Windows.

## Quick try on Windows

1. Keep your current install with your real songs, lyrics, offsets, logs, control files
   and config. Unzip `LiftoffLyrics-1.80.0.zip` into a new folder.
2. Double-click `INSTALL.bat`. It must finish with PASS lines for `Files copied`,
   `Backup folder` and `Kept folders`.
3. Run `Verify.bat` from the unzipped package folder. It must show PASS for all six
   plugin files, `Old root files: none`, and matching package, DLL and control app
   versions. It must exit with code 0.
4. Play `Rick Astley - Never Gonna Give You Up` in Chrome YouTube with a title that has
   `(Official Video)` and `(4K Remaster)`. The lyrics must show and match the song. Press
   `Numpad 8` once to save a `+0.1 s` offset. Quit and restart the game; the offset must
   still be there.
5. Play the same song in Spotify, then from a local file named
   `Rick Astley - Never Gonna Give You Up.mp3`, then in YouTube Music. The same lyric
   file and the same `+0.1 s` offset must load for the same song. The words must not
   jump by another `0.1 s` on a new poll or when you switch players.
6. Open `LyricOffsets.txt`. The song must have one line for
   `rick astley|never gonna give you up`, not separate lines for Chrome, Spotify or the
   local file.
7. Open Chrome YouTube and Spotify together. Play a song in one player, then play a
   different song in the other, and pause and resume one player. Watch for 10 seconds.
   The lyrics and the control app source label must stay on one player and must not swap
   back and forth.
8. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `22 checks, 0 failed.` and exit with code 0.
9. If anything fails, send the `FAIL` line from `INSTALL.bat` or `Verify.bat`, the end
   report lines, `verify.txt`, the song title and source, and `logs\report.txt`.
