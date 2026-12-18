# Liftoff Lyrics 1.85.0 - install and quick try

Lyrics are 3D signs fixed in the world around the player, in time with the song.

## Install (Windows)

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.85.0.zip` into a new folder.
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

## Phrase page movement (1.85.0)

The lyric page anchor is now safe while the player moves or turns, and rows stay
in the readable band around eye level.

- **Audit of 1.84.0:** `SurfacePainter.PageAnchorFor` checked only that the
  previous phrase patch was active and its screen box was on screen. It did not
  check the 15 m / 60 deg local limit on the previous phrase. After walking away,
  the old phrase could still be on screen; its anchor spots were rejected by
  range, then the close-spot filter could leave no wall hit and fall to the air
  panel instead of starting fresh at the new view centre. The page anchor also
  had no readable-band limit: `WordPlacement.Evaluate` scored eye level but did
  not reject a low row, so rows could keep stacking down a wall until the floor
  or screen edge stopped them, low at the player's feet.
- **New 1.85.0 rule:** the previous phrase anchors the next one only while it is
  still in view, within the 15 m / 60 deg local limit and not in the face cone
  after the move. The next row must sit inside the readable band 1.5 m above and
  below the player's eye level. If the next row would fall below that band, a
  new column starts on the same wall at its top row near the view centre, with
  the same cap size, row height and 0.5 m gap. If no wall spot fits, the
  centre-first air panel is used. Rows never stack below the band. If the next
  row would sit above the band or the old phrase is out of reach or out of view,
  the anchor is ignored and the next phrase starts fresh at the new view centre.
- **Kept rules:** phrases are 3 or 1 words on one surface row or one air panel.
  Words never move once placed. Words face the player and stay upright. Local
  placement from 1.81.0 keeps the 15 m / 60 deg limit and picks the free spot
  nearest the centre of the view when starting fresh. The 35% HUD rule and the
  1.83.0 same-surface, cleaner-wall, fading phrase and freed spot reuse rules
  stay the same. Phrase placement from 1.82.0 still puts one whole phrase on
  one surface row or one air panel. Phrase spacing from 1.83.0 still keeps
  the 0.5 m line gap clear of every live and fading phrase. Phrase page from
  1.84.0 still keeps the same left edge, cap size and row gap while the lyric
  page follows on. A close spot on the same surface is still tried before the
  centre-first air panel.

## Checks and build

- Offline suite: `3544 checks, 0 failed.` New 1.85.0 checks add 24 checks to
  `PhrasePageCheck`:
  - anchor ignored after walking beyond 15 m while the old phrase is still on
    screen; the next phrase starts fresh at the new view centre (0.0 deg);
  - anchor ignored after a turn out of view even when an anchor is passed;
  - next row below the readable band starts a new column on the same wall at
    its top row (0.70 m) with the 0.5 m gap;
  - no candidate row stacks below the band; a second new column also stays in
    the band (third phrase Y 0.70 m);
  - next row above the band starts fresh near eye level (1.70 m);
  - no new-column wall spot falls to the centre-first air panel clear by
    0.59 m;
  - readable-band and wiring checks.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test on Windows

1. Play a song with clear gaps between phrases. Watch phrase 2 appear while
   phrase 1 is still in view. Phrase 2 must sit one row below phrase 1 on the
   same wall, with the same left edge and cap size when the wall has room.
2. Walk away from phrase 1 until it is more than 15 m away or more than 60 deg
   off the view direction. Let the next phrase appear. It must start fresh near
   the new view centre, not pull back to the old wall.
3. Turn away from phrase 1 until it leaves the screen. Let the next phrase
   appear. It must start fresh near the new view centre.
4. Watch several phrases in a row on one wall. Rows must stay in the readable
   band around eye level. When the next row would fall below the band, a new
   column must start on the same wall at its top row near the view centre, not
   stack down at your feet.
5. Look at a narrow wall or the bottom of a wall. If no new-column wall spot
   fits, the next phrase must appear on the centre-first air panel.
6. Wait until a phrase fades out fully. A later phrase should still be able to
   use that freed spot.
7. Check that words still face you, stay upright, keep groups of 3 or 1, stay
   within 15 m and near the view centre, do not overlap live or fading words,
   and do not overlap the HUD more than 35%.
8. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.85.0.zip` into a new folder first, then copy it over your
   game folder.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons. Phrase page
movement from 1.85.0 is active: the anchor is ignored out of range or out of
view, rows stay in the readable band, and a new column starts on the same wall
when the next row would fall below it. Phrase page from 1.84.0 is still active:
same left edge, cap size and row gap while the page follows on. Phrase spacing
from 1.83.0 is still active: keep 0.5 m from a fading phrase and use the same
surface first with a cleaner wall at about the same distance. Phrase placement
from 1.82.0 is still active: each cue is one whole phrase on one surface row or
one air panel. Local placement from 1.81.0 is still active: the scan is limited
to 15 m and 60 degrees and picks the free spot nearest the centre of the view
when starting fresh. Old install files stay in the source tree for history;
this file matches the 1.85.0 zip.
