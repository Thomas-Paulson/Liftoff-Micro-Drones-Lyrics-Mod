# Liftoff Lyrics 1.77.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.76.0. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control`
and BepInEx config.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.77.0.zip` into a folder.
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

## What changed in 1.77.0

- Rule audit: `docs/RULES-AUDIT.md` lists PASS or GAP for each of the ten standing rules
  with the file and function that proves it.
- One gap was found and fixed: the F2 window showed the palette twice, as `Palette` on
  the Look tab and `Current palette` on the Words tab. The duplicate line was removed
  from the Words tab. `ControlAppCheck` now checks that the F2 window shows the palette
  once.
- No placement, timing, visual or control protocol changes. Protocol 1 stays the same.
- Earlier features still work: installer backup and protected paths, F10 rule lines and
  `logs\report.txt`, `Game not running` when the game is closed, and the source labels
  `YouTube (Chrome)`, `YouTube Music` and `Local file`.

## Checks

- Offline tests: `3406 checks, 0 failed.` New test: the F2 window shows the palette once.
- Control app self-check: `22 checks, 0 failed.`
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The F2 window and the in-game rules still need your
  run on Windows.

## Quick try on Windows

1. Keep your current install with your real songs, lyrics, offsets, logs, control files
   and config. Unzip `LiftoffLyrics-1.77.0.zip` into a new folder.
2. Double-click `INSTALL.bat`. It must finish with PASS lines for `Files copied`,
   `Backup folder` and `Kept folders`.
3. Run `Verify.bat` from the unzipped package folder. It must show PASS for all six
   plugin files, `Old root files: none`, and matching package, DLL and control app
   versions. It must exit with code 0.
4. Start the game and play a song for 30 seconds. Press `F7`, then quit. The lyrics and
   offsets must still work as before.
5. Press `F2` in the game. Open the `Look` tab and check that the palette is shown once.
   Open the `Words` tab and check that the palette is not repeated there.
6. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `22 checks, 0 failed.` and exit with code 0.
7. If anything fails, send the `FAIL` line from `INSTALL.bat` or `Verify.bat`, the end
   report lines, and `verify.txt`.
