# Liftoff Lyrics 1.68.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.68.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into your game folder, so the five plugin files are in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
   Example: `T:\SteamLibrary\steamapps\common\Liftoff Micro Drones\BepInEx\plugins\LiftoffLyrics\`.
   Or double-click `INSTALL.bat` in the unzipped folder; it copies the same files and keeps
   your existing `Music` and `lyrics` folders.
4. Check that these five files are next to each other in that folder:
   `LiftoffLyrics.dll`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`,
   `SourceCheck.exe`.
5. Start the game. Press `Numpad 1` if the words are off.

## What this version changes

1.68.0 hardens HUD docking and adds offline tests for the rules that failed in the game.

- A word docks to the HUD only when more than 35% of its text box is hidden. Exactly 35% stays
  in the world.
- The occlusion check samples a 6 by 4 grid over the word's real text box at its own position,
  rotation, width and height. It casts from the camera to each sample, ignores UI layers, and
  stops 25 cm before the text so the wall behind the word is not counted.
- When a word docks, every active word between it and the last HUD word follows in lyric order,
  including multi-word pieces and pieces from a shifted or restarted lyric queue. A word placed
  later inside the HUD span docks at once. Gap fill runs after every update, so the HUD word list
  has no gaps.
- The occlusion decision is latched once for the life of a word. The word never moves after it
  is placed, so it cannot flicker between the world and the HUD.
- All earlier rules stay: LED-only 3D words, groups of 3 (or 1), words fixed once placed, face
  the player, walls and air, gap-free HUD, smooth spawn. Lyric timing from 1.67.0 is unchanged.
- Checks: `3138 checks, 0 failed.` Plugin build: 0 warnings, 0 errors.

## Quick try in the game

1. Play a song and find a wall or prop that covers part of a word. When more than 35% of the
   word is hidden, the word should move to the left HUD. If exactly 35% or less is hidden,
   the word should stay in the world.
2. Watch the HUD stack while words dock. There must be no missing word between the first and
   last HUD word. Words between a newly docked word and the last HUD word should follow in
   lyric order.
3. Fly or turn so a word moves out of view and back again. Once a word is in the world or on
   the HUD, it must not jump back and forth between the two.
4. Play a song with multi-word lyric pieces and with a queue that changes lines. Check that
   every active word between the first and last HUD word is also on the HUD.
5. Send the BepInEx log if a gap or flicker still happens; it names the docked word and the
   occlusion dock events.

If a line fails, send `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`,
`logs\stage-costs.txt` and the BepInEx log, with the line number and the song title.
