# Liftoff Lyrics 1.83.0 - install and quick try

Lyrics are 3D signs fixed in the world around the player, in time with the song.

## Install (Windows)

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.83.0.zip` into a new folder.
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

## What changed in 1.83.0 - Phrase spacing

A new phrase now stays clear of every visible word, including a phrase that is
still fading, and picks a free spot on the same wall before another wall.

- **Audit of 1.82.0:** fading phrases stayed in the painter list and in the
  taken spots, boxes and word shapes until their 1.2 s fade ended. The shared
  checks already stopped overlap within the 0.5 m line gap. But the scan could
  drop a wall sample when its centre point was busy, so it could miss the next
  free spot on that wall. Spots sorted by global view angle and distance only.
  Equal-distance walls had no tie-break for how many words they already held.
  The offset grid could miss the free spot beside a busy phrase as letters grew
  sideways with distance. A repeated phrase could reuse an old cached scan.
  Air fallback already avoided live and fading words; if the whole screen was
  full it retired the oldest live non-fading piece to make room.
- **Spacing rules:** a new phrase picks the nearest free spot to the view
  centre that does not overlap a live or fading word and keeps the 0.5 m line
  gap from it. The nearest surface to the view centre is the focus surface.
  When its centre spot is busy, the next nearest free spot on the same surface
  is tried before another surface. A farther surface is used only when the
  focus surface has no free spot.
- **Clean walls:** two surfaces within 10 percent or 0.5 m count as about the
  same distance. The one with fewer existing words on it wins, so the wall the
  player is looking at does not fill up with signs.
- **Spot reuse:** a spot is held while its word is live or fading, and is free
  again only after that word has fully faded and retired.
- **Unchanged:** phrases stay 3 or 1 words on one row or one air panel, face
  the player, stay upright, keep the 15 m / 60 degree local limit, the 0.5 m
  line gap and the 35% occlusion HUD rule. Words never move after placement.

## Checks and build

- Offline suite: `3500 checks, 0 failed.` New `PhraseSpacingCheck` covers the
  same-distance and word-count rules; a new phrase never overlaps a fading
  phrase; nearest free spot on the same surface before a farther surface; the
  cleaner of two equal-distance surfaces is chosen; spot reuse after full fade;
  air fallback avoids a fading air phrase; and painter wiring.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test on Windows

1. Play a dense song. While a 3-word phrase is still fading out, let the next
   phrase appear. It must not land on the old words or on the same spot. It
   should take the next free spot on the same wall if there is one.
2. Look at a wall with one phrase on it and a wider clean wall at about the
   same distance. The next phrase should prefer the cleaner wall.
3. Look at a wall whose centre spot is busy, with another farther wall in view.
   The next phrase should use the next free spot on the same wall before the
   farther wall.
4. Wait for a phrase to fade out fully. A later phrase should be able to use
   that freed spot again.
5. In an open area with no fitting wall, a phrase still goes whole on one
   centre-first air panel. A new air phrase must not overlap a fading one.
6. Check that words still face you, stay upright, keep groups of 3 or 1, stay
   within 15 m and near the centre, and do not overlap the HUD more than 35%.
7. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.83.0.zip` into a new folder first, then copy it over your
   game folder.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons.
Phrase placement from 1.82.0 is still active: each cue is one whole phrase on
one surface row or one air panel. Local placement from 1.81.0 is still active:
the scan is limited to 15 m and 60 degrees and picks the free spot
nearest the centre of the view.
Old install files stay in the source tree for history; this file matches the
1.83.0 zip.
