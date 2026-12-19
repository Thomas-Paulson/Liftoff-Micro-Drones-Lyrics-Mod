# Liftoff Lyrics 1.76.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.75.0. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control`
and BepInEx config.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.76.0.zip` into a folder.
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

## What changed in 1.76.0

- Backup before copy: the installer copies the existing `BepInEx\plugins\LiftoffLyrics`
  folder to `BepInEx\LiftoffLyrics-backup-<date>` before any file is replaced. The full
  old plugin folder is kept, including `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and
  `control`.
- Protected paths: `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control` and
  `BepInEx\config` are never deleted or overwritten. The sample `lyrics\example.lrc` is
  added only to an empty setup.
- Old leftovers: old root files in `BepInEx\plugins` (`LiftoffLyrics.dll`,
  `SourceCheck.exe`, `LiftoffLyricsControl.exe`, `MediaWatcher.ps1`,
  `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`) are backed up, recorded in the manifest
  and removed so the new subfolder files win. New files replace old files through a
  `.new` file, and the installer reads every file back and checks SHA-256 and versions.
- End report: the installer prints `Files copied`, `Backup folder`, `Kept folders` and,
  when old root files were found, `Old leftovers`.
- Verify: `Verify.bat` and `Verify.ps1` check that all six plugin files exist, that old
  root files are gone, and that the installed DLL and control app versions match the
  package version. `Verify.ps1` exits with code 1 on any failure; `Verify.bat` shows the
  failure and returns code 1.
- No placement, timing, visual or control protocol changes. Protocol 1 stays the same.
- Earlier features still work: F10 rule lines and `logs\report.txt`, `Game not running`
  when the game is closed, and the source labels `YouTube (Chrome)`, `YouTube Music` and
  `Local file`.

## Checks

- Offline tests: `3405 checks, 0 failed.` New tests cover the backup folder name and
  suffix, protected paths, version normalization, installer and verifier script text,
  batch error handling and a PowerShell bracket/quote lint for `Install.ps1`,
  `Verify.ps1`, `Uninstall.ps1` and `FindGame.ps1`.
- Control app self-check: `22 checks, 0 failed.`
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The real backup copy, the end report and `Verify.bat`
  still need your run on Windows.

## Quick try on Windows

1. Keep your current install with your real songs, lyrics, offsets, logs, control files
   and config. Unzip `LiftoffLyrics-1.76.0.zip` into a new folder.
2. Double-click `INSTALL.bat`. It must finish with PASS lines for `Files copied`,
   `Backup folder` and `Kept folders`.
3. Open the backup folder shown in the report. It must contain `plugin\` with your old
   plugin files and your `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and `control`
   folders. Check that your songs, lyrics, offsets, logs, control files and
   `BepInEx\config` are still in place and unchanged.
4. Run `Verify.bat` from the unzipped package folder. It must show PASS for all six
   plugin files, `Old root files: none`, and matching package, DLL and control app
   versions. It must exit with code 0.
5. Start the game and play a song for 30 seconds. Press `F7`, then quit. The lyrics and
   offsets must still work as before.
6. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `22 checks, 0 failed.` and exit with code 0.
7. If anything fails, send the `FAIL` line from `INSTALL.bat` or `Verify.bat`, the end
   report lines, and `verify.txt`.
