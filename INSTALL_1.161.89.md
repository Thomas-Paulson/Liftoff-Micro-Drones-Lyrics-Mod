# Liftoff Lyrics 1.161.89 - install and quick try

Old install notes and internal notes named in the older history below are not kept in the public repository. They remain in git history.

## What changed in 1.161.89
- Demo proof help text round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check, text only. The config help for the `Run the 12 second demo proof` key said `liftofflyrics-proof.txt` is written with six PASS or FAIL lines, but the proof file has nine check lines plus one plain final line. The help text now says nine PASS or FAIL check lines and one plain final PASS or FAIL line; no code behaviour changes. New `RoundFortySevenHelpProofLinesCheck` adds 3 checks; the help-text check failed before the fix and all three pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Heavy map scan cost round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. The word scan ran the 12 curve probes for a wall sample that was a repeat of one already kept, then dropped it. `VectorHit` now drops a repeat inside the least repeat spacing before the curve probes run. On a hall of wall panels one word scan casts 633 fewer curve probes (1197 to 564) and 29 percent fewer rays (2172 to 1539), with the exact same chosen spot. New `RoundFortySixScanCostCheck` adds 4 checks; the two ray-count checks failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Queued song change lyric state round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. When a song ended while a next song was queued, the conductor's `StartSong` called the runtime's `FindLyrics` and lookup request for the new song inside `Poll`, and the runtime's `SongChanged` branch then cleared the new song's lyric choices, choice position, fit, origin and lookup note after the fact, so the next-file key stepped to a song file instead of the next lyric set and the fit read blank. The branch now keeps the new song's lyric state, and the safe-mode reset and track choice keep its lookup note. New `RoundFortyFiveSongChangeLyricStateCheck` adds 4 checks; the three source checks failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Surface scan setting text round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. The `Rays per second` config help said `Keep it between 1 and 4000`, but the loader raised any saved value under 100 to 600, so a player who lowered the scan cost on a heavy map got 600 back. The help text, the config rule and SETTINGS.md now name the real minimum of 100 and the raise to 600; the loader is unchanged. New `RoundFortyFourScanRateCheck` adds 4 checks; the three text and rule checks failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Song end prediction round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. When a song ended and no next track was queued, the conductor cleared the title and artist, but `PredictionRuntime.Update` did not stop on that empty song like `SpotMemory` and `SongLookMemory` do. It switched the model to the `unknown song` cache, logged a new `Prediction: map ...` line at song end, sampled the flight during the gap and saved the gap's cells into a real `unknown-song-<map>-<hash>.pred` file. `PredictionRuntime.Update` now clears the ghost and returns on an empty song, before the cache switch, sample, save or log line; the finished song's cache stays in memory until the next song change saves and forgets it. New `RoundFortyThreeEndPredictionCheck` adds 4 checks; the prediction-guard check failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Map reload lyric choices round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. A scene reset while a song played cleared the song's built lyric choices, choice position and fit state while the conductor kept the track. The next-file key then moved to the next song file instead of the next lyric set. The scene reset now keeps the playing song's lyric choices, choice position and fit state. New `RoundFortyTwoMapReloadLyricsCheck` adds 4 checks; the choice-state check failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Emphasis file lock round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. When the `.emph.json` changed while another program held it or it could not be read, the auto refresh loaded the track again with rule-based emphasis and logged only `emphasis file changed ... the emphasis is loaded again`, so the saved emphasis was silently lost and the log never said the file could not be read. The auto refresh now keeps the old words and the old emphasis when only the emphasis file changed and its read is busy or unreadable, and writes one plain line that names the `.emph.json`, says it is busy or locked (or could not be read) and that the old emphasis stays; a later save loads the saved emphasis once. New `RoundFortyOneEmphasisLockCheck` adds 3 checks; the lock and recovery checks failed before the fix and all three pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. No zip was built in this round; packaging waits for Windows.
- Companion app colour button round on 2027-01-01 (patch version 1.161.89): fixed one fault proved by a check. The colour picker button in the app's Look tab updated only its swatch colour, not its text, so after choosing a new emphasis or most-recent colour the label still showed the old hex while the words used the new colour; the click handler now calls `SetColourButton` to write the label and the swatch together. New `RoundFortyColourPickerCheck` adds 3 checks; the click-handler check failed before the fix and all three pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Late word timing round on 2026-12-31 (patch version 1.161.89): fixed one fault proved by a check. A later phrase of a long line placed after the line's fade had started was shifted by the time since the line start, so it stayed on the wall through the whole next line; `LineLife.ShiftForLatePlacement` now counts the missed time from the piece's own first cue. New `RoundThirtyNineLateShiftCheck` adds 3 checks; all three failed before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- System clock step round on 2026-12-29 (patch version 1.161.89): fixed one fault proved by a check. `LyricConductor.Poll` aged player reports and freshness on the Windows wall clock, so when Windows time sync stepped the clock by seconds while a song played, an old cached report looked old or ahead by the step: a forward step put the words ahead by the step, skipped words and could seek past cues, and a backward step made a report look behind, seek back and replay words; a song change or pause right at a forward step was read as stale, so the new song started at 0:00 and the pause was ignored. `LyricConductor` now keeps a steady copy of the wall clock from the game clock, ages each report stamp on that steady clock, and uses it for `IsFresh`, `PositionAt` and the report and hold timers, so a forward or backward step leaves the words as they were. New five-check `RoundSixtyTwoSystemClockCheck` proves a forward step shows all words once in order with no burst, a backward step shows all words once with no replay or line back-step, both step runs match the no-step word order and clock, a song change at a forward step starts at the right place with the right first word, and a pause at a forward step stops and resumes cleanly; all five checks failed before the fix and all five pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6533 checks, 6 failed.` (the same six known baseline failures).
- Two writer round on 2026-12-29 (patch version 1.161.89): fixed one fault proved by a check. `SongLookStore.Save` wrote the caller's whole in-memory snapshot, so when two copies loaded the same `SongLooks.txt` and saved close together, the second save removed the first writer's song rows. `SongLookStore.Save` now reads the current file and puts the caller's songs over it before the atomic write, so other writers' rows stay and the last write wins for the same song key; the background writer merges on its worker. New four-check `RoundSixtyOneTwoWriterCheck` proves two close SongLooks writers keep both songs and last write wins for one key, a killed save leaves the old whole file and a reader during saves never throws or sees half a file, a half-written file from an older crash loads its complete rows with no exception, and the settings atomic save has the same whole-file and read-during-save behavior; the two-writer check failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6528 checks, 6 failed.` (the same six known baseline failures).
- Song key round on 2026-12-29 (patch version 1.161.89): fixed one fault proved by a check. `SongLookStore` cut every text field, including the song key, at 120 characters. A 200-character title therefore saved a cut key in `SongLooks.txt` that no longer matched the song, and two long titles with the same first 120 characters shared one key and one saved look. `SongLookStore` now keeps the whole song key when it builds, reads and writes `SongLooks.txt`, while the shown preset field keeps its 120-character limit. New four-check `RoundSixtySongKeyCheck` proves awkward characters and leading or trailing spaces round-trip in `Songs.txt`, `LyricOffsets.txt` and `SongLooks.txt` with no new file or folder, accents and CJK text stay intact and a spaces-only or punctuation-only title is not an empty key that matches every song, a separator character inside the title still parses to the right song, and a 200-character title saves and matches again while two long titles with the same first 120 characters keep separate keys; the long-title look check failed before the fix and all four pass after it. The case and trailing-space checks stay with the existing case-insensitive song key that the suite requires. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6524 checks, 6 failed.` (the same six known baseline failures).
- Control app and plugin round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. `ControlBridge` dropped a command file after it ran and guarded that path, but when the desktop app wrote the same command twice in a row as two files (a fast double click or a repeated send), both files ran: `play_pause` toggled back, and a `set` or step command applied twice. `ControlBridge` now treats an identical command (same action, key, value and app version) from the same app instance within 0.5 s as one press and deletes the copy. All actions are guarded against this short repeat; different commands, and the same command after 0.5 s, are not suppressed and still run. New eight-check `RoundFiftyNineControlCheck` proves an app restart while a song plays (same song and word line, no command, no duplicate line), `play_pause` and `set` sent twice act once, different commands and a later repeat run, missing or empty fields are rejected and keep the last good switch value, a song change while the app is closed shows on reopen, two app copies (the first wins and the second is refused), and F6 during a half-written style command (the partial file is ignored and both finish with the same state); the two repeat checks failed before the fix and all eight pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6520 checks, 6 failed.` (the same six known baseline failures).
- Long song round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. For a 10 minute file with 5,000 short cues, the last cue had no next line, so `CueTiming.FillSpans` did not cap its cue span by its own end. The last line's trailing words were scheduled after the song end, the last line faded from 601.84 s instead of 600 s, and the conductor ended the song at 601.85 s. `CueTiming.FillSpans` now caps the last line's cue span by its own end too, so every word lands before the end and the song ends at 10:00. New eight-check `RoundFiftyEightLongCheck` proves the 5,000-cue SRT file loads once with 15,000 words, all 15,000 words show once in order within one frame with bounded word slots and flat memory, the word at 9:58 shows at 9:58, a backward seek from 9:00 to 0:30 picks the 0:30 line at once, the song ends at 10:00 with the last word cleared and the next song starts clean, re-picking the same long file leaves no second copy and shows no word twice, and the cue lookup is fast at the start and at 9:59 (about 0.1 us at the start and 0.03 us at 9:59 in this run); the full word and end checks failed before the fix and all eight pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6512 checks, 6 failed.` (the same six known baseline failures).
- Dense lyric file round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. For an SRT or VTT cue with an explicit end before a gap, the cue span and the line fade used the start of the next cue instead of the cue's own end. A dense cue with five words in one second therefore scheduled its last word after the cue ended: the gap cleared the word queue and dropped it, and the old line stayed on the surface through the whole five-second gap. `CueTiming.FillSpans` now bounds an explicit cue end before the next line, and `LineLife.ForLine` fades a line from its own end; an LRC line still ends at the next line start, and the last line still holds its cue span. New seven-check `RoundFiftySevenDenseCheck` proves 5 words/s for 30 s (all 152 words in turn, no duplicate or drop, bounded slots), the fixed ghost echo copies, two words in 0.1 s and equal-time words in file order, 20 words in one second in file order with the last kept, the dense stretch then 5 s gap (all 27 words shown, nothing in the gap, old line faded before the next line), the twelve-word slot limit (oldest freed first, newest shown) and a 2 s pause with no catch-up burst or doubled word; one check failed before the fix and all seven pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6504 checks, 6 failed.` (the same six known baseline failures).
- Large song list round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. The song picker saves its scroll row, but when the list opens with many songs the last picked song is the first of the recent rows at the top, so the saved scroll row was far off the selected row. `SongPickerState.Restore`, `SetCatalog` and `SetRecents` called `EnsureVisible`, which pulled the list back to row 0, so the saved place was lost on every open. The list now keeps the saved scroll row and still keeps the chosen song selected; only a list left at the top pulls the scroll to the selected row, and a refresh follows the list only when the selected row moves. New 12-check `RoundFiftyFourSongListCheck` proves a 320-song list (open, close and reopen, cold start with recent songs, a nonsense saved row still falling back to the top, open cost under 50 ms), the same title twice (same lyric key, right selected entry and recent path), a song added and one removed while playing (selected song, scroll row and playing mark kept), the playing song removed (mark kept, the rescan keeps the loaded clip and the current words keep running, and a catalog refresh never clears the current lyric file) and an empty player (empty list, no crash, list fills again); three checks failed before the fix and all pass after it. The other cases of this area were read and are clean: the catalog scan runs on a worker thread and a duplicate title maps to the same lyric key by full path. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Checked offline only; the game was not viewed. Full offline suite prints `6497 checks, 6 failed.` (the same six known baseline failures).
- Placed text long word and odd character round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. Text that cannot be placed whole had no clear mark. A word over the 64-character cap was cut to its first 64 letters silently, and a word in right-to-left script (Hebrew or Arabic) had no drawable glyph in the shipped font, so it showed as nothing. `LyricTrack.Finish` now cuts a word at its first right-to-left letter and appends the clear mark `...`, and a word over the cap keeps its first 61 letters and the same mark, so neither is silently cut or drawn back to front. New eight-check `RoundFiftyTwoPlacedTextCheck` proves a 200-character word on a narrow wall (marked, shrunk to fit the fallback, never stretched past the wall or view, rest of line and next line shown on time), a line of 40 short words (all in order, cues of at most three words, placed and shown on time), emoji, non-Latin, and mixed right-to-left and left-to-right words (marked and drawable, laid out left to right, inside the view and triangle budget), a single-character word and a spaces-only gap, and a word too long for any surface (shrunk to fit the near-player panel, no frame spike); two checks failed before the fix and all eight pass after it. The other cases of this area were read and are clean: the long word builds inside the triangle budget, the fallback fit already shrinks a word to the near-player panel view share, and single-character words and spaces-only gaps already place. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Cue edge round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. `LyricTrack.IsGap` looked only at the first line of an equal-time cue group. The first line of a group gets a short 0.3 s own window, while the next line at the same time keeps its full cue span. So a group of two lines at one time (a bilingual pair or a repeated timestamp) was called a gap 0.3 s after the start, the conductor cleared the word queue, and the rest of the second line's words were dropped. `IsGap` now uses the end of the whole equal-time group. New eight-check `RoundFiftyOneCueEdgesCheck` proves equal-time cues (both lines, file order, every word shown), two cues 0.02 s apart, 100 cues at one time (file order, same pick every run, bounded queue, no frame stall), a cue at 0.00 s, a cue at exactly the song length and one 1 s past the end, a file with cues in backwards order, and the same word chosen every run with no flicker; one check failed before the fix and all eight pass after it. The other cases of this area were read and are clean: equal-time lines keep the file order, near-time cues keep their order, backwards cues sort into song order, a cue at 0.00 s shows, a cue at the song length is kept, and a cue past the end is skipped. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Rolled view round on 2026-12-27 (patch version 1.161.89): fixed one fault proved by a check. `VrRules.SmoothDirection` blends the smoothed scan gaze toward the camera with a straight weighted sum. For two exactly opposite directions (the up vector after a full roll, from upside down back to upright, or a 180 degree turn) that sum stays on the old axis for a normal frame step (1/60 s gives a 0.188 weight, below the 0.5 flip point), so the smoothed up vector never turned: it stayed at exactly 180 degrees for good and the scan gaze up did not return to normal after the roll ended. `SmoothDirection` now turns an opposite step by the step fraction about a fixed cross axis, so the up vector moves on the first frame and settles to upright in under 3 s. New five-check `RoundFiftyRolledViewCheck` proves a full roll (words upright, not mirrored), a roll of exactly 90 degrees (same screen box for the word, no sliver, no jump), a steep dive and a straight-up view (orthonormal view frame, upright floor frame), the docked HUD point through a roll, and the up vector after a roll ends; one check failed before the fix and all five pass after it. The other cases of this area were read and are clean: the wall frame and the face-the-player billboard follow the roll, the docked HUD is parented to the camera, and the on-screen line stays in the camera frame. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Lyric file pick round on 2026-12-26 (patch version 1.161.89): fixed one fault proved by a check. `LyricLibrary.FindSong` picked among matching lyric files by name score and then file name and path only, and never looked at the file content. An empty or metadata-only lyric file with a better name (`Artist - Song.lrc`, or `Song.lrc` with no cues) beat a good `Song.txt`, so the song had no words even though a good file was there; and a short cut copy (`Song (1).lrc`, or a `Song.lrc` in a folder that sorts first) beat the full file with the same name score. `FindSong` now counts the cues of the matched files when more than one matches: a file with no cues loses to a file with cues, an equal name score prefers the file with more cues, and equal cues keep the old file name and path order. The cues still come from the one picked file. New seven-check `RoundFortyNineLyricPickCheck` proves the case-only name, the extension-case name, a short cut copy, `Song.lrc` with `Song.txt`, two folders each with `Song.lrc` in both folder orders, an empty `Artist - Song.lrc` and a `Song.lrc` with no cues; four checks failed before the fix and all seven pass after it. The other cases of this area were read and are clean: `.lrc` beats `.srt`, `.vtt` and `.txt` by the fixed extension order, the pick is deterministic across rebuilds and folder orders, and the reported file name matches the path loaded. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Display and lyric encoding round on 2026-12-26 (patch version 1.161.89): fixed one fault proved by a check. When strict UTF-8 failed, the lyric reader fell back to Latin-1 for the whole file. Latin-1 leaves bytes 0x80 to 0x9F as control characters, so a plain ANSI (Windows-1252) lyric file with a curly quote or an en dash showed control characters instead of the words; and a UTF-8 file with one broken byte on a line was read as single-byte text from end to end, so the good lines came out double-encoded ("cafÃ©"). The fallback now reads each line as strict UTF-8 when that line is valid, and as Windows-1252 when it is not. New five-check `RoundFortyEightLyricEncodingCheck` proves UTF-8 without a BOM, UTF-16 little and big endian with a BOM, ANSI Windows-1252 accents and curly punctuation, a broken byte on one line that keeps its timing and the good UTF-8 lines, and the encoding guess; three checks failed before the fix and all five pass after it. The other cases of this area were read and are clean: UTF-8 with a BOM, non-Latin words and emoji load with the same cues and times. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Display change round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. The desktop F2 control app fitted its window to the screen working area only in `OnLoad` and `Shown` and had no hook for a display change. When the Windows display scale changed (for example 100 to 150%), the resolution changed or a monitor was switched off, the window kept its old size and place and could be left partly off the screen it was on. `MainForm` now listens for display and preference changes and re-fits its window inside the working area of the screen it is on (`Screen.FromControl`, not the primary screen) through the new shared `ControlWindowLayout.FitInArea` helper. New five-check `RoundFortySevenDisplayChangeCheck` proves it; the source check failed before the fix and all five pass after it. The other cases of this area were read and are clean: the in-game F2 window stays on the game's display and re-fits on a new screen size, and the on-screen words, panels and OSD line follow the screen size and camera aspect each frame, including while paused. No new switches, no new UI text, no look or layout change beyond fitting the window to the current display, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Control app across a game restart round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. `ControlStatusReader.Read` rejected a status time older than 2.5 s but accepted a status time up to 60 s ahead of the app clock. The game and the app share one PC clock, so a `control\status.txt` stamped in the future (for example 30 s ahead) was applied as a live status: the app showed the old song and state as if the game were still writing it. The reader now rejects a status time more than `ControlProtocol.StatusFutureSeconds` (1.0 s) ahead of the app clock as stale. New six-check `RoundFortySixReconnectStatusCheck` proves it; four checks failed before the fix and all six pass after it. The other cases of this area were read and are clean: old status after the game closes, new status after restart, half-written status, a command while the link is down, and a status far in the past. No new switches, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Window resize round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. The F2 control window set its size from `Screen.width` and `Screen.height` only once per session (`_sizedForScreen`) in `MouseWindow.Draw`. When the game window was resized or changed resolution mid-song, the window kept its old size and place: a 640 x 680 window opened at 1920 x 1080 on a new 800 x 600 screen had its bottom 140 px off the screen (more when dragged lower), and the end-of-frame clamp only kept 120 x 60 px on screen, so panel text was cut off. `ControlWindowLayout.FitScreen` now fits the window inside the current screen, and `Draw` remembers the screen size it was fitted to and re-fits when that size changes. The window keeps its place and size when it still fits and shrinks or moves only as far as the new edge needs. New five-check `RoundFortyFiveWindowResizeCheck` proves the stale cut-off rect and the fitted rect for 800 x 600, a dragged window on 500 x 400, an unchanged rect for a resize that still fits, a tiny 100 x 80 screen, and the source re-fit wiring; the source check failed before the fix and all five pass after it. The other cases of this area were read and are clean: the on-screen line re-reads its width and row height from the camera each frame (round 14), the docked HUD line re-fits on a new aspect or field of view (round 32), the on-screen panels, styles and ghost preview read `Screen.width` and `Screen.height` each frame, wall scans and placement read the current camera aspect, and the painter, dock and on-screen line keep updating while the game is paused, so a size change then still re-fits. No new switches, no new UI text, no look or layout change beyond fitting the window to the new screen, and flat-screen play is unchanged.
- Focus and frame hitch round on 2026-12-26 (patch version 1.161.89): fixed one fault proved by a mock test. A frame gap of 2 s or more is thrown away from the song's own clock as a sleep gap, but the audio keeps moving. The next player report is the truth, yet the poll only cut to it when the lag was strictly over the 2 s seek limit. After a 2 s frame hitch the lag landed right at that limit: the report was smoothed in 0.1 to 0.15 s steps instead of a seek, so the words stayed up to 1.85 s behind the audio and crawled back over several seconds. `LyricConductor` now marks the next report as the truth whenever the frame stepper discards a sleep or frame gap, and the poll cuts to the player at once even when the lag is under 2 s; a restart or song end clears the mark. New four-check `RoundFortyFourFocusHitchCheck` proves the 2 s hitch resync, the focus gap path, the own-clock browser path and a 2.5 s stall; two checks failed before the fix and all four pass after it. The other cases of this area were read and are clean: a 6 s focus loss resyncs to the audio at once with no replayed or doubled line and no burst, a minimised window follows the same focus path, the own clock without a player position drops the gap and resumes where it was, and the time is never negative or NaN. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Map load words round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. The world word steps did not check the game's map-loading state (`GameIsLoading`). While a map was loading the wall painter still ran from the old or loading camera: its scan found no new-map wall, the near-player air fallback placed a floating word in front of the loading screen (or a word landed on any old-map surface still in reach) and locked the line to it until the load ended. `StepPaint`, `StepGates`, `StepNextLinePreview` and the `StepPrediction` painter gate now also require `!GameIsLoading()`, so the held painter clears its old words at the start of the load, gate words and previews wait, and the scene reset at the end of the load starts the line again near the player. New four-check `RoundFortyThreeMapLoadWordsCheck` proves the four gates, the empty-map scan and floating fallback that motivate them, and the loading watch and scene reset; two checks failed before the fix and all four pass after it. The other cases of this area were read and are clean: the scene cache stamp rejects a wall cache from another scene, an empty scan retries (the cache stamp and the first word force a fresh scan and the recheck timer retries), the first words after a map change use the normal near-player placement, and a map change while paused or between songs clears and rebuilds the line with no old word. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Song list name round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. The player reads a local song file name with a leading track number ("01 - Daft Punk - Get Lucky") after the number is dropped, so it reports Daft Punk / Get Lucky. The song picker used `SongName.Parse`, which kept the number: it showed artist `01` and title `Daft Punk - Get Lucky`, and it put the display name `Unknown artist` into the song info. The list prune builds a song key from that row, so a saved look keyed by the played song's names was marked unused when the picker opened for numbered and no-artist files. `SongName.Split` now holds the one name rule, `LocalPlayback.Snapshot` and `SongName.Parse` both call it, and `SongName.SongKey` builds the live key with the player's empty artist for the `Unknown artist` placeholder. New eight-check `RoundFortyTwoSongListNameCheck` proves it; six checks failed before the fix and all eight pass after it. The other cases of this area were read and are clean: two song files with the same title get distinct rows and paths, a file with an unreadable header shows `--:--` and the other songs stay, an unreadable lyric file is skipped with one line, a deleted lyric file for the playing song keeps the old words with one line, and a cleared song folder rescans on the next picker open. No new switches, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Corrupt status text round on 2026-12-26 (patch version 1.161.89): fixed one fault proved by a real app run. An empty or corrupt `control\status.txt` gave the reader message `status file is corrupt: file is empty`, and the app added `Status file is corrupt: ` again, so the footer showed the label twice. `ControlAppText.CorruptDetail` now removes the reader's label before the app adds its own, so the footer reads `Status file is corrupt: file is empty`. New four-check `RoundFortyOneCorruptStatusTextCheck` proves it; three checks failed before the fix and all four pass after it. The other link states of this round were read and are clean: no song yet, the first poll, a missing or old status from the last session, a stopped plugin, a game restart and a half-written status. No new switches, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Surface slot reuse round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. A word placed on a reused `PaintPatch` slot kept the old word's hidden overlap level: `PaintPatch.Store` reset every other alpha but not `OverlapShown`, so a piece that the overlap guard had hidden (`OverlapShown` 0) faded the next word in over the 0.12 s overlap-guard time even when it overlapped nothing. `Store` now resets `OverlapShown = 1f`. New three-check `RoundFortySurfaceSlotReuseCheck` proves it; one check failed before the fix and all three pass after it. The rest of this area was read and is clean: a slot is not reused while its old word shows, fading spots stay held until retire, the ledger and lists clear at the last retire and on a song change, the long-song soak ends at zero counts, and a new line of the same words gets its own keys. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Saved look after a remembered preset round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. When the previous song's remembered look was a preset (`Small` or `Large`), the preset's word height and max distance stayed in the settings. On the next song, a saved look that has only a word height or max distance was compared against the Medium defaults, counted as hand-set and dropped, and the preset was reset to Medium. A remembered preset now counts as owning those two values, so the next song's saved word height and max distance are applied. New four-check `RoundThirtyNineLookPresetScaleCheck` proves it; one check failed before the fix and all four pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- SRT line before 0.0 s round on 2026-12-26 (patch version 1.161.89): fixed one fault proved by a mock test. `SrtParser.TryParseTime` rejected a field only when the parsed value was below zero, and `double.TryParse` reads `-00` as negative zero, so an SRT timestamp like `-00:00:01,000` was accepted as +1.0 s. An SRT cue that starts before 0.0 s therefore loaded at a positive time instead of being skipped as a bad timestamp, and a negative end time was read as a positive end. A minus or plus sign on any field is now rejected before parsing, like the LRC parser already does. New three-check `RoundThirtyEightSrtNegativeCheck` proves that signed fields are rejected, that the short-time parse still accepts 0.0 s, normal, comma and long-decimal times, that an SRT cue before 0.0 s is skipped while the cue at 0.0 s is kept, and that a negative end falls back; all three checks failed before the fix and pass after it. The rest of the line-timing checks were read and are clean: two lines with the same timestamp keep both cues and the file order, lines that go backwards sort into song order, a negative `[offset:]` gives a correct end for a line before 0.0 s, and an empty timed line or a long file with one bad line in the middle loads its good lines. No new switches, no new UI text, no look or placement change, and the accepted file formats are unchanged. No zip was built in this round; packaging waits for Windows.
- Control nudge zero step round on 2026-12-26 (patch version 1.161.89): fixed one fault proved from the code. `ControlSettings.TryParseNudge` checked the raw nudge value against the 0.01 s step, so `nudge` with `value=0.001` (or any value that rounds to 0.00) passed, rounded to 0.0 and returned true. `ControlBridge` then applied the command and the runtime ran `Nudge(0.0)`, which took over from tap sync (`ForgetTapShift`), marked the offset touched and saved it for a step of nothing. The rounded value is now checked too, so the parser and the command reject a zero step. New three-check `RoundThirtySevenNudgeCheck` proves that the parser rejects values that round to 0.00 s, that a `nudge` command with `value=0.001` fails as out of range, and that the bridge never calls the game with it; all three checks failed before the fix and pass after it. The rest of the command path was read and is clean: old commands are ignored and deleted, two quick commands both run once in order, missing or bad fields and wrong values are rejected, and a half-written command is ignored until it is complete. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- F6 old look round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The F6 cycle ends on Off (the old look, no 3D words). The runtime kept a separate normal style that was never set to Off, and a saved Off start style was changed to LED, so a song without its own saved look brought the sign words back on the next song and after a restart. The normal style now keeps Off in InitWorld, NextStyle and the control style key. New four-check `RoundThirtySixOldLookCheck` proves that Off reads back from the settings file and Songs.txt and that the restart, F6 and control paths keep it; two checks failed before the fix and all pass after it. One F6 press is one key branch, the style setter clears old words in the same frame, and each press saves the style and song look. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Bad settings line reset round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. When the settings file has a bad line, the settings check backed up the file and said defaults were used, but the BepInEx config reader kept the damaged file's good values in memory even after `Config.Clear()`, so they were bound and saved back into the new config. `SettingsStore.ResetAfterDamagedFile` now clears the config, writes an empty file when writable and calls `Config.Reload()`, so defaults are really used; the plugin calls it in the `NeedsDefaults` branch. New four-check `RoundThirtyFiveSettingsResetCheck` proves it; three checks failed before the fix and all pass after it. A bad number or colour falls back on its own, a junk switch value keeps its own default, an unknown key is ignored, and a valid file loads its values and stays byte-identical. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Saved look memory load round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. While "Remember song look" was on, the memory read `SongLooks.txt` from disk on every frame instead of only when the song changed, and replaced its in-memory store each time, so a saved look for another song could drop out when the file was briefly missing or rewritten. The reload now runs only on a song title or artist change, like the spot memory. New four-check `RoundThirtyFourLookMemoryLoadCheck` proves it; three checks failed before the fix and all pass after it. The spot memory and the prediction cache were read and are clean. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Pause and resume word state round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. A resume reset the word queue to the start of the current line and skipped only cues older than the 1.2 s late-cue limit, so a word shown at the pause came back at the front of the queue; the painter holds a word that is already up, so the line waited on it and the old word came back later. The resume branch now keeps the queue cursor and only calls `UpdateLines()` and `SkipGoneCues()`. New two-check `RoundThirtyThreePauseResumeCheck` proves it; both checks failed before the fix and pass after it. The nudge store was read and is clean. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The docked HUD words are fitted once by `SurfacePainter.AssignHudPlacement` from the view height and aspect of that frame and keep that cap share and centre. When the window aspect or field of view changed while words were docked, a long word that fitted at 16:9 was drawn at the old height and past the panel edge at 9:16 (cap share 0.030 and right edge 1.62 instead of cap share 0.012 inside the safe edge). `AssignHudPlacement` now records the plan's aspect and view height and `UpdateDock` re-fits the docked line when either changed. New two-check `RoundThirtyTwoHudRefitCheck` proves it; the source check failed before the fix and both pass after it. No look, placement style or flat-screen change. No zip was built; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed two small faults proved from the code in the tight-area steep wall option. `SurfacePainter._tightAreaKind` remembers the last logged tight area kind so the log line appears once per area kind; it was not cleared by `Clear()` (option off/on), `Dispose()` (scene reset) or `FadeOut()` (song change), so a new play area after those changes did not log its tight area kind; now it is cleared in all three. The far rescue retry (`SurfaceSearch.CollectRescue` and `CopyForRescue`) dropped `TightSteep`, so a due word in a tight area could be placed squashed on a steep wall when the near scan ran out of tries; rescue now keeps `TightSteep`, tags steep wall hits and keeps the normal readable cap floor. New two-check `RoundThirtyOneTightSteepCheck` proves the resets and the rescue refusal/allowed cases; both checks failed before the fix and pass after it. No new switches, no new UI text, no look or layout change. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The automatic refresh of the current song (`AutoRefreshWatcher` and `LyricRuntime.StepAutoRefresh`) watches the lyric path kept in `_lyricPath`. `PollMedia` cleared the manual track, the choices and the fit on a new song, but not `_lyricPath`, while the song picker and the scene reset did clear it. A new song with no lyric yet (a local track without a lyrics file, or a lookup still running) therefore gave the watcher the old song's lyric path under the new song key. A change to the old song's `.lrc` or `.emph.json` then built a result tagged with the new song key and the old track, and `StepAutoRefresh` took it because the path matched `_lyricPath`; `Deliver` accepts any track for the current song, so the old words and emphasis showed on the new song. The new-song branch in `PollMedia` now clears `_lyricPath` like the other song resets. New five-check `RoundThirtyAutoRefreshSongCheck` proves the clear on all three song resets, the path check in `StepAutoRefresh`, that a new song with no lyric path ignores changes to the old song's files, and that a stale path would tag the old track with the new song key; two checks failed before the fix and all pass after it. The other cases of this refresh area were read and are clean: two equal reads are needed before a change fires, a reported change is applied once, a missing or unreadable lyric file gives one plain line and keeps the old words, the auto AI gate runs once per song state with no retry loop on a missing key or network, and saved writes use the atomic shared writer. No new switches, no new UI text, no look or layout change. No zip was built in this round because PowerShell is not here; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. When the player reported a slightly different audio length mid-song (more than 1 s, one 5 s bucket away, for example 268 s to 273 s) with no saved offset for the new length, `LyricConductor.Poll` called `SetOffset(0)` and dropped the saved offset that had been applied at song start. The re-read now replaces the live offset only when the new length has a saved offset of its own. New `RoundTwentyNineLateLengthOffsetCheck` adds 5 checks; two failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. No zip was built in this round because PowerShell is not here; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. A log line longer than 1200 characters was cut at character 1197 with no word boundary, so a long line could end with part of a word or a number (for example `98765.4...` from `98765.4375`). The fold summary of a repeated long line put its count after the long line and was cut again, so `(same error repeated N more times; folded)` was lost and the line looked like a duplicate. `CutLine` now stops at the last space before the limit, and `RepeatSummary` keeps the room for the count. New `RoundTwentyEightLogCutCheck` adds 4 checks that failed before the fix and pass after it. No new switches, no new UI text, no look or layout change. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. A settings file value that is not a number (for example `Word height (m) = 0.5 m`, or `Visible words = 12.5` for a whole-number setting) became the shipped default silently in the BepInEx config reader, so the log said every value was in range although `SETTINGS.md` says the change is said once. `SettingsFileGuard.NumericValueNote` now finds it in the file text and gives one plain note, and `Plugin.LoadSettingsSafe` puts it in `SettingsLoadNote`; the file and its other values are kept. New `RoundTwentySevenBadSettingsValueCheck` proves it. No new switches, no new UI text, no look or layout change. The other saved-data readers were read and are clean. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `NudgeFile.SetKey` sets `LastSaveOk = true` before it calls `Save()`, and `Save()` returned false early when the file path was empty without setting `LastSaveOk = false`. So `NudgeFile.Set` on a store with an empty path left `LastSaveOk` true: `WindowSaveOffset` and `AlignFirstLineCore` showed "saved" and the app status said saved although `LyricOffsets.txt` was never written. `NudgeFile.Save` now sets `LastSaveOk = false` before that return; `SongStore.Save` had the same early return and now clears `LastSaveOk` too. New five-check `RoundTwentyFiveWriteFailureCheck` proves the empty-path set, the set back to zero, the real-path save and both early returns; four checks failed before the fix and all pass after it. The other writers of this round were read and are clean: the settings save (`SettingsStore.Save` and `SaveConfig` report a failed write), the song look save (`SongLookMemory.Persist` keeps the look for the session and reports the failure once), the log writer (`RotatingLogFile.Write` reports a failed line and disposes the stream) and the shared atomic writer (`FileResilience.WriteAtomicSharedBytes` keeps the old file and deletes the temp file on failure). No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 33-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The settings menu row "Word height (m)" (`SettingsMenu.StepHeight`) writes `_settings.WordHeight.Value` and calls `_host.Changed("Word height ...")`. `Changed` rebuilt the text scale since 1.161.41, but it never called `NoteLookScaleChanged()`, and `SongLookMemory.NoteScaleChanged` is the only code that stores a hand-set word height in the per-song look memory. The F2 "Word height" slider (`WindowWordHeightChanged`) and the companion app (`word_height`) call `NoteLookScaleChanged()`, the menu row did not. So a word height set from the settings menu was not saved in `SongLooks.txt` and was not restored for that song next time, while the same value set from F2 or the app was. `Changed` now calls `NoteLookScaleChanged()` for the "Word height" row. New five-check `RoundTwentyThreeLookMemoryCheck` proves the menu row, the `Changed` call, the memory note and the file save; one check failed before the fix and all pass after it. The other items of this round were checked and are connected: max distance, line spacing, on-screen distance, OSD height, echo depth, bloom night gain, emphasis colour, most recent colour and safe-area margin read the value their control or config key writes. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 32-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The F2 "Word height" slider, the companion app box "Word height" (control setting `word_height`) and the settings menu row "Word height (m)" write `_settings.WordHeight.Value`. The text rig keeps the metres per text unit in `TextRig.Scale`, set once in `TryBuild` and rebuilt only by `RebuildScale`, and `RebuildScale` ran only on a size preset, a look memory refresh and the reset. `WindowWordHeightChanged` and the app's `word_height` case call `NoteLookScaleChanged`, which only noted the song look memory, and the menu calls `Changed`, which only refreshed the materials. So a word height change from the slider, the app or the menu was saved and shown in the window, but the painted text kept the old size until a preset change or song reload. `NoteLookScaleChanged` now calls `_rig.RebuildScale()`, `_painter.RefreshTextLook()` and `_midair.RefreshLayout()`, and `Changed` rebuilds the text scale for the "Word height" row. New four-check `RoundTwentyTwoWordHeightCheck` proves the scale and those paths; two checks failed before the fix and all pass after it. The other look controls were checked and are connected: max distance, line spacing, neon glow strength, bloom gain, echo levels and outline width all read the value their control writes. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 32-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The companion app slider and the F2 menu row "Tube thickness" write `NeonTubeThickness` (control setting `tube_thickness`), and `Settings.LookNow` and the status line read `NeonTubeThickness`. The sign tube geometry took its radius from `NeonWorkshop.TubeRatio`, which read the old `NeonTubeRatio` key ("Neon tube radius", default 0.030) instead; no control writes that key, so a changed tube thickness was saved and shown in the window but the tubes kept the old radius. `TubeRatio` now reads `NeonTubeThickness`, clamped to its 0.012 to 0.060 rule, so the sign geometry uses the chosen thickness. New three-check `RoundTwentyOneTubeThicknessCheck` proves the key and the geometry path; one check failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 31-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `SurfaceScanner.ReloadSettings` reads the scan numbers once (the live fit box `ActiveMaxBlockWidth`, `MaxDistance`, `WordHeight`, `LineSpacing` and the rest) and was called only from the scanner constructor and `SurfacePainter.Clear`. A size preset, a per-song look or a remembered word height calls `SurfacePainter.RefreshTextLook` instead, so mid-song the surface search kept the old fit box and word height until the next clear (a song change) and new words were searched for at the old size. `RefreshTextLook` now calls `_scanner.ReloadSettings()` first, so the next scan uses the current size. New three-check `RoundTwentyScannerReloadCheck` proves the scan numbers and that path; one check failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 30-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `SongDuration.Format` (the track length shown beside every song in the on-screen song picker) rounded the seconds with `Math.Round(seconds)`, which uses banker's rounding to the even second. A length at a half second came out half a second short when the lower second was even: 2.5 s showed `0:02`, 60.5 s showed `1:00`, 90.5 s showed `1:30`, 0.5 s showed `0:00` and 3600.5 s showed `1:00:00`. It now rounds with `MidpointRounding.AwayFromZero`, so those lengths show `0:03`, `1:01`, `1:31`, `0:01` and `1:00:01`; whole-second lengths, 3599.5 s and `--:--` stay as before. New six-check `RoundNineteenSongLengthCheck` proves those boundaries; five checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. When a local song file stopped at its own end, `LocalPlayback.Snapshot` still returned the track title and `HasPosition = true` with `Playing = false`. `LyricConductor` cleared its track at the end, but `LyricRuntime.BuildControlStatus` falls back to `snapshot.HasTitle` for `status.Song` and to `snapshot.HasPosition` for the playback time, so the companion window kept the finished song's name and `3:20 / 3:20` until another song started. An ended local song (not playing, known length, at or past its end) now reports an empty snapshot, while a paused song mid-track, a song still playing near its end and a paused song with no known length keep their name and position. New five-check `RoundEighteenLocalEndedSnapshotCheck` proves the ended song gives no song and no position and the other cases stay; two checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `LyricRuntime.RestoreSongLook` resets the previous song's hand-set look memory (word height scale, max distance, preset) in the "no saved look" branch and the "empty plan" branch, but it dropped the return value of `ResetMemoryAppliedLook` and never called `_rig.RebuildScale()`, `_painter.RefreshTextLook()` or `_midair.RefreshLayout()`; only the apply branch did. The rig caches the metres per text unit, so after a song with a remembered word height the next song with nothing set drew words at the last song's size although the setting was back at the default. The empty-plan branch also cleared the memory flags without undoing what memory had applied. Both branches now call the new `RefreshAfterMemoryLook` helper, the empty-plan branch undoes only the values memory applied, and the apply branch uses the same helper. New four-check `RoundSeventeenSongLookRefreshCheck` proves the helper, both reset branches and the apply branch; all four checks failed before the fix and pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `LyricClock.OffsetLabel` (the companion app's "Offset:" line and the on-screen hint after each nudge or tap) rounded the shift to 2 decimals, tested for zero at 0.005 s, then printed it with one decimal (`"0.0"`). A shift of 0.04 s passed the zero test and printed "+0.0 s" (or "−0.0 s"), though at the one-decimal precision it shows it is zero. `LyricRuntime.ShiftLabel` and `FormatSecondsOffset` had the same code. All three now round to one decimal with `MidpointRounding.AwayFromZero` and test zero at 0.05 s, so 0.04 s reads "0.0 s", 0.05 s reads "+0.1 s" and 59.96 s still reads "+60.0 s". New seven-check `RoundSixteenOffsetLabelCheck` proves those boundaries for `OffsetLabel`, a tap shift and the two plugin copies; four checks failed before the fix and all pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The companion app's "Current colour: " line and the F2/F6 "Line colour" value come from `LyricRuntime.ColourName`, which returned the raw palette entry `palette[index]`. The words are drawn by `SurfacePainter.ColourFor` through `EmphasisPalette.Pick`, which skips palette entries that look like the emphasis gold when emphasis colour is on. With the default palette `ff8a3d,7ee787,79c0ff,ff7b72,f2cc60,e6a0ff`, slot 4 is `f2cc60` (near the emphasis gold), so the shown colour was the gold the Normal words never use; at slot 4 the words are `e6a0ff`. `ColourName` now picks the shown colour through `EmphasisPalette.Pick` with the live emphasis setting and accent. New two-check `RoundFifteenColourNameCheck` proves the shown colour comes from `EmphasisPalette.Pick` and that the default palette slot 4 is gold-like with the words on `e6a0ff`; the first check failed before the fix (raw `palette[index]`) and both pass after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `OsdView.Attach` read the on-screen distance setting once, when the camera object changed, and stored the on-screen line box width in `_width`; `BuildLine` wrapped the words with `SurfaceCapacity(_width, ...)`. After the user changed the on-screen distance setting (or the camera aspect or field of view changed), `FitLine` re-fitted the position and scale but the line kept wrapping at the old width until the camera changed. `OsdHeight` had the same fault: `BuildLine` read it only when the line itself changed, so a new on-screen height waited for the next line. `OsdView` now has `LineWidth(cam)`, re-reads the width and the row height from the current settings and camera on every frame, rebuilds the line when either changed, and `FitLine` re-fits when the row height changed. New one-check `RoundFourteenOsdWidthCheck` proves the width and row height are re-read each frame, the line rebuilds on a change, and `FitLine` re-fits on a row-height change; it failed before the fix (no helper, no rebuild on a change, no row-height check) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `OnScreenUi.LabelFit` drew every on-screen readout line (panel, status card, F9 overlay, proof line, hint and big line) and chose a smaller font with `ReadoutFit.FontSize`, which assumes the line width scales exactly in proportion to the font size. Real GUI fonts do not: a glyph that is much wider than the average letter (a capital W, an emoji) leaves the line a little wider than the linear estimate. `LabelFit` trimmed the text only when `size <= ReadoutFit.MinFontSize`, so at an intermediate shrunk size the line still overflowed its box and the box clip cut it. `LabelFit` now re-measures at the chosen size and trims whenever the line still does not fit, and `FitText` no longer cuts between the two halves of an emoji (it backs off one unit to keep the surrogate pair whole). New one-check `RoundThirteenReadoutFitCheck` proves the readout box trims at any shrunk size and keeps an emoji whole; it failed before the fix (trim gated on the minimum size, no pair guard) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `PanelText.Clip` cut a long corner-panel detail at `MaxDetail` = 110 characters with `value.Substring(0, most)`; when an emoji (two UTF-16 units, one glyph) straddles that cut, the line kept the high surrogate and dropped the low one, so the on-screen panel showed a broken half-glyph before `...`. `UserMessages.Clean` and `ControlAppText.OneLine` already back off one unit to keep a surrogate pair whole; `PanelText.Clip` now does the same. New one-check `RoundTwelvePanelClipCheck` proves that a `Shader:` line and a `FAIL` line with an emoji at the 110-character boundary keep the pair whole with no lone surrogate; it failed before the fix (lone high surrogate at the cut) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. An LRC line with no end tag keeps the parser default `End = 0`, and `LyricTrack.Finish` repaired that default only when `End <= Start`. With a negative `[offset:]` that moves the first line start below 0 (for example `[offset:-5000]` with `[00:01.00]`, start -4 s), the default End 0 passed that test and was kept, so line 0 was held from -4 s to 0 s although line 1 started at 4 s; the gap test was true from 0 s on and the on-screen line showed nothing for the first 4 seconds of the song. `LyricTrack.Finish` now also repairs End 0 when `Start < 0`, so the line ends at the next line start, or one fallback line after its start when it is the last line. New one-check `RoundElevenOffsetEndCheck` proves line 0 runs -4 s to 4 s, its gap test is false at 1 s and 3.9 s and true at 4.1 s, its fade starts at 4 s, and a lone negative line ends 3.4 s after its start; it failed before the fix (line 0 -4 s to 0 s, gap at 1 s true, lone line ended at 0) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`. No zip was built in this round; packaging waits for Windows.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. The lyric parsers ran `Trim()` before `TrimStart('\uFEFF')`; `Trim()` stops at a BOM, so spaces after the BOM stayed and the line no longer began with `[`. A UTF-8 BOM file with an indented first line lost that line as `no time stamp`, its `[ti:]` header was dropped, and a file with only that timed line was detected as plain text and started at 0 s. The five line readers in `LyricParsers.cs` (`ClosedTagsOnly`, `LooksLikeLrc`, `LrcParser.Parse`, `SrtParser.Parse`, `PlainText.Parse`) now remove the BOM first, then trim. New one-check `RoundTenBomIndentCheck` proves the header, all three timed lines with starts 1, 2 and 3 s, and a BOM-only-timed `.lrc` detected as LRC at 1 s; it failed before the fix (title empty, two lines, two skipped, plain at 0 s, `LooksLikeLrc` false) and passes after it. No new switches, no new UI text, no look or layout change. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`.
- Fault review round on 2026-12-25 (patch version 1.161.89): fixed one fault proved from the code. `Emphasis.Analyse` gave the line-edge point to the only word of a one-word line twice (the word is both first and last), so its score was 2 instead of 1 and a repeated one-word line scored 2 + 1 = 3 and crossed `ThresholdScore` = 3 to become an Accent emphasis word. A one-word line now takes the edge point once, so the same line scores 1 + 1 = 2 and stays normal; multi-word lines keep one point on their first word and one on their last. New one-check `RoundNineEdgeCheck` proves a repeated one-word line is not emphasised and no word of the test song is marked; it failed before the fix (score 3, tier Accent) and passes after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.89): fixed one fault proved from the code. `CueTiming.Syllables` gave 0 syllables to a word with no letter, such as `...` or `,` in the line `oh ... yeah, come on!`. `CueTiming.WordTime` spreads a line-timed line by syllable weight, so the punctuation word and the next word got the same start time (both 10.477 s in the check). The on-screen line's `CurrentWordAt` then never picked the punctuation word and moved its bright range and most-recent colour straight to the next word too early. `CueTiming.Syllables` now counts one syllable for a word with no letter, so every word of the line has its own later start time. New two-check `OsdPunctuationWordCheck` proves that every word starts later than the word before it and that each word, the punctuation word too, is the current bright range at its own time; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`.
- Fault review round on 2026-12-24 (patch version 1.161.89): fixed one fault proved from the code. The on-screen line built its word tokens with the two-argument `WordToken` constructor, which stores `WordInLine = 0`, so every word of the line got the time of word 0. `CurrentWordAt` then jumped to the last word of the line as soon as the line started: the last (older) word kept the most-recent colour and the newest word never got it. `OsdView.BuildLine` now passes each word's place in the line, so every word gets its own time and only the newest word takes the most-recent colour. New two-check `OsdRecentWordCheck` proves that each word is the current word at its own time and that an older word stops being the current word when the next word arrives; both checks fail before the fix and pass after it. No new switches, no new UI text, no look or layout change, and flat-screen play is unchanged. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`.
- Fault review round earlier on 2026-12-24 (patch version 1.161.22): fixed the proven on-screen readout and F7 report faults. Readout lines now shrink to their box and trim with an ellipsis only at the smallest size, so a long song title, word or frame cost is never cut by the fixed panel, status card, F9 overlay, proof line, hint line or big line. Very large frame times use a short scientific millisecond form in the panel, report and profilers, and a very long on-screen word shrinks below the old floor so it still fits the safe area and clears the HUD. The open panel, F9 overlay and problem line now rebuild at most four times a second instead of every frame. The F7 run report, bug report and state file use the active local song, a paused media session no longer reports a live player position, the HUD line says on only when the on-screen line is really showing, and the live paint key updates the saved switch the report reads. New seven-check `OsdReportCheck` covers each fix. No new switches, no new UI text, and flat-screen play is unchanged. Version 1.161.89 and the 29-entry release list move to `INSTALL_1.161.89.md` and `LiftoffLyrics-1.161.89.zip`.

## What changed in 1.161.16
- Release 1.161.16, feature round, off by default: hold finished lines a little longer. New Look tab check `Hold finished lines a little longer (default off)` next to the other new switches. Off: exact 1.161.15 timing.
- On: each finished line stays fully on screen for a fixed 1.5 seconds more after its last word is due, then fades normally over 1.2 seconds. Word show times and the song clock do not change.
- The next line still wins: if the next line starts during the hold, the new line takes over and the old line keeps normal 1.161.15 timing with no overlap past the next line start. Pause holds the line with the song clock, and song, seek and map changes reset cleanly.
- New `RoundOneOneSixOneSixteenCheck` adds 8 checks: off parity, on holds the line for the fixed time, next line takes over, song end and pause reset, no clock drift over a 400-line song, frame cost off and on (0 bytes in 200000 calls), control and protocol wiring, and docs. Full offline suite prints `6091 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.16.md`; `INSTALL_1.161.15.md` moves to the old install notes. This is the released 1.161.16 build.


Lyrics are 3D signs fixed in the world around the player, in time with the song.

This guide is for a normal Windows user, not a coder. Follow the steps in order. The
installer keeps your music and lyrics and makes a backup before it replaces any file.

## What you need

- Windows and Liftoff: Micro Drones installed.
- BepInEx 5.4.23.3 in the game folder. If `winhttp.dll` or the folder `BepInEx\core` is
  missing, get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3
  and unzip its whole contents into the game folder first.
- The release zip `LiftoffLyrics-1.161.89.zip`.

## Find the exact game folder

This is the folder that contains `Liftoff Micro Drones.exe`, `winhttp.dll` and the folder
`BepInEx`. A common path is:

`C:\Program Files (x86)\Steam\steamapps\common\Liftoff Micro Drones`

or under another Steam library, for example:

`D:\SteamLibrary\steamapps\common\Liftoff Micro Drones`

In Steam you can also right-click Liftoff Micro Drones, choose Manage, Browse local files.

## Install step by step (first time)

1. Close Liftoff Micro Drones and close `LiftoffLyricsControl.exe` if it is open.
2. Make sure BepInEx 5.4.23.3 is in the game folder: check that `winhttp.dll` and
   `BepInEx\core` exist there. If not, install BepInEx first as written above.
3. Unzip the whole `LiftoffLyrics-1.161.89.zip` into one new empty folder, for example
   `C:\Games\LiftoffLyrics-1.161.89`. Keep all files together. Do not
   copy a single file out of the zip.
4. In that unzipped folder, double-click `INSTALL.bat`. If Windows asks, choose Yes.
   If the installer cannot find the game, drag the game folder onto `INSTALL.bat`, or run
   `INSTALL.bat` as administrator. If Windows says the file came from the internet, open
   the zip's Properties and tick Unblock before unzipping again.
5. Read the PASS lines. The installer copies the files, checks them, and stops on any
   problem. It does not overwrite your music or lyrics.
6. Check these six files are together in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`,
   `NeonGlyphs.txt`, `MediaWatcher.ps1` and `SourceCheck.exe`.
7. Double-click `Verify.bat` in the unzipped folder. Every line must show PASS.
8. Start Liftoff Micro Drones and play a song. Words show with no key press.
   To open the companion app later, double-click
   `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`.

## Exact paths and files

| What | Exact place |
| --- | --- |
| Plugin files | `<game folder>\BepInEx\plugins\LiftoffLyrics\` (the six files above) |
| Settings | `<game folder>\BepInEx\config\com.freebuff.liftofflyrics.cfg` |
| Last good settings copy | `<game folder>\BepInEx\config\com.freebuff.liftofflyrics.cfg.good` |
| Groq key (only for AI emphasis) | `%APPDATA%\LiftoffLyrics\groq.key` |
| Your songs | `<game folder>\BepInEx\plugins\LiftoffLyrics\Music\` |
| Your lyrics | `<game folder>\BepInEx\plugins\LiftoffLyrics\lyrics\` |
| Saved timing shifts | `<game folder>\BepInEx\plugins\LiftoffLyrics\LyricOffsets.txt` |
| Saved songs list and looks | `<game folder>\BepInEx\plugins\LiftoffLyrics\Songs.txt` |
| Mod log | `<game folder>\BepInEx\plugins\LiftoffLyrics\logs\LiftoffLyrics.log` |
| BepInEx log | `<game folder>\BepInEx\LogOutput.log` |
| Control files | `<game folder>\BepInEx\plugins\LiftoffLyrics\control\` |

Never share `%APPDATA%\LiftoffLyrics\groq.key` with anyone. It is only needed for AI
emphasis; the mod works without it.

## Upgrade from an older version

1. Close Liftoff Micro Drones and `LiftoffLyricsControl.exe`.
2. Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs` and `control`
   files and `BepInEx\config` where they are. You do not need to delete or copy them by hand.
3. Unzip the new `LiftoffLyrics-1.161.89.zip` into a new folder and double-click
   `INSTALL.bat`. The installer saves the old files first in
   `BepInEx\LiftoffLyrics-backup-yyyyMMdd-HHmmss\`. A second install on the same day gets
   `-2`, `-3` and so on and never overwrites the earlier backup. After a good verify the
   installer keeps the newest 5 backup folders and removes older dated ones.
4. Run `Verify.bat`. Every line must show PASS.
5. Start the game once. On the first start the mod moves old default folders safely:
   `Cache` and `Lyrics` merge into `lyrics`, audio in `Songs` goes to `Music`, and old
   `.emph` and cache names are renamed to the current names. Identical duplicate music is
   removed, a different file with the same name is kept with a `.legacy-2` suffix, and no
   lyric is deleted. The move runs once and logs one `Layout:` line in
   `logs\LiftoffLyrics.log`.
6. If the game was killed during a settings save, the last good settings file
   `com.freebuff.liftofflyrics.cfg.good` is restored, the damaged file is kept as
   `.bad-<time>`, and the log says so. Your settings are not reset to defaults silently.

## The game does not show the mod

Do these checks in order and keep the log files if you need help.

1. Close the game and the control app. Run `Verify.bat` from the unzipped folder. Fix any
   FAIL line it prints.
2. Check the six plugin files are directly in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`. If you see another
   `LiftoffLyrics` folder inside that folder, or an old `LiftoffLyrics.dll` in the game
   folder itself, remove the extra copy and run `INSTALL.bat` again.
3. Check BepInEx 5.4.23.3 is really installed in the game folder: `winhttp.dll` and the
   folder `BepInEx\core` must be next to `Liftoff Micro Drones.exe`. Install BepInEx
   5.4.23.3 again if they are missing, start the game once, close it, then run
   `INSTALL.bat`.
4. Open `<game folder>\BepInEx\LogOutput.log` in Notepad. Search for `Liftoff Lyrics`.
   A good start line says `Liftoff Lyrics 1.161.89 loaded`. Read the error line near it
   if there is one.
5. Open `<game folder>\BepInEx\plugins\LiftoffLyrics\logs\LiftoffLyrics.log`. A good
   start has one plain line there too. A line about a locked or read-only file names the
   path that Windows refused.
6. Check the game folder is not read-only and your Windows user can write in it. If the
   game is under `C:\Program Files (x86)`, right-click `INSTALL.bat` and choose Run as
   administrator, or move the game to a folder you can write to.
7. Remove old leftovers: an old `BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll` at
   the game folder root, an old duplicate plugin folder, or old stale docs. Then run
   `INSTALL.bat` again and start the game.
8. Press F2 in the game to open the in-game window, or F10 to write `logs\report.txt`.
   Open `LiftoffLyricsControl.exe` from the plugin folder and read the status message.
   If it says `Game not running`, start the game first; the app checks the real game
   process and does not keep a stale running state.
9. If it still fails, copy `BepInEx\LogOutput.log` and
   `BepInEx\plugins\LiftoffLyrics\logs\LiftoffLyrics.log` into your report. Never
   include `%APPDATA%\LiftoffLyrics\groq.key`.

## Backup rule

Every install saves what it will replace first in
`<game folder>\BepInEx\LiftoffLyrics-backup-yyyyMMdd-HHmmss\`. Two installs in the same
second get `-2`, `-3` until the name is free, so an earlier backup is never overwritten.
After the new files pass Verify, the newest 5 backup folders are kept; older dated
`LiftoffLyrics-backup-*` folders are removed. The backup made by the current run is always
kept, even if the computer clock was changed. Other folders are not touched.

## Build and package from source (Windows)

Use these steps to make the release zip from a clean clone.

1. Install the .NET 8 SDK. Check that `dotnet --version` shows `8.x`.
2. Install BepInEx 5.4.23.3 in the Liftoff: Micro Drones game folder. Start the game once with
   BepInEx installed and close it, so `<game folder>\Liftoff Micro Drones_Data\Managed\Unity.TextMeshPro.dll`
   exists.
3. Clone the branch and open a terminal in the clone:
   `git clone -b main https://github.com/Thomas-Paulson/Liftoff-Micro-Drones-Lyrics-mod.git`
4. Build the plugin and the companion app. Put your game folder in place of the example path:
   `scripts\build.bat -GameDir "X:\SteamLibrary\steamapps\common\Liftoff Micro Drones"`
   This prints `OK  dist\LiftoffLyrics.dll` and builds
   `app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe`.
5. Build the SourceCheck tool, then make the release zip:
   `scripts\build-sourcecheck.bat`
   `scripts\package.bat`
   The zip is `dist\LiftoffLyrics-1.161.89.zip` with the 29 entries in `RELEASE-FILES.txt`.
6. Check the built files with the install checker. From the clone, install the built plugin and
   app into the game folder, then run the checker with the same game folder:
   `scripts\install.bat -GameDir "X:\SteamLibrary\steamapps\common\Liftoff Micro Drones"`
   `scripts\check.bat -GameDir "X:\SteamLibrary\steamapps\common\Liftoff Micro Drones"`
   Or unzip the release zip into a new folder, run `INSTALL.bat`, then run `Verify.bat`. Every
   line must show PASS and the log must show `Liftoff Lyrics 1.161.89 loaded`.

## Quick try

- Play a song with lyrics. Look near the middle of the screen.
- F2 opens the in-game control window; F10 opens the placement self-test and writes `logs\report.txt`. Numpad Enter while the self-test screen is open saves `logs\selftest-<time>.txt` and updates `logs\report.txt`.
- F3 aligns the first sung lyric line to now for a song with an extra intro (long intro, spoken intro or video intro); click `Align first line to now` in the control app or the F2 window. Numpad 9 or `Reset to 0.0 s` undoes it.
- The control app `LiftoffLyricsControl.exe` can start or stop listening to the media
  session, show status (it shows `Game not running` when the game is closed), and run its
  self-test when the game is not running.
- Music sources: YouTube (Chrome), YouTube Music, Spotify and Local file. Source order is local media player position, then Windows media session, then local file in Music, then the Steam music setting. The source in use shows in the status, the Numpad 5 panel and the report.

## What changed in 1.161.16

- Small feature round, no release or tag cut: an on-demand status card in the bottom-right corner. Press `~` (the backquote key, left of 1; default key in section `9 - Keys`) to show it for a few seconds; press `~` again to hide it. Nothing is drawn unless the key is pressed.
- The card shows the mod version `Liftoff Lyrics 1.161.16` and only the new switches that are on: `Spot memory`, `Next line preview`, `Song look memory`, `Nudge` and `Keep middle clear`. When none are on it says `No new switches are on.` Plain words only; the version is the only number.
- While the card is hidden there are no draw calls, no card line building and no overlay cost. The card is not added to the on-screen lyrics or normal HUD, and the existing `F6` word-style toggle is unchanged. Hidden state keeps full 1.161.13 parity.
- New `RoundOneOneSixOneFourteenCheck` adds 8 checks: card wording and version, all 32 switch combinations, hidden default with no draw calls and 0 bytes allocated on 200000 hidden ticks, `~` (backquote) show/hide with F6 unchanged, 4 second timer and fade, bottom-right drawing, hidden parity with no OSD/HUD text, and docs plus preview data. Preview image: `testout/previews/status_card_preview.png`. Full offline suite prints `6091 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.16.md`; `INSTALL_1.161.13.md` moves to the old install notes. No release or tag is cut for this version.

## What changed in 1.161.11
- Feature round, no new mod switch and no look change: all switches stay off by default exactly as in 1.161.10. The Look tab now has a `Data backup` group with `Export data` and `Import data` in plain words. Both buttons work with the game closed and do nothing until pressed.
- `Export data` writes one small file the user picks. It holds both `LineSpots.txt` and `SongLooks.txt` (the exact contents) plus a short header with the format, version and date. The live data files are not changed.
- `Import data` reads the file, checks the whole file first, copies the old data files aside (`LineSpots.txt.before-import-<date>` and `SongLooks.txt.before-import-<date>`), then writes the exported values back. A round trip gives byte-identical data, and the old-file copies let a bad import be undone.
- A bad, partial, damaged or newer-format file is refused with one plain message and never wipes or changes existing data. While a song is playing, Import data asks plainly whether to stop the song first or import now for the next song (cancel is the safe default).
- Export and import run only in the companion app process: nothing is added to game frames, the mod protocol gets no new command, and with the app closed nothing changes. All 1.161.10 behavior, switches and look stay the same.
- New `RoundOneOneSixOneElevenCheck` adds 10 checks: header and export untouched files, byte-identical round trip with old-file backups, missing-file restore, refusal of bad/partial/damaged files, refusal of a newer format, Look tab local buttons and file pickers, mid-song prompt, no frame or timer work, and 1.161.10 parity with defaults off. Full offline suite prints `6046 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.11.md`; `INSTALL_1.161.10.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.10
- New feature, off by default: nudge the showing lyric line himself. The companion app has a new check, `Nudge the current line (default off)`, in the Look tab next to the other new toggles. Off: the keys do nothing, cost nothing, and the look matches 1.161.9.
- With the check on and a line showing, `[` and `]` or the app `Left` and `Right` buttons slide the line 0.10 m left or right along its surface, up to 0.50 m each way. `;` and `'` or `Turn left` and `Turn right` turn it 5 degrees around the surface normal, up to 15 degrees each way. Words stay upright and on the wall.
- Every nudge passes the normal placement check first, so it never leaves a ledge, enters a blocker or shrinks past the wall. The moved spot saves to `LineSpots.txt` in the same per-song spot memory as 1.161.7, on the background writer, and is reused next time through the same safety checks. A spot that gets blocked later falls back to fresh placement.
- `Backspace` or `Reset line` removes the current line's saved spot and restarts fresh placement for it. `Ctrl+Backspace` or `Reset song` clears every saved spot for the song. A nudge never moves the camera or the player.
- New `RoundOneOneSixOneTenCheck` adds 16 checks: control and label wiring, key defaults, each allowed slide and turn, limits, blockers and ledges, save and reuse, background write, reset line and song, corrupt memory fallback, off ignored with 0 bytes and no reads or writes over 200,000 frames, and preview data. Preview pictures: `testout/previews/nudge_off.png` and `testout/previews/nudge_on.png`. Full offline suite prints `6036 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.10.md`; `INSTALL_1.161.9.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.9
- New feature, off by default: remember the look choices per song. The companion app has a new check, `Remember song look (default off)`, in the Look tab next to the other new toggles. Off: no look file is read or written and the frame path is the same as 1.161.8.
- With the check on, each song comes back with the preset (Small, Medium or Large) and the sign scale (word height) and max search distance he set by hand. Only hand-set values are saved, never a value a preset or the mod filled in for him. A mid-song change wins and is saved at once.
- The data sits in `SongLooks.txt` next to `Songs.txt` and `LineSpots.txt`, keyed by cleaned artist and title. Same caps as the spot cache: at most 60 songs, 120-character cleaned keys, scale and distance clamped to their limits. Writes go through `BackgroundFileWriter` only, never the frame thread. A missing or corrupt file falls back to the normal defaults with no error shown.
- Precedence: off, active AI emphasis or an active preset wins. The memory restores only what he set by hand, and only when the mod would otherwise use the default. It never touches AI emphasis, style, colour, timing or 1.161.7 spot memory or the 1.161.8 next-line preview.
- New `RoundOneOneSixOneNineCheck` adds 14 checks: control default and label, cache round trip, caps, missing and corrupt fallback, zero off reads/writes/cost, known-song restore, different-song defaults, mid-song hand change newest-wins, precedence, hand-hook wiring, background worker write, and a frame cost comparison with off and on (0 bytes allocated on both over 200,000 steady frames; off 1.934 ms total, on 2.357 ms total). Full offline suite prints `6020 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.9.md`; `INSTALL_1.161.8.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.8
- New feature, off by default: a faint preview of the next lyric line. The companion app has a new check, `Faint next line preview (default off)`, in the Look tab next to the AI emphasis and lyric spots checks. Off: no preview is drawn and no extra work runs, so the look matches 1.161.7.
- With the check on, in the last 1.5 s before the next line starts, the mod shows only the first 3 words very faintly (alpha 0.16) at the next line's safe planned spot. The spot comes from the lyric-spot memory when it has one, or from the light prediction model for the current flight cell. If there is no planned spot or it fails the normal safety checks, nothing shows. No made-up spot.
- The preview uses plain faint text only: no bright neon, no glow, no effects and no shadow. It never enters the emphasis path, never changes placement boxes and is never lit by AI marks. It disappears at the moment the real line starts, and the draw is skipped if its screen box touches any live word. Pausing, a map change, a song change or clearing words also hides it.
- Off costs zero: one bool check, no projection, no draw and no allocation. On uses zero per-frame allocations in steady play (0 bytes over 200,000 frames) and adds about 0.000005 ms per frame in the state check. Existing placement rules, ranges, presets, styles, AI marks path and 1.161.7 spot memory are unchanged.
- New `RoundOneOneSixOneEightCheck` adds 16 checks: off has no preview or cost, on shows at the right spot, fades at line start, skips when no safe spot or low confidence, refuses overlap with live words, stays out of emphasis, keeps steady-frame allocations at zero, full parity with 1.161.7 when off, the companion app control and a before/after preview picture.
- Full offline suite prints `6006 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.8.md`; `INSTALL_1.161.7.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.7
- New feature, off by default: remember good lyric spots per song. The companion app has a new check, `Remember lyric spots (default off)`, next to the AI emphasis check in the Look tab. With it off, the cache file is never read or written and placement is exactly like 1.161.6.
- With the check on, the mod records the spot each lyric line used (world position, rotation and surface height) in `LineSpots.txt` next to `Songs.txt`. The file is keyed by the cleaned artist and title and stores the map name. It keeps at most 60 songs and 40 line spots per song, and writes at most once per song on the background writer, never on the frame thread.
- The next time the same song plays on the same map, the mod prefers each recorded line spot when it still passes the normal safety checks: the recorded surface is still there, the ray from the camera reaches it, the word still fits with no blocker or overlap, and a floor spot only applies when the player looks down. If the map name differs, the surface moved, or the spot is blocked or unsafe, normal placement runs. A corrupt or missing file falls back to normal placement with no error shown.
- One plain log line per song at load says `Spot cache: recorded spots used ...` or `Spot cache: fresh placement ran ...`.
- No placement rules, ranges, presets, styles, AI marks or look changed. New `RoundOneOneSixOneSevenCheck` adds 26 checks: cache write and read, same song, different song, changed map, corrupt and missing files, too many songs, no file access when off, safe validation, full placement parity when off, the companion app control and a before/after preview of one song with recorded spots off and on.
- Full offline suite prints `5990 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.7.md`; `INSTALL_1.161.6.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.6
- No look changes and no player-code changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.5. Normal flat-screen play is not worse.
- Safe round: no product fault was proven in the newest changes from 1.161.3, 1.161.4 and 1.161.5. New offline `RoundOneOneSixOneSixCheck` proves the three areas on this source.
- Heavier frame pacing: 48 lines, 240 words, 12 saved AI marks, 10080 frames at 90 fps with up to 25 visible signs, plus a pause, a seek, a mid-song stop and a restart. The frame path allocates 0 bytes; the 1 s stage budget line stays bounded; the 1 s offsets check allocates 0 bytes while the file is unchanged; one edit of `LyricOffsets.txt` during the run is read. Cached phrase character offsets match the old per-call scan after start, seek, restart and a different song. The 1 s stage budget line matches the old stats result in every case. Saved offsets survive seek, pause, resume, stop and restart, and a different song keeps its own offset.
- AI marks cache names: an emoji in the middle of a lyric file name, composed NFC and decomposed NFD names, and two names that clean to the same stem each keep their own cache file and make one Groq call per song; a missing or bad cache falls back to the plain lyric and a later press replaces it.
- MediaWatcher single instance: two copies started together leave one running; a copy started while another runs exits 0; a killed copy leaves an abandoned lock that the next copy takes over; the real write helper overwrites a crash-left temp file and leaves no `.tmp` behind. The Windows media read itself needs Windows and was not run on this host.
- Full offline suite prints `5964 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.6.md`; `INSTALL_1.161.5.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.5
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.4. Normal flat-screen play is not worse.
- Frame pacing pass: new offline `FramePacingCheck` plays a word-timed lyric set at 90 fps through the placement and emphasis path. Per-frame allocations stay at 0 bytes; the 1 s stage budget line no longer copies and sorts every stage window, the 1 s offsets reload reuses one `FileInfo`, and the 1 s diagnostic log string in placement is removed. Phrase character offsets are cached so reveal and current-word lookups do not rescan the word list each frame.
- Full offline suite prints `5945 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.5.md`; `INSTALL_1.161.4.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.4
- No look changes: words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.3. Normal flat-screen play is not worse.
- Stop mid-song fix: an explicit player stop in the middle of a song now ends the song at once, so the old line fades out and no old words stay on screen. A pause still holds the words. A quick stop and start places the line due at the player position with no old queue words. New `RoundOneOneSixOneFourCheck` fails before this fix and passes after it.
- `MediaWatcher.ps1`: one watcher per output file now runs. A second copy exits at once, a missing output folder exits cleanly before any Windows call, and a clean exit writes the stopped state and removes the temp file. The mutex and temp file are freed on exit.
- Offline checks around the companion app files in a missing or read-only plugin folder and refused commands, 1.156.x, corrupt, missing and read-only config files, and song start with no lyrics file or an empty lyrics file. No other product code changed where the checks already passed.
- Full offline suite prints `5940 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.161.4.md`; `INSTALL_1.161.3.md` moves to the old install notes as history. No release or tag is cut for this version.

## What changed in 1.161.3
- No look changes: the words, the six sign styles, colours, placement, timing, `Neon` default and F6 are exactly like 1.161.2.
- AI emphasis cache fix: a lyric file name with an emoji (or another character removed from the saved emphasis name) now finds its saved `.emph.json` when `Make AI marks` is pressed again, so one call is made per song. A failed call still writes no file and keeps rule-based emphasis, a retry works, a partial reply saves its valid marks and reports the skipped bad entries without moving or losing words, and a second song uses rule-based emphasis while the first song keeps its saved AI marks.
- Offline checks in `RoundOneOneSixOneThreeCheck`: Rooftop very short and very long words and the floor footprint at edges, a step drop and a partly blocked spot; Painted very long words, mixed letter heights and even texture scale; the AI cache, retry, partial reply, second song and toggle-off cases; and a control status round trip that keeps the exact lyric path for the companion app.
- Upgrade keeps the existing `LiftoffLyrics-1.161.2.zip` install rules: Music, lyrics, `LyricOffsets.txt`, `Songs.txt`, logs, control and `BepInEx\config` stay in place, and a dated backup is made before any replace.
- Full offline suite prints `5923 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.161.4.md` in the zip and `INSTALL_1.161.2.md` kept in the old install notes as history.

## What changed in 1.161.2
- No look changes: the words, the six sign styles, colours, placement and timing are exactly like 1.161.1. `Neon` stays the default and F6 is unchanged.
- Clean-folder install emulation from the real `LiftoffLyrics-1.161.1.zip`: it unpacks into an empty game folder, the real `Install.ps1` finishes with PASS Verify and PASS Done, all 29 entries land where the plugin and the companion app expect them, the plugin DLL, companion EXE and SourceCheck versions match the zip name, and control protocol 2 still handshakes.
- AI emphasis path check: a missing key, an empty key file, a key file with trailing spaces or a newline, and an unreachable endpoint each log one short plain error, never crash, never write the key into the repo, the logs or the exported `.json`/`.txt`, and leave rule-based emphasis exactly as before. The key with trailing whitespace is trimmed before use.
- AI emphasis off (the default): the plugin, runtime and headless app never touch the Groq path and no network call is made. The `AI emphasis (uses Groq) (default off)` toggle stays off in the `Look` tab until you tick it and press `Make AI marks`.
- `docs/TUESDAY-CHECK.md` now has a short section on clicking `Rooftop` on a real floor, `Painted` at distance and the AI emphasis toggle.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5912 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.161.2.md` in the zip and `INSTALL_1.161.1.md` kept in the old install notes as history.

## What changed in 1.161.1
- `Rooftop` signs now stand only on the floor: posts and feet sit flat on the floor, the letter faces stand upright at 90 degrees to it and face the player. `Rooftop` is never placed on a wall or in the air. If there is no valid floor spot near the player, that cue is skipped with one plain log line instead of forcing a spot.
- More detail: `Rooftop` now has one proper framed board per word with a steel border, visible posts with feet and base plates on the floor, lower cross-braces, small bolts and washers, and real board edge depth. `Industrial` gets steel backplate edge trims with side brackets and bolts. `Bracket` gets standoff sockets behind the tubes and arm edge trims. `Marquee` is unchanged.
- `Painted` texture mapping fixed: the chipped paint and worn blue stay in proportion on every letter and word, narrow or wide, with the same texel density and steady grain and no smearing.
- All six styles stay; none was dropped. `Neon` is still the default, F6 and the old look are unchanged, and normal flat-screen play is not busier.
- These changes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `5898 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.161.1.md` in the zip and `INSTALL_1.161.0.md` kept in the repository as history.

## What changed in 1.161.0
- `Painted` now follows the Blender model for every letter. The painted metal shell is the letter shape offset outward by 0.045 of the letter height, extruded with a small chamfer and a raised flat rim. The clean off-white plastic face is the original letter, recessed below the rim, so the painted rim shows around every letter.
- The outward offset works for every glyph in the font: straight, round and narrow letters, letters with holes and punctuation. The face keeps the original outline, holes stay open and nothing crosses itself or leaves the box.
- Painted triangles: `HELLO WORLD` 3378 Close / 2700 Mid / 1248 Far; the long line 9078 Close / 4400 Mid / 3268 Far. Other styles and `Neon` are unchanged.
- These changes are checked offline only. They were not viewed in the Unity game.
- `INSTALL_1.160.0.md` stays in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `5364 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.161.0.md` in the zip.


Lyrics are 3D signs fixed in the world around the player, in time with the song.

## What changed in 1.157.0
- Four new physical sign styles join the current Neon look: `Rooftop` is a steel scaffold sign with lattice bracing, legs, feet, rails, letter boards and bolts; `Industrial` is a set of deep channel letters with side walls, a trim lip, backplate, standoffs and a lit tube inside; `Marquee` is a vintage bulb sign with a metal can, painted rim and three rows of bulbs; `Bracket` is a thick glossy glass tube on a wall arm with clips, a transformer box and a cable. Each is real geometry with real depth, thickness, gaps and bevels, and each uses textures generated in code at startup (no downloads).
- Pick the style in the companion app beside `Word style` with the new `Sign style (default Neon):` list, or set the config key `Sign style (Neon, Rooftop, Industrial, Marquee or Bracket)` in section `4 - Look`, or use the control key `sign_style`. `Neon` stays the default and the current look does not change until another style is chosen. A bad or missing value falls back to `Neon`, and `F6` keeps the old look.
- Every style keeps the same placement box, timing, emphasis words, most recent colour and wrap. Emphasis and colour tint the letter faces or tubes as makes sense for that style.
- These sign styles are built on top of the 1.156.4 fixes listed below. These new styles are checked offline only and were not viewed in the Unity game.
- Full offline suite prints `5133 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.157.1.md` in the zip.


## What changed in 1.157.1
- A live sign style switch now leaves nothing of the old style behind. Every live sign stops drawing, the cached word meshes of the old style are destroyed, and the glyph caches are cleared. The shared textures stay in one bank and each material resets its texture slot on the next word.
- The current-word highlight now lights the right letters in every word of a sign-object style. Before this, only the first word of a line lit correctly.
- A sign style edit in the config file or the BepInEx config manager now applies live mid song, the same way the companion app list `Sign style (default Neon):` and the control key `sign_style` do. The F6 word style cycle is unchanged.
- These fixes are checked offline only. They were not viewed in the Unity game.
- `INSTALL_1.157.0.md` stays in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `5133 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.157.1.md` in the zip.

## What changed in 1.156.45

- Install notes tidy: older `INSTALL_*.md` files moved to the old install notes with their file names and content unchanged. The repo top holds only the current `INSTALL_1.156.45.md`, and a short list named the past notes, newest first. Those old install notes are not kept in the public repo now.
- Release rule: the offline release check now fails if more than one `INSTALL_*.md` sits at the repo top.
- Release tag: `v1.156.45` points at the merged main commit, with `LiftoffLyrics-1.156.45.zip` as its only asset.
- No look change and no new player-visible feature.
- Full offline suite prints `5187 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.45.md`; `INSTALL_1.156.44.md` stays in the old install notes as history.

## What changed in 1.156.44

- Companion app and bridge check: `RoundOneOneFiveSix44Check` starts the real control app headless (the net8.0 build of the app project) and the real plugin `ControlBridge` in separate processes. It covers starting the app before the game, closing and restarting the game with no stale version, closing the app while the game runs with one plain log line, killing the app mid-write with partial temp cleanup, two app copies, and a final sweep for leftover processes, open handles and temp files.
- Fixed: a second app copy could fight the first and repeat a command. One instance lock per plugin folder now lets one copy run; the second shows one plain line and exits. The app writes a heartbeat file so closing it while the game runs logs one plain line, drops a leftover status after the game closes and waits for the new status after a quick restart. The bridge removes abandoned `.tmp` command files older than two seconds.
- No look change and no new player-visible feature.
- Full offline suite prints `5185 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.44.md`; `INSTALL_1.156.43.md` stays as history.

## What changed in 1.156.43

- Bug-fix round only. No new feature, no look change and no change to what you see in the game.
- Messy-library check: `RoundOneOneFiveSix43Check` builds 2000 songs in nested folders plus all the messy names, duplicate songs, malformed lyric files, a mismatched `.emph.txt` and a fake `.mp3`. It proves each case scans and plays with its own lyric, offset and emphasis.
- Fixed: nested music folders were invisible. `LocalPlaylists.ScanFolder` and `SongCatalog.ScanFolder` read only the top level of `Music`. Before the fix the 2000-song nested fixture returned 0 songs in 0 ms; after the fix both scans find all 2017 audio-extension files (2000 regular + 16 special + 1 fake). On the check machine the playlist scan took 4 to 18 ms and the catalog scan took 30 to 108 ms across runs. A subfolder that cannot be read is skipped with one plain note and folder links are skipped so a loop cannot hang.
- Fixed: a leading track number like `01. ` was kept in the match name, so `01. Song (feat. X) [Official].mp3` did not match `Song.lrc`. The track number is now ignored for matching, and a title at the end of a longer file name is a contained match, so the exact `Song.lrc` wins over `Other Song.lrc` ties.
- Fixed: a `.emph.txt` file beside lyrics was listed as a lyric file. The lyric library now ignores `.emph.txt`; the `.emph.json` still marks only its own song, and a mismatched `.emph.txt` changes nothing.
- Left alone because they already worked: unicode names and tags, names over 200 characters, spaces, dots and brackets, apostrophes and `%`, no tags, title only, two songs with the same title and artist (offsets kept per length), a duplicate copy in two folders, BOM and no BOM, CRLF and LF, mixed word and line timings, blank lines, a backwards timestamp, a duplicate timestamp, a 450-character line and a non-audio `.mp3`. The fake file stays listed with `--:--`; on play it logs one plain `Music: could not read ...` line and stops without a crash (source-verified; Unity playback was not run headless).
- The scan does not repeat per frame: it runs once at start and only on an explicit rescan or next-song action; the per-frame step polls at 0.5 s or slower and never scans. 1200 idle frames add 0 scans.
- Full offline suite prints `5175 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.43.md`; `INSTALL_1.156.42.md` stays as history.

## What changed in 1.156.42

- Handover round only. No new feature, no look change and no change to what you see in the game.
- Fresh-install proof: `RoundOneOneFiveSix42Check` unpacks the real 29-entry release zip into an empty game folder and runs the real startup pieces without Unity. The exact unpack has the six plugin files and one shipped sample lyric, with no Music, config, logs, control or report. A second run removes the sample lyric for the stated no-music, no-lyrics, no-config start. Both start cleanly, create the needed folders and files once and write one start log line. 20 s of empty idle frames (1200 frames at 60 fps) gives 10 report writes, 20 report refreshes, 40 control status builds, 1 log line, 1 music scan and 1 library refresh. Adding one song and one matching lyric file is picked up and plays through line 1 then line 2.
- Flaky check hunt: the full offline suite ran three times in a row with the final zip present. All three runs passed with `5152 checks, 0 failed.` No check failed once and passed later, so no flaky check or intermittent bug was found.
- `docs/TUESDAY-CHECK.md` is the short plain handover sheet: the zip, the exact folder, how to start, ten checks and what to send back. It is in the source tree, not the zip; the zip stays at 29 entries.
- Full offline suite prints `5152 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.42.md`; `INSTALL_1.156.41.md` stays as history.

## What changed in 1.156.41

- Bug-fix round only. No new feature, no look change and no change to what you see in the game.
- Long-session proof: the headless `RoundOneOneFiveSix41Check` soak plays 3 h 15 min (353,010 frames at 30 fps) across 98 songs and 97 song changes. It reloads the same song, plays `.emph` songs and a no-lyrics song, hits a failed fetch through a local fake server, and applies a real control command every 3 simulated minutes. It reports the trend every simulated 15 minutes in `testout/long-soak-1.156.41.txt`.
- Fixed leak: the background file writer thread and the log writer thread stayed alive after the mod unloaded. Both now stop, flush and join on shutdown, and an old log file sink is closed before a new one replaces it. The control command cleanup no longer keeps every deleted command path in memory.
- No steady rise across song changes in managed memory, created/live materials and textures, open file handles, background threads or timers. The only total file-handle rise is the one-time CLR assembly load on the first HTTP lookup (46 to 66 in the isolated soak); it is flat afterwards and ends within 2 descriptors of the entry value. No soak or plugin file stays open at any report.
- After unload: no LiftoffLyrics thread, timer, watcher, soak/plugin file handle or temp file remains. The lyric fetch worker is the one intentional exception: a request already running when you quit finishes within its 5 s limit and exits on its own, so quitting never freezes.
- Offline checks also prove background report writes run off the game thread, unchanged `LyricOffsets.txt` and `nowplaying.txt` are not re-read, local lyric files load once per song change, failed lookups do not repeat HTTP calls after the first cycle, HTTP work runs only on the background worker, and all polling timers keep their stated intervals.
- Offline `RoundOneOneFiveSix41Check` proves these items. Full offline suite prints `5145 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`) with `INSTALL_1.156.41.md`; `INSTALL_1.156.40.md` stays as history.

## What changed in 1.156.40

- Bug-fix round for 1.156.39 only. No new feature, no look change and no change to what you see in the game.
- Mixed install: the mod now uses control protocol 2. An older or unknown protocol from a mixed pair (`LiftoffLyricsControl.exe` or `LiftoffLyrics.dll` from another release) is rejected before any setting or `.emph` file changes. The plugin log and the app footer each give one plain message with the plugin and app versions. New commands also state the app version.
- App version warning: the control app shows the plugin version and its own version side by side. If they differ, the version line says `VERSION MISMATCH` and the footer says plainly: `Version mismatch: plugin is ..., app is .... Use one release for both.`
- Old leftovers: an old or unknown `MediaWatcher.ps1` is not started, and an old `nowplaying.txt` without the current watcher marker is ignored, never trusted. `INSTALL.bat` backs up and removes old helpers, DLLs, EXEs, temp or partial files and leftover sync scripts from the plugin folder, while keeping user files and folders.
- Old `SourceCheck.exe`: `Verify.bat` checks the installed `SourceCheck.exe` version and the version line in `sourcecheck.txt`. An old report is not trusted as a PASS.
- Offline `RoundOneOneFiveSix40Check` proves these items. Full offline suite prints `5112 checks, 0 failed.` The real Groq run passes. The zip has 29 entries (`RELEASE-FILES.txt`).
- Release zip: each of the 29 entries is checked in the unpacked folder, the plugin DLL matches the built Release DLL by SHA-256 hash, and no `.key` file, dev-only file or test output is present. `INSTALL_1.156.40.md` is in the zip; `INSTALL_1.156.39.md` stays in the repository as history.

## What changed in 1.156.39

- Bug-fix round for 1.156.38 only. No new feature, no look change and no change to what you see in the game.
- Upgrade over an old install: old `Cache`, `Songs` and `Lyrics` folders, old `.emph` files and old cache names move once on the first start into `lyrics` and `Music`. Identical duplicate music is removed, different files with the same name are kept with a `.legacy-2` suffix, and no lyric is deleted. `LyricOffsets.txt`, `Songs.txt`, `logs`, `control`, `BepInEx\config` and music are kept.
- Backup rule: a same-day install never overwrites an earlier backup (it gets `-2`, `-3` and so on). After a good Verify the installer keeps the newest 5 backup folders and removes older dated ones, always keeping the backup from the current run.
- Write faults: a read-only plugin folder, a full disk or a locked log file fails fast without stalling the game or crashing the app. The log writes one plain line and the game keeps playing.
- The companion app checks the real game process on every poll, so a closed or crashed game no longer leaves a stale "Game running" state. A failed config write is reported as "Setting not saved" instead of looking saved.
- Half-written files: a half-written `com.freebuff.liftofflyrics.cfg` is replaced by the last good copy `com.freebuff.liftofflyrics.cfg.good`, the damaged file is kept as `.bad-<time>`, and the log says so. A half-written control command is ignored with one log line and changes no setting.
- `INSTALL_1.156.39.md` gives non-coder step-by-step install and upgrade steps, exact paths, the backup rule and the checks to do when the game does not show the mod.
- Offline `RoundOneOneFiveSix39Check` proves the six items. Full offline suite prints `5096 checks, 0 failed.` The real Groq run still passes. The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.39.md` in the zip and `INSTALL_1.156.38.md` kept in the repository as history.

## What changed in 1.156.38

- Bug-fix round for 1.156.37 only. No new feature, no look change and no change to what you see in the game.
- Cache and `.emph` file names: Windows reserved names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`-`COM9`, `LPT1`-`LPT9`) and names ending in a dot or space now get a safe name with a short stable hash. The same file is found again on the next load, and a reserved or empty `.emph` path uses the same fallback in the mod and the app.
- Empty or whitespace-only title or artist: no more `.lrc` or `.emph.json` file. Two different songs cannot share or overwrite one cache file.
- A truncated UTF-8 lyric cache is now rejected and fetched again instead of being read as Latin-1 text. A half-read cache no longer shows wrong letters or a wrong line; an early truncated cache is replaced by a fresh good set.
- A slash or underscore inside a title or artist (`AC/DC`, `Hello_World`) stays literal on screen and in the companion app. Other separators (`|`, `~`, en dash) still clean as before.
- Two titles by the same artist that clean to the same key (`Hello!` and `Hello?`, `Hello` and `Hello.`, `Hello_World` and `Hello - World`) get separate cache and `.emph` files and no longer overwrite each other.
- Offline `EmphasisFileCheck` adds checks for these cases. Full offline suite prints `5067 checks, 0 failed.` The real Groq run still passes. The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.38.md` in the zip and `INSTALL_1.156.37.md` kept in the repository as history.

## What changed in 1.156.37

- Bug-fix round for 1.156.36 only. No new feature, no look change and no change to what you see in the game.
- Warm word build: each Neon word reserves its final mesh buffers once before the glyph loop, so a warm build no longer reallocates and copies the mesh for every letter. Allocations for a 5-letter word fall from 578/715/973 KB to 278/318/375 KB at Low/Normal/High, and the geometry is unchanged.
- The warm word build check now measures a fixed memory fill as well as CPU on the shared test machine and retries the timed body up to five times with a fresh calibration, 0.4 s apart. The true limits (0.15 / 0.25 / 0.30 ms, 0.30 ms enforced) are unchanged. On a quiet machine the check reports about 0.06 to 0.08 ms per word.
- AI emphasis marks: the app and the mod now use the same 5% song cap (floor, minimum one mark for a song with words), the same 512-character line cap, 64-character word cap and HTML entity decoding. A mark the app accepts can no longer be rejected when the `.emph.json` loads.
- A song title with a slash and a one-letter part (for example `I/O`) no longer replaces the artist in the cache file name or song key. Cache and `.emph` names for slashes, colons, quotes, non-ASCII letters and leading or trailing spaces stay safe, and a truncated `.emph.json` falls back to rule-based emphasis.
- Offline `EmphasisFileCheck` adds checks for the cap match, long line and entity alignment, special names and a truncated `.emph.json`. The real Groq run still passes. Full offline suite prints `5061 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.37.md` in the zip and `INSTALL_1.156.36.md` kept in the repository as history.

## What changed in 1.156.36

- Bug-fix round for the emphasis system from 1.156.35 only. No new feature, no change to how any effect looks, and the old `accent` and `strong` look is unchanged.
- `.emph.json` loading is stricter: an empty file, bad JSON, wrong version, line or word out of range, duplicate word, unknown effect, effect name with wrong case or spaces, hue that is not a number or out of range, or `text` that does not match the lyric word skips that entry and uses rule-based emphasis at that word. The song never fails or stalls.
- The companion app reads the key only from `%APPDATA%\LiftoffLyrics\groq.key`. A missing key gives one clear message and no crash. The key is never written to a log, status file, repo file or exported emphasis file.
- The app and the mod share one line and word index reader for LRC files (word tags, line timing, multiple timestamps, offset and marker groups), so a mark lands on the intended word. A line-timed mark with copied word times is accepted too.
- `size_swell` keeps its pre-placement height and scales around the word's own centre. Every effect path changes colour and alpha only; words never move, rotate or resize on screen.
- Per-frame cost: an unmarked word returns at the first check; a marked word parses no colour and allocates no string or object per frame. The material colour path caches its callback.
- `.emph.txt` and `.emph.json` use one shared writer, so they match entry for entry, including a song with zero marks. Pressing `Make AI marks` twice makes one call and does not touch the saved file; a failed call leaves an existing marks file untouched.
- Offline `EmphasisFileCheck` adds checks for all of these. The offline suite prints `5058 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.36.md` in the zip and `INSTALL_1.156.35.md` kept in the repository as history.

## What changed in 1.156.35

- Full emphasis system with a named effect set. The old `accent` and `strong` look stays exactly as it was, and words never move once placed.
- Effects: `accent`, `strong`, `glow`, `dim`, `colour` (a chosen hue), `pulse`, `flicker`, `bright_tube`, `outline`, and `size_swell`. Every effect changes the word through the existing PaintPatch and NeonSign materials; there are no per-word new materials and no extra cost for a word with no effect.
- Each song can have `Artist - Song.emph.json` beside the lyrics, with one entry per marked word: line, word, time, effect and a short reason. `Artist - Song.emph.txt` is the same list as one readable line per word.
- The mod loads the `.emph.json` at song start. If the file is missing, is wrong, or has a bad entry, it skips that entry and keeps the rule-based emphasis. A bad file never stops the song.
- The new setting `AI emphasis (uses Groq)` is off by default. In the companion app, turn it on and press `Make AI marks`: the app reads the numbered words, calls Groq `openai/gpt-oss-20b` with a strict JSON schema, validates every mark and writes both files. It makes one call per new song and reuses the saved file after that. The plugin never calls the network.
- Key: the workspace test uses the `Groq_Key` environment variable. On Windows, create `%APPDATA%\LiftoffLyrics\groq.key` with only the key inside. The key never goes in the repo, `Settings.cfg`, logs, cache files, error text or `RELEASE-FILES`; `*.key` and `groq.key` are in `.gitignore`.
- Offline `EmphasisFileCheck` covers effect names, JSON/text export, bad-entry fallback, missing and wrong files, AI validation, prompt and key safety, and prints the effect of each word. The offline suite prints `5035 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.35.md` in the zip and `INSTALL_1.156.34.md` kept in the repository as history.
- Real Groq proof on word-timed lyric files for Golden Brown (The Stranglers), Creep (Radiohead) and Feel Good Inc (Gorillaz) is in `testout/real-1.156.35/` (not shipped). Golden Brown had no word-sync record, so its word times were derived from the LRCLIB line start and end times by syllable share.

## What changed in 1.156.34

- Random flat-screen hitches: short heavy main-thread jobs now do less work at the wrong moment. Look, placement, timing and feel are unchanged, and nothing is switched on by default.
- Surface scan raycasts are cached per collider and per exact ray, and repeated renderer lookups are cached. Placements match 1.156.33 for the same input.
- Level load keeps the glyph and word caches, destroys only scene objects, and warms glyphs after the reset.
- Song start moves lyric cache writes, prediction saves, report writes and log sink writes to one background writer. The lyric folder scan and unchanged lyric file checks are cached.
- Docked HUD words skip occlusion checks, already full words skip mesh rebuilds, and dock and fade words no longer write a log line each.
- Scene lights refresh only on level change; control and media folder polls run less often; the window-title fallback stays rare.
- Offline `HitchPassCheck` covers placement parity with 1.156.33 and the new background write and cache rules. Full offline suite prints `5006 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.34.md` in the zip and `INSTALL_1.156.33.md` kept in the repository as history.

## What changed in 1.156.33

- Flat-screen gameplay pass over placement, wrap, HUD docking and gap fill, per-song look and presets, midair gates and the on-screen line, keys, docs and the companion app.
- Near air fallback now always respects the configured minimum and maximum placement distance, even with a high minimum or close backup slots.
- A wrapped continuation row moves its surface point with its centre, so hit tests, occlusion and the curve centre stay on that row.
- The on-screen line height preference picks the top band when set in the upper half and the bottom band when set in the lower half, still inside the safe area and clear of the HUD.
- The companion app style list and parser now accept `Off`, and a rejected style name names `Off` in the error. The core default style name is `LED`, the same as the protocol and settings default.
- The companion app now has the `Diagnostic log` switch, sends `diagnostic_log`, and the mod runs the same 120 s session as F2 and reports its live state back.
- The dead surface-turn setting is no longer offered as a live app switch. Config and `SETTINGS.md` say it is a legacy no-effect key; old configs still load it.
- `SETTINGS.md` says `On-screen lyrics at start` really starts the on-screen line hidden or shown, matching the runtime.
- Offline `FlatGameplayPassCheck` covers each fix. Full offline suite prints `4997 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.33.md` in the zip and `INSTALL_1.156.32.md` kept in the repository as history.

## What changed in 1.156.32

- Extras pass for the two flight toggles: midair gates (Numpad 3) and on-screen lyrics (Numpad 2).
- Numpad 3 turns gates off at once and hides every gate mesh with no leftover mesh or collider; turning it back on continues from the same word instead of restarting or moving it.
- Midair gates follow the preset: a preset change updates gate size, distance and spacing for the next gate, and gates already placed stay where they were until the next cue.
- No gate has a collider. A gate box that touches a wall or doorway frame is skipped, and the words wait for a clear spot ahead.
- Each gate is built from the next words in line order; when the line changes its gates go at once, so no gate points at a word that has already gone.
- Numpad 2 turns the on-screen lyric line on again. It shows the same current word as the world text with the same palette, accent, recent-word and dim rules.
- The on-screen line stays inside the safe margin at every aspect ratio and keeps clear of the centre HUD area. Off destroys the line and leaves nothing on screen.
- Both toggles are saved, reloaded, reset with the defaults, and shown in F2, the control app, the status and the report.
- Offline `GateAndOsdPassCheck` covers each rule. Full offline suite prints `4989 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.32.md` in the zip and `INSTALL_1.156.31.md` kept in the repository as history.

## What changed in 1.156.31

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

## What changed in 1.156.30

- Fault tolerance pass. Look, placement rules, timing, styles, cue controls and saved keys are unchanged.
- Every frame step is guarded: a fault in placement, docking, the wall painter, gate words, the clock, the HUD, the diagnostic step or the frame meter is caught, logged once with the subsystem name, and the frame carries on.
- Three faults in a row turn only that subsystem off for the rest of the level. One plain line says so, the Numpad 5 panel opens, and the rest of the mod keeps working. A new level resets it.
- A failed frame clears every word it touched: wall words, gate words, Canvas words and the on-screen line, so no half-built, stuck or forever word is left behind.
- The log writes one line per new fault, not one per frame. When the same fault returns after the quiet window, the line names the repeat count.
- A fault in the companion app link is caught without stalling the game or the words, writes no backup file, and the next command recovers the link.
- A fault while loading a song or a lyric file leaves the previous song, track, word queue and clock usable. A song is never left half-loaded.
- Fault handling writes no file, keeps its error table capped at 128 keys, and stays fast under a burst of faults.
- Shutdown after any fault destroys every part inside its own catch, writes no shutdown fault file, and ends the log cleanly with `Liftoff Lyrics shutdown: complete.` and `Liftoff Lyrics shutdown finished cleanly.`
- The exact off message is: `Part '<subsystem>' failed 3 times in a row and is off for this level. The game and the other parts keep running. Last error: <reason>.`
- Offline `FaultTolerancePassCheck` covers each rule. Full offline suite prints `4973 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.30.md` in the zip and `INSTALL_1.156.29.md` kept in the repository as history.

## What changed in 1.156.29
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

## What changed in 1.156.28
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

## What changed in 1.156.27
- Test and proof tools pass. No look, placement rule, timing, style or saved key changed.
- F10 placement self-test screen shows the real measured numbers for the current view, measures again as the player turns or moves, and clears everything when closed.
- F9 placement debug overlay shows where the next words are planned before they land, then the landed spot of the nearest word, and leaves nothing behind when turned off.
- Numpad . demo proof now ends with one plain pass or fail line on screen and in `liftofflyrics-proof.txt`; it restarts clean on a fast second press and never changes saved settings.
- Numpad = cost meter says `no frames yet (words on)` or `no frames yet (words off)` before frames are counted; its average and worst match the report for the same meter.
- F7 first run report still works while the F10 screen is open and reads the same live style, lyric and song state as the F10 report.
- The F2 Debug tab lists every tool key once with the same name as the config key, and each control calls only its own handler.
- `docs/CONTROLS.md` and `SETTINGS.md` list each tool key once with the same name as the code uses.
- Offline `TestToolsPassCheck` covers each fix. Full offline suite prints `4940 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.27.md` in the zip and `INSTALL_1.156.26.md` kept in the repository as history.

## What changed in 1.156.26
- Docs and repo hygiene pass. No plugin behaviour, look, placement, timing or saved key changed.
- README stays a short player page with no display mention or changelog text. Older notes stay in CHANGELOG.md.
- Removed test output, generated previews, old duplicated guides, old audit reports and a fixture with full song lyrics from the repo.
- Removed hard-coded machine paths from scripts, tools and docs. Added .gitignore rules for generated proof, preview, benchmark and binary files.
- Current player docs, install steps and key table name 1.156.26. The sample lyric shows only current keys.
- Offline `RepoHygienePassCheck` guards README, removed duplicates, no full lyrics, no machine or cloud paths, and the 29-entry release list.
- Full offline suite prints `4934 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.26.md` in the zip and `INSTALL_1.156.25.md` kept in the repository as history.

## What changed in 1.156.25
- First-run pass: a fresh install with empty Music and lyrics loads with no error and shows one short in-game hint saying where songs and .lrc files go.
- With music but no lyric file, the game and log name the file looked for and the game runs normally. A song with no match tries artist and title, then title only, then lists the closest file names once in the log and on the app, never as a popup.
- First start of a song shows line one without any key press, and the F1 tap-the-beat hint shows once only.
- F2 and the control app show one short first-run line with what is loaded, the song count, the lyric file count and the one next step.
- The key table and app section list every keyboard and app control once, with no old key, and the app lists Off in its word style choices.
- No files stays quiet and cheap. Songs added while the game runs are picked up on the next song pick without a restart.
- Uninstall from a fresh install restores the game folder, removes installed files and backups, and keeps the Music and lyrics folders even when they are empty.
- Offline `FirstRunPassCheck` has one check for each of these eight rules. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4928 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.25.md` in the zip and `INSTALL_1.156.24.md` kept in the repository as history.

## What changed in 1.156.24
- Other styles look pass: Channel is a thin bright channel letter with a bright face, thin trim, dark return and back plate; LED is a dot-lit sign of real extruded modules over each glyph shape with open holes and dark returns; Block is a solid sign with a real face and edge depth; Metal is a solid sign with a brushed face and environment reflection; Off stays the plain old look with nothing from the new styles leaking in.
- Thickness and depth stay constant over every letter: Channel 0.06 cap, Block 0.08 cap, LED 0.03 cap, Metal 0.22 cap. Far sides use the same shading as Close, and detail drops Close to Mid to Far.
- Light: Channel and LED stay bright in a dark level; Block and Metal follow room light and stay dark on unlit sides; the current word gets a 1.25x material boost on the same mesh with no size jump; song palette, accent and recent-word colour land on every style.
- Every narrow letter I l i 1, hole letter O A B R 8 g e and the 187-letter line stay whole in every style.
- Offline `OtherStylesLookPassCheck` covers each rule and prints triangle counts per word (NOTE, cap 0.35 m): Channel Close 5334, Mid 3158, Far 654; LED Close 1760, Mid 900, Far 310; Block Close 3924, Mid 2188, Far 654; Metal Close 5244, Mid 3068, Far 654; Off Close 0, Mid 0, Far 0. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4920 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.24.md` in the zip and `INSTALL_1.156.23.md` kept in the repository as history.

## What to try in the headset (1.156.24)
- Press F6 to cycle Channel, LED, Block, Metal and Off in a level. Channel must read as a thin bright channel letter, LED as lit dot modules, Block as a solid sign with a real face and edge, Metal as brushed solid metal with reflections, and Off as the plain old look you approved.
- Go to a dark level: Channel and LED stay bright; Block and Metal stay dark on the sides away from the light instead of glowing flat.
- Look at a word from Close, Mid and Far: the style, shape and colour stay the same while detail drops; check narrow I l i 1, hole letters O A B R 8 g e and a long line for thin, flat, cut or broken spots.
- Try another song palette, an accent colour and a recent-word colour on each style: each must land on the sign, and the current word must read brighter without jumping size.

## What changed in 1.156.23
- Neon look pass: every letter is a thick round tube with a real glass wall and gas core, with a constant radius over each contour (3.2% of cap height). Narrow I l i 1, hole letters O A B R 8 g e and long lines all share the same tube.
- Gloss: each tube has a baked bright highlight line along its length and a dark side. The highlight turns with the word and does not swim or flip.
- Glow: the old silhouette glow is replaced by a soft band around the tube that starts at zero alpha at the outer edge, so there is no hard edge or square corner.
- Scene light: the Neon tube is lifted by the room light, so the unlit sides stay darker in a dark level instead of reading as self-lit flat colour.
- Bright word: the current word is 1.15x brighter on the core, with 1.30x halo alpha and 1.10x halo size, on the same tube mesh and radius with no size jump; the emphasis swell changes colour only.
- Close, Mid and Far keep the same tube radius, gloss and soft glow; only the tube sides drop (5, 4, 3). Song palette, accent and recent-word colour reach gas, outer glass, gloss and glow, and the glow keeps its hue at peak 0.90 instead of washing out to white.
- Offline `NeonLookPassCheck` covers each rule and prints Neon triangle counts per word at cap 0.35 m: NOTE Close 2240 tubes (plate 60, shadow 52, glow 448), Mid 1792 tubes (glow 448), Far 1344 tubes (glow 448). These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4912 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.23.md` in the zip and `INSTALL_1.156.22.md` kept in the repository as history.

## What to try in the headset (1.156.23)
- Play a song on Neon style. Look at a thick word from Close, Mid and Far: the tube, highlight line and soft glow must look the same at every distance.
- Turn your head and walk around a word: the highlight line stays on the front of each tube and does not swim or flip.
- Go to a dark level: the unlit sides of the tube must stay darker than the lit crest, and the glow must fade smoothly with no hard edge or square corner.
- Check a narrow word like `I l i 1`, a word with holes like `O A B R 8 g e` and a long line: no thin or flat spots.
- Watch the current word change: it must read brighter and thicker without jumping size.
- Try another song palette, an accent colour and a recent-word colour: each must show on the tube, gloss and glow, and the glow must stay coloured instead of white.

## What changed in 1.156.22
- Word timing pass: a line-only file spreads its words across the line by syllable weight, and the first word lands on the line time, not later; a file with word times uses them exactly.
- Mixed timing files use word times where present and the syllable spread on the same song's line-only lines.
- F1 tap and F3 align first line to now shift the whole song with word spacing kept; the shift is saved per song and reloaded.
- Playback at 0.5x, 1.25x and 2x keeps words on the real music, including after a rate change mid-song; no word fires twice or is skipped.
- The song clock never goes backwards inside a cue; small reported-position jitter does not re-fire a word or flicker the current word.
- Pause and resume holds the showing word, continues from the right place and does not replay an earlier word.
- Very short and very long lines keep an honest spread: a 2-word line does not lag and a 20-word line does not rush; split long-line pages keep word order and start page two only after page one.
- Offline `WordTimingPassCheck` covers each rule and measures the worst word firing error per playback rate: 0.5x 0.078 s, 1.25x 0.028 s, 2x 0.122 s (mid-song change included). These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4903 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.22.md` in the zip and `INSTALL_1.156.21.md` kept in the repository as history.

## What changed in 1.156.21
- Each letter keeps its own box with no stretching: narrow I, l, i and 1 stay narrow and W and M stay wide, and a long line wraps instead of being squeezed.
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

## What changed in 1.156.20
- A 2-hour play run with 20 songs keeps mesh, material, texture and GameObject counts flat from 5 minutes to 2 hours: meshes 500, materials 352, textures 3, game objects 79 at both points.
- A level change disposes the self-test objects, hides on-screen and Canvas text, and resets signs, gate words, workshop and conductor, so no old sign, word, HUD text or hidden object stays and the mod picks up in the new level.
- The song clock uses unscaled frame seconds, so pause, slow motion and time scale changes hold the words and clock without drift or a repeated word on resume.
- A focus loss or pause drops the first frame back instead of catching up, so words do not arrive in a late burst.
- A headset or display camera swap drops the stale camera and HUD pose; the flat panel stays off in stereo, so text returns with no double HUD or stuck head-lock.
- Closing and reopening the control app keeps commands working both ways, and no old command runs twice.
- Plugin shutdown stops the control status writer thread and destroys the control window textures along with all other objects; a later level load works.
- Ten fast song skips in a row each start cleanly with no stuck sign, repeated cue or growing queue.
- Offline `SessionRecoveryPassCheck` covers each defect with its own check. These fixes are checked offline only; they were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4859 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.20.md` in the zip and `INSTALL_1.156.19.md` kept in the repository as history.

## What changed in 1.156.19
- Every setting has a saved config key and loads back the same after a restart: style, palette, accent, recent-word colour, emphasis, words per cue, max characters per cue, word stay time, timing memory, offset and log level.
- A setting changed in the game shows in F2 and the control app, and a change in F2 or the app shows in the game on the next cue without a restart.
- Config saves keep only real settings: unknown or removed keys are dropped, missing keys get the default, and an out-of-range value is clamped with one log line. Old configs keep their known values.
- A corrupt config starts on defaults, keeps the bad file as a `.bad` copy and logs it.
- A read-only or locked config keeps changes in memory for the session, logs that it cannot save and never crashes.
- Reset all settings to defaults works from F2 and the app and resets every key.
- Two app copies or the game and the app writing at once use unique temporary files and atomic replace, so the last write wins cleanly.
- Per-song offsets and the song list keep their content across a restart; a song removed from the folder is dropped quietly.
- Offline `SettingsPersistencePassCheck` covers each defect with one check.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4842 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.19.md` in the zip and `INSTALL_1.156.18.md` kept in the repository as history.

## What changed in 1.156.18
- F10 writes `logs\report.txt` with the mod version, BepInEx version, game version, platform and headset state, music source and state, song name, lyric file name, style, playback rate, offset, placed word count, frame rate average and the last 200 log lines.
- The report removes the Windows user name, full folder paths, Steam id, IP address and headset serial. Song and lyric names stay as file names only, not full paths.
- The report stays about 64 KB at most. It keeps at most the last 200 log lines, drops the oldest lines first, and caps a huge log before rendering so a huge log never stalls the frame.
- F10 with a missing logs folder creates it. A locked or read-only `logs\report.txt` or a blocked logs folder returns a short error, logs what failed and what the player can do, and never crashes or stalls.
- The mod log `logs\LiftoffLyrics.log` is capped at 256 KB and rolls to one old copy, `logs\LiftoffLyrics.log.old`.
- Normal play logs one start line and errors (warnings stay for real problems). A diagnostic session adds detail without a rebuild: use the F2 `Diagnostic log` switch or set `Diagnostic log = true` in the config; it turns itself off after 120 seconds.
- The app and F2 report hints now both say F10 writes `logs\report.txt`; the earlier false Numpad Enter report step stays gone.
- Player-facing error messages now say what failed and what the player can do, and never show a stack trace in the player window.
- Offline `LogReportPassCheck` covers all eight items with one check per defect.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4830 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.18.md` in the zip and `INSTALL_1.156.17.md` kept in the repository as history.

## What changed in 1.156.17
- A pooled sign clears its old emphasis on hide and first show, so a style switch during a swell restarts the swell cleanly and never leaves a letter stuck large.
- A style switch keeps the palette position, the set song colour, the accent colour and the recent-word colour. It never wipes or restarts the colour that is set.
- A style change retires every wall piece and gate, hides both signs and roots in the same frame, and resets the word window. Old signs, old colours and doubled words never stay on screen.
- Offline style-switch checks cover every sign style on narrow letters `I l i 1`, hole letters `O A B R 8 g e` and the long line; colours and emphasis; fit box and left-to-right wrap; Close, Mid and Far LOD size stability; the old F6 cycle; and 50 switches on one phrase with bounded materials and meshes.
- 50 style switches on one phrase keep 10 materials and 5 cached word meshes (9 cached Unity meshes; 10 Unity meshes with the lit LED word), with no new glyph builds after warm-up and no leak.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in a Unity game.
- Full offline suite prints `4805 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.17.md` in the zip and `INSTALL_1.156.16.md` kept in the repository as history.

## What changed in 1.156.16
- A missing music file, lyric folder, music folder or lyric file now names the missing file or folder in the log and keeps the mod running. Music loading never opens an error dialog.
- Bad lyric text now loads what it can and logs what it skipped: reversed times, empty lines and blocks, malformed time tags, lines past `[length:]`, stray tags such as `[ar:...]`, BOM and CRLF text, and one huge line shortened safely. A clean lyric file saved as `.lrc` with no time stamps now loads as plain lines.
- SRT files now skip and log empty cue blocks and malformed cue times while the good cues load.
- A 10-minute song and a 400-character line load without a slow hang, and the clock keeps up at the end of the song.
- A lyric file that cannot be opened or read is named and skipped while the other lyric files and songs still load.
- A song that stops or ends mid-line now trims later words on the shifted clock, including when no player position is present, and keeps the last line showing.
- Offline loading-pass checks cover missing and unreadable files, bad lyric text, plain fallback, SRT skips, long songs and lines, word timing and offsets, song switching and mid-line stops.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in the Unity game.
- Full offline suite prints `4794 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.16.md` in the zip and `INSTALL_1.156.15.md` kept in the repository as history.

## What changed in 1.156.15
- Normal placement now uses the same near comfort guard as Tricks placement. A word is not placed if its whole rectangle is closer than 0.50 m to either eye or clips the near plane.
- Every docked HUD word now uses one fixed world point at 2.0 m depth from the head camera axes. Both eyes see the same world point, and the flat view uses the same point.
- Docked HUD words are re-posed on the camera pre-cull callback after the headset pose, so the HUD does not lag or jitter when you turn or lean.
- A dock fly-in stays in front of the face for the whole slide when the head turns. The old world start is pulled forward to the near comfort depth instead of crossing through the head.
- The frame reveal loop reads a cached full-phrase length instead of building a substring for every live word every frame.
- A full three-word phrase keeps 2 draw calls in LED and 8 in Neon at Close, Mid and Far LOD.
- Offline display checks cover the comfort clearance in all modes, fixed stereo HUD depth, pre-cull head-lock, head-safe fly-in, allocation-free reveal, single world transform, flat view isolation and draw call counts.
- These fixes are checked offline only. They were not run in a headset or viewed in the game.
- Full offline suite prints `4775 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.15.md` in the zip and `INSTALL_1.156.14.md` kept in the repository as history.

## What changed in 1.156.14
- A clean install now makes the Music and lyrics folders only when they are missing. Existing folders and files are kept.
- Install now stops before any change if BepInEx is missing or not version 5.4, and says to get BepInEx 5.4.23.3 from the official release page. It also prints the BepInEx version when the check passes.
- Install and uninstall now name the file or folder in read-only and locked-file errors and say what to do. A failed install write check now removes its backup folder and empty new folders, so the game folder stays usable.
- Uninstall now checks every file and folder it will restore or remove before it starts, so a locked or read-only file stops it with no half-uninstall and keeps the backup folders for another try.
- The control app window title now shows the version, and the game start log line shows 1.156.14.
- Offline install and upgrade checks cover the clean folders, upgrade backup before replace, backup contents, uninstall scope and control app guard, BepInEx version gate, target error text, uninstall preflight, and version in log and title.
- These fixes are checked offline only. They were not run in Windows PowerShell or viewed in the game.
- Full offline suite prints `4767 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.14.md` in the zip and `INSTALL_1.156.13.md` kept in the repository as history.

## What changed in 1.156.13
- A shrunk long word at the start of the HUD line now anchors the wrapped rows by its real height, so the lowest row stays inside the safe margin instead of sitting under the edge.
- HUD trim now checks the song clock and never fades out the docked phrase that holds the word being sung.
- A word that is too far away or too small on screen now docks to the HUD instead of shrinking to a dot. A readable word stays in the world.
- Docked text now keeps the same palette colour, accent colour, recent-word colour and emphasis swell rules as world text, including text-look changes after docking.
- Offline HUD docking checks cover the safe margin, sung-word trim protection, distant and tiny docking, docked look rules, and the dock latch at 10 and 90 fps at 0.5x and 2x playback.
- A 4-6 word cue hidden as one piece has more words than the 3-word HUD limit and is not split for the HUD; that risky case was skipped.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4759 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.13.md` in the zip and `INSTALL_1.156.12.md` kept in the repository as history.

## What changed in 1.156.12
- The F2 control window now fits a tiny or high-DPI screen: narrow layout, wrapped text, stacked buttons, a short Close button and readable key hints. The card scrolls to the end.
- The F2 window now has buttons for word style, the accent colour, tap the beat, the song list, timing memory, words per cue, max characters per cue and word stay time. The line colour button no longer clears placed words.
- The companion app now has Tap the beat, Song list, a Cues tab with timing memory, words per cue, max characters per cue and word stay time, and matching status values.
- Bad number box input in the companion app is refused with a clear short message. Command files now use the process id and a unique suffix, so two app copies and fast clicks cannot collide. The Open report note now says F10 writes logs\report.txt.
- Offline control UI checks cover the narrow layout, the new controls, number input and command names.
- These fixes are checked offline only. They were not viewed in the Windows app or the Unity game.
- Full offline suite prints `4754 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.12.md` in the zip and `INSTALL_1.156.11.md` kept in the repository as history.

## What changed in 1.156.11
- A chorus phrase now checks for a wall or floor between you and the phrase. If the spot 4.5 m or 6 m ahead is blocked, it tries the next spot or falls back to normal word placement instead of drawing inside geometry.
- The far-wall rescue after the first word of a line now keeps the line origin and anchor. Only the first word of a line can rescue to a far building; later words stay with the line instead of jumping to another wall or far outside the line area. A forced or rescue placement no longer moves the line origin.
- Every cue, including phrase pages and single words, now fixes the line origin at its first placed piece, and phrase page spots outside the line area are refused. Before, phrase cues never set a line origin, so a line could drift beyond 4 m from its first words.
- Offline placement-limit checks use fake rooms: a wall blocks a chorus phrase while open air and a back wall allow it; a first word rescues to a 250 m wall while a later word with a line origin gets no far rescue; and a new-column page spot 10 m outside the line origin is refused while a normal new column is allowed.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4743 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.11.md` in the zip and `INSTALL_1.156.10.md` kept in the repository as history.

## What changed in 1.156.10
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

## What changed in 1.156.9
- The lyric clock now runs at the player's playback rate (0.5x, 1.25x, 2x and the other supported speeds) instead of always 1x, so words stay on the beat between reports and no longer lag then catch up.
- lrcmux word-sync times keep their millisecond digits in the enhanced LRC cache instead of being rounded to hundredths, so word starts within the same 10 ms no longer move early or late.
- When a song stops or ends mid-cue, only the words already due stay queued. Later cues and later lines from the lyric file can no longer fire after the audio has ended.
- Offline clock-series checks drive the clock with fake player position series: enhanced LRC against line fallback, cue boundaries, milliseconds, browser-tab play/pause/seek, jumps and stalls, song switch mid-line, end mid-cue, pause/resume, very long and short songs, late or changed audio length, and the saved offset applied once per report.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4724 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.9.md` in the zip and `INSTALL_1.156.8.md` kept in the repository as history.

## What changed in 1.156.7
- The installer now checks that the package DLL and control app report the same version before it changes any file, and it compares both installed versions after the copy. A zip with mixed versions is refused with nothing changed.
- The packager now refuses to build a zip when the built plugin, control app or SourceCheck version does not match the plugin project version, so a stale build from an older version cannot be shipped.
- A read-only target folder or a locked target file is now caught before any mod file is replaced, so the install stops without a half-updated mix. A running control app now stops install and uninstall before any file changes.
- Read-only and permission failures now show the permission message instead of a raw .NET error.
- A second UNINSTALL.bat run now says Liftoff Lyrics is not installed instead of showing manual delete steps for a missing folder.
- These fixes are checked offline only. They were not run on Windows or viewed in the Unity game.
- Full offline suite prints `4691 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.7.md` in the zip and `INSTALL_1.156.6.md` kept in the repository as history.

## What changed in 1.156.6
- Changing the word style from the F2 control window now keeps the song's saved colour instead of clearing it from `Songs.txt`.
- Both halves of a split word now share one palette colour and the palette advances once for the whole word.
- A split word now keeps its Accent emphasis mark, so both halves keep the emphasis colour and swell.
- Word replacement no longer picks one half of a split word, so the other half of the old word cannot stay live on its own.
- A gate row count of 4, which the config check accepts, now reads to 4 instead of being silently cut to 3.
- These fixes are checked offline only. They were not viewed in the Unity game.
- Full offline suite prints `4685 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.6.md` in the zip and `INSTALL_1.156.5.md` kept in the repository as history.

## What changed in 1.156.5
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
- `INSTALL_1.156.4.md`, `INSTALL_1.156.3.md`, `INSTALL_1.156.2.md`, `INSTALL_1.156.1.md`, `INSTALL_1.156.0.md`, `INSTALL_1.155.0.md`, `INSTALL_1.154.0.md`, `INSTALL_1.153.0.md` and `INSTALL_1.148.0.md` stay in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `4680 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.5.md` in the zip.

## What changed in 1.156.4
- Cross-line old word replacement now allows a word exactly four places old, matching the single-line rule. A word three places old stays protected.
- A floor hit whose edge falls away near a step keeps the floor kind instead of curved, so a level view still blocks it.
- When the newest word starts fading or docking, it drops the most-recent colour at once.
- With the manual clock, a media stop at the track end finishes the last line and ends the song instead of freezing paused. Song end and ResetForNewSong also clear the media-position flag.
- Lines with the same timestamp keep the lyric file order, so bilingual pairs and equal-time lines stay in order.
- Tap targets include the first lines cue when several lines share a timestamp.
- These fixes are checked offline only. They were not viewed in the Unity game.
- `INSTALL_1.156.3.md`, `INSTALL_1.156.2.md`, `INSTALL_1.156.1.md`, `INSTALL_1.156.0.md`, `INSTALL_1.155.0.md`, `INSTALL_1.154.0.md`, `INSTALL_1.153.0.md` and `INSTALL_1.148.0.md` stay in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `4670 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.4.md` in the zip.

## What changed in 1.156.3
- A bad optional colour value in `status.txt` uses the safe default (on for emphasis, off for most recent colour) instead of turning emphasis off. Explicit on or off values still read as before.
- An online lyric cache file that has cache tags but no real lyric words is ignored and looked up again. A cache miss can replace it, while a lyric file that really has words is still never overwritten.
- The custom shader gradient colours are hex-checked like the line colours. A bad entry falls back to the shipped colour in the same slot, is reported, and is written back as valid hex.
- With direct media reading off, a stopped `MediaWatcher.ps1` process is started again on the next poll. Shutdown still kills and waits for the helper.
- Uninstall sorts backup folders by numeric timestamp and suffix, so `-10` is newer than `-2` instead of sorting names as text.
- These fixes are checked offline only and were not viewed in the Unity game.
- `INSTALL_1.156.2.md`, `INSTALL_1.156.1.md`, `INSTALL_1.156.0.md`, `INSTALL_1.155.0.md`, `INSTALL_1.154.0.md`, `INSTALL_1.153.0.md` and `INSTALL_1.148.0.md` stay in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `4664 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.3.md` in the zip.

## What changed in 1.156.2
- Turning emphasis colour back on restores the emphasis colour on words that are already placed and still on screen. Turning it off clears the old gold base and keeps the newest word colour. Letters stay in place and HUD words keep their old look. This fix is checked offline only, not yet viewed in game.
- Repeated hooks and repeated lines stay Accent only: they never give a strong signal or taller letters, and the unused `StrongHookScale` path is removed. The design doc, tests and code agree.
- `INSTALL_1.156.1.md`, `INSTALL_1.156.0.md`, `INSTALL_1.155.0.md`, `INSTALL_1.154.0.md`, `INSTALL_1.153.0.md` and `INSTALL_1.148.0.md` stay in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `4650 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.156.2.md` in the zip.

## What changed in 1.155.0
- Neon glow strength now applies once in the font neon path, so a Glow strength of 0.5 gives 0.5x glow and 2.0 gives 2x glow (before they gave 0.25x and about 4x). The default 1.0 look and the F6 styles are unchanged.
- Glow no longer dims with distance. The distance rule changes only the halo size, so far words keep full glow instead of 28% less, and near words get 1.30x size instead of 1.69x size and brightness.
- Font neon signs no longer create unused glow copy objects and materials (up to 7 of each per sign on High quality).
- Fades and light reads do less material work: duplicate colour writes are removed, the 0.25 s room-light read is spread over four frames, and an unchanged dim value is skipped.
- `INSTALL_1.154.0.md`, `INSTALL_1.153.0.md` and `INSTALL_1.148.0.md` stay in the repository as history. See `CHANGELOG.md` for the full list.
- Full offline suite prints `4573 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.155.0.md` in the zip.

## Round 29 bug hunt 16 fixes (1.141.0)
- **Restored tap with a failed look write:** a failed colour save for a song no longer makes its restored tap show as not saved.
- **Zero-offset status:** after a failed offset clear or save, the zero-shift status warns that an old saved offset may come back instead of saying `no offset saved`.
- **Player docs:** `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` state the `Remember timing per song` on/off rule for `F3` and the current error text.
- **Check scripts:** `scripts/check.ps1` and `scripts/proof.sh` follow the plugin version from the csproj and no longer expect 1.50.0.
- **Checks and release:** `Round29Check` adds 4 offline checks. Full suite prints `4356 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.141.0.md`.
- **Windows check:** see the Windows test sheet, section 50 (in the source tree only).

## Round 28 bug hunt 15 fixes (1.140.0)
- **StartNow status:** `StartNow` clears the aligned flag, and a zero live offset says when a saved offset is still in `LyricOffsets.txt` and will apply on the next play.
- **Restored tap per song:** `Songs.txt` saved-tap state is now per song, so another song's failed write or a failed bad-line rewrite no longer makes a restored tap show as not saved.
- **Config help:** the `Tap the beat` and `Align first line to now` config help states the `Remember timing per song` on/off rule and says `for this audio length`.
- **Checks and release:** `Round28Check` adds 3 offline checks. Full suite prints `4352 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.140.0.md`.
- **Windows check:** see the Windows test sheet, section 49 (in the source tree only).

## Round 27 bug hunt 14 fixes (1.139.0)
- **Failed offset clear:** a failed `LyricOffsets.txt` clear shows as unsaved and retries the write so Save and Reset can recover.
- **Failed tap clear:** `Songs.txt` remembers pending tap clears, so `Ctrl+F1`, nudge, reset, StartNow and Align retry the write until it succeeds.
- **Stale tap warning:** while a tap clear is pending, the app status and report warn that the old tap shift in `Songs.txt` may override the saved offset.
- **Numpad - error:** with no local song, `Numpad -` keeps the `Songs.txt` tap-clear error instead of showing the 0:00 success hint and log.
- **Restored tap status:** a tap shift loaded from `Songs.txt` starts as saved.
- **Align timing docs:** troubleshooting section 4, Quick start and `docs/CONTROLS.md` now say the `F3` align saves for this audio length only when `Remember timing per song` is on.
- **No-song colour:** a colour change with no song logs `live only; not saved` and not `for every song`.
- **Checks and release:** `Round27Check` adds 7 offline checks. Full suite prints `4349 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.139.0.md`.
- **Windows check:** see the Windows test sheet, section 48 (in the source tree only).

## Round 26 bug hunt 13 fixes (1.138.0)
- **StartNow with a negative offset:** in the no-media branch, `Numpad +` / `This song starts now` now clears the live offset and starts at 0:00, so line one is not skipped.
- **Remember timing off status:** after an `F3` align with timing memory off, the mod says the align was not saved, the hint says not saved, and the app says `Timing memory is off; aligned for this session only.` Save refuses with a timing-memory message instead of telling the player to press Save again.
- **Failed offset write:** a failed `LyricOffsets.txt` write stays in memory for the session, but the app and report no longer say `Saved for this recording.` They say not saved or `Not saved (could not save the offset).`
- **Look save status:** changing the colour says `saved for this song` only when `Songs.txt` was written. With timing memory off it says timing memory is off and live only; with a failed write it says live only and not saved.
- **Tap clear failure:** a failed tap clear in `Songs.txt` now shows `could not update Songs.txt; the old tap shift may come back` on nudge, reset, StartNow, Align and `Ctrl+F1`. It no longer says forgotten or saved.
- **Troubleshooting:** the offset limit message is `offset must be between -600.0 and 600.0 s`; `Numpad 9` clears the old value and `F3` or a nudge sets it again; and the `F3` align saves for this audio length when `Remember timing per song` is on, and applies live only when it is off.
- **Checks and release:** `Round26Check` adds 6 offline checks. Full suite prints `4342 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.138.0.md` in place of `INSTALL_1.137.0.md`.
- **Windows check:** see the Windows test sheet, section 47 (in the source tree only).

## Round 25 bug hunt 12 fixes (1.137.0)
- **StartNow:** `Numpad +` / `This song starts now` now starts line one now with a saved offset or tap shift in place. Tap sync is dropped first, and the offset shifts by the position minus the saved offset.
- **Nudge during tap sync:** a nudge while tap sync is active keeps the tap shift, moves the words one step from where they are, and saves the new value.
- **Remember timing off:** `Remember timing per song = off` now stops Align and `Save offset for this recording` from writing `LyricOffsets.txt`. Align still applies live and says it was not saved. Save refuses.
- **Tap sync status:** tap sync and the app say `saved for this song` / `Saved for this recording (tap sync).` only when `Songs.txt` was written. Otherwise they say the tap shift is live only.
- **Package batch:** `scripts/package.bat` now returns the `package.ps1` exit code, so a failed package exits with 1 instead of 0.
- **Troubleshooting:** the extra-intro step no longer tells the player to press `Numpad 9` right after `F3`; it says `Numpad 9` undoes it if needed.
- **Checks and release:** `Round25Check` adds 6 offline checks. Full suite prints `4336 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.137.0.md` in place of `INSTALL_1.136.0.md`.
- **Windows check:** see the Windows test sheet, section 46 (in the source tree only).

## Round 24 bug hunt 11 fixes (1.136.0)
- **Package script:** `scripts/package.ps1` now copies `LiftoffLyricsControl.exe` and ships exactly the 29 files in `RELEASE-FILES.txt`, with no dev or test files. A zip built with it installs and passes the release check.
- **Nudge saving:** a nudge after `StartNow` or `Numpad -` below 600 s saves the live offset again.
- **Save above 600 s:** `Save offset for this recording` after `StartNow` above 600 s is refused with `offset must be between -600.0 and 600.0 s`. What is saved and what the app reports agree.
- **Docs versions:** `docs/TROUBLESHOOTING.md` names the current plugin version, and all release docs said 1.136.0.
- **Checks and release:** `Round24Check` adds 5 offline checks and the release docs check adds 1. Full suite prints `4330 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.136.0.md` in place of `INSTALL_1.135.0.md`.
- **Windows check:** see the Windows test sheet, section 45 (in the source tree only).

## Round 23 bug hunt 10 fixes (1.135.0)
- **Dangling separators:** a bullet, middle dot or dash left at either end after noise removal is cleaned, so `Get Lucky • Official Video` becomes `Get Lucky`. A separator inside a real name such as `AC•DC` or `Beyoncé • Live` stays.
- **Edge profiles:** a capitalized headline such as `Today's News` is rejected. Real profiles such as `John A. Smith`, `Mr. Thomas`, `Thomas's Work Laptop` and `[Work]` are accepted, and earlier rejected cases still fail.
- **Song-first dots:** song-first Spotify titles split when the artist starts with `Official`, `Live`, `Lyrics` or `Audio`, while labels such as `Live at Wembley` or `Official Video` stay with the song.
- **StartNow and 600 s:** `This song starts now` past 600 s then one nudge moves by the step without clamping to 600 s, jumping the words or saving. A normal offset still clamps and saves at 600 s.
- **Checks and release:** `Round23Check` adds 4 offline checks. Full suite prints `4324 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.135.0.md` in place of `INSTALL_1.134.0.md`.
- **Windows check:** see the Windows test sheet, section 44 (in the source tree only).

## Round 22 bug hunt 9 fixes (1.134.0)
- **Numbered names and counters:** real names such as `(99) Problems`, `(100) Years` and `(24) Hours` keep their prefix after a play or pause mark and in Edge multi-tab windows. `(99+)` and unspaced `(100)` counters are removed, and lyric lookup tries both forms for a plain `(100) Song`.
- **Middle dots and bullets:** middle dots and bullets inside real names such as `Beyoncé • Live` and `AC•DC` stay in the name. Song-first `Song · Artist` forms still split, and labels such as `Live` stay with the song.
- **Edge profiles:** article-like punctuation segments are rejected; real profiles with `&`, `+`, a comma, a colon, apostrophes, brackets, periods or unspaced hyphens still parse.
- **Checks and release:** `Round22Check` adds 5 offline checks. Full suite prints `4320 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.134.0.md` in place of `INSTALL_1.133.0.md`.
- **Windows check:** see the Windows test sheet, section 43 (in the source tree only).

## Round 21 bug hunt 8 fixes (1.133.0)
- **Tab counter and real names:** a leading `(n)` tab counter is removed only when it is clearly a counter: before or after a play, pause or stop mark, with no space after it, or in a title with an Edge multi-tab tail. Real names such as `(1) Song` and `(12) Hits` keep their prefix. Play, pause and stop mark checks work with counters of any length.
- **Dashes and bullets:** en, em, figure and minus dashes, middle dots and bullets now split the artist and song name in browser and player titles.
- **Renamed Edge profiles:** profiles with an apostrophe, brackets, a period, an unspaced hyphen or a longer name now count as music tabs and parse correctly. Article titles with spaced hyphens or pipes and names over 64 characters are still rejected.
- **Checks and release:** `Round21Check` adds 3 offline checks. Full suite prints `4315 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.133.0.md` in place of `INSTALL_1.132.0.md`.
- **Windows check:** see the Windows test sheet, section 42 (in the source tree only).

## Round 20 bug hunt 7 fixes (1.132.0)
- **Edge window titles:** Edge windows with more than one tab (`and 1 more page`, `and 16 more pages`) and Edge windows with a renamed profile now count as music tabs and parse to the right artist and song. Plain non-music tabs are still rejected.
- **Chrome Incognito:** real `Google Chrome (Incognito)` music tabs now count as playing under the normal Chrome rules.
- **Numbered names:** only a short 1-2 digit tab counter followed by a space is removed. Real names such as `(1999) Song` and `(500) Days` keep their prefix, and play, pause and tab-counter rules still work.
- **Checks and release:** `Round20Check` adds 3 offline checks. Full suite prints `4312 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.132.0.md` in place of `INSTALL_1.131.0.md`.
- **Windows check:** see the Windows test sheet, section 41 (in the source tree only).

## Round 19 bug hunt 6 fixes (1.131.0)
- **Old-timing notice:** with a stale `control\old-timing-notice.txt` and a `control` folder that cannot be saved, the notice now shows once per app run instead of reopening on every poll.
- **Edge window titles:** real Edge titles with the zero-width space in the browser name, and `InPrivate` before the browser, count as music tabs for normal, profile and InPrivate windows. Playing titles start words; paused ones do not.
- **HUD trim:** the first surviving docked word now slides to its new slot after a trim instead of jumping, so the HUD stays smooth with `Words per cue` 1.
- **Tab counter:** a leading `(n)` tab counter is removed from the parsed artist and song name before lyric lookup and display.
- **Checks and release:** `Round19Check` adds 4 offline checks. Full suite prints `4309 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.131.0.md` in place of `INSTALL_1.130.0.md`.
- **Windows check:** see the Windows test sheet, section 40 (in the source tree only).

## Round 18 bug hunt 5 fixes (1.130.0)
- **Gate row order:** split gate cues read in lyric order when `Rows per column` is 1, 2 or 3; the left column fills before the right.
- **HUD trim and layout:** the earliest live docked cue fades out smoothly in place instead of popping away. The remaining HUD words re-lay out in lyric order with no gap or overlap.
- **Browser titles:** Chrome profile, Firefox private and Edge InPrivate music tabs count as playing; paused ones do not. Play, pause and stop symbols inside song names no longer misreport play state.
- **Docs and cleanup:** `INSTALL.txt` and this note list `Songs.txt` with kept files. README matches the old-timing notice memory (per timing-file change, with a once-per-run fallback when `control` is read-only).
- **Checks and release:** `Round18Check` adds 9 offline checks. Full suite prints `4305 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.130.0.md` in place of `INSTALL_1.129.0.md`.
- **Windows check:** see the Windows test sheet, section 39 (in the source tree only).

## Round 17 release-candidate consolidation (1.129.0)
- **Changelog and test sheet:** versions 1.118.0 to 1.129.0 each have one short plain-language note. `docs/TESTING.md` starts with one ordered Release check list for Windows.
- **Old-timing notice memory:** the app stores it in `control\old-timing-notice.txt`. If that folder is not writable, the notice shows once per app run and the app still works without an error.
- **Installer and uninstaller:** both keep `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` (including the notice memory) and BepInEx config. The end messages now name `Songs.txt` too.
- **Checks and release:** `Round17Check` adds 3 offline checks. Full suite prints `4295 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.129.0.md` in place of `INSTALL_1.128.0.md`.

## Round 16 bug hunt 4 fixes (1.128.0)
- **Window titles:** a paused regular YouTube tab does not count as playing; a playing regular YouTube tab needs its `▶` mark. Other pause glyphs are rejected. A playing foreground player beats a playing background browser. A news or article title with a site word is not a music tab.
- **HUD, replacement and fade:** the HUD keeps at most three live docked words in lyric order, and a 4-6 word cue is not docked as one piece. A cue at the end of the previous line can be replaced when old enough and free. Fade completes smoothly at low fps with a 1/3 per-frame cap and no freeze; fade-out uses its own span. Wide 4-6 word gate cues split across rows without stalling.
- **Docs and notice:** shipped docs match the current fade and play rules. The old-timing notice stays away until `LyricOffsets.txt` or `Songs.txt` changes.
- **Checks and release:** `Round16Check` adds 11 offline checks. Full suite prints `4292 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.128.0.md` in place of `INSTALL_1.127.0.md`.
- **Windows check:** see the Windows test sheet, section 38 (in the source tree only).

## Round 15 wording pass (1.127.0)
- **Short clear text:** plugin and app messages use plain words and consistent terms: `offset`, `HUD`, `saved timing`, `song picker`. The F3/offset text, lookup errors, key hints, settings rows, report hints and app labels are clearer and shorter.
- **One app error:** stale, corrupt or unreadable status files show one footer error, not the same error on the status line too. Missing plugin folder text shows once. F2 and the app show the offset without repeating the default beside it.
- **Labels and checks:** app timing group `Offset (this song)`, app HUD group `HUD`, settings row `Word size`, F2 `Line colour`. `Round15Check` adds 1 offline check. Full suite prints `4280 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.127.0.md` in place of `INSTALL_1.126.0.md`.
- **Windows check:** see the Windows test sheet, section 37 (in the source tree only).

## Round 14 upgrade path pass (1.126.0)
- **Upgrade and uninstall:** upgrade from 1.118.0 or 1.122.0 keeps `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and BepInEx config. Old shader files, root leftovers and stale docs are backed up and removed. Uninstall removes those old leftovers too and keeps the user files. `Songs.txt` is protected like `LyricOffsets.txt`.
- **Crash safety:** full, empty or cut `.tmp` files beside marked offsets or songs files do not change the real file or show the legacy notice. A failed save leaves the marked file intact.
- **App notice:** one short message on the first valid status when an unmarked file has entries. It says to press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again.
- **Checks and release:** `Round14Check` adds 4 offline checks. Full suite prints `4279 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.126.0.md` in place of `INSTALL_1.125.0.md`.
- **Windows check:** see the Windows test sheet, section 36 (in the source tree only).

## Round 13 bug-hunt fixes (1.125.0)
- **Old saved offsets and tap shifts:** `LyricOffsets.txt` and `Songs.txt` now write a `format 2` marker on save. Old files from 1.122.0 and earlier and files from 1.123.0/1.124.0 look the same, so values are left unchanged and never flipped. When an unmarked file with entries loads, the companion app shows a one-time notice. If an old value from 1.122.0 or earlier is wrong, it now moves words later, opposite of before; press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values from 1.123.0 or newer are correct.
- **Play state:** Chrome, Edge, Firefox, YouTube Music, Spotify and desktop player titles count as playing without a play mark; regular YouTube needs its play mark. A playing foreground player beats a playing background browser; a site word in a news or article title is not a music tab.
- **Cues and fade:** Words per cue 4 to 6 now gives 4-, 5- and 6-word cues. Characters per cue always applies. Fade in takes the configured `Fade in (s)` time at normal frame rates, with a 1/3 per-frame cap at very low frame rates and a 1.2 s default fade-out span.
- **HUD, replacement and docs:** the HUD dock limit counts words (at most three words from one line). Cross-line replacement uses line-relative word places and the old phrase's own word times. The align formula in `docs/CONTROLS.md` is corrected.
- **Checks and release:** `Round13Check` adds 10 offline checks. Full suite prints `4275 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.125.0.md` in place of `INSTALL_1.124.0.md`.
- **Windows check:** see the Windows test sheet, section 35 (in the source tree only).

## Round 12 end-to-end check (1.124.0)
- **Offset wording:** positive offsets, `[offset:+500]`, Numpad 8 and `later` move words later. Numpad 7 and `earlier` move words earlier. F3 align saves a positive offset for an extra intro. The plugin, app, config text and shipped docs agree.
- **Saved offsets from 1.122.0 and earlier:** older versions had the offset sign backwards. Existing `LyricOffsets.txt` lines are left unchanged, because old files and 1.123.0 or newer files look the same. A positive old saved value now moves words later, opposite of before. To fix an affected recording, press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values saved by 1.123.0 or newer are already correct.
- **3-word cues and layout:** a 10-word line, a one-word line and a line after a long gap show cues 3 + 3 + 3 + 1, 1, and 3 + 2. Wall rows and HUD wrap keep every word in order inside the margins with no overlap. A late gap word docks at its own time and all words stay in lyric order.
- **Clean package:** the zip unpacks cleanly in a fresh folder with all 29 manifest entries. Installer coverage and the uninstaller backup manifest are checked. Shipped docs do not tell the user to open files that are not in the zip.
- **Checks and release:** `Round12Check` adds 5 offline checks. Full suite prints `4265 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.124.0.md` in place of `INSTALL_1.123.0.md`.
- **Windows check:** see the Windows test sheet, section 34 (in the source tree only).

## Round 11 rules audit (1.123.0)
- **Cue groups:** the configured cue size is used again, default 3 words. A normal 7-word line is 3 + 3 + 1; a single word only when the line has one word left.
- **Offset sign:** positive, `[offset:+500]`, Numpad 8 and `later` all move words later; Numpad 7 and `earlier` move them earlier. Align saves a positive offset for an extra intro.
- **Paused startup and tabs:** a loaded but paused local song or a paused/idle browser or player window starts no song and no lookup. Other music-site titles count as playing unless they have a pause or stop mark; regular YouTube needs its play mark. A bad service reply (server error, HTML error page or empty body) is not cached as a 24 h miss.
- **Fade in:** wall and HUD words use the `Fade in (s)` setting, default 0.25 s, smoothly.
- **Replacement and HUD:** an old live word from the line before can be replaced when it is more than 3 words ago, and the old spot must be clear of other live words. A showing word behind or outside the view docks to the HUD. The 35% occlusion rule stays per word; HUD gap fill keeps earlier docked words and slides later ones only to keep lyric order.
- **Clean package:** the dead On-screen line menu item is gone, docs no longer promise an on-screen line, `SETTINGS.md` links only shipped docs, the developer design note does not ship, and `Install.ps1` counts `.vtt` files as existing lyrics.
- **Checks and release:** `Round11Check` adds 11 offline checks. Full suite prints `4260 checks, 0 failed.` Zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.123.0.md` in place of `INSTALL_1.122.0.md`.
- **Windows check:** see the Windows test sheet, section 33 (in the source tree only).

## Round 10 rules conformance (1.122.0)
- **Local music stops at the end:** after the first local song ends, nothing starts by itself. The next song waits for `Numpad -`, the song picker or the control app. Startup was already paused; first start and song end now have direct checks.
- **HUD occlusion boundary:** 35% hidden exactly never docks, including totals where binary rounding used to push the share over the limit. One sample over 35% docks. Two separately hidden words in one line dock in order with no gap.
- **Rules with new direct checks:** a far wall (20 m) or an already-full nearby wall is never picked over a nearby good wall; a replacement word copies the old spot pose and size and turns to face the player; a floor word on a 35-degree down look is upright, flat, faces the player and keeps one height.
- **No look or feature change:** word placement, HUD layout, replacement rule and approved look are unchanged.
- **Checks and release:** `Round10Check` adds 9 offline checks. Full suite prints `4248 checks, 0 failed.` Zip has 30 entries (`RELEASE-FILES.txt`), with `INSTALL_1.122.0.md` in place of `INSTALL_1.121.0.md`.
- **Windows check:** see the Windows test sheet, section 32 (in the source tree only).

## Round 9 bug hunt 2 (1.121.0)

This release checks all 13 findings from the 1.118.0 review against 1.120.0. The approved look, keys, offsets and lyrics are unchanged.

- **Manual lyric file:** a file chosen with `Numpad 6` is tied to the song it was chosen for. A new song does its own local or online lookup instead of showing the old file's words or skipping the lookup.
- **Backward clock step:** the control bridge no longer deletes new app commands as stale after a backward Windows clock step. Old commands from before game start stay ignored.
- **Title match:** the fuzzy and loose lookup tiers and word-sync use the same whole-title rule as exact matching, so `Hello` does not match `Hello Goodbye`. Radio-edit, live and typo matches still work.
- **Verify:** a missing `lyrics` folder is a PASS because the mod creates it on first start. A failed Desktop copy of `verify.txt` is a note, not an install FAIL, and the file stays in the game folder.
- **Quit during lookup:** quitting no longer waits up to 5.5 s for a background network request. The worker is a background thread and dies with the process.
- **On-screen overlay docs:** `SETTINGS.md`, `docs/CONTROLS.md`, `README.md`, the config text and the settings menu now agree that `Numpad 2` clears old HUD text and the old `On-screen lyrics at start` setting has no effect.
- **Checks and release:** `Round9Check` adds 7 offline checks. Full suite prints `4239 checks, 0 failed.` Zip has 30 entries (`RELEASE-FILES.txt`), with `INSTALL_1.121.0.md` in place of `INSTALL_1.120.0.md`.

## Round 8 player files (1.120.0)

This release audits the files a player on Windows runs: the media watcher, installer, uninstaller, Verify, SourceCheck and every player-facing message. The look, keys, offsets and lyrics are unchanged.

- **Safe watcher writes:** `MediaWatcher.ps1` writes `nowplaying.txt` to a flushed temp file and swaps it in with `File.Replace` (copy fallback). A reader never sees a half line while a title changes every second. Title, artist, album, source and state stay on one line: tabs and control characters become spaces, emoji stay whole, and long text is capped (1000 characters for title, 500 for artist, album and source). Browser window titles up to 2048 characters are read instead of skipped.
- **Installer and uninstaller paths:** folders are created with .NET `Directory.CreateDirectory` and files are replaced with `File.Replace` (copy fallback), so paths with spaces, brackets, OneDrive and non-English user names work. Running `INSTALL.bat` twice in a row is safe, and a manual plugin folder copy is backed up and replaced. A folder without write permission shows a short message telling you to close the game and run as administrator, or move the game to a folder you can write to. `INSTALL.bat`, `UNINSTALL.bat` and `Verify.bat` use `-ExecutionPolicy Bypass` and stay open.
- **Honest verify:** `Verify.bat` now fails when `sourcecheck.txt` has no `Result:` line instead of passing it. `SourceCheck.exe` saves its report through a flushed temp file and its PASS line says only what it checked.
- **Messages:** F2 and the app say `Saved for this recording`; the app shows `Status: waiting for the mod status file` without a duplicate footer error; a missing watcher helper says `the helper file is missing; reinstall the mod`.
- **Checks and release:** `Round8Check` adds 10 offline checks. Full suite prints `4232 checks, 0 failed.` Zip has 30 entries (`RELEASE-FILES.txt`), with `INSTALL_1.120.0.md` in place of `INSTALL_1.119.0.md`.

## Round 7 hardening (1.119.0)

This release hardens saves, shutdown, upgrades, small screens and messages. Per-recording offsets, the length hint, align, the replacement rule and the approved look are unchanged.

- **Safe saves:** `LyricOffsets.txt`, `Songs.txt`, lyrics cache and control status are written to a flushed temp file and swapped in with `File.Replace`. A game quit or power cut mid-save leaves the complete old file or the complete new file; a failed save keeps the old file and reports the error.
- **Round 6 edge cases:** the 400-entry cap note now says `one old entry was removed`; saving from the app or F2 window keeps that offset when the audio length arrives late; a command written just before game start in the same second still runs; a busy lookup queue keeps the song unasked and retries it until queued.
- **Upgrade cleanup:** `INSTALL.bat` backs up and removes old shader bundles, old shader folders and stale docs from earlier versions, so nothing loads twice or confuses the player.
- **F2 and app:** the F2 window fits tiny and high-DPI screens and shortens long or emoji titles and status lines without cutting a character pair. The app keeps its short labels, ellipsis and reconnect when the game closes and reopens.
- **No network and clear messages:** an offline lookup returns quickly, writes no miss note and says `lyrics lookup could not reach lrclib.net`; the game still runs normally. A missing lookup service says `online lookup is not available` instead of doing nothing.
- **Checks and release:** `Round7Check` adds 11 offline checks. Full suite prints `4222 checks, 0 failed.` Zip has 30 entries (`RELEASE-FILES.txt`), with `INSTALL_1.119.0.md` in place of `INSTALL_1.118.0.md`.
- **Windows check:** run `Verify.bat` after installing over an old version; check no old shader folder/bundle or stale docs remain; save an offset from F2 before the length arrives; press the fresh lookup key rapidly; try a fresh PC with no network; open F2 on a tiny or high-DPI screen with a long emoji title; close and reopen the game while the app is open.

## Bug hunt fixes (1.118.0)

This release fixes all 15 findings from the read-only 1.116.0 bug-hunt review. Per-recording offsets, the length hint, align, the replacement rule and earlier behaviour are unchanged.

- **Watcher numbers:** `MediaWatcher.ps1` sets InvariantCulture so `nowplaying.txt` uses a dot on every Windows display language; `NowPlayingFile.Parse` also accepts comma decimals when no dot is present.
- **Late length offset:** a saved per-recording offset applies when the audio length arrives after song start; a manual nudge, align, reset or tap is not overwritten.
- **Full lookup queue:** a dropped request is not marked asked, the 2 s retry asks again, and the fresh lookup key says `lyric lookup is busy; try again in a moment`.
- **LRC numbers:** `[offset:NaN]`, `[offset:1e999]`, `[offset:-Infinity]` and overflow timestamps are ignored; valid lines stay timed.
- **Now-playing and clock:** non-finite `position`, `duration`, `rate` and `updated` values are rejected; `LyricClock` ignores NaN and Infinity.
- **Partial bad files:** good lines in a partly bad `LyricOffsets.txt` or `Songs.txt` are rewritten to disk after the backup instead of living only in memory.
- **Late length re-check:** an automatic lyric choice is re-checked when the real length arrives; manual choices are kept.
- **Wrong-length manual file:** clears the old manual track and words; `UseTrack(null)` clears the track.
- **Tighter online title match:** `Hello` does not match `Hello Goodbye`; label extras such as `Official Video` and `From the Movie X` still match.
- **400-entry cap:** offsets and songs evict the oldest entry with a note; the newest entry is saved.
- **Control bridge:** a backward wall-clock step resets the poll cooldown; stale command files from an earlier session are ignored, and undeletable paths stay in `_done`.
- **600 s nudge limit:** in-session nudges clamp at +/-600.0 s and show `offset limit is 600.0 s`.
- **Invariant logs and status:** runtime and playlist number text uses InvariantCulture.
- **Lone surrogate:** `RemoveEmoji` keeps the character after an unpaired surrogate.
- **Checks and release:** `BugHuntCheck` adds 15 offline checks. Full suite prints `4211 checks, 0 failed.` Zip has 30 entries (`RELEASE-FILES.txt`), with `INSTALL_1.118.0.md` in place of `INSTALL_1.117.0.md`; `INSTALL.bat` mentions `Verify.bat`.
- **Windows check:** run `Verify.bat`; play a song with online lookup and skip songs quickly; play a saved recording whose length arrives late; try a bad-offset LRC and NaN now-playing values; restart after a partial bad offsets/songs file; nudge past 600 s; check `UNINSTALL.bat` leaves a clean folder.

## Publish readiness and small fixes (1.117.0)

This release is the publish-readiness pass plus small fixes; per-recording offsets and the length hint from 1.116.0 are unchanged.

- **Clean release zip:** `LiftoffLyrics-1.117.0.zip` has 30 entries listed in `RELEASE-FILES.txt`. It ships no `unity-shader` project, no old test sheets (`TEST-SHEET.md`, `READY_TO_TEST.md`, `REPORT.md`), no stale `USAGE.md`, and no developer docs (`TESTING.md`, `audit-1to1.md`, `hooks.md`, `look-parity.md`, `placement-parity.md`, `safety.md`). `INSTALL_1.117.0.md` replaces `INSTALL_1.116.0.md`.
- **First screen and docs:** `README.md` starts with a short Quick start and accurate install, sample lyric and uninstall steps. `QUICKSTART.md`, `SETTINGS.md`, `START-HERE.txt` and `INSTALL.txt` are refreshed. Current docs name the real config file `BepInEx\config\com.freebuff.liftofflyrics.cfg`, the LED-only style, the per-recording key (`artist|title|length`) and the real `Numpad 9` and `Numpad +` actions. `docs/source-routes.md` names SourceCheck 1.117.0 and the lookup cache tag is `[ll-lookup:4]`.
- **Labels and save errors:** the app and F2 buttons say `Save offset for this recording`, aligned status says `saved for this recording`, and the hint/status wording is unchanged. Save errors say `could not save the offset`. A failed offset save during Numpad 7/8 or Numpad 9 now shows a short error instead of a silent 0.0 s hint.
- **Installer and uninstaller:** `UNINSTALL.bat` stops with a clear failure message and exit code 1 if PowerShell fails. With no backup folder it explains how to remove a manual copy by hand. `INSTALL.bat` ends with the player next step: start the game, play a song, and open the desktop control app. It copies only `START-HERE.txt`, `README.md`, `SETTINGS.md` and `QUICKSTART.md` as root docs.
- **Offline checks:** new `PublishCheck` adds 10 checks for the quick start, release list, docs, labels, scripts and save-failure feedback. The full suite prints `4196 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin and app builds have 0 warnings and 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Windows check:** install on a clean PC and follow only the README Quick start. Run `Verify.bat`, play a song with lyrics, then a song with a long intro and press `F3`. Check the app shows `Save offset for this recording` and the hint. Make `LyricOffsets.txt` read-only and nudge or reset to see the short save error. Run `UNINSTALL.bat` and confirm no Liftoff Lyrics files or backup folder remain.

## Recording offsets and length hint (1.116.0)

Offsets are saved per audio recording, and the companion app shows one quiet hint when
the audio and lyric file lengths differ.

- **Offsets per recording:** `LyricOffsets.txt` lines use the cleaned artist and title plus the audio length rounded to a 5 s bucket (for example `artist|title|240`). The album version and a long-intro video of the same song keep separate offsets. Old song-only lines are still read as a fallback. `Numpad 9` / `Reset to 0.0 s` clears the live offset and the saved offset for this recording plus the old fallback; other recordings keep theirs. `Align first line to now` works as before.
- **Quiet length hint:** when the audio length and the timed lyric length differ by more than 3 s, the companion app shows one short line under the timing status: `Length differs; align if line one is off.` It is hidden when an offset is active or saved for this recording. There is no in-game popup.
- **Small fixes:** the aligned status follows the recording identity, so switching between two versions of the same song does not show a stale aligned status, and it resets on a song change. The app clears the hint line when disconnected or the plugin folder is missing.
- **Docs:** the player guide for intro sync is `docs\EXTRA-BEGINNING-SYNC.md`; the old developer design note no longer ships.
- **Offline checks:** the suite prints `4186 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.116.0.zip` has 45 entries: the 44 files from 1.115.0 plus the new internal intro sync design note, with updated docs and `INSTALL_1.116.0.md` in place of `INSTALL_1.115.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** install 1.116.0. Play an old song that already has a saved offset to confirm it still applies. Play album and long-intro versions of one song: align the video with F3, check the album version starts at 0.0 s or its own saved offset, and return to the video. Confirm the app shows `Length differs; align if line one is off.` only when the offset is 0.0 s and hides it after align or reset. Press `Numpad 9` / Reset to confirm both live and saved timing clear while the other version stays. Confirm there is no new in-game popup.

## Feel and robustness pass (1.115.0)

Small feel fixes and four clear UI choices. No approved look, grouping, placement or timing rules changed.

- **UI choices:** the companion app and F2 nudge buttons read `1.0 s earlier`, `0.1 s earlier`, `0.1 s later` and `1.0 s later` (plain words beside the seconds). `F3` stays the align key: it is the only live F3 binding and the docs match. The F2 timing section shows one short `Timing:` line (`word timing`, `line timing` or `-`) like the app. The settings menu has no align entry because the key, F2 button and app button are enough.
- **HUD:** a landed HUD word moved by a late gap word slides to its new slot instead of snapping. A gap word that has not appeared yet does not dock early or shift the HUD before its time.
- **Song changes and lookup:** Next, Previous, Next playlist and the next-song key clear old words before the next local file loads. A missed or failed lookup is forgotten on song end and on another song starting, so returning or replaying retries in the same session; a fresh cached miss still blocks network calls and local lyric files still need no lookup.
- **App footer:** the first good status clears a recovered status-file footer error; a command error is kept until the next command succeeds.
- **Offline checks:** the suite prints `4169 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.115.0.zip` has 44 entries: the same files as 1.114.0, with updated docs and `INSTALL_1.115.0.md` in place of `INSTALL_1.114.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** install 1.115.0 and play a song with HUD docking. Let a HUD word land and let a late gap word arrive; landed words must slide, not jump, and a not-yet-shown gap word must wait. Use Next, Previous and Next playlist on local songs; old words must clear while the next file loads. Play a song with no lyrics, switch away and back, and replay it; the lookup retries. Make the status file old or corrupt then healthy; the app footer error must clear, while a command error stays. Try the new earlier/later buttons and the F2 `Timing:` line.

## Extra-beginning sync and feel pass (1.114.0)

One explicit action lines up songs that have an extra beginning before the music.

- **Align first line to now:** while the first sung lyric line is starting, press `F3` (configurable default) or click `Align first line to now` in the companion app or the F2 control window. The mod sets the offset to `first line start - current playback position` and saves it for that song, so the first line starts now and the next play is already in time.
- **No guessing:** the mod does not detect silence or an intro. It computes only from the first timed lyric line and the playback position, and refuses with a short reason when there is no timed lyric, the song is paused, there is no playback time, or the needed offset is over 600 s. A wrong press is visible at once; press again at the right moment or undo it.
- **Undo:** `Numpad 9`, or `Reset to 0.0 s` in the app or F2 window, clears the live and saved offset for that song. You can also remove the song's line from `LyricOffsets.txt`.
- **App status:** the app shows the current offset and the `Timing:` line (`word timing` or `line timing`); after align the offset status reads `Aligned first line to now; saved for this song.` See `docs\EXTRA-BEGINNING-SYNC.md`.
- **Feel fixes:** the tap-shift log now says the saved song offset applies again (no old F5/F12 key names), and the flat-test caption no longer says F3. No approved look, grouping, placement or timing rules changed.
- **Offline checks:** the suite prints `4161 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.114.0.zip` has 44 entries: the 42 base files plus new `docs/EXTRA-BEGINNING-SYNC.md`, with updated docs and `INSTALL_1.114.0.md` in place of `INSTALL_1.113.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.114.0.zip`, install, then play a song with a video or spoken intro. Press F3 once as the first lyric line starts; it must start at the press and be in time on the next play. Click the app button on another song, check the saved status, then press Numpad 9 to reset. Try a plain `.txt` lyric and confirm in-game feedback says `this lyric has no timed lines to align`.

## Word replacement and fresh-install bug pass (1.113.0)

- **Word replacement:** an old wall word more than three words ago can be replaced by the next phrase when its spot is a good fit for that phrase and beats the best free spot. The word being sung now, docked/HUD words and fading words are never replaced. The old word fades out while the new word fades in at the same place, facing you and at the same size; other words stay still.
- **Fresh-install fixes:** UTF-16 lyric files load; timeout/offline lookups retry on the next play instead of caching a 24-hour miss; bad SRT/VTT times are rejected; broken Unicode song names no longer throw; bad `CurveFlatness` values fall back to the default.
- **Offline checks:** the suite prints `4118 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck build: 0 warnings, 0 errors.
- **Release:** `LiftoffLyrics-1.113.0.zip` has the same 43 entries as 1.112.0, with updated docs and `INSTALL_1.113.0.md` in place of `INSTALL_1.112.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.113.0.zip` into a new folder, run `INSTALL.bat`, and play a long line to watch an old word get replaced smoothly by the next one. Also play a UTF-16 `.lrc` file and play once with no network.

## Duplicate HUD words and occlusion docking (1.112.0)

Two small HUD fixes: duplicate words no longer show, and words hidden by objects now dock to the HUD.

- **Duplicate words:** a placed chorus phrase advances the queue. Normal placement then ran in the same frame with the old front phrase and placed a second copy of the same words. The scan now stops after a chorus phrase, and whole-word placement reserves the words of its own page. This stops the occasional duplicate HUD words and skipped words.
- **Occlusion docking:** a clear occlusion check used to lock the word as clear for its whole life, so an object that hid the word later never sent it to the HUD. Each clear word now has its own 0.15 s check timer, so checks are spread over frames. More than 35% hidden docks the word; once docked it stays docked.
- **Offline checks:** the suite prints `4079 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck build: 0 warnings, 0 errors.
- **Release:** `LiftoffLyrics-1.112.0.zip` has the same 43 entries as 1.111.0, with updated docs and `INSTALL_1.112.0.md` in place of `INSTALL_1.111.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.112.0.zip`, install, and play The Stranglers - Golden Brown or another chorus song with HUD docking on. Look for duplicate HUD words, and fly behind an object so it hides a wall word; the word must dock to the HUD.

## Full words on the HUD and live highlight (1.111.0)

A multi-word phrase that docks while it is still being written now shows all of its words on the HUD.

- **HUD gap word:** a phrase that docks half written used to keep only the part of the text that was already written. In The Stranglers - Golden Brown the 4-word chorus piece `Never a frown with` could dock as `Never a frown`, so `with` was missing from the HUD gap. The phrase now finishes its full base text before it docks, so the HUD line reads `Never a frown with golden brown`.
- **HUD order:** a late gap word placed between two HUD words takes its lyric place, and the later words move right to keep reading order. A not-yet-started phrase stays empty on pause.
- **Live highlight:** a docked HUD piece keeps updating its bright current-word layer with the song clock, so the bright word on the HUD is the word being sung.
- **Offline checks:** the suite prints `4075 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.111.0.zip` has the same 43 entries as 1.110.0, with updated docs and `INSTALL_1.111.0.md` in place of `INSTALL_1.110.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.111.0.zip`, install, and play The Stranglers - Golden Brown with HUD docking on. Let the line `Never a frown with golden brown` dock while it is still being written; the HUD line must include `with`.

## Companion app shows lyric timing (1.110.0)

The companion app now shows if the playing line uses line timing or exact word timing.

- **Timing label:** the Status group shows a bold `Timing:` line beside `Lyric line:`. It reads `Timing: word timing` when the current line has exact per-word start times, `Timing: line timing` when the line uses line timing with the old character-share word timing, and `Timing: -` when no lyric line is active or an older mod does not send the mode.
- **Status key:** the mod sends the optional `timing_mode` key every 250 ms. Protocol 1 and every older key stay the same; an old app ignores the new key and an old status file parses with an empty timing mode.
- **Offline checks:** the suite prints `4071 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.110.0.zip` has the same 43 entries as 1.109.0, with updated docs and `INSTALL_1.110.0.md` in place of `INSTALL_1.109.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.110.0.zip`, install, start the game and the control app, and check the `Timing:` label on a word-timed song and on a line-timed song.

## HUD flight, left column and exact word timing (1.109.0)

HUD words now fly into the centre-left column, move with the earlier words of their line, and use real per-word timing when the lyrics have it.

- **HUD flight:** a word behind the camera or too close starts its slide at the matching left or right screen edge at HUD size. It stays visible while it flies to its HUD place instead of popping in at the HUD. Docked words skip the near-plane comfort guard and the overlap guard while they fly.
- **Centre-left column:** HUD words wrap at the centre line (`CentreLeftRightX = 0.50`), so they stay in the centre-left column out of the way of the middle of the view. A very long single word can still use the full safe row width so it stays readable.
- **Earlier words fly too:** when a hidden word is sent to the HUD, every earlier live word of the same line flies with it in lyric order. Later words of the line stay on the wall. For example, if `a` is hidden in `love is a long, long road`, `love is a` flies in order and `long, long road` stays.
- **Exact word timing:** enhanced LRC `<mm:ss.xx>` word tags in local files and cached lyrics give exact per-word start times. A synced lyric found on LRCLIB or lrcmux gets one lrcmux `/get?format=json` request to upgrade it to word timing. A line with no exact word times, and plain lyrics, keep the old character-share timing between lines.
- **Baby Blue search:** a channel name with `Artist - Song` in the title (for example `thesmallaxe5 - Badfinger - Baby blue`) also searches the embedded pair (`Badfinger` and `Baby blue`). Miss files now carry `[ll-lookup:4]`; an older miss is asked again once.
- **Offline checks:** the suite prints `4069 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.109.0.zip` has the same 43 entries as 1.108.1, with updated docs and `INSTALL_1.109.0.md` in place of `INSTALL_1.108.1.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.109.0.zip` into a new folder, run `INSTALL.bat`, then play a song and watch a hidden word fly in from the screen edge with its earlier words.

## Installer package fix (1.108.1)

- `LiftoffLyrics-1.108.1.zip` includes `READY_TO_TEST.md` at the root. `INSTALL.bat` and `Install.ps1` need this file; 1.108.0's zip was missing it and stopped before copying files. No plugin code changed from 1.108.0.
- **Offline checks:** the suite prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.108.1.zip` has 43 entries: the 42 files from 1.108.0 plus `READY_TO_TEST.md`, with `INSTALL_1.108.1.md` in place of `INSTALL_1.108.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip `LiftoffLyrics-1.108.1.zip` into a new folder and run `INSTALL.bat`. It must print `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`, and keep Music and lyrics.

## Smooth HUD dock and more lyric sources (1.108.0)

The HUD dock slides smoothly again at centre-left, and the lookup finds more well-known songs across more free sources.

- **HUD transition:** the docked word keeps its brightness and slides and scales from its wall spot to the HUD slot over 0.30 s. It no longer pops in at zero brightness and leaves no separate fading wall copy.
- **HUD place:** the first docked word sits at the centre-left point, not the top-left corner. Later words flow right and down, and earlier words keep their place.
- **Search harder:** after the LRCLIB title and artist searches, the lookup tries LRCLIB keyword `q=` searches for swapped or differently spelled artist/title records, then lrcmux.dev (Deezer, KuGou and YouTube Music) for synced lyrics, then lyrics.ovh for plain lyrics. A broken reply from one source moves to the next; a timeout or offline error stops the search.
- **Plain lyrics:** cached plain lyrics from lyrics.ovh or LRCLIB show line by line at the plain-text line time.
- **Saved misses:** a miss from 1.107.0 or older is asked again once. A new miss lasts 24 hours.
- **Offline checks:** `LyricFindCheck` has 26 checks and writes `testout\lyric-find.txt`. `HudLineCheck` covers the centre-left point and `LookAroundCheck` covers the smooth slide with no ghost. The offline suite prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.108.0.zip` has the same 42 entries as 1.107.0, with the updated docs and `INSTALL_1.108.0.md` in place of `INSTALL_1.107.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows checks:** run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: let a word dock and check that it slides smoothly to centre-left, then play a song that missed before and check the log for its source.

## Better lyric search (1.107.0)

The online lookup now finds more obscure songs and odd titles, such as `Badfinger - Baby Blue (Breaking Bad)`.

- **Why some songs missed:** the lookup made one search with the full cleaned title and artist. `Baby Blue (Breaking Bad)` did not match `Baby Blue`. A missing or unusual artist also stopped the only search.
- **What it does now:** it tries up to six documented LRCLIB searches: the full title with the artist, the title without a trailing bracket note such as `(Breaking Bad)`, the title without a trailing `- ...` part, and the same title forms with no artist. It stops at the first match. A timeout, offline error or broken reply stops at once; no `q=` free-text search, duration, account or machine name is sent.
- **Saved misses:** a miss from 1.106.0 or older is asked again once, so the better search applies at once. A new miss still lasts 24 hours.
- **Music videos:** extra words in a video title are already ignored, but the lookup cannot know how much silence or intro is at the start of a video. Use `Numpad 7` or `Numpad 8`, or the control app, to set the offset for that song and save it in `LyricOffsets.txt`.
- **Offline checks:** new `LyricFindCheck` has 18 checks and writes `testout\lyric-find.txt`. The offline suite prints `4044 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.107.0.zip` has the same 42 entries as 1.106.0, with the updated docs and `INSTALL_1.107.0.md` in place of `INSTALL_1.106.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows checks:** run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: play a song whose title has an extra note, such as `Badfinger - Baby Blue (Breaking Bad)`; the plain title `Baby Blue` must be found. For a video with a long intro, move the words with `Numpad 8` and save the offset.

## Focused bug pass (1.106.0)

A focused low-risk pass over the 1.105.0 plugin code found and fixed six concrete defects. No new features.

- **Fixes:** `(Verse 2)` and `(Chorus 2)` are markers, not lyric words; an unclosed `<`, `{` or `[` no longer hides real words after it; a bad or missing local lyric file logs one warning, not two; a failed offset save shows an error instead of saying saved; a stopped player at the end of a song stays ended instead of starting the same song again; and a paused local song yields only to an external player that is playing.
- **Offline checks:** new `BugPassCheck` has 7 checks. Six fail on 1.105.0 and pass after the fixes; the replay guard passes before and after.
- **Checks:** the offline suite prints `4026 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.106.0.zip` has the same 42 entries as 1.105.0, with the updated docs and `INSTALL_1.106.0.md` in place of `INSTALL_1.105.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows checks:** run all 15 sections of the Windows test sheet (in the source tree only). Run the offline suite on Windows: it must print `4026 checks, 0 failed.` Run `Verify.bat` (every line PASS) and `LiftoffLyricsControl.exe --selftest` (prints `22 checks, 0 failed.`). First in game: a timed `(Verse 2)` marker must not show; `♪ <3 you` must show `3 you`; a bad lyric file must log one warning; a failed offset save must show an error; a stopped song must stay ended; and a paused local song must not be cleared by a stopped external player.

## Windows test sheet (1.105.0)

No plugin code changes in this version. It updates `docs\TESTING.md` for 1.105.0 (plugin code matches 1.104.0), adds the expected offline result `4019 checks, 0 failed.`, and adds section 14 for non-word lines while keeping the existing 13 sections. Section 14 covers markers such as `♪`, `♫`, `...`, dashes, `[Instrumental]`, `[Chorus]`, `(x2)`, `?` and spaces: no marker shows, the line before a marker is not cut short, and the next line starts on time. It also covers sung labels and `♪ Hello ♪`, plus SRT, VTT and plain text.

README.md, CHANGELOG.md, `docs/CONTROLS.md`, `docs/TROUBLESHOOTING.md` and this install page were checked for version strings, offline check count, zip name, the six plugin files and the control app self-check count. Current labels and counts match 1.105.0; historical sections are kept.

- **Checks:** the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.105.0.zip` has the same 42 entries as 1.104.0, with the updated `docs/TESTING.md` and `INSTALL_1.105.0.md` in place of `INSTALL_1.104.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows checks:** run all 14 sections of the Windows test sheet (in the source tree only). Run the offline suite on Windows: it must print `4019 checks, 0 failed.`, and `testout\non-word-lines.txt` must show 24 PASS with `Result: PASS`. Run `Verify.bat` (every line PASS) and `LiftoffLyricsControl.exe --selftest` (prints `22 checks, 0 failed.`).

## Non-word lines (1.104.0)

Lyric lines that are not words are skipped at load time. They never become 3D words, phrases, HUD slots or lyric pages. Their time stays in the gap.

- **Audit:** `LrcParser`, `SrtParser` and `PlainText` kept lines with only `♪`, `♫`, `...`, dashes, lone punctuation or repeat counts such as `(x2)`. They became words, phrases and HUD slots. In LRC, a marker line between two sung lines cut the previous line's cue short. Timed empty or tag-only lines, and `[Instrumental]` or `[Chorus]` alone, were already dropped.
- **Filter:** new `LyricLineFilter` in `LyricParsers.cs` needs at least one letter or digit. Bracketed labels and parenthesised groups whose whole content is a song label or repeat count (`(Instrumental)`, `(x2)`, `(2x)`, `(×4)`, `(Chorus)`, `(Verse 2)`) are not words. A parenthesised sung phrase such as `(oh yeah)` still shows. LRC, SRT, VTT and plain text drop non-word lines before timing; `LyricTrack.Finish` applies the same rule as a guard.
- **Gap:** dropped entries add no `TimedLine`. The previous line ends at the next real line, not at the marker time, and the next line keeps its own start time. Plain text markers do not take a time slot. `[Chorus] sing it now` keeps `sing it now`, `sing the chorus` stays, and a line with one real word next to symbols (`♪ Hello ♪`, `... wait ...`) still shows.
- **Offline checks:** new `NonWordLinesCheck` covers `♪`, `♫`, `...`, `-`, `--`, `—`, `–`, `[Instrumental]`, `(Instrumental)`, `(x2)`, `(2x)`, `(×4)`, lone `?` and `!`, spaces, timed `[Chorus]` and `[Verse 2]`, a multi-time marker, mixed real words, sung labels, SRT, VTT and plain text, and checks that no marker reaches words, HUD or phrases. It writes `testout\non-word-lines.txt` with 24 cases PASS.
- **Checks:** the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.104.0.zip` has the same 42 entries as 1.103.0, with `INSTALL_1.104.0.md` in place of `INSTALL_1.103.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## Test non-word lines on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo), open `testout\non-word-lines.txt` and check every line shows PASS with `Cases failed: 0` and `Result: PASS`. The suite must print `4019 checks, 0 failed.`
3. Put a `.lrc` in the `lyrics` folder with two real lines at 1 s and 5 s and a timed marker at 2 s: try `♪`, `♫`, `...`, `—`, `[Instrumental]`, `[Chorus]`, `(x2)`, `?` and a line of spaces. Play it. Only the two real lines must show. No marker word must appear on the wall, air panel or HUD. The first line must not fade early at 2 s, and the second line must start at 5 s, not earlier.
4. Play a lyric line `[00:03.00][Chorus] sing it now`: only `sing it now` must show. Play `[00:03.00]sing the chorus`: the whole line stays. Play `[00:03.00]♪ Hello ♪`: `Hello` must show.
5. Repeat step 3 with the same markers in a `.srt`, a `.vtt` and a plain `.txt` file. Marker cues and lines must not show or take a slot; mixed lines with a real word still show.
6. If a marker appears, send `logs\report.txt`, `BepInEx\LogOutput.log`, `testout\non-word-lines.txt` and the lyric file.

## Windows test sheet (1.103.0)

No plugin code changes in this version. It adds `docs\TESTING.md`, one short ordered Windows
checklist for everything that changed since 1.101.0: song match with messy browser titles,
multi-source priority, end-of-song hold and fade, repeat same song, pause/seek/restart, lyric
format tags and `[offset]`, placement near eye level with no overlap over a full song (wall and
air panel), HUD wrap and hidden-word dock, lyric clock drift and long songs, fault recovery
(rename the `lyrics` folder, empty file, fixed file), F10 report fields, control app
`--selftest`, and `Verify.bat`.

Each item gives the setup, what to look for and the pass condition in one or two lines. It says
which items are proved by offline `testout\...` reports and which still need a real look in the
game. Run it once on Windows against `LiftoffLyrics-1.103.0.zip`.

- **Checks:** the offline suite prints `3994 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.103.0.zip` with 42 entries: the same files as 1.102.0 plus `docs/TESTING.md`, with `INSTALL_1.103.0.md` in place of `INSTALL_1.102.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## Fault isolation (1.102.0)

Fault isolation makes one failing part harmless to the game loop and to every other word.

- **Audit:** some frame steps were unguarded (`StepScene`, report key, window cursor, draw count, notices, control files); `OnGUI` and the camera hook turned a part off permanently after a throw; several frame steps used the permanent-off `FaultGuard`; `MediaSource.Poll`, `LocalMusic`, `SurfacePainter.Update` and placement could throw out to Unity; bad lyric files and a missing `lyrics` folder were not retried after song start; an empty `LyricOffsets.txt` was not reloaded after a fix.
- **Guard:** each independent subsystem now runs in its own `FaultIsolation` call. A caught error writes one warning with the subsystem name (`Part '<name>': <error>. The rest keeps running; retrying.`), the same subsystem and error repeat at most once per 10 s, the other parts keep running in the same frame, and the failed part retries on the next frame or poll. It is never turned off.
- **Recovery:** a bad or empty lyric file is skipped and retried every 2 s while the song plays; a missing `lyrics` folder is handled without a throw and picked up when created; a fixed file loads without a game restart. `NudgeFile.ReloadIfChanged()` checks the offset file once a second: an empty file gives 0.0 s defaults, a fixed or newly saved file reloads while the game runs and applies to the current song. The media reader and `nowplaying.txt` watcher recover on the next poll.
- **Offline checks:** new `FaultIsolationCheck` injects a fault into each subsystem in turn, proves the neighbour runs and the failed subsystem recovers on its next cycle, checks the warning name and 10 s rate limit, checks bad lyric file, missing lyrics folder, empty offset file and watcher recovery, and writes `testout/fault-isolation.txt`.
- **Checks:** the offline suite prints `3993 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.

## Test fault isolation on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo) and open `testout\fault-isolation.txt`. Every check must show PASS and the file must end with `0 failed.` The suite must print `3993 checks, 0 failed.`
3. Start the game and play a song with lyrics. While it plays, rename the `lyrics` folder so it is missing, wait about 2 s, then restore it or add an `Artist - Song.lrc` file that matches the song. The game must not freeze, the panel/log must show a clear notice or guarded warning, and the words must come back without restarting the game.
4. Repeat with a bad lyric file: make the matching `.lrc` empty, start the song, then write valid timestamps into the file. The first attempt must skip the bad file with a warning; the fixed file must load into words on the next retry (about 2 s).
5. Close the game and make `LyricOffsets.txt` empty, then start a song. The offset must be 0.0 s with no crash. While the song plays, save an offset or write a valid line (song key, tab, seconds) into `LyricOffsets.txt`: it must reload and apply without a restart.
6. Open `BepInEx\LogOutput.log`. Warnings for a fault must start with `Part '` and name the subsystem. Repeat the same fault quickly: the same error must not appear again within 10 s. Confirm the keys, panel, other words and the game itself keep working while a part fails.

## Complete F10 diagnostics report (1.101.0)

The F10 diagnostics report now tells the whole story, so one `logs\report.txt` from your PC is enough to debug a problem.

- **What was missing:** the report had only the version, time, song, source, last error and rule lines. It did not show the platform or display state, the music source state (playing, paused or stopped), the chosen lyric file and match reason, the per-song offset, the current line and cue time, live phrases, wall, air and HUD word counts, the recent errors and warnings, or the last log lines.
- **What is in the report now:** short plain lines for Platform, headset, Music source, Music state (playing, paused or stopped), Song, Lyric file, Lyric match (chosen lyric file and match reason), Per-song offset (applied and saved), Line (number and index), Cue time, Live phrases, Word counts (wall, air and HUD), Last error, Recent errors and warnings, and Last log lines, plus the existing rule lines and summary.
- **Safety:** the report shows only the chosen lyric file name, not its full path. It has no secrets, no full file lists and no whole lyric files. It keeps at most the last 20 log lines.
- **Offline checks:** new `DiagnosticsReportCheck` builds a report from a sample state, asserts every field is present, writes `testout/diagnostics-report.txt`, and checks the live wiring.
- **Checks:** the offline suite prints `3931 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.

## Test the diagnostics report on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo) and open `testout\diagnostics-report.txt`. It must show every field: Platform, headset, Music source, Music state, Song, Lyric file, Lyric match, Per-song offset, Line, Cue time, Live phrases, Word counts (wall, air and HUD), Last error, Recent errors, Recent warnings and Last log lines. The suite must print `3931 checks, 0 failed.`
3. Start the game and play a song with lyrics. Press F10 to run the placement self-test and write `logs\report.txt`.
4. Open `<game folder>\BepInEx\plugins\LiftoffLyrics\logs\report.txt`. Check that Platform names Windows and the game player, the headset field says on or off, Music source names the player, and Music state says playing.
5. Check that Song names the track, Lyric file names the chosen file (not a full path), Lyric match gives the match reason, Per-song offset gives the applied and saved offset, and Line and Cue time match the line on screen.
6. Check that Live phrases and Word counts (wall, air and HUD) are sensible for the words on screen, and that Recent errors and warnings and Last log lines are readable.
7. Pause the music and press F10 again: Music state must say paused. Stop the music and press F10 again: Music state must say stopped.
8. Change the offset with the timing keys or the control app, press Save, and press F10 again. Per-song offset must show the new applied value and the saved value.
9. Send `logs\report.txt` and `BepInEx\LogOutput.log` if any field is missing, wrong or says none while a song is playing.

## Several music sources at once (1.100.0)

When two or three sources are open at the same time, the mod follows the source that holds the audio.

- **Priority order: actively playing > paused > stopped.** A playing source wins over a paused one, and a paused source wins over a stopped one. When two sources have the same state, a real song title beats an advert or site placeholder, then the source already showing the current song wins, then the last source used. The winner stays until its state changes, so two different playing songs do not flap.
- **Audit:** `MediaSessionPicker` only had a `Playing` true/false flag, so paused and stopped sessions had the same rank. `MediaWatcher.ps1` and the direct Windows media session reader did not pass paused or stopped, and `MediaPick.Choose` could take a paused background title when the direct read had no title.
- **Fix:** `MediaPlaybackState` adds Playing, Paused and Stopped to media sessions and to `nowplaying.txt` (`state=playing|paused|stopped`; old files with `playing=0` read as paused). The direct session reader, the watcher script, the session picker and `MediaPick` use the same order. Advert or site-only titles get no real-title tie-break, and a paused or stopped background title never replaces a playing source or the current playing words.
- **Offline checks:** new `SourcesMultiCheck` writes `testout/sources-multi.txt`: 7 cases PASS, covering the priority order; A pauses and B starts; A stops while B plays; B starts the same song A had; two different playing songs keep one winner with no flapping; a background paused or ad-only title does not clear the playing source words; paused/stopped state round-trips through the file, watcher and direct read.
- **Checks:** the offline suite prints `3917 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.

## Test several music sources on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run `LiftoffLyricsControl.exe --selftest` in Command Prompt. It must print `22 checks, 0 failed.`
3. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo) and open `testout\sources-multi.txt`. Every case must show PASS, `Cases failed: 0`, and `Result: PASS`.
4. Play a song in Chrome YouTube, then start another song in Spotify. Spotify is playing, so the words must switch to Spotify and stay there.
5. Pause Spotify while Chrome is still playing. The words must switch to Chrome; when Spotify resumes, Chrome must stay the winner (no flapping between two playing sources).
6. Start the same song in a second source while the first is paused or stopped. The words must move to the playing source and keep the same song and offset.
7. Open a paused background tab with a different song, or let an advert title appear. The words of the playing source must stay up and must not clear.
8. Press F10 and send the diagnostics report and log if the wrong source wins or the words change back and forth.

## Lyric file formats and clean words (1.99.0)

Real downloaded LRC, SRT and VTT edge cases now show clean plain words. No raw tag, timestamp or formatting code reaches the 3D words or the HUD.

- **Audit:** checked enhanced LRC word tags like `<00:12.34>` inside a line, several time tags on one line (`[00:10.00][01:20.00]Chorus`), the LRC `[offset:+500]` tag, metadata tags like `[ar:][ti:][al:][by:][length:]`, timed lines with no text, text lines with no time, and SRT/VTT formatting tags like `<i>`, `<b>`, `<font ...>` and `{\an8}`. Found that raw `{\an8}` and inline `[00:02.00]` tags reached LRC words, timed empty LRC lines were added before `Finish`, and plain `.txt` formatting tags reached words and HUD.
- **Fix:** `LrcParser` skips a timed line when its cleaned text is empty. `SrtParser.StripTags` decodes HTML entities first and then removes `<...>`, `{...}` and `[...]` tags, so no raw tag, timestamp or formatting code can reach the 3D words or the HUD. LRC inline cleanup and plain `.txt` lines use the same sanitizer.
- **Supported:** enhanced LRC shows plain words; several time tags repeat the line at each time; `[offset:+500]` moves words 0.5 s later and `[offset:-250]` moves them earlier; known metadata is read and unknown metadata is ignored. Timed lines with no text are dropped; text lines with no time are ignored in LRC, SRT and VTT. SRT/VTT formatting is removed, and VTT header, settings, NOTE and STYLE blocks do not become words.
- **Offline checks:** new `LyricFormatCheck` writes `testout/lyric-format.txt`: 12 cases PASS, including enhanced LRC tags, several time tags, offset sign, metadata and unknown tags, timed empty lines, untimed text, LRC inline formatting, SRT formatting, SRT empty/untimed blocks, VTT header/settings/formatting, plain text formatting, and a raw-code guard over 11 parsed tracks checking line text, words, phrases and HUD quads.
- **Checks:** the offline suite prints `3909 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.

## Test lyric file formats on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run `LiftoffLyricsControl.exe --selftest` in Command Prompt. It must print `22 checks, 0 failed.`
3. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo) and open `testout\lyric-format.txt`. Every case must show PASS, `Cases failed: 0`, and `Result: PASS`.
4. Play an LRC file with enhanced word tags such as `<00:12.34>`. The words must show plain text with no `<...>` or timestamps.
5. Play an LRC file with several time tags on one line (`[00:10.00][01:20.00]Chorus`) and an `[offset:+500]` tag. The line must repeat at each time, and the positive offset must move the words 0.5 s later.
6. Play an SRT or VTT file with `<i>`, `<b>`, `<font ...>` and `{\an8}`. The words must show plain text with no raw tags or formatting codes. A timed line with no text must not leave an empty phrase or HUD slot.
7. Press F10 and send the diagnostics report and log if any raw tag, timestamp or formatting code appears.

## Placement focus check and eye band (1.98.0)

Every local phrase spot stays within 15 m and 60 degrees of the view direction, uses the nearest valid spot to the view centre on a fresh scan, keeps the phrase centre within 1.5 m of eye level, puts three words on one surface in left-to-right order at one size, and never overlaps a live or fading phrase. An air panel is used only when no wall spot is valid.

- **Audit:** a new 10-minute simulated flight (600 s at 90 fps, 30 three-word phrases, live 3.4 s + fade 1.2 s, live and fading phrases block new spots) measured where every phrase landed. The first table in `testout/placement-report.txt` flagged 20 of 30 phrases, all for height: fresh wall spots were only scored for eye level, so phrases landed from +1.53 m to +2.13 m above or -1.65 m below the eye. Overlap was 0 and every phrase stayed within 15 m and 60 deg.
- **Fix:** `WordPlacement.Evaluate` rejects a local wall spot whose phrase centre is more than 1.5 m above or below the eye (`outside eye band`). `FallbackPlacement.NearPlayer` skips air slots outside the same 1.5 m band, so an air panel also stays near eye level while looking up or down. Floor look-down spots and the far rescue path keep their own rules. No rule was loosened.
- **Result:** final `testout/placement-report.txt` has 30 phrases (15 wall, 15 air panel), 0 overlap, 0 violations, Result PASS. Height is -1.35 m to +1.42 m; distance 7.36 m to 14.37 m; angle 0.0 to 33.2 deg.
- **Offline checks:** new `PlacementFocusCheck` checks the simulated flight and report plus the fixed rules: wall spots 2.0 m above and 1.8 m below the eye are rejected, a wall spot inside 1.5 m stays valid, and an air panel stays within 1.5 m of eye level looking up and down 12 degrees. `PhraseSpacingCheck` checks far wall spots outside the band are rejected and the busy focus wall still wins over a clean farther wall inside the band.
- **Checks:** the offline suite prints `3896 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.

## Test placement focus on Windows

1. Install the zip with `INSTALL.bat` (or copy `BepInEx` to the game folder) and run `Verify.bat`. Every line must show PASS.
2. Run `LiftoffLyricsControl.exe --selftest` in Command Prompt. It must print `22 checks, 0 failed.`
3. Run the offline suite on Windows (`dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll` from the repo) and open `testout\placement-report.txt`. Check 30 phrases (wall 15, air panel 15), `Overlap with a live or fading phrase: 0`, `Phrases with violations: 0`, and `Result: PASS`. Report any `height` violation or `outside eye band` row.
4. Play a full song in the game and watch every phrase: it must land within 15 m and 60 degrees of where you look, near the eye-level band (not high above or low below you), on one surface in left-to-right order at the same size, and it must not overlap an old phrase that is still visible or fading.
5. Turn to an open side with no wall spot. The words must use an air panel only when no wall spot is valid, and the air panel must still stay near eye level.
6. Press F10 and send the diagnostics report and log if any phrase is high, low, overlapping, split across surfaces or too far away.

## Song match and messy browser titles (1.97.0)

The mod now picks the right lyric file for browser and YouTube titles and never picks a random file.

- **Audit:** `LyricLibrary.Match` took the first highest-scored file from folder scan order, so two equal files depended on scan order and no log line said why a file won. `NameMatch.Score` gave an artist-only file 35 points (`25 + 10 + 5`), above the threshold of 20, so a file for a different song by the same artist could be picked. `file.Contains(title)` let a short title match a longer different song title. Apostrophes became word breaks (`Don't` -> `don t`).
- **Fix:** `NameMatch.Evaluate` uses a fixed order: exact artist and title, exact title, then title contained in track title. Case, spacing, punctuation, apostrophes, dashes and accents are ignored. Bracketed suffixes such as `(Official Video) [HD]` are removed. Artist-only files never match. A contained title matches only when the extra track words are labels or the artist name, so `Hello` and `Hello Goodbye` never match each other.
- **Tie rule:** a higher rank wins, then `.lrc` > `.srt` > `.vtt` > `.txt`, then deterministic file name order (case-insensitive, then full path). `LyricLibrary.FindSong` reports the chosen file, match kind, score, tie count and runner-up. `LyricRuntime` logs `Lyrics: song match for '...' -> <file>: <reason>` with `SafeLogInfo`, so the line is in the BepInEx log and the F10 diagnostics report.
- **New `SongMatchCheck`:** `testout/song-match.txt` covers exact names, extra suffix, case/punctuation/apostrophe/dash differences, a longer different title in both directions, artist-only refusal, two equally matching files in both creation orders, exact artist+title over title-only, `.lrc` over `.srt`, non-ASCII accented and Japanese titles, normalization, scoring and runtime log wiring. All cases PASS.
- **Checks:** the offline suite prints `3883 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245 reference warning.

## Test song matching on Windows

1. Play a YouTube or browser song with a messy title, for example `Artist - Title (Official Video) [HD]`. The words must load from the right lyric file in your `lyrics` folder.
2. Play a song whose title is part of a longer title (for example `Hello` when your folder has `Hello Goodbye`, and the other way around). The mod must not pick the wrong file.
3. Put two lyric files with the same song title in `lyrics` (for example `Journey - Dont Stop Believin.lrc` and `Journey - Don't Stop Believin.lrc`). Restart the song. The same file must win each time, and the log must show `Lyrics: song match for ...` with the file name, reason and tie detail.
4. Press F10 to write the diagnostics report. Check that the report log includes the `Lyrics: song match` line and names the chosen file and why.
5. Check non-ASCII titles, for example `Beyoncé - Déjà Vu`, still find their lyric file.

## End of song and stopping music (1.96.0)

The last line and the end of the track now clear cleanly.

- **Audit:** the last line used the default 3.4 s line end, but its cue span can
  reach 3.68 s, so the last phrase could fade early. A track that stops while the
  last line is still being read raised `Pause` and froze the words forever. A
  closed player or empty title also held the old words forever. A paused player
  restarted at 0:00 on the same song returned `Resume` with the old line index
  and queue. `FadeOut` left the old line, waiting line and pending gate entries
  behind after the words were gone.
- **Fix:** the last line holds through its whole cue span (`LineLife.ForLine`
  uses `CueEnd` when it is later than `End`). The conductor tracks a track that
  reached its end or its last line time (`TrackReachedEnd`), keeps the song clock
  finishing the last line hold (`Finishing`), then raises `Ended` and clears the
  song, line, queue and offset (`EndSong`). The runtime fades old words on the
  game clock, clears the ghost line and hides Canvas words on `Ended`. A closed
  player or empty title holds briefly (`HeldEndSeconds = 1.5 s`) then ends the
  song; a short advert or blip still holds. A real pause during the last line
  still freezes the words. Resuming the same song from 0:00, a seamless repeat
  while playing, and the same song after `Ended` all start clean at 0:00 with no
  old words or queue. `SurfacePainter.FadeOut` clears the current line, placed
  line, seen line, pending line gate, name and page anchor.
- **New `SongEndCheck`:** `testout/song-end.txt` records all four offline checks.
  - Last line hold and fade: 18 / 18 phrases placed; last line start 26.000 s,
    cue end 29.680 s, fade start 29.680 s, hide 30.880 s, last phrase cue
    28.621 s placed 28.622 s; 3 live last-line phrases before the fade, 3 fading
    at mid fade; cleared at 30.889 s; live 0, fading 0, taken 0, patches 0,
    HUD boxes 0, HUD items 0, docked 0, timers 0; cached pool 4 of 16.
  - Stop during the last line: stopped at 29.630 s, held 180 frames (2.0 s)
    without change with 3 live phrases, 3 HUD items and 3 timers; fade mid 3;
    cleared at 30.833 s; all active counts zero; cached pool 4 of 16.
  - Lyrics shorter than track (instrumental outro): 12 / 12 phrases; last line
    start 10.000 s, cue end and fade start 13.403 s, hide 14.603 s; cleared at
    14.611 s and stayed zero through 30.0 s; all active counts zero; cached
    pool 5 of 16.
  - Immediate repeat of the same song: 15 / 15 phrases on each play; first
    play cleared at 21.611 s; second play from 0:00 starts with all counts zero,
    places every phrase on cue and clears at 21.611 s; cached pool 5 of 16.
  - Conductor: pause during the last line holds at 11.00 s with 3 queued words;
    stop just before the last line hold ends raises `Ended` after the hold with
    song, title, key, line and queue all empty; paused restart and seamless loop
    are `Seek` events on line 1 with a new queue; after `Ended` the same song is
    `SongChanged` on line 1; a closed player holds briefly then raises `Ended`
    with queue 0.
- **Hour soak after the last-line change:** 30 songs, 990 phrases, 3588.3 s
  (59.8 min), 322950 frames at 90 fps. Report in `testout/hour-soak.txt`:
  allocation delta after warmup 58.17 MiB (`61000800` bytes), retained heap
  delta `416` bytes, active list sizes at end all zero, cached pool 5 of 16,
  30 / 30 songs clean. Result: PASS.
- **Checks:** the offline suite prints `3866 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Steady frame cost and hour soak (1.95.0)

Frame cost and memory stay steady over hours of play.

- **Audit:** word windows, HUD line layout, fade updates and placement search were
  checked for per-frame allocations, string building, whole-phrase scans and
  lists without a cap. Frame updates allocated `39840` bytes over the simulated
  hour, but placement search allocated about 1 MB per phrase. `FontWordBuilder`
  built a string cache key for every letter measured. `SurfaceSearch` and
  `WordPlacement` made new candidates, shapes, pick-reason strings and temporary
  lists for each scan. `HudLineLayout` made a new plan and row list every update.
  `SurfacePainter` rebuilt the front phrase and ran grade checks too often.
- **Fix:** typed `AdvanceKey` and a bounded 2048-entry advance cache;
  reusable `WordQuery` measures, slots, curve lists and shape; reusable letter
  score and candidate pools; reusable spots, valid list and scratch query with
  static offset grids; shared pick-reason builder with fixed-point appends;
  reusable `HudLinePlan` rows and quads; cached front phrase, scaled measures,
  hit delegates, HUD plans and single-character text; static sort comparators;
  reusable chorus list; gated grade updates; cached phrase text and word-queue
  version; capped history lists (`LineGate.MaxPending = 256`,
  `LyricConductor.MaxRememberedSongs = 256`, cached patch pool limit 16);
  and no `ScaledWordMeasure` allocation in fallback placement.
- **New `HourSoakCheck`:** a simulated 1-hour session of 30 songs (11 lines x
  3 phrases each, 3588 s, 322920 frames at 90 fps) using the real placement,
  fade, retire, HUD docking and gap-fill code. Report in
  `testout/hour-soak.txt`: managed allocation delta after warmup 58.17 MiB
  (`61000800` bytes), first and last 10-song blocks equal (`20333600` bytes
  each), allocation split frame `39840`, placement `58360560`, setup/other
  `2600400`, retained heap delta `416` bytes, active list sizes at end all zero,
  cached patch pool 5 of 16, peak lists bounded, 30 / 30 songs clean, and worst
  frame time recorded. Result: PASS.
- **Checks:** the offline suite prints `3847 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Look-around dock fade and latch (1.94.0)

Hidden words now fade where they are, and docked words stay still when the
player looks around.

- **Audit:** `DockNow` moved and shrank the same wall patch into the HUD. The old
wall word vanished from its spot instead of fading there, and the docked word
did not fade in at the HUD. The docked branch and `HudOcclusionLatch` kept a
docked word from going back to the wall, but `ReorderDocked` overwrote
`HudSlot` on every update.
- **Fade in place:** `CreateDockGhost` leaves a copy of the wall word at its old
position, rotation and scale. It fades out there over the normal fade time
(`FadeSeconds`, default 1.2 s) on the game clock. It retires only after its
shown alpha reaches zero. The ghost is outside the HUD board, the cue ledger
and the word window, so it cannot make a duplicate word or block a cue.
- **HUD fade in:** the live patch moves straight to its fixed HUD slot with
`DockProgress = 1`, starts at alpha 0 and fades in at the HUD. It stays docked
until the phrase is done, then fades with its own line timing.
- **Latch:** the docked branch runs before every view and occlusion test. A
docked word stays latched until the phrase is done. Looking back at the wall or
clearing the occlusion never sends it back to the wall or makes it flicker. More
than 35% hidden uses the one-time `HudOcclusionLatch` and the same dock path.
- **Fixed HUD pose:** `HudSlot`, `HudRow`, `HudViewportX`, `HudViewportY` and
`HudCapShare` are set once. `HudPose` keeps the word at the same 2.0 m HUD
distance, same size, upright and facing the camera while the player looks
around. `ReorderDocked` no longer changes a placed slot.
- **New checks:** `LookAroundCheck` simulates a 90 fps player turning away
mid-phrase, looking back, turning away again and looking back while the phrase
is docked. It checks fade in place, one latched dock, fixed HUD slot and pose,
no early retire, no duplicate words and counts return to zero. Result: docked
once at 0.50 s; wall ghost retired at 1.70 s after its 1.2 s fade; HUD word
faded in and retired at 5.20 s; after counts surface 0, ghost 0, HUD 0. Report
in `testout/look-around.txt`.
- **Checks:** the offline suite prints `3831 checks, 0 failed.` The control app
self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
reference warning.

## HUD line wrap and safe view margin (1.93.0)

The HUD line stays inside the view and never overflows. Docked words and
gap-fill words wrap inside a safe margin.

- **Audit:** both the docked line and the gap-fill line used `HudPose`. Each
docked phrase was one sign at 2.0 m, near the left of the view, with no row
wrapping. A phrase wider than 42% of the view shrank as a whole block, so a
long phrase became small instead of moving to a new row. The stack was
re-centred from the current count every frame, so all docked words shifted
when another word docked or retired. The left edge was clamped, but the right,
top and bottom edges had no explicit safe margin check.
- **Wrapping:** `HudLineLayout` wraps words left to right with `EdgeMarginX =
0.04`, `EdgeMarginY = 0.06`, a word gap of 0.35 cap and a row gap of 0.30 cap.
A word that does not fit starts the next row at the left. Rows run top to bottom
with a gap, and no two rows overlap.
- **Shrink rule:** only a single word wider than a whole row shrinks, and it
takes its own row. Normal words keep the full 3% cap height. A 40-word line
wraps without shrinking in 16:9 and uses more rows in a narrow 0.60 view. A
28-letter word shrinks to fit one row and stays readable.
- **Fixed docked words:** `PaintPatch` stores `HudPlaced`, `HudViewportX`,
`HudViewportY` and `HudCapShare`. `AssignHudPlacement` appends the new word to
the wrapped layout and earlier docked words stay where they are. Gap-fill words
use the same path. All HUD words stay upright, face the camera at the same
2.0 m distance, and sit inside the safe margin.
- **New checks:** `HudLineCheck` covers a typical 9-word line, 40 words in
16:9, 40 words in a narrow view, one 28-letter word, mixed normal and long
words, stable earlier words when more dock, bounds with margin, row order, no
overlap and painter wiring. The short report is in `testout/hud-line.txt`.
- **Checks:** the offline suite prints `3813 checks, 0 failed.` The control app
self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
reference warning.

## Long-song clock drift and sleep resume (1.92.0)

The fallback clock is used for a browser title with no player position, or when
the media session is stale. It now takes real frame seconds and never jumps by
a sleep length.

- **Real frame seconds:** the runtime takes `Time.unscaledDeltaTime` when it is
  longer than `Time.deltaTime`, so a sleep or focus gap is seen even when Unity
  clamps its own frame delta. A normal 90 fps frame is used as it is.
- **Hitch clamp:** one frame moves song time by at most 0.1 s. A 0.5 s stall is
  paid out in 0.1 s steps over the next few frames, with at most 1.0 s owed. A
  big stall does not jump the lyrics far ahead and does not replay lines.
- **Sleep or focus gap:** a frame gap of 2.0 s or more is thrown away. The clock
  stays where it was, or resyncs to the player position on the next fresh media
  report. It does not add 30 s or 5 min of sleep length, and it does not dump a
  burst of old lines.
- **Fades across a gap:** a word retires only after its shown fade alpha has
  reached zero. On the return frame the gap is a hitch, so the fade holds; after
  that it moves at most 1/3 alpha per frame instead of finishing at once.
- **10 minute simulation at 90 fps:** steady frames keep 0.0000 s drift and the
  clock ends at 600.00 s. With a 0.5 s stall every 30 s (19 hitches), the largest
  single step is 0.1000 s, the largest lag is 0.4111 s, each hitch catches up
  smoothly in 3 to 10 frames, and the clock ends on true time. Lines never
  replay or skip.
- **Sleep simulations:** 30 s and 5 minute gaps leave the fallback clock at the
  old place, with no old line replay and no burst. A player that moved resyncs
  once to the player position; a player at the same place resumes where it was.
- **Long song check:** 8 minutes (480.8 s), 100 lines, 300 phrases at 90 fps.
  All 300 phrases are placed once and within one frame of the cue (worst delay
  0.0099 s). Live/fading, patches, taken, cached, HUD boxes and timers stay
  bounded and return to zero. First quarter mean frame time 0.0132 ms, last
  quarter mean 0.0157 ms: no timing slowdown. The short summary is in
  `testout/long-song.txt`.
- **New checks:** `LongClockCheck` covers steady drift, hitches, 30 s and 5 min
  sleep gaps, player resync, fallback resume, fades and source wiring.
  `LongSongCheck` covers the 8 minute, 300 phrase song and its report.
- **Checks:** the offline suite prints `3789 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Lyric clock under pause, seek and restart (1.92.0)

The song clock follows the Windows media session position, the local song file
position, or its own fallback clock. Pause, seek, restart and track change all
act on the same clock and word queue.

- **Pause and resume:** pause stops the clock at the player position. The
  current line, its words and its fades stay exactly as they are; a half-written
  word finishes first. Resume starts again from the player position and keeps
  the same line.
- **Seek back inside a line:** a real jump back more than 0.75 s cuts at once
  to the new place, clears the old words and rebuilds the line queue. A coarse
  player report that steps back by less (about 0.6 s in the log) only glides
  the clock, so the words do not jump.
- **Seek back before the first line:** the old line clears, no line is current,
  and nothing is queued until the first cue.
- **Seek forward past several lines:** the old words and queue clear, and the
  due line is selected at once. The 1.5 s catch-up rule drops skipped lines
  that are more than 1.5 s late instead of replaying them.
- **Restart from the beginning:** every placed phrase, HUD word, ghost line and
  Canvas word clears. Line 0 is queued once, and the first line is not
  duplicated.
- **Track change:** the new track clears the old words and queue, loads its own
  saved offset and `[offset:]` header once, and starts at its own position.
- **Offsets applied once:** the saved per-song offset and the LRC `[offset:]`
  header stay applied once after pause, resume, seek, restart and track change.
  StartNow no longer writes its temporary shift into `LyricOffsets.txt`.
- **Stale player data:** a stale media session no longer sets a new song at an
  extrapolated old position. The song starts at 0:00 on the fallback clock.
- **New `ClockEdgeCheck` (59 checks):** pause and resume; seek back inside a
  line while playing and while paused; seek back before the first line; seek
  forward past several lines; the 1.5 s catch-up drop; restart with no
  duplicate first line; track change with no old words; offset and `[offset:]`
  header applied once; stale-session fallback clock; StartNow saved offset;
  and source wiring.
- **Checks:** the offline suite prints `3789 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Bad or missing files (1.92.0)

Every file the mod reads or writes is safe when it is missing, empty, corrupt,
has the wrong encoding, has a huge number or is read-only.

- **Safe default:** a missing, empty or bad file gives a good default. The mod
  says it is a default in one plain line in the error area or log. It does not
  throw or crash the plugin.
- **Backup first:** a corrupt or empty file is not silently overwritten. The mod
  copies it to `<name>.bad-<time>` and starts fresh, like the config backup.
  A read-only file is left in place and the mod says why.
- **Files covered:** `com.freebuff.liftofflyrics.cfg` / BepInEx config, `LyricOffsets.txt`,
  `Songs.txt`, `control\status.txt`, `control\commands\*.cmd`, the `lyrics`
  folder and cache, the `Music` folder and playlists, and the logs and reports.
- **Bad values:** an offset above 10.0 s is rejected and backed up. Bad status
  numbers fall back to safe values. Broken characters and unknown presets in a
  command are rejected. A partly bad offsets or songs file keeps its good
  lines.
- **Text encoding:** UTF-8 is normal and a UTF-8 BOM is accepted. Lyric files,
  playlists and `Music` files with Latin-1 accents are read with a plain note.
  UTF-16 and other wrong encodings are reported as corrupt, backed up and
  replaced with a good default.
- **Control app:** a missing, empty, corrupt, read-only or old `status.txt`
  shows a clear status in the app. It does not crash. An old or invalid `.cmd`
  file is ignored, backed up, logged once and removed after 10 s.
- **Checks:** `ResilienceCheck` adds 58 offline checks for missing, empty,
  garbage bytes, wrong encoding, huge offset, read-only, corrupt `status.txt`,
  old `.cmd` file and the safe write and backup helpers.

## Full-song soak (1.88.0)

A whole song runs headless and checks for growth and leaks.

- **Audit of a whole song:** 60 phrases of 3 words over 20 lines and 210.1 s
  (3.5 min) at 90 fps. The player walks, turns and stands still. The run uses
  the real surface search, phrase layout, line timing, word window, HUD docking
  and HUD gap fill code.
- **Leak fix:** after the last phrase retired, `SurfacePainter` could keep the
  last `_taken` spots, `_boxes`, `_wordShapes`, `_hudItems`, `_hudChain`,
  `_dockTargets` and `_lastPlacedPatch`. `Retire` now clears them when the last
  patch retires, and `UpdateDock` clears the HUD lists when there is no current
  line.
- **New `SongSoakCheck` (18 checks):** 60 phrases placed, 0 skipped, 0
  duplicates, 0 cue misses (worst placement delay 0.010 s), 0 appear misses
  (worst appear delay 0.021 s). Max live at once 5 (peak live 3, peak fading
  3), max taken spots 4, max painter patches 5, max cached objects 5 (cap 16),
  max HUD boxes 3, max timers 5. After the song: live 0, fading 0, taken 0,
  patches 0, HUD boxes 0, docked 0, timers 0; cached objects 5 (bounded pool).
- **Report:** `testout/soak.txt` prints phrases placed, max live at once, and
  counts before and after the song.
- **Checks:** the offline suite prints `3789 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Lyric file tolerances (1.87.0)

Odd lyric files never break placement or the text fit.

- **Audit of the .lrc parser and phrase builder:** a UTF-8 BOM at the start of a
  `.txt` file made `LooksLikeLrc` fail, so a BOM LRC file with a `.txt` name was
  read as plain text and its timestamps became text. A BOM plain text file also
  kept the BOM on its first line. The `.lrc` parser already handled BOM, CRLF
  and mixed line endings, curly punctuation, accents, long words, 12-word lines
  and 1000-line files.
- **Fix:** `LrcParser.LooksLikeLrc` and `PlainText.Parse` now strip a leading
  BOM, so a BOM `.txt` file with LRC timestamps is sniffed as LRC and a BOM
  plain text file starts with clean text. No timestamped line with text is
  dropped.
- **New `LyricToleranceCheck` (36 checks):** BOM `.lrc`, BOM `.txt` sniffing and
  BOM plain text; CRLF, LF and CR mixed line endings; curly apostrophe, curly
  quotes and dash; accented letters; a 40-character word on its own; a 12-word
  line; and a 1000-line file. It also checks per-letter fit, line wrap left to
  right, the 40-character word and a 3-long-word phrase on the air panel, view
  fit and HUD width fit.
- **Fit result:** the 40-character word fits by per-letter fit and gets a valid
  air panel at 10.839 m of 10.839 m; the 3-long-word phrase fits the whole
  phrase on the air panel at 10.839 m of 10.839 m; both fit the HUD width
  limit; the 12-word line wraps left to right in 5 rows with no word past the
  row edge.
- **Checks:** the offline suite prints `3789 checks, 0 failed.` The control app
  self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors;
  app build: 0 warnings, 0 errors. SourceCheck builds with the existing MSB3245
  reference warning.

## Retire safety (1.86.0)

No live word is removed early. The air fallback no longer clears the oldest
live word when the whole screen is full.

- **Audit of 1.85.0:** when the whole screen was full, `TryPlaceFallbackWord`
  called `RetireOldestForFallback` and removed the oldest live non-fading word
  at once to make room for the air panel. That broke the rule that no word may
  be removed before its own time and fade end. Other paths could also remove a
  live word early: docked old-line words were retired at the next line start,
  `DockNow` retired other docked words, `TrimDocked` retired the earliest
  docked word while live, and `RetireSoon` could shorten a word's fade.
- **New 1.86.0 rule:** no live word is removed before its own time and fade end.
  The air fallback no longer retires a live word. If every in-view spot is busy, the
  new phrase waits in the queue for the next free spot, or goes to the HUD
  through the 35% occlusion rule, or uses the oldest word's spot only after that
  word has fully faded and retired. `LineLife.CanRetire` is true only at or after
  `HideAt`. `RetirePatchWhenDue`, `TrimDocked` and `RetireSoon` keep the word's
  own `HideAt`; docked words fade out on their own timing.
- **Kept rules:** phrases are 3 or 1 words on one surface row or one air panel.
  Local placement from 1.81.0 keeps the 15 m / 60 deg limit. Phrase page movement (1.85.0)
  keeps rows in the readable band 1.5 m around eye level,
  ignores the anchor out of range or out of view, and starts a new column on
  the same wall when the next row would fall below it. A close spot on the
  same surface is still tried before the centre-first air panel. The lyric page
  keeps the same left edge, cap size and row gap.
  Words never move once placed. Words face the player and stay upright. Local
  placement from 1.81.0 keeps the 15 m / 60 deg limit and picks the free spot
  nearest the centre of the view when starting fresh. The 35% HUD rule and the
  1.83.0 same-surface, cleaner-wall, fading phrase and freed spot reuse rules
  stay the same. Phrase placement from 1.82.0 still puts one whole phrase on
  one surface row or one air panel. Phrase spacing from 1.83.0 still keeps
  the 0.5 m line gap clear of every live and fading phrase. Phrase page from
  1.84.0 still keeps the same left edge, cap size and row gap while the lyric
  page follows on. Phrase page movement from 1.85.0 still ignores the anchor
  out of range or out of view, keeps rows in the readable band, and starts a
  new column on the same wall when the next row would fall below it.

## Checks and build

- Offline suite: `3866 checks, 0 failed.` New 1.96.0 checks:
  - `SongEndCheck`: last line hold and fade, stop during the last line, lyrics shorter than track (instrumental outro), and immediate repeat of the same song. Every case asserts all active counts return to zero and stays
    zero; the report is written to `testout/song-end.txt`. Conductor checks
    cover pause holding, a track ending before the last line hold ends, a
    closed player, paused restart, seamless loop and the same song after
    `Ended`.
- Earlier 1.95.0 checks (`3847 checks, 0 failed.` at that release):
  - `HourSoakCheck`: simulated 1-hour session of 30 songs, 990 phrases, 322920
    frames at 90 fps. Checks allocation delta after warmup stays under the cap,
    first and last 10-song blocks match, retained heap is small, worst frame
    time and per-song timing limits, all active counts return to zero, cached
    patch pool stays bounded, and the report is written to
    `testout/hour-soak.txt`. Result: PASS with 58.17 MiB allocation delta.
- Earlier 1.94.0 checks (`3831 checks, 0 failed.` at that release):
  - `LookAroundCheck`: simulated 90 fps player turns away mid-phrase and looks
    back. Checks wall fade in place, one latched dock, fixed HUD slot and pose,
    no early retire, no duplicate words and counts back to zero at the end.
    Report in `testout/look-around.txt`.
- Earlier 1.93.0 checks (3813 checks at that release):
  - `HudLineCheck`: typical 9-word line, 40 words in 16:9, 40 words in a
    narrow 0.60 view, one 28-letter word, mixed normal and long words, stable
    earlier words when more dock, every quad inside the safe margin, rows top to
    bottom and left to right, no row or word overlap, and painter wiring.
    Report in `testout/hud-line.txt`.
- Earlier 1.92.0 checks (3789 checks at that release):
  - `LongClockCheck`: 10 min at 90 fps steady and with 19 hitches of 0.5 s;
    30 s and 5 min fallback sleep gaps; player-position resync and resume;
    a slow-poll gap; fades across a gap; and source wiring.
  - `LongSongCheck`: 8 minutes (480.8 s), 100 lines, 300 phrases at 90 fps.
    300 placed, 0 skipped, 0 duplicates, 0 cue misses (worst delay 0.0099 s),
    no count growth, no timing slowdown, and `testout/long-song.txt`.
  - `ClockEdgeCheck` (59 checks): pause and resume; seek back within a line;
    seek back before the first line; seek forward past several lines; restart
    from the beginning; track change; per-song offset and `[offset:]` applied
    once; stale session fallback clock; StartNow saved offset; and the 1.5 s
    catch-up drop with no old line replay; source wiring.
- Earlier 1.89.0 checks:
  - `ResilienceCheck` (58 checks): safe read of a missing, empty, corrupt or
    wrong-encoding file; Latin-1 fallback and UTF-8 BOM; `.bad-<time>` backup
    and atomic write; read-only refusal; config, offsets, songs, status,
    commands, lyrics, cache, Music, playlist and logs; one plain line; wiring
    for the plugin, runtime, bridge and control app.
- Earlier 1.88.0 checks:
  - `SongSoakCheck`: 60 phrases of 3 words over 3.5 min at 90 fps with the
    player walking, turning and standing still. It checks 60 placed, 0 skipped,
    0 duplicates, 0 cue misses, 0 appear misses, bounded live/fading/taken/
    patches/cached/HUD/timers, and zero live, taken, patches, HUD boxes and
    timers after the last phrase fades. Report in `testout/soak.txt`.
  - `SurfacePainter` source check: `Retire` clears the last-phrase state when
    the last patch retires, and `UpdateDock` clears the HUD lists when there is
    no current line.
- Earlier 1.86.0 checks:
  - `RetireSafetyCheck`: `LineLife.CanRetire` is false before `HideAt` and true
    at `HideAt`; a full word window does not fade a live word in its own time;
    the old word is removed only after its fade ends (15.70 s); the air fallback
    has no `RetireOldestForFallback` and no `Retire(` call; the painter uses
    `RetirePatchWhenDue` and `LineLife.CanRetire` on docked and window paths.
  - `SimulatedPlayerCheck`: 10 phrases of 3 words while the simulated player
    walks forward, turns, and stands still. Report in
    `testout/simulated-player.txt`: Distinct wall surfaces: 3; Distinct spots:
    10; 1 air panel; distance at placement 6.90 m to 10.00 m; 1 phrase on the
    air panel; 3 rows below, 3 new columns, 4 fresh centres. Every spot is
    within 15 m and 60 deg, every phrase is on one surface, and rows follow the
    page rule.
- Control app self-check: `22 checks, 0 failed.`
- Plugin build: 0 warnings, 0 errors. App build: 0 warnings, 0 errors.
- SourceCheck builds with the existing MSB3245 reference warning.

## Test end of song and stopping music on Windows

1. Play a song with lyrics near the end. Watch the last line. It must stay up
   long enough to read, then fade out over about 1.2 s. No word, HUD box, ghost
   or old spot may stay on screen after the fade.
2. Play a song with an instrumental outro after the last lyric line. The last
   line must fade and clear at its normal time. Nothing may stay up or come back
   during the outro.
3. Play the same song again at once (repeat one or click play at 0:00). The new
   play must start at 0:00 with only the new words. No old word, HUD box or
   queue from the last play may show.
4. While the last line is on screen, pause the player. The words must hold
   still. Press play again. The words must carry on on the same line. If the
   track ends before the last line finishes, let it end: the last line must
   still finish its hold and fade, then clear.
5. While words are on screen, close the player or stop the music. The words
   must fade out and clear within a short time. They must not stay frozen on
   the walls. Ads or a short title blip must still keep the current words.
6. Check `BepInEx\LogOutput.log` for errors and run F10 diagnostics. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
   game folder.

## Test steady frame cost on Windows

1. Play three or four full songs in a row. Watch for steady fade smoothness and
   word placement. Frame time must not get slower over the session.
2. Turn away and back while phrases play, and let words dock to the HUD. The HUD
   line must wrap and stay in the same place while more words dock.
3. Let a long song run, then start another song. No word, HUD box or old spot
   may stay on screen after the last phrase fades.
4. Press F10 and check the diagnostics report, then run
   `LiftoffLyricsControl.exe --selftest` with the game closed. It must print
   `22 checks, 0 failed.` and exit with code 0.
5. Check `BepInEx\LogOutput.log` for errors. Send the log if a frame hitch or
   memory growth shows up. Unzip `LiftoffLyrics-1.96.0.zip` into a new folder
   first, then copy it over your game folder.

## Test the look-around dock on Windows

1. Play a song with clear words on a wall. While a phrase is still in its own
time, turn away until the phrase leaves the view. The old wall words must fade
out where they are, over the normal fade time. They must not vanish at once or
slide across the view.
2. At the same time, a docked copy must fade in at the HUD. It must start dim
and become bright, not pop on at full brightness.
3. Turn back to the wall while the phrase is still docked. The phrase must stay
on the HUD. It must not go back to the wall or flicker between the wall and the
HUD.
4. Turn away and back several times while the phrase is docked. The docked
word must stay in the same HUD slot with the same size. It must stay upright,
face the camera and keep the same 2.0 m HUD distance. It must not jump or be
placed again.
5. Let a phrase be blocked by more than 35% while you look at it. It must dock
once and stay docked. Clearing the block or looking around must not send it
back to the wall.
6. Let the phrase reach its end. The HUD word must fade and leave at the normal
time. No old wall word, docked word or ghost may stay behind. Start another
song and check that nothing from the old song remains.
7. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
game folder.

## Test the HUD line on Windows

1. Play a song with a long line of words. Let some words dock to the HUD by
turning away or letting the screen fill. Every HUD word must stay fully inside
the view with a clear margin on all four sides. No word may touch or pass the
screen edge.
2. Use a narrow field of view or a narrow window. The HUD line must wrap to more
rows, left to right. Rows must run top to bottom with a gap and must not
overlap.
3. Put one very long word in a lyric file and let it dock. Only that word may
shrink; it must stay on one row and stay readable. Normal words beside it must
keep the normal size.
4. Let one word dock, then let more words dock. Earlier docked words must stay
where they are and must not shift up, down or sideways.
5. Watch a gap-fill word appear between two docked words. It must use the same
safe margin and wrap layout, with no overlap and no shift of the words already
placed.
6. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
game folder.

## Test long-song clock and sleep resume on Windows

1. Play a browser song through YouTube (Chrome) with no local file, so the
   fallback clock runs. Watch for 8 minutes or use a long song. Phrases must
   stay on time and never replay or skip.
2. On a long song, let the game lose focus for 30 s, then come back. The words
   must not jump ahead by 30 s and no burst of old lines may show. A fade in
   progress must finish smoothly, not vanish at once.
3. Pause the song, put Windows to sleep for at least 5 minutes, wake the PC and
   resume the game. If the player stayed at the same place, the current line
   must resume where it was. If the player kept playing, the words must resync
   to the new player position once, with no old line replay.
4. Run a long song with 300 phrases or a dense lyric file. Check that phrase
   counts, live words, HUD boxes and timers stay flat over the whole song and
   return to zero at the end. The short offline summary is in
   `testout/long-song.txt`.
5. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
   game folder.

## Test the lyric clock on Windows

1. Play a song, then pause it. The current line and its fade must stay exactly
   where they are. Resume must continue from the same place and line.
2. Play inside a line with several words already up, then click back a small
   amount (still inside the same line, more than about 1 s). The old words must
   clear and the line must start cleanly at the seeked place.
3. Pause and seek back inside the same line. The line must move at once to the
   seeked place, not wait for resume.
4. Play a song with an instrumental intro, then click back before the first
   line. No line must show and nothing may wait in the queue; the first line
   must come on at its cue.
5. Play near the start, then click forward past several lines. The old words
   must clear and the line due at the new place must show at once. No old line
   may replay late after a jump of more than 1.5 s.
6. Play partway into a song, then press restart or seek to 0:00. Every old
   phrase must clear and the first line must show once, not twice.
7. Let the player move to a different song. The old words must clear and the new
   song must start at its position with its own lyrics.
8. Set a per-song offset with the control app or Numpad 7/8, and use an `.lrc`
   file with `[offset:+500]`. Pause, resume, seek, restart and change track.
   The offset and header must each apply once, not add again. Check
   `LyricOffsets.txt` keeps the value after StartNow.
9. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
   game folder.

## Test on Windows

1. Play a song with clear gaps between phrases. Watch phrase 2 appear while
   phrase 1 is still in view. Phrase 2 must sit one row below phrase 1 on the
   same wall, with the same left edge and cap size when the wall has room.
2. Fill the screen with live phrases, then let a new phrase arrive. No live
   phrase may vanish early. The new phrase must wait for a free spot, use the
   HUD through the 35% occlusion rule, or use a spot only after its old word
   has fully faded.
3. Watch a word near the end of its line. It must stay for its own time and
   fade out over its full fade. It must not disappear early when the screen is
   full or when the next line starts.
4. Walk away from phrase 1 until it is more than 15 m away or more than 60 deg
   off the view direction. Let the next phrase appear. It must start fresh near
   the new view centre, not pull back to the old wall.
5. Turn away from phrase 1 until it leaves the screen. Let the next phrase
   appear. It must start fresh near the new view centre.
6. Watch several phrases in a row on one wall. Rows must stay in the readable
   band around eye level. When the next row would fall below the band, a new
   column must start on the same wall at its top row near the view centre, not
   stack down at your feet.
7. Look at a narrow wall or the bottom of a wall. If no new-column wall spot
   fits, the next phrase must appear on the centre-first air panel.
8. Check that words still face you, stay upright, keep groups of 3 or 1, stay
   within 15 m and near the view centre, do not overlap live or fading words,
   and do not overlap the HUD more than 35%.
9. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
   game folder.

## Test bad and missing files on Windows

1. Close the game. Rename `LyricOffsets.txt` to `LyricOffsets.bak`. Start the
   game and play a song. Offsets must be 0.0 s. The error area or log must say
   the default is used once. No crash.
2. Close the game. Put garbage bytes in `LyricOffsets.txt`. Start the game.
   Check that a `LyricOffsets.txt.bad-<time>` file is there, a fresh
   `LyricOffsets.txt` is written, and offsets are 0.0 s. No crash.
3. Put `3:99` or `999999` as an offset and start the game. The bad offset must
   be rejected, backed up and replaced by 0.0 s, with one plain line.
4. Make `control\status.txt` empty or put garbage in it. Start the game and
   open `LiftoffLyricsControl.exe`. The app must show a clear status, never a
   crash. The mod must back up the old status to `status.txt.bad-<time>` and
   write a fresh one.
5. Put an old command file with `action=fly_away` in `control\commands\`, wait
   10 s, then open the control app. The command must be ignored, backed up to
   `.bad-<time>`, logged once and removed. The app must show a clear status.
6. Right-click `logs\report.txt` or `com.freebuff.liftofflyrics.cfg`, choose Properties and
   tick Read-only. Start the game and press F10. The file must not be
   overwritten. The mod must say it is read-only once and keep working.
7. Put a UTF-16 `.lrc` file in `lyrics\`. Play that song. The file must be
   skipped with one plain line. Other songs must still work.
8. Set the `Music` folder to a path that is a file, or make a `.m3u` playlist
   empty or garbage. The mod must show one plain line and keep working.
9. After each test, check `BepInEx\LogOutput.log` for one plain line per bad
   file and no exception stack. Send that log and any `.bad-<time>` file names.

## Test the full-song soak on Windows

1. Play a song that lasts 3 to 4 minutes. Walk, turn and stand still while it
   plays. Every phrase must appear at its cue time, not late and not twice.
2. Watch the end of a phrase. It must fade out over its normal fade and must
   not vanish early. A phrase must not be skipped when the screen is busy.
3. Turn away from the current phrase. It must dock to the HUD and keep lyric
   order with no gap. The HUD must show at most three docked words.
4. After the last phrase has fully faded, no word, HUD box or old spot may stay
   on screen. Start another song and check that the old song leaves nothing
   behind.
5. Check F10 diagnostics and the control app self-test. Unzip
   `LiftoffLyrics-1.96.0.zip` into a new folder first, then copy it over your
   game folder.

## Test odd lyric files on Windows

1. Put a `.lrc` file with a UTF-8 BOM in the `lyrics` folder. Play it. The
   words must show at the right times, not as raw `[00:01.00]` text.
2. Rename a copy of that BOM `.lrc` file to `.txt`. Play it. It must still be
   read as timed LRC, not as plain text.
3. Use a file with CRLF, LF and CR mixed line endings. Every timestamped line
   must show in order.
4. Use a file with curly apostrophes, curly quotes, dashes and accented letters.
   The words must show with their letters, not as gaps or boxes.
5. Use a line with one 40-character word on its own. It must fit the view or
   the air panel, never run off the screen or the HUD.
6. Use a line with 12 words. All 12 words must show in order, wrapped left to
   right on rows, with no word cut off.
7. Use a 1000-line file. It must load and play without a freeze or a dropped
   timestamped line.

## Keys and files

See `docs/CONTROLS.md` for every key and the control app buttons. Full-song
soak from 1.88.0 is active: the painter clears its last-phrase state when the
last phrase retires, and the offline soak checks 60 phrases for growth and
leaks. Lyric file
tolerances from 1.87.0 are active: BOM, CRLF and mixed endings, curly
punctuation, accents, long words, 12-word lines and 1000-line files parse and
fit without overflow. Retire safety from 1.86.0 is active: no live word is
removed early, and the air fallback waits instead of clearing a live word. Phrase page movement from 1.85.0 is
active: the anchor is ignored out of range or out of view, rows stay in the
readable band, and a new column starts on the same wall when the next row would
fall below it. Phrase page from 1.84.0 is still active: same left edge, cap
size and row gap while the page follows on. Phrase spacing from 1.83.0 is still
active: keep 0.5 m from a fading phrase and use the same surface first with a
cleaner wall at about the same distance. Phrase placement from 1.82.0 is still
active: each cue is one whole phrase on one surface row or one air panel. Local
placement from 1.81.0 is still active: the scan is limited to 15 m and 60
degrees and picks the free spot nearest the centre of the view when starting
fresh. Old install notes are not kept in the public repository; they stay in git
history. This file matches the 1.161.89 zip.
