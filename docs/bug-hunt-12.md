# Bug hunt 12 - Liftoff Lyrics 1.136.0

Read-only review of 1.136.0. No code or existing doc was changed. No build or test was run. T: and D: were not touched. Earlier reports (`docs/bug-hunt-8.md` to `docs/bug-hunt-11.md`) and `docs/RULES-AUDIT.md` were checked for repeats.

Count: **6 Medium** (6 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | Medium | Offset timing | `StartNow()` adds the position to the manual offset but ignores the applied shift, so it does not start line one now |
| 2 | Medium | Offset timing | A nudge during tap sync drops the tap shift and snaps the words back to the stale manual offset |
| 3 | Medium | Offset saving | `EnsureNudges()` ignores `Remember timing per song = off`: Align and Save still write `LyricOffsets.txt` |
| 4 | Medium | Offset status | Tap sync says "saved for this song" when `Songs.txt` was not written |
| 5 | Medium | Release packaging | `scripts/package.bat` exits 0 after a failed package |
| 6 | Medium | Docs vs code | Troubleshooting tells the player to press `Numpad 9` right after `F3`, which undoes the align |

## 1. Medium - StartNow ignores the applied offset and tap shift

**What is wrong:** `StartNow()` uses `_clock.ShiftOffset(_clock.Position)` when the clock follows the media player. This changes only `Offset`, not the applied shift. `LyricClock.Time` is `Position - AppliedShift`, and `AppliedShift` is `TapShift` while a tap shift is active. With a saved manual offset `+O`, the new time becomes `Position - (Position + O) = -O`, so line one starts `O` seconds from now, not now. With a tap shift, `AppliedShift` does not change at all: StartNow does nothing to the timing and silently adds `Position` to `Offset` (so a later `Ctrl+F1` or `Numpad 9` jumps the words). The manual branch (`_clock.Start(_clock.Offset)`) also leaves `Time = Offset - TapShift` when a tap shift is active. `ClockEdgeCheck.StartNowKeepsSavedOffset` (lines 464-482) currently asserts the wrong `Time = -0.3` result.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:762-779` (media branch at 771, manual branch at 775); `docs/CONTROLS.md:468` says Numpad + moves the whole song so line one starts now; test at `src/LiftoffLyrics.Tests/ClockEdgeCheck.cs:464-482`.

**What Thomas sees:** With an offset saved from Align for a long intro (for example +30 s), pressing `Numpad +` leaves the words silent for 30 s instead of starting line one now. With tap sync active, `Numpad +` changes nothing on the wall, and a later `Numpad 9` jumps the song by the whole playback position.

**Smallest safe fix:** In `StartNow()`, call `ForgetTapShift()` first in both branches, then in the media branch set the applied shift to the position with `_clock.ShiftOffset(_clock.Position - _clock.Offset)` (keeps the above-600 s behavior unclamped). Update `StartNowKeepsSavedOffset` to expect `Time == 0`.

## 2. Medium - Nudge during tap sync snaps the words and saves the wrong offset

**What is wrong:** `Nudge()` adds the step to `_clock.Offset` and then calls `ForgetTapShift()`. While tap sync is active, the words follow `TapShift`, not `Offset`, so the first `Numpad 7/8` or app nudge throws away the tap shift and jumps the words to the stale `Offset` plus the step. It also saves that stale value in `LyricOffsets.txt`. The above-600 s branch has the same problem.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:641-668` (lines 650, 657-663); `docs/CONTROLS.md:462-463` says Numpad 7/8 moves the words 100 ms.

**What Thomas sees:** He taps the beat to shift the words +0.2 s, then presses `Numpad 8` to move them 0.1 s later. The words jump 0.2 s earlier instead of moving 0.1 s later, and the next play starts with the wrong saved offset.

**Smallest safe fix:** At the start of `Nudge()`, if `_clock.HasTapShift` is true, set the manual offset to the applied tap shift first (`_clock.SetOffset(_clock.TapShift)`), then run the existing nudge and save logic.

## 3. Medium - Remember timing off is ignored by Align and Save

**What is wrong:** `InitMemory()` and `StepOffsets()` honor `Remember timing per song = off`, but `EnsureNudges()` creates `NudgeFile`, loads `LyricOffsets.txt` and wires `_conductor.Nudges` unconditionally. `AlignFirstLineCore()` and `WindowSaveOffset()` call `EnsureNudges()` before saving. After one Align (`F3`) or `Save offset for this recording`, offsets are written to disk and later nudges in the same session also save; `StartSong()` then reads and applies saved offsets even though the setting is off.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:6282-6290` (`EnsureNudges`), called at `6309` and `6378`; setting description at `src/LiftoffLyrics/Settings.cs:606-609`.

**What Thomas sees:** He turns `Remember timing per song` off, presses `F3` once, and the app still says `Saved for this recording.` `LyricOffsets.txt` is written, and later songs in the same session reuse saved offsets and nudges save again.

**Smallest safe fix:** In `EnsureNudges()`, return `false` when `_settings == null || !_settings.RememberTiming.Value`, before creating `NudgeFile`. The align still applies live and reports that it was not saved; the save button refuses.

## 4. Medium - Tap sync reports saved when nothing was written

**What is wrong:** `Tap()` sets the clock tap shift and ignores whether `Songs.txt` could be written; its hint and log always say `saved for this song`. `WindowOffsetStatus` returns `Saved for this recording (tap sync).` whenever `Clock.HasTapShift` is true. But `_songs` is `null` when `Remember timing per song` is off (`InitMemory` returns early), and `SongStore` has no `LastSaveOk` result for a failed write. So nothing is saved when the setting is off or the folder is read-only, while the UI and log say it is saved.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:5674-5710` (`Tap`), `6243-6247` (`WindowOffsetStatus`), `858-880` (`InitMemory`); `src/LiftoffLyrics.Core/SongStore.cs:291` (`SetTap`).

**What Thomas sees:** With `Remember timing per song` off (or a read-only game folder), he taps the beat, sees `tap: +0.2 s` and the app says `Saved for this recording (tap sync).` After a song switch or game restart the tap shift is gone and the words are early again.

**Smallest safe fix:** Only show the saved wording when `_songs != null`; add a `LastSaveOk` flag to `SongStore` and check it in `Tap()` before logging "saved for this song". Otherwise say the tap shift is live only.

## 5. Medium - `scripts/package.bat` exits 0 when packaging fails

**What is wrong:** `package.bat` runs PowerShell, then `popd` and `pause` without capturing the error level. `pause` resets `ERRORLEVEL` to 0, so the batch always exits with success even when `package.ps1` fails with `exit 1` (missing DLL, missing manifest file, staged list mismatch). The other release batches (`INSTALL.bat`, `Verify.bat`, `UNINSTALL.bat`) stop and `exit /b 1`, and `PublishCheck` only checks those three.

**Where:** `scripts/package.bat:1-5`.

**What Thomas sees:** He runs `scripts\package.bat` after a failed build or with a missing file. Red error text appears, but the window/prompt returns success, and an old `dist\LiftoffLyrics-1.136.0.zip` stays in `dist` and can be sent as the new build. Automation sees exit code 0.

**Smallest safe fix:** Capture the code right after the PowerShell line (`set "RC=%ERRORLEVEL%"`), then `popd`, `pause`, `exit /b %RC%`. Optionally add `if errorlevel 1` handling like `Verify.bat`.

## 6. Medium - Troubleshooting tells the player to undo the F3 align

**What is wrong:** The troubleshooting step for early words says: "press `F3` once when the first sung line starts (or click `Align first line to now`), then `Numpad 9` to undo." `Numpad 9` is "Forget the timing for this recording" and clears the offset that `F3` just saved. `docs/CONTROLS.md:452` correctly says `Numpad 9` undoes it (if wanted).

**Where:** `docs/TROUBLESHOOTING.md:162`.

**What Thomas sees:** He follows the fix for an extra intro, presses `F3` at the first line, then presses `Numpad 9` as written. The offset is cleared at once and the words stay early, so the documented fix looks broken.

**Smallest safe fix:** Change "then `Numpad 9` to undo" to "`Numpad 9` undoes it if needed".

## Checked, no high or medium fault found

- **`scripts/package.ps1`:** PowerShell 5.1 syntax and cmdlets; `-LiteralPath` on sources and manifest; paths with spaces and apostrophes; running from the repo root via `package.bat`; 29-entry manifest staging, recursive compare and `dist` cleanup; version read from the plugin csproj. Only the `package.bat` exit code above is wrong.
- **Release docs version check (`PublishCheck` section 11):** all nine release docs name 1.136.0; no stale 1.135.0/1.116.0 current-version phrase is present, and the old-version lines in README/CONTROLS are historical changelog text that the check does not trip on.
- **Control app:** status poll timer, button/checkbox/number handlers, `_updating` guard, connection gating, close/stop timer, `FitToWorkingArea` and DPI handling. The Debug tab Report box is slightly clipped at the bottom, which is cosmetic only.
- **`MediaWatcher.ps1`:** quoting and `-OutFile` path, temp file + replace/copy fallback, field limits, UTF-8 without BOM, session ranking and empty-session path.
- **Song start/seek/pause/resume/end and scene change:** `LyricConductor.Poll`, `StartSong`, `RestartFromClock`, `UpdateLines`, `PollMedia` event handling, `ClearWordsForChange`, `FadeOldWords`, `ResetForSceneChange` and the `Shutdown`/`OnDestroy` cleanup order; no normal-path crash or wrong-line fault found beyond findings 1-4.

These findings come from code and document inspection only. No Windows run was done.
