# Liftoff Lyrics 1.81.0 - install and quick try

Lyrics are 3D signs fixed in the world around the player, in time with the song.

## Install (Windows)

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.81.0.zip` into a new folder.
3. Close the game.
4. Run `INSTALL.bat`, or copy the `BepInEx` folder from the zip into the game folder.
   The plugin files go in `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
5. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and `control`
   folders. The installer makes a backup named `LiftoffLyrics-backup-<date>` first.
6. Check these six files are together in `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`,
   `NeonGlyphs.txt`, `MediaWatcher.ps1` and `SourceCheck.exe`.
7. Start the game. Words show with no key press.

## Quick try

- Play a song with lyrics. Look near the middle of the screen.
- F2 opens the settings window; F10 writes the diagnostics report later if needed.
- The control app `LiftoffLyricsControl.exe` can start or stop the helper, show
  status (it shows `Game not running` when the game is closed), and run its
  self-test when the game is not running.
- Music sources: YouTube (Chrome), YouTube Music, Spotify and Local file.

## What changed in 1.81.0 - Local placement

Placement now picks the free spot nearest the centre of the view, in front of
the player and within 15 m (or your lower Max distance setting).

- **Audit of 1.80.0:** the word scan used the distance setting (default 200 m;
  presets 80, 200, 300 m). It kept 20 sample hits, tested 5x5 spots around each,
  and sorted by score and distance, not by view centre. With no hit, or after
  0.45 s, the runtime called the far rescue: a fan to 300 m that skipped the
  line-area, anchor and ghost checks. If still no spot, it used a camera-facing
  air panel at 8 m (then 5, 3, 2.2, 1.2, 0.8 m) with a 12x8 grid across the
  whole view, starting at the left-bottom slot. Words stayed fixed and in
  `_taken` until their fade ended, so later words could go to far walls, side
  walls near the screen edge, or random air spots.
- **Local rules:** the normal word scan is capped at 15 m and 60 degrees off the
  view axis. It keeps at most 5 nearby surface samples and 2 samples per
  collider. Valid spots sort by nearest the centre of view (smallest view
  angle), then distance, then score.
- **Spot reuse:** a live or fading word keeps its 1.2 m spot blocked until its
  fade ends. After the fade, the freed spot can be used again before a farther
  one. Two live words never share a spot.
- **No far rescue at runtime:** the painter uses only the local word scan. Air
  fallback tries the centre slot first, then outward, still keeping the right
  side as a tie-break.
- **Unchanged:** words never move once placed, stay in groups of 3 or 1, face
  the player, stay upright, and obey the 35% occlusion HUD rule.

## Checks and build

- Offline suite: `3458 checks, 0 failed.` New `LocalPlacementCheck` covers the
  15 m and 60 degree limits, nearest-centre choice, freed-spot reuse before a
  farther spot, live-spot blocking, no shared spot, behind and off-view
  rejection and runtime wiring.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test on Windows

1. Play a dense song and watch only words near the middle of the screen. No word
   should sit on a wall far across the room or far to the side of the view.
2. Look at a nearby wall, then turn slightly. Words stay fixed in the world.
   New words appear near the centre of the new view, within 15 m.
3. Wait for a line to fade. A new word should appear in the spot that just
   freed before it moves to a wall farther away.
4. Stand in an open area with no walls in view. The word should appear as a
   centre-first air panel about 8 m ahead, never behind you.
5. Check that words still face you, stay upright, keep groups of 3 or 1, and
   do not overlap the HUD more than 35%.
6. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.81.0.zip` into a new folder first, then copy it over your
   game folder.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons.
Old install files stay in the source tree for history; this file matches the
1.81.0 zip.
