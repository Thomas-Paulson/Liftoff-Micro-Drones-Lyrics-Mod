# Settings and files

Everything a person can change, and every file the plugin keeps. The quick start is in
[QUICKSTART.md](QUICKSTART.md).

## Keys

One table lists every F key and every numpad key. The default keys are shown.

| key | action | notes |
| --- | --- | --- |
| `F1` | Tap the beat | First press turns tap sync on. `Ctrl+F1` forgets the tap for this song. |
| `F2` | Control window | Opens or closes the in-game control window. |
| `F3` | Align first line to now | Press once at the first sung line to align line one. With Remember timing per song on, it saves the offset for this audio length; with it off, it applies live only and is not saved. `Numpad 9` undoes it. |
| `F4` | No default action | Free unless set in section `9 - Keys`. |
| `F5` | No default action | Free unless set in section `9 - Keys`. |
| `F6` | Word style | Steps through Neon, Channel, LED, Block, Metal and Off. `Shift+F6` changes the line colour. |
| `F7` | Write the first run report | Same as `Numpad Enter` when the self-test screen is closed. Writes the game-root report and the `logs\report-<song>-<time>.txt` fault report. |
| `F8` | Song picker | Type to search. `Tab` sorts title, artist or length. `Enter` plays. `Esc` closes. |
| `F9` | The placement debug overlay | Off by default. Shows where the next words are planned before they land, the landed spot of the nearest word, and the model cell, direction, confidence and why. |
| `F10` | The placement self-test screen | Opens the screen and writes `logs\report.txt`. Runs 11 checks for the current view, shows the measured numbers, and updates as you turn or move. Each line ends with PASS or FAIL and prints the calm and clean limits (1-15 m, area 4 m, fade 0.25 s, gaps 0.25/0.5 m, face 1.5 m/40 deg, curve 10/25 deg). Total at the bottom. `Numpad Enter` copies to `logs\selftest-<time>.txt` and updates `logs\report.txt`. `F10` or `Esc` closes and clears its words. |
| `F11` | No default action | Free unless set in section `9 - Keys`. |
| `F12` | No default action | Free unless set in section `9 - Keys`. Old configs with F6 on both style and later move later to F12. |
| `Numpad 0` | Settings menu | `Numpad 8` next, `Numpad 7` back, `Numpad +` changes the value, `Numpad 9`, `Numpad 0` or `Escape` closes and saves. |
| `Numpad 1` | Toggle surface paint | Words on the level on or off. On by default. |
| `Numpad 2` | Toggle on-screen lyrics | Shows or hides the current lyric line on screen, inside the safe area and clear of the HUD. |
| `Numpad 3` | Toggle midair gates | Words between the gates on or off, with no collider in the way. |
| `Numpad 4` | Word style | Steps through Neon, Channel, LED, Block, Metal and Off. `Shift+Numpad 4` changes the line colour. |
| `Shift+Numpad 4` | Next line colour | With `Shift+Numpad 4` or `Shift+F6`. |
| `Numpad 5` | Diagnostic panel | Version, loop, routes, song, cue and FAIL lines. |
| `Numpad 6` | Next lyric set or file | Long press (0.7 s) or second press (0.8 s) fetches fresh lyrics online. |
| `Numpad 7` | Words 100 ms earlier | Same as the earlier nudge setting. |
| `Numpad 8` | Words 100 ms later | Same as the later nudge setting. |
| `Numpad 9` | Forget the timing for this recording | Clears the live and saved offset for this recording, the old song-only fallback and the tap shift. |
| `Numpad /` | Next preset | Small, Medium, Large. |
| `Numpad *` | Flat-screen test view | Monitor only: walls, gates, off. |
| `Numpad -` | Start from 0:00 or play-pause | Starts the song from 0:00 with no local file. Plays or pauses a local file in the `Song folder`. |
| `Numpad +` | This song starts now | Moves the whole song so line one starts now. |
| `Numpad .` | Run the 12 second demo proof | Writes `liftofflyrics-proof.txt` with nine PASS/FAIL check lines, three frame lines and one plain final PASS or FAIL line. Never changes saved settings. |
| `Numpad Enter` | Write the report | Same as `F7`. When the F10 self-test screen is open, writes `logs\selftest-<time>.txt` instead. |
| `Numpad =` | All words off and on (cost meter) | Cost meter keeps counting both states. |
| `[` / `]` | Nudge line left / right | With `Nudge the current line` on: slide the showing line 0.10 m along its surface, max 0.50 m each way. |
| `;` / `'` | Nudge line turn left / right | With `Nudge the current line` on: turn the showing line 5 degrees, max 15 degrees each way. |
| `Backspace` | Reset nudge on this line | With `Nudge the current line` on: remove this line's saved spot and restart fresh placement. |
| `Ctrl+Backspace` | Reset nudge on this song | With `Nudge the current line` on: clear every saved spot for this song. |

Song picker keys: `Up`/`Down` or stick scroll, `Enter` plays, `Tab` sorts, `Backspace` deletes a letter, `Esc` closes. The last ten played songs show at the top of the list.

Every in-flight key except F2 (control window), F3 (align first line), the other F keys, the F7 report, the F8 song picker and the F9 overlay is on the number pad, because the game and the VR mods use the F row. If one of ours is already used by another plugin, the log says so once at start.

## The config file

`BepInEx\config\com.freebuff.liftofflyrics.cfg`. The game writes it the first time it runs.

At start the plugin reads every value and puts it back inside a safe range. A value that is
nonsense, out of range, or not a number falls back to the shipped default. The change is
said once in the log. The game never stops because of a setting. Key bindings are in
section `9 - Keys` and are listed in the Keys table above.

An older config keeps its known values and gets the new defaults. A config from a newer
version is left unchanged, with one plain line in the log, and defaults are used for that
session. A broken config is copied aside and defaults are used; the rest of your saved data
stays as it is.

## Settings

Every setting and its default is in this one table.

| setting | section | range | default |
| --- | --- | --- | --- |
| Quality (Low, Normal or High) | 1 - General | Low, Normal or High | Normal |
| Start preset (Small, Medium, Large or Off) | 1 - General | Small, Medium, Large, Off | Medium |
| Paint on surfaces at start | 1 - General | on or off | true (on) |
| Use Harmony camera hooks (advanced) | 1 - General | on or off | false (off) |
| Play the song in the Music folder at start | 1 - General | on or off | false (off) |
| On-screen lyrics at start | 1 - General | on or off | false (off: starts hidden; on: starts shown) |
| Rays per second | 1 - General | 100 to 4000 | 600 |
| Curve flatness (m) | 1 - General | 0.01 to 0.30 | 0.05 |
| Max surfaces with words | 1 - General | 1 to 24 | 14 |
| Visible words | 1 - General | 1 to 24 | 12 (or the current line, if it has fewer words) |
| Profile frames | 1 - General | on or off | false (off) |
| Diagnostic log | 1 - General | on or off | false (off; adds detail for 120 s, then turns itself off) |
| New surfaces per scan | 1 - General | 1 to 3 | 2 |
| Placement debug overlay at start | 1 - General | on or off | false (off) |
| Predictive placement | 1 - General | on or off | true (on) |
| Prediction confidence | 1 - General | 0.50 to 0.95 | 0.60 |
| Ghost line | 1 - General | on or off | false (off) |
| Tap sync at start | 1 - General | on or off | false (off) |
| Word height (m) | 2 - Placement | 0.10 to 1.20 | 0.35 |
| Rows per surface | 2 - Placement | 1 to 6 | 3 |
| Row spacing | 2 - Placement | 1.0 to 2.0 | 1.15 |
| Surface margin (m) | 2 - Placement | 0.0 to 2.0 | 0.25 |
| Max block width (m) | 2 - Placement | 0.5 to 12 | 2.8 |
| Min block width (m) | 2 - Placement | 0.1 to 3 | 0.55 |
| Min distance (m) | 2 - Placement | 1 to 15 | 1 |
| Max distance (m) | 2 - Placement | 1 to 350 | 200 |
| HUD docking | 2 - Placement | on or off | true (on) |
| Occlusion HUD docking (over 35% hidden) | 2 - Placement | on or off | true (on) |
| Line area radius (m) | 2 - Placement | 1 to 15 | 4 |
| Next line ahead (m) | 2 - Placement | 1 to 40 | 6 |
| Gap between lines (m) | 2 - Placement | 0.5 to 30 | 4 |
| View fan (degrees) | 2 - Placement | 20 to 180 | 90 |
| Lookahead lines | 2 - Placement | 1 to 6 | 2 |
| Words per cue | 3 - Timing | 1 to 6 | 3 |
| Characters per cue | 3 - Timing | 6 to 40 | 15 |
| Letter write time (s) | 3 - Timing | 0.01 to 1 | 0.12 (Normal; Low 0.20 s, High 0.08 s) |
| Shortest time a piece stays (s) | 3 - Timing | 0.3 to 3.0 | 1.2 |
| Longest time a piece stays (s) | 3 - Timing | 1.0 to 8.0 | 8.0 |
| Tap window (s) | 3 - Timing | 0.2 to 3.0 | 0.9 |
| Keep words after the line ends (s) | 3 - Timing | 0 to 10 | 2.5 |
| Fade out (s) | 3 - Timing | 0.05 to 3.0 | 1.2 |
| Fade in (s) | 3 - Timing | 0.10 to 0.60 | 0.25 |
| Line catch up (s) | 3 - Timing | 0.5 to 3.0 | 1.5 |
| Dim unsung words (0 to 0.75) | 3 - Timing | 0 to 0.75 | 0.45 |
| Bright current word | 3 - Timing | on or off | true (on) |
| Word style (Neon, Channel, LED, Block or Metal) | 4 - Look | Neon, Channel, LED, Block, Metal or Off | LED |
| Outline font file | 5 - Text | a `.ttf` path or name; empty uses `Fonts\` or the shipped font | empty |
| Surface text faces the player | 2 - Placement | on or off | false (no effect; legacy setting kept for old configs) |
| Text mode (Normal or Tricks) | 2 - Placement | Normal, Tricks | Normal (Tricks: words in the air far ahead, fixed, collision, no HUD, 10 s) |
| Neon tube radius (fraction of word height) | 4 - Look | 0.010 to 0.080 | 0.030 |
| Neon tube thickness (fraction of word height) | 4 - Look | 0.012 to 0.060 | 0.032 |
| Neon glow strength | 4 - Look | 0 to 2 | 1.0 |
| Neon backing plate | 4 - Look | on or off | true (on) |
| Neon shadow and wall spill | 4 - Look | on or off | true (on) |
| Neon look quality (Low, Normal or High) | 4 - Look | Low, Normal, High | Normal |
| Neon stroke table | 4 - Look | file name | NeonGlyphs.txt |
| Line colours | 4 - Look | up to eight hex colours | ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff |
| Sign style (Neon, Rooftop, Industrial, Marquee or Bracket) | 4 - Look | Neon, Rooftop, Industrial, Marquee, Bracket, Painted | Neon (the current look; a bad value falls back to Neon) |
| Emphasis colour | 4 - Look | on or off | true (on; gold ffd23a and warm white fff1d0, off gives the old look) |
| Most recent word colour | 4 - Look | on or off | false (off; fff1d0 on the newest word only) |
| Emphasis accent colour (hex) | 4 - Look | six hex digits | ffd23a (gold; a bad or missing value falls back to gold) |
| Most recent word colour (hex) | 4 - Look | six hex digits | fff1d0 (warm white; a bad or missing value falls back to warm white) |
| Real bloom (HDR emissive) | 4 - Look | on or off | true (on; when a real game bloom pass is confirmed on an HDR camera, signs write HDR emission above white and the painted halo is not drawn; off keeps the exact old look and runs no probe; on checks once per map) |
| Use game neon material | 4 - Look | on or off | false (off; on uses a usable game neon sign material found at runtime, otherwise our own material stays and the report says why; off runs no probe; the costly asset-file name scan is dropped) |
| Steep wall words in tight areas | 4 - Look | on or off | false (off; on allows upright, flat, readable words within 4 m on steep wall angles when three short probes find a tight hallway, narrow gap or low ceiling; off or in an open room placement is exactly as before; probes run only when a placement is chosen) |
| AI emphasis (uses Groq) | 4 - Look | on or off | false (off; the app action Make AI marks uses Groq and writes .emph.json/.emph.txt; the plugin only reads the files) |
| Remember lyric spots | 4 - Look | on or off | false (off; on remembers the best line spot per song and map in LineSpots.txt next to Songs.txt and reuses it after a safety check; off makes no cache file access) |
| Next line preview | 4 - Look | on or off | false (off; on shows the first 3 words of the next line very faintly (alpha 0.16) in the last 1.5 s before it starts, at a safe planned spot, with no glow, effects or shadow; hidden at line start, when no safe spot exists, and over live words; off costs one bool check) |
| Remember song look | 4 - Look | on or off | false (off; on remembers the hand-set preset, sign scale (word height) and max search distance per song in SongLooks.txt next to Songs.txt and restores them when the mod would otherwise use defaults unless AI emphasis or an active preset wins; off reads and writes nothing) |
| Nudge the current line | 4 - Look | on or off | false (off; on lets `[` / `]` slide the showing line 0.10 m left/right up to 0.50 m and `;` / `'` turn it 5 degrees up to 15 degrees, saves the moved spot in LineSpots.txt after the normal safety checks, and keeps words upright and on the wall; off makes the keys do nothing and costs nothing) |
| Outline width | 4 - Look | 0 to 0.6 | 0.18 |
| Scene light tint | 4 - Look | 0 to 1 | 0.45 |
| Letter glow (TextMeshPro) | 4 - Look | on or off | true (on) |
| Top-to-bottom letter gradient | 4 - Look | on or off | false (off) |
| Per-letter colour offset | 4 - Look | on or off | false (off) |
| Slow colour cycle | 4 - Look | on or off | false (off) |
| Custom TMP shader | 4 - Look | on or off | false (off) |
| Custom shader gradient stops | 4 - Look | 2 to 4 | 4 |
| Custom shader gradient colours | 4 - Look | four hex colours | 55cfa6,a9f66c,72f6a4,ffd23a |
| Custom shader scroll speed | 4 - Look | 0 to 1 | 0.08 |
| Custom shader glow power | 4 - Look | 1 to 12 | 4.45 |
| Custom shader bevel depth | 4 - Look | 0 to 0.5 | 0.10 |
| Use the game font | 5 - Text | on or off | true (on) |
| Windows font name | 5 - Text | font name | Arial Black |
| On-screen text height (m at 0.5 m) | 5 - Text | 0.005 to 0.2 | 0.022 |
| On-screen distance (m) | 5 - Text | 0.1 to 3.0 | 0.5 |
| On-screen height offset (m) | 5 - Text | -1.0 to 1.0 | -0.13 |
| Midair gates at start | 6 - Midair gates | on or off | false (off) |
| Max gates at once | 6 - Midair gates | 1 to 6 | 4 |
| Word height (m) | 6 - Midair gates | 0.15 to 2.0 | 0.55 |
| Column width (m) | 6 - Midair gates | 0.4 to 10 | 3.6 |
| Centre gap (m) | 6 - Midair gates | 0.9 to 6.0 | 2.2 |
| Rows per column | 6 - Midair gates | 1 to 4 | 2 |
| First gate distance (m) | 6 - Midair gates | 3 to 40 | 9 |
| Gate spacing (m) | 6 - Midair gates | 5 to 60 | 13 |
| Gate lifetime (s) | 6 - Midair gates | 3 to 120 | 25 |
| Song folder | 7 - Lyrics | folder name or full path | Music |
| Lyrics folder | 7 - Lyrics | folder name or full path | lyrics |
| Seconds per line for plain .txt | 7 - Lyrics | 0.5 to 15 | 3.4 |
| Start the media watcher script | 7 - Lyrics | on or off | true (on) |
| Read the Windows media session directly | 7 - Lyrics | on or off | true (on) |
| Media poll (s) | 7 - Lyrics | 0.5 to 5 | 0.5 |
| Remember timing per song | 7 - Lyrics | on or off | true (on) |
| Look up lyrics online | 8 - Online lyrics | on or off | true (on) |
| Cache folder | 8 - Online lyrics | folder name | lyrics |
| Keep cached songs | 8 - Online lyrics | 0 to 10000 | 200 |
| Lookup timeout (s) | 8 - Online lyrics | 1 to 5 | 5 |
| Last picked song | 10 - Song picker | song path | empty |
| Song picker scroll row | 10 - Song picker | whole number | 0 |
| Recent songs | 10 - Song picker | song paths separated by a bar | empty |

## Notes on the main settings

**Song and lyric folders.** `Song folder` (section `7 - Lyrics`, default `Music`) holds the song files and playlists. `Lyrics folder` (default `lyrics`) holds `.lrc`, `.srt`, `.vtt`, `.txt` files and the online lookup cache. Both take a folder name under the plugin folder or a full path. Lyrics beside the song files are found too. To keep songs and lyrics in one folder, set both to the same folder. The lookup cache follows the lyrics folder unless `Cache folder` is set to its own folder. A newer install keeps the existing `Music` and `lyrics` folders and does not overwrite songs or lyric files.

**Predictive placement** (default on) records the flight every half second and counts visits,
moves and good line spots in 2 m map cells for 8 facings. It saves one small cache file per
song and map in `prediction` next to the plugin. A missing or bad cache file loads as an
empty model and normal placement runs. **Prediction confidence** (default 0.60) is the share
of past visits at a cell and facing that must match the current move, with at least 3 visits,
before a stored spot is validated and tried first. **Ghost line** (default off) draws a faint
outline of the predicted line; it never counts as a placement, a real word never overlaps the outline,
clears when the real line appears and costs one bool check when off. The F7 report has a
`Prediction` section with cell, direction, confidence and why.

**Placement debug overlay at start** (default off) starts the F9 overlay visible. `F9` toggles
it in game. When off, the overlay does no per-frame work.

**How long words stay.** A piece lives 8 s from its last cue, as the reference's `linger`
does; a still camera makes it 65%. The optional `Keep words after the line ends` is an extra
floor for a long line. The shortest/longest setting is the early-removal window: on a busy
wall an old piece may go after 1.2-4 s, never sooner than the shortest. A late word is never
dropped: when no normal spot scores well enough, it goes to the marked fallback near the
player. Floor spots need the view aimed at least 30 degrees below level. The 1.2 s fade is
linear, and a pause freezes it.

**Quality** sets four costs together: the pieces that may be up, the halo texture size,
the halo strength and the write speed. Low is 8 pieces, texture 128, halo 0.70 and 0.20 s
per letter; Normal is 14, 128, 1.00 and 0.12 s; High is 20, 256, 1.30 and 0.08 s. The
2, 4 or 8 stacked glow copies are only the fallback when no texture shader is found. It sets
`Max surfaces with words` and `Letter write time` when the plugin starts, so edit Quality to
change those two. A name that is not Low, Normal or High falls back to Normal and the report
says so. The corner panel shows the active preset on its `Quality` line.

**Letter glow** is on by default and needs no Unity build. The built-in path uses
TextMeshPro plus eight halo layers on the painted base and gate columns.
The layers use Lyrical's Basic Paint preset (`screen.lua:66`): reach 1.4 letter heights,
power 4.45, alpha from strength 3, with the reference curve. If the setting is off, the
eight layers are hidden. The Neon style keeps its ring texture because it has no text
material. `report.txt` has `Shader: built-in` and a `Text glow` line.

**The three colour effects** start off. `Top-to-bottom letter gradient` brightens the top of
each letter. `Per-letter colour offset` turns each letter a little further round the colour
wheel. `Slow colour cycle` turns the whole wheel in 12.5 s, the reference's slow flow factor.
They use vertex colours and material colour only, and they apply to the dim base of painted
words and gate columns, not the bright highlight layer.

**The custom TMP shader** is off by default, so a missing bundle changes nothing. The
`unity-shader` folder builds it with one Unity menu item. When it is on and
`LiftoffLyricsShaders.bundle` exists beside the DLL, the mod loads the shader named
`Liftoff Lyrics/TMP SDF Custom` and switches to it for the dim base of painted words and
the gate columns. Turning the setting off switches back without a
restart. The bright highlight layer keeps a separate material with the custom effects off,
so it never gets a second glow. `report.txt` and the panel show a short `Shader: bundle` or
`Shader: built-in` line, plus the reason on a detail line. If the bundle is missing, bad,
or has no such shader, the built-in eight-layer halo stays and nothing throws.

**Bright current word** makes the word being sung a little brighter than the rest of the line,
so it is easy to follow. The bright range moves in step with the word timing and is drawn
as a separate layer over the even base. Turn it off to keep the whole line even.

**Dim unsung words** is the letter-by-letter highlight. A word that is up but not sung is dim;
inside the sung word the bright layer moves one character every 0.12 s at Normal (0.20 s Low,
0.08 s High). The setting is clamped to 0.75, so the unsung part never drops below 25% and
stays readable. The split is two objects: a dim base with the whole phrase, and a second
object with the sung characters 12 mm in front. It is the same for painted, neon and LED,
so a shader that ignores a vertex colour cannot hide the highlight.

**Calm arrival.** Each word fades in over 0.25 s starting when it is sung. No more than
one new line starts every 0.6 s; faster-cued lines wait in order and are not dropped.
The queue holds at most 256 words. The F10 self-test file lists the smoothness numbers.
Wall words and HUD words use the `Fade in (s)` setting (0.25 s by default).

**Line takeover.** The fading line's rectangle is a blocked area for the new line's spot
pick, so the new line never lands on top of it. If no clean spot is free, the old line
fades out faster over 0.35 s and the new line waits without being dropped or shrunk. The
line spot stays put while you turn; only the next line uses your new view. Wrap parts of
a long line fade in together with at most a 0.05 s gap.

**Smooth spawn.** The line spot is picked once when the line becomes due and never moves
or re-picks while the line is up. A spot is rejected if any part of the line is behind
you, too close to your face, cut by a wall edge, or more than 60 degrees off where you
look; among valid spots, the one nearest the centre of your view wins. The line fades in
place over 0.25 s. If you move so the spot becomes invalid, the line stays where it is and
fades out; it never teleports.

**Calm placement.** Once a letter has its spot it stays there for the life of the word;
turning the view, flying past or a changed prediction never hides or moves it. A word fades
in over `Fade in (s)` (default 0.25 s) and fades out only when its visible window ends or the
line is over (and a full window or new line needs the room). Each line stays in one area:
every word of the line is within `Line area radius (m)` (default 4 m) of the first word of
that line. After a wrap the next word starts at the left on the row below, never above it
or to the right. A word is placed between `Min distance (m)` and `Max distance (m)` (1 to
15 m and 1 to 350 m; defaults 1 m and 200 m); if the far limit is set below the near
limit, the far limit is lifted to the near limit or 200 m.

**Curves, clutter and his face.** On a curved surface each letter gets its own frame on
the local normal; neighbouring letters may tilt at most 10 degrees, the word stays level,
and a spot that bends more than 25 degrees over the word is rejected. Each word keeps a
0.25 m clear gap around it and 0.5 m between words, and no word overlaps another word or
the ghost outline. No spot is placed closer than 1.5 m inside 40 degrees of the view axis.

## Placement self-test screen

`F10` (section `9 - Keys`, key `The placement self-test screen`) runs eleven placement
checks near the player, shows a panel in front of you, and measures the current view
again as you turn or move. Each line says what it tested, what happened and `PASS` or
`FAIL`; the bottom shows the total, for example `11 of 11 passed`. The checks cover a due line always appearing, left-to-right reading
order, wrapping at the left on the row below, the 30 degree floor gate, upright words, no
word on a rail or post, a reason line for every word, the calm limits (each placed word
within its line area of 4 m, between 1 m and 15 m from the player), the curved wall case
(10 degree tilt, 25 degree bend, level) and the cluttered wall case (0.5 m gaps, no
overlap). Every case line ends with
`; limits 1-15 m, area 4 m, fade 0.25 s, gaps 0.25/0.5 m, face 1.5 m/40 deg, curve 10/25 deg`,
and the result has a `Limits:` line with the same numbers. The `F7` report adds
`PASS  Placement limits`, `PASS  Word fade`, `PASS  Clutter gaps` and
`PASS  Curve and face limits` lines. When the
screen is closed it does no work. Closing it with `F10` or `Esc` clears the result and its
words, and the test never touches the song or the wall painter. With the screen open,
`Numpad Enter` writes `logs\selftest-<time>.txt`.

## Where the song comes from

Routes in order, written in full in [docs/source-routes.md](docs/source-routes.md):

1. **Windows media session** (WinRT, the same session as the volume flyout): title, artist,
   album, playback status, position if reported, source app. Polled at most twice a second.
   In the game, if the in-process read fails, `MediaWatcher.ps1` reads the session instead.
2. **Browser or player window title** when the session gives no title: strips ` - YouTube`,
   ` ▶ `, ` | Spotify` and the YouTube Music suffix.
3. **Audio tap: skipped.** Loopback capture is heavy and mixes the game's sound with the
   music; the mod runs its own clock from the last known position and resyncs instead.
4. **Manual keys**: `Numpad -` (0:00), `F1` (tap), `Numpad 7` / `Numpad 8` (nudge),
   `Numpad +`, `Numpad 9`.

The Numpad 5 panel has a `Source:` line, for example
`Source: chrome, Windows media session, position live` or
`Source: firefox, browser or player window title, position on our own clock`.

## If the words are missing or wrong

The plugin keeps every lookup result in `lyrics\` as a normal `Artist - Song.lrc` file. A
hit states the record length (`[length:]`), the track length it was found for (`[ll-track:]`)
and the source (`[ll-source:]`). A miss is a short note with `[ll-note:]` and `[ll-miss-until:]`
and is reused for one day. A second run reads these files and does not use the network for
that song. The lookup sends only the cleaned title and artist to LRCLIB, lrcmux and
lyrics.ovh: no account, no machine name, no listening history. `Look up lyrics online` is on by default; the report
shows its state on the `Online lookup` line.

A set is used only when its own length is within **3 seconds** of the track length that is
playing. If no set fits, the words stay **off**. The corner panel and `report.txt` show one
line with the track length, the source and length of every set found, and the key to press
for the next set.

`Numpad 6` offers the next set. It never shows a set of the wrong length: it only names it.
If no set fits, the words stay off. If no set was found at all, `Numpad 6` steps through the
files in `lyrics\`. A long press (0.7 s) or a second press (within 0.8 s) fetches a fresh
copy online for the current song. If the lookup fails, times out or finds nothing, the
`Numpad 5` panel shows one `Problem:` line and the own clock keeps time.

## Safe mode

Every way the game calls the plugin is wrapped. If one throws, the game keeps running, the
plugin writes the reason and the stack to `LogOutput.log` and `report.txt`, and the words go
off for **that song**. The corner panel says `SAFE MODE: words off for this song` and names
the part that failed. The next song starts with every part running again. A fault in the
BepInEx start hook writes a small `report.txt` too; the game starts without the words.

## Files the plugin keeps

All in `BepInEx\plugins\LiftoffLyrics`:

| file | what it is |
| --- | --- |
| `report.txt` | the first-run report: what the plugin found, one line per item |
| `Songs.txt` | the tap shift and the look of each song that has one |
| `LyricOffsets.txt` | the Numpad 7/8 nudge of each song |
| `lyrics\` | your own `.lrc`, `.srt` and `.txt` files; lookup hits as `Artist - Song.lrc` and one-day miss notes |
| `prediction\` | one `.pred` cache file per song and map: 2 m cell visits, moves and good line spots |
| `ArchivoBlack-Regular.ttf` | the outline font every drawing style uses |
| `NeonGlyphs.txt` | the old tube shapes, used only when the font is missing |
| `logs\report.txt` | the F10 support report: version, BepInEx and game version, VR or flat, song, lyric file, style, rate, offset, placed words, frame rate, last 200 log lines and F10 checks; no user name, full path, Steam id, IP or headset serial |
| `logs\LiftoffLyrics.log` | the mod log, capped at 256 KB; rolls to one old copy `logs\LiftoffLyrics.log.old` |
| `logs\report-<song>-<time>.txt` | the last five `F7` fault reports |
| `logs\selftest-<time>.txt` | the F10 placement self-test result, written by `Numpad Enter` on the open screen |

The support report is in the game root, beside the game exe: `liftofflyrics-report.txt` says
what the mod found on the first frame, at the report keys and at quit. The previous copy is
`liftofflyrics-report.txt.old`. Beside it, `liftofflyrics-state.json` holds the song title
and artist, lyric source, line counts and index, draw counts and time, camera, scale,
distance, near plane, shader and material names, hook check lines and the self-test result.
After `Numpad .` the proof file `liftofflyrics-proof.txt` sits beside them with nine
PASS/FAIL check lines, three frame timing lines and one plain final PASS or FAIL line. `Collect.bat` makes `send-me.zip` with the
log, proof, report, state, cached `.lrc`, config and `machine.txt`.

`Songs.txt` is one line per song, with tabs between the parts: the song key, the tap shift,
how many taps made it, the style and the colour. It is plain text and can be read by eye.
