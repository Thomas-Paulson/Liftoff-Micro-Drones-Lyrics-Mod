# Liftoff Lyrics 1.69.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.69.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into your game folder, so the six plugin files are in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
   Example: `T:\SteamLibrary\steamapps\common\Liftoff Micro Drones\BepInEx\plugins\LiftoffLyrics\`.
   Or double-click `INSTALL.bat` in the unzipped folder; it copies the same files and keeps
   your existing `Music` and `lyrics` folders.
4. Check that these six files are next to each other in that folder:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`,
   `MediaWatcher.ps1`, `SourceCheck.exe`.
5. No runtime install is needed for the control app. `LiftoffLyricsControl.exe` uses
   .NET Framework 4.7.2, which is part of Windows 10 and Windows 11.
6. Start the game. Press `Numpad 1` if the words are off.

## Desktop control app

- Double-click `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`.
- With the game closed the top of the window says `Game not running` and the controls are grey.
  With the game open it says `Game running` and shows version, song, source, playback time,
  current lyric line, watcher and listening state.
- Tabs: `Song` (previous/next, play/pause, next playlist, start/stop listening, timing offset
  `-1.0 s`, `-0.1 s`, `+0.1 s`, `+1.0 s`, `Save offset for this song`, `Reset to 0.0 s`, next
  line colour), `Look` (quality, plate, shadow, tube thickness, glow, word size presets),
  `Words & HUD` (word height, visible words, max distance, fade out, HUD docking, occlusion
  docking), and `Debug` (diagnostic panel, placement overlay, ghost line, placement self-test).
- The app and mod talk through files in `<game folder>\BepInEx\plugins\LiftoffLyrics\control\`:
  the app writes one command file at a time under `commands\`, the plugin polls four times a
  second and deletes each command after it is applied, and writes `status.txt` as a whole file.
  Missing or half-written files are ignored and the current state stays.
- The BepInEx config, the F2 window and the number pad menu still work as before.

## What this version changes

1.69.0 adds the separate Windows desktop control app and keeps the in-game controls.

- Live status in the app: version, song and source, playback time, current lyric line, watcher
  running state, listening state, timing offset, colour, preset and all app-controlled settings.
- Controls for song and playlist, start/stop listening (the watcher process is started or
  stopped on request), timing offset save/reset, LED/neon look settings, word size, word and
  HUD settings, and debug switches.
- New settings `HUD docking` and `Occlusion HUD docking (over 35% hidden)` in `2 - Placement`,
  default on. The F2 window has matching switches. The 35% occlusion rule, gap-free HUD,
  groups of 3 (or 1), fixed words, facing the player, walls and air, smooth spawn and lyric
  timing from 1.67.0 are unchanged.
- The app uses the same `ControlProtocol` source as the plugin, so both sides accept and
  produce the same files and reject bad values the same way.
- Checks: `3189 checks, 0 failed.` Plugin build: 0 warnings, 0 errors.

## Quick try on Windows

1. Do not start the game. Double-click `LiftoffLyricsControl.exe`. The window must open, say
   `Game not running`, and show the default values in the labels. Close it.
2. Start Liftoff Micro Drones and load a level. Double-click `LiftoffLyricsControl.exe` again.
   The top must say `Game running`, show version `1.69.0`, and show the song, source, playback
   time, current lyric line and watcher state.
3. Click `Next`, `Previous`, `Play / Pause`, `Start listening` and `Stop listening`. The mod and
   its watcher must respond, and the status must update within about a second.
4. Use `-1.0 s`, `-0.1 s`, `+0.1 s`, `+1.0 s`, `Save offset for this song` and `Reset to 0.0 s`
   in the `Song` tab. The offset label and `F2` window must match.
5. Try one change in each of `Look`, `Words & HUD` and `Debug`. Each change must show in the
   game and stay after the app closes. Check `HUD docking` and `Occlusion docking` both ways
   and compare with the `F2` window switches.
6. Close the game while the app stays open. Within about 3 seconds the app must change to
   `Game not running` and grey the controls. Open the game again; it must change back to
   `Game running`.
7. Copy a half-written or bad command file into `BepInEx\plugins\LiftoffLyrics\control\commands\`
   while the game runs. The mod must keep its current state and ignore it.
8. Confirm `F2`, the number pad keys, your existing `Music`, `lyrics` and BepInEx config are
   unchanged.

If a line fails, send `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`,
`logs\stage-costs.txt`, the BepInEx log, and the `control\status.txt` file, with the line
number and the song title.
