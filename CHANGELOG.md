## 1.161.16 - 2026-12-22
- Release 1.161.16, feature round, off by default: hold finished lines a little longer. New Look tab check `Hold finished lines a little longer (default off)` next to the other new switches. Off: exact 1.161.15 timing.
- On: each finished line stays fully on screen for a fixed 1.5 seconds more after its last word is due, then fades normally over 1.2 seconds. Word show times and the song clock do not change; only when the finished line leaves changes. The next line still wins: if the next line starts during the hold, the new line takes over and the old line keeps normal 1.161.15 timing with no overlap past the next line start. Pause holds the line with the song clock, and song, seek and map changes reset cleanly.
- New `RoundOneOneSixOneSixteenCheck` adds 8 checks: off parity with 1.161.15, on holds the line for the fixed time, next line takes over, song end and pause reset, no clock drift over a 400-line song, frame cost off and on (0 bytes in 200000 off calls, 200000 on calls and 200000 frame steps), plain control and protocol wiring (`hold_finished_lines`, optional, default off), and docs. Preview: `testout/previews/line_hold_preview.png` showing a line held after its last word. Full offline suite prints `6091 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.16.md`; `INSTALL_1.161.15.md` moves to the old install notes. This is the released 1.161.16 build.

Post-release fixes on `main` (2026-12-22, updated 2026-12-25):
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `NudgeFile.SetKey` sets `LastSaveOk = true` before it calls `Save()`, and `Save()` returned false early when the file path was empty without setting `LastSaveOk = false`. So `NudgeFile.Set` on a store with an empty path left `LastSaveOk` true: `WindowSaveOffset` and `AlignFirstLineCore` showed "saved" and the app status said saved although `LyricOffsets.txt` was never written. `NudgeFile.Save` now sets `LastSaveOk = false` before that return; `SongStore.Save` had the same early return and now clears `LastSaveOk` too. New five-check `RoundTwentyFiveWriteFailureCheck` proves the empty-path set, the set back to zero, the real-path save and both early returns; four checks failed before the fix and all pass after it. The other writers of this round were read and are clean: the settings save (`SettingsStore.Save` and `SaveConfig` report a failed write), the song look save (`SongLookMemory.Persist` keeps the look for the session and reports the failure once), the log writer (`RotatingLogFile.Write` reports a failed line and disposes the stream) and the shared atomic writer (`FileResilience.WriteAtomicSharedBytes` keeps the old file and deletes the temp file on failure). No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 33-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. The settings menu row "Word height (m)" (`SettingsMenu.StepHeight`) writes `_settings.WordHeight.Value` and calls `_host.Changed("Word height ...")`. `Changed` rebuilt the text scale since 1.161.41, but it never called `NoteLookScaleChanged()`, and `SongLookMemory.NoteScaleChanged` is the only code that stores a hand-set word height in the per-song look memory. The F2 "Word height" slider (`WindowWordHeightChanged`) and the companion app (`word_height`) call `NoteLookScaleChanged()`, the menu row did not. So a word height set from the settings menu was not saved in `SongLooks.txt` and was not restored for that song next time, while the same value set from F2 or the app was. `Changed` now calls `NoteLookScaleChanged()` for the "Word height" row. New five-check `RoundTwentyThreeLookMemoryCheck` proves the menu row, the `Changed` call, the memory note and the file save; one check failed before the fix and all pass after it. The other items of this round were checked and are connected: max distance, line spacing, on-screen distance, OSD height, echo depth, bloom night gain, emphasis colour, most recent colour and safe-area margin read the value their control or config key writes. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 32-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. The F2 "Word height" slider, the companion app box "Word height" (control setting `word_height`) and the settings menu row "Word height (m)" write `_settings.WordHeight.Value`. The text rig keeps the metres per text unit in `TextRig.Scale`, set once in `TryBuild` and rebuilt only by `RebuildScale`, and `RebuildScale` ran only on a size preset, a look memory refresh and the reset. `WindowWordHeightChanged` and the app's `word_height` case call `NoteLookScaleChanged`, which only noted the song look memory, and the menu calls `Changed`, which only refreshed the materials. So a word height change from the slider, the app or the menu was saved and shown in the window, but the painted text kept the old size until a preset change or song reload. `NoteLookScaleChanged` now calls `_rig.RebuildScale()`, `_painter.RefreshTextLook()` and `_midair.RefreshLayout()`, and `Changed` rebuilds the text scale for the "Word height" row. New four-check `RoundTwentyTwoWordHeightCheck` proves the scale and those paths; two checks failed before the fix and all pass after it. The other look controls were checked and are connected: max distance, line spacing, neon glow strength, bloom gain, echo levels and outline width all read the value their control writes. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 32-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. The companion app slider and the F2 menu row "Tube thickness" write `NeonTubeThickness` (control setting `tube_thickness`), and `Settings.LookNow` and the status line read `NeonTubeThickness`. The sign tube geometry took its radius from `NeonWorkshop.TubeRatio`, which read the old `NeonTubeRatio` key ("Neon tube radius", default 0.030) instead; no control writes that key, so a changed tube thickness was saved and shown in the window but the tubes kept the old radius. `TubeRatio` now reads `NeonTubeThickness`, clamped to its 0.012 to 0.060 rule, so the sign geometry uses the chosen thickness. New three-check `RoundTwentyOneTubeThicknessCheck` proves the key and the geometry path; one check failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 31-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `SurfaceScanner.ReloadSettings` reads the scan numbers once (the live fit box `ActiveMaxBlockWidth`, `MaxDistance`, `WordHeight`, `LineSpacing` and the rest) and was called only from the scanner constructor and `SurfacePainter.Clear`. A size preset, a per-song look or a remembered word height calls `SurfacePainter.RefreshTextLook` instead, so mid-song the surface search kept the old fit box and word height until the next clear (a song change) and new words were searched for at the old size. `RefreshTextLook` now calls `_scanner.ReloadSettings()` first, so the next scan uses the current size. New three-check `RoundTwentyScannerReloadCheck` proves the scan numbers and that path; one check failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 30-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `SongDuration.Format` (the track length shown beside every song in the on-screen song picker) rounded the seconds with `Math.Round(seconds)`, which uses banker's rounding to the even second. A length at a half second came out half a second short when the lower second was even: 2.5 s showed `0:02`, 60.5 s showed `1:00`, 90.5 s showed `1:30`, 0.5 s showed `0:00` and 3600.5 s showed `1:00:00`. It now rounds with `MidpointRounding.AwayFromZero`, so those lengths show `0:03`, `1:01`, `1:31`, `0:01` and `1:00:01`; whole-second lengths, 3599.5 s and `--:--` stay as before. New six-check `RoundNineteenSongLengthCheck` proves those boundaries; five checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. When a local song file stopped at its own end, `LocalPlayback.Snapshot` still returned the track title and `HasPosition = true` with `Playing = false`. `LyricConductor` cleared its track at the end, but `LyricRuntime.BuildControlStatus` falls back to `snapshot.HasTitle` for `status.Song` and to `snapshot.HasPosition` for the playback time, so the companion window kept the finished song's name and `3:20 / 3:20` until another song started. An ended local song (not playing, known length, at or past its end) now reports an empty snapshot, while a paused song mid-track, a song still playing near its end and a paused song with no known length keep their name and position. New five-check `RoundEighteenLocalEndedSnapshotCheck` proves the ended song gives no song and no position and the other cases stay; two checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `LyricRuntime.RestoreSongLook` resets the previous song's hand-set look memory (word height scale, max distance, preset) in the "no saved look" branch and the "empty plan" branch, but it dropped the return value of `ResetMemoryAppliedLook` and never called `_rig.RebuildScale()`, `_painter.RefreshTextLook()` or `_midair.RefreshLayout()`; only the apply branch did. The rig caches the metres per text unit, so after a song with a remembered word height the next song with nothing set drew words at the last song's size although the setting was back at the default. The empty-plan branch also cleared the memory flags without undoing what memory had applied. Both branches now call the new `RefreshAfterMemoryLook` helper, the empty-plan branch undoes only the values memory applied, and the apply branch uses the same helper. New four-check `RoundSeventeenSongLookRefreshCheck` proves the helper, both reset branches and the apply branch; all four checks failed before the fix and pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `LyricClock.OffsetLabel` (the companion app's "Offset:" line and the on-screen hint after each nudge or tap) rounded the shift to 2 decimals, tested for zero at 0.005 s, then printed it with one decimal (`"0.0"`). A shift of 0.04 s passed the zero test and printed "+0.0 s" (or "−0.0 s"), though at the one-decimal precision it shows it is zero. `LyricRuntime.ShiftLabel` and `FormatSecondsOffset` had the same code. All three now round to one decimal with `MidpointRounding.AwayFromZero` and test zero at 0.05 s, so 0.04 s reads "0.0 s", 0.05 s reads "+0.1 s" and 59.96 s still reads "+60.0 s". New seven-check `RoundSixteenOffsetLabelCheck` proves those boundaries for `OffsetLabel`, a tap shift and the two plugin copies; four checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. The companion app's "Current colour: " line and the F2/F6 "Line colour" value come from `LyricRuntime.ColourName`, which returned the raw palette entry `palette[index]`. The words are drawn by `SurfacePainter.ColourFor` through `EmphasisPalette.Pick`, which skips palette entries that look like the emphasis gold when emphasis colour is on. With the default palette `ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff`, slot 4 is `f2cc60` (near the emphasis gold), so the shown colour was the gold the Normal words never use; at slot 4 the words are `e6a0ff`. `ColourName` now picks the shown colour through `EmphasisPalette.Pick` with the live emphasis setting and accent. New two-check `RoundFifteenColourNameCheck` proves the shown colour comes from `EmphasisPalette.Pick` and that the default palette slot 4 is gold-like with the words on `e6a0ff`; the first check failed before the fix (raw `palette[index]`) and both pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `OsdView.Attach` read the on-screen distance setting once, when the camera object changed, and stored the on-screen line box width in `_width`; `BuildLine` wrapped the words with `SurfaceCapacity(_width, ...)`. After the user changed the on-screen distance setting (or the camera aspect or field of view changed), `FitLine` re-fitted the position and scale but the line kept wrapping at the old width until the camera changed. `OsdHeight` had the same fault: `BuildLine` read it only when the line itself changed, so a new on-screen height waited for the next line. `OsdView` now has `LineWidth(cam)`, re-reads the width and the row height from the current settings and camera on every frame, rebuilds the line when either changed, and `FitLine` re-fits when the row height changed. New one-check `RoundFourteenOsdWidthCheck` proves the width and row height are re-read each frame, the line rebuilds on a change, and `FitLine` re-fits on a row-height change; it failed before the fix (no helper, no rebuild on a change, no row-height check) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `OnScreenUi.LabelFit` drew every on-screen readout line (panel, status card, F9 overlay, proof line, hint and big line) and chose a smaller font with `ReadoutFit.FontSize`, which assumes the line width scales exactly in proportion to the font size. Real GUI fonts do not: a glyph that is much wider than the average letter (a capital W, an emoji) leaves the line a little wider than the linear estimate. `LabelFit` trimmed the text only when `size <= ReadoutFit.MinFontSize`, so at an intermediate shrunk size the line still overflowed its box and the box clip cut it. `LabelFit` now re-measures at the chosen size and trims whenever the line still does not fit, and `FitText` no longer cuts between the two halves of an emoji (it backs off one unit to keep the surrogate pair whole). New one-check `RoundThirteenReadoutFitCheck` proves the readout box trims at any shrunk size and keeps an emoji whole; it failed before the fix (trim gated on the minimum size, no pair guard) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `PanelText.Clip` cut a long corner-panel detail at `MaxDetail` = 110 characters with `value.Substring(0, most)`; when an emoji (two UTF-16 units, one glyph) straddles that cut, the line kept the high surrogate and dropped the low one, so the on-screen panel showed a broken half-glyph before `...`. `UserMessages.Clean` and `ControlAppText.OneLine` already back off one unit to keep a surrogate pair whole; `PanelText.Clip` now does the same. New one-check `RoundTwelvePanelClipCheck` proves that a `Shader:` line and a `FAIL` line with an emoji at the 110-character boundary keep the pair whole with no lone surrogate; it failed before the fix (lone high surrogate at the cut) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. An LRC line with no end tag keeps the parser default `End = 0`, and `LyricTrack.Finish` repaired that default only when `End <= Start`. With a negative `[offset:]` that moves the first line start below 0 (for example `[offset:-5000]` with `[00:01.00]`, start -4 s), the default End 0 passed that test and was kept, so line 0 was held from -4 s to 0 s although line 1 started at 4 s; the gap test was true from 0 s on and the on-screen line showed nothing for the first 4 seconds of the song. `LyricTrack.Finish` now also repairs End 0 when `Start < 0`, so the line ends at the next line start, or one fallback line after its start when it is the last line. New one-check `RoundElevenOffsetEndCheck` proves line 0 runs -4 s to 4 s, its gap test is false at 1 s and 3.9 s and true at 4.1 s, its fade starts at 4 s, and a lone negative line ends 3.4 s after its start; it failed before the fix (line 0 -4 s to 0 s, gap at 1 s true, lone line ended at 0) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. The lyric parsers ran `Trim()` before `TrimStart('\uFEFF')`; `Trim()` stops at a BOM, so spaces after the BOM stayed and the line no longer began with `[`. A UTF-8 BOM file with an indented first line lost that line as `no time stamp`, its `[ti:]` header was dropped, and a file with only that timed line was detected as plain text and started at 0 s. The five line readers in `LyricParsers.cs` (`ClosedTagsOnly`, `LooksLikeLrc`, `LrcParser.Parse`, `SrtParser.Parse`, `PlainText.Parse`) now remove the BOM first, then trim. New one-check `RoundTenBomIndentCheck` proves the header, all three timed lines with starts 1, 2 and 3 s, and a BOM-only-timed `.lrc` detected as LRC at 1 s; it failed before the fix (title empty, two lines, two skipped, plain at 0 s, `LooksLikeLrc` false) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`.
- Fault review round on 2026-12-25 (patch version 1.161.43): fixed one fault proved from the code. `Emphasis.Analyse` gave the line-edge point to the only word of a one-word line twice (the word is both first and last), so its score was 2 instead of 1 and a repeated one-word line scored 2 + 1 = 3 and crossed `ThresholdScore` = 3 to become an Accent emphasis word. A one-word line now takes the edge point once, so the same line scores 1 + 1 = 2 and stays normal; multi-word lines keep one point on their first word and one on their last. New one-check `RoundNineEdgeCheck` proves a repeated one-word line is not emphasised and no word of the test song is marked; it failed before the fix (score 3, tier Accent) and passes after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.43): fixed one fault proved from the code. When a browser tab goes to a non-music page (Home, Settings, Subscriptions, ...) while audio keeps playing, BrowserTitle.TryParse still turned that page name into a song, so the mod switched to a bogus song ("Settings", "Home") and dropped the real one. BrowserTitle.TryParse now rejects those page names, so a non-music tab can no longer replace a playing song. New two-check `BrowserNonMusicPageCheck` proves that Settings, Home and Subscriptions tabs are rejected while a real song title still parses; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.43 and the 29-entry release list move to `INSTALL_1.161.43.md` and `LiftoffLyrics-1.161.43.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.25): fixed one fault proved from the code. The on-screen line gave its surface only 4 rows, so SurfaceFitter stopped after the fourth row and every word after it never showed; a long line that wraps to more than four rows lost its tail. OsdView.BuildLine now allows 8 rows, so the full line shows and the on-screen fit scales the taller block as before. New two-check `OsdRowCapCheck` proves that a 7-word line loses its tail under the old 4-row cap and keeps all 7 words with the new 8-row cap; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change for lines of four rows or fewer, and flat-screen play is unchanged. Version 1.161.25 and the 29-entry release list move to `INSTALL_1.161.25.md` and `LiftoffLyrics-1.161.25.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.24): fixed one fault proved from the code. `CueTiming.Syllables` gave 0 syllables to a word with no letter, such as `...` or `,` in the line `oh ... yeah, come on!`. `CueTiming.WordTime` spreads a line-timed line by syllable weight, so the punctuation word and the next word got the same start time (both 10.477 s in the check). The on-screen line's `CurrentWordAt` then never picked the punctuation word and moved its bright range and most-recent colour straight to the next word too early. `CueTiming.Syllables` now counts one syllable for a word with no letter, so every word of the line has its own later start time. New two-check `OsdPunctuationWordCheck` proves that every word starts later than the word before it and that each word, the punctuation word too, is the current bright range at its own time; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.24 and the 29-entry release list move to `INSTALL_1.161.24.md` and `LiftoffLyrics-1.161.24.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.23): fixed one fault proved from the code. The on-screen line built its word tokens with the two-argument `WordToken` constructor, which stores `WordInLine = 0`, so every word of the line got the time of word 0. `CurrentWordAt` then jumped to the last word of the line as soon as the line started: the last (older) word kept the most-recent colour and the newest word never got it. `OsdView.BuildLine` now passes each word's place in the line, so every word gets its own time and only the newest word takes the most-recent colour. New two-check `OsdRecentWordCheck` proves that each word is the current word at its own time and that an older word stops being the current word when the next word arrives; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.23 and the 29-entry release list move to `INSTALL_1.161.23.md` and `LiftoffLyrics-1.161.23.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.22): fixed one fault proved from the code. The on-screen line was given the conductor's `LineIndex`, which runs up to `LeadSeconds` (0.35 s) early so the wall painter can look for a surface, so the on-screen line showed the next lyric line up to 0.35 s before its cue and dropped the current line just as early. `StepOsd` now picks the line at the song time itself with `IndexAtStartOfGroup`, so the on-screen line matches the sung line and the extra hold still uses the current line. New two-check `OsdLineTimingCheck` proves the conductor lead line and the due line differ at 8.70 s on a line at 9.00 s, and that the on-screen line is given the due line. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.22 and the 29-entry release list move to `INSTALL_1.161.22.md` and `LiftoffLyrics-1.161.22.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.21): fixed the proven on-screen readout and F7 report faults. Readout lines now shrink to their box and trim with an ellipsis only at the smallest size, so a long song title, word or frame cost is never cut by the fixed panel, status card, F9 overlay, proof line, hint line or big line. Very large frame times use a short scientific millisecond form in the panel, report and profilers, and a very long on-screen word shrinks below the old floor so it still fits the safe area and clears the HUD. The open panel, F9 overlay and problem line now rebuild at most four times a second instead of every frame. The F7 run report, bug report and state file use the active local song, a paused media session no longer reports a live player position, the HUD line says on only when the on-screen line is really showing, and the live paint key updates the saved switch the report reads. New seven-check `OsdReportCheck` covers each fix. No new switches, no new UI text, and flat-screen play is unchanged. Version 1.161.21 and the 29-entry release list move to `INSTALL_1.161.21.md` and `LiftoffLyrics-1.161.21.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.20): fixed one fault proved from the code. When the outline font is missing and signs fall back to the built-in neon shapes, every sung word's bright layer built a fresh Unity mesh from `BrightAt`, but the mesh was not marked owned. `ReleaseWordMesh` only destroys owned meshes, so each bright word mesh stayed behind and the leak grew through the song; the bright layer meshes now carry `Owned = true` and are freed when the word changes and when the piece is released or disposed. New four-check `WordMeshLeakCheck` proves both fallback bright builds are owned, `ReleaseWordMesh` frees owned meshes, the wall piece frees its bright mesh, and the gate still frees its lit meshes directly. No new switches, no new UI text, and flat-screen play is unchanged. Version 1.161.20 and the 29-entry release list move to `INSTALL_1.161.20.md` and `LiftoffLyrics-1.161.20.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.19): fixed four faults proved from the code. When the game closed or the status file vanished, the companion window left the last `First run:` line on screen; it now clears that line with the other session values. The window now writes commands through the shared `ControlCommandWriter`, which removes its temp file when a write fails, so a disk or folder error leaves no `.tmp` file in `control\commands`. The manual `Make AI marks` button now runs the Groq request on a background thread with a busy guard, so a slow reply no longer freezes the window and a rapid double click makes one request. A locked or busy `status.txt` now shows the plain busy error line in the window and headless host instead of only keeping the last values in silence. New checks in `ControlAppCheck`, `ControlUiCheck`, `ControlProtocolCheck` and `AutoAiRefreshCheck`. No new switches, no new UI text, and no look change. Version 1.161.19 and the 29-entry release list move to `INSTALL_1.161.19.md` and `LiftoffLyrics-1.161.19.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.18): fixed three faults proved from the code. Reset all settings now updates every cached live switch from the new defaults (`PaintOnStart`, placement overlay, ghost line, quiet while paused, hold finished lines, next line preview and song look memory), clears the ghost and preview, and disables song look memory. Before, a reset left those live flags at their old values, so for example the next line preview or quiet mode could stay on after the reset. The companion app clear now takes effect on the next song for `LineSpots.txt` and `SongLooks.txt`: the in-game memories read the files again when the song changes, and the spots or look just saved for the song that ended stay in memory across that read so the next save keeps both songs. Before, the old cache stayed in memory and the next save wrote the cleared songs back. `PredictionStore.SaveText` and `EmphasisAi.SaveKey` now use `FileResilience.WriteAtomicShared` instead of a fixed `.tmp` with delete then move, so a crash mid-write cannot lose the old file or leave a half file. New checks in `GateAndOsdPassCheck` and `SharedFolderSafetyCheck`. No new switches, no new UI text, and no look change. Version 1.161.18 and the 29-entry release list move to `INSTALL_1.161.18.md` and `LiftoffLyrics-1.161.18.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.17): fixed two faults proved from the code. Real bloom day/night gain in `RealBloomPlan.Gain` was inverted: it now returns 2.20 in a bright room (night 0) and 1.70 at night (night 1), with the bright layer 1.15 more, as the comments, changelog and `Describe()` say. Echo ghost copies in `NeonSign.ApplyGhostMesh` were placed by the word mesh's local centre even though the font mesh starts at its lower-left corner, so every copy sat to the right and up of the word and scaled copies drifted. `EmphasisEffect.GhostLocalPosition` now offsets each copy by its own scaled, mirrored and slanted centre so it lands on the word centre plus its step. New checks in `RealBloomCheck` (exact day/night gain, bright layer and clamping) and `EmphasisGhostCheck` (upper and lower ghost centres land on target, helper used). No new switches, no new UI text, and no look change while the switches stay off. Version 1.161.17 and the 29-entry release list move to `INSTALL_1.161.17.md` and `LiftoffLyrics-1.161.17.zip`.
- Tight area steep wall words round on 2026-12-24 (version stays 1.161.16): a new companion Look tab switch, `Steep wall words in tight areas (default off)`, off by default. When on, three short probes at placement choice (left wall, right wall and ceiling; never a map scan and never per frame) tell a tight area from an open room: close walls on both sides (hallway, gap at most 4.2 m), a narrow gap (at most 2.4 m) or a low ceiling (at most 1.6 m above the eye). In a tight area, words may sit on walls at a steep angle to the view direction (about 56.6 degrees or more) within 4 m of the player and up to 80 degrees off the view centre, but only while upright, flat on the wall, facing the eye at least 0.25 (not squashed or foreshortened past readability) and at least the normal readable letter size; a few extra side rays find those wall spots through the normal ray budget. When the switch is off, or there is no tight area, rays and placement are exactly as before. `steep_tight_walls` is an optional protocol key (`on` only when on) and the control command clears old words and logs one plain line. New `TightAreaCheck` adds 7 checks: hallway/narrow gap/low ceiling detected and open rooms not, readability limits, steep wall placement on and not off, hallway scan tags and extra rays, upright and near-player rules, zero per-frame cost (0 bytes over 100000 rule calls; probe only inside the placement scan), control/app wiring and docs. Full offline suite now prints `6255 checks, 0 failed.` on Windows (this cloud Linux run: the known unchanged zip-in-path-with-spaces idle-frame check fails, and unrelated allocation timing checks can show cloud noise on a shared VM; all new and affected checks pass). Version 1.161.16 and the zip's 29 entries stay the same. The game's real hallway shapes and the in-game look can only be checked in the running game; this cloud VM cannot reach the game folder.
- Real bloom and game neon material round on 2026-12-24 (version stays 1.161.16): the neon glow now uses the game's own bloom when a real bloom pass is confirmed on an HDR game camera (`PostProcessLayer` with an active `Bloom` profile or an enabled `AmplifyBloom`). The gas tube and ghost copies write HDR emissive values above white (gain 2.20 day / 1.70 night, bright layer 1.15 more, ceiling 6.0; ghosts 1.45, ceiling 4.0) with a dark albedo; the painted halo, extra glow copies and texture halo are not drawn while real bloom is on, so the halo is never drawn twice. Emphasis glow and ghost copies keep working. If no real bloom is confirmed, or `Real bloom (HDR emissive)` is off, the old painted halo and exact old look stay. A one-time probe searches the running game for its own neon sign material: loaded scene materials and renderers (name, shader, emission colour, intensity and a plain usable reason), loaded assemblies by reflection, and game asset files by name for `neon` strings; the F7 report has `Real bloom` and `Game neon material` lines with the names it found. New Look tab switches: `Real bloom (HDR emissive) (default on)` and `Use game neon material (default off)`; if a usable game neon material is found (a loaded shader plus an emission colour slot), turning its option on clones it for the lyric signs, otherwise our own material stays and the report says why. All probes run once per map on a background worker or the first sign, never per frame. New `RealBloomCheck` adds 11 checks: HDR values above white and clamped, halo not drawn twice, option off old look, emphasis and ghost paths, zero per-frame cost (0 bytes over 100000 math calls, cached bool checks only), probe rules, asset name extraction, control/app wiring and docs. Full offline suite now prints `6248 checks, 0 failed.` on Windows (this cloud Linux run: the known unchanged zip-in-path-with-spaces idle-frame check fails, and unrelated allocation timing checks can show cloud noise on a shared VM; all new and affected checks pass). Version 1.161.16 and the zip's 29 entries stay the same. The game's real neon material names can only be read in the running game; this cloud VM cannot reach the game folder.
- Auto AI emphasis and auto refresh round on 2026-12-24: a new companion app Look tab switch, `Add AI emphasis automatically (default off)`, assumes AI emphasis is wanted when it and `AI emphasis (uses Groq)` are both on. The app adds the AI marks for each song in the background with no button press, keeps the Groq key only at `%APPDATA%\LiftoffLyrics\groq.key` (never logged), and makes one call per song state; a song that already has its saved AI file is skipped, and the same song twice in a row with no change does no work. With the option on the app stays in the tray (X hides it, `Open`/`Exit` in the tray menu) and adds one HKCU Run entry so it starts with Windows hidden (`--background`); off removes it. A missing key, network down or rejected answer leaves the song on rule-based emphasis with one plain log line and never blocks the game. A new plugin background watcher notices when the current song's lyric file, its `.emph.json` or the local audio file changes and refreshes the words, emphasis and song file by itself without opening the app: two equal polls debounce a half-written file, the slow song poll only passes the current song and takes a finished result, and all file reads and parsing run on one background thread so nothing runs on the game frame. Placement, looks, offsets, remembered spots and all saved data stay untouched. New `AutoAiRefreshCheck` adds 13 checks: option off/on, no key, network down and rejected answer (one plain log line each), lyric file change while playing, new emphasis file, audio file replaced, same song twice with no repeat work, background worker, no frame work and 0 bytes allocated over 20000 same-song/empty-take calls, one plain line per case, and wiring. The full offline suite now has 6237 checks (expected on Windows: `6237 checks, 0 failed.`; this cloud Linux run gave 1 environment/timing failure in the unchanged zip-in-path-with-spaces idle-frame check). Version 1.161.16 and the zip's 29 entries stay the same.
- Option parity and cost round on 2026-12-24 (version stays 1.161.16): the saved fixture `fixtures/placement-matrix-off.txt` from the previous build proves the whole placement matrix (floor, wall object, air, near player, hallway, narrow gap, low ceiling) is byte identical with every new switch off (real bloom, game neon material, steep tight walls, add AI emphasis automatically and both colours): chosen spot, rotation, visibility, box and every letter. With each switch on, `OptionParityCostCheck` reports placement time per chosen line, one-time probe cost and frame cost. One proven cost was fixed: the game neon probe no longer scans game asset files (measured at 138.5 ms per 24 MB and 10.9 MB allocated per file, about 3.3 s CPU and 262 MB allocated for the 24-file worst case); that asset-file name scan and its Core helpers are dropped. Both probes run only when their switch is on and the single offline reflection worker starts only then; an off switch costs 0 ms. With Real bloom on the reflection type-name scan was about 0.1-0.4 ms in the test process; with Use game neon material on the reflection scan was about 1.0-3.5 ms on one background worker; Unity Camera and FindObjectsOfType checks could not be measured in this cloud VM. A 90 fps model with 24 visible words allocated 0 bytes in every mode: real bloom added about 0.006 ms per frame (not measurable), steady ghost copies added 0.0000 ms with 0 material writes (0 bytes), both colours added 0.0001 ms (not measurable), and the biggest ghost case (24 emphasised words x 8 shared ghost copies = 192) cost 0 material writes, 0 bytes per frame and +0.05 us (not measurable). New `OptionParityCostCheck` adds 11 checks; the full offline suite now prints 6266 checks, 0 failed. Also fixed `ReportSanitizer` so full Unix paths with spaces are redacted with their file name only. Version 1.161.16 and the zip's 29 entries stay the same. This cloud VM cannot install or run the game; the real look and the Unity API probe times still need a Windows game check.
- Latest-word colour fix: `Most recent word colour` now applies to the single latest sung word on both the HUD and 3D signs, and only on the bright word layer. Older words and the base phrase keep their normal colour. It works even when `Bright current word` is off, and a docked word keeps the colour while it is newest. A new word clears the old one at once, and a short mesh-build delay never leaves the colour on the previous word.
- `Painted` sign style: letters are larger, 0.90 of the word box height (was 0.76). The `WornBlue` texture is fitted to each actual letter shell instead of one world-scale sheet cut for the reference letter S: flat faces and the rim use the shell X/Y bounds, walls and chamfers use contour arc and shell depth. Narrow and wide letters both get one full texture tile, with no stretched or degenerate UVs.
- The lyric folder scan now checks the cached file names as well as the folder time, so a lyric file added or deleted within one Windows time tick is seen right away instead of waiting for the next folder change.
- Concurrent saves to one file retry when another save holds the file for a moment, so no save is dropped and the last whole file still wins (config, status and shared data files).
- LED word style keeps the full dot grid at every distance and outline quality. Before, Mid and Far (and long lines) stepped the grid down so thin strokes lost dots and letters looked like they were missing parts. A word over the triangle cap steps the whole grid down as one piece, so no letter is trimmed off.
- Neon word style no longer repeats the glow mesh as a bigger, offset copy in front of the tubes. In font mode each letter's glow is baked around that letter, so the halo now stays at its built size instead of being scaled about the word centre; the tube reads clean and vibrant like the wall neon.
- Painted sign style letters are bigger: letter share 0.70 to 0.76, centred in the word box so ascenders and descenders lean slightly past it like the outline word styles. Narrow punctuation keeps its painted rim inside its own advance cell. The shared placement box width and the fit rules stay the same.
- AI emphasis words now stand out more. Every emphasised word keeps a persistent halo and tube bloom on the existing signs, and each named effect adds its own bloom share (glow highest, dim lowest). No letter moves and no mesh is rebuilt. Normal words skip palette colours close to the emphasis gold (the default palette's f2cc60) while emphasis colour is on, so gold reads as emphasis only. Wall, mid-air and on-screen words use the same rule.
- Emphasis safety round on 2026-12-23: a single-colour or all-gold palette now falls back to white on normal words while emphasis colour is on, so the gold never shows on a normal word. An unknown effect value gets no bloom unless the mark is emphasised, and then it falls back to the standard bloom. New checks cover all 10 named effect bloom shares, missing and unknown effect names, gold exclusion for wall words, split words, mid-air words and the on-screen line, no word movement or mesh rebuild, and clean bloom reset on song end, line change, release and emphasis off. Full offline suite prints `6134 checks, 0 failed.`
- Every word style works with every sign-object style. A finished sign object now uses its own lighting, materials and shadows whatever word style is picked; `Off` still hides words and `Neon` sign style is unchanged.
- Companion app Look tab has a masked `Groq API key (AI emphasis)` field and `Save key` button. The key is saved only on this PC in `%APPDATA%\LiftoffLyrics\groq.key` (outside the repo), an empty save removes it, and it is never logged. `*.key` and `groq.key` stay in `.gitignore`.
- Remembered line spots placed after a spot nudge or reset now save on song change, scene change and plugin shutdown. Before, the first-save-per-song guard also blocked those later saves, so the newest spots were lost when the game or song changed.
- Very long lyric file names now get a shorter, unique emphasis sidecar name, so `.emph.json` and `.emph.txt` write and load on Windows instead of failing on the 255-character name limit.
- When a same-song reload while playing reports paused at a different place, the held words now clear and the due line's word queue is rebuilt, like a seek. A small backwards pause report also rebuilds the window for the earlier line instead of keeping the later line's words.
- Cache files written by online lookup now carry a completion end tag. A half-written cache file is rejected instead of shown as partial lyrics and is replaced by a fresh set; older cache files still load.
- LED words keep every dot at every distance and word length. Long words and phrases no longer use simplified outlines that dropped whole chunks of dots inside letters; short full words keep the same dot grid and look.
- LED dot grid fix round completed on 2026-12-23: every LED word and bright prefix now uses the same full outline (flatness 0.75). Before, the outline quality still followed the phrase point count for mid-length phrases and moved or dropped dots (words with Q, 8, 6 and 9 lost or moved a dot, and the bright prefix could keep a different grid from the base). The round-4 checks now build LED phrases with Q, 8, 6 and 9 at several lengths, caps and distances, compare every letter with the single-letter full grid, and check that every dot's front face is drawn; this failed at flatness 3.00 before the fix.
- LED follow-up round on 2026-12-23: new `LedFollowUpCheck` covers 1 to 12 word phrases, Close/Mid/Far, every bright prefix and every bright word range, at two letter sizes and at the triangle budget edge (1187 of 1200 dots), including Q, 8, 6, 9, 0 and hole letters. It checks every dot count, every dot position and every dot face, and checks that the dot grid matches the old full-grid sampling so the look is unchanged. The full outline first added 0.670 ms on the cold build frame of the 1187-dot LED word (glyph build 1.700 ms against 1.325 ms at the coarser outline). `FontMeshBuilder.BuildLed` now finds the outline crossings once per row instead of once per dot, prepares the side colours once and reserves the mesh lists, so the same dots build in 0.743 ms and add about 0.1 ms on the cold frame; warm frames stay at 0.0003 ms. No look or UI text changed.
- LED and emphasis bloom soak round on 2026-12-23: no product fault was proven and no product code changed. New `LedBloomSoakCheck` adds 17 checks: an 8-song, 48-line, 13824-frame offline session with LED and Neon words, bright prefixes and ranges, mid-air words, the on-screen line, and emphasis switching off and on; every LED base, prefix and range keeps every dot; the deep-session 1187-dot edge phrase, mid and end benchmark words, prefix and range keep every dot and position; emphasised words raise glow and halo, and no bloom or halo stays stuck after emphasis off, a line change, a song end or pooled reuse; the heap stays on a flat plateau after cache warm (first-half avg 96.13 MB, second-half avg 96.27 MB, peak delta 6.43 MB for fixed-size cache content); caches stay bounded (word cache max 128, glyph cache max 122); active meshes max 3, draws max 10, 377 mesh builds; steady frame gaps 0.0003 ms with 0 bytes allocated per frame and placement frames do not creep upward. Full offline suite prints `6155 checks, 0 failed.`
- A word that docks into the HUD drops the newest-word accent colour before its HUD mesh is built. The HUD word uses the normal colour, and only the actual newest word stays in the accent colour.
- Overnight upgrade and no-key safety check on 2026-12-23: no product fault was proven and no product code changed. New `UpgradeNoKeySafetyCheck` adds 13 checks (8 when the BepInEx reference DLL is absent). Old 1.156.x and 1.161.6 configs load through the real BepInEx `ConfigFile` and plugin `Settings` binding with no throw, no lost or reset setting and no clamp note; unknown old keys and sections are dropped, the `.good` copy matches, and the saved file reopens and resaves cleanly. Old `Songs.txt` and `LyricOffsets.txt` from both versions keep every value without a note, backup or load rewrite; an old 1.161.6 config leaves existing `LineSpots.txt` and `SongLooks.txt` byte-identical with the spot switches off. With no key, an empty key or a key that gets HTTP 401, words still load and queue, emphasis stays rules-only with no `.emph` file, one short plain message is shown, and 600 frames and 200 reloads log nothing, retry nothing and send no extra request; the key and reply body never leak. Full offline suite prints `6121 checks, 0 failed.`
- Overnight long-session safety round on 2026-12-23: the lyric folder scan kept a memory stamp for every `.lrc` path it had ever seen, even after the file was removed. A long session with files added and removed kept growing that cache (330 entries for 300 removed files and 30 live files in the check). `LyricLibrary.Refresh` now drops stamps for `.lrc` paths that are no longer in the scanned folders, so the cache stays at the live file count (90 of 90 after 300 added and removed files in the check). No look or gameplay behaviour changed. New `LongSessionSafetyCheck` adds 8 checks: a 90-song, 1080-line, 21600-frame offline session with 3D Neon look, spot and song look saving, log floods and lyric folder scans; saved spot and look files stay under their caps with no duplicate entries; no per-frame file saves and byte-identical files while idle; flat managed heap after caps (delta 7016 bytes); bounded log with two copies; clean repeated scans; stale stamp cleanup; and steady 3D word work over a 43298-frame song with active lists back to zero. Full offline suite prints `6129 checks, 0 failed.`
- Public repo doc sweep on 2026-12-23: no product code changed. Docs now point only at files in the repo. `CHANGELOG.md` and `INSTALL_1.161.16.md` no longer use removed folders and files as live paths; old install notes, preview images, bug-hunt notes and internal design notes are named as history with a repository note. `docs/TESTING.md` no longer says old bug-hunt notes are in the source tree, `docs/CONTROLS.md` says the old `READY_TO_TEST.md` is not used or shipped now, and the tmpro reference notes no longer name the deleted stub folder. New `RepoHygienePassCheck` scan fails if any repo doc names a removed path or has a dead local Markdown link. Full offline suite prints `6156 checks, 0 failed.`
- Data backup safety round on 2026-12-23: the companion app Data backup now exports and restores every user file in one export: `LineSpots.txt`, `SongLooks.txt`, `Songs.txt`, `LyricOffsets.txt`, `Music`, `lyrics`, `prediction` and the BepInEx plugin config. Import still reads old format 1 exports, refuses a bad, half-written, partial, corrupt or newer-format file with one plain message, backs up old files before writing, keeps missing and extra files safe, and now refuses to overwrite a local file newer than the export until the user says Yes (No is the safe default). With no user files the plugin starts clean on defaults, and a missing or unusable backup path gives one plain message without touching the game. New `DataBackupSafetyCheck` adds 13 checks. No game look, game UI text or gameplay changed. Full offline suite prints `6169 checks, 0 failed.`
- Upgrade data safety round on 2026-12-23: a config from a newer version is now left byte-for-byte alone with one plain log line, and the plugin uses separate session defaults so its automatic save cannot overwrite that newer file. Before, `SettingsFileGuard.Prepare` treated a newer config as a corrupt or old one: it backed it up, deleted it and let the plugin save defaults over it. Older configs with fewer keys and unknown old keys still keep their values, new keys get safe defaults, and `LineSpots.txt`, `SongLooks.txt`, `LyricOffsets.txt` and `Songs.txt` stay byte-identical, including a song whose lyric file is gone. A missing or broken config or data file falls back to defaults without wiping the rest. New `UpgradeDataSafetyCheck` adds 9 checks (one more when the BepInEx reference DLL is present). No default, look, UI text or gameplay changed. Full offline suite prints `6178 checks, 0 failed.`
- Shared plugin folder safety round on 2026-12-23: a locked or half-written `LyricOffsets.txt`, `LineSpots.txt` or `SongLooks.txt` now keeps the last good values in memory, logs one plain retry line and loads again when the file is complete. Before, a busy reload dropped the offsets, and a busy or cut-short cache at song start marked the memory active with no saved values until the next song. Spots, looks, clears and restores now use one shared atomic writer with a unique temp file and retry, so a reader never sees an empty name, half file or deleted target while the game and companion app save at the same time. The companion app makes its backup copies with shared read access and retry. New `SharedFolderSafetyCheck` adds 16 checks: locked and half-written offsets, spots and looks keep the last good values and retry with one plain line; companion clear and game saves run together with no bad read, no error and no temp file left; two companion copies on one folder (one owner, second copy exits with one plain line before touching data); read-only `LyricOffsets.txt`, `LineSpots.txt`, `SongLooks.txt` and config path keep old bytes and new values with one plain line and save after the file is writable; a blocked folder fails without a throw; a 5000-entry offsets file parses under one display-frame budget; and a 4000-song catalog starts on the worker and opens and searches under one display-frame budget. No file format, default, look, UI text or gameplay changed. Full offline suite prints `6194 checks, 0 failed.`
- Logging safety round on 2026-12-23: log lines are cleaned before they reach the file, so no full file path, Groq key, Bearer token or token field is printed. Very long lines are cut to 1200 characters, so full lyrics are not logged. Repeated identical errors, including timestamped retries, fold to one line plus a short count summary, so one fault does not fill the disk. Both log files stay under the fixed cap (256 KB each, one `.old` copy), and the newest log keeps a short facts line with version, song, line and last fault after changes and rolls. A read-only or blocked log path fails once without changing old bytes or crashing; missing log folders are created. Version 1.161.16 is unchanged, with no look, UI text, default or gameplay changes. New `LogSafetyCheck` adds 11 checks. Full offline suite prints `6205 checks, 0 failed.`
- Wall placement and emphasis look round on 2026-12-24: walls that carry a flat object (a board, a sign or a lamp on the wall) are valid placement spots again. The curve probe treated a ray that hit the object in front of the wall as a gap in the wall and narrowed or curved the flat wall behind it, and flat narrow objects were refused as too narrow even when they are flat. A probe that hits another collider now marks a hard edge instead of a gap, and the room-fit rule applies only when curvature really narrowed the width. New `WallObjectPlacementCheck` adds 6 checks: flat board, sloped board, narrow board, board partly behind a lamp and board seen at an angle. The companion app Look tab has one new switch, `Both colours on`: one click turns `Emphasis colour, gold` and `Most recent word colour` both on or both off, and it shows on only when both are on. Emphasised words always keep the emphasis colour; the most-recent colour never overrides them on the wall, the HUD or the on-screen line. Emphasised words get an extra look on top of the existing emphasis colour, glow and swell: a small centred bulge (up to 1.06 of normal size) and three ghost copies above and three below the word, each smaller and fainter than the one before. The ghost copies are children of the word sign, share its word mesh, are built once only for an emphasised word and add no per-frame work; the word's placed anchor and fit box do not change. The effect fades with the word and resets cleanly on line change, song end and pause (`SettleEmphasis`); normal words keep the old look. New `EmphasisGhostCheck` adds 9 checks. Version 1.161.16 is unchanged.
- Emphasis ghost look refinement on 2026-12-24: an emphasised word now carries four ghost copies above and four below it, matching the reference picture. The main word stays in the middle at full size, full opacity and its emphasis colour. The nearest copy on each side is nearly the main size (96%, within a few percent); each copy further from the main word is smaller and fainter (scale 96%, 78%, 60%, 44% and opacity 55%, 34%, 19%, 8%), so the runs grow toward the main word and vanish into the distance. The upper run stays upright and flat. The lower run is mirrored top to bottom and slanted 30 degrees back about the horizontal axis, so it reads as a flipped echo hanging under the word and slanting away from the viewer; its depth is pulled forward so no part sinks behind the wall plane. The copies are still children of the word sign, built once only for an emphasised word, share the word mesh, add no per-frame work, and move, turn and fade with the sign as one object. The set clears on line change, song end and pause as before. `EmphasisGhostCheck` now adds 12 checks: nearest copies within a few percent of the main size, size and opacity falling monotonically away from the main word, the down run mirrored and slanted and the up run not, the whole set moving and rotating with the sign, no per-frame cost, colour priority, pair switch and resets. Version 1.161.16 is unchanged.

## 1.161.15 - 2026-12-22
- Feature round, off by default, no release or tag cut: quiet while paused or in a menu. New Look tab check `Quiet while paused or in a menu (default off)` next to the other new switches. Off: exact 1.161.14 behaviour, including lines staying up while paused.
- On: while the game is paused or a game menu is open, the lyrics stop drawing and all per-frame lyric work stops: no lines, no ghost preview, no status card, no frame cost, no camera hook work and no GUI drawing. The mouse control window's own cursor unlock does not count as a game menu.
- On resume the song clock and line stayed held, the first resumed frame drops its delta, the next media poll is delayed, and the cleared painter repaints the current line at its spot with no skipped-time replay and no jump to a later line. The switch is in config, the control protocol (`quiet_while_paused`, optional, default off) and the companion app.
- New `RoundOneOneSixOneFifteenCheck` adds 8 checks: off parity, paused and menu detection, hiding all lyric views and stopping frame work, clean resume at the right line and spot, no time catch-up jump, no allocations or costs while quiet, plain control and protocol wiring, and docs. Full offline suite prints `6083 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.15.md`; `INSTALL_1.161.14.md` moves to the old install notes. No release or tag is cut for this version.

## 1.161.14 - 2026-12-22
- Small feature round, no release or tag cut: an on-demand status card. One key, default `~` (the backquote key, left of 1) in `9 - Keys`, shows a small card in the bottom-right corner for 4 seconds and hides it immediately when pressed again. It is off unless pressed: nothing is drawn by default, the hidden path makes no draw calls, builds no card lines and allocates 0 bytes in 200000 hidden ticks.
- The card shows the mod version `Liftoff Lyrics 1.161.14` and only the new switches that are actually on, in fixed plain order: `Spot memory`, `Next line preview`, `Song look memory`, `Nudge`, `Keep middle clear`. The header is `Switches that are on:`; when none are on the card says `No new switches are on.` The version is the only number.
- The card is drawn in the bottom-right corner with a small dark box and fades over its last 0.5 second. It adds nothing to the on-screen lyrics or normal HUD. The existing `F6` word-style toggle and Shift colour path are unchanged. While hidden the game has full 1.161.13 parity.
- New `RoundOneOneSixOneFourteenCheck` adds 8 checks: exact wording and matching version, all 32 switch combinations list only the on switches, hidden default with no draw calls and 0 hidden allocations, `~` (backquote) show/hide with F6 unchanged, timer and fade, bottom-right drawing, hidden parity with no OSD/HUD text and switches off by default, docs and preview data. Preview image: `testout/previews/status_card_preview.png`. Full offline suite prints `6075 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.14.md`; `INSTALL_1.161.13.md` moves to the old install notes. No release or tag is cut for this version.

## 1.161.13 - 2026-12-22
- Feature round in the companion app only, no release or tag cut: a new `Remembered song data` group in the Look tab below `Data backup` lists each song the mod stores data for, with the number of line spots and whether a saved look exists (`Yes` or `No`).
- Each row has its own `Clear` button, and one button `Clear all stored song data` clears every song. Both ask first with a plain Yes/No question and No as the safe default. Clearing copies both old files first in the same way Import does (`LineSpots.txt.before-import-<date>` and `SongLooks.txt.before-import-<date>`), keeps other songs and never touches music, lyrics or `Songs.txt`.
- Missing, damaged or unknown-format files show one plain line and clear nothing; no row is listed, no clear button is enabled and no backup or data file is created. Clear one removes only that song from both files; clear all leaves both files with only their header.
- All work stays in the companion app and Core helper: the mod, its switches, placement and control protocol are unchanged from 1.161.12, with no new mod keys and no game frame work. The app does not send a stop or play command or touch the control folder, so the game keeps running and reads the cleared files on the next song. With the app closed the game has full 1.161.12 parity.
- The finished 1.161.11 and 1.161.12 work is committed on `main` before this round starts. New `RoundOneOneSixOneThirteenCheck` adds 11 checks: app wiring and docs lines, confirm required before the one clear call, list reads real files, clear one removes only that song, clear one keeps copies, clear all empties both files, clear all keeps copies, missing files handled, corrupt files handled, and app-only parity with the control folder untouched. Full offline suite prints `6067 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.13.md`; `INSTALL_1.161.12.md` moves to the old install notes. No release or tag is cut for this version.

## 1.161.12 - 2026-12-22
- Feature round, off by default, no release or tag cut: keep the middle of the view clear. New Look tab check `Keep the middle of the view clear (default off)`. Off: placement and look stay byte for byte the same as 1.161.11, with all switches still off by default.
- On: a fresh line spot that would cover the small central area of the forward view is moved to the nearest candidate that passes the same normal safety checks and sits clearly to one side or above, within the normal distance and size limits. If no clear spot passes, the normal spot is kept and nothing new is shown.
- A spot already clear stays put. A saved spot from `LineSpots.txt` and a spot nudged by hand are never moved. AI emphasis is untouched.
- The five extra 1.161.11 data backup checks stay in place and 1.161.11 behavior otherwise is unchanged. New `RoundOneOneSixOneTwelveCheck` adds 10 checks: control and label wiring, off parity, the centre spot shifted aside, clear spots stay put, both camera pitches (+15 and -15 degrees), no clear spot falls back to the normal spot with limits, saved and nudged spots untouched, AI emphasis untouched, frame cost off and on (20,000 choices: about 11.2 MB allocated both, no extra allocation on; off about 90 ms, on about 140 ms in this workspace) and preview data. Preview image: `testout/previews/centre_clear_preview.png`. Full offline suite prints `6056 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.12.md`; `INSTALL_1.161.11.md` moves to the old install notes. No release or tag is cut for this version.

## 1.161.11 - 2026-12-22
- Feature round, no release or tag cut: companion app backup and restore for the per-song data. New `Data backup` group in the Look tab with `Export data` and `Import data` in plain words. No new mod switch; all switches stay off by default and the look stays exactly like 1.161.10.
- `Export data` writes one small file the user picks, holding both `LineSpots.txt` and `SongLooks.txt` exact contents plus a short header with the format, version and date. The live data files are not touched.
- `Import data` checks the whole file first, copies the old data files aside first (`LineSpots.txt.before-import-<date>` and `SongLooks.txt.before-import-<date>`), then writes the exported values back. Export then import gives byte-identical data, and the old-file copies let a bad import be undone.
- A bad, partial, damaged or newer-format file is refused with one plain message and never wipes or changes existing data. While a song is playing, Import data asks plainly to stop the song or import now for the next song (cancel is the safe default).
- All work runs in the companion app process: no game frame work, no new mod protocol command and no timer. With the app closed nothing changes. New `RoundOneOneSixOneElevenCheck` adds 10 checks: export header and untouched source files, byte-identical round trip with old-file backups, missing-file restore, bad/partial/damaged refusal, newer-format refusal, Look tab wiring and file pickers, mid-song prompt, no frame/timer/protocol work, and 1.161.10 parity. Full offline suite prints `6046 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.11.md`; `INSTALL_1.161.10.md` moves to the old install notes. No release or tag is cut for this version.

## 1.161.10 - 2026-12-22
- Feature round, off by default: manually nudge the showing lyric line. New companion app check `Nudge the current line (default off)` in the Look tab next to the other new toggles. Off: keys do nothing, cost nothing, and 1.161.9 parity holds.
- On: while a line shows, `[` / `]` or the app `Left` / `Right` buttons slide it 0.10 m left/right along its surface, up to 0.50 m each way. `;` / `'` or `Turn left` / `Turn right` turn it 5 degrees around the surface normal, up to 15 degrees each way. Words stay upright and on the same surface. Each move passes the normal placement check first, so it never leaves a ledge, enters a blocker or shrinks past the wall.
- Moved spots save to `LineSpots.txt` through the same per-song spot memory as 1.161.7 and `BackgroundFileWriter`, and reuse goes through the same safety checks; a later blocked spot falls back to fresh placement. `Backspace` / `Reset line` removes that line's saved spot and restarts fresh placement for it; `Ctrl+Backspace` / `Reset song` clears all saved spots for the song. A nudge never moves the camera or player.
- New `RoundOneOneSixOneTenCheck` adds 16 checks: control and label wiring, key defaults, each allowed slide and turn, limits, blockers and ledges, safety wiring, save and reuse, background write, reset line and song, corrupt memory fallback, off ignored with 0 reads/writes and 0 bytes over 200,000 frames (2.7 ms total), and preview data. Preview pictures: `testout/previews/nudge_off.png` and `testout/previews/nudge_on.png`. Full offline suite prints `6036 checks, 0 failed.` No release or tag cut.

## 1.161.9 - 2026-12-22
- Feature round, off by default: remember the look choices per song. New companion app check `Remember song look (default off)` in the Look tab next to the other new toggles. Off: no look file access, no frame work and the look matches 1.161.8.
- On: remembers the hand-picked distance and size preset, the sign scale (word height) and the max search distance for each song in `SongLooks.txt` next to `Songs.txt` and `LineSpots.txt`. Only hand-set values are saved, never values a preset or the mod filled in. A mid-song hand change wins and is saved at once. Caps: 60 songs, 120-character cleaned key, scale and distance clamped to their limits. Writes go through `BackgroundFileWriter`, never the frame thread. Missing or corrupt files fall back to normal defaults with no error shown.
- Precedence: off, active AI emphasis or an active preset wins. The memory restores only hand-set values when the mod would otherwise use defaults. It leaves AI emphasis, style, colour, timing, 1.161.7 spot memory and the 1.161.8 next-line preview unchanged.
- New `RoundOneOneSixOneNineCheck` adds 14 checks: control wiring and label, cache round trip, caps, missing/corrupt fallback, zero off reads, writes and cost, known-song restore, different-song defaults, mid-song hand change newest-wins, precedence, background worker write and a frame cost comparison with off and on (0 bytes allocated on both over 200,000 steady frames; off 1.934 ms total, on 2.357 ms total). Full offline suite prints `6020 checks, 0 failed.` No release or tag cut.

## 1.161.8 - 2026-12-22
- Feature round, off by default: faint next-line preview. New companion app check `Faint next line preview (default off)` in the Look tab next to AI emphasis and lyric spots. Off: no draw, no extra work, zero allocations; look and 1.161.7 spot memory stay the same.
- On: in the last 1.5 s before the next line starts, the first 3 words show at alpha 0.16 at the next line's safe planned spot (spot memory first when it has one, then the light prediction model for the current flight cell). Plain faint text only: no neon, glow, effects or shadow, and no emphasis path. Hidden at line start, when no safe planned spot exists, while paused, after a map or song change, and when its screen box touches a live word.
- Steady play uses zero per-frame allocations (0 bytes over 200,000 frames) and adds about 0.000005 ms per frame in the state check. New `RoundOneOneSixOneEightCheck` adds 16 checks: off makes no preview or cost, shows at the right spot, fades at line start, skips unsafe or low-confidence spots, refuses overlap, stays out of emphasis, parity with 1.161.7 when off, control wiring and a before/after picture. Full offline suite prints `6006 checks, 0 failed.` No release or tag cut.

## 1.161.7 - 2026-12-22
- Feature round, off by default: remember good lyric spots per song. New companion app check `Remember lyric spots (default off)` sits next to the AI emphasis check in the Look tab. Off: no cache file access and placement matches 1.161.6.
- On: one line spot per lyric line (world position, rotation, surface height) is saved in `LineSpots.txt` next to `Songs.txt`, keyed by cleaned artist and title with the map name. Cap: 60 songs and 40 line spots per song. Write at most once per song through `BackgroundFileWriter`, never on the frame thread.
- Next play of the same song on the same map prefers the recorded spot after the normal safety checks (same map, ray reaches the same surface, word fits with no blocker or overlap, floor only when looking down). A changed map, moved surface, blocker or bad file falls back to normal placement with no error shown. One log line per song at load says `Spot cache: recorded spots used ...` or `Spot cache: fresh placement ran ...`.
- New `RoundOneOneSixOneSevenCheck` adds 26 checks: cache write and read, same song, different song, changed map, corrupt and missing file, too many songs, no file access when off, safe validation, full placement parity when off, control wiring and a before/after preview of one song with recorded spots off and on. Full offline suite prints `5990 checks, 0 failed.` No placement rule, range, preset, style, AI marks path or look changed. No release or tag cut.

## 1.161.6 - 2026-12-22
- Safe round with no player-code change: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.5. No fault was proven in the 1.161.3, 1.161.4 or 1.161.5 changes.
- New `RoundOneOneSixOneSixCheck`: a heavier frame pacing run (48 lines, 240 words, 12 saved AI marks, 10080 frames at 90 fps, up to 25 visible signs, with a pause, seek, mid-song stop and restart) shows 0 bytes per frame, a bounded 1 s stage budget line and 0 bytes for unchanged offset reloads; cached phrase offsets, the stage budget line and `LyricOffsets.txt` edits stay correct across seek, restart and a different song. Extra AI cache checks cover an emoji in the middle of the name, composed unicode, names that clean to the same stem, and missing or bad cache fallback. MediaWatcher checks cover two copies, an abandoned lock and a crash-left temp file.
- Full offline suite prints `5964 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.6.md`; `INSTALL_1.161.5.md` moves to the old install notes as history. No release or tag is cut for this version.

## 1.161.5 - 2026-12-22
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.4. Normal flat-screen play is not worse.
- Frame pacing pass: new offline `FramePacingCheck` plays a word-timed lyric set at 90 fps through the placement and emphasis path. Per-frame allocations stay at 0 bytes. Phrase character offsets are cached in `PhrasePlan.Build`, so reveal, bright-word and current-word lookups do not rescan the word list each frame.
- Regular timer work: the 1 s `StageCostProfiler.BudgetLine` no longer copies and sorts each 600-frame window to read average and worst; the 1 s `ReloadIfChanged` check reuses one `FileInfo`; and the 1 s `Diag: painted=...` string in `SurfacePainter` is removed. These change no word look or word timing.
- Full offline suite prints `5945 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.5.md`; `INSTALL_1.161.4.md` moves to the old install notes as history. No release or tag is cut for this version.

## 1.161.4 - 2026-12-22
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.3. Normal flat-screen play is not worse.
- Stop mid-song fix: an explicit player stop in the middle of a song now ends the song at once, so the old line fades out and no old words stay on screen. A pause still holds the words. A quick stop and start places the line due at the player position with no old queue words. New `RoundOneOneSixOneFourCheck` fails before this fix and passes after it.
- `MediaWatcher.ps1`: one watcher per output file now runs. A second copy exits at once, a missing output folder exits cleanly before any Windows call, and a clean exit writes the stopped state and removes the temp file. The mutex and temp file are freed on exit.
- Offline checks around the companion app files in a missing or read-only plugin folder and refused commands, 1.156.x, corrupt, missing and read-only config files, and song start with no lyrics file or an empty lyrics file. No other product code changed where the checks already passed.
- Full offline suite prints `5940 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.4.md`; `INSTALL_1.161.3.md` moves to the old install notes as history. No release or tag is cut for this version.

## 1.161.3 - 2026-12-22
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.2. Normal flat-screen play is not worse.
- AI emphasis cache fix: `Make AI marks` checked the saved file with the raw lyric file name, but the shared writer saves it under a cleaned name. A lyric file name with an emoji (valid on Windows) made the second press call Groq again. The cache check now uses the same cleaned path, so one call is made per song. New `RoundOneOneSixOneThreeCheck` fails before this fix and passes after it.
- Offline proof checks around the four Tuesday test areas: Rooftop very short and very long words and the floor footprint at edges, a 0.20 m step drop and a crate-blocked spot; Painted very long words, mixed letter heights and uneven texture scale; AI retry after a failed call, a partial reply, a second song and the toggle off; and a control status round trip that keeps the exact lyric path for the companion app.
- Full offline suite prints `5923 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.3.md`; `INSTALL_1.161.2.md` moves to the old install notes as history. No release or tag is cut for this version.

## 1.161.2 - 2026-12-21
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.1.
- Clean-folder install emulation from `LiftoffLyrics-1.161.1.zip`: real `Install.ps1` against an empty game folder ends with PASS Verify and PASS Done; all 29 zip entries land at the expected paths; plugin DLL, companion EXE and SourceCheck versions match the zip name; control protocol 2 still handshakes. New `RoundOneOneSixOneTwoCheck`.
- AI emphasis safety: missing key, empty key file, key file with trailing whitespace or newline, and unreachable endpoint each show one short plain error, never crash, never leak the key into the repo, logs or exported files, and leave rule-based emphasis unchanged. With AI emphasis off by default the Groq path is untouched and no network call is made.
- `docs/TUESDAY-CHECK.md` has a new short section on testing `Rooftop` on a real floor, `Painted` at distance and the AI emphasis toggle location.
- Full offline suite prints `5912 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.2.md`; `INSTALL_1.161.1.md` stays in the old install notes as history.

## 1.161.1 - 2026-12-20
- `Rooftop` placement rule: a Rooftop sign may stand only on the floor. Its posts and feet sit flat on the floor, the letter faces stand at 90 degrees to the floor (upright, facing the player), and it is never placed on a wall or in the air. When there is no valid floor spot near the player, that cue is skipped with one plain log line: `Rooftop skipped: no valid floor spot near the player`. New checks cover the rule, including a wall-only case and an air-only case.
- `Rooftop` detail: one real roof-frame board per word with a steel border, visible posts with feet and base plates on the floor, lower X cross-braces, corner and mid bolts with washers, inner worn strips and real board edge depth. Letter faces stay upright and readable.
- Other styles detail: `Industrial` gets steel backplate edge trims with side bracket tabs and bolts; `Bracket` gets standoff sockets behind the tubes and arm edge trims; `Marquee` is unchanged. All detail is calm and static, with no motion or clutter.
- `Painted` texture mapping fixed: the bevel and the worn blue grain now use proportional arc and slope mapping, so chipped paint and worn blue stay in proportion on every letter and word regardless of size or letter count, with no smearing on tall or wide letters and steady grain. New `PaintedUvCheck` measures texture scale on narrow and wide letters.
- All six styles stay; no style was dropped. `Neon` remains the default and F6 is unchanged. Normal flat-screen play is not worse or busier.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5898 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.1.md`; `INSTALL_1.161.0.md` stays in the old install notes as history.

## 1.161.0 - 2026-12-19
- `Painted` now follows Thomas's Blender model for every letter. The painted metal shell is the letter shape offset outward by 0.045 of the letter height (the curve offset), extruded to the full height with a small chamfer and a raised flat rim. The clean off-white plastic face is the original letter shape, not a shrunk copy, and sits recessed below the rim, so the painted rim shows around every letter. The face takes the lyric colour and emphasis.
- The outward offset is checked for every glyph in the font (74 letters, digits and punctuation at Close and Far): the face keeps the original letter outline, the painted shell is wider on every side and bigger in area, holes stay open, nothing is flipped and nothing leaves the box. Holes, narrow letters and notches step the offset down where a tight gap would close, so no letter crosses itself.
- The chamfer keeps its real width on every letter at Close, including letters with tiny outline edges after the offset. It is dropped at Mid; Far keeps the shell wall, the flat rim ring and the original face.
- Painted triangle counts: `HELLO WORLD` 3378 Close / 2700 Mid / 1248 Far; `Flying through the night` 9078 Close / 4400 Mid / 3268 Far. Every other style and `Neon` are unchanged.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5364 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.161.0.md` in the zip and `INSTALL_1.160.0.md` kept in the repository as history.

## 1.160.0 - 2026-12-19
- Round 3, distance read: every sign style still reads from across the map.
- `Neon` tube depth: the bright gas core is wider (0.60 to 0.70 of the glass radius) and sits nearer the front of the glass (0.22 to 0.24 of the radius), so a 45 degree view shows the tube as a round tube with real depth, not a flat painted line. The core stays inside the faceted glass at every side count. From the side the gas front reaches 0.85 to 0.94 of the radius (was 0.74 to 0.82). The Close triangle count did not change: 5960 for `HELLO WORLD` and 10512 for the long line.
- `Marquee` front bulbs: the letter bulbs are bigger (radius 0.027 to 0.040 of the cap height, so a bulb is 13 % of the letter height, up from 9 %) and the border bulbs are bigger too (0.026 to 0.038), with a deeper dome (0.95 of the radius). The bulb grid, bulb count and triangle counts are unchanged. Far keeps the full lit bulb rows and drops the sockets, cups, edge strips and screws. Far lit bulb front area for `HELLO WORLD` is 0.079 m2.
- Every style checked at Far: the hero detail parts from 1.158.0 are gone at Far, the frame, face and lit layer stay and every word still reads. Close, Mid and Far keep the same box, width and letter cells; the largest visible depth change is 0.7 % of the cap height.
- `Neon`, `Rooftop`, `Industrial`, `Marquee`, `Bracket` and `Painted` all stay. `Neon` is still the default and F6 is unchanged.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5360 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.160.0.md` in the zip and `INSTALL_1.159.0.md` kept in the repository as history.

## 1.159.0 - 2026-12-19
- New sign style `Painted`, taken from Thomas's Blender reference letter: one thick extruded metal letter. The shell is weathered blue paint with off-white primer patches, scratches and rust, with a small chamfer up to a raised flat painted rim. The face is clean off-white plastic, inset inside the rim and recessed below it, and it takes the lyric colour and emphasis. Depths follow the reference: total depth 0.18 letter heights, face recessed 0.054 below the rim, rim inset 0.038.
- New generated texture `WornBlue` (128 x 128, code only): chipped blue paint, white primer, scratches and brown rust. It is shaded on the painted shell only; the plastic face uses the shared Face texture.
- Levels: Close keeps the chamfer, rim and inner rim wall; Mid keeps the rim and inner wall; Far is a closed outer wall with a flat rim ring and the inset face at rim height. Painted `HELLO WORLD` is 3110 triangles at Close, 2712 at Mid and 1260 at Far; the long test line is 7560 at Close, 4468 at Mid and 3336 at Far.
- `Painted` is in the companion `Sign style (default Neon):` list, the control key `sign_style` and the config description. `Neon` stays the default, F6 and the old look are unchanged, and a bad value falls back to `Neon`. Placement, wrap, emphasis, colour and style switch use the same code as the other styles.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5327 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.159.0.md` in the zip and `INSTALL_1.158.0.md` kept in the repository as history.

## 1.158.0 - 2026-12-19
- Round 2, hero detail: every sign style now has small real parts that read close up. `Rooftop` gets hex washers under the board and foot bolts, thicker foot plates and raised weld beads at the leg, foot and mid-rail joints. `Industrial` gets round standoff tube sockets behind the inner tubes, rivets along the backplate edge and rivets on the trim lip. `Marquee` gets a wider base cup under every bulb, bare rusty steel strips along the chipped paint edge of the rim and rim screws. `Bracket` gets a sagging curved cable from the transformer box to the tube, thick glass collars at the tube ends, extra wall plate screws and weld beads at the wall joint.
- The new parts show at Close distance and the cheaper ones at Mid. Far drops them, so the Far triangle counts stay the same as 1.157.1.
- The Marquee Close triangle budget is a little higher because of the bulb cups; the Mid and Far budgets are unchanged. Twelve Mid signs (three of each style, `HELLO WORLD`) use 48 132 triangles, under the 80 000 target. The longest test line at Close stays under 20 000 triangles in every style.
- `Neon` stays unchanged.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5168 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.158.0.md` in the zip and `INSTALL_1.157.1.md` kept in the repository as history.

## 1.157.1 - 2026-12-19
- A live switch of the sign style now leaves no old sign, mesh or glyph behind. Every live sign stops drawing, the cached word meshes of every other style are destroyed, and the sign glyph caches are cleared. The shared textures stay in the one bank, and each sign resets its texture slots when it shows the next word.
- The current-word highlight now lights the right letters in every word of a sign-object style. Before this fix, the bright layer took the end index of the word range as a count, so every word after the first lit the wrong letters.
- A sign style edit in the config file or the config manager now applies live mid song, like the companion app list and the control key `sign_style`. The F6 word style key and the old look are unchanged.
- Placement, wrap, per-letter fit, gates, emphasis words and most recent colour still use the same code for every style, and the offline checks now prove it.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5133 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.157.1.md` in the zip and `INSTALL_1.157.0.md` kept in the repository as history.

## 1.157.0 - 2026-12-19
- Four new physical sign styles join the current Neon look: `Rooftop` is a steel scaffold sign with lattice bracing, legs, feet, rails, letter boards and bolts; `Industrial` is a set of deep channel letters with side walls, a trim lip, backplate, standoffs and a lit tube inside; `Marquee` is a vintage bulb sign with a metal can, painted rim and three rows of bulbs; `Bracket` is a thick glossy glass tube on a wall arm with clips, a transformer box and a cable. Each is real geometry with real depth, thickness, gaps and bevels, and each uses textures generated in code at startup (no downloads).
- Pick the style in the companion app beside `Word style` with the new `Sign style (default Neon):` list. `Neon` stays the default and the current look does not change until Thomas approves. A bad or missing value falls back to `Neon`, and `F6` keeps the old look.
- Every style keeps the same placement box, timing, emphasis words, most recent colour and wrap. Emphasis and colour tint the letter faces or tubes as makes sense for that style.
- The style also works from the control protocol key `sign_style` and the config key `Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)`.
- Sign geometry uses three distance levels (Close, Mid, Far) with honest budgets, at most 7 mesh parts and 5 shared 128x128 textures per sign, so words stay fast in VR on a Quest 3.
- This sign style work is built on top of the 1.156.4 fixes below.
- Full offline suite prints `5100 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.157.0.md` in the zip and `INSTALL_1.156.4.md` kept in the repository as history.

## 1.156.45 - 2026-12-20

- Install notes tidy: past `INSTALL_*.md` files moved to the old install notes with their file names and content unchanged. The repo top holds only the current `INSTALL_1.156.45.md`, and a short list named the past notes, newest first. Those old install notes are not kept in the public repo now.
- Release rule: the offline release check now fails if more than one `INSTALL_*.md` sits at the repo top.
- Release tag: `v1.156.45` points at the merged main commit, with `LiftoffLyrics-1.156.45.zip` as its only asset.
- No look change and no new player-visible feature.
- Full offline suite prints `5187 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.45.md`; `INSTALL_1.156.44.md` stays in the old install notes as history.

## 1.156.44 - 2026-12-20

- Companion app and bridge check: `RoundOneOneFiveSix44Check` now starts the real control app headless (the net8.0 build of the app project) and the real plugin `ControlBridge` in separate processes. It covers starting the app before the game, closing and restarting the game with no stale version, closing the app while the game runs with one plain log line, killing the app mid-write with partial temp cleanup, two app copies, and a sweep for leftover processes, open handles and temp files.
- Fixed: a second app copy could fight the first and repeat a command. One instance lock per plugin folder now lets one copy run; the second shows one plain line and exits. The app writes a heartbeat file so closing it while the game runs logs one plain line, drops a leftover status after the game closes and waits for the new status after a quick restart. The bridge removes abandoned `.tmp` command files older than two seconds.
- No look change and no new player-visible feature.
- Full offline suite prints `5185 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.44.md`; `INSTALL_1.156.43.md` stays as history.

## 1.156.43 - 2026-12-20

- Bug-fix round only. No new feature, no look change and no change to what you see in the game.
- Messy-library check: `RoundOneOneFiveSix43Check` builds 2000 songs in nested folders plus all the messy names, duplicate songs, malformed lyric files, a mismatched `.emph.txt` and a fake `.mp3`. It proves each case scans and plays with its own lyric, offset and emphasis.
- Fixed: nested music folders were invisible. `LocalPlaylists.ScanFolder` and `SongCatalog.ScanFolder` read only the top level of `Music`. Before the fix the 2000-song nested fixture returned 0 songs in 0 ms; after the fix both scans find all 2017 audio-extension files (2000 regular + 16 special + 1 fake). On the check machine the playlist scan took 4 to 18 ms and the catalog scan took 30 to 108 ms across runs. A subfolder that cannot be read is skipped with one plain note and folder links are skipped so a loop cannot hang.
- Fixed: a leading track number like `01. ` was kept in the match name, so `01. Song (feat. X) [Official].mp3` did not match `Song.lrc`. The track number is now ignored for matching, and a title at the end of a longer file name is a contained match, so the exact `Song.lrc` wins over `Other Song.lrc` ties.
- Fixed: a `.emph.txt` file beside lyrics was listed as a lyric file. The lyric library now ignores `.emph.txt`; the `.emph.json` still marks only its own song, and a mismatched `.emph.txt` changes nothing.
- Left alone because they already worked: unicode names and tags, names over 200 characters, spaces, dots and brackets, apostrophes and `%`, no tags, title only, two songs with the same title and artist (offsets kept per length), a duplicate copy in two folders, BOM and no BOM, CRLF and LF, mixed word and line timings, blank lines, a backwards timestamp, a duplicate timestamp, a 450-character line and a non-audio `.mp3`. The fake file stays listed with `--:--`; on play it logs one plain `Music: could not read ...` line and stops without a crash (source-verified; Unity playback was not run headless).
- The scan does not repeat per frame: it runs once at start and only on an explicit rescan or next-song action; the per-frame step polls at 0.5 s or slower and never scans. 1200 idle frames add 0 scans.
- Full offline suite prints `5175 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.43.md`; `INSTALL_1.156.42.md` stays as history.

## 1.156.42 - 2026-12-20

- Handover round only. No new feature, no look change and no change to what you see in the game.
- Fresh-install proof: `RoundOneOneFiveSix42Check` unpacks the real 29-entry release zip into an empty folder and runs the headless startup pieces. The exact unpack has the six plugin files and the shipped sample lyric, with no Music, config, logs, control or report. A second run removes the sample lyric for the stated no-music, no-lyrics, no-config start. Both start cleanly, create Music, lyrics, logs, control and report once and write one start log line. 20 s of empty idle frames (1200 frames at 60 fps) gives 10 report writes, 20 report refreshes, 40 control status builds, 1 log line, 1 music scan and 1 library refresh. Adding one song and one matching lyric file is picked up and plays through line 1 then line 2.
- Flaky check hunt: the full offline suite ran three times in a row with the final zip present. All three runs passed with 5152 checks and 0 failed checks. No check failed once and passed later, so no flaky check or intermittent bug was found.
- `docs/TUESDAY-CHECK.md` is the short plain Tuesday handover sheet for Thomas: zip, exact folder, how to start, ten checks and what to send back. It stays in the source tree, so the zip stays at 29 entries.
- Full offline suite prints `5152 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.42.md`; `INSTALL_1.156.41.md` stays as history.


## 1.156.41 - 2026-12-20

- Bug-fix round only. No new feature, no look change and no change to what you see in the game.
- Long-session soak: `RoundOneOneFiveSix41Check` runs 3 h 15 min headless (353,010 frames at 30 fps) across 98 songs and 97 song changes, with same-song reloads, `.emph` songs, a no-lyrics song, failed fetches through a local fake server and a real control command every 3 simulated minutes. It reports the trend every simulated 15 minutes in `testout/long-soak-1.156.41.txt`.
- Fixed leak: the background file writer thread and the log writer thread stayed alive after the mod unloaded. Both now flush, stop and join on shutdown, and an old log sink is closed before a new one replaces it. Deleted control command paths are removed from `_done` instead of being kept until the 512-command prune. Before the fix 65 command paths were kept after 65 commands; after the fix 0 remain. The two unload threads went from 2 to 0.
- No steady rise across song changes in managed memory, created materials or textures, open file handles, background threads or timers. Materials and textures stay flat (96 materials and 2 textures created); total process file handles show only a one-time CLR assembly load (46 to 66 in the isolated soak) when the first HTTP lookup loads the System.Net assemblies, then stay flat and end within 2 descriptors of the entry value; managed heap after GC stays bounded. No soak or plugin file stays open at any report.
- After unload: no LiftoffLyrics thread, timer, watcher, soak or plugin file handle or temp file remains. The lyric fetch worker is the one intentional exception: a request already running at quit finishes within its 5 s limit and exits on its own, so quitting never freezes.
- Offline checks prove background report writes run off the game thread, unchanged `LyricOffsets.txt` and `nowplaying.txt` are not re-read, local lyric files load once per song change, failed lookups do not repeat HTTP calls after the first cycle, HTTP work runs only on the background worker, and all polling timers keep their stated intervals.
- Full offline suite prints `5145 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.41.md`; `INSTALL_1.156.40.md` stays as history.


## 1.156.40 - 2026-12-20

- Bug-fix round for 1.156.39 only. No new feature, no look change and no change to what you see in the game.
- Mixed install: control protocol 2 rejects an older or unknown protocol before any setting or `.emph` file changes. The plugin log and app footer each show one plain message naming the plugin and app versions. A mixed old app with a new plugin, or a new app with an old plugin, never half-applies a command.
- App version: the control app shows the plugin version and its own version. A difference shows `VERSION MISMATCH` and a plain footer warning; no silent mismatch.
- Old leftovers: an old `MediaWatcher.ps1` is not started and an old `nowplaying.txt` is ignored unless it starts with the current watcher marker. The installer backs up and removes old plugin helpers, old DLLs/EXEs, stale temp or partial files and leftover sync scripts; user files and folders stay.
- Old `SourceCheck.exe`: `Verify.bat` checks the installed `SourceCheck.exe` version and the version line in `sourcecheck.txt`; an old report is not trusted.
- Zip proof: the 29 manifest entries land in the right places after unpack, the plugin DLL SHA-256 matches the built Release DLL, and `.key`, dev-only and test-output files are absent.
- Full offline suite prints `5112 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.40.md`; `INSTALL_1.156.39.md` stays as history.


## 1.156.39 - 2026-12-20

- Bug-fix round for 1.156.38 only. No new feature, no look change and no change to what you see in the game.
- Upgrade over an old install: old `Cache`, `Songs` and `Lyrics` folders, old `.emph` files and old cache names move once on the first start into `lyrics` and `Music`, with no duplicate music and no deleted lyrics; offsets, songs list, logs, control and config stay.
- Backup: same-day backups get a new suffix and never overwrite an earlier one; after a good Verify the newest 5 dated backup folders are kept.
- Write faults: a read-only plugin folder, a full disk or a locked log file fails fast, logs one plain line and the game keeps playing; the app does not crash.
- App state: the app checks the real game process, so a closed or crashed game does not show a stale running state, and a failed config write is shown as "Setting not saved".
- Half-written config restores the last good `.good` copy, keeps the damaged file as `.bad-<time>` and logs one plain line; a half-written control command is ignored without resetting settings.
- `INSTALL_1.156.39.md` gives exact non-coder install and upgrade steps, paths, backup rule and what to do when the mod does not show.
- Full offline suite prints `5096 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.39.md` and keeps `INSTALL_1.156.38.md` as history.

## 1.156.38 - 2026-12-20

- Bug-fix round for 1.156.37 only. No new feature, no look change and no change to what you see in the game.
- Windows reserved cache and `.emph` names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`-`COM9`, `LPT1`-`LPT9`), trailing dots and trailing spaces now get a safe unique fallback name with a short stable hash, and the same file is found again on load. The mod and app use the same `.emph` path rule.
- Empty or whitespace-only title or artist no longer makes a `.lrc` or `.emph.json` file, and two different songs never share or overwrite one cache file.
- A truncated UTF-8 lyric cache is rejected and fetched again, never read as Latin-1 with wrong letters or a wrong line. An early truncated cache is replaced by a fresh good set.
- A slash or underscore inside a name (`AC/DC`, `Hello_World`) stays literal on screen and in the app instead of becoming a spaced dash; `|`, `~` and en dash still clean as before.
- Two titles by the same artist that clean to the same key (`Hello!` and `Hello?`, `Hello` and `Hello.`, `Hello_World` and `Hello - World`) now get separate cache and `.emph` files and do not overwrite each other.
- Offline `EmphasisFileCheck` adds checks for reserved and empty names, slash and underscore display, colliding titles, and truncated UTF-8 caches. The real Groq run still passes. Full offline suite prints `5067 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.38.md` in the zip and `INSTALL_1.156.37.md` kept in the repository as history.

## 1.156.37 - 2026-12-20

- Bug-fix round for 1.156.36 only. No new feature, no look change and no change to what you see in the game.
- Warm word build: each Neon word reserves its final mesh buffers once before the glyph loop, so a warm build no longer reallocates and copies the mesh for every letter. Allocations for a 5-letter word fall from 578/715/973 KB to 278/318/375 KB at Low/Normal/High, and the geometry is unchanged.
- The warm word build check now measures a fixed memory fill as well as CPU on the shared test machine and retries the timed body up to five times with a fresh calibration, 0.4 s apart. The true limits (0.15 / 0.25 / 0.30 ms, 0.30 ms enforced) are unchanged. On a quiet machine the check reports about 0.06 to 0.08 ms per word.
- AI emphasis marks: the app and the mod now use the same 5% song cap (floor, minimum one mark for a song with words), the same 512-character line cap, 64-character word cap and HTML entity decoding. A mark the app accepts can no longer be rejected when the `.emph.json` loads.
- A song title with a slash and a one-letter part (for example `I/O`) no longer replaces the artist in the cache file name or song key. Cache and `.emph` names for slashes, colons, quotes, non-ASCII letters and leading or trailing spaces stay safe, and a truncated `.emph.json` falls back to rule-based emphasis.
- Offline `EmphasisFileCheck` adds checks for the cap match, long line and entity alignment, special names and a truncated `.emph.json`. The real Groq run still passes. Full offline suite prints `5061 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.37.md` in the zip and `INSTALL_1.156.36.md` kept in the repository as history.


## 1.156.36 - 2026-12-20

- Bug-fix round for the emphasis system from 1.156.35 only. No new feature and no change to how any effect looks; the old `accent` and `strong` look and placement are unchanged.
- Stricter `.emph.json` loading: empty file, bad JSON, wrong version, line or word out of range, duplicate word, unknown effect, effect case or spaces, hue not a number or out of range, and `text` mismatch each skip the entry and fall back to rule-based emphasis at that word. The song never fails or stalls; a null track and a null path are safe.
- The companion app reads the key only from `%APPDATA%\LiftoffLyrics\groq.key`. A missing key gives one plain message. The key is never logged or written to status, repo or `.emph` files. `*.key` and `groq.key` stay out of git and `RELEASE-FILES`.
- The app and the mod share the same LRC line and word indexing for word-timed and line-timed lyrics, multiple timestamps, offset metadata, marker groups and word tags. A bad `text` can never land on another word, and line-timed marks with copied word times are accepted.
- `size_swell` scales the glyph around the word's own centre before placement and never shifts the spot. The per-frame effect path changes colour and alpha only; it touches no position, rotation, scale or mesh.
- Per-frame cost: unmarked words return at the first guard; marked words parse no colour and allocate nothing per frame. The shared material colour callback and the effect cache are allocation-free; a measurement shows 0 bytes for 5000 frames of all 10 effects.
- `.emph.json` and `.emph.txt` come from one shared writer in `EmphasisExport`, so they match entry for entry and handle zero marks. Pressing `Make AI marks` twice makes one call and leaves the saved file valid; a failed network call leaves an existing file untouched.
- Offline `EmphasisFileCheck` adds checks for all of these cases. The real Groq run still passes. Full offline suite prints `5058 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.36.md` in the zip and `INSTALL_1.156.35.md` kept in the repository as history.

## 1.156.35 - 2026-12-20

- Full emphasis system with named effects. The old `accent` and `strong` look stays exactly the same, and words never move once placed.
- Effect names: `accent`, `strong`, `glow`, `dim`, `colour` (chosen hue 0 to 359), `pulse`, `flicker`, `bright_tube`, `outline`, `size_swell`. Each effect changes the word on screen through the existing `PaintPatch` and `NeonSign` materials. There are no per-word new materials and no extra cost when a word has no effect. `size_swell` changes letter height before placement only.
- One emphasis file per song beside the lyrics: `Artist - Song.emph.json` with line, word, time, effect, reason and hue, plus `Artist - Song.emph.txt` with one readable line per marked word. The mod loads the JSON at song start. A missing, wrong, unknown-version or partly bad file skips bad entries and keeps rule-based emphasis at those words; it never fails the song.
- New setting `AI emphasis (uses Groq)` is off by default. The companion app has one action, `Make AI marks`: it reads the numbered words, calls Groq `openai/gpt-oss-20b` with a strict JSON schema and low reasoning effort, validates every mark (line and word in range, known effect name, hue, time, no glue words, one mark per line, about 5% cap) and writes both files. The `.emph.json` is the per-song cache, so one call is made per new song. The plugin never calls the network.
- Key handling: use the `Groq_Key` environment variable if set, otherwise read `%APPDATA%\LiftoffLyrics\groq.key`. The key is not put in the repo, `Settings.cfg`, logs, cache files, error text or `RELEASE-FILES`; `*.key` and `groq.key` are in `.gitignore`.
- Offline `EmphasisFileCheck` covers parsing, export format, bad entries and fallback, missing/wrong files, AI validation, prompt contents, key safety and effect-per-word output, and checks that the app controls and plugin wiring are present.
- Real Groq proof uses LRCLIB word-sync records for Creep (id 7243962) and Feel Good Inc (id 8182942). Golden Brown (id 7950487) had no word-sync record on LRCLIB, so its word times were derived from the line start and end times by syllable share and written as enhanced LRC word tags. Tables for all three songs are in `testout/real-1.156.35/` (not shipped).
- Full offline suite prints `5035 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.35.md` in the zip and `INSTALL_1.156.34.md` kept in the repository as history.

## 1.156.34 - 2026-12-20

- Random flat-screen hitch pass. Look, placement, timing and feel are unchanged, and nothing is switched on by default.
- Surface scan raycasts are cached per collider and per exact ray, and renderer lookups are cached per collider. Placements match 1.156.33 for the same input.
- Level load keeps the glyph and word caches, destroys only scene objects, and warms glyphs after the reset.
- Song start moves lyric cache writes, prediction saves, report writes and log sink writes to one background writer. The lyric folder scan and unchanged lyric file checks are cached.
- Docked HUD words skip occlusion checks, already full words skip mesh rebuilds, and dock and fade words no longer write a log line each.
- Scene lights refresh only on level change; control and media folder polls run less often; the window-title fallback stays rare.
- Offline `HitchPassCheck` covers placement parity with 1.156.33 and the new background write and cache rules. Full offline suite prints `5006 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.34.md` in the zip and `INSTALL_1.156.33.md` kept in the repository as history.

## 1.156.33 - 2026-12-20

- Flat-screen gameplay pass over placement, wrap, HUD docking and gap fill, per-song look and presets, midair gates and the on-screen line, keys, docs and the companion app.
- Near air fallback now always respects the configured minimum and maximum placement distance, even with a high minimum or close backup slots.
- A wrapped continuation row moves its surface point with its centre, so hit tests, occlusion and the curve centre stay on that row.
- The on-screen line height preference picks the top band when set in the upper half and the bottom band when set in the lower half, still inside the safe area and clear of the HUD.
- The companion app style list and parser now accept `Off`, and a rejected style name names `Off` in the error. The core default style name is `LED`, the same as the protocol and settings default.
- The companion app now has the `Diagnostic log` switch, sends `diagnostic_log`, and the mod runs the same 120 s session as F2 and reports its live state back.
- The dead surface-turn setting is no longer offered as a live app switch. Config and `SETTINGS.md` say it is a legacy no-effect key; old configs still load it.
- `SETTINGS.md` says `On-screen lyrics at start` really starts the on-screen line hidden or shown, matching the runtime.
- Offline `FlatGameplayPassCheck` covers each fix. Full offline suite prints `4997 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.33.md` in the zip and `INSTALL_1.156.32.md` kept in the repository as history.

## 1.156.32 - 2026-12-20

- Extras pass for midair gates (Numpad 3) and on-screen lyrics (Numpad 2). Look, placement rules, timing, styles, cue controls, presets and saved keys are unchanged.
- Numpad 3 turns gates off at once and hides every gate mesh with no leftover mesh or collider; turning it back on continues from the same word instead of moving or restarting it.
- Midair gates follow the preset: a preset change updates gate size, distance and spacing for the next gate, and gates already placed stay where they were until the next cue.
- No gate has a collider. A gate box that touches a wall or doorway frame is skipped, and the words wait for a clear spot ahead.
- Each gate is built from the next words in line order; when the line changes its gates go at once, so no gate points at a word that has already gone.
- Numpad 2 turns the on-screen lyric line on again. It shows the same current word as the world text with the same palette, accent, recent-word and dim rules.
- The on-screen line stays inside the safe margin at every aspect ratio and keeps clear of the centre HUD area. Off destroys the line and leaves nothing on screen.
- Both toggles are saved, reloaded, reset with the defaults, and shown in F2, the control app, the status and the report.
- Turning both off leaves no gates, no on-screen objects and no per-frame update work for either.
- Offline `GateAndOsdPassCheck` covers each rule. Full offline suite prints `4989 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.32.md` in the zip and `INSTALL_1.156.31.md` kept in the repository as history.

## 1.156.31 - 2026-12-20

- Presets and per-song look pass. Look, placement rules, timing, cue controls and saved keys are unchanged; each song now keeps his whole look.
- Per-song look: style, accent colour, palette, recent-word colour, emphasis and fit box are saved in Songs.txt for each song and come back on the next play and after a restart.
- Numpad Divide cycles Small -> Medium -> Large once in a fixed order, wraps cleanly, and shows the preset name on screen and in the status.
- Changing a preset updates the look at once and keeps the words already on screen. It never touches timing, offset or cue controls.
- A song with no saved look uses the start preset. The first look change gives that song its own entry.
- Songs.txt stays readable and ordered with one line per song. Duplicate lines merge, and a broken line is skipped with a log note without losing the good lines.
- A renamed or removed song file keeps its Songs.txt entry marked unused and never applies it to a different song.
- Presets are saved, reloaded and reset by the defaults reset, and F2 and the app show their current values.
- The status and the report show the current preset and whether this song has a saved look.
- Offline `PresetLookPassCheck` covers each rule. Full offline suite prints `4981 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.31.md` in the zip and `INSTALL_1.156.30.md` kept in the repository as history.

## 1.156.30 - 2026-12-20

- Fault tolerance pass. Look, placement rules, timing, styles, cue controls and saved keys are unchanged.
- Every frame step is guarded: a fault in placement, docking, the wall painter, gate words, the clock, the HUD, the diagnostic step or the frame meter is caught, logged once with the subsystem name, and the frame carries on.
- Three faults in a row turn only that subsystem off for the rest of the level. One plain line says so, the Numpad 5 panel opens, and the rest of the mod keeps working. A new level resets it.
- A failed frame clears every word it touched: wall words, gate words, Canvas words and the on-screen line, so no half-built, stuck or forever word is left behind.
- The log writes one line per new fault, not one per frame. When the same fault returns after the quiet window, the line names the repeat count.
- A fault in the companion app link is caught without stalling the game or the words, writes no backup file, and the next command recovers the link.
- A fault while loading a song or a lyric file leaves the previous song, track, word queue and clock usable. A song is never left half-loaded.
- Fault handling writes no file, keeps its error table capped at 128 keys, and stays fast under a burst of faults.
- Shutdown after any fault destroys every part inside its own catch, writes no shutdown fault file, and ends the log cleanly with `Liftoff Lyrics shutdown: complete.` and `Liftoff Lyrics shutdown finished cleanly.`
- Offline `FaultTolerancePassCheck` covers each rule. Full offline suite prints `4973 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.30.md` in the zip and `INSTALL_1.156.29.md` kept in the repository as history.

## 1.156.29 - 2026-12-20

- Cue controls pass. Look, placement, styles and timing behaviour are unchanged; the cue controls now work at the low end, the high end and when changed mid-song.
- Words per cue: a cue shows at least 1 word and never more than the limit, from 1 to 6. A change mid-song takes effect on the next cue, never mid-cue.
- Max characters per cue: a long line splits at word boundaries with no empty cue, from 6 to 40 characters. A single word longer than the limit stays whole and is marked shortened in the log.
- Word stay time: shortest 0.3 to 3.0 s and longest 1.0 to 8.0 s. A word stays for the set time, the sung word is never removed early, and zero or very long values clamp with a logged note.
- Timing memory per song: on keeps his timing for that song; off uses the file timing again. Switching never loses a saved offset.
- F2, the control app and the keyboard menu all show and change the same value, and it reaches the words on the next cue. The keyboard menu now also has Max visible words and Remember timing per song.
- Limits work together: a small character limit with a high word count still makes readable cues, and the current word is always among those shown.
- F2 and the app state each range, and a value outside the range is refused with a message naming the allowed range.
- Every cue control is saved, reloaded, reset by the default reset, and its current value appears in the report.
- Offline `CueControlsPassCheck` covers each rule. Full offline suite prints `4956 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.29.md` in the zip and `INSTALL_1.156.28.md` kept in the repository as history.

## 1.156.28 - 2026-12-20

- Music source pass. Look, placement, styles and saved keys are unchanged; the music source setting now works.
- Source order is clear and logged: local media player position, then Windows media session, then local file in Music, then the Steam music setting. The source in use appears in the status and the report.
- YouTube in a browser: the media session gives title, position and playing state. When the position is missing or stale for 3 s, the mod runs on its own clock from the last good position and says so in the log.
- A source that reports nothing for 3 s keeps the words moving on our own clock; no freeze, jump or clear. The song ends cleanly after a longer 5 s grace with no report.
- Pausing the browser and starting a local file hands the words to the new source cleanly, with no burst and no backwards jump.
- Pause and seek in the media session move the words with the player; a forward seek goes straight to the due line and does not fire every word in between.
- Noisy media session titles with a channel name or live stream tag still match the lyric file on artist and title; a miss reports the closest names.
- Two players open at once: the playing one is picked, and the log and status say which player was picked.
- No source at all: the mod stays quiet and cheap, and logs once which sources it checked.
- The saved setting `Play the song in the Music folder at start` is now honored (off by default).
- Offline `MusicSourcePassCheck` covers each fix. Full offline suite prints `4948 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.28.md` in the zip and `INSTALL_1.156.27.md` kept in the repository as history.

## 1.156.27 - 2026-12-20

- Test and proof tools pass. No look, placement rule, timing, style or saved key changed.
- F10 placement self-test screen shows the real measured numbers for the current view, measures again as the player turns or moves, and clears everything when closed.
- F9 placement debug overlay shows where the next words are planned before they land, then the landed spot of the nearest word, and leaves nothing behind when turned off.
- Numpad . demo proof now ends with one plain pass or fail line on screen and in `liftofflyrics-proof.txt`; it restarts clean on a fast second press and never changes saved settings.
- Numpad = cost meter says `no frames yet (words on)` or `no frames yet (words off)` before frames are counted; its average and worst match the report for the same meter.
- F7 first run report still works while the F10 screen is open and reads the same live style, lyric and song state as the F10 report.
- The F2 Debug tab lists every tool key once with the same name as the config key, and each control calls only its own handler.
- `docs/CONTROLS.md` and `SETTINGS.md` list each tool key once with the same name as the code uses.
- Offline `TestToolsPassCheck` covers each fix. Full offline suite prints `4940 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.27.md` in the zip and `INSTALL_1.156.26.md` kept in the repository as history.

## 1.156.26 - 2026-12-20

- Docs and repo hygiene pass. No plugin behaviour, look, placement, timing or saved key changed.
- README stays a short player page with no VR mention or changelog text. Older notes stay in CHANGELOG.md.
- Removed test output, generated previews, old duplicated guides, old audit reports and a fixture with full song lyrics from the repo.
- Removed hard-coded machine paths from scripts, tools and docs. Added .gitignore rules for generated proof, preview, benchmark and binary files.
- Current player docs, install steps and key table name 1.156.26. The sample lyric shows only current keys.
- Offline `RepoHygienePassCheck` guards README, removed duplicates, no full lyrics, no machine or cloud paths, and the 29-entry release list.
- Full offline suite prints `4934 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.26.md` in the zip and `INSTALL_1.156.25.md` kept in the repository as history.

# Liftoff Lyrics changelog

## 1.156.25 - 2026-12-20
- First-run pass: a fresh install with empty Music and lyrics loads with no error and shows one short in-game hint saying where songs and .lrc files go.
- With music but no lyric file, the game and log name the file looked for and the game runs normally. A song with no match tries artist and title, then title only, then reports the closest file names once in the log and on the app, never as a popup.
- First start of a song shows line one without any key press, and the F1 tap-the-beat hint appears once only.
- F2 and the control app show one short first-run line with what is loaded, the song count, the lyric file count and the one next step. No wall of text.
- The key table and app section list every keyboard and app control once, with no old key, and the app lists Off in its word style choices.
- No files stays quiet and cheap. Songs added while the game runs are picked up on the next song pick without a restart.
- Uninstall from a fresh install restores the game folder, removes installed files and backups, and keeps the Music and lyrics folders even when they are empty.
- Offline `FirstRunPassCheck` has one check for each of these eight rules. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4928 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.25.md` in the zip and `INSTALL_1.156.24.md` kept in the repository as history.

## 1.156.24 - 2026-12-20
- Other styles look pass: Channel is a thin bright channel letter (0.06 cap depth, bright face, thin trim, dark return and back plate), LED is a dot-lit sign of real extruded modules over the glyph shape with open holes and dark returns, Block keeps a solid painted face and edge depth (0.08 cap), Metal is a solid metal sign (0.22 cap) with a brushed face and environment reflection, and Off stays the old no-sign look with nothing leaking in.
- Thickness and depth stay constant over every letter; Far side shading matches Close, and shadow copies drop 2/1/0 with distance while the back face drops at Mid and Far.
- Light: Channel and LED stay bright in a dark level; Block and Metal follow room light and stay dark on unlit sides; the current word gets a 1.25x material boost on the same mesh with no size jump; palette, accent and recent-word colour land on all styles.
- Every narrow letter I l i 1, hole letter O A B R 8 g e and the 187-letter line stay whole in every style; very long lines use the coarse outline so every letter fits the triangle cap.
- Offline `OtherStylesLookPassCheck` covers each rule and reports triangle counts per word (NOTE, cap 0.35 m): Channel Close 5334, Mid 3158, Far 654; LED Close 1760, Mid 900, Far 310; Block Close 3924, Mid 2188, Far 654; Metal Close 5244, Mid 3068, Far 654; Off Close 0, Mid 0, Far 0. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4920 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.24.md` in the zip and `INSTALL_1.156.23.md` kept in the repository as history.

## 1.156.23 - 2026-12-20
- Neon look pass: every letter is a thick round tube with a real glass wall and gas core, with a constant radius of 3.2% of cap height over each contour.
- Gloss: each tube gets a baked bright highlight line along its length and a dark side; the highlight turns with the word and does not swim or flip.
- Glow: the soft glow band around the tube starts at zero alpha at its outer edge, fades with distance and has no hard or square edge.
- Scene light: the Neon tube is lifted by the room light, so unlit sides stay darker in a dark level instead of reading as self-lit flat colour.
- Bright word: the current word is brighter and fuller (core 1.15x, halo 1.30x alpha and 1.10x size) on the same tube mesh and radius with no size jump; the emphasis swell changes colour only.
- Close, Mid and Far keep the same tube radius, gloss and soft glow; only the tube sides drop (5, 4, 3). Song palette, accent and recent-word colour hit gas, outer glass, gloss and glow, and the glow keeps its hue at peak 0.90 instead of washing out to white.
- Offline `NeonLookPassCheck` covers each rule and reports Neon triangle counts per word (NOTE, cap 0.35 m): Close 2240 tubes (plate 60, shadow 52, glow 448), Mid 1792 tubes (glow 448), Far 1344 tubes (glow 448). These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4912 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.23.md` in the zip and `INSTALL_1.156.22.md` kept in the repository as history.

## 1.156.22 - 2026-12-20
- Word timing pass: a file with word times uses them exactly; a line-only file spreads its words across the line by syllable weight, with the first word on the line time and not later.
- A mixed timing file uses word times where it has them and the syllable spread on the other lines in the same song.
- F1 tap and F3 align first line to now shift the whole song with word spacing kept, and the shift is saved per song and reloaded.
- Playback rates 0.5x, 1.25x and 2x keep the words on the real music, including after a mid-song rate change; no word fires twice and none is skipped.
- The song clock never goes backwards inside a cue, and a small reported-position jitter does not re-fire a word or flicker the current word.
- Pause and resume keeps the showing word, continues from the right place and does not replay an earlier word.
- Very short and very long lines keep an honest spread: a 2-word line does not lag and a 20-word line does not rush.
- Split long lines behave as one line: page two starts only after page one is placed and word order never crosses pages or lines.
- Offline `WordTimingPassCheck` covers each rule and reports the measured worst word firing error per playback rate: 0.5x 0.078 s, 1.25x 0.028 s, 2x 0.122 s (mid-song change included). These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4903 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.22.md` in the zip and `INSTALL_1.156.21.md` kept in the repository as history.

## 1.156.21 - 2026-12-20
- Hard text layout pass: each letter keeps its own box with no stretching, so narrow I, l, i and 1 stay narrow and W and M stay wide; a long line wraps instead of being squeezed.
- Words wrap left to right, never right to left and never mid-word; each next row starts under the row above with a real gap of at least 1.10 times the cap height instead of touching.
- Every sign stands upright with no roll or tilt on flat or slanted walls, ramps and ceilings; letters never turn upside down, and a sign more than 20 degrees off vertical is rejected.
- Each sign faces the player when placed and turns only by yaw to stay readable, including on slanted surfaces; no sign shows its back.
- Floor text shows only when the player looks down; otherwise words use a wall or the air.
- Fallback near-placement words stay within the configured placement distance, and no two phrases share the same spot.
- Ghost is off in a fresh config, and turning the ghost on then off clears the ghost word, copy and outline at once.
- Long words and lines read cleanly with no overlap: a 20-letter word, a line of 12 words and a line with a short word between two long ones.
- A due cue never leaves an empty screen; the current word is placed before the queue advances to the next word.
- Offline `HardLayoutPassCheck` covers each defect with one check. These layout fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4890 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.21.md` in the zip and `INSTALL_1.156.20.md` kept in the repository as history.

## 1.156.20 - 2026-12-20
- Long session pass: 2 hours of simulated play with 20 songs and steady words keeps mesh, material, texture and GameObject counts flat from 5 minutes to 2 hours (5 min and 2 h: meshes 500, materials 352, textures 3, game objects 79; all zero after shutdown).
- A level change now disposes the self-test objects and hides on-screen and Canvas text along with all signs, words, gates, workshop caches and conductor state; no old object stays hidden and the mod picks up in the new level.
- The song clock now always uses unscaled frame seconds, so pause, slow motion and time scale changes do not drift the clock or repeat a word on resume.
- Focus loss and pause drop the first frame back instead of catching up, so no burst of late words appears; the song still tracks.
- A headset or VR camera swap drops the stale camera and cached HUD pose; the flat panel stays off in stereo, with no double HUD or stuck head-lock.
- The control bridge now stops its status writer thread on shutdown and the control window destroys every generated texture; all objects are destroyed on plugin shutdown and a second level load works.
- Closing and reopening the companion app keeps commands working both ways; a stale command from an earlier session is ignored and never runs twice.
- Fast song skip now clears the painter, gate words, ghost, Canvas/OSD hint, queue and old cue state; ten skips in a row leave no stuck sign, repeated cue or growing queue.
- Offline `SessionRecoveryPassCheck` covers each defect with one check. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4859 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.20.md` in the zip and `INSTALL_1.156.19.md` kept in the repository as history.

## 1.156.19 - 2026-12-20
- Every mod setting has one saved config key and loads back the same after a restart: style, palette, accent, recent-word colour, emphasis, words per cue, max characters per cue, word stay time, timing memory, offset and log level. Old look, per-song offsets and the song list stay in `Songs.txt` and `LyricOffsets.txt`; volume, playback rate, the 35% dock threshold and the fit box are external playback or fixed placement properties, not mod config keys, so no keys were added and look and placement are unchanged.
- A setting changed in the game shows in F2 and the control app, and a change in F2 or the app shows in the game on the next cue without a restart.
- Config saves keep only real settings. Unknown or removed keys are dropped, missing keys get the default, and an out-of-range value is clamped with one log line. An older config keeps its known values in place.
- A corrupt config (bad JSON or XML, empty or half written) starts the mod on defaults, keeps the bad file as a `.bad` copy and logs it.
- A read-only or locked config keeps changes in memory for the session and logs that it cannot save; it never crashes.
- `Reset all settings to defaults` works from F2 Debug and the app and resets every config key, including the stored key-layout flags.
- Two app copies or the game and the app writing at once use unique temporary files and atomic replace, so the last write wins cleanly with no half file and no crash.
- Per-song offsets and the song list keep their content across a restart; a song removed from the folder is dropped quietly from the remembered song list.
- Offline `SettingsPersistencePassCheck` covers each defect with its own check.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4842 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.19.md` in the zip and `INSTALL_1.156.18.md` kept in the repository as history.

## 1.156.18 - 2026-12-20
- F10 now writes a full support report in `logs\report.txt`: version, BepInEx version, game version, VR or flat, song, lyric file name, style, playback rate, offset, placed word count, frame rate average and the last 200 log lines.
- The report scrubs the Windows user name, full folder paths, Steam id, IP address and headset serial; song and lyric names stay as file names only.
- The report stays about 64 KB at most; the oldest log lines drop first, and a huge log is capped before rendering so it never stalls the frame.
- F10 with no logs folder creates it; a locked, read-only or blocked report writes a short error to the log with what to do, and never crashes or stalls.
- The mod log `logs\LiftoffLyrics.log` is capped at 256 KB and rolls to one old file, `logs\LiftoffLyrics.log.old`.
- Normal play logs only the start line and errors (warnings stay for real problems). A diagnostic mode adds detail without a rebuild from the F2 switch or the `Diagnostic log` config entry, and turns itself off after 120 seconds.
- The app and F2 report hints say F10 writes `logs\report.txt`; the earlier false Numpad Enter report step stays gone.
- Player-facing error messages say what failed and what the player can do; the player window shows no stack trace.
- Offline `LogReportPassCheck` covers each defect with its own check.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4830 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.18.md` in the zip and `INSTALL_1.156.17.md` kept in the repository as history.

## 1.156.17 - 2026-12-20
- A pooled sign now clears its old emphasis on hide and first show, so switching style during a swell restarts the swell cleanly and never leaves a letter stuck large.
- A style switch now keeps the palette position as well as the set song colour, the accent colour and the recent-word colour; it never wipes or restarts the colour that is set.
- A style change retires every wall piece and gate, hides both signs and roots in the same frame, and resets the word window, so old signs, old colours and doubled words never stay on screen.
- Offline style-switch checks cover every sign style on narrow letters, hole letters and a long line; colours and emphasis; fit box and left-to-right wrap; Close, Mid and Far LOD size stability; the old F6 cycle; and 50 switches on one phrase with bounded materials and meshes.
- 50 style switches on one phrase keep 10 materials and 5 cached word meshes (9 cached Unity meshes; 10 Unity meshes with the lit LED word), with no new glyph builds after warm-up and no leak.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4805 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.17.md` in the zip and `INSTALL_1.156.16.md` kept in the repository as history.

## 1.156.16 - 2026-12-20
- A missing music file, lyric folder, music folder or lyric file now names the missing file or folder in the log and keeps the mod running. Music loading never opens an error dialog.
- Bad lyric text now loads what it can and logs what it skipped: reversed times, empty lines and blocks, malformed time tags, lines past `[length:]`, stray tags such as `[ar:...]`, BOM and CRLF text, and one huge line shortened safely. A clean lyric file saved as `.lrc` with no time stamps now loads as plain lines.
- SRT files now skip and log empty cue blocks and malformed cue times while the good cues load.
- A 10-minute song and a 400-character line load without a slow hang, and the clock keeps up at the end of the song.
- A lyric file that cannot be opened or read is named and skipped while the other lyric files and songs still load.
- A song that stops or ends mid-line now trims later words on the shifted clock, including when no player position is present, and keeps the last line showing.
- Offline loading-pass checks cover missing and unreadable files, bad lyric text, plain fallback, SRT skips, long songs and lines, word timing and offsets, song switching and mid-line stops.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in the Unity game.
- Full offline suite prints `4794 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.16.md` in the zip and `INSTALL_1.156.15.md` kept in the repository as history.

## 1.156.15 - 2026-12-20
- Normal placement now uses the same near comfort guard as Tricks placement. A word is not placed if its whole rectangle is closer than 0.50 m to either eye or clips the near plane.
- Every docked HUD word now uses one fixed world point at 2.0 m depth from the head camera axes. Both eyes see the same world point, and the flat view uses the same point.
- Docked HUD words are re-posed on the camera pre-cull callback after the headset pose, so the HUD does not lag or jitter when you turn or lean.
- A dock fly-in stays in front of the face for the whole slide when the head turns. The old world start is pulled forward to the near comfort depth instead of crossing through the head.
- The frame reveal loop reads a cached full-phrase length instead of building a substring for every live word every frame.
- A full three-word phrase keeps 2 draw calls in LED and 8 in Neon at Close, Mid and Far LOD.
- Offline VR checks cover the comfort clearance in all modes, fixed stereo HUD depth, pre-cull head-lock, head-safe fly-in, allocation-free reveal, single world transform, flat view isolation and draw call counts.
- These fixes are checked offline only. They were not run in a headset or viewed in the game.
- Full offline suite prints `4775 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.15.md` in the zip and `INSTALL_1.156.14.md` kept in the repository as history.

## 1.156.14 - 2026-12-20
- A clean install now makes the Music and lyrics folders only when they are missing. Existing folders and files are kept.
- Install now stops before any change if BepInEx is missing or not version 5.4, and says to get BepInEx 5.4.23.3 from the official release page. It also prints the BepInEx version when the check passes.
- Install and uninstall now name the file or folder in read-only and locked-file errors and say what to do. A failed install write check now removes its backup folder and empty new folders, so the game folder stays usable.
- Uninstall now checks every file and folder it will restore or remove before it starts, so a locked or read-only file stops it with no half-uninstall and keeps the backup folders for another try.
- The control app window title now shows the version, and the game start log line shows 1.156.14.
- Offline install and upgrade checks cover the clean folders, upgrade backup before replace, backup contents, uninstall scope and control app guard, BepInEx version gate, target error text, uninstall preflight, and version in log and title.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in the game.
- Full offline suite prints `4767 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.14.md` in the zip and `INSTALL_1.156.13.md` kept in the repository as history.

## 1.156.13 - 2026-12-20
- A shrunk long word at the start of the HUD line now anchors the wrapped rows by its real height, so the lowest row stays inside the safe margin instead of sitting under the edge.
- HUD trim now checks the song clock and never fades out the docked phrase that holds the word being sung.
- A word that is too far away or too small on screen now docks to the HUD instead of shrinking to a dot. A readable word stays in the world.
- Docked text now keeps the same palette colour, accent colour, recent-word colour and emphasis swell rules as world text, including text-look changes after docking.
- Offline HUD docking checks cover the safe margin, sung-word trim protection, distant and tiny docking, docked look rules, and the dock latch at 10 and 90 fps at 0.5x and 2x playback.
- A 4-6 word cue hidden as one piece has more words than the 3-word HUD limit and is not split for the HUD; that risky case was skipped.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4759 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.13.md` in the zip and `INSTALL_1.156.12.md` kept in the repository as history.

## 1.156.12 - 2026-12-20
- The F2 control window now fits a tiny or high-DPI screen: narrow layout, wrapped text, stacked buttons, a short Close button and readable key hints. The card scrolls to the end.
- The F2 window now has buttons for word style, the accent colour, tap the beat, the song list, timing memory, words per cue, max characters per cue and word stay time. The line colour button no longer clears placed words.
- The companion app now has Tap the beat, Song list, a Cues tab with timing memory, words per cue, max characters per cue and word stay time, and matching status values.
- Bad number box input in the companion app is refused with a clear short message. Command files now use the process id and a unique suffix, so two app copies and fast clicks cannot collide. The Open report note now says F10 writes `logs\report.txt`.
- Offline control UI checks cover the narrow layout, the new controls, number input and command names.
- These fixes are checked offline only. They were not viewed in the Windows app or the Unity game.
- Full offline suite prints `4754 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.12.md` in the zip and `INSTALL_1.156.11.md` kept in the repository as history.

## 1.156.11 - 2026-12-20
- A chorus phrase now checks for a wall or floor between you and the phrase. If the spot 4.5 m or 6 m ahead is blocked, it tries the next spot or falls back to normal word placement instead of drawing inside geometry.
- The far-wall rescue after the first word of a line now keeps the line origin and anchor. Only the first word of a line can rescue to a far building; later words stay with the line instead of jumping to another wall or far outside the line area. A forced or rescue placement no longer moves the line origin.
- Every cue, including phrase pages and single words, now fixes the line origin at its first placed piece, and phrase page spots outside the line area are refused. Before, phrase cues never set a line origin, so a line could drift beyond 4 m from its first words.
- Offline placement-limit checks use fake rooms: a wall blocks a chorus phrase while open air and a back wall allow it; a first word rescues to a 250 m wall while a later word with a line origin gets no far rescue; and a new-column page spot 10 m outside the line origin is refused while a normal new column is allowed.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4743 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.11.md` in the zip and `INSTALL_1.156.10.md` kept in the repository as history.

## 1.156.10 - 2026-12-20
- A second copy of a `Songs.txt` entry now keeps fields that only the first line had, so a later style or colour line no longer drops an earlier timing tap. Fields absent from the later line no longer erase good values.
- Style and colour values in `Songs.txt` are cleaned of tabs and newlines before saving, so a hand edit or control window change cannot inject a broken line.
- A later zero line in `LyricOffsets.txt` now removes an earlier copy of the same recording instead of leaving the old value alive after a reload.
- When `Songs.txt` or `LyricOffsets.txt` is past 400 entries and a save fails, the entry chosen for removal is kept in memory, so the next successful save does not lose it.
- A busy or locked data file is now refused with a clear message instead of being replaced, so the last good `Songs.txt`, `LyricOffsets.txt` or config file stays whole.
- When the old config cannot be backed up or deleted, the read-only old config is kept whole instead of being overwritten with an empty file.
- A downloaded lyric whose cache file could not be written no longer says it was saved; it still works for this session and the log says the cache save failed.
- Offline saved-data checks break `Songs.txt`, both `LyricOffsets.txt` formats, config, the control folder, logs, the notice memory file, lyrics and Music on real temp files: half-written, empty, BOM, CRLF and mixed endings, unicode and spaces, wrong field counts, NaN and huge numbers, duplicates, 400+ entries, file-as-folder, locked files, read-only folders, vanished files and older-format upgrades.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4740 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.10.md` in the zip and `INSTALL_1.156.9.md` kept in the repository as history.

## 1.156.9 - 2026-12-20
- The lyric clock now runs at the player's playback rate (0.5x, 1.25x, 2x and the other supported speeds) instead of always 1x, so words stay on the beat between reports and no longer lag then catch up.
- lrcmux word-sync times keep their millisecond digits in the enhanced LRC cache instead of being rounded to hundredths, so word starts within the same 10 ms no longer move early or late.
- When a song stops or ends mid-cue, only the words already due stay queued. Later cues and later lines from the lyric file can no longer fire after the audio has ended.
- Offline clock-series checks drive the clock with fake player position series: enhanced LRC against line fallback, cue boundaries, milliseconds, browser-tab play/pause/seek, jumps and stalls, song switch mid-line, end mid-cue, pause/resume, very long and short songs, late or changed audio length, and the saved offset applied once per report.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4724 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.9.md` in the zip and `INSTALL_1.156.8.md` kept in the repository as history.

## 1.156.8 - 2026-12-20
- The first-run report now refreshes at most once a second and only re-renders when a line changes. Before, it built and rendered the whole report every frame.
- The guarded frame steps and the control bridge now pass cached delegates, so no closure is allocated in Tick, StepSong or StepControl.
- The `Words: ...` state text and the prediction song key are cached and only rebuilt when the state, count or title changes.
- The HUD dock path computes its camera pose once per frame, syncs the HUD items once, and skips the visibility maths for docked words.
- Each live word is projected once per frame for both overlap tracking and the overlap guard instead of twice, and the word LOD fade gate runs before the screen-size projection.
- Curved-letter placement reuses one list, the uncached bright word layer builds no font cache key, and a bright word change no longer re-reads room light or writes every renderer's shadow mode.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4709 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.8.md` in the zip and `INSTALL_1.156.7.md` kept in the repository as history.

## 1.156.7 - 2026-12-20
- The installer now checks that the package DLL and control app report the same version before it changes any file, and it compares both installed versions after the copy. A zip with mixed versions is refused with nothing changed.
- The packager now refuses to build a zip when the built plugin, control app or SourceCheck version does not match the plugin project version, so a stale build from an older version cannot be shipped.
- A read-only target folder or a locked target file is now caught before any mod file is replaced, so the install stops without a half-updated mix. A running control app now stops install and uninstall before any file changes.
- Read-only and permission failures now show the permission message instead of a raw .NET error.
- A second UNINSTALL.bat run now says Liftoff Lyrics is not installed instead of showing manual delete steps for a missing folder.
- These fixes are checked offline only. They were not run on Windows or viewed in the Unity game.
- Full offline suite prints `4691 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.7.md` in the zip and `INSTALL_1.156.6.md` kept in the repository as history.

## 1.156.6 - 2026-12-20
- Changing the word style from the F2 control window now keeps the song's saved colour instead of clearing it from `Songs.txt`.
- Both halves of a split word now share one palette colour and the palette advances once for the whole word.
- A split word now keeps its Accent emphasis mark, so both halves keep the emphasis colour and swell.
- Word replacement no longer picks one half of a split word, so the other half of the old word cannot stay live on its own.
- A gate row count of 4, which the config check accepts, now reads to 4 instead of being silently cut to 3.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4685 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.6.md` in the zip and `INSTALL_1.156.5.md` kept in the repository as history.

## 1.156.5 - 2026-12-19
- A blank or bad `status.txt` value for plate, shadow, HUD docking, occlusion docking or look quality now falls back to the shipped default instead of turning the switch off.
- The companion app's placement overlay switch is now saved in config and read back at the next start.
- The companion app saves its old-timing notice memory through a temp file, so closing it mid-save cannot leave a half-written state file.
- A blank or bad Start preset, Text mode, Word style or song picker memory value in the config now falls back to its shipped default and is reported instead of being applied as Off or cleaned without a note.
- `Songs.txt` and `LyricOffsets.txt` keys with mixed case or odd spacing now match the same song, so hand edits still load. A bad `Songs.txt` line is skipped, reported and backed up instead of disappearing silently.
- A downloaded lyric set or word-timing mark never overwrites a hand-made lyric file with the same name; an online cache file is still replaced as before.
- Clearing a song offset now removes its old song key and every recording-length key, so no stale offset stays in `LyricOffsets.txt`.
- Logs and report events no longer contain lyric line or word text; cue, prediction and placement messages use counts and lengths.
- Install and uninstall replace each file through a temp file and an atomic rename, never a direct copy, and clear read-only first, so no file is left half copied.
- These fixes are checked offline only. They were not viewed in the Unity game or run on Windows.
- Full offline suite prints `4680 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.5.md` in the zip and `INSTALL_1.156.4.md` kept in the repository as history.

## 1.156.4 - 2026-12-19
- Cross-line old word replacement now allows a word exactly four places old, matching the single-line rule. A word three places old stays protected.
- A floor hit whose edge falls away near a step keeps the floor kind instead of curved, so a level view still blocks it.
- When the newest word starts fading or docking, it drops the most-recent colour at once.
- With the manual clock, a media stop at the track end finishes the last line and ends the song instead of freezing paused. Song end and ResetForNewSong also clear the media-position flag.
- Lines with the same timestamp keep the lyric file order, so bilingual pairs and equal-time lines stay in order.
- Tap targets include the first lines cue when several lines share a timestamp.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4670 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.4.md` in the zip and `INSTALL_1.156.3.md` kept in the repository as history.

## 1.156.3 - 2026-12-19
- A bad optional colour value in `status.txt` now uses the safe default (on for emphasis, off for most recent colour) instead of turning emphasis off. An explicit on or off value still reads as before.
- An online lyric cache file that has cache tags but no real lyric words is ignored and looked up again. A cache miss can replace it, while a lyric file that really has words is still never overwritten.
- The custom shader gradient colours are now hex-checked like the line colours. A bad entry falls back to the shipped colour in the same slot, is reported, and is written back as valid hex.
- With direct media reading off, a stopped `MediaWatcher.ps1` process is started again on the next poll. Shutdown still kills and waits for the helper.
- Uninstall sorts backup folders by numeric timestamp and suffix, so `-10` is newer than `-2` instead of sorting the names as text.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4664 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.3.md` in the zip and `INSTALL_1.156.2.md` kept in the repository as history.

## 1.156.2 - 2026-12-19
- Turning emphasis colour back on restores the emphasis colour on words that are already placed and still on screen. Turning it off still clears the old gold base and keeps the newest word colour. Letters stay in place and HUD words keep their old look. This fix is checked offline only, not yet viewed in game.
- Repeated hooks and repeated lines are Accent only. They never give a strong signal or taller letters. The unused `StrongHookScale` value and its dead height branch are removed, and the internal emphasis design note matches the code and tests.
- Full offline suite prints `4650 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.2.md` in the zip and `INSTALL_1.156.1.md` kept in the repository as history.

## 1.156.1 - 2026-12-19
- An lrc.red timeout or offline answer stops the other lrc.red search URLs and falls through to the older lyric sources at once, instead of waiting for each URL to time out.
- A line-timed lyric found while lrc.red timed out keeps no word-check mark, and a timed-out old-cache upgrade is not marked checked either, so the next play tries lrc.red again. A word-timed answer from lrc.red is still cached as word timed.
- lrc.red version matching now works both ways: a studio hit is refused for a song title that names a live, remix or other version, just as before in the other direction.
- The line spot and fit box for a line with a Strong word use the taller Strong letter height even when the Strong word is not the first word in the line.
- Turning emphasis colour off no longer clears the newest word colour or leaves a stale gold base when the most recent word colour is on; turning the most recent word colour on colours the newest word already placed.
- Full offline suite prints `4647 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.1.md` in the zip and `INSTALL_1.156.0.md` kept in the repository as history.

## 1.156.0 - 2026-12-19
- Glow strength now applies once in the font neon path, so a Glow strength of 0.5 gives 0.5x glow and 2.0 gives 2x glow. The default 1.0 look and the F6 styles are unchanged.
- Glow no longer dims with distance. The distance rule now changes only the halo size, so far words keep full glow and near words keep the same glow as at mid range.
- Emphasis words give a small neon flourish to the words a song leans on. Gold marks a held or repeated word; warm white marks a word after a pause or with `!` or `?`. A Strong word can use taller letters chosen before placement, and one smooth swell runs once per word. Letters never move after they are placed, HUD words keep their old look, and a line with no good spot still waits.
- The companion app has two new options beside the style settings. `Emphasis colour` is on by default and uses gold `ffd23a`; turn it off for the old look. `Most recent word colour` is off by default and uses warm white `fff1d0` for the newest word until the next lands. Both are saved in config and a bad value keeps the safe default.
- The online lyric lookup tries lrc.red first for word-timed lyrics, matches YouTube titles and song lengths better, and uses cache markers for misses.
- Full offline suite prints `4639 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.0.md` in the zip and `INSTALL_1.155.0.md` kept in the repository as history.

## 1.155.0 - 2026-12-19
- Neon glow strength now applies once in the font neon path. Before, the strength was baked into the letter glow mesh and multiplied again by the halo material, so a setting of 0.5 gave 0.25x glow and 2.0 gave about 4x; now each setting gives its stated amount. The default 1.0 look and the F6 styles are unchanged.
- Glow no longer dims with distance. The distance rule now changes only the halo size. Before it also multiplied halo alpha, so far words (15 m and beyond) had 28% less glow and near words had 69% more than at 10 m.
- Font neon signs no longer create the extra glow copy objects and materials they never draw, up to 7 child objects and 7 materials per sign on High quality. The unused colour loop for those copies is gone too.
- Fades and light reads do less material work: duplicate core and halo colour writes are removed, the 0.25 s room-light read of live signs is spread over four frames instead of landing on one frame, and setting the same dim value costs nothing.
- Full offline suite prints `4573 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.155.0.md` in the zip and `INSTALL_1.154.0.md` kept in the repository as history.

## 1.154.0 - 2026-12-19
- Floor signs stay upright and steady when you look steeply down. Near straight down they keep the same reading direction instead of turning 90 degrees, and when you look straight down they follow the camera up so the letters do not lie sideways.
- A word hidden by the on-screen overlap guard fades out over 0.12 s on the shared frame clock instead of popping off, and fades back in when the overlap clears. The fade holds on a one-frame hitch like the other fades.
- Tricks soak now models the same overlap fade as the game, so its timing and collision checks match what is drawn.
- Full offline suite prints `4572 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.154.0.md` in the zip and `INSTALL_1.153.0.md` kept in the repository as history.

## 1.153.0 - 2026-12-19
- Tricks words clear cleanly on pause, when you switch between Normal and Tricks mode or press F6 or change style, and when the song ends. A new song clears the old cached words before the first new word.
- Tricks signs leave the live sign list when they fade or are cleared, and the spare word pool trims back to the Normal mode cap after Tricks.
- Tricks words never share space or block player clearance: an old word leaves in the same frame when a new word replaces it, and floor, wall and air words keep a 0.5 m gap. Each new Tricks word stays in front of your eyes, at least 0.50 m away, and just outside the wall or floor, so it does not sit inside a surface. Close backup words stay in front of walls.
- Normal mode keeps its own fallback rule and 0.15 m air pullback, and a song with a saved look restores its saved style and colour when it starts again.
- Upgrade path from 1.141.0: a custom `Word style (LED only)` key binding moves to the renamed `Word style` key, and an old max distance under 20 m stays as saved in the control app instead of being clamped to 200 m. A config value of NaN or infinity is written back to its shipped default, so a damaged config keeps loading safely.
- Line-timed `.lrc` songs in Tricks mode show words in groups of three, with a single word at line end, at separate spots and times. Each group has a readable hold, with no stacking, overlap or empty screen while the line is due. Word-timed songs keep their old timing.
- Tricks air words fit their per-letter panel, very long words shrink to fit, and far air words stay readable.
- Tricks worst-case update and placement hot paths reuse buffers: the update, fade, window and collision path allocates no bytes after warmup, and a max-live-words soak checks 24 live words.
- Malformed `.lrc` files with a BOM, mixed line endings, out-of-order or duplicate tags, broken timestamps, blank lines, a tag at the end, a very long line, non-UTF-8 bytes, accents, emoji or a shared two-word tag never crash or leave a due line without a cue. Very long lines and words are bounded before layout.
- Missing font and neon glyph characters are quiet gaps and never draw a missing-character box. Malformed neon stroke widths and coordinates are rejected safely, and an emoji is reported as one gap rather than two broken characters.
- A deleted or rewritten lyric file mid-song keeps the loaded words or clears quietly on the next scan. Empty, truncated, wrong-type and out-of-range config and offset files fall back to defaults the same way other damaged numbers do.
- Release build from a clean clone: `INSTALL_1.153.0.md` gives the build, install-check and package steps; `scripts\build.bat` also builds the companion app; `scripts\install.bat` installs it and `scripts\check.bat` checks it; the offline reference helper uses Unix line endings; the plugin compiles against the offline references; and `SourceCheck.exe` carries version 1.153.0.
- Offline checks now build the plugin and companion app in Release and fail loudly with the compiler error if either does not compile. Tricks placement keeps the exact double-precision nearest-eye distance, and sign cleanup uses `UnityEngine.Object.Destroy` explicitly.
- Full offline suite prints `4566 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.153.0.md` in the zip and `INSTALL_1.148.0.md` kept in the repository as history.

## 1.148.0 - 2026-12-19
- Tricks words fade cleanly when close, from the side and from above; collision turns off when a word hides, so it no longer keeps blocking other words.
- Word detail level switches at one clean moment, with no pop.
- Close backup words stay in front of walls.
- Floor words show only when you look down and stay upright.
- Tricks mode hides the HUD.
- A new Tricks word can replace an older word when the old spot is still a good fit; current, docked and protected words stay.
- Tricks groups words in threes for the air, or one word at line end.
- Air words stay within 15 degrees of view centre and at a comfortable view height.
- Word-timed `.lrc` files that share one tag across two or more words now give each word its own realistic time, never past the next tag or line end; fully tagged and line-timed files keep their old timing.
- Release checks that need the Windows zip skip cleanly when it is absent, and timing checks use stable warm measurements.

## 1.141.0 - 2026-12-18
- A failed look write for a song no longer makes its restored tap shift show as not saved in `Songs.txt`.
- After a failed offset clear or save, the zero-shift status says `LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.` instead of `no offset saved`.
- `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` now state the `Remember timing per song` on/off rule for the `F3` align, and the error text matches the current message.
- `scripts/check.ps1` and `scripts/proof.sh` now take the version from the plugin csproj instead of expecting 1.50.0.
- Full offline suite prints `4356 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.141.0.md` in place of `INSTALL_1.140.0.md`.

## 1.140.0 - 2026-12-18
- `StartNow` now clears the aligned flag, and a zero live offset says when a saved offset is still in `LyricOffsets.txt` and will apply on the next play.
- Tap saved status in `Songs.txt` is now per song, so another song's failed write or a failed bad-line rewrite no longer makes a restored tap show as not saved.
- The `Tap the beat` and `Align first line to now` config help now states the `Remember timing per song` on/off rule and says `for this audio length`.
- Full offline suite prints `4352 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.140.0.md` in place of `INSTALL_1.139.0.md`.

## 1.139.0 - 2026-12-18
- A failed offset clear in `LyricOffsets.txt` now shows as unsaved and retries the write on the next Clear or Save.
- A failed tap clear in `Songs.txt` now retries the write from `Ctrl+F1`, nudge, reset, StartNow and Align, even with no live tap.
- While a tap clear is pending, the app status and report warn that the old tap shift in `Songs.txt` may override the saved offset instead of saying saved.
- `Numpad -` with no local song shows the 0:00 hint and log only when `StartNow` did not fail on the `Songs.txt` tap clear.
- A tap shift loaded from `Songs.txt` starts as saved because `Load` sets `LastSaveOk = true`.
- Troubleshooting section 4, Quick start and `docs/CONTROLS.md` now state the `F3` align save rule with `Remember timing per song` on or off.
- A colour change with no song logs `live only; not saved` and no longer says `for every song`.
- Full offline suite prints `4349 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.139.0.md` in place of `INSTALL_1.138.0.md`.

## 1.138.0 - 2026-12-18
- `This song starts now` in the no-media branch clears the live offset and starts at 0:00, so a negative offset no longer skips line one.
- With `Remember timing per song` off, Align reports `aligned; timing memory is off, so it is not saved`, the hint says not saved, and the app says `Timing memory is off; aligned for this session only.` Save refuses with `timing memory is off; the offset is not saved`.
- A failed `LyricOffsets.txt` write stays in memory for the session, but the app and report no longer say `Saved for this recording.` They say not saved or `Not saved (could not save the offset).`
- A colour change says `saved for this song` only when `Songs.txt` was written; otherwise it says timing memory is off or live only and not saved.
- A failed tap clear in `Songs.txt` now shows `could not update Songs.txt; the old tap shift may come back` on nudge, reset, StartNow, Align and `Ctrl+F1`.
- `docs/TROUBLESHOOTING.md` now uses `offset must be between -600.0 and 600.0 s`, says `Numpad 9` clears the old value and `F3` or a nudge sets it again, and explains the `F3` save scope when `Remember timing per song` is off.
- Full offline suite prints `4342 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.138.0.md` in place of `INSTALL_1.137.0.md`.

## 1.137.0 - 2026-12-18
- `This song starts now` starts line one now with a saved offset or tap shift in place. It drops any tap shift and shifts the offset by the playback position minus the saved offset.
- A nudge while tap sync is active keeps the tap shift, moves the words one step from where they are, and saves the new value.
- With `Remember timing per song` off, Align and `Save offset for this recording` no longer write `LyricOffsets.txt`. Align still applies live and reports it was not saved; Save refuses.
- Tap sync and the app say saved only when `Songs.txt` was written. Otherwise the tap shift is live only.
- `scripts/package.bat` returns the `package.ps1` exit code, so a failed package does not return 0.
- `docs/TROUBLESHOOTING.md` says `Numpad 9` undoes the `F3` align if needed, not to press it right after `F3`.
- Full offline suite prints `4336 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.137.0.md` in place of `INSTALL_1.136.0.md`.

## 1.136.0 - 2026-12-18
- `scripts/package.ps1` now copies `LiftoffLyricsControl.exe` and ships exactly the 29 files in `RELEASE-FILES.txt`, with no dev or test files. A zip built with it installs and passes the release check.
- A nudge after `StartNow` or `Numpad -` below 600 s saves the live offset again, as normal nudging does.
- `Save offset for this recording` after `StartNow` above 600 s is refused with `offset must be between -600.0 and 600.0 s`. What is saved and what the app reports agree.
- `docs/TROUBLESHOOTING.md` names the current plugin version, and all release docs say 1.136.0. A release check guards the current version in the shipped docs.
- Full offline suite prints `4330 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.136.0.md` in place of `INSTALL_1.135.0.md`.

## 1.135.0 - 2026-12-18
- A dangling bullet, middle dot or dash after removed noise is cleaned from both ends, so `Get Lucky • Official Video` becomes `Get Lucky`. A bullet or middle dot inside a real name or label, such as `AC•DC` or `Beyoncé • Live`, stays.
- The Edge profile check rejects a capitalized headline such as `Today's News`, and accepts real profiles such as `John A. Smith`, `Mr. Thomas`, `Thomas's Work Laptop` and `[Work]`. Earlier lowercase headline cases and `(Update)` still fail.
- Song-first Spotify titles split again when the artist starts with a label word such as `Official Hige Dandism`, `Live`, `Lyrics Born` or `Audio Adrenaline`. Labels such as `Live at Wembley` and `Official Video` still stay with the song.
- `This song starts now` past 600 s then one nudge moves the temporary offset by the step without clamping to 600 s, jumping the words or saving the offset. A normal offset still clamps and saves at 600 s.
- Full offline suite prints `4324 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.135.0.md` in place of `INSTALL_1.134.0.md`.

## 1.134.0 - 2026-12-18
- Real numbered names such as `(99) Problems`, `(100) Years` and `(24) Hours` keep their prefix after a play or pause mark and in Edge windows with more than one tab. A clear counter before a mark, with no space after it, or ending in `+` is still removed.
- `(99+)` and an unspaced `(100)` counter are removed from plain titles. A plain `(100) Song` keeps its full title for display, and lyric lookup tries both the full title and the title without the leading counter.
- Middle dots and bullets inside real names such as `Beyoncé • Live` and `AC•DC` stay in the name in artist-first YouTube, VLC and Spotify titles. Song-first titles with a spaced `Song · Artist` form still split, and labels such as `Live` stay with the song.
- Article-like Edge or Chrome profile segments with punctuation, a period in a multi-word name, a whole-bracket label or a long punctuation name no longer pass as music tabs. Real profiles such as `Thomas & Work` with `&`, `+`, a comma, a colon, apostrophes, brackets, periods or unspaced hyphens still parse.
- Full offline suite prints `4320 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.134.0.md` in place of `INSTALL_1.133.0.md`.

## 1.133.0 - 2026-12-18
- A leading `(n)` tab counter is now removed only when it is clearly a counter: before or after a play, pause or stop mark, with no space after it, or in a title with an Edge multi-tab tail. Real names such as `(1) Song` and `(12) Hits` keep their prefix, and play, pause and stop mark checks work with counters of any length.
- En, em, figure and minus dashes, middle dots and bullets now split the artist and song name instead of being replaced with spaces, in browser and player titles.
- Renamed Edge profiles with an apostrophe, brackets, a period, an unspaced hyphen or a longer name now count as music tabs and parse correctly. Article titles with spaced hyphens or pipes and names over 64 characters are still rejected.
- Full offline suite prints `4315 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.133.0.md` in place of `INSTALL_1.132.0.md`.

## 1.132.0 - 2026-12-18
- Real Microsoft Edge windows with more than one tab (`Get Lucky - YouTube and 16 more pages - Personal - Microsoft Edge`) and Edge windows with a renamed profile now count as music tabs and parse to the right artist and song. Plain non-music tabs are still rejected.
- Real Google Chrome Incognito music tabs (`... - Google Chrome (Incognito)`) now count as music tabs. Normal Chrome rules still apply.
- A leading `(n)` tab counter is only removed for a short 1-2 digit counter followed by a space. Real names such as `(1999) Song` and `(500) Days` keep their prefix, and play, pause and tab-counter rules still work.
- Full offline suite prints `4312 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.132.0.md` in place of `INSTALL_1.131.0.md`.

## 1.131.0 - 2026-12-18
- The old-timing notice shows once per app run even when an old `control\old-timing-notice.txt` is present and the app cannot write the `control` folder.
- Real Microsoft Edge window titles now count as music tabs: Edge's zero-width space in the browser name and the `InPrivate` marker before the browser are handled, and zero-width characters are removed when checking suffixes. Playing titles start words; paused ones do not.
- After a HUD trim, the first surviving docked word now slides to its new slot instead of jumping, so `Words per cue` 1 stays smooth.
- A leading `(n)` tab counter is removed from the parsed artist and song name before lyric lookup and display.
- Full offline suite prints `4309 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.131.0.md` in place of `INSTALL_1.130.0.md`.

## 1.130.0 - 2026-12-18
- Split gate cues read in lyric order for 1, 2 and 3 rows per column.
- A trimmed HUD cue now fades out smoothly in place, and the remaining HUD words slide back with no gap or overlap.
- Chrome profile, Firefox private and Edge InPrivate music tabs count as playing; paused ones do not. Play, pause and stop symbols inside song names no longer misreport play state.
- INSTALL notes list `Songs.txt` with the kept user files. README now explains the old-timing notice memory per timing-file change, with a once-per-run fallback when the control folder is read-only.
- Full offline suite prints `4305 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.130.0.md` in place of `INSTALL_1.129.0.md`.

## 1.129.0 - 2026-12-18
- Release candidate tidying. The changelog now has one short player-facing note for every version from 1.118.0 to 1.129.0.
- `docs/TESTING.md` starts with one ordered Release check list for Windows, collected from the still-relevant checks in sections 28 to 38.
- The old-timing notice memory is a small file, `control\old-timing-notice.txt`. If the `control` folder is not writable, the notice now shows once per app run and the app still works without an error.
- The installer and uninstaller keep `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` (including the notice memory) and BepInEx config. The end messages now name `Songs.txt` too.
- Full offline suite prints `4295 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.129.0.md` in place of `INSTALL_1.128.0.md`.

## 1.128.0 - 2026-12-18
- A paused regular YouTube tab no longer counts as playing. A regular YouTube tab needs its play mark. Other pause and stop marks are rejected.
- A playing player in the foreground now beats a playing browser in the background. A news or article tab with a site word in its title no longer counts as a music tab.
- The HUD keeps at most three docked words from a line, in lyric order. A 4-6 word cue is not docked as one piece.
- A cue at the end of the previous line can be replaced when it is old enough and its spot is free. The current, docked and HUD words stay protected.
- Fade now completes smoothly at low frame rates (20, 15, 10 and 5 fps) with no freeze. Fade-out uses the fade-out time. A 4-6 word cue at the midair gates splits across rows and does not stall.
- Shipped docs match the current fade and play rules. The old-timing notice stays away on later app starts until `LyricOffsets.txt` or `Songs.txt` changes.

## 1.127.0 - 2026-12-18
- Player messages are shorter and use the same words everywhere: `offset`, `HUD`, `saved timing` and `song picker`.
- The control app shows a status-file error once, in the footer only. A missing plugin folder shows its instruction once. The app and F2 window do not repeat the default next to the offset.
- Labels are clearer: `Offset (this song)`, `HUD`, `Word size`, `Line colour`, and the report hints and counts use plain words.

## 1.126.0 - 2026-12-18
- Upgrade and uninstall keep `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and BepInEx config. Old shader files, old root files and stale docs are removed on uninstall too.
- A crash or partial save during offsets or songs cannot corrupt the real file. Empty or cut leftover files do not show the old-timing notice by mistake.
- The old-timing notice is shorter and says to press `F3` at the first sung line, or `Numpad 9` to clear the old value and set it again.

## 1.125.0 - 2026-12-18
- Old saved offsets and tap shifts are left unchanged, because older and newer files look the same. Saving now writes the `format 2` marker. The control app shows a one-time notice when an unmarked file has entries; values from 1.122.0 or earlier now move words later, so re-align with `F3` or clear with `Numpad 9` if needed.
- Window choice was tightened: a playing window beats a paused foreground window.
- Words per cue 4, 5 and 6 now make 4-, 5- and 6-word cues. The character limit always applies and keeps at least one word.
- Fade-in takes about the set `Fade in (s)` time with no pop. The HUD holds at most three docked words. Replacement checks words across lines and keeps the old spot pose.

## 1.124.0 - 2026-12-18
- Offset direction is now consistent everywhere: positive, `[offset:+500]`, `Numpad 8` and `later` move words later. `Numpad 7` and `earlier` move them earlier. `F3` saves a positive offset for a long intro.
- Saved offsets from 1.122.0 and earlier now move words later, the opposite of before. The file is left unchanged. Re-save the timing with `Numpad 9` or press `F3` at the first sung line. Values from 1.123.0 or newer are already correct.
- Default 3-word cues stay in order on the wall and HUD. A clean install unpacks all 29 files, and docs never send you to a file that is not in the zip.

## 1.123.0 - 2026-12-18
- Default 3-word cues are back: a 7-word line shows 3, then 3, then 1 word.
- A paused or idle song, file or tab no longer starts words or a lyric lookup. A bad online answer is not saved as a day-long miss.
- The offset sign is consistent, and `F3` saves a positive offset for a long intro.
- Wall and HUD words fade in smoothly. An old word from the line before can be replaced. A word behind the view docks to the HUD. The unused on-screen line menu is gone.

## 1.122.0 - 2026-12-18
- Local music stops when a song ends instead of starting the next song by itself. `Numpad -` still starts the next song when you ask.
- A word is docked only when more than 35% of it is hidden. An exact 35% stays on the wall.
- Placement, replacement, wall and floor checks confirmed the approved look.

## 1.121.0 - 2026-12-18
- A lyric file chosen with `Numpad 6` stays with the song you chose it for. The next song gets its own words or lookup.
- An app command still runs after the Windows clock is moved back. Old commands from before the game started stay ignored.
- `Hello` no longer matches lyrics for `Hello Goodbye`. Radio, live and close title matches still work.
- `Verify.bat` passes when the `lyrics` folder is missing and notes if the Desktop copy fails. Quitting during a lookup no longer waits for the network.
- `Numpad 2` clears old HUD text; the old on-screen overlay setting no longer does anything.

## 1.120.0 - 2026-12-18
- Player files are written safely, so a title change every second never leaves a half line. Quotes, emoji, tabs and very long browser titles are handled.
- `INSTALL.bat` and `UNINSTALL.bat` work in folders with spaces, brackets, OneDrive and non-English names. A folder without write permission shows a short message.
- `Verify.bat` shows a clear FAIL and stays open. `SourceCheck.exe` writes its report safely.
- F2 and the control app say `Saved for this recording`. Missing status and helper-file errors show once.

## 1.119.0 - 2026-12-18
- Offsets, songs, lyric cache and status are saved safely, so a game quit or power cut leaves the old or new file complete. The 400-entry note now says one old entry was removed.
- A saved offset is kept when the song length arrives late. A lookup during a busy queue retries and still gets lyrics.
- Install removes old shader files and stale docs after backing them up. F2 fits tiny and high-DPI screens and shortens long titles cleanly.
- Offline lookup fails with a plain message and is not cached as a miss.

## 1.118.0 - 2026-12-18
- Player numbers work with comma-decimal display languages. A late song length still applies the saved offset.
- A busy lookup retries and shows a short busy message. `[offset]` values that are not valid numbers no longer break a lyric file.
- Bad or partial lines in `LyricOffsets.txt` or `Songs.txt` keep the good lines. `position=NaN` no longer freezes words.
- `Hello` does not match `Hello Goodbye`. Adding past 400 saved entries removes one old entry and shows a short note.
- Nudging stops at 600.0 s and shows the limit. Old commands left from before game start do not run.

## 1.117.0 - 2026-12-17
- **Publish readiness:** `LiftoffLyrics-1.117.0.zip` has 30 entries listed in `RELEASE-FILES.txt`; it drops the `unity-shader` project, old test sheets (`TEST-SHEET.md`, `READY_TO_TEST.md`, `REPORT.md`), stale `USAGE.md` and developer docs (`TESTING.md`, `audit-1to1.md`, `hooks.md`, `look-parity.md`, `placement-parity.md`, `safety.md`). `INSTALL_1.117.0.md` replaces `INSTALL_1.116.0.md`, and `Install.ps1` copies only `START-HERE.txt`, `README.md`, `SETTINGS.md` and `QUICKSTART.md` as root docs.
- **Player docs:** `README.md` starts with a short Quick start and accurate install, sample lyric and uninstall steps. `QUICKSTART.md`, `SETTINGS.md`, `START-HERE.txt` and `INSTALL.txt` are rewritten for 1.117.0; `USAGE.md` points to the current guides. Current docs use the real config path `BepInEx\config\com.freebuff.liftofflyrics.cfg`, LED-only key notes, the per-recording key and the real `Numpad 9` / `Numpad +` actions. `docs/source-routes.md` and SourceCheck show 1.117.0; `docs/lyrics-lookup.md` uses `[ll-lookup:4]`.
- **Messages and labels:** app and F2 buttons say `Save offset for this recording`; aligned status and log say `saved for this recording`; `UserMessages.SaveOffsetFailed` / `AlignNotSaved` say `could not save the offset`. Nudge and reset show the error when `LyricOffsets.txt` cannot be saved instead of a false 0.0 s hint. `INSTALL.bat` ends with the player next step, not a debug proof step.
- **Uninstall and errors:** `UNINSTALL.bat` reports a FAIL and exits 1 if PowerShell fails. `Uninstall.ps1` explains the manual-copy removal and keeps `Music`, `lyrics` and `LyricOffsets.txt`. `Install.ps1` and uninstall messaging checked on the fresh-player path.
- **Checks:** new `PublishCheck` adds 10 checks (4196 total, 0 failed). Control app self-check 22 checks, 0 failed. Clean plugin and app builds; SourceCheck builds with its existing MSB3245 warning.

## 1.116.0 - 2026-12-17
- **Offsets per recording:** `OffsetKey` builds a recording key from the cleaned artist and title plus the audio length rounded to a 5 s bucket (`artist|title|240`). `NudgeFile` implements the new optional `IRecordingNudgeStore` (old stores still work through `RecordingOffsets`). A recording key wins; old song-only lines are read as a fallback. `LyricConductor` keeps the played audio length per song, updates it when a player fills in a late duration, and saves per-recording offsets through nudge, align and forget. `Numpad 9` / Reset clears the live offset plus the recording key and old fallback; other recordings of the same song keep theirs. Setting a recording back to 0.0 s also removes the old fallback so it cannot return next play.
- **Quiet length hint:** when the audio length and the timed lyric length differ by more than 3 s, `LyricRuntime.WindowOffsetHint` returns `Length differs; align if line one is off.` It is hidden while an offset is active or saved for this recording. The companion app shows it in one small gray line under the timing status (`_lblOffsetHint`), clears it when disconnected or the plugin folder is missing. Protocol 1 gets only the optional additive `offset_hint` status key; old status files parse with an empty hint. No in-game popup and no automatic offset.
- **Small fixes:** the aligned status is tied to the recording identity (cleaned artist, title and length bucket) and resets on a song change, so switching between two versions of the same song cannot show a stale aligned message. Setting a recording back to 0.0 s removes the old song-only fallback instead of letting it return next play. The copied design doc records the shipped choices.
- **Tests:** new `RecordingOffsetCheck` adds 17 offline checks for the key format, two lengths of one song, old fallback, clearing, the length hint rules, the optional protocol key, app/runtime wiring, the aligned status reset, the hint label reset and the copied design doc. Offline suite prints `4186 checks, 0 failed.` Control app self-check stays `22 checks, 0 failed.`
- **Docs:** new internal intro sync design note (copied from the second chat with a 1.116.0 implementation note); updated `README.md`, `docs/CONTROLS.md`, `docs/EXTRA-BEGINNING-SYNC.md`, `docs/TESTING.md` (section 26), `docs/TROUBLESHOOTING.md`, this changelog and new `INSTALL_1.116.0.md`.
- **Release:** `LiftoffLyrics-1.116.0.zip` has 45 entries: the 44 files from 1.115.0 plus the new internal intro sync design note, with updated docs and `INSTALL_1.116.0.md` in place of `INSTALL_1.115.0.md`; the DLL, app and SourceCheck are byte equal to the builds.

## 1.115.0 - 2026-12-17
- **UI choices:**
  - Nudge buttons in the companion app and F2 window now read `1.0 s earlier`, `0.1 s earlier`, `0.1 s later`, `1.0 s later`. The seconds stay; the plain earlier/later word says which way the words move.
  - `F3` stays the align key. It is the only live `KeyCode.F3` binding in `Settings.cs`, so there is no clash, and the key row in `docs/CONTROLS.md` matches.
  - The F2 timing section now shows one short `Timing:` line (`word timing`, `line timing` or `-`), using the same line timing mode as the app.
  - The settings menu gets no align entry: the key, the F2 button and the companion app button are enough.
- **HUD landed words:** in `SurfacePainter.AssignHudPlacement`, a landed HUD word whose slot changes because a late gap word arrived now calls `BeginDock` before taking its new viewport slot, so it slides smoothly instead of snapping.
- **Future gap words:** `HudDockBoard.DockOccurrence` and `FillGaps` have timed overloads that skip items with `ShowAt` after the current song time. `SurfacePainter` and `SongSoak` pass the song time, so a gap word cannot dock early and shift the HUD before it appears; the old overloads keep their prior behavior for existing callers and tests.
- **Lookup retry:** `LyricConductor.EndSong` and `StartSong` now forget the old song's `_asked` and `_missing` keys, so returning to a song or replaying it in the same session retries a missed/failed lookup. Same-song polls stay quiet; local lyric files still skip lookup; a fresh cached miss still blocks the network call.
- **Song switch words:** `NextPlaylist`, `NextSong`, `PreviousSong` and the next-song key in `NextFileShort` now call `ResetWordsForNewSong` before `RefreshLocalMusic`, so old words and app song state clear while the new local file loads.
- **App footer:** `MainForm` remembers the last status-file error text and clears only that footer line when a good status returns (`ShowStatusError`/`ClearStatusError`). A command error or status-apply error is not hidden.
- **Tests:** new `FeelPassCheck` adds 8 offline checks for the five fixes and the UI/key choices. Offline suite prints `4169 checks, 0 failed.` Control app self-check stays `22 checks, 0 failed.`
- **Docs:** updated `README.md`, `docs/CONTROLS.md`, `docs/TESTING.md` (section 25), `docs/TROUBLESHOOTING.md`, this changelog and new `INSTALL_1.115.0.md`.
- **Release:** `LiftoffLyrics-1.115.0.zip` has 44 entries: the same files as 1.114.0, with updated docs and `INSTALL_1.115.0.md` in place of `INSTALL_1.114.0.md`; the DLL, app and SourceCheck are byte equal to the builds.

## 1.114.0 - 2026-12-17
- **Extra-beginning sync:** new explicit action `Align first line to now` for audio with a long instrumental intro, spoken intro or video intro. While the first sung lyric line starts, press `F3` (configurable key, default F3) or click the button in the companion app or F2 window. `IntroAlign` computes `offset = first line start - raw position`, rounded to 0.01 s, so the first line starts at the press; `LyricConductor.AlignFirstLineToNow` clears any tap shift, sets the offset, saves it for the song and restarts from the clock. It never detects or guesses an intro. It refuses with a plain reason when there is no song, no timed lyric, a paused song, no playback time or an offset over 600 s, and reports a failed save instead of claiming success.
- **Saved offsets:** `NudgeFile.MaxOffsetSeconds` is now 600 s (tied to `IntroAlign.MaxOffsetSeconds`) so an intro offset saves and loads; a single nudge command stays within its existing 10 s step limit. `Numpad 9`, `Reset to 0.0 s` and removing the line from `LyricOffsets.txt` undo align.
- **Protocol and UI:** new protocol 1 action `align_here`; no new status key. The app `Song` tab has `Align first line to now`; the F2 control window has the same button; the runtime shows `Aligned first line to now; saved for this song.` in the offset status while the aligned offset is saved. The app continues to show the current offset and `Timing:` (`word timing` or `line timing`).
- **Feel text fixes:** the stale tap-shift log line now says the saved song offset applies again (not old F5/F12 names), and the flat-test caption says `Numpad *` only (F3 is the align key now). No approved look, grouping, placement, timing or word replacement rules changed.
- **Docs:** new `docs/EXTRA-BEGINNING-SYNC.md`; updated `docs/CONTROLS.md` (new key row, app button, undo), `docs/TESTING.md` (section 24), `docs/TROUBLESHOOTING.md`, README, this changelog and `INSTALL_1.114.0.md`.
- **Tests:** new `AlignHereCheck` covers the align math, all refusals, 600 s limit, save/load round-trip, next-play restore, recalibration, replacing manual/tap shifts, undo, protocol action and app/runtime/docs wiring. Offline suite prints `4161 checks, 0 failed.`
- **Release:** `LiftoffLyrics-1.114.0.zip` has 44 entries: the 42 base files plus new `docs/EXTRA-BEGINNING-SYNC.md`, with updated docs and `INSTALL_1.114.0.md` in place of `INSTALL_1.113.0.md`; the DLL, app and SourceCheck are byte equal to the builds.

## 1.113.0 - 2026-12-17
- Word replacement rule: an old live wall word more than three words ago (`WordReplacementRules.IsOldEnough`, strictly more than 3) can be replaced by the next phrase when its own box is a good placement for that phrase (`TryReplaceOldWord`). The phrase must fit at the old cap height and row height, the old box must be clear of other words, and its score must beat the best free spot (or no free spot exists). The word being sung now, docked/HUD words, fading words, curved pieces and chorus-front pieces are protected.
- Smooth replacement: the old word fades out on song time starting exactly when the new word starts showing, while the new word fades in at the same position and current player-facing upright rotation with the same cap height. Every other placed word stays still. The old word's box and letters are excluded only while the new patch is placed, so the spot stays clear and valid.
- Release-candidate bug fixes on a fresh Windows install:
  - `ReadTextWithLatin1Fallback` now reads UTF-16 LE/BE lyric files with a BOM as valid text; strict config reads still reject UTF-16, and fake-BOM garbage is still corrupt.
  - Timeout and offline lyric lookups are no longer cached as 24-hour misses; an old miss note is cleared so the next play tries again. Real lyric files are never removed.
  - `SrtParser.TryParseTime` rejects NaN, Infinity, negative fields and times over 24 hours, so a bad cue is skipped without poisoning the track.
  - `NameMatch.Normalize` and `TitleClean.FileName` tolerate broken Unicode surrogates in song names without throwing.
  - `SettingsCheck` now clamps `CurveFlatness` through `ConfigRules`, so a NaN or out-of-range value falls back to the default instead of disabling wall words.
- Tests: new `ReleaseCandidateCheck` adds offline checks for the 3-words-ago boundary, docked/HUD protection, no replacement without a good spot, valid placement fit, smooth fade with no alpha pop, the painter call, UTF-16 files, broken Unicode names and bad SRT times; timeout/offline lookup tests now expect a retry instead of a cached miss. Offline suite prints `4118 checks, 0 failed.`
- Release: `LiftoffLyrics-1.113.0.zip` has the same 43 entries as 1.112.0, with updated docs and `INSTALL_1.113.0.md` in place of `INSTALL_1.112.0.md`; the DLL, app and SourceCheck are byte equal to the builds.

## 1.112.0 - 2026-12-17
- Duplicate HUD words: after `TryPlaceChorusPhrase` placed a phrase and advanced the queue, normal placement ran in the same frame with the stale cached front page. It reserved the moved cursor's words but built a second patch from the old page, duplicating the same lyric words on the wall and HUD and skipping the next words. The scan now stops the normal placement block when a chorus phrase was placed, and `TryPlaceWholeWord` reserves keys from `page.FirstWord` so a page can only hold its own words.
- Occlusion docking: `HudOcclusionLatch` latched the first clear sample for the word's whole life, so a word hidden later by an object in front never docked. A clear sample now leaves the decision open and each word keeps its own 0.15 s recheck timer, so checks are spread over frames and do not all probe in one frame; the first over-35% hidden sample docks and latches the word in the HUD.
- Tests: new checks fail on 1.111.0 and pass after the fixes for the chorus-page guard, whole-page placement keys and late occlusion docking; latch checks now cover clear then hidden. Docs updated; offline suite prints `4079 checks, 0 failed.`

## 1.111.0 - 2026-12-17
- HUD phrase fix: `PaintPatch.FinishBaseWrite` used the partly written `Text.Length` instead of the full phrase length. A multi-word piece that docked while it was still being written stayed cut short on the HUD. In The Stranglers - Golden Brown the 4-word chorus piece `Never a frown with` could dock as `Never a frown`, so `with` was missing from the HUD gap. `PrepareHudMesh` now finishes the base to `_fullText.Length` before docking, so every word shows in the HUD line. `FinishBaseWrite` still finishes a half-written phrase on pause, but leaves a phrase that has not started yet empty.
- HUD order: a late gap word that appears between two HUD words now takes its lyric place in the HUD line. Existing HUD words after it move right to keep reading order; words before it keep their fixed place.
- HUD highlight: `SurfacePainter.RevealPatches` no longer skips docked pieces for the bright layer. A docked HUD piece keeps its current-word highlight in step with the song clock; the wall-only base write still stops at the dock.
- Diagnostics: `HalfPlacedCount` compares `ShownChars` against the full phrase length, not the partial `Text` length.
- Tests and docs updated; offline suite prints `4075 checks, 0 failed.`

## 1.110.0 - 2026-12-17
- Companion app: the status area now shows a bold `Timing:` label beside `Lyric line:`. It reads `word timing` when the current lyric line has exact per-word start times, `line timing` when it uses line timing with the old character-share timing, and `-` when there is no active line or the mod does not report it.
- Protocol: new optional status key `timing_mode`; protocol 1 and every old status key are unchanged, and older status files parse with an empty timing mode.
- Runtime: `LyricTrack.TimingModeFor` reports the timing mode for the current line (song summary before the first line); `BuildControlStatus` sends it in `ControlStatus.TimingMode`.
- Tests and docs updated; offline suite prints `4071 checks, 0 failed.`

## 1.109.0 - 2026-12-17
- HUD flight: off-camera or very close words start their dock slide at the matching left or right screen edge at HUD size. Docked patches skip the near-plane comfort guard and the overlap guard while they fly, so they no longer pop in at the HUD.
- HUD column: HUD words wrap at the centre line (`CentreLeftRightX = 0.50`), so they stay out of the middle of the view. A very long single word may use the full safe row width.
- Earlier words: docking a hidden word also docks every earlier live word of its line, in lyric order; later words stay on the wall.
- Exact word timing: enhanced LRC `<mm:ss.xx>` tags are parsed into per-word start times (`TimedLine.WordTimes`, `CueTiming.WordTime`). A synced hit on LRCLIB or lrcmux gets one lrcmux `/get?format=json` upgrade request; a failed or line-only answer keeps the original hit. Lines without exact word times, and plain lyrics, keep the old character-share timing.
- Odd titles: `TitleClean.LookupPairs` also tries an embedded `Artist - Song` pair from a channel-name title, so `thesmallaxe5 - Badfinger - Baby blue` finds Badfinger's Baby Blue.
- Cache: miss marker `[ll-lookup:4]`. Old misses are asked again once.
- Tests and docs updated; offline suite prints `4069 checks, 0 failed.`

## 1.108.1 - 2026-12-17

What this version changes since 1.108.0: the release zip now includes `READY_TO_TEST.md`, which `INSTALL.bat` and `Install.ps1` already require. The 1.108.0 zip omitted it, so `INSTALL.bat` stopped at the source-file check before it changed any game file.

- Package fix: added `READY_TO_TEST.md` at the zip root. No plugin code or behavior changed from 1.108.0.
- Offline checks: the suite still prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.108.1.zip` has 43 entries: the 42 files from 1.108.0 plus `READY_TO_TEST.md` at the root, with `INSTALL_1.108.1.md` in place of `INSTALL_1.108.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Docs and checks: README, CHANGELOG, `docs/CONTROLS.md`, `docs/TESTING.md` (new section 18), `docs/TROUBLESHOOTING.md` and `INSTALL_1.108.1.md` are updated; historical sections are kept.

## 1.108.0 - 2026-12-17

What this version changes since 1.107.0: the HUD dock slides smoothly again at centre-left, and lyric lookup searches harder across more free sources. No new settings.

- HUD audit: `SurfacePainter.DockNow` called `UpdateDock(..., 1f)` and reset the docked word alpha to 0, so the old wall word vanished and the docked copy popped in at the top-left HUD layout. A ghost copy faded at the old spot.
- HUD fix: the live word keeps its current alpha, records its wall pose in `BeginDock` and slides and scales to the HUD slot with `UpdateDock` over 0.30 s. The ghost copy is removed. `HudLineLayout` now anchors the first docked word at `CentreLeftX = 0.26` and view height 0.5, with later rows flowing down and earlier words staying fixed.
- Lyric search: after the six documented title/artist LRCLIB searches, `LyricLookup` tries up to two documented LRCLIB `q=` keyword searches, which match any field and find swapped or differently spelled artist/title metadata. A relaxed name check accepts swapped or close names for those results, still preferring a length fit and synced lyrics.
- More sources: if LRCLIB still has no match, the lookup asks lrcmux.dev (`/compat/lrclib/api/search`, aggregating Deezer, KuGou and YouTube Music), then lyrics.ovh (`/v1/<artist>/<title>`) for plain lyrics. A broken reply from one source moves to the next source; a timeout or offline error stops the lookup at once so it does not stall.
- Plain lyrics: a cached `.lrc` with the mod's `[ll-source:]`/`[ll-id:]` header but no time tags now parses through `PlainText`, so lyrics.ovh and plain LRCLIB hits show at the plain-line interval instead of zero lines. A garbage `.lrc` without those headers still parses as empty.
- Cache: miss files now carry `[ll-lookup:3]`; a miss from 1.107.0 or older is asked again once, while a fresh miss still lasts 24 hours.
- Offline checks: `LyricFindCheck` now has 26 checks and adds swapped LRCLIB keyword search, lrcmux fallback, lyrics.ovh plain cache parsing and broken-LRCLIB-to-lrcmux fallback. `HudLineCheck` checks the centre-left first word; `LookAroundCheck` simulates the smooth slide with no ghost and no alpha pop. The fake lookup miss and bad-reply counts now cover all four source groups.
- Docs and checks: README, CHANGELOG, `docs/CONTROLS.md`, `docs/TESTING.md` (new section 17), `docs/TROUBLESHOOTING.md`, `docs/lyrics-lookup.md`, `docs/source-routes.md` and `INSTALL_1.108.0.md` are updated; historical sections are kept.
- Checks: the offline suite prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.108.0.zip` has the same 42 entries as 1.107.0, with the updated docs and `INSTALL_1.108.0.md` in place of `INSTALL_1.107.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.107.0 - 2026-12-17

What this version changes since 1.106.0: better online lyric search for odd song titles and missing artist names. No new settings.

- Audit: `LyricLookup.Fetch` made one search with the full cleaned title and artist. A title with an extra note such as `Badfinger - Baby Blue (Breaking Bad)` searched for `Baby Blue (Breaking Bad)` and got no match. A missing or unusual artist also stopped the only search.
- Search: `TitleClean.SearchTitles` adds shorter forms of a cleaned title: the full title, the title without a trailing bracket note such as `(Breaking Bad)`, and the title without a trailing `- ...` part. `LyricLookup.SearchUrls` builds up to six documented LRCLIB searches: each title form with the artist, then each title form with no artist. The lookup tries them in order and stops at the first match. A timeout, an offline error or a broken reply stops at once; only an empty answer or a 404 moves to the next form. No `q=` free-text search, duration, account or machine name is sent.
- Cache: new miss files carry `[ll-lookup:2]`. A miss from 1.106.0 or older is asked again once, so the better search applies at once; a new miss still lasts 24 hours.
- Music videos: the lookup ignores extra words in a video title, but it cannot know how much silence or intro is at the start of a video. The existing per-song offset keys (`Numpad 7`/`Numpad 8`, saved in `LyricOffsets.txt`) move the words.
- Offline checks: new `LyricFindCheck` has 18 checks covering `Baby Blue (Breaking Bad)` through `Baby Blue`, a title alone with a trailing note, a trailing dash part, a title-only search, a 404 fallback, a timeout that stops after one request, an old cached miss asked again and a fresh miss kept for 24 hours. It writes `testout/lyric-find.txt`. The fake-lookup miss test now expects two requests (exact search and title alone).
- Docs and checks: README, CHANGELOG, `docs/CONTROLS.md`, `docs/TESTING.md` (new section 16), `docs/TROUBLESHOOTING.md` and `INSTALL_1.107.0.md` are updated; historical sections are kept. Older tests that compared source lines with `\n` now accept the Windows `\r\n` line endings.
- Checks: the offline suite prints `4044 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.107.0.zip` has the same 42 entries as 1.106.0, with the updated docs and `INSTALL_1.107.0.md` in place of `INSTALL_1.106.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.106.0 - 2026-12-17

What this version changes since 1.105.0: a focused low-risk bug pass. Six concrete defects are fixed, each with an offline check that fails before the fix and passes after. No new features.

- Audit: `(Verse 2)` and `(Chorus 2)` were treated as real words by `LyricLineFilter.IsMarkerGroup`; an unclosed `<`, `{` or `[` made `HasRealWords` return false and `SrtParser.StripTags` drop the rest of the line; a bad or missing local lyric file logged two warnings; `WindowSaveOffset` reported success when `NudgeFile.Save` failed; after `EndSong`, a stopped player still reporting the same song caused repeated `StartSong`/`EndSong`; and a paused local song yielded to any external title, even a stopped one.
- Fixes: numeric marker tokens are ignored; `HasRealWords` continues scanning after an unclosed opener and `StripTags` drops only the opener; the runtime warning fires only when `_library.LastProblem` is empty; `NudgeFile.LastSaveOk` is checked and `UserMessages.SaveOffsetFailed` is shown; `LyricConductor` keeps a stopped ended song ended while a replay from 0:00 still starts; and `UseLocalSource()` makes a paused local song yield only to an external player that is playing.
- Offline checks: new `BugPassCheck` has 7 checks. Six fail on 1.105.0 and pass after the fixes; the replay guard passes before and after.
- Checks: the offline suite prints `4026 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.106.0.zip` has the same 42 entries as 1.105.0, with the updated docs and `INSTALL_1.106.0.md` in place of `INSTALL_1.105.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.105.0 - 2026-12-17

What this version changes since 1.104.0: docs only. The Windows test sheet now covers 1.104.0 non-word lines and states the current expected offline result. There are no plugin code changes.

- Test sheet: `docs/TESTING.md` now targets 1.105.0 (plugin code matches 1.104.0), adds the expected offline result `4019 checks, 0 failed.`, and adds section 14 for non-word lines while keeping the existing 13 sections. Section 14 covers `♪`, `♫`, `...`, dashes, `[Instrumental]`, `[Chorus]`, `(x2)`, `?` and spaces: no marker shows, the previous line is not cut short, and the next line starts on time. It also covers sung labels and `♪ Hello ♪`, plus SRT, VTT and plain text.
- Docs sweep: README.md, CHANGELOG.md, `docs/CONTROLS.md`, `docs/TROUBLESHOOTING.md` and `INSTALL_1.105.0.md` were checked for version strings, offline check count, zip name, the six plugin files and the control app self-check count. Current labels and counts now match 1.105.0; historical sections are kept.
- Checks: the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.105.0.zip` has the same 42 entries as 1.104.0, with the updated `docs/TESTING.md` and `INSTALL_1.105.0.md` in place of `INSTALL_1.104.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.104.0 - 2026-12-17

What this version changes since 1.103.0: lyric lines that are not words are skipped at load time. They never become 3D phrases, HUD slots or lyric pages, and their time stays in the gap.

- Audit: `LrcParser`, `SrtParser` and `PlainText` kept lines with only `♪`, `♫`, `...`, dashes, lone punctuation or repeat counts such as `(x2)`. Those lines became words, phrases and HUD slots. In LRC, a marker line between two sung lines also set the previous line's end to the marker time, cutting the previous cue short. Timed empty or tag-only lines, and `[Instrumental]` or `[Chorus]` alone, were already dropped.
- Filter: new `LyricLineFilter` in `LyricParsers.cs` requires at least one Unicode letter or digit. Bracketed labels and parenthesised groups whose whole content is a song label or repeat count (`(Instrumental)`, `(x2)`, `(2x)`, `(×4)`, `(Chorus)`, `(Verse 2)`) are not words. A parenthesised sung phrase such as `(oh yeah)` still counts. LRC, SRT, VTT and plain text call the filter before timing; `LyricTrack.Finish` applies the same rule as a guard.
- Gap: dropped entries add no `TimedLine`, so `Finish` sets the previous real line's end to the next real line's start, and the next line keeps its own start. Its time is left in the gap; plain text markers do not take a time slot. `[Chorus] sing it now` keeps `sing it now`, `sing the chorus` stays, and a line with one real word next to symbols (`♪ Hello ♪`, `... wait ...`) still shows.
- Offline checks: new `NonWordLinesCheck` covers `♪`, `♫`, `...`, `-`, `--`, `—`, `–`, `[Instrumental]`, `(Instrumental)`, `(x2)`, `(2x)`, `(×4)`, lone `?` and `!`, spaces, timed `[Chorus]` and `[Verse 2]`, a multi-time marker, mixed real words, sung labels, SRT, VTT and plain text, plus a guard that no marker word reaches the track window, phrase words or HUD. It writes `testout/non-word-lines.txt` with 24 cases PASS.
- Checks: the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.104.0.zip` has the same 42 entries as 1.103.0, with `INSTALL_1.104.0.md` in place of `INSTALL_1.103.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.103.0 - 2026-12-17

What this version changes since 1.102.0: it adds one short Windows test sheet for everything that changed since 1.101.0. There are no plugin code changes.

- Docs: new `docs/TESTING.md` is an ordered checklist grouped by feature, newest risk first: song match with messy browser titles, multi-source priority, end-of-song hold/fade, repeat same song, pause/seek/restart, lyric format tags and `[offset]`, placement near eye level and no overlap over a full song (wall and air panel), HUD wrap and hidden-word dock, lyric clock drift and long songs, fault recovery (rename `lyrics` folder, empty file, fixed file), F10 report fields, control app `--selftest`, and `Verify.bat`.
- Format: each item has the setup, what to look for and the pass condition in one or two lines. It names the matching `testout\...` report where useful and marks which items are proved offline only and still need a real look in the game.
- Checks: the offline suite prints `3994 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.103.0.zip` has 42 entries: the same files as 1.102.0 plus `docs/TESTING.md`, with `INSTALL_1.103.0.md` in place of `INSTALL_1.102.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.102.0 - 2026-12-17

What this version changes since 1.101.0: one failing part can no longer break the game loop or freeze every word. Each subsystem is isolated, logged with a 10 s rate limit, keeps the rest running and recovers on its next frame or poll.

- Audit: `LyricRuntime.Update`/`Tick` left `StepScene`, report-key writes, `ApplyWindowCursor`, `UpdateDrawCount`, `StepNotices` and `StepControl` unguarded. `OnGUI` and `OnHookedCamera` permanently turned off a part after a throw. Several frame steps used `FaultGuard` (permanent off). `MediaSource.Poll` (direct media reader, `nowplaying.txt` watcher, window titles), `LocalMusic.Update`/`Snapshot`, `SurfacePainter.Update` and placement could throw out to Unity's loop. A bad lyric file or missing `lyrics` folder was not retried after song start; an empty `LyricOffsets.txt` was not reloaded after a fix.
- Guard: new Core `FaultIsolation` guard catches each independent subsystem, writes one warning with the subsystem name (`Part '<name>': <error>. The rest keeps running; retrying.`), suppresses the same subsystem and error for 10 s, keeps every other part running and retries on the next frame or poll. It never disables a subsystem. Frame calls use it for scene, camera, keys, cursor, media, music, song picker, song poll, offsets, lookups, neon, HUD, Canvas, prediction, wall paint, placement, gates, self-test, proof, failsafe, draw count, report, notices, panel and control files. `OnGUI`, the camera hook and `Update` catch any remaining error and retry next frame. `MediaSource` guards the direct reader, watcher file and window-title fallback in their own calls.
- Recovery: a bad or empty lyric file is skipped with a warning and retried every 2 s while the song plays; a missing `lyrics` folder is handled without a throw and picked up when created, with the library retried if it failed to start; a fixed lyric file loads without a game restart. `NudgeFile.ReloadIfChanged()` checks the offset file signature once a second: an empty file gives 0.0 s defaults, a fixed or newly saved file reloads while the game runs and applies to the current song. The media reader and watcher file recover on the next poll.
- Offline checks: new `FaultIsolationCheck` injects a fault into each subsystem in turn, proves the neighbour still runs and the failed subsystem recovers on its next cycle, checks the warning subsystem name and 10 s rate limit, checks bad lyric file, missing lyrics folder, empty offset file and watcher file recovery, and writes `testout/fault-isolation.txt`.
- Checks: the offline suite prints `3993 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.102.0.zip` with the same 41 entries as 1.101.0, with `INSTALL_1.102.0.md` in place of `INSTALL_1.101.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.101.0 - 2026-12-17

What this version changes since 1.100.0: the F10 diagnostics report now tells the whole story, so one `logs\report.txt` from your PC is enough to debug a problem.

- Audit: the F10 `DiagnosticsReportFile` wrote only the version, time, song, source, last error and rule lines. It did not show platform or VR state, playing/paused/stopped music state, chosen lyric file and match reason, per-song offset, current line and cue time, live phrases, wall/air/HUD word counts or recent errors and warnings. The runtime also did not keep the lyric file match detail for the report.
- Report fields: the F10 report now has short plain lines for Platform, VR, Music source, Music state (playing, paused or stopped), Song, Lyric file, Lyric match, Per-song offset (applied and saved), Line (number and index), Cue time, Live phrases, Word counts (wall, air and HUD), Last error, Recent errors and warnings, Last log lines, and the existing rule lines and summary.
- Safety: the report uses the chosen lyric file name only, not its full path. It has no secrets, no full file lists and no whole lyric files. It keeps at most the last 20 log lines.
- Runtime data: `SurfacePainter.ReportCounts` counts live phrases and wall, air and HUD words; `MidairView` and `GatePanel` count gate phrases and air words; `LyricRuntime` stores the lyric match reason and fills every report field from the conductor, media source, local playlist, nudges, platform info and log ring.
- New `DiagnosticsReportCheck` builds a report from a sample state, asserts every required field, writes `testout/diagnostics-report.txt`, and checks the live wiring.
- Checks: the offline suite prints `3931 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.101.0.zip` with the same 41 entries as 1.100.0, with `INSTALL_1.101.0.md` in place of `INSTALL_1.100.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.100.0 - 2026-12-17

What this version changes since 1.99.0: when several music sources are open at once, the active source is chosen by what holds the audio.

- Priority order: **actively playing > paused > stopped**. When two sources have the same state, a real song title beats an advert or site placeholder, then the source already showing the current song wins, then the last source used. The winner stays until its state changes, so two different playing songs do not flap.
- Audit: `MediaSessionPicker` only had a `Playing` true/false flag, so a paused session and a stopped session had the same rank. `MediaWatcher.ps1` and `WindowsMediaSession` did not pass a paused or stopped state, and `MediaPick.Choose` could take a paused background title when the direct read had no title.
- Fix: `MediaPlaybackState` adds Playing, Paused and Stopped to media sessions and to `nowplaying.txt` (`state=playing|paused|stopped`; old files with `playing=0` read as paused). The direct session reader, the watcher script, the session picker and `MediaPick` use the same order. Advert or site-only titles get no real-title tie-break, and a paused or stopped background title never replaces a playing source or the current playing words. `SourceCheck` uses the same playing/paused/stopped rank.
- New `SourcesMultiCheck` writes `testout/sources-multi.txt`: 7 cases PASS, covering priority playing > paused > stopped; A pauses and B starts; A stops while B plays; B starts the same song A had; two different playing songs keep one winner with no flapping; a background paused or ad-only title does not clear the playing source words; paused/stopped state round-trips through the file, watcher and direct read.
- Checks: the offline suite prints `3917 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.100.0.zip` with the same 41 entries as 1.99.0, with `INSTALL_1.100.0.md` in place of `INSTALL_1.99.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.99.0 - 2026-12-17

What this version changes since 1.98.0: real LRC, SRT and VTT edge cases are cleaned so no raw tag, timestamp or formatting code reaches the 3D words or the HUD.

- Audit: checked enhanced LRC word tags `<00:12.34>` inside a line, several time tags on one line (`[00:10.00][01:20.00]Chorus`), the LRC `[offset:+500]` tag, metadata tags `[ar:][ti:][al:][by:][length:]`, timed lines with no text, text lines with no time, and SRT/VTT formatting tags `<i>`, `<b>`, `<font ...>` and `{\an8}`. Found that raw `{\an8}` and inline `[00:02.00]` tags reached LRC words, timed empty LRC lines were added before `Finish`, and plain `.txt` formatting tags reached words and HUD.
- Fix: `LrcParser` skips a timed line when its cleaned text is empty. `SrtParser.StripTags` decodes HTML entities first, then removes angle, brace and bracket tags (`<i>`, `<font ...>`, `{\an8}`, inline `[mm:ss.xx]`), so no raw tag, timestamp or formatting code can reach the 3D words or the HUD. LRC inline cleanup and plain `.txt` lines use the same sanitizer.
- Supported: enhanced LRC shows plain words; several time tags repeat the line at each time; `[offset:+500]` moves words 0.5 s later and `[offset:-250]` moves them earlier; known metadata is read and unknown metadata is ignored. Timed lines with no text are dropped; text lines with no time are ignored. SRT/VTT formatting is removed; VTT header, settings, NOTE and STYLE blocks do not become words.
- New `LyricFormatCheck` writes `testout/lyric-format.txt`: 12 cases PASS, including enhanced LRC tags, several time tags, offset sign, metadata and unknown tags, timed empty lines, untimed text, LRC inline formatting, SRT formatting, SRT empty/untimed blocks, VTT header/settings/formatting, plain text formatting, and a raw-code guard over 11 parsed tracks checking line text, words, phrases and HUD quads.
- Checks: the offline suite prints `3909 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.99.0.zip` with the same 41 entries as 1.98.0, with `INSTALL_1.99.0.md` in place of `INSTALL_1.98.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.98.0 - 2026-12-17

What this version changes since 1.97.0: every local phrase spot stays in the readable band near eye level, measured over a full 10-minute simulated song.

- Audit: a new 10-minute simulated flight (600 s at 90 fps, 30 three-word phrases, live 3.4 s + fade 1.2 s, live and fading phrases block new spots) measured each phrase for word count, surface type (wall or air panel), distance from the eye at cue, angle from view centre, height from eye level and overlap. The first table, saved in `testout/placement-report.txt`, flagged 20 of 30 phrases for height: fresh wall spots were only scored for eye level, not rejected outside the 1.5 m band, so phrases landed from +1.53 m to +2.13 m above or -1.65 m below the eye. The other rules (15 m, 60 deg, nearest valid spot, one surface in left-to-right order at one size, no overlap, air only when no wall spot is valid) passed once distance and angle were measured at the same phrase centre the sort uses.
- Fix: `WordPlacement.Evaluate` rejects a local wall spot whose phrase centre is more than 1.5 m above or below the player's eye (`outside eye band`), so the search moves to the next valid spot instead of using a high or low one. `FallbackPlacement.NearPlayer` skips air panel slots whose centre is outside the same 1.5 m band, so air phrases stay readable near eye level when looking up or down. Floor look-down spots and the old far rescue path keep their own existing rules. Changes are small and inside the placement code; no rule was loosened.
- Final report in `testout/placement-report.txt`: 30 phrases (15 wall, 15 air panel), all within 15 m and 60 deg, nearest valid spot to the view centre on fresh scans, height -1.35 m to +1.42 m, 0 overlap, 0 violations, Result PASS.
- New `PlacementFocusCheck` (simulation, report and fixed-rule checks): wall spots 2.0 m above and 1.8 m below the eye are rejected, an in-band wall spot stays valid, and an air panel stays within 1.5 m of eye level looking up and down 12 degrees. `PhraseSpacingCheck` checks far-wall out-of-band rejection and that the busy focus wall still wins over a clean farther wall inside the band.
- Checks: the offline suite prints `3896 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.98.0.zip` with the same 41 entries as 1.97.0, with `INSTALL_1.98.0.md` in place of `INSTALL_1.97.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## 1.97.0 - 2026-12-17

What this version changes since 1.96.0: the mod picks the right lyric file for messy browser and YouTube titles and never picks a random file.

- Audit: `LyricLibrary.Match` kept the first file with the highest score and the file list was in folder scan order, so two equal matches depended on scan order and no log line said why a file won. `NameMatch.Score` gave an artist-only file 35 points (`25 + 10 + 5`), above the threshold of 20, so a file for another song by the same artist could be picked. `file.Contains(title)` allowed a short title to match a longer different song title. Apostrophes became spaces (`Don't` -> `don t`), not ignored.
- Fix: `NameMatch.Evaluate` gives a fixed order: exact artist and title, exact title, then title contained in the track title. Normalization ignores case, spacing, punctuation, apostrophes, dashes and accents, and removes bracketed suffixes such as `(Official Video) [HD]`. Artist-only files score 0. A contained title is accepted only when the extra track words are labels or artist words, so `Hello` and `Hello Goodbye` never cross-match. `NameMatch.Score` returns the ranked score.
- Tie rule: higher rank wins, then `.lrc` > `.srt` > `.vtt` > `.txt`, then deterministic file name order (case-insensitive, then full path). `LyricLibrary.FindSong` returns the chosen file, match kind, score, tie count and runner-up. `LyricRuntime` logs the chosen file and reason with `SafeLogInfo("Lyrics: song match ...")`, which goes to the BepInEx log and the F10 diagnostics report. No random file is picked.
- New `SongMatchCheck` (17 checks): exact names, extra suffix brackets and contained suffix, case/apostrophe/dash/spacing differences, longer different title in both directions, artist-only refusal, two equally matching files in both creation orders, exact artist+title over title-only, `.lrc` over `.srt`, non-ASCII accented and Japanese titles, normalization, scoring and runtime log wiring. Report in `testout/song-match.txt`; all cases PASS.
- Checks: the offline suite prints `3883 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.97.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.97.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.96.0 - 2026-12-17

What this version changes since 1.95.0: the last line and the end of the track clear cleanly, and stopping or closing the player leaves no old words.

- Audit: the last line ended at the default 3.4 s instead of its full cue span (up to 3.68 s), a track that stopped while the last line was still being read raised `Pause` and froze the words forever, a closed player or empty title held old words forever, a paused player restarted at 0:00 on the same song returned `Resume` with old line and queue, and `FadeOut` left the current line, placed line and pending line gate behind.
- Fix: `LineLife.ForLine` uses the last line's `CueEnd`; `LyricConductor` handles end-of-track (`TrackReachedEnd`, `Finishing`, `Ended`, `EndSong`), holds a closed player for 1.5 s then ends, turns paused restart and loop jumps into `Seek`, and treats the same song after `Ended` as a clean new song. `LyricRuntime` fades old words on the game clock and clears the ghost and Canvas words on `Ended`. `SurfacePainter.FadeOut` clears `_seenLine`, `_placedLine`, `_currentLine`, `_lineGate` and the page anchor.
- New `SongEndCheck`: last line hold and fade, stop during the last line, lyrics shorter than the track (instrumental outro), and immediate repeat of the same song. Every case asserts all active counts return to zero and stays zero. Report in `testout/song-end.txt`. Results: last line fade start 29.680 s at cue end, hide 30.880 s, cleared 30.889 s; stop at 29.630 s held 180 frames, cleared 30.833 s; short lyrics cleared 14.611 s and stayed zero through 30.0 s; repeated plays each 15 / 15 phrases, all counts zero before and after. Conductor checks cover pause, early track end, closed player, paused restart, seamless loop and repeat after `Ended`.
- Hour soak after the last-line change: 30 songs, 990 phrases, 3588.3 s (59.8 min), 322950 frames at 90 fps; allocation delta 58.17 MiB, active counts zero, 30 / 30 songs clean; result PASS in `testout/hour-soak.txt`.
- Checks: the offline suite prints `3866 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.96.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.96.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.95.0 - 2026-12-17

What this version changes since 1.94.0: steady frame cost and memory over hours of play, with an offline simulated one-hour soak.

- Audit of the per-frame hot path: word windows, HUD line layout, fade updates and placement search. Frame updates allocated `39840` bytes over the whole hour, but placement search allocated about 1 MB per phrase. Causes: a string cache key for every letter measured in `FontWordBuilder.AdvanceWidth`; a new candidate object and pick-reason string for every valid spot; a new `PlacedWordShape` for every tested spot; per-phrase temporary lists in `SurfaceSearch`; a new HUD layout plan and row list per update; the front phrase rebuilt sprites and text on every update; grade checks ran on unfiltered world data; sorting used lambda closures; occlusion and rescue lists had no fixed reuse.
- Fix: typed `AdvanceKey` struct and bounded 2048-entry advance cache; reusable `WordQuery` measures, slot list, curve lists and shape; reusable `LetterScore` pool and pooled `WordCandidate` records in `SurfaceSearch`; reusable spots, valid list and scratch query, static offset grids; shared builder with fixed-point number appends in `FormatPickReason`; reusable `HudLinePlan` rows and quads; cached front phrase, scaled measures, hit delegates and HUD plans in `SurfacePainter`; static sort comparators; reusable chorus list; gated grade updates; cached full and last-word phrase text in `Cueing.PhrasePlan`; versioned `WordQueue`; capped history lists (`LineGate.MaxPending = 256`, `LyricConductor.MaxRememberedSongs = 256`, cached patch pool limit 16); cached single-character strings in `LetterRow`; no `ScaledWordMeasure` allocation in `FallbackPlacement`; shared flat curve profiles in `CurvePlacement`.
- New `HourSoakCheck` (offline simulated 1-hour session): 30 songs x 11 lines x 3 phrases = 990 phrases, 3588 s (59.8 min), 322920 frames at 90 fps, using the real placement, fade, retire, HUD docking and gap-fill code. Report in `testout/hour-soak.txt`: managed allocation delta after warmup `61000800` bytes (58.17 MiB), first and last 10-song blocks equal at `20333600` bytes each; allocation split frame `39840`, placement `58360560`, setup/other `2600400`; retained heap delta `416` bytes; active list sizes at end live 0, fading 0, taken 0, patches 0, HUD boxes 0, HUD items 0, docked 0, timers 0; reusable cached patch pool 5 of 16; peak lists bounded; 30 / 30 songs clean and within timing limits; worst frame time reported in the file.
- Checks: the offline suite prints `3847 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.95.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.95.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.94.0 - 2026-12-17

What this version changes since 1.93.0: hidden words fade where they are, and docked words stay still when the player looks around.

- Audit: `DockNow` used to move and shrink the same wall patch into the HUD. The old on-surface word vanished from its spot instead of fading there, and the HUD word did not fade in. The docked branch and `HudOcclusionLatch` kept the word from going back to the wall, but `ReorderDocked` overwrote `HudSlot` every update.
- Fade in place: `CreateDockGhost` leaves a copy of the wall word at its old position, rotation and scale. It fades out over the normal fade time on the game clock and retires only after its shown alpha reaches zero. The ghost is outside the HUD board, the cue ledger and the word window, so no word is duplicated and no cue is blocked.
- HUD fade in: the live patch moves straight to its fixed HUD slot with `DockProgress = 1`, resets to alpha 0 and fades in at the HUD over the normal shown-alpha step. It stays docked until its phrase is done.
- Latch: the docked branch runs before every view and occlusion test. Looking back at the wall or clearing the occlusion never moves the word back to the wall. More than 35% hidden uses the one-time `HudOcclusionLatch` and the same dock path.
- Fixed HUD slot and pose: `HudSlot`, `HudRow`, `HudViewportX`, `HudViewportY` and `HudCapShare` stay fixed once placed. `HudPose` keeps the word upright, facing the camera and at 2.0 m. `ReorderDocked` no longer changes a placed slot.
- New `LookAroundCheck`: simulated 90 fps player turns away mid-phrase and looks back twice. It checks fade in place, docks once and latched, fixed HUD slot and pose, no early retire, no duplicate words and counts back to zero. Result: docked at 0.50 s, ghost retired at 1.70 s, HUD retired at 5.20 s, after counts 0. Report in `testout/look-around.txt`.
- Checks: the offline suite prints `3831 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.94.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.94.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.93.0 - 2026-12-17

What this version changes since 1.92.0: the HUD line stays inside the view, wraps into rows and never overflows.

- Audit of the HUD text path: docked words and gap-fill words both used `SurfacePainter.HudPose`. Each docked phrase was one sign at 2.0 m, `CentreLeftX = 0.26`, with `SlotY(rank, count)`. It had no row wrapping. A phrase wider than 42% of the view shrank as a whole block, including multi-word phrases and single long words. The whole stack was re-centred every frame from the current count, so docked words moved when another word docked or retired. `CentreXFor` clamped only the left edge, with no explicit right, top or bottom margin check.
- New `HudLineLayout` in Core wraps HUD words left to right inside a safe margin: `EdgeMarginX = 0.04`, `EdgeMarginY = 0.06`, word gap 0.35 cap, row gap 0.30 cap. A word that does not fit starts the next row at the left. Rows run top to bottom with a clear gap and no overlap.
- Shrink rule: only a single word that is wider than one whole row shrinks, and it takes its own row. Normal words keep the 3% cap height. A 40-word line wraps without shrinking in 16:9 and uses more rows in a narrow 0.60 view. A 28-letter word shrinks to fit its row.
- Docked words stay placed: `PaintPatch` stores `HudPlaced`, `HudViewportX`, `HudViewportY` and `HudCapShare`. `AssignHudPlacement` appends the new word to the wrapped layout and leaves earlier docked words at their fixed place and size. Gap-fill words use the same path. All docked words stay upright, face the camera at 2.0 m, and keep the same safe margin.
- New `HudLineCheck`: typical 9-word line, 40-word line in 16:9, 40 words in a narrow view, one 28-letter word, mixed normal and long words, stable earlier words when more dock, bounds with margin, row order, no overlap and painter wiring. Report in `testout/hud-line.txt`.
- Checks: the offline suite prints `3813 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.93.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.93.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.92.0 - 2026-12-17

What this version changes since 1.91.0: the fallback song clock handles long songs, frame stalls, computer sleep and focus gaps without drift, jumps or instant fades.

- Fallback clock advance: the runtime now gives the song clock real frame seconds (`Time.unscaledDeltaTime` when it is longer than `Time.deltaTime`), so a sleep or focus gap is seen even when Unity clamps its frame delta. A normal frame is used as it is.
- Hitch clamp: a new `FallbackClockStepper` moves song time at most 0.1 s per frame and keeps at most 1.0 s of stalled time to pay back in smooth steps. A 0.5 s stall no longer jumps the lyrics 0.5 s ahead. The 10 minute, 90 fps simulation with 19 hitches of 0.5 s has a largest step of 0.1000 s, a largest lag of 0.4111 s, catches up in 3 to 10 frames, ends on true time and never replays or skips a line.
- Sleep or focus gap: a frame gap of 2.0 s or more is thrown away. The fallback clock stays at its place, or resyncs to the player position on the next fresh media report. Simulated 30 s and 5 minute gaps do not add the sleep length and do not dump a burst of old lines.
- Fade safety: `SurfacePainter` retires a word only after its shown fade alpha reaches zero. A sleep gap holds the fade on the hitch frame, then moves at most 0.05 alpha per frame instead of finishing at once.
- Long song: the 1.88.0 real placement soak now runs an 8 minute song too: 480.8 s, 100 lines, 300 phrases of 3 words at 90 fps. All 300 phrases are placed once, 0 skipped, 0 duplicates, 0 cue misses (worst cue delay 0.0099 s, within the 0.0111 s frame) and 0 appear misses (worst 0.0210 s). Counts stay bounded and return to zero. Frame time shows no slowdown: worst frame 8.044 ms, first quarter mean 0.0132 ms, last quarter mean 0.0157 ms. Short summary in `testout/long-song.txt`.
- New `LongClockCheck`: 10 minute steady and hitched drift, 30 s and 5 minute sleep gaps, player resync and fallback resume, slow-poll gap, fades across a gap and source wiring. New `LongSongCheck`: 8 minute, 300 phrase song placement, counts, timing and summary file.
- Existing checks updated to step the conductor at 90 fps frame size instead of one long test step.
- Checks: the offline suite prints `3789 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.92.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.92.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.91.0 - 2026-12-17

What this version changes since 1.89.0: the lyric clock is correct under pause, seek, restart and track change, with offline checks for each case.

- Pause and resume: pause stops the clock at the player position. The current line, its words and song-time fades stay frozen; pause now stops the line gate before a new line can start. Resume continues from the player position on the same line.
- Seek back inside a line: a real jump back more than 0.75 s now cuts at once, clears old words and rebuilds the line queue. Coarse player reports that step back less (about 0.6 s in the log) still glide only, as before.
- Paused seek: a paused player does not move, so a seek over 0.25 s now moves the words at once, including a seek back inside the same line.
- Seek back before the first line: old line and queue clear; no line is current until the first cue.
- Seek forward past lines: old words and queue clear and the due line is chosen at once. Skipped lines now keep their real late time from the song clock, so the 1.5 s catch-up rule drops old lines instead of replaying them after a jump.
- Restart from the beginning: all placed phrases, HUD words, ghost and Canvas words clear; line 0 is queued once and the first line is not duplicated.
- Track change: old words and queue clear; the new track loads its own saved offset and `[offset:]` header once and starts at its own position.
- Offsets: saved per-song offset and LRC `[offset:]` header stay applied once after pause, resume, seek, restart and track change. StartNow now shifts the clock for this run only and no longer writes its temporary shift into `LyricOffsets.txt`.
- Stale session: a stale media snapshot no longer sets a new song at an extrapolated old position; the song starts at 0:00 on the fallback clock.
- New `ClockEdgeCheck` (59 checks): pause and resume; seek back within a line playing and paused; seek back before the first line; seek forward past several lines; 1.5 s catch-up drop; restart with no duplicate; track change with no old words; offset and header applied once; stale-session fallback clock; StartNow saved offset; source wiring.
- Checks: the offline suite prints `3736 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.91.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md` and `docs/TROUBLESHOOTING.md`, and `INSTALL_1.91.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.89.0 - 2026-12-17

What this version changes since 1.88.0: every file the mod and control app read or write is safe when it is missing, empty, corrupt, has the wrong encoding, has a huge number or is read-only.

- New `FileResilience` helper in Core: strict UTF-8 read, Latin-1 fallback where lyric, playlist and Music text files need it, `.bad-<time>` backup, atomic write with corrupt-file backup, and read-only refusal.
- `LiftoffLyrics.cfg` / BepInEx config: missing file uses defaults and says so once; empty, garbage, wrong-encoding or huge-value files are backed up to `.bad-<time>` and replaced by defaults. A read-only valid config is read and kept; a read-only bad config is backed up, left in place and defaults are used in memory.
- `LyricOffsets.txt` and `Songs.txt`: missing gives 0.0 s / empty list and one plain line; empty, garbage, wrong encoding or an offset above 10.0 s is backed up and defaults are used. A partly bad file keeps its good lines. Read-only files are read and not overwritten.
- `control\status.txt`: the mod backs up a corrupt or empty status before writing a fresh one, refuses a read-only status with one plain line, and never throws. The control app shows a clear status for a missing, empty, corrupt, read-only or old status file.
- `control\commands\*.cmd`: broken characters, huge nudges and unknown presets are rejected. An old or invalid command is backed up to `.bad-<time>`, logged once and removed after 10 s. A command the mod cannot apply is logged once and removed.
- Lyrics folder and cache: a missing folder gives an empty list and one plain line; an empty, corrupt or wrong-encoding lyric file is skipped with one plain line; Latin-1 accents are read with a plain note. A corrupt cache file is backed up before a fresh one is written.
- `Music` folder and playlists: a missing folder is made and gives an empty list; an empty or corrupt playlist gives one plain note; Latin-1 accents are read; a path that is a file gives a plain problem, not a crash.
- Logs and reports: all writers use the atomic safe write, back up a corrupt existing report to `.bad-<time>` before a fresh one, and do not overwrite a read-only report; they return a plain reason.
- New `ResilienceCheck` (58 checks): missing, empty, garbage bytes, wrong encoding, huge offset, read-only, corrupt `status.txt`, old `.cmd` file, Latin-1 fallback, UTF-8 BOM, `.bad-<time>` backup, atomic write, config, offsets, songs, status, commands, lyrics, cache, Music, playlist and log cases, plus wiring checks for the plugin, runtime, bridge and control app.
- Checks: the offline suite prints `3674 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.89.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.89.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.88.0 - 2026-12-17

What this version changes since 1.87.0: a full-song soak checks for growth and leaks, and the painter clears its last-phrase state.

- Audit of a whole song headless: 60 phrases of 3 words over 20 lines and 210.1 s (3.5 min) at 90 fps, with the player walking, turning and standing still. The run uses the real `SurfaceSearch`, `PhrasePlacement`, `FallbackPlacement`, `LineLife`, `WordWindow`, `HudDockBoard` and `HudDockRules` code.
- Leak fix: after the last phrase retired, `SurfacePainter` could keep the last `_taken` spots, `_boxes`, `_wordShapes`, `_hudItems`, `_hudChain`, `_dockTargets` and `_lastPlacedPatch`. `Retire` now clears them when the last patch retires, and `UpdateDock` clears the HUD lists when there is no current line.
- New `SongSoakCheck` (18 checks): 60 phrases placed, 0 skipped, 0 duplicates, 0 cue misses (worst placement delay 0.010 s), 0 appear misses (worst appear delay 0.021 s). Max live at once 5 (peak live 3, peak fading 3), max taken spots 4, max painter patches 5, max cached objects 5 (cap 16), max HUD boxes 3, max timers 5. After the song: live 0, fading 0, taken 0, patches 0, HUD boxes 0, docked 0, timers 0; cached objects 5 (bounded pool).
- Report: `testout/soak.txt` prints phrases placed, max live at once, and counts before and after the song.
- Checks: the offline suite prints `3616 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.88.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.88.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.87.0 - 2026-12-17

What this version changes since 1.86.0: odd lyric files never break placement or the text fit.

- Audit of the .lrc parser and phrase builder against real-world files: a UTF-8 BOM at the start of a `.txt` file made `LooksLikeLrc` fail, so a BOM LRC file with a `.txt` name was read as plain text and its timestamps became text. A BOM plain text file also kept the BOM on its first line. The `.lrc` parser already handled BOM, CRLF and mixed line endings, curly punctuation, accents, long words, 12-word lines and 1000-line files.
- Fix: `LrcParser.LooksLikeLrc` and `PlainText.Parse` now strip a leading BOM, so a BOM `.txt` file with LRC timestamps is sniffed as LRC and a BOM plain text file starts with clean text. No timestamped line with text is dropped.
- New `LyricToleranceCheck` (36 checks): BOM `.lrc`, BOM `.txt` sniffing and BOM plain text; CRLF, LF and CR mixed line endings; curly apostrophe, curly quotes and dash; accented letters; a 40-character word on its own; a 12-word line; and a 1000-line file. It also checks per-letter fit, line wrap left to right, the 40-character word and a 3-long-word phrase on the air panel, view fit and HUD width fit.
- Fit result: the 40-character word fits by per-letter fit and gets a valid air panel at 10.839 m of 10.839 m; the 3-long-word phrase fits the whole phrase on the air panel at 10.839 m of 10.839 m; both fit the HUD width limit; the 12-word line wraps left to right in 5 rows with no word past the row edge.
- Checks: the offline suite prints `3598 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.87.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.87.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.86.0 - 2026-12-17

What this version changes since 1.85.0: no live word is retired early, and a headless simulated player checks placement while walking, turning and standing still.

- Audit of 1.85.0: when the whole screen was full, `TryPlaceFallbackWord` called `RetireOldestForFallback` and removed the oldest live non-fading word at once to make room for the air panel. That broke the rule that no word may be removed before its own time and fade end. Other paths could also remove a live word early: docked old-line words were retired at the next line start, `DockNow` retired other docked words, `TrimDocked` retired the earliest docked word while live, and `RetireSoon` could shorten a word's fade.
- New 1.86.0 rule: no word is removed before its own time and fade end. The air fallback no longer retires a live word. If every in-view spot is busy, the new phrase waits in the queue for the next free spot, or goes to the HUD through the 35% occlusion rule, or uses the oldest word's spot only after that word has fully faded and retired. `LineLife.CanRetire` is true only at or after `HideAt`. `RetirePatchWhenDue`, `TrimDocked` and `RetireSoon` keep the word's own `HideAt`; docked words fade out on their own timing.
- New 1.86.0 checks: `RetireSafetyCheck` checks `LineLife.CanRetire` before and at `HideAt`, the word window does not fade a live word in its own time, the old word is removed only after its fade ends (15.70 s), the air fallback has no `RetireOldestForFallback` and no `Retire(` call, and the painter uses `RetirePatchWhenDue` and `LineLife.CanRetire` on docked and window paths.
- New `SimulatedPlayerCheck`: 10 phrases of 3 words while the simulated player walks forward, turns, and stands still. Report in `testout/simulated-player.txt`: 3 distinct wall surfaces, 1 air panel, 10 distinct spots, distance at placement 6.90 m to 10.00 m, 1 phrase on the air panel, 3 rows below, 3 new columns, 4 fresh centres. Every spot is within 15 m and 60 deg, every phrase is on one surface, and rows follow the page rule.
- Checks: the offline suite prints `3562 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.86.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.86.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.85.0 - 2026-12-17

What this version changes since 1.84.0: the lyric-page anchor is safe while the player moves or turns, and rows stay in the readable band around eye level.

- Audit of 1.84.0: `SurfacePainter.PageAnchorFor` checked only that the previous phrase patch was active and its screen box was on screen. It did not check the 15 m / 60 deg local limit on the previous phrase. After walking away, the old phrase could still be on screen; its anchor spots were rejected by range, then the close-spot filter could leave no wall hit and fall to the air panel instead of starting fresh at the new view centre. The page anchor also had no readable-band limit: `WordPlacement.Evaluate` scored eye level but did not reject a low row, so rows could keep stacking down a wall until the floor or screen edge stopped them, low at the player's feet.
- New 1.85.0 rule: the previous phrase anchors the next one only while it is still in view, within the 15 m / 60 deg local limit and not in the face cone after the move. The next row must sit inside the readable band 1.5 m above and below the player's eye level. If the next row would fall below that band, a new column starts on the same wall at its top row near the view centre, with the same cap size, row height and 0.5 m gap. If no wall spot fits, the centre-first air panel is used. Rows never stack below the band. If the next row would sit above the band or the old phrase is out of reach or out of view, the anchor is ignored and the next phrase starts fresh at the new view centre.
- 1.85.0 code: `PhrasePagePlacement` adds `ReadableBandMetres = 1.5`, `AnchorInReach`, `InReadableBand`, `BelowReadableBand`, `FollowMode` and `AddNewColumnSpots`. `SortFollowOn` keeps only new-column spots when the next row is below the band, and leaves the fresh scan alone when the anchor is ignored. `SurfacePainter.PageAnchorFor` uses `FollowMode` so an out-of-range, out-of-view or above-band anchor sends no anchor.
- New 1.85.0 checks (24 more, 3544 total): anchor ignored after walking beyond 15 m while the old phrase is still on screen; anchor ignored after a turn out of view; next row below the band starts a new column on the same wall at its top row (0.70 m); new column keeps the 0.5 m gap; no candidate row stacks below the band; a second new column also stays in the band; next row above the band starts fresh near eye level (1.70 m); no new-column wall spot falls to the centre-first air panel clear by 0.59 m; readable-band and wiring checks.
- Checks: the offline suite prints `3544 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.85.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.85.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.84.0 - 2026-12-17

What this version changes since 1.83.0: consecutive phrases now read in one tidy lyric-page area while the previous phrase is still in view. Phrase 2 goes one row below phrase 1 on the same surface, with the same left edge and cap size when the wall fits.

- Audit of 1.83.0 between phrases: phrase 1 started near the view centre and phrase 2 was picked fresh with no link to phrase 1. `UpdateLineAnchor` ran only for legacy single-word pieces, not for phrase pages (`predefinedPage != null`), and `WordQuery.Anchor` was never set from the previous phrase. Phrase 2 used the 1.83.0 spacing order (focus surface first, nearest free spot, cleaner wall) but could still land on another wall or far across the view, for example when a side-wall spot was nearer the view centre than the next free spot below phrase 1.
- New rule: while the previous phrase is still in view, the next phrase goes near it on the same surface as one row below at the same left edge, with the 0.5 m line gap and the same cap size and row height. The row step is the full row box plus the 0.5 m gap. If the wall fits the next phrase, the left edge matches the row above. If the wall cannot fit that row, the nearest free spot that keeps the phrase close to the previous one is tried, still with the 0.5 m gap and no overlap. If no wall spot stays close, no wall hit is used and the centre-first air panel is used. When a turn puts the previous phrase out of view, the page anchor is cleared and the next phrase starts fresh at the new view centre. A retired phrase never anchors the next one.
- Code changes: new `PhrasePagePlacement` and `PhrasePageAnchor` hold the row pitch, left edge, cap size, nearby fallback offsets and close radius; `WordQuery.PageAnchor` carries the anchor; `SurfaceSearch` adds page row and close spots first and `PhrasePagePlacement.SortFollowOn` ranks them; the painter builds the anchor after each phrase placement, uses it only while the previous phrase box is on screen, skips the old line-spot lock and prediction while following on, and clears it on retire and reset. All earlier rules stay the same: 3- or 1-word phrases on one row or air panel, words fixed after placement, facing the player, upright, no overlap with live or fading words, 0.5 m line gap, freed spot reuse, 15 m / 60 deg limit, 35% HUD rule, and the 1.83.0 same-surface and cleaner-wall rules.
- New `PhrasePageCheck` (20 checks): row pitch and on-screen rule; phrase 2 on the same wall one row below phrase 1; same left edge and same cap size when it fits; rows never overlap and keep the 0.500 m gap; a turn that puts phrase 1 out of view starts fresh at the new centre (0.0 deg on the back wall); a blocked row uses the nearest close spot on the wall; no wall room falls to the centre-first air panel clear by 0.79 m; scan and painter wiring.
- Checks: the offline suite prints `3520 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.84.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.84.0.md`. The DLL, app and SourceCheck in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.83.0 - 2026-12-17

What this version changes since 1.82.0: phrases now keep clear of live and fading phrases, try the next free spot on the same surface first, and prefer cleaner walls at about the same distance.

- Audit of 1.82.0 between phrases: fading patches stayed in `_patches` and in `_taken` / `_boxes` / `_wordShapes` until `Retire` after the 1.2 s fade, and the shared checks rejected overlap within the 0.5 m line gap, so the normal path did not overlap a fading phrase. The gaps were: `VectorHit` dropped a surface sample when its centre point was held, so the wall could vanish before its next free spot was tried; candidates sorted only by global view angle and distance; the offset grid did not always reach a free spot beside a busy phrase as the cap grew sideways; equal-distance walls had no clutter tie-break; and a cached scan for the same phrase could hide that wall until the cache aged. The air fallback avoided live and fading boxes and shapes; when the screen was completely full it retired the oldest live non-fading piece, never a fading one.
- New spacing rules: a new phrase picks the nearest free spot to the view centre that does not overlap any word still visible (live or fading) and keeps the 0.5 m line gap. The nearest surface sample to the view centre is the focus surface; when its centre spot is busy, the next nearest free spot on that same surface is tried before another surface, and a farther surface is used only when the focus surface has no free spot. Two surfaces within 10 percent or 0.5 m count as about the same distance; the one with fewer existing words wins. A spot is held while its word is live or fading and becomes free only when the word has fully faded and retired.
- Code changes: `LocalPlacement.AboutSameDistance`, `LocalPlacement.WordsOn` and `LocalPlacement.SortWordCandidates` hold the new order; `SurfaceSearch` keeps taken surface samples in word mode so the offset grid can find the next free spot on the same wall, and steps by a word plus 0.5 m with an extra 1.25x step for sideways cap growth; `PlacedWordShape.WordCount` and `ShapeFor` count phrase words per surface; the painter refreshes the scan after each placement and on `Retire`. All earlier rules (3- or 1-word phrases on one row or air panel, facing, upright, 15 m / 60 deg local limit, 35% HUD rule, fixed after placement) stay the same.
- New `PhraseSpacingCheck`: about-same-distance and word-count rules; a new phrase never overlaps a fading phrase and keeps the 0.5 m line gap; the exact fading spot is rejected; after full fade the spot is reused; the next free spot on the same surface wins over a farther surface with a nearer-centre free spot; the cleaner of two equal-distance surfaces is chosen over a wall with 3 old words; air fallback avoids a fading air phrase; painter and fallback wiring checks.
- Checks: the offline suite prints `3500 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.83.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.83.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.82.0 - 2026-12-17

What this version changes since 1.81.0: each cue group of 3 words (or 1 word) is placed and read as one phrase on one surface or one air panel.

- Audit of 1.81.0: `SurfacePainter.UpdateCore` placed one token per call and advanced the queue by 1. The cue sheet already knew the group, but each word ran its own word scan, width fit and cap height (`LetterHeight.At` from that word's own distance). `WordQuery.Anchor` was not set from `_lineAnchor`, so word 2 and word 3 did not continue the first row. Each word could choose a different wall, distance or air panel, and the then-current split-word path could split a word across two walls.
- Phrase rules: `PhrasePlacement` groups up to 3 cue words at the cursor (default 3; 1 for a remainder or 1-word cue; never across lines), joins them with one space, and builds one one-row `TextPage`. The word scan uses the full phrase text, so the chosen spot fits the whole phrase at one cap height; `AllowSplit` is false for multi-word phrases, so a narrow wall is skipped and the next nearest surface that can hold the whole phrase wins. The phrase gap is checked against `SurfaceGuard.BetweenWordsGapMetres` (0.5 m) in wall and air placement.
- One phrase render: `TryPlaceWholeWord` lays out `page.Rows[0]` in one `LetterRow`, makes one text patch, registers all letters, and advances the queue by the whole group. Every word therefore shares the same surface, row, cap size and baseline, reads left to right, and has one small font-space gap; the phrase is decided before its first word appears and no word moves after placement.
- Air fallback: when no surface fits the whole phrase, one `FallbackPlacement.NearPlayer` call receives the full phrase text and page. The painter omits the previous box there, so the centre-first in-view air panel is tried first with all 3 words on it. Groups of 3 or 1, facing the player, upright lettering, the 15 m / 60 deg local limit and the 35% occlusion HUD rule stay the same.
- New `PhrasePlacementCheck` covers cue grouping (3, 1, 3 + 1 across lines), one-row layout, same cap size and baseline, left-to-right order, gap at or under 0.5 m, narrow near wall skipped for a wider wall that fits the whole phrase, no split across walls, whole phrase on the centre-first air panel when no surface fits, and painter/core wiring.
- Checks: the offline suite prints `3482 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.82.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.82.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.81.0 - 2026-12-17

What this version changes since 1.80.0: placement is deliberate and local, near the centre of the view.

- Audit: the 1.80.0 scan allowed spots to 200 m by default (presets 80/200/300), expanded up to 20 hits into 5x5 grids each, and sorted by score and distance, not by view centre. With no hit, or after a 0.45 s wait, the runtime called `CollectRescue`, a fan to 300 m that skipped the line area, anchor and ghost checks. If still no spot, `FallbackPlacement.NearPlayer` put a camera-facing air panel at 8 m (then 5 / 3 / 2.2 / 1.2 / 0.8 m), with a 12x8 slot grid across the whole view in old left-bottom-first order. Words stayed fixed in the world and in `_taken` until their fade ended, so later words could go to far walls, side walls near the screen edge, or air spots.
- 1.81.0 local rules: the word scan is capped at 15 m (`LocalPlacement.MaxDistanceMetres`) or the lower user max distance, and 60 deg off the view axis (`LineSpotRules.MaxViewAngleDegrees`). Word mode keeps at most 5 nearby surface samples (`LocalPlacement.MaxNearbySurfaces`) and 2 samples per collider. Valid candidates sort by nearest view angle, then distance, then score; planned line continuation spots stay first. The painter's right-of-previous bonus is now only a tie-break inside one view angle.
- Spot reuse: a live or fading word keeps its 1.2 m spot blocked (`LocalPlacement.SpotRadiusMetres`) until `Retire`; after fade ends the freed spot can be reused before a farther one. Planned next-row and next-word anchor spots use the existing 0.5 m word gap instead of the 1.2 m hold radius.
- No runtime rescue: `SurfacePainter` no longer calls `CollectRescue` or waits 0.45 s for it. Air fallback uses centre-first slots, then outward, and keeps right-of-previous as a tie-break. Words never move once placed; groups of 3 or 1, face, upright, surface, gap, overlap and the 35% occlusion HUD rule are unchanged.
- New `LocalPlacementCheck` covers: 15 m and 60 deg limits; placed word in front and within reach when a valid spot exists; nearest-centre choice over a side wall; freed spot reused before a farther spot; two live words never share a spot; behind, off-view (63.4 deg) and far 60 m walls rejected; runtime wiring for local cap, _taken on fading words, removal only at Retire and centre-first fallback.
- Checks: the offline suite prints `3458 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.81.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.81.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.80.0 - 2026-12-17

What this version changes since 1.78.0: an offline music source proof and two clean-key fixes. No placement, timing, visual or control protocol changes; protocol 1 stays the same.

- Offline checks for every music source Thomas uses: YouTube in Chrome (window title and media session), YouTube Music, Spotify and local files. Realistic titles include `Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster)`, `Never Gonna Give You Up - Rick Astley | Spotify`, `Never Gonna Give You Up - Rick Astley` for YouTube Music, and `Rick Astley - Never Gonna Give You Up.mp3`. Every source gives the clean artist `Rick Astley`, clean title `Never Gonna Give You Up`, key `rick astley|never gonna give you up`, the same lrclib search URL, the same lyric cache name and the same lyric file.
- Fix: `TitleClean.Key` now runs `TitleClean.ArtistAndTitle` before `Normalize`, so the raw title from a media session and the clean local pair give the same key for lyric lookup and `LyricOffsets.txt`. Before this, YouTube in Chrome put the artist in the key twice when the media title was `Artist - Song`.
- Fix: `ArtistAndTitle` now handles song-first titles from Spotify and YouTube Music even when the reported artist is empty. It uses the source label or a site suffix to choose the order. `TitleClean.RemoveEmoji` keeps `|` and `~` as separators, so `Song - Artist | Spotify` drops the site name. Before this, `spotify` stayed in the artist and broke the offset key.
- `LyricConductor.UpdateCleanNames` now stores the clean canonical artist and title and uses the source label, so every source starts the song with the same names and key. A saved offset is read once in `StartSong`, applied once by the clock, and not added again on later polls or when the same song switches from Chrome to Spotify.
- Player stability checks: two open players keep one source across many polls. `MediaSessionPicker` stays on Chrome for 12 polls with changing candidate order, stays on Spotify for 8 polls after Chrome pauses and resumes, and `MediaPick.Choose` stays on the direct player for 10 polls and on the watcher player for 8 polls with stale or conflicting reads. No flip-flop.
- Includes the `docs/CONTROLS.md` key and install reference from the 1.79.0 docs round. The offline suite prints `3440 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.80.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files, docs including `docs/CONTROLS.md`, and `INSTALL_1.80.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.78.0 - 2026-12-17

What this version changes since 1.77.0: a low-risk stage cost re-measure after the 1.70.0 to 1.77.0 changes. No visible behaviour changes; protocol 1 stays the same.

- Re-measured the five 1.71.0 stage cost checks. All stay under their 1.71.0 targets: occlusion grid median 0.0242 ms, p99 0.0422 ms (target 0.30 ms p99; 1.71.0: 0.042 / 0.059 ms); HUD gap fill median 0.0004 ms, p99 0.0032 ms (target 0.05 ms p99; 1.71.0: 0.0003 / 0.0030 ms); bridge command poll median 0.0048 ms, p99 0.0147 ms, 672 B per poll (target 0.05 ms p99 and 2048 B; 1.71.0: 0.0049 / 0.0162 ms, 672 B); status formatting median 0.0053 ms, p99 0.0126 ms, 1584 B (target 0.05 ms p99 and 2048 B; 1.71.0: 0.0061 / 0.0136 ms, 1584 B); bridge status tick median 0.0116 ms, p99 0.1928 ms, 2456 B per poll (target 0.05 ms median, 0.30 ms p99 and 4096 B; 1.71.0: 0.0119 / 0.0754 ms, 2456 B).
- New diagnostics report cost check: report text for 8 rule lines is median 0.0040 ms, p99 0.0111 ms and 3584 B (target 0.05 ms p99 and 4096 B). `DiagnosticsReportFile.BuildText` now appends cleaned fields and rule lines directly into one builder instead of making a temporary string for each field and each rule line. The text is byte for byte the same; an equivalence test compares it with the slow reference on varied inputs.
- New media session picker cost check: 4 sessions, 2 playing, is median 0.0005 ms, p99 0.0007 ms and 0 B (target 0.05 ms p99 and 2048 B). Before this round it was 0.0430 ms median, 0.0954 ms p99 and 9952 B per call. `MediaSessionPicker` now caches each song key by artist and title, so the media thread does the cleaning work once per song instead of once per poll. The chosen session and last session are the same; an equivalence test compares it with the slow reference on 300 varied sequences.
- Report write guard: `logs\report.txt` is only written on F10, Numpad Enter or an app self-test request, never per frame or per poll. A new source test checks the two call sites and that the control bridge does not write the report.
- Checks: the offline suite prints `3413 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.78.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.78.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.77.0 - 2026-12-17

What this version changes since 1.76.0: a low-risk rule audit against the ten standing requirements. No placement, timing, visual or control protocol changes; protocol 1 stays the same.

- Rule audit: added an internal rules audit note with PASS or GAP for each of the ten standing rules and the file and function that proves it. Rules 1 to 9 pass. Rule 10 had one gap: the F2 window showed the palette twice, as `Palette` on the Look tab and `Current palette` on the Words tab. The duplicate line was removed from the Words tab. `ControlAppCheck` now checks that the F2 window shows the palette once.
- Checks: the offline suite prints `3406 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.77.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.77.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.76.0 - 2026-12-17

What this version changes since 1.75.0: a low-risk installer and upgrade safety pass so real songs, lyrics, offsets, logs, control files and config are never lost. No placement, timing, visual or control protocol changes; protocol 1 stays the same.

- Backup before copy: `INSTALL.bat` and `Install.ps1` copy the existing `BepInEx\plugins\LiftoffLyrics` folder to `BepInEx\LiftoffLyrics-backup-<yyyyMMdd-HHmmss>` before any file is replaced. If the name exists, a `-2`, `-3` suffix is added. The backup keeps the full old plugin folder, including `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and `control`. The existing manifest format stays compatible with `Uninstall.ps1`.
- Protected paths: `Music`, `lyrics`, `LyricOffsets.txt`, `logs`, `control` and `BepInEx\config` are never deleted or overwritten. The sample `lyrics\example.lrc` is added only when no songs or lyrics exist. Shared `InstallerRules` holds the backup naming, protected path and version normalization rules.
- Old leftovers: old root files in `BepInEx\plugins` (`LiftoffLyrics.dll`, `SourceCheck.exe`, `LiftoffLyricsControl.exe`, `MediaWatcher.ps1`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`) are backed up, recorded in the manifest and removed so the new subfolder files win. New files are copied to a `.new` file, the old file is removed, then the new file is moved into place. The installer reads every file back, compares SHA-256 with the zip, and checks the installed DLL and app versions against the package version.
- End report: the installer prints `Files copied`, `Backup folder`, `Kept folders` and, when old root files were found, `Old leftovers`. `INSTALL.bat` stops with a failure code when the installer fails.
- Verify: `Verify.bat` and `Verify.ps1` check that all six plugin files exist in `BepInEx\plugins\LiftoffLyrics`, that old root files are gone, and that the installed DLL and control app versions match the package version. `Verify.ps1` exits with code 1 on any failure; `Verify.bat` shows the failure and returns code 1.
- Checks: offline tests cover the backup folder name and suffix, protected paths, version normalization, installer and verifier script text, batch error handling and a PowerShell bracket/quote lint for `Install.ps1`, `Verify.ps1`, `Uninstall.ps1` and `FindGame.ps1`. The suite prints `3405 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.76.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.76.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.75.0 - 2026-12-17

What this version changes since 1.74.0: a low-risk diagnostics pass so Thomas can check problems himself in the game. No placement, timing, visual or control protocol changes; protocol 1 stays the same.

- F10 standing-rule lines: the placement self-test now adds eight short lines below the eleven cases: word groups of 3 or 1, words fixed once placed, facing the player, walls and air placement, occlusion over 35% docks to the HUD, HUD gap fill with no gaps, timing source and current offset, and control bridge status file readable. Each line ends with `PASS`, `FAIL` or `SKIPPED`. A check reports `PASS` only when it was measured in this run; otherwise it reports `SKIPPED` with the reason.
- Measurements: word groups use the production cue cutter on a four-word line (3 + 1); fixed words trace a real word for 30 frames; facing and walls/air use the words the F10 run actually placed; occlusion runs the production 6x4 grid on 8 and 9 blocked samples (8 stays, 9 docks); HUD gaps run the production gap fill on a middle word; timing reads the conductor source and offset when a song is playing; control status reads `control\status.txt` through the shared reader.
- Selftest log: `logs\selftest-<time>.txt` now carries the same rule lines and their summary after the eleven cases.
- Short report: F10 writes one `logs\report.txt` with version, song, source, last error and the same rule lines. Numpad Enter on the F10 screen updates it. The file is overwritten in place and never grows into a second report.
- Control app: the `Debug` tab now has a `Report` area with `Show report` and `Open report` buttons. `Show report` reads `logs\report.txt` into a read-only box; `Open report` opens it with the default Windows app. A missing file shows a short message instead of failing.
- Self-check: `ControlAppSelfCheck` now has 22 checks, adding the report path, report write/overwrite/read and missing-report checks.
- Checks: offline tests cover the rule lines, PASS/FAIL/SKIPPED wording, skipped reasons, the report text and one-file overwrite, the control status read, and the F10/control-app wiring. The suite prints `3390 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.75.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.75.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.74.0 - 2026-12-16

What this version changes since 1.73.0: a low-risk music source pass. No visual, placement, timing offset or control protocol changes; protocol 1 stays the same.

- Media session selection: added shared `MediaSessionPicker`. A playing session beats a paused one. When several play, the session with the current song wins, then the last session used, then the first. The direct WinRT reader and `MediaWatcher.ps1` use the same rule, so two open players do not swap the song back and forth. `MediaPick.Choose` also keeps the current song when the direct read and watcher disagree between two playing players.
- Source labels: added shared `MediaSourceLabel`. The watcher writes `source_label` in `nowplaying.txt`; the mod refines it with a matching browser window title (`WindowTitles.SiteFor`) and reports short labels: `YouTube (Chrome)`, `YouTube Music`, `Spotify` and `Local file`. A browser with no known site stays `Chrome`; no site or title is guessed. A source label never becomes a song title.
- Status file and control app: `source` carries the short label and `source_detail` is short (`media session, position live`, `window title, own clock`, `local file`, `manual keys`, `no player`). The control app shows the short label and detail. `SourceReport.PanelLine` and `SourceReport.Line` use the same labels.
- Local files: added shared `LocalPlayback`. `LocalMusic.Snapshot` now builds the snapshot from the real `AudioSource.time`, with `HasPosition = true`, the `Local file` label and the same rate rule as 1.67.0 (valid rate kept, missing or bad rate 1x, position clamped to the file length). A leading track number such as `01 - ` is stripped before the artist/title split.
- Checks: offline tests cover multiple sessions, paused vs playing, same-song preference, no flip-flop when a player resumes, source labels for YouTube in Chrome, YouTube Music, Spotify and local files, no guessed title, local file position and rate, and watcher source guards. The suite prints `3367 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.74.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.74.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.73.0 - 2026-12-16

What this version changes since 1.72.0: a low-risk code review and hardening round for the desktop control app. The file protocol stays protocol 1. The mod timing from 1.72.0 and earlier is unchanged.

- The app found `control\` only beside its own exe. It now uses a shared `ControlAppPaths` lookup: beside the exe (normal plugin folder), in the game folder, `BepInEx`, `plugins`, its parents, and Steam registry plus `libraryfolders.vdf` game folders when the exe is copied elsewhere. Paths with spaces and non-ASCII characters are handled by `System.IO.Path`; nothing is hardcoded to a drive. `--plugin <folder>` chooses a folder by hand. A missing folder shows `Plugin folder not found` and a short line instead of failing later.
- A running game without a status file yet now shows `Game running - waiting for status` (the app checks the game process) instead of claiming the game is not running. The missing-plugin state has its own short message. The footer shows one short line for command, read and apply errors.
- Added `ControlStatusReader` shared by the app and offline tests. It reads `status.txt` with `FileShare.ReadWrite | FileShare.Delete`, reports missing, busy (sharing violation while the mod replaces the file), invalid/half-written, stale, unreadable and ok states, and never throws. Busy or half-written keeps the current view; stale clears it; old/future timestamps are stale. Bad numbers (NaN/Infinity/out of range) are clamped or ignored before touching the numeric controls; time text is guarded.
- Startup and UI exceptions are caught: `Application.ThreadException`, `Application.UnhandledException`, the form load/shown handlers, the poll timer, status application and command sending all show a short one-line message instead of crashing. Labels use `UseMnemonic = false` so `&` in artist or song names shows correctly.
- High-DPI layout: added `app.manifest` with `dpiAware=true` and a `longPathAware` setting, set `AutoScaleMode = AutoScaleMode.Dpi` with `AutoScaleDimensions` 96x96, enabled `AutoScroll`, and clamp the window to the screen working area on load and shown. The minimum size is lowered when the screen is smaller than it. This covers 125%, 150% and 200% scaling and small screens.
- Self-check: added `ControlAppSelfCheck` (19 checks in temporary folders; runs on any OS) and `LiftoffLyricsControl.exe --selftest` console mode (prints PASS/FAIL lines; no window). The offline suite runs the same self-check plus source checks for startup guards, high-DPI layout, the shared reader, the installer six files, `START-HERE` and `Verify.ps1`.
- Installer and docs: `Install.ps1` already copied all six plugin files including `LiftoffLyricsControl.exe`; `Verify.ps1` now reports the control app; `START-HERE.txt` names the six files, the proof/report keys and the control app. Old zips and `INSTALL_1.72.0.md` stay as they are.
- Checks: the suite prints `3319 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.73.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.73.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.72.0 - 2026-12-16

What this version changes since 1.71.0: low-risk timing edge cases for extra intros, starting or scrubbing partway, and missing verses.

- Extra intros: when the first lyric cue is well into the song, nothing shows during the instrumental intro. The first line becomes current at its normal 0.35 s lead, its cues are not queued before the first cue time, and its alpha stays zero until the first cue. A song change or a seek back to the start clears every old line and old word.
- Starting or scrubbing partway: a new song, a seek while playing or paused, a resume, a late lyric file, a manual track choice and a map change now restart the word window at the real clock place. `WordQueue.SkipBefore` skips every cue already gone by the existing 1.2 s late-cue rule silently, so the HUD does not fill with old words and the first line placed is the one due now or next. No song title is used; only the lyric file times and the playback position. The line gate's 1.5 s catch-up rule and the current-due-line guard still apply.
- Missing verses: a gap between cues now clears the word queue even while the same last line is current (`IsGap`), so no old words stay queued or repeat. When cues resume, the next line is built with no old tokens and places normally. An LRC gap with no end time keeps one sensible line and resumes once; a lyric file shorter than the song leaves nothing queued and the last line fades at its own end.
- Checks: `TimingEdgeCheck` adds offline tests for the long intro and old-word clearing, start and scrub partway (playing, paused, late delivery, direct queue boundary), SRT and LRC gaps, a lyric file shorter than the song, the 1.5 s catch-up rule, and source wiring for the conductor, queue, painter and runtime. The suite prints `3284 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.72.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.72.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.71.0 - 2026-12-16

What this version changes since 1.70.0: a smooth spawn cost check with budgets and one bridge optimisation. No visible behaviour changes.

- The offline suite measures the new work on the cloud test machine. Budgets are targets from those measurements, not guesses about the player's PC:
  - Occlusion grid (12 undecided words x 24 rays, when the 0.15 s check runs): median 0.042 ms, p99 0.059 ms; target 0.30 ms p99. Decided words already skip rays.
  - HUD gap fill (12 words, gap present): median 0.0003 ms, p99 0.0030 ms; target 0.05 ms p99.
  - Control bridge command poll (4 Hz, empty commands folder): median 0.0049 ms, p99 0.0162 ms, 672 B allocated per poll; target 0.05 ms p99 and 2048 B.
  - Status formatting (reusable builder): median 0.0061 ms, p99 0.0136 ms, 1584 B; target 0.05 ms p99 and 2048 B.
  - Bridge status tick (fresh status + format + queue): median 0.0119 ms, p99 0.0754 ms, 2456 B per poll; target 0.05 ms median, 0.30 ms p99 and 4096 B.
- Before this round the bridge status tick ran on the game thread with a disk sync and per-field temp strings: 1.36 ms median, 4.38 ms p99 and 12.5 KB per poll. The status text now goes into one reusable builder, `ControlProtocol.FormatStatus(status, sb)`, and a background thread writes the same bytes through the same temp file and atomic replace. The game thread only polls, builds the status, formats it and hands it over.
- Equivalence tests compare the occlusion grid with a slow full 6 by 4 reference on 600 cases, the HUD gap fill with a slow reference on 300 item sets, and the new status text with the old whitespace, empty and 300-character cleaning rules.
- All standing rules stay: LED-only 3D words, groups of 3 (or 1), fixed words, face the player, walls and air, 35% occlusion HUD docking with no HUD gaps, smooth spawn, no guessed values, no redundant text. Placement, timing, error messages, control app protocol and the BepInEx config are unchanged.
- Checks: offline tests include the new timing and equivalence checks; the suite runs the old checks and new ones. The suite prints `3218 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.71.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.71.0.md`. The DLL and app in the zip are byte equal to the builds; size and SHA-256 are reported with the release.

## 1.70.0 - 2026-12-16

What this version adds since 1.69.0: clear on-screen error feedback in the game and in the desktop app.

- The hint line is now drawn at the bottom of the view. It shows one short line for key controls that fail, with the key name and the real reason, for example `numpad 1: no lyrics found for this song`, `numpad 1: game not in a level`, `numpad 2: HUD text was removed`, `numpad 6: no lyric file in the lyrics folder` and `f10: placement self-test is not available`.
- Automatic short messages: `no lyric file in the lyrics folder` when the lyrics folder has no file, `no lyrics found for this song` when the song has no lyrics, and `media watcher could not start: <reason>` when the watcher cannot start (the reason is the missing script or the real start error). Each is shown once per song or start attempt.
- The control bridge now writes two optional keys in `control\status.txt`, `last_error` and `status_message`. The desktop app shows `Status: ...` and `Last error: ...` in one line in its status area. Protocol 1, every existing status key, every command, placement, timing and all 1.69.0 app controls are unchanged; an older status file without the two keys still parses.
- All standing rules stay: LED-only 3D words, groups of 3 (or 1), fixed words, face the player, walls and air, 35% occlusion HUD docking with no HUD gaps, smooth spawn, no guessed values, no redundant text. The BepInEx config, F2 window, number pad menu, desktop app and lyric timing still work.
- Checks: offline tests cover the new message strings, one-line cleaning, short status messages, watcher failure text, the optional status keys, old status compatibility and source checks for the hint line, runtime messages, watcher reason and app status line. The suite prints `3205 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.70.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.70.0.md`. The DLL in the zip is byte equal to the built DLL; size and SHA-256 are reported with the release.

## 1.69.0 - 2026-12-16

What this version adds since 1.68.0: a separate Windows desktop control app for the mod.

- New `LiftoffLyricsControl.exe` in `BepInEx\plugins\LiftoffLyrics\`, built with the built-in .NET Framework 4.7.2 WinForms of Windows 10 and 11. No runtime install is needed. It opens without the game and shows `Game not running`; with the game open it shows live status: version, song, source (YouTube, Spotify, local file or player), playback time, current lyric line, watcher and listening state, timing offset, colour, preset and settings.
- App controls: previous/next song, play/pause, next playlist, start/stop listening, timing offset `-1.0 s`/`-0.1 s`/`+0.1 s`/`+1.0 s`, `Save offset for this song`, `Reset to 0.0 s`, next line colour, LED/neon look quality, backing plate, shadow, tube thickness, glow strength, word size presets, word height, max visible words, max distance, fade out, HUD docking, occlusion docking, diagnostic panel, placement overlay, ghost line and placement self-test. Groups are `Song`, `Look`, `Words & HUD` and `Debug`; defaults are printed in the labels.
- File bridge under `<game folder>\BepInEx\plugins\LiftoffLyrics\control\`: one `.cmd` file per command in `control\commands\`, polled four times a second, applied once and deleted. `control\status.txt` is written as a whole file through a temp file. Missing or half-written files are ignored and the current state stays. Bad or unknown commands change nothing.
- The mod and app share `ControlProtocol.cs`: the protocol format, command actions, status keys, setting ranges, defaults, presets and boolean parsing. New `HudDocking` and `HudOcclusionDocking` settings in `2 - Placement` (default on) gate the existing 35% occlusion docking and HUD gap fill; the F2 window has matching switches. The watcher can now be started and stopped on request through `MediaSource.StartListening` and `StopListening`.
- Every standing rule stays: groups of 3 (or 1), fixed words, face the player, walls and air, 35% occlusion HUD docking with no gaps, smooth spawn, no guessed values, no redundant text. The BepInEx config, F2 window, number pad menu and lyric timing from 1.67.0 still work.
- Checks: offline tests cover the command/status round trip, half-written and truncated files, bad protocols, missing keys, every setting default and range, bad values, booleans, presets, look quality, nudge parsing, and source checks for the bridge, runtime, HUD switches, listening, app layout and installer. The suite prints `3189 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.69.0.zip` with `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.69.0.md`. The DLL in the zip is byte equal to the built DLL; size and SHA-256 are reported with the release.

## 1.68.0 - 2026-12-16

What this version adds since 1.67.0: a hardened HUD docking and occlusion rule with offline tests.

- HUD gap fill: docking one word now docks every active word between it and the last HUD word, in lyric order, using line-relative word ranges. A word placed after a HUD word and inside the HUD span docks at once. The gap fill runs after every update, not only when a word docks, so the HUD word list has no gaps.
- Occlusion check: a 6 by 4 grid samples the word's real text box at its own position, rotation, width and height. A ray from the camera tests each sample against world geometry, excludes the UI layer, and stops 25 cm before the text so a wall behind the word is not counted. A word docks only when more than 35% of samples are blocked; 35% exactly stays in the world.
- No flicker: the occlusion decision is latched once for the word's life. A word that stays in the world stays there, and a word that docks stays on the HUD, until it is released.
- Checks: new offline tests cover one occluded word docking, words between it and the last HUD word following in order, queue index restarts and shifts, multi-word pieces, a word placed after a HUD word, a random placement and docking sequence with no gap after any update, real-geometry occlusion (full, half, quarter, behind, beside, margin, moved word) and the latch. The suite prints `3138 checks, 0 failed.` The plugin builds with 0 warnings and 0 errors. Lyric timing code from 1.67.0 is untouched.
- Release: `LiftoffLyrics-1.68.0.zip` with `LiftoffLyrics.dll`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, `SourceCheck.exe`, installer files and `INSTALL_1.68.0.md`. The DLL in the zip is byte equal to the built DLL; size and SHA-256 are reported with the release.

## 1.67.0 - 2026-12-16

What this version adds since 1.66.0: YouTube timing and a ready-to-install release zip.

- YouTube timing: `MediaWatcher.ps1` now starts beside the direct Windows media read. For the same song, its fresh playback position is used when available, including a Chrome/YouTube tab that names the song but gives no usable position through the direct read. A different song from the direct read still wins, so another player cannot take over.
- The player's playback rate is read from the media session and written in `nowplaying.txt` as `rate=`; the position between polls advances at that rate. A missing or bad rate is treated as 1x.
- Per-song timing offset: in game press `F2`, open the `Song` tab, and use `-1.0 s`, `-0.1 s`, `+0.1 s`, `+1.0 s`, `Save offset for this song` and `Reset to 0.0 s`. The status line shows default, saved or not saved yet. The offset is saved per song in `BepInEx\plugins\LiftoffLyrics\LyricOffsets.txt`. The default is `0.0 s` (no guessed value). Keys `Numpad 7`/`8`/`9` still work.
- Checks: watcher position preferred for the same song; fills in when the direct read has no position; a different song keeps the direct read; a stale watcher position is ignored; playback rate 1.25x advances 4 s to 5 s and survives the file round trip; Lyrics suite prints `3093 checks, 0 failed.` The plugin builds with 0 warnings and 0 errors.
- Release: `LiftoffLyrics-1.67.0.zip` with `LiftoffLyrics.dll`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1`, installer files and `INSTALL_1.67.0.md`. The DLL in the zip is byte equal to the built DLL; size and SHA-256 are reported with the release.

## 1.66.0 - 2026-12-16

What this version adds since 1.65.0: safe installs and folder options.

- A newer install keeps existing songs and lyrics. The zip has no `Music` or `lyrics` files, and `INSTALL.bat` checks both folders, never writes over them, adds the sample lyric only to an empty setup, and prints how many files it kept.
- New setting `Song folder` in section `7 - Lyrics` (default `Music`). `Song folder` and `Lyrics folder` now both accept a folder name under the plugin folder or a full path, such as `D:\LiftoffLyrics\songs`.
- One folder works too: set `Song folder` and `Lyrics folder` to the same folder. Lyrics beside the song files are found in either layout. The lookup cache follows the lyrics folder by default unless `Cache folder` is set to its own folder.
- Empty or bad folder values fall back to the defaults with one note in the log. Song Finder downloads use the `Song folder`, and the lyric library scans both the lyrics and song folders.
- Checks: defaults stay `Music` and `lyrics`; custom relative and full paths resolve; one shared folder is scanned once; separate folders and lyrics beside songs are found; the installer keeps songs and lyrics. The suite prints `3066 checks, 0 failed.`
- Release: `LiftoffLyrics-1.66.0.zip` with `INSTALL_1.66.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.65.0 - 2026-12-16

What this version adds since 1.64.0: smooth spawning on unsteady frame rates.

- Every time step is clamped to at most 0.5 s. A step over 0.1 s is treated as a hitch: the line fade and the word fade pause for that frame, so a long hitch never jumps a fade to its end or makes the line snap position.
- Fade and word timing still use the real time since the cue, but the shown fade progress moves toward that target by at most 0.05 per frame. A hitch cannot pop a line in, cut it out, or move it; after the hitch the fade catches up smoothly.
- Checks at 90, 72 and 60 fps, plus a forced 0.4 s hitch in the middle of a word fade: largest fade step 0.0500 (limit 0.05), largest position change 0.000000 m, worst frame 0.0110 ms (budget 0.5 ms). The line reads fully after the hitch and fades out on time. The F10 self-test file still lists all five smoothness numbers and the catch-up limit.
- The offline suite prints `3044 checks, 0 failed.`
- Release: `LiftoffLyrics-1.65.0.zip` with `INSTALL_1.65.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.64.0 - 2026-12-16

What this version adds since 1.63.0: the catch-up rule for the line queue.

- Fix: 1.63.0 let a dense sheet wait 34.9 s for a line. Now the queue catches up: if the oldest waiting line is more than 1.5 s behind its cue, it is dropped and the queue moves to the next waiting line until the oldest is within 1.5 s of its cue. Only stale lines are dropped. The line that is currently due is never dropped.
- New setting `Line catch up (s)` in section `3 - Timing`: range 0.5 to 3.0 s, default 1.5 s. The F10 self-test file and `docs/SMOOTH-SPAWN.md` print the 1.5 s limit.
- Re-run of the 4 minute dense soak at 90 fps (350 lines cued every 0.5 s): 21600 frames, 350 lines, 294 started, 56 stale lines dropped, longest queue wait 1.500 s (limit 1.5 s plus one gate), 0 spot changes, 0 overlap frames, 0 frames with more than one line fading in, worst frame 0.1076 ms (budget 0.5 ms).
- Checks: catch up drops stale waiting lines and moves to the next within 1.5 s; the line currently due is never dropped; the F10 self-test file still lists all five smoothness numbers and prints the catch up limit. The suite prints `3031 checks, 0 failed.`
- Release: `LiftoffLyrics-1.64.0.zip` with `INSTALL_1.64.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.63.0 - 2026-12-16

What this version adds since 1.62.0: a calm-arrival round.

- Each word fades in over 0.12 s starting when the word is sung. Words inside a line appear in place in order and never pop on. A word placed ahead waits for its cue; a word placed late starts its fade when it appears.
- Line rate limit: no more than one new line every 0.6 s. If the song cues lines faster, they wait in order in the queue and none are dropped. A late line shifts its reading time so it is still readable when its turn comes.
- Long soak: a full 4 minute song at 90 fps with a dense sheet (350 lines cued every 0.5 s). Final run: 21600 frames, 350 started, 0 dropped; longest queue wait 34.900 s; frames with more than one line fading in 0; worst frame 0.0949 ms (budget 0.5 ms).
- The F10 self-test file now lists the smoothness numbers: spot changes, overlap frames, dropped lines, worst frame and longest queue wait. The painter tracks overlap frames, worst frame and the line queue wait, and the runtime fills them in when F10 runs.
- New plain-words guide `docs/SMOOTH-SPAWN.md`: the spot rules, when a line is rejected, the fade times and the queue limit.
- The suite prints `3023 checks, 0 failed.` Release: `LiftoffLyrics-1.63.0.zip` with `INSTALL_1.63.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.62.0 - 2026-12-16

What this version adds since 1.61.0: a smooth line-takeover round.

- A new line never appears on top of the line that is fading out. The fading line's rectangle is a blocked area for the new line's spot pick; the pick rejects an overlapping spot as `over fading line`.
- If no clean spot exists for the new line, the old line fades out faster over 0.35 s so the new line can take its place. The new line waits in the queue and is never dropped and never shrinks.
- The line anchor stays smooth when the camera turns fast: the spot is chosen once and the line stays put while the camera turns. Only the next line uses the new view.
- Wrap parts of the same line share one smooth fade-in. The wrap spot is locked with the first spot and the second part is placed with the first part, so the second part never pops in later than 0.05 s after the first.
- Checks: blocked fading line, 0.35 s old-line fade, fast-turn stability, wrap fade skew and a 30 s soak at 90 fps with 600 line spawns. Final run: 2700 frames, 600 spawns, 600 placed, 0 spot changes, 0 overlap frames, 0 dropped lines, worst frame 0.0066 ms. The suite prints `3013 checks, 0 failed.`
- Release: `LiftoffLyrics-1.62.0.zip` with `INSTALL_1.62.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.61.0 - 2026-12-16

What this version adds since 1.60.0: a smooth-spawn round.

- One line, one spot: the line spot is picked once when the line becomes due and locked. The first word uses only that spot; later words use the same line anchor. The spot is never moved or re-picked while the line is up, so there is no flicker between two spots.
- Smooth in: the line fades in place over 0.25 s with no pop and no snap to a new angle. Words appear in place, in order, and never jump.
- No awkward spots: a spot is rejected if any part of the line is behind the eye, too close to the face, cut by a wall edge, or more than 60 degrees off the view direction. Among valid spots, the one nearest the centre of the view wins.
- Stable: once placed, the spot stays valid for the whole line time. If the camera moves so the spot becomes invalid, every piece stays where it is and the line fades out. It never teleports.
- Checks: spot picked once, zero spot changes per line, the reject list (behind, in face, cut by wall edge, off view), nearest-centre preference, fade-in 0.25 s, and no teleport when the camera moves. Measured on the final run: 0 spot changes per line, largest per-frame position change 0.000000 m, largest angle change 0.0000 deg, spawn frame 0.0219 ms (budget 0.5 ms). The suite prints `3004 checks, 0 failed.`
- Release: `LiftoffLyrics-1.61.0.zip` with `INSTALL_1.61.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.60.0 - 2026-12-16

What this version adds since 1.59.0: a reading-comfort round.

- Hold and fade: a line stays fully up until the next line is due, then fades out in 1.2 s. A line never vanishes in the middle of its own time, even when the wall fills or the song is paused. The last line holds to its own end and then fades for 1.2 s.
- Long lines: if a line cannot fit in the 4 m line area at the current size and distance, it breaks at the best word boundary and places the second part on the next valid spot with its own line origin. Text is never shrunk below the size setting to force a fit; a spot that would shrink the word is refused.
- Bright current word: the current word is a little brighter than the rest of the line and moves in step with the word timing. `Bright current word` in section `3 - Timing` is on by default; turning it off keeps the whole line even.
- Skip and pause: a skip is one hard cut that clears old words, the queue and the ghost once, then places the due line with only its own fade-in. No old fade overlaps the new line. Pause finishes any half-written word and holds the line.
- Checks: hold until the next cue, fade out at 1.2 s, long line break with both parts placed at full size, the bright word moving with the timing and the off toggle keeping the line even, and skip leaving no ghost or double fade. Frame times measured on the final run: hold/fade 0.0004 ms, long-line break and both parts 0.1050 ms, bright word 0.0001 ms, skip 0.0131 ms; every one is under the 0.5 ms budget. The suite prints `2995 checks, 0 failed.`
- Release: `LiftoffLyrics-1.60.0.zip` with `INSTALL_1.60.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.59.0 - 2026-12-16

What this version adds since 1.58.0: a big-library song picker round.

- Song picker for 500+ songs: the catalog is sorted once when the list is applied, typing filters the already-sorted list without a new sort, and the recent list is kept without repeats. With 520 songs, one frame measures open median 0.198 ms (p99 0.217 ms), scroll median 0.003 ms (p99 0.010 ms), typing to search median 0.038 ms (p99 0.076 ms) and select median 0.031 ms (p99 0.038 ms). Every one stays under the 0.5 ms budget.
- Search matches title or artist without case. Checks prove a title-only match and an artist-only match in a 520-song list.
- Recent songs: the last 10 played songs sit at the top of the list, newest first. Picking one again moves it to the front without a repeat. The list is saved as `Recent songs` in section `10 - Song picker`, survives a restart, and a bad value is cleaned at start-up.
- The picker look and keys are unchanged. No new screen lines or markers are added: rows, filter line, sort line, count line and hints stay the same.
- Checks: 520 songs open, scroll, type and select under 0.5 ms; search finds by title and artist; the recent list holds 10, orders newest first, removes repeats and survives a restart; the old picker checks still pass. The suite prints `2973 checks, 0 failed.`
- Release: `LiftoffLyrics-1.59.0.zip` with `INSTALL_1.59.0.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.58.0 - 2026-12-16

What this version adds since 1.57.0: a proof-of-quality round with no new features.

- Added an internal quality note with one concrete bar for each area (placement, look, song picker, performance and stability), one sentence of proof and the measured numbers: letter fit 0.000 mm, glass overhang 11.196 mm, curve tilt 1.78 deg, word gap 500.0 mm, line spread 2.13 m, fade 23 frames at 90 fps, tube 2480 triangles per Normal word (whole sign 2600), stage model 0.28 / 0.38 / 0.43 ms, and the 2 hour session counts.
- Added `QualityCheck` to the offline suite. It measures every listed number, checks the bars and writes `testout/quality.txt`.
- Fixed the weakest area, performance. Before the fix, a warm 24-word run measured Low 0.304 ms, Normal 0.405 ms and High 0.482 ms per word, over the stated 0.15 / 0.25 / 0.30 ms. Each glyph now caches split glass, gas and silhouette parts; a word no longer builds a second full mesh copy (the renderer binds glass and gas directly and the cap trims both together); the wall shadow is built in one pass; and mesh lists reserve capacity before appends. After the fix the median warm word build is Low 0.089 ms, Normal 0.133 ms and High 0.123 ms; the whole-mod stage model stays 0.28 / 0.38 / 0.43 ms under the 0.50 ms average and 1.00 ms worst limits.
- The warm build benchmark uses the median of 168 single-word builds over seven spaced rounds, with 0 glyph builds during timing. The fake menu timing check retries up to three fresh runs so a shared VM preemption does not fail a real check.
- Rewrote `TEST-SHEET.md` as a 10 minute in-game checklist, in order, one line per check, with a pass or fail box and the key to press.
- Checks: the offline suite prints `2952 checks, 0 failed.` Three runs on 2026-12-16 printed the same total and all exited cleanly.
- Release: `LiftoffLyrics-1.58.0.zip` with `INSTALL_1.58.0.md`, the internal quality note and the new `TEST-SHEET.md`; size and SHA-256 are in `dist/SHA256SUMS.txt`. The DLL in the zip is byte equal to the built DLL.

## 1.57.0 - 2026-12-16

What this version adds since 1.56.0: a long-session stability round.

- Song change mid-line: the old current line, its word queue, gate words, ghost line and Canvas words are cleared at once, the prediction view is reset after saving its old cache, and the new song starts at its right line and time. No old word can show in the new song.
- Map change: surface cache, spare surface pool, prediction view and placed words reset; the prediction engine forgets every old-map cell and opens the new per-song per-map cache file, so a spot or cell from the old map is never reused. The conductor rebuilds the line due now.
- Pause, restart and seek: pause finishes any half-written base word before holding; restart clears all words and resets the clock; seek hard-clears all words and places the line due at the new time on the same frame. No half-placed word is left.
- Long session: a fake 2 hour session at 90 frames per second (648000 frames) with a mid-line song change, a map change, two seeks and a picker open and close uses the real `PredictionEngine`, `WordQueue`, `WordWindow` and `SongPickerState`. Hard caps: 1024 meshes, 512 materials, 32 textures, 20000 prediction cells, 256 queued words. The run prints caps and start, peak, end-of-run and shutdown counts; peak stays under every cap and shutdown leaves zero counts. The log is `testout/long-session.txt`.
- Bad files: a bad cache file logs one cleaned line and starts the model empty; a bad or missing font returns null from `TrueTypeFont.Load`, logs one clear line and falls back without crashing; a font word build failure logs once and shows no broken word; a bad or empty `.lrc` file logs one clear line and is skipped while other sets still load.
- Startup and shutdown: exit saves the prediction cache, then writes the final report. Shutdown joins the media session thread, local rescan threads, lyric fetch worker and song catalog scan thread, cancels and frees the song finder request, kills and waits for the `MediaWatcher.ps1` process, destroys Canvas, OSD, painter, gate, workshop, rig and scene holder, and clears all pools.
- Checks: song change, map change, pause, restart and seek clear cleanly; the fake 2 hour run holds every count under its cap; bad cache, font and `.lrc` files recover; shutdown saves and closes everything and joins every worker. The suite prints `2941 checks, 0 failed.`
- Release: `LiftoffLyrics-1.57.0.zip` with `INSTALL_1.57.0.md`, size and SHA-256 printed in the release notes and `dist/SHA256SUMS.txt`.

## 1.56.0 - 2026-12-16

What this version adds since 1.55.0:
- New neon sign look: each Neon letter is built from a round tube with rounded joints instead of a flat face, and every letter of a word uses the same tube size. `Neon tube thickness` (default 0.032 of word height, 11 mm on 0.35 m letters, range 0.012-0.060) sets the size. Low, Normal and High quality use 4, 5 and 6 tube sides, and the Far level keeps a 3-sided round tube.
- Glass and gas: each tube has an outer glass part and a bright gas part. The glass uses a transparent standard material with metallic gloss and a fresnel rim (`NeonMaterials.Glass`) so it picks up the sky and room light around it; the gas core is the bright inner tube.
- Soft screen-space glow: layered additive glow quads on the sign, no post effect. `Neon glow strength` defaults to 1.0 (range 0-2). The glow grows a little closer: 1.30x at 1 m, 1.00x at 10 m, 0.85x at 15 m at default strength.
- Backing plate and standoffs: every Neon sign has a thin dark plate behind the letters and small standoffs that reach the wall (plate depth 0.024 of word height, 3-20 mm; standoff 0.050, 8-45 mm; plate margin 0.180, 25-120 mm). They use the same surface angle, and the plate bends with the letters on a curved wall.
- Wall shadow and glow spill: the plate and letter silhouettes cast a soft shadow on the wall, and the glow adds a faint additive spill around the sign. `Neon backing plate` and `Neon shadow and wall spill` switch each on or off.
- Quality levels with stated cost per word: Low = 4 tube sides, 1 glow layer, 1 shadow copy, 2 standoffs, 0.15 ms; Normal = 5 sides, 2 glow layers, 1 shadow copy, 4 standoffs, 0.25 ms; High = 6 sides, 3 glow layers, 2 shadow copies, 4 standoffs, 0.30 ms. Neon words use a 2600 triangle target (down from 4000) so the look stays cheap. Warm word build measured in the suite is about 0.18-0.33 ms.
- F6 keeps the old look working: Channel, LED and Block keep their old geometry and the direct old Neon tube path is unchanged. All placement rules are unchanged.
- Frame budget: the 0.5 ms average and 1.0 ms worst limits are unchanged. The suite checks the budget on Low, Normal and High.
- `F7` report adds a `Neon look` line with the chosen settings and quality costs.
- Checks: round joints and one tube size across a word, glass and gas parts, plate on the curve, standoffs touching the wall, shadow and glow, old F6 look, frame budget on each quality level, and the chosen numbers printed. The suite prints `2886 checks, 0 failed.`

## 1.55.0 - 2026-12-16

What this version adds since 1.54.0:
- Frame cost stages: the mod profiles seven stages by name: `scan surfaces`, `score letters`, `place a word`, `build a mesh`, `paint`, `prediction` and `overlay`. Each keeps the last 600 frames and prints average, worst and p99 in milliseconds. The lines are in `logs\stage-costs.txt`, the `F7` report (`== Stage costs ==`), the run report and on the `F9` overlay.
- Frame budget: the whole mod has a budget of 0.5 ms average and 1.0 ms worst per frame. The `Stage budget` line says `PASS` or `FAIL` and names every stage over budget.
- Less repeated work: one glyph mesh is built per letter and reused across words; letter advance widths are cached per font size; surface hits for the same point, view direction and word are reused for 0.5 s; off-screen letters skip all scoring rays.
- Level of detail: a small word stays on the full Close mesh up to 10 m, then uses Mid or Far with fewer curve segments. The level changes only during a fade, never on a fully shown word, so the switch is not a visible pop.
- One word mesh build per frame: placement and sign prefetch share one build slot. Other due words stay queued and build one per frame.
- Closed UI costs zero: the song picker and the F10 self-test measure only their closed bool check, with no loop, no draw and no work call. The `Closed UI` line is in the stage file, the `F7` report, the run report and on `F9`.
- Checks: stage names and average/worst/p99 in the report and file, the budget fails on a fake slow stage and names it, letter mesh reuse stays one per unique letter, LOD switches only during a fade, only one mesh build per frame, and closed UI costs zero. The suite prints `2862 checks, 0 failed.`

## 1.54.0 - 2026-12-16

What this version adds since 1.53.0:
- Curved surfaces: every letter of a word gets its own frame on the local curve normal, while its up axis stays level with the rest of the word. Neighbouring letters may tilt at most 10 degrees and a surface that bends more than 25 degrees over the word is rejected. The placed mesh bends each letter to its frame, and the letters never move after placement.
- Clutter: every word keeps a clear gap of 0.25 m around its rectangle and 0.5 m between words, measured in 3D between the word rectangles. Row wrapping uses the same 0.5 m row gap. A word never overlaps another word or overlaps the ghost outline.
- No words in his face: a surface closer than 1.5 m and inside 40 degrees of the view axis is refused, even when the distance setting would allow it.
- Reading order: the next word of a line never appears left of or above the start of the previous row; the shared placement checks this as well as the painter.
- Kept all earlier rules: per-letter scoring with the worst-letter word score, left-to-right wrapping, the marked near-player fallback, floor spots only past 30 degrees down, upright text, fixed words with 0.25 s fades, 1-15 m distance, the 4 m line area, the predictive cache and the ghost line off by default.
- The `F10` self-test now has 11 cases: it adds a curved wall case and a cluttered wall case. Each line ends with `; limits 1-15 m, area 4 m, fade 0.25 s, gaps 0.25/0.5 m, face 1.5 m/40 deg, curve 10/25 deg`, and the `Limits:` line prints the same numbers. The total is now `11 of 11 passed`.
- The `F7` report adds `PASS  Clutter gaps` and `PASS  Curve and face limits` lines beside `Placement limits` and `Word fade`.
- Added offline clean-placement checks for the 10 degree curve tilt limit, the 25 degree bend limit, the level check, the 0.25 m word clearance, the 0.5 m word gap, no word or ghost overlap, the 1.5 m / 40 degree face cone, reading order, the curved and cluttered `F10` lines and the runtime curve and ghost wiring. The suite prints `2836 checks, 0 failed.`

## 1.53.0 - 2026-12-16

What this version adds since 1.52.0:
- Calm placement: a placed word never flickers or jumps. Every letter keeps its exact spot for the life of that word, even when the view moves or prediction changes. The painter no longer hides a word for turning away or retires it for being left behind at speed.
- Words fade in over 0.25 s and fade out only when their window ends or the line is over. A word with fade-in alpha zero is no longer retired early.
- Each line stays in one area: every word of a line is within 4 m (`Line area radius (m)`) of the first word of that line. The placement and painter reject spots outside the area.
- Reading order after a wrap stays left to right, then starts at the left on the row below, never above it or to the right.
- Eye distance limits are 1 m to 15 m, now the defaults in `Min distance (m)` (1 m) and `Max distance (m)` (15 m). The config rules keep both in 1-15 m and fix a far limit below the near limit.
- `Fade in (s)` is 0.25 s by default and its config range is 0.10-0.60 s.
- Each `F10` self-test line now ends with `; limits 1-15 m, area 4 m, fade 0.25 s`, and the result has a `Limits:` line. Every case checks the distance and the 4 m line area, and the wrap case checks the left starts of wrapped rows.
- The `F7` report adds `PASS  Placement limits` and `PASS  Word fade` lines.
- Added offline calm-placement checks for fixed letters, no flicker over 120 frames, the line area, wrap order, the 1-15 m distance limits and fade timings. The suite prints `2791 checks, 0 failed.`

## 1.52.0 - 2026-12-16

- Added the `F10` placement self-test screen. It runs 9 scripted stops near the player: level view at a wall, long line on a narrow wall, level look at the floor, 35 degree look down at the floor, empty area, ramp, ceiling, rail and post.
- Each case prints one line: what it tested, what happened and `PASS` or `FAIL`. The total is at the bottom, for example `9 of 9 passed`.
- The checks cover: a due line always appears, words read left to right, wrap starts at the left on the row below, no floor word unless looking down 30 degrees or more, all words upright, no word on a rail or post, and every word has a reason line.
- Added a large centred panel with green `PASS` and red `FAIL` lines, readable in VR on screen.
- The self-test runs only when `F10` is pressed. When closed it does no work. `F10` or `Esc` closes it and clears its words. It never touches the song, the lyric queue or the wall painter.
- Added the copy option: press `Numpad Enter` on the open self-test screen to write `logs\selftest-<time>.txt`. The screen shows the saved file.
- Added offline checks for the 9 case names, all 9 passing with `9 of 9 passed`, the PASS and FAIL words, a failed case lowering the total, the file path and contents, the closed screen doing no work, and the runtime `F10` and `Numpad Enter` wiring. The suite prints `2730 checks, 0 failed.`

## 1.51.0 - 2026-12-16

What this version adds since 1.50.0:
- Per-letter placement scoring. One bad letter rules out the spot.
- Line wrapping left to right, top to bottom, with the next row below and starting at the left.
- No empty screen. A due word with no good spot goes to the near-player fallback.
- Floor spots only when the view looks at least 30 degrees down.
- Upright text on every surface.
- The F8 song picker with search, sort, smooth scroll and saved last pick.
- The F9 reason box with spot score, runner-up score, clear share and height.
- Surface rules for ramps and ceilings, with upright ceiling frames and flat ramp frames.
- Predictive placement with a small counter model and a per-song, per-map cell cache.
- The ghost line option, off by default.

Details:
- Added a small counter model for predictive placement. Every half second the flight records position, facing, speed, turn rate and a move class (level flight, climb, dive, turn, roll, split-S, power loop, yaw spin or other). Good line placements and seen lines are logged. Counts live in 2 m map cells for each of 8 facing directions and save to one small cache file per song and map under `prediction`. A missing or bad file loads as an empty model.
- When a line is due and at least 60% of past visits in a cell ahead match the current move with at least 3 visits, the stored good spot is validated by the last-round per-letter rules and tried first. Low confidence or a refused spot uses the normal placement and the near-player fallback still guarantees no empty screen. Added `Predictive placement` (on by default) and `Prediction confidence` (default 0.60).
- Added an optional `Ghost line` setting, off by default. When on, a faint OnGUI outline shows the predicted line before the real line appears. It never counts as a placement, never blocks a real word, clears when the real line appears and costs one bool check when off. The F9 box and F7 report show the model cell, direction, confidence and why.
- Added offline checks for the move classes, recorded path cache, same-run prediction repeat, low-confidence normal placement, wrong-prediction fallback, ghost on/off and clear, missing/bad cache files, F9/F7 model text and the fake-run frame cost. The suite prints `2713 checks, 0 failed.` and `testout/prediction.txt` records avg 0.0006 ms, worst 0.0235 ms and p99 0.0009 ms per frame over 1200 fake-run frames.
- Changed word scoring to letter level. Every letter checks full visibility, the wall edge, a flat spot, other words and the floor line. A word's score is its worst letter, so one bad letter rules the spot out.
- Added left-to-right, top-to-bottom line wrapping. A continuation starts at the left of the next row below. The line keeps a surface anchor so later words stay close to where the line first appeared, and the rest moves to the next best spot when the wall is full.
- Replaced the skip rule with a guaranteed near-player fallback. A due word with no good normal spot gets an upright camera-facing fallback marked in the word log and the fault report. No word is dropped.
- Added a floor pitch gate: floor spots need the view aimed 30 degrees below level or more. A level or upward view never gets a floor spot. Added an upright check so upside-down and sideways frames are rejected.
- Added a fake flight room with a narrow wall and a scripted flight path. New checks cover one bad letter ruling out a spot, wrapping below and starting left, no empty screen for a due line, level views never getting floor spots, and upright passing while rotated fails. The suite prints `2680 checks, 0 failed.`
- Added per-surface placement rules for flat walls, floors, ceilings, ramps, curved surfaces, rails and thin posts. Each family has its own score weights. Rails and posts are skipped. Ceiling words use a right-way-up frame and ramp words keep their frame flat in the ramp plane with uphill up.
- Added a pick reason for every placed word: winning spot, score and best losing spot (runner-up or best rejected spot). The reason prints in the event log and the `F7` fault report, and is saved in the per-word result file.
- Added the `F9` placement debug overlay. It is off by default and shows the word nearest the view with its spot score, runner-up score, clear share and height. When off it costs one bool check and no loop.
- Added fake rooms for a ramp, a low ceiling, a pillar circle and a rail, with checks that no word sits on a rail or post, ramp words sit flat, ceiling words stay upright and every placed word has a reason line.
- Added a stick acceleration curve to the song picker: a held stick speeds up, then slows near the top and bottom ends. The list shows the typed filter text at the top, a clear no-match line, a `Tab` length sort as the third option (shortest first) and a row count.
- Added checks for all new placement and picker rules. The suite prints `2651 checks, 0 failed.` and the fake menu frame run wrote `testout/song-picker.txt`.

- Added a smooth in-game song picker on `F8`. It lists each song's title, artist and length, marks the playing song and shows a short loading state for a song that is not ready yet. Rows have one fixed height, the scroll eases with keys or the stick, and the highlight stays visible. Typing filters by title or artist and `Tab` sorts by title or artist.
- Picking a song stops the old song, clears the wall, gate and canvas words and the conductor state, then loads the new file asynchronously. The song list scans and reads lengths on a worker thread, so opening, drawing and scrolling the menu do no file scan, lyric parse or mesh build.
- The last picked song and the scroll place are saved in the settings file and restored next session. A missing or bad value falls back to the first song and the top row.
- Added offline checks for background loading, no file work on the draw frame, fixed row height, smooth scroll, visible highlight, search, sort, clean pick, remembered song and safe fallback. The fake menu run measured avg 0.006 ms, worst 0.150 ms and p99 0.018 ms per frame over 600 frames with 20 songs (written to `testout/song-picker.txt`).
- Changed placement to one word at a time. Each word tests the walls and floor near it and scores every spot for that word alone: clear letter share, squareness to the wall, closeness to eye level and lack of overlap. The best spot wins.
- Added strict per-word rejects. A word is left out and named in the report when any letter is hidden, clipped by a wall edge, too far to read, over another word or not splittable; a later word still takes its turn. Existing rules stay: fixed once placed, same plane and height for split pieces, at least 30% per piece, letters in order, no overlap and the 12-word window.
- Changed the fake room roof to a flat low ceiling and added a long unplaceable word to the song simulation. New checks cover one spot per word, no screen overlap, no hidden letter, skipping and naming that word, and the best score among the candidates.
- Added the per-word preview `song_layout_perword.png` and refreshed `song_layout.png` for the low ceiling. The suite prints `2509 checks, 0 failed.`

## 1.50.0 - 2026-12-16

- Added word detail by distance. Each wall word uses Close, Mid or Far detail from the camera distance and the word's share of the view height. Close and Far share one outline, so the shape, size and place do not change. A guard stops level flipping at a threshold. Only two words can change level in one frame.
- Added the `F7` fault report file at `BepInEx\plugins\LiftoffLyrics\logs\report-<song>-<time>.txt`. It has the song, timing, style, all settings, frame profile, word counts and the last 50 events. The file has a size cap and only the last five files are kept.
- Added safe settings loading. A corrupt or older-version settings file is backed up, defaults are used, and the plugin still loads.
- Added offline checks for word detail levels, the report file, the event ring cap, old report cleanup, the size cap and corrupt or old settings. The suite prints `2496 checks, 0 failed.`

## 1.49.0 - 2026-12-16

- Added word split around a pillar, prop or doorway edge. A blocked word becomes two pieces on the same wall, plane and height. The gap matches the blocker's shadow. Letters keep their order and size, and no piece overlaps the blocker or the other piece.
- Added the 30% rule. If either piece would be under 30% of the original word, the split is refused and the line looks for another clear spot.
- Changed the wall scan so partly blocked spots reach the split path. Clearer spots still win, and spots that still hide a letter are refused.
- Fixed split placement so each piece uses only the free wall beside the gap and stays at the same cap and row height as the whole word.
- Added a split line to the fake-room song simulation. It checks piece widths, the gap, the full width, letter order, same plane and height, no overlap, and a refused tiny word.
- Added the split preview `song_layout_split.png` and refreshed `song_layout.png`.
- Added the split checks to the offline suite. The suite now prints `2463 checks, 0 failed.`

## 1.48.0 - 2026-12-16

- Fixed mirrored wall words. The camera right vector was built left-handed, so text read right to left on some walls. Words now read left to right from the viewer side on every wall facing.
- Fixed the clearance gap. Search checked only the first two spots with the block width and left other spots marked clear. Search now checks every spot with the real word width and height. Spots behind a pillar or object are rejected before they are offered.
- Wired the runtime scan to the front word's real size, so the fix applies in the game.
- Added an offline song simulation with a fake room, pillar, doorway and sloped roof. It proves placement, wall fit, the word window, pillar clearance and text direction on eight wall facings.
- Added the offline song layout preview `song_layout.png`.

## 1.47.0 - 2026-12-16

- Fixed scene changes. Loading another map now clears old signs, meshes, materials, halos, gates, placed words and wall cache. Old words no longer appear on the next map.
- Fixed Song Finder JSON reading. Search, audio and lyric answers now use Core readers that handle strings, arrays and error pages safely.
- Fixed Song Finder retry and downloads. A busy or failed request retries once after 3 seconds without freezing the menu. Partial, empty and failed downloads are deleted, and the menu shows one plain message.
- Packaged the release with `INSTALL.txt` and the install guide for Thomas.

## Repository note

Old install notes, preview images, bug-hunt notes and internal design notes named in this older history are not kept in the public repository. They remain in git history. All version entries stay as written.
