# Liftoff Lyrics 1.75.0 - install and quick try

This zip is for Liftoff: Micro Drones with BepInEx 5.4. It has the same six plugin files
as 1.74.0. Keep your existing `Music`, `lyrics` and `control` folders.

## Install

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.75.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into the game folder, or double-click `INSTALL.bat`.
   Existing songs, lyric files and settings stay.
4. Check that these six files are in `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`,
   `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`.
5. Start the game. Start `LiftoffLyricsControl.exe` for the desktop control app.

## What changed in 1.75.0

- F10 rule lines: the placement self-test now adds eight short lines below the eleven
  placement cases: word groups of 3 or 1, words fixed once placed, facing the player,
  walls and air placement, occlusion over 35% docks to the HUD, HUD gap fill with no gaps,
  timing source and current offset, and control bridge status file readable. Each line
  ends with `PASS`, `FAIL` or `SKIPPED`. A check says `PASS` only when it was measured in
  this run; otherwise it says `SKIPPED` with the reason.
- Selftest log: `logs\selftest-<time>.txt` carries the same rule lines and their summary.
- Short report: F10 writes one `logs\report.txt` with the version, song, source, last
  error and the same rule lines. Numpad Enter on the F10 screen updates it. The file is
  overwritten in place, so there is only one short report.
- Control app: the `Debug` tab now has a `Report` area with `Show report` and
  `Open report` buttons. `Show report` reads `logs\report.txt` into a read-only box;
  `Open report` opens it with the default Windows app. A missing file shows a short
  message.
- No placement, timing, visual or control protocol changes. Protocol 1 stays the same.
- Earlier features still work: `Game not running` when the game is closed, and the source
  labels `YouTube (Chrome)`, `YouTube Music` and `Local file`.

## Checks

- Offline tests: `3390 checks, 0 failed.` New tests cover the rule lines, PASS/FAIL/SKIPPED
  wording, skipped reasons, the report text and one-file overwrite, the control status
  read, and the F10/control-app wiring.
- Control app self-check: `22 checks, 0 failed.`
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The real F10 screen, the report buttons and the
  control status file still need your run.

## Quick try on Windows

1. Start the game and play a song. Press `F10`. The screen must show the eleven placement
   cases and eight rule lines. Each rule line must end with `PASS`, `FAIL` or `SKIPPED`.
   A skipped line must say why, for example `Timing: no song playing - SKIPPED`.
2. Check the rule lines: `Word groups`, `Fixed words`, `Facing`, `Walls and air`,
   `Occlusion dock`, `HUD gaps`, `Timing` and `Control status`. With a song playing,
   `Timing` must show the source and offset; `Control status` must say
   `control\status.txt read - PASS`.
3. Press Numpad Enter on the F10 screen. It must write `logs\selftest-<time>.txt` and
   update `logs\report.txt`. Open `logs\report.txt`; it must be short and show the
   version, song, source, last error and the same rule lines.
4. Open `LiftoffLyricsControl.exe`, go to the `Debug` tab and press `Show report`. The
   report must appear in the box. Press `Open report`; it must open in Notepad or the
   default text app. If the report is missing, the app must show a short message.
5. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `22 checks, 0 failed.` and exit with code 0. Run `Verify.bat`; it must report the
   control app.
6. If anything fails, send the BepInEx log, `logs\report.txt`, `control\status.txt` and
   the exact F10 line that failed.
