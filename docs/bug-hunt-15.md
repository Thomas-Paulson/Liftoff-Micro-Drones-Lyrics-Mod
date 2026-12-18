# Bug hunt 15 - Liftoff Lyrics 1.139.0

Read-only review of the 1.139.0 tree (commit `cf2f93f`, round 27). No code or existing doc was changed. No build or test was run. `T:` and `D:` were not touched. Earlier reports (`docs/bug-hunt-11.md` to `docs/bug-hunt-14.md`) were read first so this report does not repeat fixed findings.

Location note: the worktree at `cf2f93f` (`/workspace/chats/f2b6c3ba3b26374b546f86e6`) is owned by another chat and is read-only from here. This report was written in this chat's worktree (`docs/bug-hunt-15.md` on branch `freebuff/89d4dddf805db8451b85889e`), whose tree is identical to `cf2f93f` (`git diff cf2f93f HEAD` is empty).

Count: **0 High, 3 Medium** (3 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | Medium | StartNow / app status | `StartNow` does not clear the aligned flag, and the zero-shift status branch ignores a saved offset |
| 2 | Medium | Tap sync / app status | `SongStore.LastSaveOk` is one flag for the whole file, so a restored tap can show as "live only; not saved" after an unrelated failed write or a failed bad-line rewrite |
| 3 | Medium | Config help vs code | The config help for `Tap the beat` and `Align first line to now` still says the value is saved without the `Remember timing per song` condition |

## 1. Medium - `StartNow` does not clear the aligned flag, and the zero-shift status branch ignores a saved offset

**What goes wrong:** `StartNow(double now)` in the runtime calls `_conductor.StartNow()`, clears the words and sets the hint, but it never clears `_alignedKey` (`LyricRuntime.cs:7292-7312`). Every other timing action clears it: `Tap`, `ForgetTapShift`, `Nudge`, `ForgetNudge` and a song change all set `_alignedKey = string.Empty` (`LyricRuntime.cs:5717,5736,7233,7265,7671`). Also, the zero-shift branch of `WindowOffsetStatus` returns `Aligned first line to now; no offset needed.` or `Default 0.0 s; no offset saved.` without checking whether `LyricOffsets.txt` still holds a saved offset for this recording (`LyricRuntime.cs:6300-6312`). `StartNow` in the no-media branch sets the live offset to 0.0 s but deliberately leaves the saved offset in `LyricOffsets.txt` (see `docs/TESTING.md:226`), so the status can say no offset is saved while a saved offset is still there and will return on the next play.

**Trigger:** Play a song with a saved `+30 s` offset from an `F3` align, from a source with no playback position (for example a browser title), or press `Numpad +` a second time so the no-media branch runs. Press `Numpad +` (`This song starts now`). The live offset becomes 0.0 s, and the saved `+30 s` stays in `LyricOffsets.txt`. Open the control app or F2 window:
- If `F3` was pressed earlier for this recording, the status says `Aligned first line to now; no offset needed.` even though the user just pressed `StartNow` and a `+30 s` offset is saved.
- If `F3` was not pressed, the status says `Default 0.0 s; no offset saved.` even though `+30 s` is saved and will come back on the next play.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:7292-7312` (`StartNow`), `:6300-6312` (`WindowOffsetStatus` zero branch), `:6403` (`_alignedKey` set by align); `src/LiftoffLyrics.Core/LyricConductor.cs:786-810` (`StartNow` keeps the saved offset).

**Suggested fix:** Set `_alignedKey = string.Empty` in runtime `StartNow(double now)` before or after `_conductor.StartNow()`. In the zero-shift branch of `WindowOffsetStatus`, check `_nudges` for a saved value for this recording (for example `RecordingOffsets.Get(...)` with `IsSaved(...)`). When a saved value exists, say that the live offset is 0.0 s but the saved offset is still in `LyricOffsets.txt` and will apply on the next play, instead of `no offset saved` or `no offset needed`.

## 2. Medium - `SongStore.LastSaveOk` is one flag for the whole file, so a restored tap can show as "live only; not saved"

**What goes wrong:** `SongStore.LastSaveOk` is a single flag for the whole `Songs.txt` file (`SongStore.cs:127`). `Load()` sets it to `true` at the start (`SongStore.cs:153`), which fixed the plain restored-tap case in round 27. But any later failed write for any song sets it to `false` (`SongStore.cs:317,347,423,532,552`), and the next successful write sets it back to `true`. `WindowOffsetStatus` decides the tap status only from this one flag: `_songs != null && _songs.LastSaveOk ? "Saved for this recording (tap sync)." : "Tap sync is live only. Not saved."` (`LyricRuntime.cs:6294-6296`). So a tap shift that is really in `Songs.txt` can show as not saved after a write failure that has nothing to do with that tap. The same happens inside `Load()`: when the file has a bad line and good lines, `Load()` calls `Save()` to rewrite the good lines (`SongStore.cs:251`). If that rewrite fails (for example the file is read-only), `LastSaveOk` becomes `false`, and a tap shift that was just read from the file shows as not saved.

**Trigger:** Case A: `Songs.txt` has a saved tap line for song A (`tap=0.20 taps=3`). Start the game and play song A. The tap is restored and the status says `Saved for this recording (tap sync).` Play song B and press `Shift+F6` to change the colour while `Songs.txt` is read-only (or the folder cannot be written). The look write fails, so `LastSaveOk` becomes `false`. Play song A again. The tap is still restored from memory and is still in `Songs.txt`, but the status says `Tap sync is live only. Not saved.` Case B: `Songs.txt` has one good tap line and one bad line and is read-only. On startup `Load()` reads the good line, tries to rewrite the file, fails, and sets `LastSaveOk = false`. Play the song: the tap is restored, but the status says `Tap sync is live only. Not saved.`

**Where:** `src/LiftoffLyrics.Core/SongStore.cs:127` (`LastSaveOk`), `:145-153` (`Load` sets it true), `:251` (`Load` calls `Save()` and ignores the result), `:317,347,423,532,552` (failed writes set it false); `src/LiftoffLyrics/LyricRuntime.cs:6294-6296` (tap status uses the one flag).

**Suggested fix:** Track saved state per song key (for example a `HashSet<string> _unsaved` like `NudgeFile`, or a per-key saved flag) and expose a per-song query such as `IsTapSaved(artist, title)`. Use that query in `WindowOffsetStatus` instead of the file-wide `LastSaveOk`. In `Load()`, do not let a failed bad-line rewrite mark the loaded entries as unsaved: keep the loaded tap state saved and report the rewrite failure separately.

## 3. Medium - The config help for `Tap the beat` and `Align first line to now` still says the value is saved without the `Remember timing per song` condition

**What goes wrong:** Round 27 corrected `docs/TROUBLESHOOTING.md` section 4, `QUICKSTART.md` and `docs/CONTROLS.md` so the `F3` align rule says the offset is saved only when `Remember timing per song` is on, and applies live only when it is off. The config help text in `Settings.cs` was not changed. `KeyTap` still says the tap shift is `saved for that song` (`Settings.cs:696-700`), and `KeyAlign` still says `The mod saves an offset for this song so line one starts now` (`Settings.cs:701-705`). With `Remember timing per song = off`, `InitMemory()` leaves `_songs` and `_nudges` null, so `Tap()` logs `live only; not saved` and `AlignFirstLineCore()` reports `aligned; timing memory is off, so it is not saved`. The config help also says `for this song` where the current rule is `for this audio length`.

**Trigger:** Set `Remember timing per song = off`, open `BepInEx\config\com.freebuff.liftofflyrics.cfg` (or the settings menu help) and read the `Tap the beat` and `Align first line to now` descriptions. Follow them: press `F1` on the beat or `F3` at the first sung line. The value is applied live only and is not saved, and after a restart it is gone, opposite to what the help text says.

**Where:** `src/LiftoffLyrics/Settings.cs:696-705` (`KeyTap` and `KeyAlign` descriptions); compare `docs/TROUBLESHOOTING.md:163`, `QUICKSTART.md:21-23` and `docs/CONTROLS.md:264-267,481,541`.

**Suggested fix:** Change the `KeyTap` help to say the tap shift is saved for this song only when `Remember timing per song` is on, and live only when it is off. Change the `KeyAlign` help to say the offset is saved for this audio length when `Remember timing per song` is on, and applies live only when it is off. Add a `PublishCheck` assertion for both phrases so the old unconditional wording cannot return.

## Checked, no High or Medium fault found

- **Failed offset clear (round 27):** `NudgeFile.SetKey` zero branch and both `Clear` overloads now mark the key and fallback unsaved when the write fails, retry when the key is already gone from memory, and `IsSaved` checks `_unsaved` before `_values`. A later Clear or Save writes the removal and clears `_unsaved` only on success. No High or Medium fault found.
- **Failed tap clear (round 27):** `SongStore.ClearTap` tracks `_pendingTapClear`, retries the write when the memory entry is gone, and clears the pending set only on a successful `Save()`. `LyricConductor.ForgetTapShift` retries while `HasPendingTapClear` is true, and Ctrl+F1, Nudge, Reset, StartNow and Align all report `SongsSaveFailed` when the clear still fails. No High or Medium fault found beyond the status flag in finding 2.
- **App status and report while a tap clear is pending (round 27):** `TapClearPending()` checks both `_conductor.TapClearFailed` and `_songs.HasPendingTapClear(...)`; `WindowOffsetStatus` and the report facts warn about the old tap shift in the zero and saved branches. No High or Medium fault found beyond finding 1 (StartNow) and finding 2 (restored tap).
- **Numpad - with no local song and StartNow failure (round 27):** the no-local-song branch sets the `words start at 0:00` hint and log only when `StartNow` returns true; `StartNow` returns false and keeps the error when `TapClearFailed` is set. No High or Medium fault found beyond finding 1.
- **Songs.txt load and restored tap (round 27):** `Load()` sets `LastSaveOk = true` before reading, so a plain restored tap shows as saved. The remaining edge cases are in finding 2.
- **Troubleshooting section 4, QUICKSTART and CONTROLS F3 rule (round 27):** all three now state the `Remember timing per song` on/off rule, and `PublishCheck` guards the old phrase `That saves the offset for this audio length`. No High or Medium fault found beyond the config help in finding 3.
- **Colour change with no song (round 27):** `NextColour` logs `live only; not saved` when no song is playing and no longer says `for every song`. No fault found.
- **Offset save/load round trip:** key cleaning, 5 s length buckets, `format 2` marker, rounding, read-only/corrupt load handling, late audio-length reload and the `NudgeFile` retry paths showed no High or Medium fault beyond the status wording in finding 1.
- **Tap sync math and restore:** tap averaging against raw song position, `TapSync.Restore`, saved tap lookup and the tap-clear retry paths work as documented; only the status flag in finding 2 is wrong.
- **Control app:** status polling, stale/missing/corrupt status handling, command-file temp+move, `_updating` guard, timer shutdown and the one-time legacy notice gate showed no High or Medium fault.
- **LyricRuntime ordering and lifetime:** `Tick` order (scene, report key, camera, keys, media, music, song, offsets, then the rest), `Shutdown` cleanup and the `ControlBridge` background status writer with its lock showed no High or Medium fault.
- **`GameHooks`:** reflection self-check, all-or-nothing patch install, rollback and unpatch on failure, static `_active` handling and exception swallowing in the Harmony prefix are sound.
- **`Settings` and `SettingsMenu`:** key migrations, config clamping/cleaning, palette parsing, folder resolution and menu key routing showed no High or Medium fault beyond the help text in finding 3.
- **`MediaWatcher.ps1`:** temp-file flush and replace/copy fallback, UTF-8 without BOM, field limits, session ranking, placeholder filter and position projection showed no High or Medium fault.
- **Package scripts:** `scripts/package.ps1` stages all 29 manifest entries, checks staged-vs-manifest, cleans the temp folder in `finally`, and reads the version from the plugin csproj. `package.bat` captures `%ERRORLEVEL%` before `popd` and `pause` and returns it.
- **Installer, uninstaller and verifier:** path containment checks, protected user files (`Music`, `lyrics`, offsets, `Songs.txt`, `logs`, `control`, config), backup manifest replay order (newest first so the oldest copy wins), empty-folder cleanup, manual-copy uninstall text and batch failure exits showed no High or Medium fault.
- **Release docs version check:** all current release docs name 1.139.0 and `PublishCheck` guards the current version, zip name and stale version phrases. `RELEASE-FILES.txt` has 29 entries and names `INSTALL_1.139.0.md`. No High or Medium fault found beyond the config help in finding 3.

These findings come from code and document inspection only. No Windows run was done.

**Total: 0 High, 3 Medium (3 findings).**
