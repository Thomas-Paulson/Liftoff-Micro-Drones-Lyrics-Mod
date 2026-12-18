# Bug hunt 11 - Liftoff Lyrics 1.135.0

Read-only review of 1.135.0. No code or existing doc was changed. No build or test was run. T: and D: were not touched. Prior reports `docs/bug-hunt-8.md`, `docs/bug-hunt-9.md`, `docs/bug-hunt-10.md` and `docs/RULES-AUDIT.md` were read first.

Count: **1 High, 4 Medium** (5 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | High | Release packaging | `scripts/package.ps1` never copies `LiftoffLyricsControl.exe` into the zip |
| 2 | Medium | Release packaging | `scripts/package.ps1` does not follow `RELEASE-FILES.txt`: ships dev files and omits six release files |
| 3 | Medium | Offset timing | `Nudge()` does not save after any `StartNow` / `Numpad -`, even below 600 s |
| 4 | Medium | Offset saving | `Save offset for this recording` saves a clamped 600 s value while showing the live value above 600 s |
| 5 | Medium | Docs vs code | Troubleshooting tells Thomas to check for plugin 1.116.0 in a 1.135.0 release |

## 1. High - Release packager never copies the control app

**What is wrong:** `scripts/package.ps1` copies the DLL, `MediaWatcher.ps1`, `SourceCheck.exe`, the font, glyphs and sample lyric, but it has no step that copies `LiftoffLyricsControl.exe` into `BepInEx\plugins\LiftoffLyrics\`. The file is not mentioned anywhere in the script. `RELEASE-FILES.txt:3` requires it, and `Install.ps1:162` adds it as a required install file. `Install.ps1:146-147` stops with `LiftoffLyricsControl.exe not found in the unzipped folder` when it is missing.

**Where:** `scripts/package.ps1:44-66` (the copy block; no control app copy), `RELEASE-FILES.txt:3`, `Install.ps1:162`.

**What Thomas sees:** A zip built with `scripts\package.bat` cannot be installed. `INSTALL.bat` stops with `LiftoffLyricsControl.exe not found in the unzipped folder` before copying anything. If he copies the `BepInEx` folder by hand, the control app is absent and `Verify.bat` / `PublishCheck` fail.

**Smallest safe fix:** In `scripts/package.ps1`, copy the built `LiftoffLyricsControl.exe` (for example `app\LiftoffLyricsControl\bin\Release\net472\LiftoffLyricsControl.exe`) to `$inner\LiftoffLyricsControl.exe`, and fail the build if the file is missing. Then check the finished zip entries against `RELEASE-FILES.txt`.

## 2. Medium - Release packager ships dev files and omits release files

**What is wrong:** `scripts/package.ps1` still builds the old file set, not the 29 entries in `RELEASE-FILES.txt`.

- It requires and copies banned dev/test files: `USAGE.md` (lines 72-74), `TEST-SHEET.md` (84-86), `REPORT.md` (88-90), `docs\audit-1to1.md` (98-101), `docs\look-parity.md` (108-111), `docs\placement-parity.md` (113-116), `docs\hooks.md` (123-126), `docs\safety.md` (128-131), and the whole `unity-shader` folder (133-135). `$requiredRoot` (25-27) and `$requiredDocs` (33) also require these files to exist.
- It does not copy six files that `RELEASE-FILES.txt` requires: `CHANGELOG.md` (line 8), `INSTALL.txt` (13), `INSTALL_1.135.0.md` (14), `docs/CONTROLS.md` (25), `docs/EXTRA-BEGINNING-SYNC.md` (26), `docs/TROUBLESHOOTING.md` (27).

`PublishCheck` and `Round12Check` check `RELEASE-FILES.txt` and the zip, but they do not check `scripts/package.ps1`, so this mismatch was not caught.

**Where:** `scripts/package.ps1:25-34`, `72-135`; compare `RELEASE-FILES.txt:8,13,14,25-27`.

**What Thomas sees:** A zip built with `scripts\package.bat` has the wrong contents: it includes `unity-shader`, test sheets and developer docs, and it lacks `INSTALL.txt`, `CHANGELOG.md`, `INSTALL_1.135.0.md`, `docs\CONTROLS.md`, `docs\EXTRA-BEGINNING-SYNC.md` and `docs\TROUBLESHOOTING.md`. `PublishCheck` fails on the banned files and missing entries, and the installed `docs` folder is missing the player docs.

**Smallest safe fix:** Make `scripts/package.ps1` copy exactly the entries listed in `RELEASE-FILES.txt` (plus the built control app from finding 1), remove the dev/test copy blocks and their required-file checks, and fail if the staged file list differs from `RELEASE-FILES.txt`.

## 3. Medium - Nudge after StartNow or Numpad - below 600 s never saves

**What is wrong:** `StartNow()` sets `_manualOwn = true` for every position, not only for positions past 600 s. In `Nudge()`, the condition `if (_manualOwn || Math.Abs(_clock.Offset) > LyricClock.MaxOffsetSeconds + 1e-9)` takes the temporary-shift branch (`ShiftOffset`, no save) for every manual offset. So after a `StartNow` at 30 s, or `Numpad -` at 0:00, every later nudge (`Numpad 7/8`, app nudge buttons) changes the live offset but never writes `LyricOffsets.txt`. In 1.134.0 the same nudge clamped and saved the offset.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:641-663` (condition at line 646; `StartNow()` sets `_manualOwn = true` at line 762).

**What Thomas sees:** He presses `Numpad -` or `StartNow` at the start of a song, then adjusts with `Numpad 7/8` or the app. The words move correctly now, but after the song restarts or the game restarts the offset is gone and the words are early again. The app shows `Not saved yet. Press Save.` even after nudging.

**Smallest safe fix:** Drop `_manualOwn ||` from the condition at line 646, so the no-save temporary branch is used only when the offset is already outside the 600 s limit. Keep the existing `Round23Check` StartNow-at-720 s expectations.

## 4. Medium - Saving after StartNow above 600 s writes 600 s but reports the live value

**What is wrong:** `StartNow()` can leave a live offset above 600 s (for example +720 s). `WindowSaveOffset()` reads `shift = _conductor.Clock.AppliedShift` and calls `RecordingOffsets.Set(..., shift)` without checking the 600 s limit. `NudgeFile.SetKey` silently clamps the value to `MaxOffsetSeconds` (600) at `NudgeStore.cs:457-462` and still sets `LastSaveOk = true`. `WindowSaveOffset()` then shows `saved +720.0 s` (line 6405). `WindowOffsetStatus` compares the saved 600 s with the live 720 s and shows `Not saved yet. Press Save.`

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:6384-6405`; clamp at `src/LiftoffLyrics.Core/NudgeStore.cs:457-462`.

**What Thomas sees:** After `StartNow` past 10:00, he presses `Save offset for this recording` in the app or F2. The hint says `saved +720.0 s`, but the app status still says `Not saved yet. Press Save.` The file holds +600.0 s. On the next play the words are 120 s late.

**Smallest safe fix:** In `WindowSaveOffset()`, before saving, if `Math.Abs(shift) > LyricClock.MaxOffsetSeconds`, show `UserMessages.OffsetLimited` (`offset must be between -600.0 and 600.0 s`) and return `false` without saving. Alternatively clamp the live offset to 600 s and report the clamped value, but refusing is the smaller change.

## 5. Medium - Troubleshooting tells Thomas to check for plugin 1.116.0

**What is wrong:** Two current troubleshooting steps tell the player to check that the installed plugin is `1.116.0`, while the release is `1.135.0` and the step just above (line 159) correctly says `1.135.0`.

**Where:** `docs/TROUBLESHOOTING.md:160-161`.

**What Thomas sees:** If a HUD line is missing a word, or duplicate HUD words show, or a hidden word does not dock, the troubleshooting page tells him to check that the installed plugin is `1.116.0`. He has `1.135.0`, so he may think the install is wrong or try to downgrade instead of testing the current build.

**Smallest safe fix:** Change `1.116.0` to `1.135.0` on lines 160 and 161.

## Checked, no high or medium fault found

- **Control app (`app/LiftoffLyricsControl`):** button and key mappings match `ControlProtocol`; inputs are disabled until a live status arrives; status and report reading handle missing/stale files; plugin-folder discovery handles explicit folder, game roots and registry paths.
- **`MediaWatcher.ps1`:** written fields match `NowPlayingFile.Parse`; atomic temp-file swap; quoting of script and data paths is safe for spaces; session ranking and placeholder filtering match the mod.
- **`SourceCheck.exe`:** default folder resolution works from the game root and from the plugin folder; lookup and report writes are guarded; no crash path found in normal use.
- **Installer / uninstaller:** backup manifest validation, protected-path checks, restore order and directory cleanup look sound; no normal-path data loss found.
- **1.135.0 changes:** dangling separator cleanup, edge profile checks, song-first dot splitting and the StartNow-above-600 s nudge behavior match the stated examples. The two offset problems above are the remaining gaps in that area.

These findings come from code and document inspection only. No Windows run was done.
