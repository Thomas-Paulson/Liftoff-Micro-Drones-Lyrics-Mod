# Bug hunt 14 - Liftoff Lyrics 1.138.0

Read-only review of the 1.138.0 tree (commit `ff5c154`, round 26). No code or existing doc was changed. No build or test was run. `T:` and `D:` were not touched. Earlier reports (`docs/bug-hunt-11.md`, `docs/bug-hunt-12.md`, `docs/bug-hunt-13.md`) were read first so this report does not repeat fixed findings.

Location note: the worktree at `ff5c154` (`/workspace/chats/f2b6c3ba3b26374b546f86e6`) is owned by another chat and is read-only from here. This report was written in this chat's worktree (`docs/bug-hunt-14.md` on branch `freebuff/fa1f831199fc3398effa39a2`), whose tree is identical to `ff5c154` (`git diff ff5c154 HEAD` is empty).

Count: **7 Medium, 0 High** (7 findings).

| # | Severity | Area | Finding |
|---|----------|------|---------|
| 1 | Medium | Offset saving | A failed offset clear is hidden by `IsSaved` and cannot be retried by Save or Reset |
| 2 | Medium | Tap sync / Songs.txt | A failed tap clear cannot be retried; a later Ctrl+F1 or nudge reports success and the old tap returns |
| 3 | Medium | Tap sync / app and report | After a failed tap clear, the app status and report still say the aligned or nudged offset is saved |
| 4 | Medium | StartNow / error display | Numpad - with no local song hides the StartNow tap-clear error with a success hint and log |
| 5 | Medium | Tap sync / app status | A tap shift restored from `Songs.txt` shows as "live only; not saved" until the next write |
| 6 | Medium | Docs vs code | Troubleshooting section 4 still says F3 saves the offset without the Remember-timing-on condition |
| 7 | Medium | Colour message | A colour change with no song says "for every song", but the next song start resets it |

## 1. Medium - A failed offset clear is hidden by `IsSaved` and cannot be retried by Save or Reset

**What goes wrong:** When `NudgeFile.Clear(...)` removes a recording key and the write fails, it removes the key from memory and adds it to `_unsaved` (`NudgeStore.cs:593-599`). Then `IsSaved(...)` only checks `_unsaved` when the recording key still has a value in `_values`. When the value is gone, it checks only the song-only key, so it returns `true` for a failed recording-key clear (`NudgeStore.cs:611-620`). Also `Clear(...)` starts with `LastSaveOk = true` and only calls `Save()` when `removed.Count > 0`. On a second Clear the memory entry is already gone, so it does nothing and reports success (`NudgeStore.cs:544-600`). As a result the report says `saved 0.0 s`, the app zero branch says `Default 0.0 s; no offset saved.` instead of naming the failed write, and pressing Save clears nothing in the file. The old offset is still in `LyricOffsets.txt` and comes back on the next game start.

**Trigger:** A song has a saved offset for this recording (audio length known, key `artist|title|length`, for example `0.50`). Make `LyricOffsets.txt` read-only and play the song. Press `Numpad 9` or `Reset to 0.0 s`. The clear removes the value from memory, the write fails, and the error shows. Now make the file writable again and press `Save offset for this recording`. `Clear` sees no value in memory and returns `LastSaveOk = true` without writing, so the game says `saved 0.0 s` and the app command succeeds. Restart the game and play the song: the old `0.50` offset comes back. Before the retry, an F7 report prints `Offset: 0.0 s (saved 0.0 s)` because `IsSaved` returned true.

**Where:** `src/LiftoffLyrics.Core/NudgeStore.cs:544-600` (`Clear`, especially 593-599), `:603-620` (`IsSaved`), `:526-537` (song-only `Clear` has the same pattern); `src/LiftoffLyrics/LyricRuntime.cs:6464-6479` (`WindowSaveOffset`), `:6283-6289` (`WindowOffsetStatus` zero branch), `:5182-5196` (report facts).

**Suggested fix:** Track dirty removals in `NudgeFile` and make `IsSaved` return false whenever the relevant recording key or song key is in `_unsaved`, even when `_values` has no value. In `Clear(...)`, call `Save()` when any target key was removed or is already in `_unsaved`, and set `LastSaveOk` from that result so a retry can succeed and a later Save refuses while the clear is still unsaved. Clear `_unsaved` only on a successful write.

## 2. Medium - A failed tap clear cannot be retried; Ctrl+F1 or a nudge later reports success and the old tap returns

**What goes wrong:** After `Songs.ClearTap(...)` fails, the runtime clears the live tap state and sets `TapClearFailed`. On the next `ForgetTapShift()`, the early check `if (!Taps.HasShift && !_clock.HasTapShift && Taps.Taps == 0) return true;` returns success without calling `Songs.ClearTap(...)` (`LyricConductor.cs:758-764`). Even if `ClearTap` were called, `SongStore.ClearTap` returns `LastSaveOk = true` and writes nothing when the memory entry is missing (`SongStore.cs:332-342`), while the old entry is still on disk from the failed write. So runtime `ForgetTapShift` logs `Tap sync: forgotten for this song...` and shows no error. A later nudge also calls `ForgetTapShift`, sees no live tap, and reports only the offset save, while the stale tap is still in `Songs.txt`.

**Trigger:** `Songs.txt` has `tap=0.20 taps=3` for a song and is read-only. Play the song and press `Ctrl+F1` (or nudge). The clear removes the entry from memory, the write fails, and the error `could not update Songs.txt; the old tap shift may come back` shows. Make `Songs.txt` writable again and press `Ctrl+F1` again. The log says the tap shift was forgotten and no error shows, but `Songs.txt` still holds the old line. Restart and play the song: the `0.20` tap shift returns and replaces the manual offset. The same happens after a nudge: fix the file, press `Numpad 8`, the new offset is saved, and the old tap still wins on the next start.

**Where:** `src/LiftoffLyrics.Core/LyricConductor.cs:758-781` (`ForgetTapShift`), `:642-678` (`Nudge`), `:685-711` (`AlignFirstLineToNow`), `:714-724` (`ForgetNudge`); `src/LiftoffLyrics.Core/SongStore.cs:332-347` (`ClearTap`); `src/LiftoffLyrics/LyricRuntime.cs:5729-5739` (Ctrl+F1 log).

**Suggested fix:** Make `SongStore` remember dirty/unsaved cleared keys, as `NudgeFile` now does for offsets. `ClearTap` must attempt a write when the key is dirty even if the memory entry is already gone, and return false until that write succeeds. `ForgetTapShift` must not return true early while the previous clear failed (for example when `TapClearFailed` is true or the store reports a pending clear), so Ctrl+F1, Nudge, Reset, Align and StartNow can retry and report the real result.

## 3. Medium - After a failed tap clear, the app status and report still say the aligned or nudged offset is saved

**What goes wrong:** Round 26 added `TapClearFailed` and an immediate error for Nudge, Reset, StartNow, Align and Ctrl+F1, and added `NudgeFile.IsSaved` to the status and report. But `WindowOffsetStatus` and the F7/F10 report still decide "saved" only from `NudgeFile.IsSaved` and the stored offset matching the live shift (`LyricRuntime.cs:6298-6305` and `:5182-5196`). They do not look at a stale tap line left in `Songs.txt` after a failed clear. During Nudge or Align the new offset is written to `LyricOffsets.txt` successfully, so after the one in-game error the control app/F2 window says `Saved for this recording.` or `Aligned first line to now; saved for this recording.` and the report prints the offset as saved. On the next play the old tap shift from `Songs.txt` replaces the offset, so the claimed saved offset does not take effect.

**Trigger:** `Songs.txt` has a saved tap shift of `+0.2 s` and is read-only. Play the song. Press `F3` at the first sung line (or nudge). The align/nudge saves a new offset to `LyricOffsets.txt`, clears the live tap, and fails to update `Songs.txt`, so `TapClearFailed` is true and the short error shows. In the control app the Offset line still shows `Aligned first line to now; saved for this recording.` (or `Saved for this recording.`). Press F7 and the report says the offset is saved. Restart and play the song: `Songs.txt` restores the old `+0.2 s` tap, which overrides the aligned/nudged offset. After Reset, the report prints `Offset: 0.0 s (saved 0.0 s)` while the old tap still overrides the reset.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:6262-6281` and `:6298-6305` (`WindowOffsetStatus`), `:5182-5196` (report facts); `src/LiftoffLyrics.Core/LyricConductor.cs:700-707` (`AlignFirstLineToNow` continues to save the offset after `ForgetTapShift` fails), `:642-677` (`Nudge`); `src/LiftoffLyrics.Core/SongStore.cs:332-347`.

**Suggested fix:** Expose whether `Songs.txt` has an unsaved tap change (or check `_conductor.TapClearFailed` and a persistent SongStore dirty state) from `WindowOffsetStatus` and the report facts. When it is set, do not say the offset is saved without a warning: return wording such as `Saved in LyricOffsets.txt, but the old tap shift in Songs.txt may override it.` and print the same warning in the report. Clear the warning only after `Songs.txt` is rewritten successfully.

## 4. Medium - Numpad - with no local song hides the StartNow tap-clear error with a success hint and log

**What goes wrong:** In the key handler, when `KeyPlayPause` is pressed and there are no local song files, the code calls `StartNow(now)` and then unconditionally sets `_hintText = "words start at 0:00"` and logs that the key starts the words at 0:00 (`LyricRuntime.cs:4857-4868`). `StartNow(now)` checks `_conductor.TapClearFailed`, calls `ShowErrorNow(UserMessages.SongsSaveFailed)` and returns (`LyricRuntime.cs:7272-7276`). The caller then replaces the error hint with the success hint and writes a success log line. The `_lastError` field stays set for the control app, but the in-game user sees no error and the log claims success.

**Trigger:** Remember timing per song is on. `Songs.txt` is read-only and holds a saved tap shift for the current song. There are no song files in `Music`, so `Numpad -` takes the no-media "start words at 0:00" path. Play the song and press `Numpad -`. `StartNow` calls `ForgetTapShift`, which fails to clear `Songs.txt`; the error is shown and immediately overwritten by the hint `words start at 0:00`, and the log says `Keys: Numpad - starts the words at 0:00...`. The old tap shift can still return on the next start.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:4857-4868` (no-local-song branch), `:7261-7276` (`StartNow`), `src/LiftoffLyrics.Core/LyricConductor.cs:784-809` (`StartNow` ignores the result of `ForgetTapShift`).

**Suggested fix:** Make `StartNow(double now)` return a bool (false when `TapClearFailed` is set), and only set the `words start at 0:00` hint and log in the no-local-song branch when it returns true. Let the error hint and log stay in place when the tap clear failed.

## 5. Medium - A tap shift restored from `Songs.txt` shows as "live only; not saved" until the next write

**What goes wrong:** `SongStore.LastSaveOk` is an auto-property with default value `false`, and its `Load()` method never sets it to `true` after a successful read (`SongStore.cs:116`, `:134-264`). The constructor calls `Load()`, so right after startup `_songs.LastSaveOk` is false even though `Songs.txt` was read correctly. When a song with a saved tap shift starts, `StartSong` restores the tap from `Songs.Get(...)`, and `_songs.LastSaveOk` is still false because no write has happened this session. `WindowOffsetStatus` then checks `_songs != null && _songs.LastSaveOk` and returns `Tap sync is live only. Not saved.` (`LyricRuntime.cs:6278-6280`). The tap shift is actually in `Songs.txt` and comes back on every start.

**Trigger:** Put a line with `tap=0.20` and `taps=3` for a song in `Songs.txt`. If `LyricOffsets.txt` has no offset for it, start the game and play that song (remember timing on). Before pressing tap or colour keys, open the control app or F2 window: the Offset status says `Tap sync is live only. Not saved.` although the tap shift was just loaded from `Songs.txt`. The user may press Ctrl+F1 or tap again because the app says it was not saved. The status becomes `Saved for this recording (tap sync).` only after some later successful write to `Songs.txt`.

**Where:** `src/LiftoffLyrics.Core/SongStore.cs:116` (`LastSaveOk` default false), `:134-264` (`Load` returns without setting it true); `src/LiftoffLyrics/LyricRuntime.cs:6278-6280` (status check); `src/LiftoffLyrics.Core/SongStore.cs` constructor (calls `Load()`).

**Suggested fix:** Set `LastSaveOk = true` after a successful `Load()` (for example at the end of `Load`, as `NudgeFile` does in its constructor), and leave it false only when a write fails. If per-entry state is needed later, track saved tap/look per key rather than one flag for the whole file.

## 6. Medium - Troubleshooting section 4 still says F3 saves the offset without the Remember-timing-on condition

**What goes wrong:** `docs/TROUBLESHOOTING.md` section 3 step 8 now correctly says the F3 align saves the exact offset for this audio length when `Remember timing per song` is on, and applies live only when it is off (lines 126-133). But section 4 step 5, line 163, still says: `If an extra intro makes the words early, press F3 once when the first sung line starts (or click Align first line to now); Numpad 9 undoes it if needed. That saves the offset for this audio length...` with no Remember-timing condition. A player with `Remember timing per song = off` who follows section 4 expects the offset to be saved, but `AlignFirstLineCore` applies it live only and reports `aligned; timing memory is off, so it is not saved`; after a restart the offset is gone. The same unconditional wording also appears in `QUICKSTART.md:21-22` and `docs/CONTROLS.md:470,530`, while `docs/CONTROLS.md:41` says the fix is only about the troubleshooting text.

**Trigger:** Set `Remember timing per song = off`, play a song with an extra intro, and follow section 4 step 5 (or the Quick start key list): press F3 at the first sung line. The words align for this session only; the in-game message says it was not saved, and after closing and starting the game again the timing is back to 0.0 s, as documented only in section 3 step 8.

**Where:** `docs/TROUBLESHOOTING.md:163` (compare `:126-133`); same wording in `QUICKSTART.md:21-22` and `docs/CONTROLS.md:470,530`; code behaviour in `src/LiftoffLyrics/LyricRuntime.cs:6382-6395` (`AlignFirstLineCore`).

**Suggested fix:** In `docs/TROUBLESHOOTING.md:163`, add: `The mod saves the offset for this audio length when Remember timing per song is on; with it off, it applies live only and is not saved.` Make the same correction in `QUICKSTART.md:21-22` and `docs/CONTROLS.md:470,530` if the goal is one consistent player rule, and add a `PublishCheck` assertion that guards the section 4 wording against the old unconditional phrase.

## 7. Medium - A colour change with no song says "for every song", but the next song start resets it

**What goes wrong:** Pressing Shift+F6 (`NextColour`) with no song playing sets the live `_songColour` to the next palette colour and writes the log line `Colour: <hex>, for every song.` (`LyricRuntime.cs:5753-5767`). It does not save this choice to the config or to `SongStore`. When any song starts, `PollMedia` sees the song key change and calls `ApplySongLook()` (`LyricRuntime.cs:7665`). For a song with no saved look, `ApplySongLook()` calls `ApplyLook(_normalStyle, null)`, which sets `_colourIndex = -1` and `_songColour = null` (`LyricRuntime.cs:5771-5784`, `:5828-5829`), so the chosen colour is replaced by the normal palette. If the song has a saved look, that saved look replaces it too. The colour does not apply to every song and is also lost after a restart.

**Trigger:** Start the game without any song playing (or after a song ended). Press `Shift+F6` to choose a colour. The log says `Colour: ff8a3d, for every song.` and the live look changes. Then play a song with no saved look: the words use the normal palette, not `ff8a3d`. Restart the game and the choice is gone as well.

**Where:** `src/LiftoffLyrics/LyricRuntime.cs:5743-5767` (`NextColour` and its `for every song` log), `:5771-5790` (`ApplySongLook`), `:5828-5829` (`ApplyLook` resets `_colourIndex` and `_songColour`), `:7665` (`ApplySongLook` called on song start).

**Suggested fix:** Choose one behaviour and make code and message match. If "for every song" is intended, keep a global default colour (persist it in the config, or keep `_songColour` as the fallback in `ApplySongLook` when a song has no saved colour) so it survives song changes and restarts. If the choice is only live, change the log and hint to say `live only; not saved` and do not claim it applies to every song.

## Checked, no High or Medium fault found

- **StartNow no-media branch:** the round 26 change clears the live offset and starts at 0:00, so a negative offset no longer skips line one. No fault found beyond the error-display path in finding 4.
- **Remember timing off paths:** `EnsureNudges` refuses to create `NudgeFile`, `StepOffsets` returns early, Align reports `AlignTimingOff` with a not-saved hint, the app status returns the timing-memory-off text, and Save refuses with `TimingMemoryOff`. No High or Medium fault found.
- **Colour save status with `Songs.txt` off or read-only:** `SaveSongLook` returns `LastSaveOk`, and `NextColour` now says `timing memory is off; live only.` or `live only; not saved.` instead of claiming a save. No fault found beyond the no-song message in finding 7 and the restored-tap status in finding 5.
- **Offset save/load round trip for normal values:** key cleaning, recording length buckets, `format 2` marker, rounded values, read-only/corrupt load handling and late audio-length reload showed no High or Medium fault beyond finding 1.
- **Tap sync math and saved restore:** tap averaging against raw song position, `TapSync.Restore` and saved tap lookup work as documented; only the status and clear-failure paths in findings 2, 3 and 5 are wrong.
- **Control app:** status polling, stale/missing/corrupt status handling, command-file temp+move, `_updating` guard, timer shutdown and the one-time legacy notice gate showed no High or Medium fault.
- **LyricRuntime ordering and lifetime:** `Tick` order (scene, report key, camera, keys, media, music, song, offsets, then the rest), `Shutdown`/`OnDestroy` cleanup and the `ControlBridge` background status writer with its lock showed no High or Medium fault.
- **`GameHooks`:** reflection self-check, all-or-nothing patch install, rollback and unpatch on failure, static `_active` handling and exception swallowing in the Harmony prefix are sound.
- **`Settings` and `SettingsMenu`:** key migrations, config clamping/cleaning, palette parsing, folder resolution and menu key routing showed no High or Medium fault.
- **`MediaWatcher.ps1`:** temp-file flush and replace/copy fallback, UTF-8 without BOM, field limits, session ranking, placeholder filter and position projection showed no High or Medium fault.
- **Package scripts:** `scripts/package.ps1` stages all 29 manifest entries, checks staged-vs-manifest, cleans the temp folder in `finally`, and reads the version from the plugin csproj. `package.bat` captures `%ERRORLEVEL%` before `popd` and `pause` and returns it.
- **Installer, uninstaller and verifier:** path containment checks, protected user files (`Music`, `lyrics`, offsets, `Songs.txt`, `logs`, `control`, config), backup manifest replay order (newest first so the oldest copy wins), empty-folder cleanup, manual-copy uninstall text and batch failure exits showed no High or Medium fault.
- **Release docs version check:** all current release docs name 1.138.0 and `PublishCheck` guards the current version, zip name and stale version phrases. No High or Medium fault beyond the Troubleshooting wording in finding 6.
- **Troubleshooting limit message and Numpad 9 wording:** line 100 matches `UserMessages.OffsetLimited` and line 108 says Numpad 9 clears the old value and F3 or a nudge sets it again; section 3 step 8 has the right Remember-timing scope. Only the section 4 duplicate at line 163 is still wrong (finding 6).

These findings come from code and document inspection only. No Windows run was done.
