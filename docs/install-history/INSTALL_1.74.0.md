# Liftoff Lyrics 1.74.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.73.0. Keep your existing `Music`, `lyrics` and `control` folders.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.74.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into the game folder, or double-click `INSTALL.bat`.
   Existing songs, lyric files and settings stay.
4. Check that these six files are in `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`,
   `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`.
5. Start the game. Start `LiftoffLyricsControl.exe` for the desktop control app.

## What changed in 1.74.0

- Media session selection: when Chrome and Spotify (or any two players) both report to
  Windows, the player that is playing beats a paused player. If two players still play,
  the player already used for the current song wins, then the last player used. The mod
  does not swap the song back and forth between two players. `MediaWatcher.ps1` uses the
  same rule.
- Source labels: the watcher and mod report short labels: `YouTube (Chrome)`,
  `YouTube Music`, `Spotify` and `Local file`. The browser site comes only from a matching
  browser window title. If no site is known, the label stays `Chrome`; it does not guess
  YouTube. The real song title comes from Windows or the window title. A source label
  never becomes a song title.
- Status file and control app: `source` carries the short label and `source_detail` is
  short, such as `media session, position live` or `window title, own clock`. The control
  app shows `Source: YouTube (Chrome) (media session, position live)`.
- Local files: a local track reports its real file playback position through the shared
  `LocalPlayback` helper. The rate rule matches 1.67.0: a valid rate is kept, a missing or
  bad rate is 1x, and the position stops at the file length. A leading track number such
  as `01 - ` is not part of the artist.
- No placement, timing offset or control protocol changes. Protocol 1 stays the same.

## Checks

- Offline tests: `3367 checks, 0 failed.` New tests cover multiple sessions, paused vs
  playing, same-song preference, no flip-flop when a player resumes, source labels for
  YouTube in Chrome, YouTube Music, Spotify and local files, no guessed title, local file
  position and rate, and watcher source guards.
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The real Windows media session, browser window
  titles, local audio playback and the control app still need your run.

## Quick try on Windows

1. Normal start: open the control app with the game closed. It must show `Game not running`.
   Then play a song in Spotify, open the game and the control app. The app must show
   `Source: Spotify` and the real song title.
2. YouTube in Chrome: play a YouTube tab in Chrome. The app must show
   `Source: YouTube (Chrome)` and the real video title. The words must follow the video.
3. YouTube Music: play a song on YouTube Music in Chrome. The app must show
   `Source: YouTube Music` and the real song title.
4. Two players: start a song in Chrome and a different song in Spotify. Pause one and play
   the other. The mod must follow the playing player. When both play, it must keep one
   player and not swap songs back and forth. If one pauses and later resumes, the mod must
   not flip back while the other still plays.
5. Local files: play a song from the `Music` folder. The app must show
   `Source: Local file` and the playback time must match the real file position. Pause and
   resume; the time must hold and continue. A file named `01 - Artist - Song.mp3` must show
   the artist without `01`.
6. Missing title: play a player that gives no title. The app must not invent a song title
   from the source label.
7. Control app: run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must
   print `19 checks, 0 failed.` and exit with code 0. Run `Verify.bat`; it must report the
   control app.
8. If anything fails, send the BepInEx log, `control\status.txt` and the exact source line
   from the app.
