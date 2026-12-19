# Branch review before merge: 1.141.0 to 1.151.0

This is a plain-language review of everything changed on the overnight branch after
1.141.0. It says which mode each change touches and what to look at first in the game.

## What changed since 1.141.0

- **Word styles and fonts (Normal and Tricks):** the other word styles are back and can be
  chosen: Neon, Channel, LED, Block and Metal. LED is still the default. You can also put
  your own `.ttf` in the `Fonts` folder. Channel, LED, Block and Metal letters have a bevelled
  edge, trim line and lit sides.
- **Wall text (Normal and Tricks):** wall words now keep the wall angle and do not turn to
  face the player by default. The new companion app setting `Surface words face the player`
  turns that back on when wanted.
- **Word timing (Normal and Tricks):** a lyric line with exact per-word times now shows one
  word per cue at its exact time. Enhanced LRC lines that share one tag across two or more
  words now get a realistic time for each word, never past the next tag or line end.
  Fully tagged and line-timed files keep their old timing.
- **Placement and performance (Normal and Tricks):** floor words only show when you really
  look down, duplicate words are blocked, surface rescue reaches further when a close wall
  blocks the normal scan, long words keep every letter, and one word mesh is built per frame
  at most. Flat words share a cached mesh, and word detail level only switches when a word
  is almost gone, so it does not pop.
- **Tricks mode (Tricks only):** the new Tricks mode places words far in the air in groups
  of three, holds each word for 10 seconds, gives it a collision box, hides the HUD, fades a
  word when the drone gets close, replaces older words when needed, and checks each new word
  for camera front, near-plane/head clearance and surface standoff. Tricks words clear on
  pause, mode change, F6/style change, seek and song change. Normal mode keeps its old
  pause hold, HUD docking and word follow.
- **Companion app (both):** adds a word style list, the surface-face checkbox and the Tricks
  mode checkbox. Their defaults are LED, off and Normal, so the app sends nothing unexpected
  on the old normal setup.
- **Normal playlist, song picking, offsets and lyrics lookup:** compared with 1.141.0, these
  paths did not change. The lyric lookup request and the tools only changed their version
  text; the saved-offset and song-picker checks still pass.

## Normal-mode changes fixed in this review (1.152.0)

The review found three accidental Normal-mode changes and one broken check from the last
round. All are fixed:

1. A Tricks fallback could skip the in-face camera rule in Normal mode too. Normal fallback
   keeps its in-face rule; only a Tricks close backup skips it.
2. The Tricks close-backup air pullback (0.005 m) was also used by Normal fallback. Normal
   keeps the old 0.15 m pullback; Tricks close backup uses 0.005 m.
3. A saved per-song style in `Songs.txt` was ignored when the song started again. The saved
   style and colour now restore; without a saved look the normal style is used.
4. The 1.151.0 surface standoff check refused the real 2 cm whole-word lift in Neon style.
   It now accepts both the normal 2 cm whole-word lift and the full style standoff, and
   still refuses words inside the surface or too far out.

Everything else listed above was checked and kept on purpose. The remaining branch changes
affect Normal and Tricks together unless marked Tricks only.

## Risk for Thomas's first test

- The game is not available here, so all of this is checked offline only. Check in the game:
  - Normal mode with each word style, especially Neon surface words and wall words keeping
    their wall angle.
  - A song with a saved style and colour after restarting the game.
  - Normal fallback near a close wall, and Tricks close backup near a wall or post.
  - Word-timed `.lrc` songs and a song with several words under one enhanced LRC tag.
