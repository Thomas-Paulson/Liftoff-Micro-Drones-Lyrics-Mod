# Liftoff Lyrics 1.73.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.73.0.zip` into a folder.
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
6. Start the game. The words show with no key press. Press `Numpad 1` if the words are off.

## Control app hardening

1.73.0 is a low-risk review of the desktop control app before its first real Windows run. The
file protocol is still protocol 1 and the mod timing is unchanged.

- Plugin folder lookup: the app finds the plugin folder when the exe is in `BepInEx\plugins\LiftoffLyrics`,
  in the game folder, in `BepInEx`, in `plugins`, or near the game folder. It also checks the Steam
  registry and `libraryfolders.vdf` for a Liftoff: Micro Drones folder. Paths with spaces or
  non-ASCII letters work. `LiftoffLyricsControl.exe --plugin "C:\path\to\LiftoffLyrics"` picks a
  folder by hand. If no plugin folder is found, the app opens and shows `Plugin folder not found`
  with one short line in the footer.
- Running game without a status file yet: the app checks the game process and shows
  `Game running - waiting for status` (instead of `Game not running`). A missing plugin folder
  has its own short message. The status line and footer stay one line.
- Sharing and half-written files: the app reads `control\status.txt` with read, write and delete
  sharing, so the mod can replace it at the same time. A busy file, a half-written file, a stale
  file or a bad protocol changes nothing and does not crash the app. Bad numbers and times are
  clamped or ignored. Missing files are safe. The footer shows one short message on errors.
- No crash on startup or UI errors: startup, status polling, applying a status, sending a command
  and UI exceptions are caught. The app shows one short line in the footer or an error box.
  Song and artist names with `&` show correctly.
- high DPI layout: `app.manifest` declares DPI awareness. The window scales its layout from
  96 DPI, fits the screen working area, lowers its minimum size when needed and adds scroll bars
  if the window is larger than the screen. This covers 125%, 150% and 200% scaling and small
  screens.
- Self-check without a window: run `LiftoffLyricsControl.exe --selftest` from Command Prompt.
  It runs 19 checks in temporary folders and prints PASS or FAIL lines. The same checks run in
  the offline suite on Linux or Windows without Windows.
- Installer and docs: `Install.ps1` copies all six plugin files including `LiftoffLyricsControl.exe`;
  `Verify.ps1` reports the control app; `START-HERE.txt` names the six files and the app.

## Checks

- Offline tests: `3319 checks, 0 failed.` The new `ControlAppCheck` and `ControlAppSelfCheck`
  cover plugin folder discovery with spaces and non-ASCII text, explicit folder, missing folder
  message, Steam library parsing, missing/valid/half-written/stale/bad status reads, one-line
  errors, startup/source guards, high-DPI layout, installer six files, `Verify.ps1` and `START-HERE`.
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without Windows. The real window, DPI scaling, file sharing with the game
  and the app on Windows still need your run.

## Quick try on Windows

1. Normal start: double-click `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe` with
   the game closed. It must open with `Game not running` and no crash.
2. In a folder with spaces and non-ASCII letters: copy the exe to `C:\Temp\Test Café Folder\` and
   start it with `--plugin "<game folder>\BepInEx\plugins\LiftoffLyrics"`, or start it from
   the game folder. It must find the plugin folder and show the live status.
3. Start the game and wait before the mod writes `status.txt`. The app must show
   `Game running - waiting for status`, then change to `Game running` with the song and version.
4. Leave the app open while the game runs. Status must update about four times a second with no
   read errors. Use the app buttons and the settings; each action must apply once. A song or
   artist name with `&` must show correctly.
5. Missing plugin folder: copy the exe alone to an empty folder and start it. It must open with
   `Plugin folder not found` and a short footer line, not a crash.
6. High-DPI screen: test at 100%, 125%, 150% and 200% display scaling, and on a small screen.
   The window must stay inside the screen; if it is too big, scroll bars must let you reach every
   control. Labels and buttons must not be cut off.
7. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt. It must print
   `19 checks, 0 failed.` and exit with code 0.
8. Run `Verify.bat` or `Verify.ps1`. It must report the control app next to the plugin.
9. If anything fails, send the exact one-line message from the app, the BepInEx log and
   `control\status.txt`.
