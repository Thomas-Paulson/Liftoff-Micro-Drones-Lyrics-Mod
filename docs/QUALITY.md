# Liftoff Lyrics 1.66.0 - quality proof

Date: 2026-12-16. 1.66.0 adds custom song and lyric folders, one shared folder, and an install that keeps existing songs and lyrics, and keeps every
earlier bar. Each area
has one concrete bar, the way it is proven, and the number measured on the final
suite run. The raw measurement output is `testout/quality.txt`.

## 1. Placement

**Quality bar:** The fit width matches the measured width within 1.0 mm, the tube glass overhangs the fit box by at most 15 mm (the 11.2 mm tube radius), letters on an 8 degree curve tilt at most 10.0 degrees (bend limit 25 degrees), the word gap holds at least 500 mm, a wrapped line stays within 4.0 m of its first word, and the 0.25 s fade reaches full alpha in 22-24 frames at 90 fps.

**How it is proven:** `QualityCheck` measures fit width against `FontWordMeasure`, tube glass bounds against the fit box, curve tilt with `CurvePlacement` on a 3.60 m wall, gaps with `SurfaceGuard.WordGap`, line spread with `LineWrap.Plan` on a 3.60 m wall, and fade with `CalmPlacement.Alpha` at 90 fps; `CleanPlacementCheck` proves fixed letters, wrap order, distance limits and curve and gap limits; `TEST-SHEET.md` checks the same things in the game.

**Measured:**

- Letter fit error: **0.000 mm**. Glass overhang: **11.196 mm** (glass bounds are 22.3 mm inside the fit box).
- Curve tilt: **1.78 degrees** at an 8.00 degree bend.
- Word gap: **500.0 mm** at the bar; a 490 mm pair is rejected at **490.0 mm**.
- Line spread: **2.13 m** from the first word over 6 words and 3 rows.
- Fade time: **23 frames** at 90 fps.

## 2. Look

**Quality bar:** A 5-letter Normal Neon word at 0.35 m cap height uses at most 2600 tube triangles and the whole sign (tube, plate, shadow and glow) uses at most 4000 triangles, with round glass and gas tubes, rounded joints and one tube size across the word.

**How it is proven:** `QualityCheck` builds `HELLO` at Normal quality and counts each mesh; `NeonSignLookCheck` proves glass and gas parts, rounded joints, one tube size, plate, standoffs, shadow, glow, the Low/Normal/High quality profiles and the old F6 styles; `FontOutlineCheck` proves the 120-letter hard cap and the far/mid/close detail counts; `TEST-SHEET.md` step 2 checks the look in the game.

**Measured:**

- Tube triangles per word: **2480** (`HELLO`, Normal, 0.35 m cap).
- Plate: **60** triangles. Shadow: **56** triangles. Glow: **4** triangles.
- Whole sign: **2600** triangles (bar: at most 2600 tube, at most 4000 whole sign).

## 3. Song picker

**Quality bar:** With 520 songs, the picker opens, scrolls, types to search and selects under 0.5 ms per frame (median and p99); it shows 9 visible rows, does 0 file or mesh calls in its state per draw, costs at most 0.001 ms per frame while closed, finds songs by title and by artist, and keeps the last 10 played songs at the top across a restart. The look and keys are unchanged.

**How it is proven:** `SongPickerCheck` times 520 songs for open (41 fresh frames), scroll (300 held-stick frames), type (180 typed-letter frames) and select (100 picks), each with a warm-up and up to three runs; it fills the recent list with 12 picks, re-picks one, checks order, repeats and the top of the list, writes and parses the saved `Recent songs` value across a new state, and checks title and artist searches in 520 songs. `QualityCheck` fills `SongPickerState` with 60 songs, checks row count and filter results, scans the state source for `File.` and `Directory.`, and times 100,000 closed checks; `SongPickerCheck` also proves background loading, no file scan or mesh build on the draw frame, fixed row height, smooth scroll, clean picks and the fake menu run; `TEST-SHEET.md` step 3 checks the picker in the game.

**Measured:**

- 520 songs, one frame: open median **0.188 ms**, p99 **0.270 ms**; scroll median **0.003 ms**, p99 **0.011 ms**; type median **0.037 ms**, p99 **0.201 ms**; select median **0.029 ms**, p99 **0.088 ms** (budget 0.5 ms).
- Visible rows: **9**. Songs in quality check: **60**; filter `4` shows **15** songs.
- Recent list: **10** songs, newest first, no repeats; survives a restart at the top of the list.
- Closed guard: **0.000078 ms** per frame (bar: at most 0.001 ms).
- File or mesh work per draw: **0**.
- Fake menu run: avg **0.004 ms**, worst **0.036 ms**, p99 **0.005 ms** over 600 frames.

## 4. Performance

**Quality bar:** A warm Neon word build stays within 10% of its stated cost (Low at most 0.165 ms, Normal at most 0.275 ms, High at most 0.330 ms), and the whole-mod stage model stays within 0.50 ms average and 1.00 ms worst per frame on every quality level.

**How it is proven:** `QualityCheck` warms every glyph outline quality, clears only the word cache, times 24 five-letter words in 7 spaced rounds for each profile and reports the median of 168 single-word warm builds; it also requires 0 glyph mesh builds during timing. `NeonSignLookCheck` and `StageCostProfiler` checks prove the stated profile costs and the stage budget, and `TEST-SHEET.md` step 8 reads the live `F9` budget in the game.

**Measured:**

- Warm word build: Low **0.088 ms** (stated 0.15 ms), Normal **0.128 ms** (stated 0.25 ms), High **0.133 ms** (stated 0.30 ms). Glyph builds during timing: **0 / 0 / 0**.
- Stage costs (model): scan **0.02**, score **0.03**, place **0.02**, paint **0.04**, prediction **0.01**, overlay **0.01 ms**.
- Whole-mod stage total (model): Low **0.28 ms**, Normal **0.38 ms**, High **0.43 ms**; cap 0.50 ms average, 1.00 ms worst.

### Weakest area and fix

**Weakest area: performance.** Before the fix, a warm 24-word run measured Low
**0.304 ms**, Normal **0.405 ms** and High **0.482 ms** for a 5-letter word. Normal
and High were over the stated costs (0.15 / 0.25 / 0.30 ms), and their whole-mod
stage totals would have crossed the 0.50 ms average cap.

**What changed:**

- Each glyph now caches its split glass, gas and silhouette parts, so a word appends them directly instead of splitting after assembly.
- The word no longer builds a second full combined mesh copy: `WordBuildResult.Mesh` points at the glass part, the renderer already binds the glass and gas meshes directly, and the triangle cap trims both parts together.
- The wall shadow is assembled in one pass directly into `ShadowMesh` instead of being copied through a silhouette source first.
- Mesh lists reserve capacity before appending, and the append loops use local list references.

**After the fix (same benchmark, median of 168 warm builds):** Low **0.089 ms**,
Normal **0.133 ms**, High **0.123 ms**. All three are below the stated costs and
inside the 10% bar. The whole-mod stage model stays at 0.28 / 0.38 / 0.43 ms,
under the 0.50 ms average and 1.00 ms worst limits.

## 5. Stability

**Quality bar:** A fake 2 hour session at 90 fps stays under all hard caps (meshes at most 1024, materials at most 512, textures at most 32, prediction cells at most 20000, queued words at most 256), and shutdown leaves every count at 0.

**How it is proven:** `SessionStabilityCheck` runs 648,000 frames at 90 fps with a mid-line song change, a map change, two seeks and a song picker open and close, using the real `PredictionEngine`, `WordQueue`, `WordWindow` and `SongPickerState`; `QualityCheck` reads the same session result and checks the caps and zero shutdown counts; `TEST-SHEET.md` steps 9 and 10 check clean cuts and exit in the game.

**Measured:**

- Caps: meshes **<= 1024**, materials **<= 512**, textures **<= 32**, prediction cells **<= 20000**, queued words **<= 256**.
- Start: meshes **300**, materials **232**, textures **3**, prediction cells **1**, queued words **10**.
- Peak: meshes **360**, materials **268**, textures **3**, prediction cells **180**, queued words **12**.
- End of run: meshes **360**, materials **268**, textures **2**, prediction cells **180**, queued words **0**.
- Shutdown: meshes **0**, materials **0**, textures **0**, prediction cells **0**, queued words **0**.
- Events: **10**. Result: **PASS**.

## 6. Reading comfort

**Quality bar:** A line stays fully up until the next line is due and then fades out in 1.2 s, and never vanishes in its own time. A long line that cannot fit the 4 m line area breaks at the best word and both parts place at the same full size without shrinking. The bright current word moves with the timing and the off toggle keeps the line even. A skip leaves no ghost and no double fade. Each new operation stays under the 0.5 ms frame budget.

**How it is proven:** `ReadingComfortCheck` builds a timed track and checks `LineLife.ForLine` and `LineLife.Alpha` at the cue, at 0.6 s of the fade and at 1.2 s; it checks the own-time guard in the painter and the `WordWindow.CanFade` guard; it plans a 5-word line with `LongLine.Plan`, places both parts with `WordPlacement.Evaluate` at full size, and checks a narrow spot is refused with `would shrink below size`; it checks `PhrasePlan.CurrentWordCharsAt` at each word cue, the bright range mesh, the default-on setting and the off branch; it checks a seek jumps from line 1 to line 3 with a clean queue, pause holds, and the seek branch clears words, queue and ghost once with no old fade. `TEST-SHEET.md` step 11 checks the same in the game.

**Measured:**

- Hold/fade: line 0 holds to **4.0 s**, half way at **4.6 s**, gone at **5.2 s**; the last line holds to its own end and fades for **1.2 s**.
- Long line: breaks at `steady` into **3.65 m + 3.36 m** parts at **0.35 m** cap; both parts place at **0.404 m** cap on the wall; a narrow spot is refused with `would shrink below size`.
- Bright word: current word switches at each cue; at **10.34 s** it is `can`; the bright range mesh draws only that word; off keeps the line even.
- Skip: line **1 -> 3**, old queue dropped, ghost cleared, no old fade; pause holds.
- Frame times: hold/fade **0.0003 ms**, long-line break and both parts **0.1046 ms**, bright word **0.0001 ms**, skip **0.0142 ms** (budget 0.5 ms).

## 7. Smooth spawn

**Quality bar:** One line spot is picked once and never moves or re-picks while the line is up. The line fades in place over 0.25 s with no pop and no snap to a new angle. A spot is rejected if any part of the line is behind the eye, too close to the face, cut by a wall edge, or more than 60 degrees off the view direction; among valid spots, the one nearest the centre of the view wins. Once placed, the spot stays valid for the whole line time; if the camera moves so it becomes invalid, the line stays where it is and fades out. The spawn frame stays under 0.5 ms.

**How it is proven:** `SmoothSpawnCheck` builds a timed line and fake walls for each reject case, checks `LineSpotRules.Evaluate` returns `behind`, `in face`, `cut by wall edge` and `off view`, checks `LineSpotRules.Choose` picks the centre wall over the side wall, checks `CalmPlacement.Alpha` at 0, 0.125 and 0.25 s, records a placed line over 120 frames with a moving eye in `LineSpotTrace` (0 spot changes, 0.000000 m movement, 0.0000 deg turn), turns the camera away and checks `LineSpotRules.CheckPlaced` reports `behind` while the trace stays fixed, and checks the painter source locks one spot, uses only that spot for the first word, and fades an invalid line in place without changing its position or rotation. `TEST-SHEET.md` step 12 checks the same in the game.

**Measured:**

- Spot changes per line: **0**.
- Largest per-frame position change: **0.000000 m**. Largest per-frame angle change: **0.0000 deg**.
- Fade-in: **0.25 s** (0 at start, 0.5 at 0.125 s, 1 at 0.25 s).
- Reject list: **behind**, **in face**, **cut by wall edge**, **off view** (>60 deg).
- Chosen spot: **10.2 deg** from view centre; side spot **44.3 deg**.
- Spawn frame: **0.0213 ms** (budget 0.5 ms).

## 8. Line takeover

**Quality bar:** A new line never appears on top of the line that is fading out; the fading line's rectangle blocks the new line's spot pick. If no clean spot exists, the old line fades faster over 0.35 s and the new line is never dropped and never shrinks. The line spot stays put while the camera turns fast, and only the next line uses the new view. Wrap parts of the same line share one fade-in, and the second part never pops in later than 0.05 s after the first. The 30 s soak at 90 fps with 600 line spawns has 0 spot changes, 0 overlap frames and 0 dropped lines, and its worst frame stays under 0.5 ms.

**How it is proven:** `LineTakeoverCheck` blocks the centre wall with its own screen rectangle and checks `LineSpotRules.Evaluate` returns `over fading line` while `LineSpotRules.Choose` picks the other wall; it checks the 0.35 s fade alpha at 0.175 s and 0.35 s and runs the blocked-spot case to show the old line fades before the new line is placed with 0 overlap frames; it records the first line through a fast 90-frame turn while the next line picks from the new view; it checks both wrap parts start their fade-in with 0.000 s skew; it runs `LineTakeoverSoak.Run` for 2700 frames, 600 spawns, counts spot changes, pairwise overlap frames and unplaced lines, and times every frame; it also scans the painter and scanner source for the blocked pick, the 0.35 s old-line fade in place, the wait flag, the `TryPlaceLongLineSecondPart` shared show time and the absence of position or rotation changes in the fade and wrap blocks. `TEST-SHEET.md` step 13 checks the same in the game.

**Measured:**

- Blocked fading spot: rejected as **over fading line**; the other wall is chosen.
- Old line fade: **0.35 s** (0.5 at 0.175 s, 0 at 0.35 s); new line placed at **0.356 s**; overlap frames **0**.
- Fast turn: first spot **0**, next line spot **1**, first line reads **off view**; spot changes **0**.
- Wrap fade skew: **0.000 s** (limit 0.05 s).
- Soak: **2700 frames** at 90 fps, **600** spawns, **600** placed, **0** spot changes, **0** overlap frames, **0** dropped lines; worst frame **0.1215 ms** (budget 0.5 ms).

## 9. Calm arrival

**Quality bar:** Each word fades in over 0.25 s starting when the word is sung, in line order, and never pops on. No more than one new line starts every 0.6 s; faster-cued lines wait in order. If the oldest waiting line is more than 1.5 s behind its cue it is dropped, until the oldest is within 1.5 s; only stale lines are dropped and the line currently due is never dropped. The 1.5 s limit is a setting from 0.5 to 3.0 s. A full 4 minute song at 90 fps with a dense sheet stays usable, with 0 spot changes, 0 overlap frames, no frame showing more than one line fading in and the worst frame under 0.5 ms. The F10 self-test file lists spot changes, overlap frames, dropped lines, worst frame and longest queue wait, and prints the catch up limit. `docs/SMOOTH-SPAWN.md` explains the rules in plain words.

**How it is proven:** `CalmArrivalCheck` checks the 0.25 s word fade at 0, 0.125 and 0.25 s and the word order in `PhrasePlan`; it feeds five lines cued 0.2 s apart through `LineGate` and checks they start in order at least 0.6 s apart with no drops and a recorded wait; it checks catch up drops stale waiting lines and moves to the next within 1.5 s, and checks the line currently due is never dropped even when it is over the limit; it runs `LongSongSoak.Run` for 21600 frames, 350 lines cued every 0.5 s, counts stale drops, spot changes, overlap frames, frames with more than one line fading in, the longest queue wait and the worst frame; it builds an F10 self-test report with `SelfTestReportWriter.BuildText` and checks all five smoothness lines and the catch up limit; `PlacementSelfTestCheck` checks the same in the saved file; it scans the painter and runtime source for the configured 0.25 s fade, the word cue start, the line gate, overlap tracking and the live smoothness fill from `_painter.Smoothness()`. `TEST-SHEET.md` step 14 checks the same in the game.

**Measured:**

- Word fade: **0.25 s** (0 at cue, 0.5 at 0.125 s, 1 at 0.25 s), words in order.
- Line gate: **0.6 s** minimum; 5 cues at 0.2 s spacing start in order with **0** dropped (longest wait 1.600 s).
- Catch up: **1.5 s** limit (setting **0.5 to 3.0 s**, default **1.5 s**); stale waiting lines drop until the oldest is within 1.5 s; the current due line is never dropped. **2** stale lines drop in the catch-up check, leaving the next waiting line within the limit.
- 4 minute dense soak: **21600 frames** at 90 fps, **350** lines, **294** started, **56** stale dropped; longest queue wait **1.500 s** (limit 1.5 s plus one gate); **0** spot changes; **0** overlap frames; frames with more than one line fading in **0**; worst frame **0.1076 ms** (budget 0.5 ms).
- F10 self-test file: **spot changes**, **overlap frames**, **dropped lines**, **worst frame** and **longest queue wait** are listed under `Smoothness:`, and **catch up limit: 1.500 s** is listed there too.
- Plain-words guide: `docs/SMOOTH-SPAWN.md`.

## 10. Frame smoothing and hitches

**Quality bar:** Every frame step is clamped to 0.5 s. A step over 0.1 s is marked as a hitch; one isolated hitch frame pauses the line fade and word fade, so a long hitch never jumps a fade to its end or moves the line. A sustained low frame rate does not freeze the fade. Fade and word timing use real time since the cue, and the shown fade progress moves by the configured fade step, capped at 1/3 of alpha per frame at very low frame rates. Fade-out uses the active fade-out span, so a short Fade out setting is not stretched by Fade in. The line still reads fully and fades out on time.

**How it is proven:** `FrameSmoothingCheck` checks the 0.5 s clamp and the 0.1 s hitch mark in `SmoothFrameClock` and runs one full line through `FrameSmoothRun` at 90, 72 and 60 fps, with and without a forced 0.4 s hitch at 0.060 s in the middle of the word fade; `Round16Check` covers 20, 15, 10 and 5 fps with the 1/3 cap and fade-out span. Each run checks full alpha, fade-out on time, position change and the worst frame; source checks cover `SmoothFrameClock.Measure`, `SmoothFrameClock.StepFade`, `SmoothFrameClock.HoldsFade`, `_hitchFrame` and `patch.FadeAlpha`. `TEST-SHEET.md` section 38 checks the same in the game.

**Measured:**

- Clamp: largest clamped step **0.4167 s** (limit 0.5 s), including the forced 0.4 s hitch.
- Fade step: configured Fade in time at 90, 72 and 60 fps, capped at **1/3** per frame at 20, 15, 10 and 5 fps; fade-out uses the active fade-out span.
- Position change: **0.000000 m** per frame; no line snap.
- Hitch: fade step **0.0000** on the 0.4 s hitch frame (paused); line reaches full alpha after the hitch and fades out on time at **5.200-5.208 s**.
- Worst frame: **0.0110 ms** (budget 0.5 ms).

## 11. Folders and safe install

**Quality bar:** The default folders stay `Music` and `lyrics`. Both settings accept a folder name or a full path. Setting both to the same folder puts songs and lyrics in one folder and scans it once. Lyrics beside the song files are found. A newer install keeps existing songs and lyrics and never overwrites them.

**How it is proven:** `FolderOptionsCheck` checks default, relative and full folder resolution, the same-folder case, cache following the lyrics folder, a shared folder scanned once, separate folders and lyrics beside songs found by `LyricLibrary`, the settings and runtime wiring, and the installer source that keeps `Music` and `lyrics` and adds the sample only to an empty setup. `TEST-SHEET.md` step 17 and `READY_TO_TEST.md` check the folders in the game.

**Measured:**

- Default folders: **Music** and **lyrics**.
- One shared folder: **1** lyric file found once (no duplicate).
- Separate folders: **2** lyric files found (lyric folder and song folder).
- Lookup cache: follows the lyrics folder by default; its own `Cache folder` still works.
- Installer: keeps existing songs and lyrics; **0** overwrite.

## Checking the checks

- The offline suite for 1.66.0 prints `3066 checks, 0 failed.` on a clean build and exited with code 0.
- The DLL inside `dist/LiftoffLyrics-1.66.0.zip` is byte equal to the built `src/LiftoffLyrics/bin/Release/netstandard2.1/LiftoffLyrics.dll`; this is checked by a byte comparison, not by file size.
- The offline numbers are not an in-game run. The game, Unity and the headset are not in this workspace. Use `TEST-SHEET.md` for the in-game check.
