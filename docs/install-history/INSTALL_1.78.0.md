# Liftoff Lyrics 1.78.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.77.0. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control`
and BepInEx config.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.78.0.zip` into a folder.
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

## What changed in 1.78.0

- Stage cost re-measure after the 1.70.0 to 1.77.0 changes. No visible behaviour changes.
- The five 1.71.0 stage cost checks all stay under their targets. The new diagnostics
  report text and media session picker checks are also under their targets.
- `DiagnosticsReportFile.BuildText` now builds the same report text with fewer temporary
  strings. `MediaSessionPicker` now caches each song key by artist and title, so the
  media thread does the cleaning work once per song instead of once per poll. The chosen
  session and last session are the same.
- `logs\report.txt` is only written on F10, Numpad Enter or an app self-test request,
  never per frame or per poll. A new source test guards this.
- Earlier features still work: installer backup and protected paths, F10 rule lines and
  `logs\report.txt`, `Game not running` when the game is closed, and the source labels
  `YouTube (Chrome)`, `YouTube Music` and `Local file`.

## Checks

- Offline tests: `3413 checks, 0 failed.` New checks: report text cost, picker cost,
  report text equivalence, picker equivalence and report write guard.
- Control app self-check: `22 checks, 0 failed.`
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The F2 window and the in-game rules still need your
  run on Windows.

## Quick try on Windows

1. Keep your current install with your real songs, lyrics, offsets, logs, control files
   and config. Unzip `LiftoffLyrics-1.78.0.zip` into a new folder.
2. Double-click `INSTALL.bat`. It must finish with PASS lines for `Files copied`,
   `Backup folder` and `Kept folders`.
3. Run `Verify.bat` from the unzipped package folder. It must show PASS for all six
   plugin files, `Old root files: none`, and matching package, DLL and control app
   versions. It must exit with code 0.
4. Start the game and play a song for 30 seconds. Press `F7`, then quit. The lyrics and
   offsets must still work as before.
5. Press `F10` in the game. The placement self-test must open and `logs\report.txt` must
   be updated. Press `Numpad Enter`; the report must update again. Close the self-test.
6. Open two players that report to Windows, for example Chrome and Spotify. The song
   must not swap back and forth. The control app must show the same source label as
   before.
7. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `22 checks, 0 failed.` and exit with code 0.
8. If anything fails, send the `FAIL` line from `INSTALL.bat` or `Verify.bat`, the end
   report lines, and `verify.txt`.
