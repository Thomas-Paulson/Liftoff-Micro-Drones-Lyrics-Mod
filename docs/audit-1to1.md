# 1:1 audit - Liftoff Lyrics 1.29.0 against Lyrical 2.1.0

Reference: `testout/lyrical-ref/plugin/main.lua` (the request's `lyrical-main.lua`) and
`testout/lyrical-ref/plugin/lyrics.lua`, both from Lyrical 2.1.0. Only these files were read;
this machine has no Unity editor, game, headset or Windows, so no visual or runtime claim is made.

This audit is about the rules that change what a player sees. Each row names the reference line,
what our code does now, and whether the behaviour is the same. "Fixed" means the difference was
code-only and changed in 1.29.0. "Left" means it is a structural or visual feature, not a small
rule change; the reason is given.

## Pieces, views and reach

| Rule | Reference | 1.29.0 | Same or different |
| --- | --- | --- | --- |
| Cue size | At most 3 words and about 15 characters (`lyrics.lua:8-9`, `M.cues` 217-268) | `PieceRules.MaxWords=3`, `MaxChars=15`, `CueSheet.Build` (`Pieces.cs:14-17`, `Cueing.cs:55-90`) | **Same** |
| Pieces up | 14, 20 when the shader has room, 8 when strained (`main.lua:2636`, `2928-2930`) | Quality Low 8, Normal 14, High 20 (`WordHighlight.cs:126-154`); `MaxActiveSurfaces` (`Pieces.cs:20`) | **Same numbers.** The trigger differs: the reference measures shader room and CPU strain; we use the player's quality preset. This is a deliberate cost control, not a timing rule. |
| What a piece is | One cue is one live piece (`main.lua:1780-1789`, `place_next` 2782-2886) | One `PaintPatch` holds a page of a line, often several cues, and reveals them by cue time (`SurfacePainter.AddPatch` 1027-1090) | **Different structure.** The cap counts objects, so 14 of our pages can contain more than 14 reference pieces. Splitting a page into one object per cue is a change to the placement/page model, not a line-level fix. Left, reason below. |
| How far the view search reaches | Dynamic near `max(3.5, 3.5 + speed*0.7)` capped at 16, far `max(55, near+10)` (`main.lua:1911-1912`); air 11-26 (`2140-2145`) | All three presets search 0.8-55 m by default (`Presets.cs`); config Min/Max distance 0.5-12, 2-60 m can shorten it. Cached scans re-check on a 1.5 s timer, a 0.35 m move, a 4 degree turn or a new piece (`ScanSchedule.cs`) | **Close.** The default far reach now matches 55 m; the near limit is 0.8 m instead of the reference's speed-adaptive 3.5-19.5 m, and the scan is cached, not speed-adaptive. |
| Size from distance | `clamp(dist*0.05, 0.4, 1.8) * size * scale`; fixed and screen modes; width cap 14 (`main.lua:1978-1986`) | `LetterHeight.At`: same 0.05, 0.40 and 1.80, scaled by word height (`LetterHeight.cs:15-55`); width cap comes from `MaxBlockWidth` | **Same** for the default dynamic rule and its clamps. The reference's optional `fixed` and `screen` modes are not exposed by this plugin. The width cap is enforced by the block fitter, not at 14 m. |
| Hidden behind or off screen | While up and facing the camera only: not sent if over 90 m, turned away (`dot(n,to) >= -0.05`), or outside the view plus its room (`main.lua:4497-4516`). From 70 m to 90 m the alpha falls from 1 to 0 (`(90-dist)/20`). The chunk is not retired; it comes back. | `UpdateVisibility` hides the root when over 90 m, back-facing or outside a 15% viewport margin; from 70 m to 90 m `SetDistanceAlpha` fades it by the same linear curve (`SurfacePainter.cs:1237-1289`, `PaintPatch.SetDistanceAlpha` (533)) | **Same rule now.** It used to rely on Unity frustum culling only and had no distance fade. The piece keeps its clock and position, so a turn back brings it in again. |
| Behind at speed | `outrun` retires a piece behind the camera for 0.5 s at speed, fading unseen over 0.25 s; very far behind and moving away also retires it (`main.lua:3517-3535`) | `UpdateVisibility` tracks `BehindAt`: a piece behind while camera speed is at least 3 m/s for 0.5 s is retired over 0.25 s (`SurfacePainter.cs:1245-1277`, `PaintPatch.BehindAt` (73)) | **Same behind rule.** The far-behind-moving-away branch is not copied: it needs the skater's position and path, which the plugin does not read. This is noted below. |

## Life, fade and pace

| Rule | Reference | 1.29.0 | Same or different |
| --- | --- | --- | --- |
| Nominal life | `out = cue.t + settings.linger * (still and 0.65 or 1)` (`main.lua:1782`), default `linger=8` (`screen.lua:62`) | `DwellRules.MaxSeconds=8` (`Dwell.cs:27-29`); `AddPatch` uses the page's last cue plus 8 s, or 65% while the camera is still (`SurfacePainter.cs:1027-1050`). The optional `Keep words after the line ends` setting can extend a long line beyond that floor. | **Fixed in 1.29.0.** Before this round the longest life was 4 s, so every piece left about half a song-line early. The camera's speed stands in for the skater's speed. |
| Does song pace change the life? | No: `linger` is fixed. Pace changes only when an old piece may make room: `fx.young` 1.2 s to `min(linger,4)` s, `32/n` over ±2 s, adjusted by `fx.young_k` (`main.lua:1415-1430`) | Nominal life is fixed at 8 s. The early-removal window is 1.2-4 s from arrivals over 4 s and free wall room (`Dwell.EarlySeconds`, `SurfacePainter.MeasurePressure` 524-530) | **Fixed in 1.29.0** for the rule that matters: a quiet line no longer shortens just because the song is fast. The early-window calculation is close, not identical: the reference counts cues within ±2 s and has a multiplicative late/early adjuster; we count arrivals over 4 s and use free slots. |
| Early removal | A visible piece takes its whole `c.fade` (1.2 s by default), even when `retire(c,pos,0.3)` asks early; `fx.room_at` makes the next piece wait until that end (`main.lua:1364-1371`, cap loop 2928-2929) | `RetireSoon(..., _settings.FadeSeconds.Value)` starts the full 1.2 s song-time fade; the new piece waits for the fade to finish (`SurfacePainter.cs:581-624`, `1269-1300`) | **Fixed in 1.29.0.** It used to be a hard cut, and then a 0.3 s cut; a visible piece now keeps its whole fade, as the reference does. |
| Fade curve | `p = clamp(1-(out-pos)/fade,0,1)`; default `fade` branch multiplies each letter's alpha by `1-p` (`main.lua:4734`, `animate` fade branch) | `PatchTimingMath.Alpha`: `1 - (now-FadeStart)/(HideAt-FadeStart)`, linear (`Pacing.cs:75-102`) | **Same curve**: a straight linear fade, not a smoothstep or an ease. The reference's other vanish modes (dust, slide, spin, float, explode, burn) are not copied; see out of scope. |
| Pause | No new pieces while `clock.playing` is false; what is up stays as it is (`main.lua:4402-4405`) | `Update` receives `playing`; it ages on song time and returns before scanning when paused (`SurfacePainter.cs:201-230`, 286-295; `LyricRuntime.cs:722-724`) | **Fixed in 1.29.0.** The old painter faded on `Time.time`, so a paused song kept fading. Normal fades now freeze on the song clock. A song-change or seek fade still uses the game clock so it can finish while the player is paused. |
| Start of song | Cursor starts at 0; a cue enters pending only when `cue.t <= pos + 0.35`; nothing is painted before its time (`main.lua:767-773`, `4357-4367`) | The conductor's `LeadSeconds=0.35` makes the next line current early (`LyricConductor.cs:75-80`, 392); the painter places a page only within `AheadSeconds=0.35` (`SurfacePainter.cs:151`, 431-450); `CueSheet.RevealedAt` shows no word early (`Cueing.cs`) | **Same** |
| End of song | Pieces stay until `pos > c.out`; there is no special end clear (`main.lua:4369-4373`) | The old `lineRemaining` early return was removed; pieces age on the song clock until their own fade ends (`SurfacePainter.cs:260-300`) | **Fixed in 1.29.0.** The old early return could stop ageing a last line before its 8 s life was over. |
| Verse gaps | No special gap rule: no new cue, old pieces finish their life, the next cue enters pending at its time (`main.lua:4357-4373`) | No special gap rule; old pieces age, `DropLateCues` removes anything more than 1.2 s late, the next line starts from the clock (`SurfacePainter.cs:552-579`) | **Same** in principle. Late-word protection below is the one addition. |
| A cue that is late | Dropped when `pos - cue.t > 1.2` (`main.lua:2786-2791`) | `DropLateCues` advances the queue past every cue older than `PieceRules.LateCueSeconds=1.2` (`Pieces.cs:22-26`; `SurfacePainter.cs:552-579`) | **Fixed in 1.29.0.** Before, a seek or a lyric set loaded mid-line could paint a burst of stale words late. |

## Current cue, missing times, duplicates

| Rule | Reference | 1.29.0 | Same or different |
| --- | --- | --- | --- |
| Which cue is "current" | By song time, not by where the camera points: `cursor` advances while `cues[cursor+1].t <= pos + LEAD` (`main.lua:622`, `4362-4367`); each piece's words light by their own times (`wshader.lua:612-665`) | `LyricConductor.UpdateLines` chooses the latest line from the song clock (`IndexAtStartOfGroup`); `SurfacePainter.RevealPatches` lights by `songTime` (`SurfacePainter.cs:666-700`) | **Same**: time decides. Position only decides whether a piece is visible or where it sits. |
| How words inside a line are timed | `span = max(0.3, min(gap*0.92, total*pace+0.3))`; `pace_of` is the median of lines followed within 6 s, 0.06-0.25 s per cell (`lyrics.lua:119-142`, 233-249) | `CueTiming.Pace`/`FillSpans` use the same measured pace, clamp and span; words land by their weighted share of that span (`Cueing.cs:157-289`) | **Fixed in 1.29.0.** Before, a long music gap stretched the previous line's words over the gap; now the line's cue span ends near when it is sung. |
| Cue with no time | Timed LRC lines without a timestamp are not lines; an untimed file is spread over the song's duration with intro, outro and verse pauses (`lyrics.lua:98-113`, `M.guess` 311-350) | LRC ignores untimed lines; a plain `.txt` gets a fixed 3.4 s per line from 0 (`LyricParsers.PlainText`) | **Different, left.** Our plain-text fallback is the shipped one. Copying `M.guess` needs the track duration at parse time and a new plain-text path; it is not a one-line rule change. It is listed as a known difference in `docs/reference-lyrical.md`. |
| Two cues share a time | Both lines/cues are kept; the cursor consumes both (`lyrics.lua:98-113`, sort 268; `main.lua:4362-4367`) | `IndexAtStartOfGroup` makes the first duplicate current so the queue keeps both; `Finish` gives a 0.3 s window (`LyricModel.cs:160-224`; `LyricConductor.cs:392`) | **Fixed in 1.29.0.** Before, the later duplicate became current and the earlier line could be skipped. The 0.3 s minimum matches the reference's `span=max(0.3, ...)`. |
| Duplicate painting | A cue is removed from `pending` after `build`; `placed` words are not painted twice (`main.lua:2883-2886`) | `PlacedCues` keys by line and word; `Retire` forgets them (`PlacedCues.cs`, `SurfacePainter.cs:1280-1295`) | **Same** |

## Creation, reuse and changing words

| Rule | Reference | 1.29.0 | Same or different |
| --- | --- | --- | --- |
| When a piece is made | Each cue gets a new chunk once it is within 0.35 s of its time and a surface is found (`main.lua:1780-1789`, 2782-2886) | A page is placed once, at most 0.35 s before its first cue; later cues are revealed on that page (`SurfacePainter.cs:430-470`) | **Same timing intent.** The page model differs; see the structure row. |
| Is a piece reused? | No logical reuse: a chunk is a new Lua table for its cue; only its letters are thrown away after the build (comment at 2884-2886) | `PaintPatch` objects and text meshes are pooled (`Rent`, `_spare`, `TextPool`), but a pooled object is cleared and receives a new phrase only after it has been retired (`SurfacePainter.cs:1275-1305`, `PaintPatch.Release`) | **Same behaviour, different memory strategy.** No live piece is recycled while the player can see it. The pool avoids allocations. |
| Do words change after placement? | No: `words = cue.text` and `say = cue.text` are fixed at build; the cue's laid letters are freed, not rewritten (`main.lua:1782-1786`, 2884-2886) | The full phrase is fixed at `Place`; only `SetBase`/`SetBright` move the write and highlight masks through the same text (`PaintPatch.cs:220-360`; `PhrasePlan.TextAtChars`) | **Same rule**: no new words are put on a live piece. Our page contains more than one cue, so the visible part grows through the page; the reference puts each cue on its own object. That is the structural difference above, not a rewrite of placed words. |

## Fixed in 1.29.0

1. **Life is 8 s by default.** `DwellRules.MaxSeconds` was 4; it is 8, matching the reference's
   `linger`. The early-removal window remains 1.2-4 s, so a busy wall can still take an old piece
   down sooner.
2. **A still camera shortens the life to 65%**, as the reference does for a still skater.
3. **Pause freezes fades.** Ageing is on the song clock, and a paused song paints nothing new.
4. **Early removal keeps the full 1.2 s fade** instead of deleting the piece in one frame or cutting it in 0.3 s. The next piece waits for that fade.
5. **Late cues are dropped after 1.2 s**, so a seek, a late lyric load or a verse gap does not
   produce a burst of old words.
6. **End of song no longer stops the last fade.** The old `lineRemaining` early return is gone.
7. **Duplicate timestamps both survive.** The current group starts at the first duplicate and
   each line gets at least 0.3 s.
8. **Hidden pieces are hidden, not retired.** Behind-camera, back-facing and off-screen pieces
   keep their position and timing and return when the camera turns back. The 70-90 m alpha
   fade and the 15% screen room now match `wsh_alpha`.
9. **Words are timed by the song's measured pace.** A long instrumental gap no longer stretches
   the line's words toward the next verse.
10. **The next line is current 0.35 s early**, so its surface scan starts before its first cue,
    as `LEAD` does.
11. **Pieces left behind at speed retire after 0.5 s**, with a 0.25 s unseen fade, as `outrun`
    does when the camera speed stands in for the skater's speed.

Tests: `Dwell`, duplicate-group lookup, the 0.3 s window and `LateCueSeconds` are covered in
`src/LiftoffLyrics.Tests/Program.cs`. The visibility, pause and early-fade paths need Unity and
the game; they are not executable here.

## Left different, with the reason

| Difference | Why it is left |
| --- | --- |
| One page object holds several cues instead of one object per cue | This is the existing surface-page model: a page is fitted to one wall and its words are revealed cue by cue. Splitting it would change where every line lands and would replace the painter/placement model, not a line-level rule. The cap therefore counts pages, not cues. |
| Search reach defaults to 55 m (fixed near limit 0.8 m), not the reference's speed-adaptive near/far band | 1.38.0 matches the 55 m far reach and caches scans, but keeps a fixed 0.8 m near limit and a slow re-check timer instead of speed-adaptive near reach. A field check of readable far walls is still needed in the game. |
| Untimed `.txt` lines use fixed 3.4 s slots, not a guess over the track duration | The guess needs the track duration at parse time and a new path for plain lyrics. It is a known limitation, not a timing bug in timed LRC files. |
| `outrun`'s far-behind and moving-away branch | The behind-camera branch is copied. The second branch needs the skater's position, heading and path, which the plugin does not read; only the camera path is available. |
| Early-removal window is 1.2-4 s from arrivals and free room, not the exact `fx.young` count | `fx.young` counts cues in a four-second window and feeds back every late or placed piece through `fx.young_k`. The count is implementable, but the feedback is a placement-quality signal the plugin does not measure. The window is documented as close, not identical. |
| At a line change, an unpainted cue of the old line is skipped | The reference keeps old cues in its time-ordered `pending` list. Our queue window belongs to the current page/line, so keeping old words painted them on the new line (`e2e-13` caught it). The queue skips them; the late-cue rule still drops anything over 1.2 s. This is part of the page model above. |
| Fixed and screen size modes | The plugin has one size rule, the dynamic distance curve. The optional modes are visual settings, not part of the default behaviour audited here. |
| Appear/vanish modes other than write/fade | See out of scope. The default write and linear fade are matched. |

## Out of scope, and why

| Reference feature | Why this plugin cannot copy it |
| --- | --- |
| Audio-mix auto-sync | Lyrical reads the music it plays inside the skate game. Liftoff plays music in a browser or player outside the game; the game's audio path contains only the game's own sounds. `tools/check-game-audio.py` looked for a capture API in `UnityPlayer.dll` and found none. Tap sync is the working substitute. |
| Particles: dust, sparks, fire, smoke, spray, flecks, blast | They need a per-letter particle system, spawn points and a shader stage. Our words are meshes; the 1.28 custom shader does not create particles. This is a new renderer, not a code-only rule. |
| Album art, CD, cover colour, video and toast | Separate modules (`cover.lua`, `toast.lua`) that draw art and video. They need image decoding, a quad and rights to the cover; the lyric renderer never receives that art. |

The reference also has per-song looks, floors/air/mixed placement, font mixing, trails, touch
vanish, chorus size, ad-lib size and karaoke hold. `docs/reference-lyrical.md` lists those as
features that were not taken; this audit does not count them as timing rules.

## What to check on the PC

`TEST-SHEET.md` has the five checks. The code paths that can only be proved on a PC are the
visibility toggle, the song-clock pause, the full-fade early removal and the 8 s life in a real level.
