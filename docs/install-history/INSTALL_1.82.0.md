# Liftoff Lyrics 1.82.0 - install and quick try

Lyrics are 3D signs fixed in the world around the player, in time with the song.

## Install (Windows)

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.82.0.zip` into a new folder.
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

## What changed in 1.82.0 - Phrase placement

A cue group of 3 words (or 1 word) is placed as one phrase: one surface or one
air panel, one row left to right, one cap size and baseline, and a small gap.

- **Audit of 1.81.0:** each word in the group was placed on its own. Word 2 and
  word 3 ran their own scan, fit and cap height at their own distance. They did
  not continue the first row, so they could land on a different wall, at a
  different distance or size, or on another air panel. A word could also take
  the split path across two walls.
- **Phrase rules:** the cue group at the cursor is grouped as up to 3 words
  (default 3; a remainder or 1-word cue is 1; never across lines). The scan fits
  the whole phrase text on one surface at one cap size. If a nearer wall is too
  narrow for the whole phrase, it is skipped and the next nearest spot that fits
  is chosen. A multi-word phrase never splits across walls.
- **One line:** the whole phrase is one one-row text patch. All 3 words share
  the same surface, row, cap size and baseline, read left to right, and have one
  small font-space gap. The gap is checked against the 0.5 m line gap.
- **Whole phrase air panel:** when no surface fits the phrase, the whole phrase
  goes on one in-view air panel, trying the centre slot first. It is never
  placed word by word.
- **Unchanged:** words never move once placed, the phrase is decided before its
  first word appears, groups stay 3 or 1, words face the player, stay upright,
  keep the 15 m / 60 degree local limit and the 35% occlusion HUD rule.

## Checks and build

- Offline suite: `3482 checks, 0 failed.` New `PhrasePlacementCheck` covers the
  3-word and 1-word cue groups, one surface row, same cap size and baseline,
  left-to-right order, small gap under 0.5 m, narrow wall skipped for the next
  wider wall that fits the whole phrase, no split across walls, whole phrase on
  one centre-first air panel when no surface fits, and painter/core wiring.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test on Windows

1. Play a dense song and watch a 3-word cue. All 3 words must stay on one wall
   or one air panel, on one line, in reading order left to right, same size and
   height, with a small gap. No second or third word on another wall.
2. Look at a narrow wall near you with a wider wall behind or beside it. The
   whole phrase should go to the wider wall if the narrow wall cannot hold it;
   it should not split across two walls.
3. Look at a wall with no room for the phrase, or stand where no surface fits.
   All 3 words should appear whole on one in-view air panel near the view centre.
4. Wait for a cue to fade, then check the next cue. Words stay fixed in the
   world; no word moves after it appears. A freed spot near the centre is reused
   before a farther wall.
5. Check that words still face you, stay upright, keep groups of 3 or 1, stay
   within 15 m and near the centre, and do not overlap the HUD more than 35%.
6. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.82.0.zip` into a new folder first, then copy it over your
   game folder.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons.
Local placement from 1.81.0 is still active: the scan is limited to 15 m and
60 degrees and picks the free spot nearest the centre of the view.
Old install files stay in the source tree for history; this file matches the
1.82.0 zip.
