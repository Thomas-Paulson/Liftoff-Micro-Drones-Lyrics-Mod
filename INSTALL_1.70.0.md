# Liftoff Lyrics 1.70.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.70.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into your game folder, so the six plugin files are in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
   Example: `T:\SteamLibrary\steamapps\common\Liftoff Micro Drones\BepInEx\plugins\LiftoffLyrics\`.
   Or double-click `INSTALL.bat` in the unzipped folder; it copies the same files and keeps
   your existing `Music` and `lyrics` folders.
4. Check that these six files are next to each other in that folder:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`,
   `MediaWatcher.ps1`, `SourceCheck.exe`.
5. No runtime install is needed for the control app. `LiftoffLyricsControl.exe` uses
   .NET Framework 4.7.2, which is part of Windows 10 and Windows 11. It opens with the game
   closed and shows `Game not running`.
6. Start the game. Press `Numpad 1` if the words are off.

## What this version changes

1.70.0 adds clear error messages. Placement, timing and the control app protocol are unchanged.

- The hint line now shows at the bottom of the view. It shows one short line for key controls
  that fail, with the key name and the real reason, for example
  `numpad 1: no lyrics found for this song`, `numpad 1: game not in a level`,
  `numpad 2: HUD text was removed`, `numpad 6: no lyric file in the lyrics folder` and
  `f10: placement self-test is not available`.
- Automatic messages show once:
  `no lyric file in the lyrics folder` when the lyrics folder has no file,
  `no lyrics found for this song` when the song has no lyrics, and
  `media watcher could not start: <reason>` when the watcher cannot start. The reason is the
  missing `MediaWatcher.ps1` or the real start error.
- `control\status.txt` has two new optional keys, `last_error` and `status_message`.
  The desktop app shows `Status: ...` and `Last error: ...` in one line in its status area.
  Protocol 1, every existing key and command, and all 1.69.0 app controls still work.
- Checks: `3205 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings,
  0 errors.

## Quick try in the game

1. Start the game and stay in the main menu (not in a level). Press `Numpad 1`. A short line
   at the bottom must name `numpad 1` and the real reason, for example
   `numpad 1: game not in a level` or `numpad 1: no song playing`.
2. Load a level and play a song with no lyrics in the lyrics folder. Press `Numpad 1`. The line
   must say `numpad 1: no lyrics found for this song` or
   `numpad 1: no lyric file in the lyrics folder`. Start a song with lyrics and press `Numpad 1`
   again; the words must show.
3. Press `Numpad 2`. The line must say `numpad 2: HUD text was removed`. Press `Numpad 6` with
   an empty lyrics folder; it must say `numpad 6: no lyric file in the lyrics folder`.
4. Play a song with no lyric file. One short line must show `no lyric file in the lyrics folder`
   or `no lyrics found for this song`, then go away.
5. Rename `MediaWatcher.ps1` in the plugin folder to test a watcher start failure. Start listening
   from the app or start the game. One short line must show
   `media watcher could not start: MediaWatcher.ps1 is missing`. Put the file back after the test.
6. Open `LiftoffLyricsControl.exe`. Its status area must show one line with `Status: ...` and,
   after an error, `Last error: ...`. Check that `control\status.txt` has `status_message=` and
   `last_error=`.
7. Confirm that placement, timing, `F2`, the number pad keys, the app controls and your existing
   `Music`, `lyrics` and BepInEx config still work.

If a line fails, send `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`,
`logs\stage-costs.txt`, the BepInEx log and `control\status.txt`, with the line number and the
song title.
