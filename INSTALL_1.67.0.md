# Liftoff Lyrics 1.67.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.67.0.zip` into a folder.
3. Copy the `BepInEx` folder from the zip into your game folder, so the four plugin files are in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
   Example: `T:\SteamLibrary\steamapps\common\Liftoff Micro Drones\BepInEx\plugins\LiftoffLyrics\`.
   Or double-click `INSTALL.bat` in the unzipped folder; it copies the same files and keeps
   your existing `Music` and `lyrics` folders.
4. Check that these four files are next to each other in that folder:
   `LiftoffLyrics.dll`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`.
5. Start the game. Press `Numpad 1` if the words are off.

## What this version changes

1.67.0 fixes lyric timing for YouTube and adds a saved per-song offset control.

- `MediaWatcher.ps1` starts with the plugin. When it has a fresh playback position for the
  same song, the words follow that position; this covers a YouTube/Chrome tab where the
  direct read names the song but gives no useful position.
- Playback rate is kept between polls, so a faster or slower video stays in time.
- Timing offset is saved per song in `BepInEx\plugins\LiftoffLyrics\LyricOffsets.txt`.
  The default is `0.0 s` (no guessed value).
- In game, press `F2` and open the `Song` tab. Under `LYRIC TIMING (THIS SONG)` use
  `-1.0 s`, `-0.1 s`, `+0.1 s`, `+1.0 s`, `Save offset for this song` or `Reset to 0.0 s`.
  The status line shows `Default 0.0 s`, `Saved for this song` or `Not saved yet`.
  Positive = words later; negative = earlier. `Numpad 7`/`8`/`9` still work.
- All earlier rules stay: LED-only 3D words, groups of 3 (or 1), fixed once placed, facing
  the player, walls and air, HUD docking above 35% hidden, gap-free HUD, smooth spawn.
- Checks: `3093 checks, 0 failed.` Plugin build: 0 warnings, 0 errors.

## Quick try in the game

1. Play a song on YouTube in Chrome and watch the words. They should line up with the
   lyrics from the first line and stay in time through the song.
2. If a line is early or late, press `F2`, open `Song`, and click `+0.1 s` or `-0.1 s`
   until it lines up. Press `Save offset for this song`; the status should read
   `Saved for this song`.
3. Quit and start the game again and play the same song: the offset should come back.
4. Press `Numpad 9` (or `Reset to 0.0 s`) to return that song to the default `0.0 s`.
5. Send the BepInEx log if timing is still off; it names the media route and the cue times.

If a line fails, send `logs\selftest-<time>.txt`, `logs\report-<song>-<time>.txt`,
`logs\stage-costs.txt` and the BepInEx log, with the line number and the song title.
