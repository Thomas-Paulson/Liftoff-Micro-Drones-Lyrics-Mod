# Bug hunt 16 - Liftoff Lyrics 1.140.0

Read-only review of the 1.140.0 tree (commit `88454ec`, round 28). No code or existing doc was changed. No build or test was run. `T:` and `D:` were not touched. Earlier reports (`docs/bug-hunt-11.md` to `docs/bug-hunt-15.md`) were read first so this report does not repeat fixed findings.

Location note: the worktree at `88454ec` (`/workspace/chats/f2b6c3ba3b26374b546f86e6`) belongs to another chat and is read-only from here. This report was written in this chat's own worktree (`docs/bug-hunt-16.md` on branch `freebuff/44fe9d7c0d467083479ca93d`), whose tree is identical to `88454ec` (`git diff 88454ec HEAD` is empty).

Count: **0 High, 4 Medium** (4 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | Medium | Tap sync / `Songs.txt` | A failed look write for the same song marks its restored tap as unsaved |
| 2 | Medium | Reset / app status | After a failed offset clear or save, the zero-shift status says `no offset saved` while the old offset is still in `LyricOffsets.txt` |
| 3 | Medium | Docs vs code | `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` still say `F3` saves the offset without the `Remember timing per song` condition |
| 4 | Medium | Build and check scripts | `scripts/check.ps1` and `scripts/proof.sh` still expect version `1.50.0`, so every current build fails their version and log checks |

## 1. Medium - A failed look write for the same song marks its restored tap as unsaved

**What goes wrong:** Round 28 replaced the one `LastSaveOk` flag with `SongStore.IsTapSaved`, backed by one `_unsavedKeys` set (`SongStore.cs:116`). `IsTapSaved` returns false for a key in that set (`SongStore.cs:440-448`), and `WindowOffsetStatus` uses it for the tap status (`LyricRuntime.cs:6294`). The set is filled by both `SetTap`/`ClearTap` and `SetLook` (`SongStore.cs:357,392,416,429,467`). So a failed **look** write for song A puts song A's key in `_unsavedKeys`. The next time song A's saved tap is shown, `IsTapSaved` returns false and the app says `Tap sync is live only. Not saved.` even though the tap line is in `Songs.txt` and was restored from it. Round 28 fixed the failure of another song, but not a look failure for the same song.

**Trigger:** Remember timing per song is on. `Songs.txt` has `tap=0.20 taps=3` for song A. Start the game, play song A, and confirm the status says `Saved for this recording (tap sync).` Make `Songs.txt` read-only (or block the folder) and press `Shift+F6` for a colour change while song A is playing. `SetLook` fails to write and adds song A to `_unsavedKeys`. The app/F2 status for song A now says `Tap sync is live only. Not saved.` although the tap shift is still in `Songs.txt`. Play song A again: it still restores the saved tap, and all reads come from memory, but the status still says not saved until some later write to `Songs.txt` succeeds.

**Where:** `src/LiftoffLyrics.Core/SongStore.cs:116` (`_unsavedKeys`), `:451-468` (`SetLook` adds the key), `:440-448` (`IsTapSaved`), `:327-358` (`SetTap`); `src/LiftoffLyrics/LyricRuntime.cs:6294` (tap status uses `IsTapSaved`).

**Suggested fix:** Keep separate unsaved state for tap and look changes (for example `_unsavedTapKeys` for `SetTap`/`ClearTap` failures and `_unsavedLookKeys` for `SetLook` failures), or make `IsTapSaved` ignore a key that only has a failed look write. Clear both sets only on a successful `Save()`. Add a `Round28Check` case for a failed look write for the same song as a saved tap.

## 2. Medium - After a failed offset clear or save, the zero-shift status says `no offset saved` while the old offset is still in `LyricOffsets.txt`

**What goes wrong:** The new zero-shift branch of `WindowOffsetStatus` only warns about a saved offset when `_nudges.IsSaved(...)` is true (`LyricRuntime.cs:6309-6323`). `NudgeFile.IsSaved` returns false after a failed clear or a failed set (`NudgeStore.cs:495-507,553-635,656-681`). When the live offset is 0.0 s and `IsSaved` is false, the branch is skipped and the status falls through to `Default 0.0 s; no offset saved.` (`LyricRuntime.cs:6324-6326`). But after a failed clear, `NudgeFile` has removed the value from memory while the old value is still in `LyricOffsets.txt` and will be reloaded and applied on the next game start. The failed-clear retry added in round 27 stops the file from claiming the clear succeeded, but the status still hides the stale saved offset. The same skip happens after a failed new save plus `StartNow`: the in-memory value is unsaved, yet the disk still holds the older saved offset and the status says nothing is saved.

**Trigger:** Play a song with a saved offset of `+30.0 s` for this recording and `Remember timing per song` on. Make `LyricOffsets.txt` read-only and press `Numpad 9` (`Reset to 0.0 s`) or the app's Reset button. The live offset becomes 0.0 s, the clear write fails, and the error `could not save the offset` shows. Open the control app or F2 window: the Offset status says `Default 0.0 s; no offset saved.` Close and start the game again (or make the file writable and let it reload): `+30.0 s` is still in `LyricOffsets.txt` and comes back on the next play. The same wrong status appears after `Numpad +` (StartNow) in the no-media branch following a failed save.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:6301-6326` (`WindowOffsetStatus` zero branch, `IsSaved` gate at 6312, fallback at 6326), `:7276-7304` (`ForgetNudge`); `src/LiftoffLyrics.Core/NudgeStore.cs:482-507` (`SetKey` zero branch), `:553-637` (`Clear` with length), `:656-681` (`IsSaved`).

**Suggested fix:** In the zero-shift branch, when `_nudges` is present and `IsSaved` is false, do not return `no offset saved`. Return a warning such as `Live offset is 0.0 s, but the saved offset could not be written and may come back from LyricOffsets.txt on the next play.` Optionally add a `NudgeFile` query that records whether a clear is pending (the old value is still on disk), so the message can say whether an old offset is still there or only a new write failed. Add a `Round28Check` case that asserts this wording after a failed clear.

## 3. Medium - `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` still say `F3` saves the offset without the `Remember timing per song` condition

**What goes wrong:** Round 27 corrected `docs/TROUBLESHOOTING.md`, `QUICKSTART.md` and `docs/CONTROLS.md`, and round 28 corrected the config help in `Settings.cs`, so the `F3` rule now says the offset is saved only when `Remember timing per song` is on and applies live only when it is off. Two shipped player docs were not updated. `SETTINGS.md:14` still says `Press once at the first sung line to save the offset for this recording.` and `docs/EXTRA-BEGINNING-SYNC.md:18-19` says `The mod then saves an offset for that recording and uses it from that moment on, and on the next play of the same audio length.` With `Remember timing per song = off`, `InitMemory()` leaves `_nudges` null, `AlignFirstLineCore()` reports `aligned; timing memory is off, so it is not saved`, and the offset is gone after a restart. `docs/EXTRA-BEGINNING-SYNC.md:59` also still quotes the old error text `aligned, but could not save the song offset`; the current message is `aligned, but could not save the offset`. `PublishCheck` guards the Settings.cs and Troubleshooting/CONTROLS phrases, but does not guard these two files.

**Trigger:** Set `Remember timing per song = off`. Read the Keys table in `SETTINGS.md` or the intro-sync guide `docs/EXTRA-BEGINNING-SYNC.md`, then play a song with an extra intro and press `F3` at the first sung line. The words align for this session only; the in-game message says it was not saved, and after closing and starting the game again the offset is back to 0.0 s, opposite to what both docs say.

**Where:** `SETTINGS.md:14` (`F3` row); `docs/EXTRA-BEGINNING-SYNC.md:18-19` (save/next-play claim) and `:59` (old error text); compare `src/LiftoffLyrics/Settings.cs:702-706`, `docs/TROUBLESHOOTING.md:128-131`, `QUICKSTART.md:21-24`, `docs/CONTROLS.md:487,547`; code in `src/LiftoffLyrics/LyricRuntime.cs:6427-6440` and `src/LiftoffLyrics.Core/UserMessages.cs` (`AlignNotSaved`).

**Suggested fix:** In `SETTINGS.md:14`, add `With Remember timing per song on, it saves the offset for this audio length; with it off, it applies live only and is not saved.` In `docs/EXTRA-BEGINNING-SYNC.md:18-19`, state the same on/off rule before the next-play sentence, and update the error text at line 59 to `aligned, but could not save the offset`. Add `PublishCheck` assertions for the `SETTINGS.md` and `EXTRA-BEGINNING-SYNC.md` phrases, and guard the old unconditional wording.

## 4. Medium - `scripts/check.ps1` and `scripts/proof.sh` still expect version `1.50.0`, so every current build fails their version and log checks

**What goes wrong:** `scripts/check.ps1:9` hardcodes `$expectedVersion = "1.50.0"`. It compares the installed `LiftoffLyrics.dll` version with that string (`scripts/check.ps1:52,55`) and looks for the log line `Liftoff Lyrics 1.50.0 loaded` (`scripts/check.ps1:102`). The current DLL reports `1.140.0`, so `scripts/check.bat` prints two FAIL lines for every current install and exits 1. `BUILD_AND_INSTALL.bat` calls `scripts/check.bat` as its last step, so a good build ends with a failure. `scripts/proof.sh:27` has the same hardcoded `EXPECTED_VERSION="1.50.0"` and compares it with the csproj version, `PluginVersion`, the user agents, `SourceCheck` and `check.ps1` (`scripts/proof.sh:262-267`). The current version is `1.140.0`, so the proof version row fails as well. `scripts/proof.sh:167` also sends the old `LiftoffLyrics/1.50.0` user agent.

**Trigger:** Build the current plugin (version `1.140.0`), install it into the game and run `scripts\check.bat` (or `BUILD_AND_INSTALL.bat`). The BepInEx log has the line `Liftoff Lyrics 1.140.0 loaded`, but the check expects `Liftoff Lyrics 1.50.0 loaded`; the script reports `plugin version is 1.140.0, expected 1.50.0` and `log has no line: Liftoff Lyrics 1.50.0 loaded`, then exits 1. Run `bash scripts/proof.sh`: the `Version numbers agree` row fails because the tree is `1.140.0` and `EXPECTED_VERSION` is `1.50.0`.

**Where:** `scripts/check.ps1:9,26,52-55,102`; `scripts/proof.sh:27,167,262-267,351`.

**Suggested fix:** Update both constants to `1.140.0` (and the proof user agent), or better, read the expected version from `src/LiftoffLyrics/LiftoffLyrics.csproj` in both scripts so the checks cannot drift from the build again. Add a release check that compares these script versions with the csproj version.

## Checked, no High or Medium fault found

- **StartNow status (beyond finding 2):** runtime `StartNow` clears `_alignedKey` before `_conductor.StartNow()`, returns false with the `Songs.txt` error when `TapClearFailed` is set, and the no-local-song branch sets its hint and log only on success. The new saved-offset warning text is correct when the saved offset is intact and `IsSaved` is true. No other High or Medium fault found.
- **`SongStore.IsTapSaved` (beyond finding 1):** a failed write for another song leaves the restored tap saved; a failed bad-line rewrite in `Load()` leaves loaded taps saved while `LastSaveOk` is false; a successful `Save()` clears pending and unsaved keys only after the whole file is written; `ClearTap` retries a pending clear and reports failure until it succeeds. No other High or Medium fault found.
- **`Settings.cs` help and `PublishCheck` phrase guards:** the `Tap the beat` and `Align first line to now` descriptions state the `Remember timing per song` on/off rule and `for this audio length`; the `PublishCheck` phrases match the source text and guard the old unconditional tap and align phrases. No fault found beyond the other shipped docs in finding 3.
- **Offset save/load round trip and tap sync:** recording keys, 5 s length buckets, the `format 2` marker, rounding, bad-line and read-only load handling, late-length reload, tap averaging against raw song position, `TapSync.Restore` and the tap lookup work as documented. No fault found beyond finding 2.
- **Control app and control bridge:** status polling, stale/missing/corrupt/Busy handling, command temp-file plus move, `_updating` guard, timer shutdown, one-time legacy notice gate, background status writer lock and stale-command ignore showed no High or Medium fault.
- **`LyricRuntime` ordering and lifetime:** `Tick` order, `Shutdown` cleanup and the isolation guard around each part showed no fault.
- **`GameHooks`:** reflection self-check, all-or-nothing patch install, rollback and unpatch on failure, static `_active` handling and exception swallowing in the Harmony prefix are sound.
- **Settings and settings menu:** key migrations, config clamping and cleaning, palette parsing, folder resolution and menu key routing showed no High or Medium fault. (The menu help calls the list "Nineteen settings"; the menu now has 21 items. Wording only, Low.)
- **`MediaWatcher.ps1`:** temp-file flush and replace/copy fallback, UTF-8 without BOM, field and surrogate limits, session ranking and placeholder filter, and position projection showed no High or Medium fault.
- **Package scripts:** `scripts/package.ps1` stages the 29 manifest entries, checks staged-vs-manifest, cleans the temp folder in `finally` and reads the version from the plugin csproj; `package.bat` preserves `%ERRORLEVEL%`. No fault found beyond the stale check/proof versions in finding 4.
- **Installer, uninstaller and verifier:** path containment checks, protected user files, backup manifest replay order (newest first so the oldest copy wins), empty-folder cleanup, manual-copy uninstall text and batch failure exits showed no High or Medium fault.
- **Release docs version check (beyond finding 3):** all current release docs name 1.140.0, `RELEASE-FILES.txt` has 29 entries and names `INSTALL_1.140.0.md`, and `PublishCheck` guards the current version, zip name and stale version phrases. No fault found beyond the Remember-timing and error wording in finding 3.

These findings come from code and document inspection only. No Windows run was done.

**Total: 0 High, 4 Medium (4 findings).**
