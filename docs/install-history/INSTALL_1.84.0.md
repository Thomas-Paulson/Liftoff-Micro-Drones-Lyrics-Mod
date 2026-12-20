# Liftoff Lyrics 1.84.0 - install and quick try

Lyrics are 3D signs fixed in the world around the player, in time with the song.

## Install (Windows)

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.84.0.zip` into a new folder.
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

## What changed in 1.84.0 - Phrase page

Consecutive phrases now read in one tidy lyric page while the previous phrase
is still in view. Phrase 2 goes one row below phrase 1 on the same surface.

- **Audit of 1.83.0:** phrase 1 started near the view centre. Phrase 2 was
  picked fresh with no link to phrase 1: `UpdateLineAnchor` ran only for legacy
  single-word pieces, not phrase pages, and `WordQuery.Anchor` was never set
  from the previous phrase. Phrase 2 could land on another wall or far across
  the view, so the words could look scattered.
- **New lyric page rule:** while the previous phrase is still in view, the next
  phrase goes near it on the same surface as one row below, with the same left
  edge, the 0.5 m line gap and the same cap size and row height. The row step
  is the full row box plus the 0.5 m gap. Phrase 2 keeps the same left edge
  when the wall fits it. Phrase 2 has the same cap size as phrase 1.
- **If the wall cannot fit the next row:** the nearest free spot that keeps the
  phrase close to the previous one is tried. If no wall spot stays close, the
  centre-first air panel is used. The new phrase never overlaps live or fading
  words and keeps the 0.5 m line gap.
- **Turn away:** when the player turns so the previous phrase is out of view,
  the lyric page anchor is cleared and the next phrase starts fresh at the new
  view centre. A retired phrase never anchors the next one.
- **Kept rules:** phrases are 3 or 1 words on one surface row or one air panel.
  Words never move once placed. Words face the player and stay upright. Local
  placement from 1.81.0 keeps the 15 m / 60 deg limit and picks the free spot
  nearest the centre of the view when starting fresh. The 35% HUD rule and the
  1.83.0 same-surface, cleaner-wall, fading phrase and freed spot reuse rules
  stay the same. Phrase placement from 1.82.0 still puts one whole phrase on
  one surface row or one air panel. Phrase spacing from 1.83.0 still keeps
  0.5 m clear of every live and fading phrase.

## Checks and build

- Offline suite: `3520 checks, 0 failed.` New `PhrasePageCheck` adds 20 checks:
  phrase 2 sits one row below phrase 1 on the same surface (1.00 m down);
  same left edge is kept (0.000 m shift) and same cap size (0.400 m); rows
  never overlap and keep the 0.500 m gap (3.68 m vs 3.49 m phrase widths); a
  turn away starts fresh at the new centre (0.0 deg on the back wall); a
  blocked row takes the nearest close spot on the wall; no wall room falls to
  the centre-first air panel clear by 0.79 m; scan and painter wiring.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test on Windows

1. Play a song with clear gaps between phrases. Watch phrase 2 appear while
   phrase 1 is still in view. Phrase 2 must sit one row below phrase 1 on the
   same wall, with the same left edge and cap size when the wall has room.
2. Watch several phrases in a row. They should stack down the wall like lines
   of a lyric page, not jump to another wall or far across the view.
3. Look at a narrow wall or the bottom of a wall. If the next row cannot fit,
   phrase 2 should take the nearest free spot close to phrase 1. If no wall
   spot stays close, it should appear on the centre-first air panel.
4. Turn away from phrase 1 until it leaves the screen. Let the next phrase
   appear. It should start fresh near the new view centre.
5. Wait until a phrase fades out fully. A later phrase should still be able to
   use that freed spot.
6. Check that words still face you, stay upright, keep groups of 3 or 1, stay
   within 15 m and near the view centre, do not overlap live or fading words,
   and do not overlap the HUD more than 35%.
7. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.84.0.zip` into a new folder first, then copy it over your
   game folder.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons. Phrase spacing
from 1.83.0 is still active: keep 0.5 m from a fading phrase and use the same
surface first with a cleaner wall at about the same distance. Phrase placement
from 1.82.0 is still active: each cue is one whole phrase on one surface row or
one air panel. Local placement from 1.81.0 is still active: the scan is limited
to 15 m and 60 degrees and picks the free spot nearest the centre of the view
when starting fresh. Old install files stay in the source tree for history;
this file matches the 1.84.0 zip.
