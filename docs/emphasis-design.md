# Emphasis words: design

Status: design only. No code is changed on this branch. Written against main at
1.153.0 on 2026-12-19.

Goal: find the words a song leans on, and give them a small neon flourish. Never
forced, never guessed. Every number below is a proposed default to tune by ear.

## 1. What the mod can know today

These are facts from the 1.153.0 code. Each row names the file and function.

| Fact | Where | Limit |
| --- | --- | --- |
| Line start, line end, sung span | `TimedLine` in `src/LiftoffLyrics.Core/LyricModel.cs`; `CueTiming.FillSpans` in `Cueing.cs` | `.lrc`, `.srt`, `.vtt` give the line start. `End` comes from SRT/VTT or the next line start; `CueEnd` and `CueSpan` come from the song's pace. |
| Exact word start times | `TimedLine.WordTimes`; `LrcParser.ParseWordTagged` in `LyricParsers.cs`; `LrcmuxWordSync.TryParse` in `WordSync.cs` | Enhanced LRC `<mm:ss.xx>` tags before words, or a lrcmux word-sync answer turned into them. Start time only. No word end time is kept (the lrcmux word `end` field is not read). |
| Word start estimates | `CueTiming.EstimateMissingWordTimes`, `CueTiming.IsFlatWordTiming`, `CueSheet.HasExactWordTimes` in `Cueing.cs` | Missing starts are filled from the song pace. A line with no exact tags uses character share, not real word times. `WordTimes` does not say which starts are exact and which were filled in. |
| Word text with capitals and marks | `TimedLine.Words`; `WordSplitter.Split` in `LyricModel.cs` | Punctuation stays on the word (`here!`, `Why?`), and capitals stay in the stored text. Neon signs draw every letter as a capital (`NeonTypesetter.Plan` in `NeonGeometry.cs`), so read the stored word, not the drawn sign. |
| Song pace | `CueTiming.Pace` in `Cueing.cs` | Median seconds per letter weight, clamped 0.06 to 0.25 s, default 0.085 s. This tells a normal word length from a long hold. |
| Repeated words and lines | `LyricTrack.Lines[].Words`; `ChorusPhrases.CountOccurrences` and `Normalize` in `PositionGrader.cs` | The whole song is in memory. `ChorusPhrases` already counts repeated runs of 2 to 4 words. A line with two timestamps becomes two `TimedLine`s (`LrcParser.Parse`). |
| Colour, glow and tube | `Settings.Palette` ("Line colours", default `ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff`, one per new word group); `SurfacePainter.ColourFor`; `NeonSign.Show` in `src/LiftoffLyrics/NeonSign.cs`; `NeonLookProfiles` in `NeonSignLook.cs` | Colour is set per sign when it is shown. In Normal mode a word-timed line is one word per cue (`CueSheet.Build`), so each word already takes the next palette colour. |
| Bright word | `PaintPatch` (`_sign`, `_brightSign`, `SetBrightRange`); `WordHighlight.Weight` (0.08 s smoothstep); setting `Bright current word` (default on) | The bright word is a second sign 12 mm in front of the dim base. A swell can live on that layer. |
| Letter size and fit | `LetterHeight.At` (fiftieth of distance, 0.40 to 1.80 m, times the size preset); `NeonTypesetter.Plan`; placement in `src/LiftoffLyrics/SurfacePainter.cs`; `CueRules.Tricks` in `Cueing.cs` | Cap height is chosen before a word is placed, and a line spot is locked once (`docs/SMOOTH-SPAWN.md`). Tricks groups 3 words per air panel and shrinks the panel to fit; words fade out from 4 m to 2.5 m (`TextModes.cs`). |

What the mod cannot know:

- Loudness, pitch, vocal stress, beat or tempo, and a word's true end time.
- Section labels. `[Chorus]` and `[Verse 2]` are removed by `LyricLineFilter` and
  `ParseWordTagged` (`LyricParsers.cs`) and are not stored. In this design, "chorus"
  only means "the line text repeats".
- "Quiet verse", mood or energy. The mod cannot hear the song. `docs/reference-lyrical.md`
  ("Auto-sync by listening") and `docs/INTRO-SYNC-DESIGN.md` explain why: the game
  gives no audio samples for a browser or Spotify song. This design invents no audio data.

## 2. How a word earns emphasis: signals and scores

A word gets a score from real evidence only. Proposed default weights:

| Signal | Needs | Score |
| --- | --- | --- |
| Long hold: the word's sung life is at least 1.8 times its normal length (`CueTiming.Weight` x `CueTiming.Pace`) and at least 0.5 s | exact start of this word and the next word in the line | +3 |
| Pause before word: same line, the previous word ends (its start plus normal length) at least 0.5 s before this word starts. For the first word of a line, use 0.8 s after the previous line's last word. | exact starts for both words | +2 |
| `!` or `?` on the word | text (`TimedLine.Words`) | +2 (`!!` or `?!` adds +1) |
| ALL CAPS word (2 or more letters, all capitals) | text | +2, off for the whole song if 60% or more of its words are caps |
| Repeated hook: normalised word appears in 3 or more lines and its line text repeats 2 or more times | text | +2 |
| Repeated line: this line text repeats 2 or more times, given once to the line's best word only | text | +1 |
| First word or last word of a line | text | +1 each |

Rules:

- Word life is "next exact word start minus this word's start". The last word of a
  line has no exact end, so it gets no long-hold signal. Say so in the report and tests.
- Hold and pause need `CueSheet.HasExactWordTimes(line)`. On a line-timed song a long
  word like "beautiful" lasts longer than "go" only because of character share. That is
  word length, not a held note.
- Only exact starts count. Today `WordTimes` does not record which starts came from
  `EstimateMissingWordTimes`, so the build needs an exact/estimated flag per word, or
  must skip timing signals on lines with any filled-in start.
- Normalise words as lowercase letters and digits only, the same way as
  `ChorusPhrases.Normalize`.

Thresholds (proposed):

- Score below 3: normal look.
- Score 3 or 4: **Accent** tier.
- Score 5 or more without a strong signal: Accent tier.
- Score 5 or more and at least one strong signal (long hold, pause, shouted punctuation
  or ALL CAPS): **Strong** tier.
- Repeated hooks and repeated lines never give a strong signal. They stay Accent only.

## 3. When a song has no word timing

Say it plainly in the panel, the report and the log; do not fake timing.

- **Line-timed `.lrc`, `.srt` or `.vtt`:** word starts are spread by character share
  (`CueTiming`). There is no hold signal and no pause inside a line, so only the text
  and repeat signals apply. On a line-timed song Strong can come only from shouted
  punctuation or ALL CAPS. No timing-based bigger letters. Repeated hooks and lines
  stay Accent only.
- **Plain text** (`PlainText.Parse`, `HasTimings == false`): the `Start` values are
  fixed slots (default 3.4 s), not song times. No timing signal may be used. Text and
  repeat signals still work, and the landing swell runs at the cue time, which is real
  display time. Repeated hooks and lines stay Accent only.
- **Word-timed enhanced LRC or lrcmux result:** all signals are available, minus holds
  on the last word of each line and minus any start that was filled in by estimate.

## 4. Effects for each kind

Two strength tiers. Accent is small, Strong is the full flourish. Accent colours are
fixed so they do not clash with the palette cycle (which already steps every word in a
word-timed Normal line): gold `ffd23a` and warm white `fff1d0`.

| Kind | Accent tier | Strong adds |
| --- | --- | --- |
| Long hold | gold glow; brighter tube (gas colour mixed 20% toward white); one smooth halo swell over the hold: 0.25 s up, hold, 0.35 s down | letters 20% taller (cap height x 1.20), chosen before placement |
| Pause before word, or a line landing after a real gap | warm-white glow; one landing swell on the bright layer: +35% brightness, 0.12 s up, 0.30 s down, once | letters 15% taller |
| `!` or `?` | warm-white glow; hot tube (gas colour mixed 25% toward white) | letters 15% taller |
| ALL CAPS | warmer tube (15% toward white), normal size | letters 20% taller, gold glow |
| Repeated hook or repeated line | gold glow, one landing swell, normal size | none; repeated hooks and lines stay Accent only |

Each effect must keep the standing look and rules:

- **Letters never move once placed** (`docs/RULES-AUDIT.md` rule 2). The bigger cap
  height is chosen before placement and measured in the fit box. After placement only
  colour, halo and alpha change. No scale animation.
- **Glossy neon tubes.** Use the existing gas, glass and halo materials through
  `NeonSign` (`NeonSign.cs`, `NeonSignLook.cs`). Brighter means a colour mix on the gas
  colour and halo strength in the existing layers. No new shader, no extra glow layer.
- **Near the player.** Placement rules do not change (`docs/placement.md`,
  `LineSpotRules.cs`). An emphasised word gets no closer spot and no wider search.
- **No jitter.** One smooth envelope per word: smoothstep in, smoothstep out, once per
  word. Drive it on the shared frame clock (`SmoothFrameClock.StepFade` in
  `FrameSmoothing.cs`) so a hitch holds it instead of jumping it. No loop, no flicker.
  The 0.08 s highlight attack in `WordHighlight.Weight` stays.
- **Normal and Tricks.** Both draw through `PaintPatch` to `NeonSign`, so colour, tube
  and swell work in both. Size is the only difference: Normal places word-timed lines
  one word per cue, and Tricks fits the group of 3 in its air panel (`CueRules.Tricks`).
  If the Tricks panel cannot fit the taller word inside its limits, drop the size bump
  and keep the colour and swell. The Tricks near fade (`TextModes.TricksNearAlpha`) is
  unchanged.
- **HUD words keep today's look.** They slide, wrap and dock (`docs/SMOOTH-SPAWN.md`,
  `HudDockRules` in `Pieces.cs`), so they take no size change and no swell. (Proposed;
  easy to revisit.)
- **Cost.** No per-frame mesh work; glyph meshes stay cached in `NeonGlyphMeshCache`
  (`src/LiftoffLyrics/NeonSign.cs`). Stay inside the frame and triangle bars in
  `docs/QUALITY.md` (0.50 ms average, 1.00 ms worst).

## 5. Staying calm

Proposed defaults:

- **Threshold:** score 3. Below 3, nothing happens.
- **One per line:** at most one emphasised word in a line. The highest score wins. On a
  tie, the word with a timing signal wins; if still tied, the later word wins.
- **Spacing:** no two Strong words in adjacent lines. After a Strong word, the next two
  lines are capped at Accent.
- **Song cap:** at most 5% of the song's words (rounded down), and at least 1 when the
  song has 20 or more words. No emphasis in a song with fewer than 2 lines or 8 words.
  If over the cap, drop the weakest scores first.
- **Strong needs proof:** Strong needs score 5 or more AND one of long hold, pause,
  shouted punctuation (`!` or `?`) or ALL CAPS. Repeated hooks and repeated lines never
  give Strong. First word, last word, capitals and `!` / `?` alone can reach Accent but
  never Strong.
- **The quiet verse rule:** the mod cannot hear "quiet", so it uses repetition,
  timing and shouts as proof. A word that appears once in a line that does not repeat,
  with no hold, no pause and no shout, never gets Strong. A repeated hook or line on its
  own never makes a word Strong. The hook word gets Strong only when it also has a
  strong signal such as a long hold or a shout; otherwise it stays Accent in every line.
- **No timing, no timing score:** on a line without exact word times, or in a plain
  text song, hold and pause scores are zero.

## 6. Worked example

```
[00:10.00]<00:10.00>I <00:10.20>will <00:10.45>stay <00:11.70>here!
[00:15.00]<00:15.00>I <00:15.20>will <00:15.45>stay <00:16.00>here
[00:20.00]<00:20.00>I <00:20.20>will <00:20.45>stay <00:21.00>here
```

Pace is about 0.085 s per letter weight. "stay" normally takes (4 + 1.5) x 0.085,
about 0.47 s. In line 1 it actually lasts 1.25 s, 2.6 times its normal length, so it
gets long hold (+3). The three lines repeat "I will stay here", so "stay" gets repeated
hook (+2) and line 1 gets repeated line (+1). "stay" scores 6 with strong proof:
Strong, gold, taller letters, halo swell. In line 2 "stay" has no hold and no pause:
hook +2 and repeated line +1 = 3. That is Accent only (gold, normal size, landing
swell). Line 1's "here!" also scores 6 (`!` +2, last word +1, hook +2, line +1), so the
tie goes to "stay" because it has the timing signal. If line 2 were a verse line that
did not repeat, "stay" there would score only 2 and get the normal look.

## 7. What it would need in code (not in this branch)

1. `src/LiftoffLyrics.Core/Emphasis.cs`: pure numbers, no Unity types, like `TextFx.cs`
   and `WordHighlight.cs`. `Emphasis.Analyse(LyricTrack)` returns per word: score, kind
   and tier. Run once when a track loads and cache the result with the track.
2. An exact/estimated flag on word start times: small change in `TimedLine` and
   `CueTiming.EstimateMissingWordTimes` (`LyricModel.cs`, `Cueing.cs`).
3. Pass the result to the painter: a field on `WordToken` (`LyricModel.cs`), or a lookup
   by line and word in `SurfacePainter.cs` and `PhrasePlan` (`Cueing.cs`). Tricks groups
   3 words per panel, so a group needs the tallest cap and the per-word colour.
4. Placement: feed the taller cap height into the fit before the line spot is locked
   (Normal) and into the air panel fit (Tricks). Nothing changes after placement.
5. Paint: accent colour and brightness envelope in `PaintPatch` and `NeonSign`, using
   `WordHighlight` and `SmoothFrameClock`. HUD path unchanged.
6. One on/off setting, default on (proposed), labelled `(default on)` like the others.

## 8. Testing

### Offline, with the existing check suite

- Add `EmphasisCheck` under `src/LiftoffLyrics.Tests/`, shaped like `WordLodCheck.cs`,
  and call it from `Program.Main`. It needs `LiftoffLyrics.Core` only. Write
  `testout\emphasis.txt` the same way `LyricFormatCheck.cs` does.
- Cases to check:
  - Enhanced LRC with a held word (`<00:10.45>stay <00:11.70>here!`): hold detected;
    the last word of a line gets no hold.
  - Line-timed LRC (`[00:10.00]stay here!`): hold and pause scores are zero.
  - Plain `.txt`: no timing score at all.
  - `here!`, `Why?`, `!!`; an ALL CAPS word; a whole song in capitals (caps signal off).
  - A line repeated 3 times: hook + repeated line go to the best word only; the same
    word once in a non-repeating verse line gets no Strong.
  - Caps: one per line, no two Strong in adjacent lines, 5% song cap, tiny song gets
    nothing, tie-break order.
  - Multi-time LRC line: each timestamp is a repeated line.
- Source checks (string scans of the painter, like `CalmArrivalCheck.cs`): the fit
  includes the bigger cap before the spot is locked; no position or rotation change in
  the effect branch; the swell uses `SmoothFrameClock.StepFade`; no mesh rebuild in the
  frame loop; the HUD path is untouched.
- Run: `dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll`
  (`docs/TESTING.md`). The expected line becomes `4566 checks, 0 failed.` plus the new
  checks, still 0 failed. On a machine without the game, run
  `bash tools/refs/fetch-lib.sh` once first.
- Static picture: `tools/render-text-effects.py` and `tools/render-previews.py` draw
  proof images from constants without Unity, like `docs/preview/text-effects.png`. A
  normal / Accent / Strong side-by-side can be added the same way.

### What cannot be checked without the game

- Whether a taller word fits beside its neighbours on real walls, curved walls, floors
  and Tricks air panels, without pushing the fit or the spot pick.
- How gold and warm white look in day and night light, and in Block, LED, painted and
  custom-shader styles (not only Neon).
- Whether the one swell at 90 fps in VR feels playful or busy, and whether it stays
  smooth at low frame rates and on hitches.
- How the 2.5 to 4 m Tricks near fade and word replacement look with an emphasised word.
- Real lrcmux word-timed songs, real timing drift, and real lyric spacing.
- The feel. Only Thomas can say it is fun and not forced.

## 9. What Thomas needs to decide

- The thresholds and caps above: start values, tune after the first look in the game.
- The two accent colours: gold `ffd23a` and warm white `fff1d0`.
- Whether HUD words stay exactly as they are (proposed) or take the accent colour.
- Whether he accepts that a Strong word changes the fit box and so can change where
  that word lands, because letters never move after placement.
- Whether the "no Strong without a hold, pause, shout or ALL CAPS" rule is calm enough.
