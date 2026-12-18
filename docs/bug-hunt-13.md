# Bug hunt 13 - Liftoff Lyrics 1.137.0

Read-only review of the 1.137.0 tree (commit `66da53c`, round 25). No code or existing doc was changed. No build or test was run. `T:` and `D:` were not touched. Earlier reports (`docs/bug-hunt-11.md`, `docs/bug-hunt-12.md`) were read first so this report does not repeat fixed findings.

Note on location: the worktree checked out at `66da53c` (`/workspace/chats/f2b6c3ba3b26374b546f86e6`) is owned by another chat and is read-only from here. This report was written in this chat's worktree (`docs/bug-hunt-13.md` on branch `freebuff/18981c017d55c8e3800202d4`), whose tree is identical to `66da53c` (`git diff 66da53c HEAD` is empty).

Count: **6 Medium** (6 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | Medium | Offset timing | `StartNow()` with a negative live offset does not start line one now in the no-media branch |
| 2 | Medium | Remember timing off | Align and the app status tell a Remember-timing-off user to "Press Save", which always refuses |
| 3 | Medium | Offset saving | A failed `LyricOffsets.txt` write still shows as "Saved for this recording" in the app and report |
| 4 | Medium | Songs.txt / look | Colour change still says "saved for this song" when `Songs.txt` is off or the write failed |
| 5 | Medium | Tap sync / Songs.txt | A failed tap clear in `Songs.txt` is silent; an old tap shift comes back and overrides the saved offset |
| 6 | Medium | Docs vs code | Troubleshooting still gives wrong offset-limit text, wrong Numpad 9 wording, and the wrong F3 save scope |

## 1. Medium - StartNow with a negative offset skips the start

**What goes wrong:** In `StartNow()`, the branch used when the clock does not follow the media player runs `_clock.Start(_clock.Offset)`. `LyricClock.Start(at)` stores `Position = Math.Max(0.0, at)`, so a negative offset becomes `Position = 0`, but `Offset` keeps its negative value. The words follow `Time = Position - AppliedShift = 0 - Offset`, which is positive. So the words start `-Offset` seconds into the song instead of at 0:00. `RestartFromClock()` then calls `SkipGoneCues()`, which drops any cue before that time, so the first line itself can be skipped.

**Trigger:** A song plays from a source with no playback position (for example a browser title, where `StartSong` sets `_usingMediaPosition = false`), or a second `StartNow` after the first one switches `_usingMediaPosition` to false. The recording has a negative live or saved offset, for example `-2.0 s` set with Numpad 7 or an early F3 align. Press Numpad + / Numpad - (`StartNow`). The clock starts at `Time = 2.0`, so line one (at 0:00) is gone and the words show line one's tail or line two.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:785-788` (else branch at 787), `src/LiftoffLyrics.Core/LyricClock.cs:42-51` (`Start` clamps `Position` to 0), `src/LiftoffLyrics.Core/LyricConductor.cs:806-821` (`RestartFromClock` / `SkipGoneCues`).

**Suggested fix:** In the non-media branch make `Time` zero for negative offsets too: reset the live offset before starting at 0, or set it to `Math.Max(0.0, _clock.Offset)` before `Start`. For example `_clock.SetOffset(0.0); _clock.Start(0.0);` keeps the saved file unchanged and matches the media branch, which also changes only the live offset. Add a `Round25Check` / `ClockEdgeCheck` case with a saved `-2.0 s` offset and no media position.

## 2. Medium - Remember timing off: Align and status say "Press Save" although Save always refuses

**What goes wrong:** With `Remember timing per song = off`, `InitMemory()` leaves `_nudges == null`, and `EnsureNudges()` deliberately returns false without creating it. `AlignFirstLineCore()` still applies the align live, then checks `saved = _nudges != null && _nudges.LastSaveOk`, which is false. It reports `UserMessages.OffsetSaveUnavailable` because `_nudges == null`: `cannot save the offset yet`. That message names the wrong cause: Save will never work while the setting is off. It also sets `_alignedKey = RecordingIdentity()` and a hint `aligned: first line at now` with no "not saved". `WindowOffsetStatus` then takes the nonzero-shift path, sees `_nudges == null`, and returns `Not saved yet. Press Save.` Pressing Save calls `WindowSaveOffset()`, which refuses with `cannot save the offset yet` again. The round 25 doc claim that "Align still applies live and reports not saved" is not true in the app status or in the message wording.

**Trigger:** Turn `Remember timing per song` off. Start the game. Play a song with an extra intro, press F3 at the first sung line. The offset applies live, an error says `cannot save the offset yet`, and the control app Offset status says `Not saved yet. Press Save.`; pressing Save does nothing but show `cannot save the offset yet` again.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:6336-6345` (`AlignFirstLineCore`), `6259-6276` (`WindowOffsetStatus`), `6394-6397` (`WindowSaveOffset`), `6291-6298` (`EnsureNudges`), `src/LiftoffLyrics.Core/UserMessages.cs:28`.

**Suggested fix:** Treat "Remember timing is off" as its own state. In `AlignFirstLineCore`, report a plain message such as `aligned; timing memory is off, so it is not saved` and do not log `saved`. In `WindowOffsetStatus`, when `_settings != null && !_settings.RememberTiming.Value` (or `_nudges == null`), return `Timing memory is off; aligned for this session only.` instead of `Not saved yet. Press Save.` Keep `OffsetSaveUnavailable` for the real "not ready yet" case only.

## 3. Medium - A failed `LyricOffsets.txt` write still shows as "Saved" in the app and report

**What goes wrong:** `NudgeFile.SetKey()` stores the new value in `_values` (line 505) and then calls `Save()`. If the file is read-only or the write fails, `Save()` sets `LastSaveOk = false` but the new value stays in memory for the session. `WindowOffsetStatus` checks "saved" by comparing `RecordingOffsets.Get(_nudges, ...)` (the in-memory value) with the live shift; they match, so it returns `Saved for this recording.` or `Aligned first line to now; saved for this recording.` The F10/F7 report (`facts.Offset`, line 5183-5188) also prints `saved <value>` from the same in-memory store without checking `LastSaveOk`. So after the one error, the control app and the report keep saying the offset is saved although the file was never written and the offset will be gone after restart.

**Trigger:** Make `LyricOffsets.txt` read-only (or lock its folder). Press Numpad 8 (or F3) during a song. The in-game error or align message says `could not save the offset` / `aligned, but could not save the offset`. The next control-app status and the report still say `Saved for this recording.` because the new value is already in `_values`.

**Where:** `src/LiftoffLyrics.Core/NudgeStore.cs:505-506` and `609-640` (`Save` failure keeps the memory value), `src/LiftoffLyrics/LyricRuntime.cs:6267-6273` (`WindowOffsetStatus`), `5182-5190` (report facts).

**Suggested fix:** Do not treat the in-memory value as saved. Either restore the previous `_values` entry when `Save()` fails, or track the last failed/saved value (or a "dirty" set) in `NudgeFile` and have `WindowOffsetStatus` and the report facts check that state, not just `Get(...) == shift`. Then the status can say `Not saved (could not save LyricOffsets.txt).`

## 4. Medium - Colour change says "saved for this song" even when nothing was written

**What goes wrong:** `SaveSongLook()` returns at once when `_songs == null` (which is the case whenever `Remember timing per song = off`, because `InitMemory()` returns before creating `SongStore`), and ignores the result of `_songs.SetLook(...)` (read-only `Songs.txt`). `NextColour()` calls `SaveSongLook()` and then logs `Colour: <hex>, saved for this song.` based only on `HasSong()`. `NextStyle()` also calls `SaveSongLook()` with no result check. `SongStore.LastSaveOk` was added in round 25 for this area, but these look paths do not use it.

**Trigger:** Case A: `Remember timing per song = off`; play a song and press F6 / Shift+style. The colour changes live and the log says `saved for this song`, but `Songs.txt` is not written and the next play uses the normal colour. Case B: `Songs.txt` is read-only; press F6. `SongStore.Save` logs `Songs: Songs.txt could not be saved ... the look is kept for this session only`, but the very next log line says `saved for this song`.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:5744-5752` (`NextColour`), `5832-5841` (`SaveSongLook`), `5614-5625` (`NextStyle`).

**Suggested fix:** Make `SaveSongLook()` return `bool` (`false` when `_songs == null` or `!_songs.LastSaveOk`). In `NextColour`/`NextStyle`, only log `saved for this song` when it returns true; otherwise say `live only; not saved` (and for `Remember timing` off, say timing memory is off).

## 5. Medium - A failed tap clear leaves a stale tap shift in `Songs.txt` that overrides the new offset

**What goes wrong:** `Nudge()` absorbs an active tap shift into the manual offset, saves the new offset to `LyricOffsets.txt`, and then calls `ForgetTapShift()`, which calls `Songs.ClearTap(...)`. `StartNow()` and `AlignFirstLineToNow()` also call `ForgetTapShift()`. `SongStore.ClearTap()` sets `LastSaveOk = false` and calls `Store`, but no caller checks the result: `ForgetTapShift` in `LyricConductor` ignores it, and runtime `Nudge()` checks only `_nudges.LastSaveOk` (the offsets file). If `Songs.txt` cannot be written, the entry is removed from memory but stays on disk. On the next play `StartSong()` restores the old tap shift from `Songs.txt`, and `LyricClock.AppliedShift` prefers `TapShift` over `Offset`, so the old tap timing wins over the offset that was just saved. `Ctrl+F1` and the log also claim the tap shift was forgotten.

**Trigger:** `Songs.txt` is read-only and a song has a saved tap shift `+0.2 s` in it. Play the song, then press Numpad 8 (nudge `+0.1 s`). The words move to `+0.3 s`, `LyricOffsets.txt` is written with `0.30`, and the app says saved. Restart the game and play the song again: `Songs.txt` restores the old tap `+0.2 s`, and the words are back at the old timing even though `LyricOffsets.txt` holds `0.30`. The same applies after Ctrl+F1, StartNow and F3 align.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:754-767` (`ForgetTapShift`), `641-677` (`Nudge`), `770-792` (`StartNow`), `684-710` (`AlignFirstLineToNow`); `src/LiftoffLyrics.Core/SongStore.cs:324-337`; `src/LiftoffLyrics/LyricRuntime.cs:7144-7167` (`Nudge` error check).

**Suggested fix:** Have `ISongStore` / `SongStore` report the tap clear result (`ClearTap` return `bool`, or expose `LastSaveOk`) and surface it where `ForgetTapShift` is called; for example make `Nudge`/`StartNow`/`AlignFirstLineToNow` expose whether the clear failed and have the runtime show an error such as `could not update Songs.txt; the old tap shift may come back`. Do not log "forgotten" or "saved" when the clear failed.

## 6. Medium - Troubleshooting extra-intro and offset text does not match the code

**What goes wrong:** `docs/TROUBLESHOOTING.md` still has three statements that contradict the running mod:

- Line 100 says a nudge at the limit shows `offset limit is 600.0 s`. The actual message is `offset must be between -600.0 and 600.0 s` (`UserMessages.OffsetLimited`; `docs/CONTROLS.md:192` already has the right text).
- Line 108 says `Press F3 at the first sung line, or press Numpad 9 to clear the old value and set it again.` Numpad 9 ("Forget the timing for this recording") only clears the live and saved offset; it does not set a new value. The player must press F3 or nudge after it.
- Lines 127-132 (extra-intro step 8) say F3 "saves the exact offset for that song". In this release it saves per audio length (recording key) and only when `Remember timing per song` is on; with the setting off the align applies live only and is not saved. Line 162 in the same file says per audio length, so the page contradicts itself, and the Remember-timing-off case is missing from the fix steps.

**Trigger:** A player with an old unmarked `LyricOffsets.txt` follows section 3 step 1, presses Numpad 9 to "clear the old value and set it again", and ends at 0.0 s with no new offset. A player with `Remember timing per song = off` follows step 8, presses F3, and expects the offset to be saved; after restart it is gone. A player searching the log or hint for `offset limit is 600.0 s` will not find it.

**Where:** `docs/TROUBLESHOOTING.md:100`, `:108`, `:127-132`; compare `src/LiftoffLyrics.Core/UserMessages.cs:30`, `docs/TROUBLESHOOTING.md:162`, `docs/CONTROLS.md:38,192`.

**Suggested fix:** Use the real limit message at line 100; change line 108 to say press Numpad 9 to clear the old value, then press F3 at the first sung line (or nudge) to set it again; change lines 127-132 to say the offset is saved for this audio length when `Remember timing per song` is on, and applies live only when it is off. Add a `PublishCheck` assertion for `UserMessages.OffsetLimited` text in Troubleshooting and for the corrected Numpad 9 wording, and make the release-doc check fail on the old phrase `or press Numpad 9 to clear the old value and set it again`.

## Checked, no High or Medium fault found

- **Remember timing off at startup (`EnsureNudges`, `InitMemory`, `StepOffsets`):** with the setting off, `_nudges`, `_songs` and `_conductor.Nudges/Songs` stay null; nudge, tap sync, look change and align do not create or write `LyricOffsets.txt` or `Songs.txt`, and Save refuses before writing. Only the wrong status/message wording is reported above (finding 2 and finding 4). Note (not counted): the setting is read only at startup; a live edit of the config file while the game runs is not explicitly handled, but BepInEx config reload is not used by the mod's own menu.
- **`scripts/package.ps1` and `scripts/package.bat`:** 29 manifest entries all resolve to existing sources; the payload map covers every `BepInEx/...` entry; staged-vs-manifest compare, missing-file failure, temp staging cleanup in `finally`, and version read from the plugin csproj are correct. `package.bat` captures `%ERRORLEVEL%` before `popd` and `pause` and returns it with `exit /b %RC%`. No fault found in the changed lines.
- **Release docs version check (`PublishCheck` section 11):** all nine release docs name 1.137.0 and the stale list guards the current phrases; only minor wording gaps exist (the check label at line 308 still says `1.135.0`, and the check does not verify runtime message text; see finding 6).
- **LyricRuntime ordering and lifetime:** `Tick` order (keys, media, song, offsets, control), `Shutdown`/`OnDestroy` cleanup order, `ControlBridge` background status writer (background thread, guarded lock), `MediaSource` watcher start/restart/kill and `Dispose`, and `LocalMusic`/`SongFinder`/`LyricFetcher` disposal showed no High or Medium fault.
- **`GameHooks`:** self-check, all-or-nothing patch install, rollback on patch failure, static `_active` clearing and exception swallowing in the Harmony prefix are sound.
- **`Settings`, `SettingsMenu`:** key migrations, config clamping and menu open/close key routing showed no High or Medium fault.
- **`MediaWatcher.ps1`:** temp-file flush and replace/copy fallback, UTF-8 output, field limits, session ranking and position projection showed no High or Medium fault.
- **Control app:** status polling, stale/missing/corrupt handling, command file temp+move, `_updating` guard and timer shutdown showed no High or Medium fault beyond the plugin status text reported above.
- **Installer / uninstaller:** path containment checks, protected user files, backup manifest replay order (newest first so the oldest copy wins), and manual-copy uninstall text showed no High or Medium fault.

These findings come from code and document inspection only. No Windows run was done.
