# Liftoff Lyrics 1.141.0

Lyrics as 3D signs, fixed in the world around the player, in time with the song.
BepInEx 5.4 mod for Liftoff: Micro Drones (Unity 2022.3, SteamVR / Quest 3).

## Quick start
1. Install **BepInEx 5.4** in your Liftoff Micro Drones game folder.
2. Unzip the **whole** `LiftoffLyrics-1.141.0.zip` into one folder. Double-click **`INSTALL.bat`**. It finds the game folder, backs up old files and copies the mod. If it cannot find the game, drag the game folder onto `INSTALL.bat`.
3. Start Liftoff Micro Drones and play a song. The mod follows YouTube (Chrome), YouTube Music, Spotify and other players that report to Windows. To use your own audio, put song files in `BepInEx\plugins\LiftoffLyrics\Music` and matching lyric files in `BepInEx\plugins\LiftoffLyrics\lyrics` (`.lrc`, `.srt`, `.vtt` or `.txt`), then pick a song with `F8`.
4. Keys: `F3` aligns the first sung line to now for a long intro; `Numpad 7` / `Numpad 8` move the words 0.1 s earlier / later; `Numpad 9` resets the timing; `F2` opens the in-game control window; `Numpad 0` opens the settings menu.
5. To open the desktop control app, double-click `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`. It works with the game closed.

**Uninstall:** double-click `UNINSTALL.bat` in the unzipped folder. It puts the old files back and removes the mod. If you copied the `BepInEx` folder by hand instead of using `INSTALL.bat`, delete `<game folder>\BepInEx\plugins\LiftoffLyrics` yourself.

See [docs/CONTROLS.md](docs/CONTROLS.md) for every key, the control app buttons and all install steps. See [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) for fixes to common problems.

## Install
1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.141.0.zip` into a folder, then run `INSTALL.bat` with the game folder, or copy the `BepInEx` folder from the zip into your game folder. The plugin files go in `<game folder>\BepInEx\plugins\LiftoffLyrics\`. Keep your existing `Music` and `lyrics` folders; `INSTALL.bat` keeps your songs, lyric files, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and config, and never overwrites them.
3. The zip includes one sample lyric, `example.lrc`. `INSTALL.bat` adds it only when you have no song files and no lyric files yet. A manual copy of the `BepInEx` folder also includes it.
4. Check that all six plugin files are next to each other in `<game folder>\BepInEx\plugins\LiftoffLyrics\`: `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1` and `SourceCheck.exe`.
5. Start the game. The words show with no key press.

`UNINSTALL.bat` puts the backup back. Both scripts stop if `winhttp.dll` or `BepInEx\core` is missing.

## Timing and saved offsets
- Timing is saved per recording in `BepInEx\plugins\LiftoffLyrics\LyricOffsets.txt`. The default is `0.0 s`.
- The offset sign: positive offsets, `[offset:+500]`, `Numpad 8`, the `+0.1 s` / `+1.0 s` buttons and `later` move words later. Negative offsets, `Numpad 7` and `earlier` move words earlier. `Numpad 9` or `Reset to 0.0 s` forgets the timing for this recording.
- In the F2 window and the control app, `Save offset for this recording` saves the offset. The status line says whether the timing is saved for this recording.
- `Remember timing per song` controls saving. With it on, `F3` and `Save offset for this recording` save the offset for this audio length; with it off, they apply live only and are not saved.

### Extra-beginning sync (F3)
When the audio has an extra beginning (a long instrumental intro, spoken intro or video intro), press `F3` once while the first sung lyric line starts, or click `Align first line to now` in the control app or the F2 window. The mod computes the exact offset and saves it for the song, so line one starts now and stays in time on the next play. It never guesses or detects an intro. It refuses with a plain reason when there is no timed lyric, no playback time, the song is paused, or the offset would be over 600 s. `Numpad 9` undoes it if needed.

### Old saved offsets (1.122.0 and earlier)
`LyricOffsets.txt` and `Songs.txt` write a `format 2` marker on save. Old files from 1.122.0 and earlier and files from 1.123.0/1.124.0 look the same, so values are left unchanged and never flipped. An old positive value from 1.122.0 and earlier now moves words later, opposite of before. To fix an affected recording, press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values from 1.123.0 or newer are already correct.

The control app shows this notice once. The app remembers that it showed this notice in `control\\old-timing-notice.txt`; it stays away on later app starts until `LyricOffsets.txt` or `Songs.txt` changes. If the `control` folder is not writable, the notice shows once per app run. It shows only from a valid status, and only when an unmarked file has entries.

## Music
- The mod reads the Windows media session, so a YouTube tab, Spotify, VLC or any player
  that reports to Windows is enough.
- It can also play files from the `Song folder` (default `BepInEx/plugins/LiftoffLyrics/Music`). Put a matching `.lrc` beside each song or in the `Lyrics folder` (default `lyrics`). `.m3u` and `.m3u8` files become playlists. To keep songs and lyrics in one folder, set both folder settings to the same folder.
- Music never starts by itself when the game loads. Press `Numpad -` or use the menu.
- Lyrics come from a local `.lrc` file, or from the online services (LRCLIB, lrcmux and lyrics.ovh) when no file fits.

## Style
LED is the only word style: shallow boxes with a lit front face. `Numpad 4` or `F6` keeps
LED; hold Shift with it to step the line colour. Words are built from the outline font,
not from a text mesh, and glyph meshes are cached per character.
A word is capped at 4000 triangles; a long word is rebuilt at a coarser curve until it
fits. Counters stay open in every style. A wall word uses Close, Mid or Far detail from
the camera distance and its share of the view height. All levels use the same outline,
size and place. A small word leaves the full Close mesh past 10 m, and the level changes
only while the word is fading, so it never pops. One glyph mesh is kept per letter and
reused, and only one word mesh builds per frame.

The seven stage costs (`scan surfaces`, `score letters`, `place a word`, `build a mesh`,
`paint`, `prediction`, `overlay`) show average, worst and p99 on `F9` and in
`logs\stage-costs.txt` and the `F7` report. The whole mod must stay under 0.5 ms average
and 1.0 ms worst; a stage over budget is named on the budget line. Closed song picker
and F10 self-test cost nothing and are measured on the `Closed UI` line.

## HUD
When more than 35% of a word's text box is hidden, the word docks to the HUD. Exactly 35% stays in the world. The occlusion check samples a 6 by 4 grid over the word's real text box, casts from the camera to each sample, ignores UI layers, and stops 25 cm before the text. The HUD keeps at most three live docked words in lyric order. `Numpad 2` removes old on-screen HUD text.

## Keys
| Key | Action |
| --- | --- |
| `Numpad 1` | Words on the level on/off |
| `Numpad 2` | Remove old on-screen HUD text |
| `Numpad 3` | Gate words on/off |
| `Numpad 4` / `F6` | Keep LED (hold Shift: next line colour) |
| `Numpad 5` | Corner panel |
| `Numpad 6` | Next lyric set or file; long press fetches fresh lyrics |
| `Numpad 7` / `Numpad 8` | Words 100 ms earlier / later |
| `Numpad 9` | Forget the timing for this song |
| `Numpad +` | This song starts now |
| `Numpad -` | Play or pause the local song |
| `Numpad /` | Size: Small, Medium, Large |
| `Numpad *` | Flat test view |
| `Numpad =` | All words off and on, with the cost meter |
| `Numpad .` | Proof |
| `F1` | Tap sync |
| `F2` | Control window (Song / Look / Words / Debug; per-song timing controls) |
| `F7` | Fault report file in `logs\report-<song>-<time>.txt` |
| `F8` | Song picker |
| `F9` | Placement debug overlay with stage costs and budget (off by default) |
| `F10` | Placement self-test screen; `Numpad Enter` saves `logs\selftest-<time>.txt` |
| `Numpad 0` | Settings menu |

## Song picker
`F8` opens the song picker. It lists every song in the `Song folder` (default `Music`) with its title,
artist and length. The song that is playing has a `[playing]` mark; a selected song that
is still loading has a `[loading]` mark. Typing filters by title or artist; the typed filter
text shows at the top of the list and a clear line says when nothing matches. The last 10 played
songs sit at the top of the list, newest first, and survive a restart. `Tab` sorts
by title, artist or length (shortest first), and the row count shows shown rows of total
rows. `Up`/`Down`, `Numpad 7`/`8` or the stick scrolls: a held stick speeds up, then slows
near either end of the list. `Enter` plays, `Backspace` deletes a letter and `Esc` closes.

The list loads in the background on a worker thread. Opening, scrolling and drawing the
menu do no file scan, lyric parse or mesh build. Picking a song stops the old song, clears
the old words and starts the new file. Rows have one fixed height, the scroll eases to its
target, and the highlight stays in view. The last picked song, the scroll place and the
last 10 played songs are saved in the settings file; a missing or bad value falls back to
the first song, the top row or an empty recent list.

## Menu and Song Finder
`Numpad 0` opens the menu: Playlist, Song, Previous song, Music, Song Finder, Rescan
music folder. `7`/`8` move, `+` changes, `9`, `0` or `Escape` closes and saves.

Song Finder searches Internet Archive for audio and lrclib.net for synced lyrics.
`Enter` searches, `Enter` on a result downloads, `Backspace` or `Escape` goes back.
One download runs at a time. Closing the menu cancels it and removes partial files.
A network failure shows one status line and the menu stays usable.

## Words in the world
- Each letter is scored on its own: fully visible, inside the wall edge, on a flat spot,
  clear of other words and clear of the floor line. A word's spot score is its worst
  letter, so one bad letter rules the spot out.
- A line reads left to right, top to bottom. When it does not fit, the rest wraps to the
  left of the next row below, never above it or to the right. All words of a line stay
  within 4 m (`Line area radius (m)`, default 4 m) of the first word of that line.
- A placed word is calm: every letter keeps its exact spot for the life of that word.
  Turning the view, flying past or a changed prediction never hides or moves it.
- On a curved surface each letter follows the local curve. Neighbouring letters tilt at
  most 10 degrees, the word stays level across the curve, and a surface that bends more
  than 25 degrees over the word is rejected.
- Every word keeps a clear gap of 0.25 m around it and 0.5 m from every other word. No
  word overlaps another word or the ghost outline.
- No word is placed on a surface closer than 1.5 m inside 40 degrees of the view axis, so
  he never gets a word he cannot focus on.
- A word fades in over 0.25 s (`Fade in (s)`) and fades out only when its window ends,
  the next line takes over, or the line is over. It is never hidden for being behind the
  view or left at speed.
- Words are placed between 1 m and 15 m from the player (`Min distance (m)` default 1 m,
  `Max distance (m)` default 15 m).
- A floor spot needs the view aimed at least 30 degrees below level. A level or upward
  view never gets one. Text always stays upright to the player.
- When no normal spot scores well enough, a due word goes to a marked fallback near the
  player. No word is skipped or dropped.
- The base holds the whole phrase, dim. A second sign holds the sung words at full colour,
  12 mm in front. Unsung words keep their place.
- Letters write in one at a time. A letter never moves after it is placed.
- All words are 3D signs on walls, surfaces or the air panel. There is no on-screen
  overlay.
- The words stay fixed in the world when the player turns or moves.

## Placement self-test (F10)
Press `F10` for a panel in front of you. It runs eleven checks near the player: a level view
at a wall, a long line on a narrow wall, a level look at the floor, a 35 degree look down at
the floor, an empty area, a ramp, a ceiling, a rail, a post, a curved wall and a cluttered
wall. Each line says what it
tested, what happened, and `PASS` or `FAIL`. The bottom shows the total, for example
`11 of 11 passed`. Every line and the `Limits:` line print the calm and clean limits:
distance 1-15 m, line area 4 m, fade in 0.25 s, clear gap 0.25/0.5 m, no face spot under
1.5 m inside 40 deg, and curve tilt 10 deg with bend 25 deg. Press `Numpad Enter` on the screen to write
`logs\selftest-<time>.txt`. Press `F10` or `Esc` to close it and clear its words. The test
never touches the song and costs nothing while closed. The `F7` report adds `Placement
limits`, `Word fade`, `Clutter gaps`, `Curve and face limits`, `Stage costs` and `Closed
UI` PASS lines.

## Build and checks
The plugin builds against the game's DLLs:

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release
```

Without the game, use the developer references:

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true
```

The offline suite:

```
dotnet run --project src/LiftoffLyrics.Tests -c Release
```

It prints the current check total and covers the quality proof (`docs/QUALITY.md`), calm and clean placement (fixed letters, no flicker over 120 frames, the 4 m line area, wrap order, the 1-15 m eye distance, 0.25 s fade timings, curve tilt 10 deg and bend 25 deg, word gaps 0.25/0.5 m, no word or ghost overlap and the 1.5 m / 40 deg face limit), the font parser, the triangulator (counters
stay holes), every style word build, the triangle budget, the glyph cache, the bright
prefix, lyric timing, placement order, the word window, per-letter scoring and the
worst-letter rule, line wrapping, the marked near-player fallback, the 30-degree floor
pitch gate and upright text, the surface families and their own rules (walls, floors,
ceilings, ramps, curves, rails and posts), per-word pick reasons and the F9 overlay, the
fake rooms for a ramp, low ceiling, pillar circle and rail, the fake flight room and
scripted flight path, the half-second flight record and move classes, the per-song/per-map
2 m cell cache, 60% confidence prediction, safe missing/bad cache files, the ghost line
state and wrong-prediction fallback, the measured fake-run prediction frame cost in
`testout/prediction.txt`, the song picker (background load, smooth scroll, stick acceleration
and end slowdown, filter line, empty line, length sort, row count, clean pick, safe memory
and the measured fake-run menu frame time in `testout/song-picker.txt`), the offline song
layout in a fake room with a low ceiling, the frame profiler and the log prefix. The song
layout previews are `docs/previews/song_layout.png`,
`docs/previews/song_layout_perword.png` and `docs/previews/song_layout_split.png`
(draw them with `python3 tools/render-song-layout.py`).

**The plugin was compiled here with the offline references. It was not run in Liftoff.**
The game, Unity and the headset are not in this workspace. Test the list in `USAGE.md`
in the game before release.

## Files
- `src/LiftoffLyrics` plugin code.
- `src/LiftoffLyrics.Core` font, geometry, timing and placement code.
- `src/LiftoffLyrics.Tests` offline checks.
- `tools/fonts/ArchivoBlack-Regular.ttf` the outline font (SIL Open Font License).
- `USAGE.md` keys, styles and the in-game test list.
- `docs/CONTROLS.md` every key, the control app buttons and the install steps.
- `docs/QUALITY.md` concrete quality bars, measured numbers and proof.
- `CHANGELOG.md` what changed in each release and why.
