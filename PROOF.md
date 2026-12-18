# Proof - Liftoff Lyrics 1.46.0

What can be proved about this mod. Nothing here ran inside Liftoff, and no headset was used.
One command makes this page: `bash scripts/proof.sh`. Exit code 0 means every line passed or was skipped.

This run found the game at `T:\SteamLibrary\steamapps\common\Liftoff Micro Drones` and used its own assemblies and asset files.

| Result | Check | What it used |
| --- | --- | --- |
| PASS | Real assemblies, no stub | the game's own DLLs in `Liftoff Micro Drones_Data\Managed`, including its Unity.TextMeshPro.dll (380416 bytes), its Unity UI and BepInEx 5.4.23.3 |
| PASS | The plugin compiles against them | `dotnet build -c Release`; last line: Build succeeded. |
| PASS | Unit tests of the lyric engine | LiftoffLyrics.Core, no Unity: 2188 checks, 0 failed. |
| PASS | The first-run report, the fault guard and the config check | unit tests only: the report's lines and its ten-second schedule, the state JSON for a fake 41-line media session, a no-lyrics run and all hooks NOT FOUND with every field filled, the load self-test TEST / 2 s / 1 m, a forced fault in each of the 26 optional parts with exactly one report line and the other parts still running, the hook self-check PASS and NOT FOUND lines, the 30 s failsafe timer, five single reasons and diagnosis, the polling camera route, and the fallback for every setting rule. **The report has never been seen in a real game.** |
| PASS | Hooks, polling and the 30 s failsafe, 1.39.0 + 1.42.0 | E2E checks e2e-25..e2e-35 (plus e2e-39..e2e-43): hook self-check PASS on both Unity reference targets, Install(false) makes no Harmony instance or patch and reports the polling path, the media session worker thread starts, and a forced throw in each of the 26 parts is caught while the rest of the frame carries on. Real game assemblies are not here; the load-time self-check checks them on the PC. |
| PASS | Polling default and both draw paths headless, 1.42.0 | unit checks: polling is chosen by default even when every hook PASS, Harmony needs the opt-in and all PASS, the self-test writes selftest: drawn: mesh / selftest: drawn: canvas / selftest: failed: reason, the mesh path and the canvas path each draw TEST and a known three-line stanza, the canvas is forced on by disabling the mesh path, state JSON names drawPath polling/patched and wordPath mesh/canvas/none in each case, and both failing keeps both reasons with no throw. **No Unity Canvas was run here; the Unity view is proved by build, load check and E2E type checks only.** |
| PASS | One key proves it headless, 1.43.0 | unit, E2E and setup checks: the bundled 12-word, 12-second demo stays apart from real lyrics; a simulated demo through the production ProofSession and WordDrawRouter writes nine PASS lines with values to liftofflyrics-proof.txt (the six existing lines stay first); a forced both-path failure writes nine lines with one FAIL words line naming mesh and canvas and why; the same nine lines appear in the report and in the state JSON proof array; Collect.ps1 picks liftofflyrics-proof.txt up and names it in missing.txt when absent. **The Unity DemoView, PROOF counter and key press were not run here; the view is proved by build, load check and E2E type checks only.** |
| PASS | It costs the game nothing headless, 1.44.0 | unit and E2E checks: a simulated 120-frame idle window and the whole 720-frame, 12-second demo produce the exact three frame lines with correct arithmetic (10.00 ms idle, 10.20 ms demo, delta 0.20 ms PASS); 0.30 ms passes and 0.31 ms fails with the number still shown; menu-open frames are skipped; a scene move or game load marks all three frame lines FAIL invalid with the reason; the 12-second demo causes 12 word updates; an unchanged word set through WordStanza.Cache causes zero string builds over 600 frames; source review confirms one material and one mesh per piece are reused and text is assigned only when it changed (Unity-side; not run here). **Frame sampling in the real game, the Unity DemoView, PROOF counter and key press were not run here; proved by build, load check, headless simulation and E2E type checks only.** |
| PASS | Local music, playlists and always-shown words, 1.46.0 | unit checks: .m3u/.m3u8 playlist lines ignore comments and blank lines, relative and absolute entries resolve beside the playlist and in the Music folder, missing or non-audio entries are skipped; the lookup falls back to the closest name match when no record fits the track length, so a longer YouTube video still gets words; the wall facing gate is the reference mod Lyrical's own 0.20 and the wall look rays use Lyrical's reach window (nearest max(min_dist, 3.5 + min(speed*0.7, 16)), furthest max(55, nearest+10)); on the game side the menu has Playlist, Song, Previous song and Music lines, a finished song starts the next one in its playlist, and a missing wall piece turns on the camera-attached on-screen line with a Unity GUI line as the last resort. **The menu, the audio playback, the playlist scan and the fallback line were not run inside Liftoff here; proved by build, load check and tests only.** |
| PASS | One double-click install and uninstall, 1.44.0 | PASS  Setup test: 100 checks passed, 0 failed; two installs in a row then uninstall on a fake game folder with spaces, twice in a row; SHA-256 of every file and every folder compared before and after; refusal checks for missing winhttp.dll and BepInEx\core; folder-it-sits-in and Steam libraryfolders.vdf; Collect.ps1 packs all seven kinds of file into one send-me.zip (including liftofflyrics-proof.txt, or names it in missing.txt when absent). **The .bat wrappers were checked as text (CRLF, flags, drag argument, pause), not run on Windows here.** |
| PASS | Every type and member the DLL asks for exists | the finished DLL loaded next to those assemblies; plugin: 290 types, 33575 members resolved, 0 missing |
| PASS | The real media reader, lyric lookup and timing | recorded session and real lrclib answers, real plugin code: All 54 checks passed. |
| PASS | Seventeen pictures from the plugin's own numbers | wall-closeup, gate-at-speed, large-preset, the three neon shots, the placement shot, the three style shots, the reflection shot, the two cue-build shots, the three highlight shots and text-effects, in docs/preview |
| PASS | The shader names the plugin sets exist in the game | RESULT: every property name and keyword the plugin sets exists in the game's shaders. |
| PASS | A real lrclib lookup from this network | Weezer - Buddy Holly: 56 timed lines, 9205 bytes |
| PASS | The media watcher script, live | read: 'Bad Education is the PEAK...' from OperaSoftware.OperaGXWebBrowser.1687881476 |
| PASS | The neon style uses shaders and bloom the game ships | RESULT: bloom is in the game, the glass can glow above white and be picked up by it; core shader found, halo shader found, texture shader found, plate shader found |
| PASS | The light settings of the game's own levels were looked for | RESULT: the only markers found are inside compiled shaders (constant buffer names); `tools/check-level-light.py` prints the full scan |
| PASS | The game's audio path was looked for in its own files | RESULT: the game mixes its own sound inside Unity (UnityPlayer's built-in audio); `tools/check-game-audio.py` prints the full scan |
| PASS | The shipped placement and paint code flies five stand-in levels | All 50 flight checks passed. Whole flight test: 57 block(s), 5645 frame(s), 477 scan(s), 44721 ray(s), 101 cue(s) shown in 0.4 s of test time. 50 checks per run: every block on its surface, inside the view, whole, readable, no two blocks on one part of the screen, no word up twice, every cue within 0.75 s of its line (the mean is 0.03 s), and four of five cues or more shown. **The stand-in levels are not the game's levels, and this does not use the game's renderer or font.** |
| PASS | Version numbers agree | assembly, `PluginVersion`, user agent and `scripts/check.ps1` are 1.46.0 |

## One double-click install and uninstall, 1.44.0

The release zip carries INSTALL.bat, UNINSTALL.bat, Install.ps1, Uninstall.ps1, FindGame.ps1 and START-HERE.txt. INSTALL.bat calls Windows PowerShell with -NoProfile -ExecutionPolicy Bypass -File, works from a folder with spaces, accepts a dragged game folder and ends with pause. The installer finds the game from a dragged folder, the folder it sits in, or the Steam registry and libraryfolders.vdf; it refuses before changing anything when winhttp.dll or BepInEx\core is missing, with one FAIL line naming the missing item and saying to install BepInEx 5 first. UNINSTALL.bat replays the saved backups newest to oldest, removes the files and empty folders the installers added, removes the backup folders and lists each item as Removed or Restored.

PASS  Setup test: 100 checks passed, 0 failed: the real Install.ps1 ran twice in a row on a fake game folder with spaces, then Uninstall.ps1; a second install/uninstall round followed. Every file and folder was hashed before and after, the installed tree after install 2 matched install 1, and uninstall restored the exact starting folder. Both scripts also refused folders missing winhttp.dll or BepInEx\core and changed nothing. The wrappers were checked as text for CRLF, the flag call, the drag argument and pause; **Windows did not run the .bat files in this workspace.**

## The direct Windows media read

The first route is the Windows media session (WinRT GlobalSystemMediaTransportControls):
title, artist, album, playback status, position when reported, and the source app.
The plugin tries WinRT in C#; if the runtime cannot read the WinRT object, it starts
`MediaWatcher.ps1`, which reads the same session and writes `nowplaying.txt`.
The script route is proved live in the table above. The fallback is the browser or
player window title (` - YouTube`, ` ▶ `, ` | Spotify` stripped); the audio tap is
skipped because loopback capture is heavy and mixes the game's own sound with the
music. `SourceCheck.exe` (from `tools/SourceCheck`, in the release zip) prints one
line per second with app, title, artist, position, route, lyric file and fit, exits
after 30 s and saves `sourcecheck.txt`. It compiles with 0 warnings here; running it
needs Windows and a player. See `docs/source-routes.md`.

## The headless flight test, 1.29.0

The placement and paint code is not only unit tested. `src/LiftoffLyrics.Sim` compiles
the same files the plugin ships (`SurfaceSearch`, `PlacementChoice`, `SurfaceFit`,`PhrasePlan`,
`PlacedCues`, `WordQueue`) and drives them with a stand-in ray world, so the shipped
search, fit and cue-split code runs without the game:

- Five stand-in levels: a shop with close walls and a doorway, a warehouse with pillars and
  crates, a wall that curves (a 300 degree cylinder), a corner that forces a turn, and a
  9 m corridor with eight pairs of poles.
- A drone camera on a fixed path in each level, at flight speed, turning as it goes.
- A 36-line song, 3 s per line, with a cue every few words.
- Ten checks per level, 50 in all: every block stands on the surface the ray hit; no block
  is cut by the edge of the view (3% or less); no block is seen edge-on; the smallest letter
  is at least 18 px high at 1080p; no two blocks share part of the screen; no word is up
  twice and no cue is counted twice; every cue lands within 0.75 s of its line; at least 80%
  of the cues are shown; at least 6 blocks are placed; and 80% or more of the scans find a
  surface in front of the drone.

This round changed the paint path because of what the test showed:

- One page is one sung line. A page that ran into the next line put those words up early
  and took them down again at the line change.
- A line is painted once. The old code repainted a line after the drone passed it, which is
  what showed the same words twice, late, on another wall.
- Words leave the queue only after a surface is accepted. Before, a refused wall took the
  words with it and the rest of the line was lost.
- At a line change the queue skips to the new line. Before, it started the line again and
  refused its first words for ever as already up.

**What it cannot prove:** the game's own renderer, font and materials; the real level
geometry; head comfort in VR; and the timing of the real audio clock. It proves where and
when the plugin asks for words, and that the numbers hold in a moving view.

## The pictures

Drawn from the same numbers the plugin uses (placement, fitting, angle, colour,
preset sizes) by a Python renderer, with a stand-in level and a stand-in font.
**They are not game screenshots.**

![A wall close up](docs/preview/wall-closeup.png)

![A gate at 25 m/s](docs/preview/gate-at-speed.png)

![The Large preset](docs/preview/large-preset.png)

![The neon style on a wall](docs/preview/neon-wall.png)

![The neon style on the gates](docs/preview/neon-gates.png)

![The neon style in a dark room](docs/preview/neon-night.png)

![Placement around a gate and a wall](docs/preview/neon-placement.png)
![Style 1: Block](docs/preview/style-block.png)

![Style 2: Neon](docs/preview/neon-style.png)

![Style 3: LED](docs/preview/neon-led.png)

![The glow of a sign on the floor under it](docs/preview/neon-reflection.png)

![A phrase with its first cue up and the second arriving](docs/preview/neon-cue-first.png)

![The same phrase one cue later, complete](docs/preview/neon-cue-complete.png)

![The split highlight, first word lit](docs/preview/highlight-dim.png)

![The split highlight, half lit](docs/preview/highlight-half.png)

![The split highlight, all lit](docs/preview/highlight-all.png)

![The letter glow and the three colour effects](docs/preview/text-effects.png)

The three highlight pictures show the two separate objects: the whole phrase as a dim
base, and the fully sung words as a second sign 12 mm in front of it.

The three style pictures, the glow picture, and the two cue-build pictures share one wall,
one camera and one light: a fair comparison of the styles, a close look at the glow, and
the same phrase before and after its second cue. The text-effects picture shows the letter
glow and the three optional colours, with its numbers read from `TextFx.cs`. The
positions of signs, words and patches are drawn, as in every picture on this page.

## Tap sync and the per-song look, 1.12.2

Tap sync is off until he turns it on: the first press of the tap key starts listening and
says so in the log. After that, one press on the beat of a line moves the words to match.
A press more than 0.9 s from every cue start is ignored, several presses are averaged into
one shift, and the shift replaces the F5/F12 offset for that song. It is saved with the
song, and Ctrl with the tap key forgets it.

The song's look works the same way: the first time he changes the style (F6) or the line
colour (Shift+Numpad 4) with a song playing, both are saved to `Songs.txt` for that song. The
next time the song plays it comes back as he left it; other songs stay on the normal look.

| tap sync | value |
| --- | --- |
| window around a cue start | 0.9 s either side |
| cue starts a press can land on | the current line and the two either side |
| collecting them for one press | 0.8 us |
| writing the per-song file | 92.1 us, once per change, never on a frame |

The unit tests cover a tap slightly late moving the words later, a tap far from any cue
being ignored, taps averaging, a second song starting clean, and clearing returning to
zero.

## The first-run report, 1.29.0

The plugin writes `report.txt` next to itself on the first frame, then once a second
for the first ten seconds, then only when a line changes. Its items include BepInEx, the
plugin, the game and Unity version, the text library, the words, the keys, the style
shader, bloom, the media route, the song, the lines, their source, the length fit, the
cue and its time, the split count, the preset, the style, the highlight, the cue rules,
the dwell, tap sync, the config, one PASS or NOT FOUND line per hook, one PASS or FAIL
line per optional part, any fault and the fault stack, then a rollback line. A value the
plugin had to put back shows as a FAIL on the Config line, with both the value it read
and the value it used.

**The report has never been seen in a real game.** The unit tests check its lines, its
schedule, the fault guard, the optional parts, the hook self-check and the config
fallback, and nothing more. `docs/safety.md` lists every wrapped part in plain words.

## Safe lyrics and optional parts, 1.39.0

Every part is wrapped on its own: start, update, keys, Harmony patches, camera, media
reader, song file player, song poll, shader path, lyric library, lookup, neon, on-screen
text, wall paint, words place, gate words, panel, flat panel, presets, cost meter, failsafe
timer, load self-test, report and shutdown. A throw or a missing thing writes one clear line to the log,
to `report.txt` and to the Numpad 5 panel, then turns only that part off for the run. The
game and the other parts keep working; the step order continues in the same frame. The
unit tests and E2E force each of the 26 parts to throw, one at a time, and prove the
other parts and the paint step still run.

Harmony hooks are optional and all-or-nothing. The hook self-check looks for each target
by reflection at load and logs PASS or NOT FOUND even when patching is skipped. If a
target is missing or a patch throws, all patches are removed and the polling path reads
the camera from Camera.main in Update and the song from the media session on its own
thread. If a song is detected and no piece is drawn within 30 s, the failsafe shows one
large on-screen line with the single reason, stops loud retries, and writes a one-page
diagnosis to `liftofflyrics-report.txt` and `liftofflyrics-state.json`. See `docs/hooks.md`.

The lookup is robust in the same way. Every named line set is written to `Songs` with
its record length, the track length and the source. A second run reads those files and
does not use the network for that song. A set within 3 s of the track length is preferred.
When no set fits, the closest name match is used anyway (since 1.46.0) so the current line
still shows; the panel and report name the track, the source and the lengths found, and
Numpad 6 cycles the named sets. The tests cover the cache files, the source and length tags, the fit check
and the safe-mode line; the game run is still needed to see the panel.

## The words are never silent, 1.29.0

A surface the words can use is anything drawn where the ray lands: a Renderer above
the collider, or a Unity Terrain, whose ground has a collider and no Renderer. The old
rule asked for a Renderer and threw the ground away. The test is the hit normal: a
floor, a wall and a gate all pass when they face the drone within 70 degrees, and the
score still prefers the square one. The search window is 0.8 m to 55 m by default (the config can still shorten it), and a surface
a metre ahead is no longer thrown away as 'behind'.

When half a second passes with a cue up and no surface, the words wait in the queue.
There is no plate in the air any more: the line shows on the next surface the drone can
see, and a line with nowhere to go is held, not put in front of the eye. **The words have
not been seen in a real game.** The wait, the next surface and the log line are unit
tested; how the wait reads at speed is for a frame of play to say.

## The corner panel and the settings menu, 1.29.0

Both are drawn with Unity's own immediate-mode GUI: no font asset, no object in the
scene, so the panel still shows when the text library cannot make a word. It lists the
version, whether the update loop runs, the text route, the media route, the song, the
lyric lines, the cue and its time, and every FAIL line in red. It opens by itself when
anything failed, fades after ten seconds when nothing is wrong, and Numpad 5 shows it.

The settings menu opens with Numpad 0 and lists nineteen settings, one value and one key
each. Numpad 8 and 7 move, Numpad + changes, Numpad 0 or 9 closes and saves the config.
The lines and the FAIL marking are unit tested. **The panel and the menu have not been
seen in a real game, and no run has read a key press from the game yet.**

## The audio question, 1.12.2

Lyrical listens to the music because the music plays inside the game. In Liftoff the music
plays in a browser or a player outside the game, so the plugin never gets a sample of it.
The scan below reads the game's own files and reports what its audio path is:

```
game: T:\SteamLibrary\steamapps\common\Liftoff Micro Drones
player: T:\SteamLibrary\steamapps\common\Liftoff Micro Drones\UnityPlayer.dll
player audio strings: none found
  fmod: found
  AkSoundEngine: not found
  XAudio2: not found
  DirectSoundCreate: found
  dsound: found
managed folder: found
  UnityEngine.AudioModule.dll: found
  UnityEngine.Audio.dll: not found
  audio module members: AudioListener, AudioSource

RESULT: the game mixes its own sound inside Unity (UnityPlayer's built-in audio),
so its audio path only ever sees sounds it plays itself. Another app's output is
not in that mixer. To hear it, a plugin would have to open a Windows capture device
of its own (WASAPI loopback or Stereo Mix), which is a separate audio client, not
the game's audio path. That route is possible in principle and is not built here.
```

The answer: the game mixes its own sound inside Unity, and that mixer only ever holds
sounds the game plays itself. No other program's output is in it, and the game opens no
capture device. Audio listening inside the plugin could therefore never hear his music, so
it is not built. Tap sync is the version of the idea that works without a sample.

## Cues: a phrase that builds, 1.10.0

A lyric line is cut into cues of at most 3 words and 15 characters, never across a line
break. The surface that takes the line shows the phrase as it builds: each cue lands in its
place, the words already up keep their left edge and their top row, and the phrase stays up
while the rest arrives. Cue times are the line's own start and end, shared out by the
characters before each cue, so a cue lands near the moment it is sung even when the file has
no word timing.

| what | value |
| --- | --- |
| words per cue | at most 3 |
| characters per cue | at most 15, spaces counted |
| cues per line, the eight benchmark lines | 2.5 |
| longest cue in those lines | 14 characters |
| plan a line into cues, and every step's width | 2.9 us |
| shortest time a piece stays | 1.2 s |
| longest time a piece stays | 4.0 s |

Two placement ideas come from the same reference. Two pieces never share the same part of
the screen: the four corners of the piece that would be painted are projected, and a piece
whose box overlaps a live one is skipped. The dwell is measured, not guessed: the arrival
rate over the last four seconds and the free room on the wall decide a shortest stay,
between 1.2 s when pieces arrive faster than two a second or the wall is full and 4.0 s when
there is room. Only when the wall is full may an older piece go, and only one that has been
up long enough and belongs to another line.

What was not taken from it is written down in `docs/reference-lyrical.md`, with the
numbers of both mods.

## The word highlight, 1.29.0

Every word of a phrase keeps its own start time: the line's start and end, shared out by
the characters before the word. The highlight is two separate objects. The base holds
the whole piece, dim. A second object holds the words the song has reached, at full
material colour, 12 mm in front of the base. No shader has to read a vertex colour, so a
shader that ignores one cannot make the highlight disappear. The bright object is one
per piece. It moves by one character every 0.12 s inside the sung word, not by a whole
word: `PhrasePlan.BrightCharsAt`.

The same split covers the three places words appear. Wall pieces use it in Neon, LED and
Block. A gate and the on-screen line move the bright layer letter by letter. In Block and on the
screen the unsung words become spaces, so the bright text keeps the dim layout. In
Neon and LED the bright sign is planned on the full column or phrase and only leaves
out the glyphs of unsung words, so no row moves.

The first piece painted writes one line into `report.txt` and the corner panel:
`HIGHLIGHT: split layers - Neon base <material> (<shader>), bright <material> (<shader>)`.
The panel carries the short form, `HIGHLIGHT: split layers`, then one line for the base
material and shader and one for the bright layer.

The test panel (Numpad *) shows the split without a song: one piece with the first word
lit, then half, then all, three seconds each. It is drawn on the monitor, so it checks the
look at a glance and cannot prove what the game shader does.

The three preview pictures `highlight-dim.png`, `highlight-half.png` and
`highlight-all.png` show the dim base with one word, half the words and every word on
the bright layer. They are drawn from the plugin's own word times and sign geometry, not
captured in the game. **The split has not been seen in a real game.** Its layout helpers
and masks are unit tested; the Unity objects and how the 12 mm gap reads at speed are not.

## Quality presets, 1.29.0

Low, Normal and High set four costs together: the pieces that may be up (8, 14 or 20),
the halo texture (128, 128 or 256), the halo strength (0.70, 1.00 or 1.30) and the write
speed (0.20, 0.12 or 0.08 s per character). The corner panel says which one is active.
The measured cost of each is in `PERFORMANCE.md`, from the bench run at each piece cap.

## The halo, 1.29.0

The outer halo is one small texture, filled in code at load. In the ring outside the
letter, its alpha is `0.72 * (1 - x)^p + 0.28 * (1 - x)^(3p + 2)` at every texel, with the same
0.14 * 5 letter-height reach. The texture is empty inside the letter, so an open counter
stays clear; the ring starts at the letter's edge. One quad per letter draws before the
glass, so the letter keeps its crisp edge. `NeonShaders.HaloTexture` tries
the built-in alpha shaders in order; `report.txt` and the panel say
`HALO: texture 256, shader <name>`. If none is found, the 1.25.0 stack is used and the
line says `copies <n>, no texture shader`. The bench puts the texture's draws and
triangles against the 8-copy path at High in `PERFORMANCE.md`.

A soft shadow is three dark copies of the glass at small offsets, in one mesh and one
draw. The depth copy is one more dark copy 1.4% of the cap height behind the glass. Both
are geometry, no shader compile. **Neither has been seen in a real game.**

## Letter glow and colour effects, 1.29.0

The built-in path is the default: TextMeshPro plus eight halo layers, with no Unity build
and no bundle. The layers carry the reference curve, reach 1.4 letter heights, p 4.45 and
the fade window; `report.txt` and the panel each have a short `Shader: built-in` line.
If the optional bundle exists and the setting is on, the mod uses `Shader: bundle`; it
switches both ways at runtime. A missing bundle stays on `Shader: built-in`. **The layers
have not been seen in the game.** They compile against the real TextMeshPro assembly;
`docs/look-parity.md` measures both paths without Windows.

Three colour effects are off by default and reachable from the configuration file and the
settings menu: a top-down gradient (1.30 at the top, 0.62 at the bottom), a 0.06 hue step
per letter, and a slow cycle of one turn in 12.5 s. They use vertex colours and material
colour only. The bright highlight layer uses a separate material with glow off and is
never given them, so it stays one flat colour.
The bench puts the letter glow at 0 extra draws against 1 for the Neon ring in
`PERFORMANCE.md`; the letter glow is the default for painted text when the material
supports it.

## The custom shader bundle, 1.29.0

The optional shader path is a ShaderLab/HLSL file in `unity-shader/` plus a Unity 2022.3
editor menu item that writes `LiftoffLyricsShaders.bundle`. The shader has a four-stop
scrolling gradient, inner and outer glow and a distance-field bevel, all from the TMP font
atlas. Its numbers and source lines are comments in the file. The loader checks the bundle
beside the DLL, names the shader exactly, and otherwise keeps the built-in eight-layer halo
and writes the reason to `report.txt` and the panel. The no-bundle, bad-bundle, good-stub, wrong-name and
off cases are unit tested. **The shader has not been compiled or opened in Unity here:** this
machine has no Unity editor, no game and no Windows. The three-step build is unverified.

## The five effects, 1.29.0

1. **Halo per letter.** The outer halo is now the generated texture; the 2, 4 or 8
   copies remain as the fallback. The base inner halo is still one mesh around each
   glyph. The numbers are in `HaloTexturePlan.cs` and `GlowStack.cs`, each beside
   the reference line it came from.
2. **Halo falloff.** `HaloReference` and `HaloTexturePlan` use the reference shader, not a new curve:
   `0.72 * (1 - x)^p + 0.28 * (1 - x)^(3p + 2)`, with `p = 1.3 + (falloff - 1) * 0.35`
   and `k = min(0.55 / 14 * strength / 5, 0.5)`. The inner width is 0, and the outer
   width is `glow_size * 0.14` letter heights (0.7 at the default size 5, 1.4 at the
   screen preset's size 10). The unit tests check each constant.
3. **Occlusion.** A blocked piece uses its clear share and `SurfacePainter.PlaceRest` puts
   the rest further along the same wall in a second piece. A piece splits at most twice;
   the first-run report has a `Splits` line: `piece 1: 0, piece 2: 1`.
4. **Per-letter timing.** The dim base writes one character every 0.12 s at Normal;
   `PhrasePlan.ShownCharsAt` and `BrightCharsAt` are unit tested. The design is still two
   objects, one dim base and one bright layer.
5. **F6.** `Settings.StyleFallbackKey = KeyCode.F6` is read beside the saved style key, so
   F6 always cycles Block, Neon, LED and Off, even when the saved key is Numpad 4. Shift
   with it still changes the line colour. The cycle and the source binding are tested.

## The first run, 1.29.0

`scripts/first-run.ps1` finds the game folder, copies the built DLL, `NeonGlyphs.txt`
and `MediaWatcher.ps1`, then prints the version it wrote, the three keys to press
(Numpad 1, Numpad 5, Numpad 0) and where `report.txt` lands. **The script has not been
run here:** this machine has no game and no Windows. PowerShell 7.4.6 parsed it with no
error, but the copy step was not run.

## The third style: a LED board, 1.9.0

A flat rectangular board with a grid of lit dots, as on a roadside matrix sign. The dots come
from the same stroke table as the neon letters: seven dots per cap height, a dot lit when its
centre is within 0.62 dot widths of a stroke. Seven dots per cap height is the classic 5x7
sign grid, so A, S and 8 keep their gaps. A board is a panel, a frame, two wall brackets (or a
top bar on a gate) and up to 2400 dots, fixed in the world and never scrolled.

## The glow on what is near a sign, 1.9.0

Fourteen points of the glass send rays down and, from the middle of the sign, to both sides.
Every hit becomes one flat patch of glow: dim, stretched away from the wall, faded with the
distance the light travelled and with the angle of the surface. The patch sits 12 mm off the
surface it hit, so a level floor and uneven ground both work, and it follows the slope it
landed on. It is ordinary depth-tested geometry, so a wall between the eye and the patch hides
it. No reflection probe is used or created; the game's own probes are left alone.

## Day and night, 1.9.0

The switch is the room's own light, read from `RenderSettings` (ambient colour and intensity,
the sun), not from a clock. In a bright room the glass is lifted to 2.10x and the halo shrinks
to 1.35x at 0.06 alpha, so the tube reads as a lit sign; in a dark room the glass drops to
1.30x and the halo opens to 2.20x at 0.42 alpha. An LED board runs at 2.35x by day and 1.55x by
night, because a lit dot stays loud in daylight.

## The light of the game's own levels, 1.9.0

The switch between day and night is his own level's light, so the scan looks for the light
settings in the game's files:

```
catalog: 4079847 bytes
bundles: 494
bundles scanned: 494
level-like names found: 89
   Assets/MicroDroneTrackitems
   BuildingBlocksTrackItems
   Environment
   EnvironmentContainer
   EnvironmentDatalF,
   EnvironmentTag
   Environments
   I2LanguagesTrackBuilder
   I2LanguagesTrackBuilder.asset
   LevelWalls01.mat
   Liftoff.TrackBuilder
   Liftoff.TrackBuilder.UI.PropertiesWindowBuilder
marker ReflectionProbe x 8 first in 1d857d3ce21c18b7f677c9a77a4f2130.bundle
RESULT: the only markers found are inside compiled shaders (constant buffer names),
        not level light settings. The plugin reads RenderSettings.ambientLight, the sun
        and the nearest Light objects at run time.
```

The levels are binary scenes inside hundreds of addressable bundles, and the light values are
not readable there. What the plugin uses instead is what a level hands it at run time:
`RenderSettings.ambientLight` with its intensity, the sun, and the nearest lights.

## Placement, 1.8.0

A surface is picked by what he can read while flying, not by distance alone: how square
it is to the flight line, how much of the block has nothing in front of it, how near the
preset's aim distance it is, and whether the last line already sits on it. A line whose
only surface is behind the drone is held, not shown at the edge of the view.

| preset | a line aims this far ahead | least gap past the last line | reading rhythm |
| --- | --- | --- | --- |
| Small | 4.5 m | 3.0 m | 0.30 s at 15 m/s |
| Medium | 6.0 m | 4.0 m | 0.40 s at 15 m/s |
| Large | 8.0 m | 5.5 m | 0.53 s at 15 m/s |

The unit tests cover a surface behind the drone, two lines that would collide on one wall,
a block hidden by another object, a block at the edge of the view, and the preset rhythm.

## The neon style

Every letter is bent from tubes in `src/LiftoffLyrics/NeonGlyphs.txt`: straight bars,
L bends and single curves, the shapes a neon shop uses. A neon sign is two meshes - glass
and halo - with no backing plate, no standoff and no cable stub. A LED board is a lit dot
grid on a flat panel with a frame and brackets. The glyph tubes are cached and reused by
every sign and every preset.

Shaders cannot be compiled at run time and this mod adds no package, so the style uses
shaders the game already ships, including the halo texture's alpha shader. The check
above reads the game's own asset files and reports which ones it found;
`tools/check-neon-shaders.py` prints the full list.

## Not covered

1. **Nothing ran in Liftoff.** No Unity engine call, no render, no frame of play, no
   headset, no XR call. The build, the load check and the shader scan read the game's
   files; they do not run them.
2. **Unity's Mono was not the runtime under test.** The direct media read was tested on
   .NET Framework, where it fails; the script route was tested on PowerShell, where it
   works. What the game does at start-up is still unknown until it runs.
3. **Keys and panels were not run:** F2 presets, F3 flat panel, the VR off-switch, the
   on-screen view. They are Unity `Input`/`OnGUI` code.
4. **The outline was checked by name, not by eye.** The names exist in the game's
   shaders; that the outline draws as intended needs a frame of play.
5. **Performance in the game is not measured.** PERFORMANCE.md numbers come from the
   bench project. Building a sign in Unity (mesh upload) and drawing it are not in there.
6. **The neon glow was not seen in the game.** The bloom pass, the halo width and the
   scene light reading are Unity code; the bench and the pictures use the same numbers,
   not the same renderer.
7. **The pictures are drawings.** The level is flat panels, the letters come from the
   plugin's own stroke table, and light and haze are rules of thumb.
8. **The placement rules were not flown.** They are unit tests on plain numbers; whether
   the held line feels right at speed is for a run in the game to say.
9. **The junction fix was checked as geometry, not in a headset.** The tests count joined
   ends and the narrowed rings, and the picture shows the tubes; how the glass reads at
   headset resolution is still unknown.
10. **The glow patches were not seen in the game.** The planner and the mesh are tested and
    drawn; how they sit on a real level's floor, and how strong they read under bloom, needs a
    frame of play.
11. **The day and night switch was not seen in the game.** The rule is unit tested and the
    level light is read at run time; what a bright room of his own looks like on the glass is
    unknown until it runs.
12. **The cues were not seen in the game, and no picture shows a half-built phrase.** The
    split, the times, the growing sign and the gate columns are unit tested on plain numbers;
    whether a phrase arriving word by word reads well while flying is for a run to say.
13. **The on-screen box test and the dwell were not flown.** They are unit tested on plain
    boxes and rates. A skipped surface and a retired piece feel different at speed.
14. **Tap sync was not tapped in a headset.** The window, the average, the saving and the
    clearing are unit tested, but a press with a key in flight has not been tried, and no
    measurement exists of how well one tap lines a song up.
15. **The per-song look was not seen in the game.** The file is read and written by the
    unit tests; that a song returns with its own sign and colour needs a play-through.
16. **The VR guards were measured headless.** The 64 mm stereo projection, near-plane
    clearance, 0.50-0.30 m comfort fade and 0.08 s scan smoothing are proved on Core numbers;
    the game's real stereo camera, near clip plane, head tracking and headset comfort need a run in VR.
17. **The game assemblies were not here, so the hooks are checked on the Unity reference
    set only.** The real Liftoff assemblies are not in this workspace; the load-time
    reflection self-check runs on whatever is loaded on the PC and writes PASS or NOT
    FOUND for each hook. The least sure hook is camera-pre-render (UnityEngine.Camera.
    FireOnPreRender); the exact line that says it is missing is: NOT FOUND  Hook
    camera-pre-render: UnityEngine.CoreModule / UnityEngine.Camera / FireOnPreRender / static
    void FireOnPreRender(UnityEngine.Camera) was not found in loaded assemblies (<detail>).
    Source: Unity 2021.3 ref + reference mod draw

## The next step on the PC

```
BUILD_AND_INSTALL.bat
```

Then start the game and watch `BepInEx\LogOutput.log` for four lines:
`Text: TextMeshPro`, `Media: ...`, `Song: ...` and `Lyrics: ... lines.`
After that, `scripts\check.bat` reads the installed copy and prints PASS or FAIL per item.
