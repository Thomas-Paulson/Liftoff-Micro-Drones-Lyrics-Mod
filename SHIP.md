# Liftoff Lyrics 1.66.0 - ship notes

## What the mod does

It shows the song lyrics as 3D signs fixed on walls and other surfaces in the game world.
It follows the song time from a local file or the Windows media session and paints each word as it is sung.
It also draws an on-screen line, midair gate words and a song picker, and every word stays fixed once placed.

## Install (exact steps)

1. Install BepInEx 5.4 in your Liftoff: Micro Drones game folder, if it is not there yet.
2. Unzip `LiftoffLyrics-1.66.0.zip` into a folder. Keep your existing `Music` and `lyrics` folders.
3. Copy `BepInEx\plugins\LiftoffLyrics` from the zip into `<game folder>\BepInEx\plugins\`. Copy only the zip files; the zip has no songs or lyric files, so existing `Music` and `lyrics` files stay.
4. Check the DLL is at `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll`.
5. Keep `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt` and `MediaWatcher.ps1` next to the DLL.
6. Start the game. Press `Numpad 1` if the words are off.

## How to start a song

- **Music in the game folder:** put a song file (`.ogg`, `.wav` or `.mp3`) in the `Song folder` (default `BepInEx\plugins\LiftoffLyrics\Music`) and its matching `.lrc` file in the `Lyrics folder` (default `lyrics`) or beside the song with the same name. Set both folders in section `7 - Lyrics` to use your own folders or one shared folder. Press `Numpad -` to play or pause it, or pick it from the menu on `Numpad 0` / the song picker on `F8`. Music never starts by itself when the game loads.
- **External player:** play a song on YouTube, YouTube Music, Spotify, VLC or any player that reports to Windows. The mod reads the Windows media session and looks up a timed `.lrc` file, or press `Numpad 6` for the next lyric set or file.
- Words show with no key press after a song starts. Press `Numpad 1` to turn wall words on or off.

## Main keys

| Key | Action |
| --- | --- |
| `Numpad 1` | Wall words on or off |
| `Numpad 2` | On-screen words on or off |
| `Numpad 3` | Midair gate words on or off |
| `F6` / `Numpad 4` | Next style: Neon, Channel, LED, Block, Off |
| `F8` | Song picker |
| `F7` | Write the fault report and stage cost file |
| `F9` | Placement debug overlay with stage costs and budget |
| `F10` | Placement self-test screen; `Numpad Enter` saves the result |
| `Numpad 5` | Diagnostic corner panel |
| `Numpad 6` | Next lyric set or file; long press fetches fresh lyrics online |
| `Numpad 7` / `Numpad 8` | Words 100 ms earlier / later |
| `Numpad 9` | Forget the timing for this song |
| `Numpad -` | Play or pause the local song (or start from 0:00) |
| `Numpad +` | This song starts now |
| `Numpad 0` | Settings menu |
| `Numpad =` | All words off and on, with the cost meter |
| `Numpad .` | Run the 12 second demo proof |
| `F1` | Tap the beat |

## Proven offline with numbers

- Offline suite on a clean build: **3066 checks, 0 failed**.
- Placement: letter fit error **0.000 mm**, glass overhang **11.196 mm** (bar at most 15 mm), curve tilt **1.78 degrees** at an 8 degree bend, word gap **500.0 mm** (490 mm pair rejected), line spread **2.13 m** over 6 words and 3 rows, fade in **23 frames** at 90 fps.
- Look: Normal `HELLO` word tube **2480 triangles**, whole sign **2600 triangles** (bars: at most 2600 tube, at most 4000 whole sign).
- Folders: default `Song folder` **Music**, default `Lyrics folder` **lyrics**; both accept a folder name or full path; one shared folder is scanned **once**; separate folders and lyrics beside songs are found; installer keeps existing songs and lyrics. **3066 checks, 0 failed**.
- Smooth under hitches: every frame step is clamped to **0.5 s**; a step over **0.1 s** pauses the line fade and word fade for that frame. Fade and word timing use real cue time, but shown fade progress moves at most **0.05** per frame. At 90/72/60 fps and with a forced **0.4 s** hitch mid word fade: largest fade step **0.0500** (limit 0.05), largest position change **0.000000 m**, worst frame **0.0110 ms** (budget 0.5 ms); the line reads fully after the hitch and fades out on time.
- Catch up: if the oldest waiting line is more than **1.5 s** behind its cue it is dropped, until the oldest is within 1.5 s. Only stale lines are dropped; the line currently due is never dropped. The limit is the `Line catch up (s)` setting, range **0.5 to 3.0 s**, default **1.5 s**. Re-run of the 4 minute dense soak at 90 fps: **21600 frames, 350 lines, 294 started, 56 stale dropped**, longest queue wait **1.500 s** (limit 1.5 s plus one gate), **0** spot changes, **0** overlap frames, **0** frames with more than one line fading in, worst frame **0.1076 ms** (budget 0.5 ms). F10 self-test file lists the five smoothness numbers and the catch up limit.
- Calm arrival: each word fades in over **0.12 s** at its sung time; line gate is **0.6 s**, in order; stale lines only drop under the catch up rule.
- Line takeover: a new line never lands on the fading line; the blocked spot is rejected as `over fading line`. If no clean spot is free the old line fades over **0.35 s**; the new line waits and is never dropped or shrunk. Fast turn: spot chosen once, line stays put, next line uses the new view. Wrap fade skew **0.000 s** (limit 0.05 s). 30 s soak at 90 fps: **2700 frames, 600 spawns, 600 placed, 0 spot changes, 0 overlap frames, 0 dropped lines**, worst frame **0.1215 ms** (budget 0.5 ms).
- Smooth spawn: one line spot picked once, **0** spot changes per line, largest per-frame position change **0.000000 m**, largest angle change **0.0000 deg**, fade-in **0.25 s**, spawn frame **0.0213 ms** (budget 0.5 ms). Reject list: behind, in face, cut by wall edge, off view (>60 deg); chosen spot **10.2 deg** from view centre vs side spot **44.3 deg**; when the camera turns away the line stays in place and fades out.
- Reading comfort: a line holds until the next cue and fades in **1.2 s**; a 5-word long line breaks at `steady` into **3.65 m + 3.36 m** parts at the same **0.35 m** cap, both parts place and a narrow spot that would shrink is refused; the bright word moves with the timing and the off toggle keeps the line even; skip clears old words, queue and ghost once with no double fade. Frame times: hold/fade **0.0003 ms**, long-line break and both parts **0.1046 ms**, bright word **0.0001 ms**, skip **0.0142 ms** (budget 0.5 ms).
- Song picker: **9 visible rows**, closed guard **0.000078 ms** per frame (bar at most 0.001 ms), **0** file or mesh calls per draw. With **520 songs**, one frame is open **0.188 ms**, scroll **0.003 ms**, typing to search **0.037 ms** and select **0.029 ms** (p99 0.270 / 0.011 / 0.201 / 0.088 ms; budget 0.5 ms). Search finds by title and artist; the last **10** played songs sit at the top and survive a restart.
- Performance: warm word build **Low 0.088 ms, Normal 0.128 ms, High 0.133 ms** (stated 0.15 / 0.25 / 0.30 ms). Whole-mod stage model **0.28 / 0.38 / 0.43 ms** (cap 0.50 ms average, 1.00 ms worst).
- Stability: fake 2 hour run at 90 fps peak **360 meshes, 268 materials, 3 textures, 180 prediction cells, 12 queued words** (caps 1024 / 512 / 32 / 20000 / 256); shutdown counts **0 / 0 / 0 / 0 / 0**; result **PASS**.
- ZIP check: DLL inside the zip is byte equal to the built DLL.
- Full details are in `docs/QUALITY.md`; raw output is `testout/quality.txt`.

## Still needs your PC and headset

- Run `TEST-SHEET.md` in the game (about 10 minutes, 17 ordered checks, one pass or fail box and key per line).
- Check the real look in the headset: Neon glass tubes, gas core, backing plate, shadow and glow; style changes on `F6`; stereo and fast head turn without drift.
- Check real placement on walls, curves and cluttered surfaces; line wrapping, gaps and fade in game.
- Check reading comfort in the headset: a line holds until the next cue and fades over 1.2 s; a long line breaks at a word and the second part appears on the next clear spot at the same size; the current word is a little brighter and moves with the timing; `Bright current word` off keeps the line even; skip leaves no ghost or double fade.
- Check smooth spawn in the headset: a line appears once in one spot and fades in place over 0.25 s; no flicker between two spots; no line behind you, in your face, cut by a wall edge, or more than 60 degrees off where you look; turn your head away and the line stays where it is and fades out without jumping.
- Check line takeover in the headset: a new line never lands on the old fading line; if the old line is in the way it fades faster over 0.35 s and the new line appears at the same size; turn your head fast and the line already up stays put, with only the next line using the new view; both wrap parts of a long line fade in together.
- Check hitches in the headset: at 90, 72 and 60 fps, and with a dropped frame or a short hitch mid-fade, words still fade in smoothly without a pop or a position jump; the line still reads fully after the hitch and fades out on time.
- Check calm arrival and catch up in the headset: each word fades in over 0.12 s at its own cue, in order; two fast-cued lines start at least 0.6 s apart, in order; stale lines more than 1.5 s late drop and the line currently due stays; `F10` then `Numpad Enter` writes the self-test file with the five smoothness numbers and the catch up limit.
- Check the folders in the game: existing songs and lyrics survive an install over an old version; set a custom `Song folder` and `Lyrics folder` or set both to one folder, and check songs load and lyrics show.
- Check the real audio source (YouTube, Spotify or VLC), the song picker with your `Song folder`, and the `Numpad` keys in VR. With a big library, check open, scroll, type search, select and that the last 10 songs sit at the top after a restart.
- Check frame time and the `Stage budget` on your PC and headset with `F9`, and `F7` report output.
- Check pause, seek, song change, map change and exit on your game and maps: old words clear and no error is logged twice.

The offline suite does not run Unity, the game, audio, or the headset.
