# Bug hunt 17 - Liftoff Lyrics 1.141.0

Read-only review of the 1.141.0 tree (commit `182d264`, round 29). No code or existing doc was changed. No build or test was run. `T:` and `D:` were not touched. Earlier reports (`docs/bug-hunt-11.md` to `docs/bug-hunt-16.md`) were read first so this report does not repeat fixed findings.

Location note: the worktree at `182d264` (`/workspace/chats/f2b6c3ba3b26374b546f86e6`) belongs to another chat and is read-only from here. This report was written in this chat's own worktree (`docs/bug-hunt-17.md` on branch `freebuff/dada187a89ea9d753fc49efd`), whose tree is identical to `182d264` (`git diff 182d264 HEAD` is empty).

Count: **0 High, 0 Medium** (0 findings).

No High or Medium severity finding was found in the round 28 and round 29 changes or in the wider pass. A few wording-only and developer-script items were seen; all are Low and are not listed here.

## Checked, no High or Medium fault found

- **Round 29 - `SongStore` tap vs look write tracking:** `_unsavedTapKeys` and `_unsavedLookKeys` are separate; `IsTapSaved` reads only the tap set; `SetTap`/`ClearTap` add to the tap set and `SetLook` adds to the look set; a successful `Save()` clears both sets only after the whole file is written; a failed look write for the same song no longer marks its restored tap as unsaved; a failed tap write followed by a successful look write for the same song saves the tap and clears the tap set; `Load()` clears both sets and sets `LastSaveOk = true`. No fault found.
- **Round 29 - zero-shift status after failed offset clear or save:** the zero branch of `WindowOffsetStatus` checks `NudgeFile.IsSaved`; when a saved offset is intact it names the saved value that will apply on the next play; when a clear or save failed it shows `Live offset is 0.0 s, but LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.` instead of `no offset saved`; the nonzero branch still shows `Not saved (could not save the offset).`; `NudgeFile.IsSaved` is false after a failed clear or failed set and true after a successful write or load. No fault found.
- **Round 29 - player docs and error text:** `SETTINGS.md` `F3` row and `docs/EXTRA-BEGINNING-SYNC.md` state the `Remember timing per song` on/off rule for `F3` and the next play; the error text is `aligned, but could not save the offset` and matches `UserMessages.AlignNotSaved` and the code path in `AlignFirstLineCore`; `PublishCheck` guards the `SETTINGS.md` and `EXTRA-BEGINNING-SYNC.md` phrases and rejects the old unconditional wording. No fault found.
- **Round 29 - check scripts and proof user agent:** `scripts/check.ps1` reads the version from `src/LiftoffLyrics/LiftoffLyrics.csproj` at run time with the `1.141.0` fallback; `scripts/proof.sh` reads `EXPECTED_VERSION` from the csproj, compares it with the csproj, `Plugin.cs`, both user agents, `SourceCheck`, the control app project and `check.ps1`, and sends `LiftoffLyrics/1.141.0 (proof script)`. No fault found.
- **Offset save/load round trip and failed clear retry paths:** recording keys, 5 s length buckets, `format 2` marker, rounding, bad-line and read-only load handling, `NudgeFile.Clear` retry, `SongStore.ClearTap` pending-clear retry, `ForgetNudge`/`ForgetTapShift` retry and error reporting, late-length reload and `_offsetTouched`/`_manualOwn`/`HasTapShift` guards work as documented. No fault found.
- **Tap sync:** tap averaging against raw song position, `TapSync.Restore`, tap lookup, nudge during tap sync, `StartNow` tap drop and `Songs.txt` failure reporting showed no High or Medium fault.
- **`StartNow`:** runtime `StartNow` clears `_alignedKey`, returns false with the `Songs.txt` error when `TapClearFailed` is set, and the no-local-song branch sets its hint and log only on success; the no-media branch clears the live offset and starts at 0:00. No fault found.
- **Control app and control bridge:** status polling, stale/missing/corrupt/Busy handling, command temp-file plus move, `_updating` guard, timer shutdown, legacy notice gate, background status writer lock, stale-command ignore, `ControlSettings` ranges and `--selftest` (22 checks, exit code) showed no High or Medium fault.
- **`LyricRuntime` ordering and lifetime:** `Tick` order, `StepOffsets`, `StepControl`, `StepNotices`, `BuildControlStatus`, `ApplyControlCommand`, `Shutdown` cleanup and the isolation guard around each part showed no fault.
- **`GameHooks`:** reflection self-check, all-or-nothing patch install, rollback and unpatch on failure, static `_active` handling and exception swallowing in the Harmony prefix are sound.
- **Settings and settings menu:** key migrations, config clamping and cleaning, palette parsing, folder resolution, menu key routing and the `Remember timing per song` default showed no High or Medium fault.
- **`MediaWatcher.ps1`:** temp-file flush and replace/copy fallback, UTF-8 without BOM, field and surrogate limits, session ranking and placeholder filter, and position projection showed no High or Medium fault.
- **Package scripts:** `scripts/package.ps1` stages the 29 manifest entries, checks staged-vs-manifest, cleans the temp folder in `finally` and reads the version from the plugin csproj; `package.bat` preserves `%ERRORLEVEL%`. No fault found.
- **Installer, uninstaller and verifier:** path containment checks, protected user files, backup manifest replay order, empty-folder cleanup, manual-copy uninstall text and batch failure exits showed no High or Medium fault.
- **Release docs version check:** all current release docs name 1.141.0, `RELEASE-FILES.txt` has 29 entries and names `INSTALL_1.141.0.md`, and `PublishCheck` guards the current version, zip name and stale version phrases. No fault found.

These findings come from code and document inspection only. No Windows run was done.

**Total: 0 High, 0 Medium (0 findings).**
