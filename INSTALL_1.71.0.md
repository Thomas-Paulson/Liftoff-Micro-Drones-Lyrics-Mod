# Liftoff Lyrics 1.71.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.71.0.zip` into a folder.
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

1.71.0 is a low-risk performance and smoothness round (issue #28). No visible behaviour,
placement, timing, error messages or control app protocol changes. The 1.70.0 messages stay,
for example `numpad 1: no lyrics found for this song`, `numpad 1: game not in a level` and
`media watcher could not start: MediaWatcher.ps1 is missing`.

## Measured numbers and targets

These numbers are measured on the cloud test machine. The budgets are targets from those
measurements, not guesses about your PC.

| Check | Measured median | Measured p99 | Allocations per poll | Target |
| --- | --- | --- | --- | --- |
| Occlusion grid, 12 words x 24 rays, when the 0.15 s check runs | 0.042 ms | 0.059 ms | none per word after latch | 0.30 ms p99 |
| HUD gap fill, 12 words with a gap | 0.0003 ms | 0.0030 ms | none | 0.05 ms p99 |
| Bridge command poll, 4 Hz, empty commands folder | 0.0049 ms | 0.0162 ms | 672 B | 0.05 ms p99, 2048 B |
| Status formatting, reusable builder | 0.0061 ms | 0.0136 ms | 1584 B | 0.05 ms p99, 2048 B |
| Bridge status tick, fresh status + format + queue | 0.0119 ms | 0.0754 ms | 2456 B | 0.05 ms median, 0.30 ms p99, 4096 B |

Before this round the bridge status tick ran on the game thread with a disk sync and per-field
temp strings: 1.36 ms median, 4.38 ms p99 and 12.5 KB per poll. The status text now goes into
one reusable builder, `ControlProtocol.FormatStatus(status, sb)`, and a background thread writes
the same bytes through the same temp file and atomic replace. The game thread only polls, builds
the status, formats it and hands it over. The occlusion and HUD gap-fill code is unchanged; the
suite compares both with a slow reference to prove the same decisions.

- Checks: `3218 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings,
  0 errors.

## Quick try in the game

1. Start a song with fast lines and watch a new line spawn. The words must appear smoothly, with
   no stop or jump around the spawn, as in 1.70.0.
2. Turn the camera so a wall or object hides more than 35% of a word. The word must dock to the
   HUD in lyric order with no gap, as before. Check that words already decided do not flicker.
3. Open `LiftoffLyricsControl.exe` while the song plays. The status must update about four times
   a second. Press previous/next song and pause from the app; each must apply once.
4. Check that `control\status.txt` has the latest `status_message=` and `last_error=` lines and
   that the app's one-line status still shows them.
5. Check that placement, timing, `F2`, the number pad keys and your existing `Music`, `lyrics`
   and BepInEx config still work. If the game feels less smooth than 1.70.0, note what was on
   screen and send `logs\selftest-<time>.txt`, `logs\stage-costs.txt`, the BepInEx log and
   `control\status.txt`.

If a line fails, send the same files with the line number and the song title.
