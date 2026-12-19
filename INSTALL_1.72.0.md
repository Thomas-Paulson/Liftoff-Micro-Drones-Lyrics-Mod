# Liftoff Lyrics 1.72.0 - install and quick try

## Install

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.72.0.zip` into a folder.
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

## Timing edge cases

## What this version changes

1.72.0 is a low-risk timing edge-case round. It adds no new setting and no hardcoded song. The
timing reads only the lyric file times and the real playback position. The 1.71.0 cost work,
1.70.0 messages and 1.69.0 control app stay the same. For example, `numpad 1: no lyrics found
for this song` and `media watcher could not start: MediaWatcher.ps1 is missing` still show.

- Extra intros: when a song starts with a long instrumental intro, the first line does not
  show before its cue time. Its cues are not queued early and its alpha is zero until the
  first cue; then it fades in normally. A song change or a seek back to the start leaves no
  old lines or old words.
- Starting partway: when listening starts partway or the song is scrubbed to the middle
  (playing or paused), all cues already gone by the usual 1.2 s late limit are skipped
  silently. The HUD does not fill with old words. The first line placed is the one due now or
  next. The line gate catch-up limit (default 1.5 s) still applies.
- Missing verses: in a gap between cues, the word queue is cleared even while the last line
  is still current. The last line stays sensible and does not repeat. When cues resume, the
  next lines place normally. A lyric file shorter than the song leaves nothing queued or
  stuck after its last cue.

## Checks

- Offline tests: `3284 checks, 0 failed.` The new `TimingEdgeCheck` covers the long intro and
  old-word clearing, start and scrub partway (playing, paused, late delivery and direct queue
  limits), SRT and LRC missing-verse gaps, a short lyric file, the 1.5 s catch-up rule, and
  source wiring for the conductor, queue, painter and runtime.
- Builds: plugin 0 warnings, 0 errors; app 0 warnings, 0 errors.
- These checks run without the game. The in-game visuals and audio sync still need your run.

## Quick try in the game

1. Extra intro: play a song whose lyric file has a long intro before the first timestamp.
   During the intro there must be no words and no old line. At the first cue the first line
   must appear normally. Switch songs during a song and check that no old line rushes out.
2. Start partway: start a song in the middle, or move the player position to the middle while
   playing. Old words must not fill the HUD; the first line must be the one due now or the
   next one. Repeat while paused and then resume. Check that the catch-up setting still drops
   late lines as before.
3. Missing verse: use a lyric file with a gap between cues or fewer lines than the song.
   During the gap the last line must stay sensible, with no repeat and no stuck words. When
   the cues resume, the next lines must place normally.
4. Check that the 1.70.0 messages, `LiftoffLyricsControl.exe`, `F2`, the number pad keys,
   placement, HUD docking and your existing `Music`, `lyrics` and BepInEx config still work.
5. If a case fails, send the song title, the lyric file, the BepInEx log, `control\status.txt`
   and `logs\selftest-<time>.txt` if present.
