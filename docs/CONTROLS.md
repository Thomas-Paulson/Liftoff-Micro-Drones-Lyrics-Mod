# Liftoff Lyrics - controls and install

This page lists every key, the control app buttons and the install steps.
The current release is 1.161.55. With `Nudge the current line (default off)` on in the Look tab, the Cues tab shows `Left`, `Right`, `Turn left`, `Turn right`, `Reset line` and `Reset song` buttons in the `Nudge the current line (turn the Look tab switch on too)` group.

The history sections lower on this page name old install notes and old files that are not kept in the public repository.

## Install steps

Do these steps in order.

1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.161.55.zip` into a new folder.
3. Double-click `INSTALL.bat` in the unzipped folder.
   It copies the six plugin files to
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`.
   It keeps your `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control`
   files and BepInEx config.
   It first copies the old plugin folder to
   `BepInEx\LiftoffLyrics-backup-<date>\plugin`.
4. Run `Verify.bat` from the unzipped package folder.
   Every line must show PASS. The six plugin files must be there and the versions
   must match.
5. Check that these six files are in
   `<game folder>\BepInEx\plugins\LiftoffLyrics\`:
   `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`,
   `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1` and
   `SourceCheck.exe`.
6. Run `LiftoffLyricsControl.exe --selftest` from Command Prompt in that folder.
   It must print `22 checks, 0 failed.` and exit with code 0.
   This works with the game closed.
7. Start the game. The words show with no key press.
   To use the desktop control app, double-click `LiftoffLyricsControl.exe`.

If `Verify.bat` fails, send the `FAIL` line, the end lines and `verify.txt`.

## Round 29 bug hunt 16 fixes (1.141.0)
- **Restored tap and look writes:** `SongStore` keeps tap and look write failures apart, so a failed look write for the same song no longer makes its restored tap show as not saved.
- **Zero-offset status:** after a failed offset clear or save, the zero-shift status says `Live offset is 0.0 s, but LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.` instead of `no offset saved`.
- **Player docs:** `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` state the `Remember timing per song` on/off rule for `F3` and the current error text.
- **Check scripts:** `scripts/check.ps1` and `scripts/proof.sh` take the version from the plugin csproj and no longer expect 1.50.0.
- **Checks and release:** `Round29Check` adds 4 offline checks; full suite prints `4356 checks, 0 failed.` `LiftoffLyrics-1.141.0.zip` has 29 entries and replaces `LiftoffLyrics-1.140.0.zip`.
- **Windows check:** see the Windows test sheet, section 50 (in the source tree only).

## Round 28 bug hunt 15 fixes (1.140.0)
- **StartNow status:** `StartNow` clears `_alignedKey`, and the zero-shift status branch checks `NudgeFile.IsSaved` and reports the saved offset that will apply on the next play instead of `no offset saved` or `no offset needed`.
- **Tap saved per song:** `SongStore.IsTapSaved` tracks `_unsavedKeys` per song key, so a failed look write for another song or a failed bad-line rewrite in `Load` no longer makes a restored tap show as not saved.
- **Config help:** the `Tap the beat` and `Align first line to now` help text states the `Remember timing per song` on/off rule and says `for this audio length`; `PublishCheck` guards both phrases.
- **Checks and release:** `Round28Check` adds 3 offline checks; full suite prints `4352 checks, 0 failed.` `LiftoffLyrics-1.140.0.zip` has 29 entries and replaces `LiftoffLyrics-1.139.0.zip`.

## Round 27 bug hunt 14 fixes (1.139.0)
- **Failed offset clear:** `NudgeFile` marks a failed clear unsaved even when the value is gone, and `Clear` retries the write so Save and Reset can recover.
- **Failed tap clear:** `SongStore.ClearTap` tracks pending clears and retries the write; `ForgetTapShift` retries while a clear is pending.
- **Stale tap status and report:** `WindowOffsetStatus` and the report facts warn that the old tap shift in `Songs.txt` may override the saved offset until the clear succeeds.
- **Numpad - error:** the no-local-song branch sets the 0:00 hint and log only when `StartNow` returns true; a failed `Songs.txt` tap clear keeps the error.
- **Restored tap:** `SongStore.Load` sets `LastSaveOk = true`, so a loaded tap shift shows as saved before the next write.
- **Align timing docs:** troubleshooting section 4, Quick start and this file state the `F3` align save rule with `Remember timing per song` on or off.
- **No-song colour:** `NextColour` logs `live only; not saved` when no song is playing and does not say `for every song`.
- **Checks and release:** `Round27Check` adds 7 offline checks; full suite prints `4349 checks, 0 failed.` `LiftoffLyrics-1.139.0.zip` has 29 entries and replaces `LiftoffLyrics-1.138.0.zip`.

## Round 26 bug hunt 13 fixes (1.138.0)
- **StartNow:** the no-media branch clears the live offset and starts at 0:00, so a negative offset no longer skips line one.
- **Remember timing off:** Align reports `aligned; timing memory is off, so it is not saved`, the hint says not saved, and the app says `Timing memory is off; aligned for this session only.` Save refuses with `timing memory is off; the offset is not saved`.
- **Failed offset write:** `NudgeFile` marks keys whose write failed; the app and report say not saved or `Not saved (could not save the offset).`
- **Look save status:** a colour change says saved only when `Songs.txt` was written; otherwise it says timing memory is off or live only and not saved.
- **Tap clear failure:** a failed tap clear in `Songs.txt` sets `TapClearFailed` and shows `could not update Songs.txt; the old tap shift may come back`.
- **Troubleshooting:** the offset limit is `offset must be between -600.0 and 600.0 s`; `Numpad 9` clears the old value and `F3` or a nudge sets it again; the `F3` align saves per audio length when Remember timing is on and applies live only when off.
- **Checks and release:** `Round26Check` adds 6 offline checks; full suite prints `4342 checks, 0 failed.` `LiftoffLyrics-1.138.0.zip` replaces `LiftoffLyrics-1.137.0.zip` and has 29 entries.

## Round 25 bug hunt 12 fixes (1.137.0)
- **StartNow:** `Numpad +` / `This song starts now` drops any tap shift and shifts by the position minus the saved offset, so line one starts now with a saved offset or tap shift.
- **Nudge during tap sync:** a nudge while tap sync is active absorbs the tap shift into the manual offset first, moves one step from where the words are, and saves the new value.
- **Remember timing off:** `Remember timing per song = off` stops Align and `Save offset for this recording` from writing `LyricOffsets.txt`. Align still applies live and reports not saved; Save refuses.
- **Tap sync status:** tap sync and the app say saved only when `Songs.txt` was written; otherwise the tap shift is live only.
- **Package batch:** `scripts/package.bat` captures the PowerShell exit code before `pause` and exits with it.
- **Troubleshooting:** the extra-intro step says `Numpad 9` undoes the `F3` align if needed.
- **Checks and release:** `Round25Check` adds 6 offline checks; full suite prints `4336 checks, 0 failed.` `LiftoffLyrics-1.137.0.zip` replaces `LiftoffLyrics-1.136.0.zip` and has 29 entries.

## Round 24 bug hunt 11 fixes (1.136.0)
- **Package script:** `scripts/package.ps1` now copies `LiftoffLyricsControl.exe` and ships exactly the 29 files in `RELEASE-FILES.txt`. A zip built with it installs and passes the release check. No dev or test files ship.
- **Nudge saving:** after `StartNow` or `Numpad -` below 600 s, a nudge changes and saves the live offset again.
- **Save above 600 s:** `Save offset for this recording` after `StartNow` above 600 s is refused with `offset must be between -600.0 and 600.0 s`. What is saved and what the app reports agree.
- **Docs versions:** `docs/TROUBLESHOOTING.md` names the current plugin version. All release docs said 1.136.0, and a release check guarded the current version.
- **Checks and release:** `Round24Check` adds 5 offline checks and the release docs check adds 1; full suite prints `4330 checks, 0 failed.` `LiftoffLyrics-1.136.0.zip` replaces `LiftoffLyrics-1.135.0.zip` and has 29 entries.

## Round 23 bug hunt 10 fixes (1.135.0)

- **Dangling separators:** a bullet, middle dot or dash left at either end after noise removal is cleaned, so `Get Lucky • Official Video` becomes `Get Lucky`. A separator inside a real name such as `AC•DC` or `Beyoncé • Live` stays.
- **Edge profiles:** a capitalized headline such as `Today's News` is rejected. Real profiles such as `John A. Smith`, `Mr. Thomas`, `Thomas's Work Laptop` and `[Work]` are accepted, and earlier rejected cases still fail.
- **Song-first dots:** song-first Spotify titles split when the artist starts with `Official`, `Live`, `Lyrics` or `Audio`, while labels such as `Live at Wembley` or `Official Video` stay with the song.
- **StartNow and 600 s:** `This song starts now` past 600 s then one nudge moves by the step without clamping to 600 s, jumping the words or saving. A normal offset still clamps and saves at 600 s.
- **Checks:** `Round23Check` adds 4 offline checks; full suite prints `4324 checks, 0 failed.` `LiftoffLyrics-1.136.0.zip` replaces `LiftoffLyrics-1.134.0.zip` and has 29 entries.

## Round 22 bug hunt 9 fixes (1.134.0)

- **Numbered names and counters:** real names such as `(99) Problems`, `(100) Years` and `(24) Hours` keep their prefix after a play or pause mark and in Edge multi-tab windows. A clear counter before a mark, with no space after it, or ending in `+` is removed. `(99+)` and unspaced `(100)` counters are removed, and lyric lookup tries both forms for a plain `(100) Song`.
- **Middle dots and bullets:** middle dots and bullets inside real names such as `Beyoncé • Live` and `AC•DC` stay in the name in artist-first YouTube, VLC and Spotify titles. Song-first `Song · Artist` forms still split, and labels such as `Live` stay with the song.
- **Edge profiles:** article-like punctuation segments no longer pass as music tabs. Real profiles with `&`, `+`, a comma, a colon, apostrophes, brackets, periods or unspaced hyphens still parse.
- **Checks:** `Round22Check` adds 5 offline checks; full suite prints `4320 checks, 0 failed.` `LiftoffLyrics-1.134.0.zip` replaces `LiftoffLyrics-1.133.0.zip` and has 29 entries.

## Round 21 bug hunt 8 fixes (1.133.0)

- **Tab counter and real names:** a leading `(n)` tab counter is removed only when it is clearly a counter: before or after a play, pause or stop mark, with no space after it, or in a title with an Edge multi-tab tail. Real names such as `(1) Song` and `(12) Hits` keep their prefix. Play, pause and stop mark checks work with counters of any length.
- **Dashes and bullets:** en, em, figure and minus dashes, middle dots and bullets now split the artist and song name in browser and player titles instead of turning into spaces.
- **Renamed Edge profiles:** profiles with an apostrophe, brackets, a period, an unspaced hyphen or a longer name now count as music tabs and parse correctly. Article titles with spaced hyphens or pipes and names over 64 characters are still rejected.
- **Checks:** `Round21Check` adds 3 offline checks; full suite prints `4315 checks, 0 failed.` `LiftoffLyrics-1.133.0.zip` replaces `LiftoffLyrics-1.132.0.zip` and has 29 entries.

## Round 20 bug hunt 7 fixes (1.132.0)

- **Edge titles:** Edge windows with more than one tab (`and 1 more page`, `and 16 more pages`) and Edge windows with a renamed profile now count as music tabs and parse to the right artist and song. Plain non-music tabs are still rejected.
- **Chrome Incognito:** real `Google Chrome (Incognito)` music tabs now count as playing under the normal Chrome rules.
- **Numbered names:** only a short 1-2 digit tab counter followed by a space is removed. Real names such as `(1999) Song` and `(500) Days` keep their prefix. Play, pause and tab-counter rules still work.
- **Checks:** `Round20Check` adds 3 offline checks; full suite prints `4312 checks, 0 failed.` `LiftoffLyrics-1.132.0.zip` replaces `LiftoffLyrics-1.131.0.zip` and has 29 entries.

## Round 19 bug hunt 6 fixes (1.131.0)

- **Notice repeat:** a stale `control\old-timing-notice.txt` plus a read-only `control` folder no longer reopens the old-timing notice on every poll. It shows once per app run.
- **Edge titles:** real Edge titles with the zero-width space in the browser name and `InPrivate` before the browser count as music tabs for normal, profile and private windows. Playing titles start words; paused ones do not.
- **HUD trim slide:** the first surviving docked word slides to its new slot after a trim instead of snapping, including at `Words per cue` 1.
- **Tab counter:** a leading `(n)` tab counter is removed from the artist and song name before lookup and display.
- **Checks:** `Round19Check` adds 4 offline checks; full suite prints `4309 checks, 0 failed.` `LiftoffLyrics-1.131.0.zip` replaces `LiftoffLyrics-1.130.0.zip` and has 29 entries.

## Round 18 bug hunt 5 fixes (1.130.0)

- **Gate row order:** split gate cues read in lyric order for 1, 2 and 3 rows per column, with the left column filled before the right.
- **HUD trim and layout:** the earliest live docked cue fades out smoothly in place; the remaining docked words are re-laid out in lyric order with no gap or overlap.
- **Browser profiles and title glyphs:** Chrome profile, Firefox private and Edge InPrivate music tabs count as playing, paused ones do not; play, pause and stop symbols inside song names no longer misreport play state.
- **Docs and cleanup:** `INSTALL.txt` and the INSTALL note list `Songs.txt`; README notice memory text matches 1.129.0 behaviour; dead test-only helpers are removed or marked legacy.
- **Checks:** `Round18Check` adds 9 offline checks; full suite prints `4305 checks, 0 failed.` `LiftoffLyrics-1.130.0.zip` replaces `LiftoffLyrics-1.129.0.zip` and has 29 entries.

## Round 17 release-candidate consolidation (1.129.0)

- **Changelog and test sheet:** versions 1.118.0 to 1.129.0 each have one short plain-language note. `docs/TESTING.md` starts with one ordered Release check list for Windows.
- **Notice memory:** the old-timing notice memory is `control\old-timing-notice.txt`. If that folder is not writable, the notice shows once per app run and the app still works without an error.
- **Installer and uninstaller:** user files stay on upgrade and uninstall: `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` (with the notice memory) and BepInEx config. The end messages name `Songs.txt`.
- **Checks:** `Round17Check` adds 3 offline checks; full suite prints `4295 checks, 0 failed.` `LiftoffLyrics-1.130.0.zip` replaces `LiftoffLyrics-1.128.0.zip` and has 29 entries.

## Round 16 bug hunt 4 fixes (1.128.0)

- **Window titles:** regular YouTube needs its play mark, other music sites count as playing unless they have a pause or stop mark, a playing foreground player beats a playing background browser, and a site word in a news or article title is not a music tab.
- **HUD and replacement:** the HUD keeps at most three live docked words in lyric order, a 4-6 word cue is not docked as one piece, and a cue at the end of the previous line can be replaced when old enough and free.
- **Fade and gates:** low frame rates fade smoothly with a 1/3 per-frame cap and no freeze; fade-out uses its own span; wide 4-6 word cues split across gate rows without stalling.
- **Docs and notice:** shipped docs match the current fade and play rules; the old-timing notice stays away until the timing files change.
- **Checks:** `Round16Check` adds 11 offline checks; full suite prints `4292 checks, 0 failed.` `LiftoffLyrics-1.128.0.zip` replaces `LiftoffLyrics-1.127.0.zip` and has 29 entries.

## Round 15 wording pass (1.127.0)

- **Player wording:** plugin and app messages are shorter and use one term each: `offset`, `HUD`, `saved timing` and `song picker`. The old-timing notice, lookup errors, key hints, settings menu rows and report hints are clearer.
- **No duplicate app error:** a stale, corrupt or unreadable status file shows its error once, in the footer. A missing plugin folder shows its instruction once, in the footer. F2 and the app show the offset without repeating the default next to it.
- **Labels:** the app timing group is `Offset (this song)`, the app HUD group is `HUD`, the settings row is `Word size`, the F2 colour button is `Line colour`, and the report hint says `Run F10 in the game to write it`.
- **Checks:** `Round15Check` adds 1 offline check; full suite prints `4280 checks, 0 failed.` `LiftoffLyrics-1.127.0.zip` replaces `LiftoffLyrics-1.126.0.zip` and has 29 entries.

## Round 14 upgrade path pass (1.126.0)
- **Upgrade and uninstall:** upgrade keeps `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and BepInEx config. Old shader files, root leftovers and stale docs are backed up and removed. Uninstall removes those old leftovers too and keeps the user files. `Songs.txt` is protected like `LyricOffsets.txt`.
- **Crash safety:** a complete, empty or cut `.tmp` file beside a marked offsets or songs file does not change the real file and does not show the legacy notice. A failed save leaves the marked file intact. Empty or cut files do not show the notice wrongly.
- **App notice:** one short message on the first valid status when an unmarked file has entries. It says to press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again.
- **Checks:** `Round14Check` adds 4 offline checks; full suite prints `4279 checks, 0 failed.` `LiftoffLyrics-1.126.0.zip` replaces `LiftoffLyrics-1.125.0.zip` and has 29 entries.

## Round 13 bug-hunt fixes (1.125.0)

- **Old saved offsets and tap shifts:** `LyricOffsets.txt` and `Songs.txt` now write a `format 2` marker on save. Old files from 1.122.0 and earlier and files from 1.123.0/1.124.0 have the same unmarked layout, so values are left unchanged and never flipped. When an unmarked file with entries loads, the companion app shows a one-time notice: an old value from 1.122.0 or earlier now moves words later, opposite of before; press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values from 1.123.0 or newer are correct.
- **Play state (1.128.0):** Chrome, Edge, Firefox, YouTube Music, Spotify and desktop player titles count as playing unless they have a pause or stop mark. Regular YouTube counts as playing only with its play mark. A playing foreground player beats a playing background browser, and a site word in a news or article title is not a music tab.
- **Cues and fade:** Words per cue 4 to 6 gives 4-, 5- and 6-word cues. Characters per cue always applies, with at least one word per cue. Fade in reaches full over the configured `Fade in (s)` time at 30, 60 and 90 fps.
- **HUD, replacement and docs:** the HUD dock limit counts words, not phrases (at most three words from one line). Cross-line replacement uses line-relative word places and the old phrase's own word times. The align formula in this file is corrected.
- **Checks:** new `Round13Check` adds 10 offline checks; full suite prints `4275 checks, 0 failed.` `LiftoffLyrics-1.125.0.zip` replaces `LiftoffLyrics-1.124.0.zip` and has 29 entries.

## Round 12 end-to-end check (1.124.0)

- **Offset wording:** positive offsets, `[offset:+500]`, Numpad 8 and `later` move words later. Numpad 7 and `earlier` move words earlier. F3 align saves a positive offset for an extra intro. Plugin, app, config text and shipped docs agree.
- **Saved offsets from 1.122.0 and earlier:** old versions had the offset sign backwards. Existing `LyricOffsets.txt` lines are left unchanged, because old files and 1.123.0 or newer files share the same format. A positive old saved value now moves words later, opposite of before. Press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again, to fix an affected recording. Values saved by 1.123.0 or newer are already correct.
- **3-word cues and layout:** a 10-word line, a one-word line and a line after a long gap show cues 3 + 3 + 3 + 1, 1, and 3 + 2. Wall rows and HUD wrap keep every word in order inside the margins with no overlap. A late gap word docks at its own time and all words stay in lyric order.
- **Clean package:** fresh-folder unzip has all 29 manifest entries; installer coverage and uninstaller backup manifest are checked. Shipped docs do not tell the user to open files that are not in the zip.
- **Checks:** new `Round12Check` adds 5 offline checks; full suite prints `4265 checks, 0 failed.` `LiftoffLyrics-1.124.0.zip` replaces `LiftoffLyrics-1.123.0.zip` and has 29 entries.

## Round 11 rules audit (1.123.0)

- **Cue groups:** the configured cue size is used again, default 3 words. A normal 7-word line shows as 3 + 3 + 1; a single word only shows when the line has one word left.
- **Offset sign:** positive offsets, `[offset:+500]`, Numpad 8 and `later` all move words later; negative offsets and `earlier` move them earlier. Align saves a positive offset for an extra intro.
- **Paused startup:** a loaded but paused local song or a paused/idle browser or player window starts no song and no lookup. Music-site titles count as playing unless they have a pause or stop mark; regular YouTube needs its play mark. A bad service reply (server error, HTML error page or empty body) is not cached as a 24 h miss.
- **Fade in:** wall and HUD words use the `Fade in (s)` setting, default 0.25 s, with smooth frame steps.
- **Replacement and HUD:** an old live word from the line before can be replaced when it is more than 3 words ago, and the replacement spot must be clear of other live words. A showing word behind or outside the view docks to the HUD. The 35% occlusion rule stays per word; HUD gap fill keeps earlier docked words and slides later ones only to keep lyric order.
- **Clean package:** the dead On-screen line menu item is removed, docs no longer promise an on-screen line, `SETTINGS.md` links only shipped docs, and no developer design note ships. `Install.ps1` counts `.vtt` lyric files as existing lyrics.
- **Checks:** new `Round11Check` adds 11 offline checks; full suite prints `4260 checks, 0 failed.` `LiftoffLyrics-1.123.0.zip` replaces `LiftoffLyrics-1.122.0.zip` and has 29 entries.

## Round 10 rules conformance (1.122.0)

- Local music stops at the end of a song. Nothing starts by itself; the next song waits for `Numpad -`, the song picker or the control app.
- The HUD occlusion rule docks a word only when more than 35% of it is hidden. An exact 35% share never docks. Two hidden words in one line dock in lyric order with no gap.
- New `Round10Check` adds 9 offline checks (far wall, already-full wall, replacement pose and facing, borderline occlusion fractions, two hidden words in one line, floor upright/facing/height, first-start no playback, song-end no playback). Full suite prints `4248 checks, 0 failed.` `LiftoffLyrics-1.122.0.zip` replaces `LiftoffLyrics-1.121.0.zip` and has 30 entries.
- The approved look, word placement, HUD layout and replacement rule are unchanged.

## Round 9 bug hunt 2 (1.121.0)

- A manual lyric file chosen with `Numpad 6` belongs only to the song it was chosen for. A new song runs its own local or online lookup.
- New app commands run after a backward Windows clock step; commands left from an earlier session are still ignored.
- The fuzzy and loose lookup tiers reject `Hello` vs `Hello Goodbye`; radio-edit, live and typo matches still work.
- `Verify.bat` passes a missing `lyrics` folder and only notes a failed Desktop copy of `verify.txt`; the file stays in the game folder.
- Quitting during a lookup no longer waits up to 5.5 s for the network worker.
- Round 9 removed the old on-screen overlay wording at that time; 1.156.32 brings the Numpad 2 on-screen lyric toggle back with the safe-area and HUD rules.
- `Round9Check` adds 7 offline checks; full suite prints `4239 checks, 0 failed.` `LiftoffLyrics-1.121.0.zip` replaces `LiftoffLyrics-1.120.0.zip` and has 30 entries.

## Round 8 player files (1.120.0)

- `MediaWatcher.ps1` writes `nowplaying.txt` through a flushed temp file and swaps it in with `File.Replace`, so a reader never sees a half line. Tabs and control characters become spaces, emoji stay whole, and very long fields are capped; browser window titles up to 2048 characters are read.
- `Install.ps1` and `Uninstall.ps1` create folders with .NET and replace files with `File.Replace` plus a copy fallback, so paths with spaces, `[`/`]`, OneDrive and non-English user names work. A folder you cannot write shows a short message with the next step. Running install twice is safe.
- `Verify.bat` fails a `sourcecheck.txt` with no `Result:` line, keeps the window open on failure, and `SourceCheck.exe` writes its report through a flushed temp file.
- F2 and the app say `Saved for this recording`; the app shows `Status: waiting for the mod status file` without a duplicate footer error.
- `Round8Check` adds 10 offline checks; full suite prints `4232 checks, 0 failed.` `LiftoffLyrics-1.120.0.zip` replaces `LiftoffLyrics-1.119.0.zip` and has 30 entries.

## Round 7 hardening (1.119.0)

- Saves to `LyricOffsets.txt`, `Songs.txt`, the lyric cache and the control status write a flushed temp file and swap it in with `File.Replace`; a game quit or power cut mid-save leaves the old or new file complete. A failed save keeps the old file and says `could not save the offset`.
- Round 6 edge cases: the 400-entry cap note says `one old entry was removed`; saving an offset from the app or F2 window keeps it when the audio length arrives late; a command written just before game start in the same second still runs; a busy lookup queue keeps the song unasked, retries until queued and shows `lookup busy; try again`.
- Upgrades back up and remove old shader bundles, old shader folders and stale docs from earlier versions.
- The F2 window fits tiny and high-DPI screens and shortens long or emoji song and status text; the app keeps its short labels, ellipsis and reconnect when the game closes and reopens.
- With no network, lookup returns quickly, writes no miss note and shows `lyrics lookup could not reach lrclib.net`; a missing lookup service shows `online lookup is not available`. The game runs normally.
- `Round7Check` adds 11 offline checks; full suite prints `4222 checks, 0 failed.` `LiftoffLyrics-1.119.0.zip` replaces `LiftoffLyrics-1.118.0.zip` and has 30 entries.

## Bug hunt fixes (1.118.0)

This release fixes the 15 findings in the read-only 1.116.0 review. Earlier keys, offsets,
the hint, align and look are unchanged. `LiftoffLyrics-1.118.0.zip` replaces `LiftoffLyrics-1.117.0.zip`
and `RELEASE-FILES.txt` still lists 30 entries.

- **Numbers and offsets:** the media watcher writes dotted numbers on every Windows display
  language. A saved per-recording offset now applies when the player reports the length
  after the song starts. A nudge stops at +/-600.0 s and shows `offset must be between -600.0 and 600.0 s`.
- **Online lookup:** a request dropped by a full fetch queue is not marked asked and is
  retried after 2 s. A fresh lookup during a full queue shows `lyric lookup is busy; try again shortly`. Online title matching refuses `Hello` for `Hello Goodbye`; label
  extras such as `Official Video` and `From the Movie X` still match.
- **Files and words:** `[offset:NaN]` / overflow LRC values and non-finite now-playing values
  are ignored. A partly bad `LyricOffsets.txt` or `Songs.txt` keeps its good lines on disk.
  A late audio length re-checks an automatic lyric choice, but not a manual one. A
  wrong-length manual file clears the old words.
- **App and logs:** a backward clock step resumes the control poll. Old app command files
  from an earlier session are ignored. Logs and status numbers stay dotted under a
  comma-decimal Windows language. `INSTALL.bat` ends by mentioning `Verify.bat`.

## Publish readiness and small fixes (1.117.0)

This release is the publish-readiness pass plus small fixes. Per-recording offsets and the
quiet length hint from 1.116.0 are unchanged: `Length differs; align if line one is off.`

The release zip has 30 entries and only player files (`RELEASE-FILES.txt` lists them). The
player guides start with `README.md` Quick start. The app and F2 buttons read
`Save offset for this recording`, the aligned status reads `saved for this recording`, and
a failed offset save during a nudge or reset shows `could not save the offset`.

`UNINSTALL.bat` reports a FAIL and exits 1 if PowerShell fails. With no backup folder it
explains how to remove a manual copy by hand. `INSTALL.bat` ends with the player next
step: start the game, play a song, and open the desktop control app.

## Recording offsets and length hint (1.116.0)

Offsets are saved per audio recording, and the companion app gives one quiet hint when
the audio and lyric file lengths differ. No approved look, grouping, placement or
word timing rules changed.

- **Per-recording offsets:** `LyricOffsets.txt` lines use the cleaned artist and title plus the audio length rounded to a 5 s bucket, for example `artist|title|240`. The album version and a long-intro video of the same song keep separate offsets. Old song-only lines are still read as a fallback, so existing offsets keep working.
- **Align and undo:** `F3` / `Align first line to now` works as before, one press or click at the first sung line. `Numpad 9` / `Reset to 0.0 s` clears the live offset and the saved offset for this recording plus the old song-only fallback; other recordings of the song keep theirs. Setting a recording back to 0.0 s also removes the old fallback.
- **Length hint:** when the audio length and the timed lyric file length differ by more than 3 s, the companion app shows one quiet line under the timing status: `Length differs; align if line one is off.` It is hidden while an offset is active or saved for this recording. There is no in-game popup.
- **Docs:** see `docs/EXTRA-BEGINNING-SYNC.md` for how align works, when it is needed and how to undo it.

## Feel and robustness pass (1.115.0)

- **Nudge labels:** the companion app and F2 window buttons now read `1.0 s earlier`, `0.1 s earlier`, `0.1 s later` and `1.0 s later`; the seconds stay and the plain word says which way the words move.
- **F2 timing:** the F2 timing section shows one short `Timing:` line: `word timing`, `line timing` or `-` when no lyric line is active. It matches the app.
- **F3 and the menu:** `F3` stays the align key (the only live F3 binding). The settings menu has no align entry because the key, the F2 button and the app button are enough.
- **HUD movement:** a landed HUD word moved by a late gap word slides to its new slot instead of snapping. A gap word that has not appeared yet does not dock early.
- **Song changes:** Next, Previous, Next playlist and the next-song key clear old words while the new local file loads. A missed or failed lookup is retried when that song is played again in the same session.

## Extra-beginning sync (1.114.0)

Songs whose audio has an extra beginning (a long instrumental intro, a spoken intro, a
video intro before the music) can be lined up with one press. The mod does not guess or
detect an intro: you tell it the exact moment yourself.

**How to use:** while the first sung lyric line is starting, press `F3` once (default;
change it under `9 - Keys`, `Align first line to now`), or click `Align first line to now`
in the companion app or the F2 control window. The mod sets `offset = current playback position -
first line start`, and line one starts right then. With `Remember timing per song` on,
it saves the offset for this audio length in `LyricOffsets.txt`; with it off, it applies
live only and is not saved. On the next play the saved offset is restored automatically.

**When it is needed:** only when the played audio starts earlier than the lyric file
expects (music video skit, long intro, extra silence). It works with word timing and
line timing, with a media player position or the mod's own clock.

**No guessing:** the action refuses with a plain message when there is no song, no timed
lyric, no playback time, the song is paused, or the needed offset is over 600 s. Plain
untimed `.txt` lyrics are refused. Pressing it again at the right moment recalibrates it.

### How to undo

Press `Numpad 9`, or click `Reset to 0.0 s` in the companion app or the F2 window. That
clears both the live and saved offset for the current song. You can also remove the
song's line from `LyricOffsets.txt` while the game is closed. Full details are in
[docs/EXTRA-BEGINNING-SYNC.md](EXTRA-BEGINNING-SYNC.md).

## Word replacement and fresh-install bug pass (1.113.0)

- An old wall word more than 3 words ago is replaced by the next phrase only when its own box is a good fit for that phrase and beats the best free spot. Docked/HUD words, fading words and the word being sung now are never replaced. The old word fades out as the new word fades in at the same place and size; other words stay still.
- UTF-16 `.lrc` files load; timeout/offline lookups retry on the next play instead of caching a 24-hour miss; bad SRT/VTT times are rejected; broken Unicode song names no longer throw; bad `CurveFlatness` values fall back to the default.
- Offline checks: `4118 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## Duplicate HUD words and occlusion docking (1.112.0)

- A placed chorus phrase no longer leaves the old front page for normal placement in the same frame, so it cannot place a second copy of the same words or skip the next words. Whole-word placement reserves the words of its own page.
- A word that is clear at first is checked for occlusion again on its own 0.15 s timer, so checks are spread over frames. More than 35% hidden docks it to the HUD. Once docked it stays docked and never flickers back to the wall.
- Offline checks: `4079 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## Full words on the HUD and live highlight (1.111.0)

- A multi-word phrase that docks while it is still being written now finishes its full base text before it docks. The HUD gap shows every word, so `Never a frown with golden brown` keeps `with` on the HUD.
- A late gap word placed between two HUD words takes its lyric place; later HUD words move right to keep reading order.
- A docked HUD piece keeps its bright current-word layer in step with the song clock after it docks.
- Offline checks: `4075 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## Companion app timing label (1.110.0)

- The status area shows a bold `Timing:` label beside `Lyric line:`. `Timing: word timing` means the current line has exact per-word start times. `Timing: line timing` means the line uses line timing with the old character-share word timing. `Timing: -` means no lyric line is active or the status came from an older mod.
- The mod sends the optional `timing_mode` status key with every status update. Protocol 1 and all older keys are unchanged; an old app ignores the new key, and an old status file reads with no timing label.
- Offline checks: `4071 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## HUD flight, left column and exact word timing (1.109.0)

- **HUD flight:** a behind-camera or very close word starts its slide at the matching left or right screen edge at HUD size, and docked words skip the near-plane comfort guard and overlap guard while they fly, so the word stays visible and flies in.
- **Column:** HUD words wrap at the centre line (`CentreLeftRightX = 0.50`), so they stay in the centre-left column; a very long single word can use the full safe row width.
- **Earlier words:** docking a hidden word also docks every earlier live word of its line, in lyric order; later words stay on the wall.
- **Word timing:** enhanced LRC `<mm:ss.xx>` word tags give exact per-word times. A synced hit gets one lrcmux `/get?format=json` request to add word timing; lines without exact word times, and plain lyrics, keep the old character-share timing.
- **Odd titles:** `Artist - Song` inside a channel-name title is also searched as its own artist/title pair. Miss files now carry `[ll-lookup:4]`; older misses are asked once more.
- Offline checks: `4069 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## Installer package fix (1.108.1)

- `LiftoffLyrics-1.108.1.zip` added `READY_TO_TEST.md` at the zip root. The 1.108.1 `INSTALL.bat` and `Install.ps1` needed this file and stopped before changing files if it was missing. The 1.108.0 zip was missing it. That old file is not used or shipped now.
- No plugin behavior changed from 1.108.0. The old zip had 43 entries: the 42 files from 1.108.0 plus `READY_TO_TEST.md`, with `INSTALL_1.108.1.md` in place of `INSTALL_1.108.0.md`.
- Offline checks: `4051 checks, 0 failed.` The installer prints `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`.

## Smooth HUD dock and more lyric sources (1.108.0)

The HUD dock now slides smoothly to centre-left again, and lyric lookup searches harder across free sources.

- **HUD dock:** the live docked word keeps its current brightness and slides and scales from its wall spot to the HUD slot over 0.30 s. It does not jump to the slot, fade in from zero, or leave a second fading wall copy.
- **HUD place:** the first docked word sits at the centre-left point `(0.26, 0.5)`, not the top-left corner. Later words flow right and down, and earlier words keep their place.
- **Search harder:** after the documented LRCLIB title and artist searches, the lookup tries LRCLIB keyword `q=` searches for swapped or differently spelled artist/title records, then lrcmux.dev (Deezer, KuGou and YouTube Music) and then lyrics.ovh plain lyrics. A broken reply from one source moves to the next source; a timeout or offline error stops the search. Only cleaned title forms and artist are sent, with no account, machine name or listening history.
- **Plain lyrics:** cached plain lyrics from lyrics.ovh or LRCLIB now show line by line at the plain-text line time.
- **Saved misses:** a miss from 1.107.0 or older is asked again once. A new miss lasts 24 hours.
- **Offline checks:** `LyricFindCheck` has 26 checks and writes `testout/lyric-find.txt`; `HudLineCheck` and `LookAroundCheck` cover the centre-left point and smooth slide. The suite prints `4051 checks, 0 failed.`

## Better lyric search (1.107.0)

The online lookup now tries short fallback searches for odd song titles and missing artist names.

- **Search forms:** the full cleaned title with the artist, the title without a trailing bracket note such as `(Breaking Bad)`, the title without a trailing `- ...` part, and the same title forms with no artist. Up to six documented LRCLIB searches are tried in order; the first match wins. A timeout, offline error or broken reply stops at once. No `q=` free-text search, duration, account or machine name is sent.
- **Example:** `Badfinger - Baby Blue (Breaking Bad)` now finds `Baby Blue` by Badfinger.
- **Saved misses:** a miss from 1.106.0 or older is asked again once. A new miss lasts 24 hours.
- **Music videos:** a video with a long intro or silence at the start still needs a per-song offset. Use `Numpad 7`/`Numpad 8` or the control app, then save the offset in `LyricOffsets.txt`.
- **Offline checks:** `LyricFindCheck` has 18 checks and writes `testout/lyric-find.txt`. The suite prints `4044 checks, 0 failed.`

## Focused bug pass (1.106.0)

A focused low-risk pass over the 1.105.0 plugin code found and fixed six concrete defects. No new features.

- **Fixes:** `(Verse 2)` and `(Chorus 2)` are markers, not lyric words; an unclosed `<`, `{` or `[` no longer hides real words after it; a bad or missing local lyric file logs one warning, not two; a failed offset save shows an error instead of saying saved; a stopped player at the end of a song stays ended instead of starting the same song again; and a paused local song yields only to an external player that is playing.
- **Offline checks:** new `BugPassCheck` has 7 checks. Six fail on 1.105.0 and pass after the fixes; the replay guard passes before and after.
- **Checks:** the offline suite prints `4026 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.106.0.zip` has the same 42 entries as 1.105.0, with the updated docs and `INSTALL_1.106.0.md` in place of `INSTALL_1.105.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds.
- **Windows checks:** run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: a timed `(Verse 2)` marker must not show; `♪ <3 you` must show `3 you`; a bad lyric file must log one warning; a failed offset save must show an error; a stopped song must stay ended; and a paused local song must not be cleared by a stopped external player.

## Windows test sheet (1.105.0)

No plugin code changes in this release. `docs\TESTING.md` is updated for 1.105.0 (plugin code matches 1.104.0). It keeps the existing 13 sections and adds section 14 for non-word lines: markers such as `♪`, `[Instrumental]` and `(x2)` must not show, and a marker must not cut the previous line short. The sheet states the expected offline result `4019 checks, 0 failed.` Run it once against `LiftoffLyrics-1.105.0.zip`.

- **Docs sweep:** README, CHANGELOG, this page, `docs/TROUBLESHOOTING.md` and `INSTALL_1.105.0.md` were checked for version strings, offline check count, zip name, the six plugin files and the control app self-check count. Current labels and counts match 1.105.0.
- **Checks:** the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.

## Non-word lines (1.104.0)

Lyric lines that are not words are now skipped at load time. They never become 3D words, phrases, HUD slots or lyric pages.

- **Audit:** lines with only `♪`, `♫`, `...`, dashes, lone punctuation or `(x2)` were kept as lyric lines. In LRC, a marker line between sung lines cut the previous line's cue short. Timed empty/tag-only lines and `[Instrumental]` or `[Chorus]` alone were already dropped.
- **Rule:** `LyricLineFilter` needs at least one letter or digit. Bracketed labels and parenthesised labels or repeat counts such as `(Instrumental)`, `(x2)`, `(2x)` and `(×4)` are not words. `(oh yeah)` still shows. The LRC, SRT, VTT and plain text parsers drop non-word lines before timing, and `Finish` applies the same rule.
- **Gap:** a dropped time stays in the gap. The previous line ends at the next real line, not at the marker, and the next line keeps its start time. In plain text, a marker does not take a time slot.
- **Mixed lines:** `[Chorus] sing it now` keeps `sing it now`; `sing the chorus` stays; `♪ Hello ♪` still shows `Hello`.
- **Offline checks:** new `NonWordLinesCheck` writes `testout/non-word-lines.txt` with 24 cases PASS. It covers every marker, mixed real words, gap folding, SRT, VTT, plain text and a guard that no marker reaches words, HUD or phrases.
- **Checks:** the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.

## Windows test sheet (1.103.0)

No plugin code changes in this release. `docs\TESTING.md` is one short ordered Windows test
sheet for everything that changed since 1.101.0, from song match and multi-source priority
through placement, HUD wrap, clock drift, fault recovery, the F10 report, `--selftest` and
`Verify.bat`. Every item gives the setup, what to look for and the pass condition, names the
matching `testout\...` report, and says whether it still needs a real look in the game.
Run it once against `LiftoffLyrics-1.103.0.zip`.

## Fault isolation (1.102.0)
- Each independent subsystem runs in its own `FaultIsolation` guarded call. A throw logs one warning with the subsystem name, the same subsystem and error are suppressed for 10 s, the other parts keep running and the failed part retries on the next frame or poll. It is never turned off.
- `LyricRuntime` guards every frame step, `OnGUI`, the camera hook and `Update`. `MediaSource` guards the direct media reader, the `nowplaying.txt` watcher and the window-title fallback in their own calls. Offset reads/writes and reload are guarded, and `NudgeFile.ReloadIfChanged()` picks up a fixed file while the game runs.
- A bad/empty lyric file is skipped and retried every 2 s; a missing `lyrics` folder is handled and picked up when created; a fixed file recovers without a game restart. An empty `LyricOffsets.txt` gives 0.0 s defaults and a fixed file reloads and applies.
- Offline `FaultIsolationCheck` injects a fault into each subsystem in turn, proves neighbours continue and recovery next cycle, checks the warning name and rate limit, checks the bad lyric, missing folder, empty offset and watcher recovery, and writes `testout/fault-isolation.txt`. The suite prints `3993 checks, 0 failed.`

## Complete F10 diagnostics report (1.101.0)

- Press F10 to run the placement self-test and write `logs\report.txt`. Press Numpad Enter to copy it again from the open self-test screen, or use `Show report` / `Open report` in the control app `Debug` tab.
- The report has short plain lines for: plugin version, time, Platform, VR, Music source, Music state (playing, paused or stopped), Song, Lyric file, Lyric match (chosen file and match reason), Per-song offset (applied and saved), Line (number and index), Cue time, Live phrases, Word counts (wall, air and HUD), Last error, Recent errors and warnings, Last log lines, and the rule lines with their summary.
- The report shows only the chosen lyric file name, not its full path. It has no secrets, no full file lists and no whole lyric files. It keeps at most the last 20 log lines.
- Offline `DiagnosticsReportCheck` builds a report from sample state, checks every field, and writes `testout/diagnostics-report.txt`. The suite prints `3931 checks, 0 failed.`
- On Windows: press F10 while a song plays, then open `logs\report.txt`. Check the fields. Pause and stop the music and press F10 again to check the state changes. Nudge the offset, press Save, and press F10 to check the per-song offset line.

## Several music sources at once (1.100.0)

- Priority order: **actively playing > paused > stopped**. The source that holds the audio wins. When two sources have the same state, a real song title beats an advert or site placeholder, then the source already showing the current song wins, then the last source used. The winner stays until its state changes, so two different playing songs do not flap.
- The direct Windows media session reader, `MediaWatcher.ps1`, the session picker and `MediaPick` all use this order. `nowplaying.txt` now has `state=playing`, `state=paused` or `state=stopped`; old files with `playing=0` read as paused.
- A paused or stopped background tab, or an ad-only title, must not clear the words of the playing source.
- Offline `SourcesMultiCheck` writes `testout/sources-multi.txt`: 7 cases PASS covering the priority order, A pauses and B starts, A stops while B plays, B starts the same song A had, two different playing songs with one stable winner, background paused/ad-only titles, and state round-trip. The suite prints `3917 checks, 0 failed.`

## Lyric file formats (1.99.0)

- Enhanced LRC word tags such as `<00:12.34>` are removed and the plain words are shown. Inline formatting, inline time tags and HTML entities are also cleaned before words reach the 3D signs or the HUD.
- Several time tags on one line repeat that line at each time. The LRC `[offset:+500]` tag moves words 0.5 s later; a negative offset moves them earlier. Metadata tags `[ti:]`, `[ar:]`, `[al:]`, `[length:]` are read; unknown tags such as `[by:]`, `[re:]` and `[ve:]` are ignored.
- Timed lines with no text are dropped. Text lines with no time are ignored in LRC, SRT and VTT.
- SRT and VTT formatting tags such as `<i>`, `<b>`, `<font ...>` and `{\an8}` are removed. VTT header, settings, NOTE and STYLE blocks do not become words. Plain `.txt` formatting tags are also cleaned.
- Offline `LyricFormatCheck` writes `testout/lyric-format.txt`: 12 cases PASS, including a raw-code guard over 11 parsed tracks checking words, phrases and HUD quads. The suite prints `3909 checks, 0 failed.`

## Placement focus check (1.98.0)

- Every local phrase spot stays within 15 m and 60 degrees of the view direction, uses the nearest valid spot to the view centre on a fresh scan, keeps the phrase centre within 1.5 m of eye level, puts three words on one surface in left-to-right order at one size, and never overlaps a live or fading phrase. An air panel is used only when no wall spot is valid.
- The 10-minute simulated flight (600 s, 90 fps, 30 phrases) writes the table to `testout/placement-report.txt`: words, surface type (wall or air panel), distance at cue, angle from view centre, height from eye level, overlap and any violation. Result: 30 phrases (15 wall, 15 air panel), 0 overlap, 0 violations, PASS.
- Fix: fresh wall spots outside the 1.5 m eye band are rejected in `WordPlacement.Evaluate` (`outside eye band`); air fallback skips slots outside the same band in `FallbackPlacement.NearPlayer`. Floor look-down spots and far rescue keep their own rules.
- Offline `PlacementFocusCheck` checks the report and fixed rules: wall spots 2.0 m above or 1.8 m below the eye are rejected, an in-band wall spot stays valid, and an air panel stays inside the band when looking up or down 12 degrees. The suite prints `3896 checks, 0 failed.`

## Song match

- The mod matches the playing song to a lyric file in this order: exact artist and title, exact title, then the title contained in the track title. Case, spacing, punctuation, apostrophes, dashes and accents are ignored. Bracketed suffixes such as `(Official Video) [HD]` are removed.
- An artist-only file is never a match. A longer different title is never matched wrongly: `Hello` does not match `Hello Goodbye`, and `Hello Goodbye` does not match `Hello`.
- If two files match equally well, the mod prefers `.lrc`, then `.srt`, then `.vtt`, then `.txt`, then the first file name in fixed case-insensitive order. The log says which file was chosen and why, including the tie count and runner-up. The F10 diagnostics report keeps the log lines.
- The offline `SongMatchCheck` covers exact, extra suffix, case and punctuation, apostrophes, dashes, substring danger, equal ties, non-ASCII titles and the match log. Report in `testout/song-match.txt`.

## End of song and stopping music

- The last line holds for its whole cue span, then fades out normally. No HUD word, ghost, spot, pending line or queue entry stays behind.
- If the track ends before the last line finishes, the song clock finishes the hold and fades out. Pause during the last line still freezes the words.
- A closed player or empty title holds briefly (1.5 s), then fades and clears. A short advert or title blip still keeps the current song.
- A paused restart from 0:00, a seamless loop and a repeat after the song ended all start clean at 0:00 with no old words or queue.
- The offline `SongEndCheck` covers last line hold and fade, stop during last line, lyrics shorter than track (instrumental outro), and immediate repeat of the same song. All active counts return to zero. Report in `testout/song-end.txt`.

## Steady frame cost

- Per-frame hot paths reuse their buffers, lists and cached layout results. Phrase text is built only when the words change, and history lists are capped.
- The offline `HourSoakCheck` runs 30 songs (990 phrases, 59.8 min, 322950 frames at 90 fps) and writes `testout/hour-soak.txt`: managed allocation delta after warmup, allocation split, final list sizes, worst frame time and counts back to zero. Report result: PASS; allocation delta 58.17 MiB; all active counts 0.

## HUD line wrap and look-around dock

- The first docked word sits at the centre-left HUD point `(0.26, 0.5)`. Later docked words and gap-fill words flow left to right and row by row inside a safe view margin. A word that does not fit starts the next row at the same left edge. Rows go down with a gap and do not overlap.
- Only a single word wider than one row shrinks; it takes its own row. Normal words keep the same HUD cap size.
- A docked word keeps its current brightness and slides and scales smoothly from its wall spot to the HUD slot over 0.30 s. There is no separate fading wall copy and no pop-in from zero.
- A docked word stays latched in the same HUD slot and pose until the phrase is done. Looking back at the wall does not move it back or make it flicker. It stays upright, faces the camera and sits at the same 2.0 m distance.
- The offline `HudLineCheck` covers the centre-left point, typical lines, 40 words, a 28-letter word, a narrow view and stable placement. Report in `testout/hud-line.txt`.
- The offline `LookAroundCheck` covers a simulated player turning away and back: a smooth slide with no ghost or pop-in, one latched dock, fixed HUD slot and pose, no early retire, no duplicate words and counts back to zero. Report in `testout/look-around.txt`.

## Lyric clock under pause, seek and restart

- Pause freezes the current line and its fades. Resume continues from the same player position and line.
- A real seek back inside a line cuts at once when it is more than 0.75 s behind the clock. Coarse reports that step back less than that only glide, so the words do not jump.
- A paused seek over 0.25 s moves the words at once, even inside the same line.
- A seek back before the first line clears the line and queue until the first cue.
- A seek forward past lines clears old words and picks the due line at once. Skipped lines more than 1.5 s late are dropped, not replayed.
- Restart from 0:00 clears every placed phrase and queues the first line once, with no duplicate.
- A track change clears old words and loads the new song's own saved offset and `[offset:]` header once.
- The saved per-song offset and the LRC `[offset:]` header stay applied once after pause, resume, seek, restart and track change. `StartNow` does not change the saved offset.

## Bad or missing files

- A missing, empty, corrupt, wrong-encoding or read-only file never crashes the
  mod or the control app. The mod uses a good default, says it is a default in
  one plain line in the error area or log, and keeps working.
- A corrupt or empty file is copied to `<name>.bad-<time>` before a fresh file
  is written. A read-only file is left in place and the mod says why.
- Files covered: `BepInEx\config\com.freebuff.liftofflyrics.cfg`, `LyricOffsets.txt`,
  `Songs.txt`, `control\status.txt`, `control\commands\*.cmd`, `lyrics`,
  `Music`, and the logs and reports.
- The control app shows a clear status for a missing, empty, corrupt, read-only
  or old `status.txt`. An old or invalid `.cmd` file is ignored, backed up,
  logged once and removed after 10 s.

## Emphasis effects and files (1.156.39)

- Named effects: `accent`, `strong`, `glow`, `dim`, `colour` (hue 0 to 359), `pulse`, `flicker`, `bright_tube`, `outline` and `size_swell`. The old `accent` and `strong` look stays the same. Words never move after placement.
- Every song can have a file beside the lyrics: `Artist - Song.emph.json` lists every marked word with its line, word index, time, effect, reason and hue. `Artist - Song.emph.txt` is the same list as one readable line per word.
- The mod loads the `.emph.json` at song start. If the file is missing, is wrong, or has a bad entry, it skips bad entries and uses the rule-based emphasis; the song never fails.
- `AI emphasis (uses Groq)` starts off. Turn it on, then press `Make AI marks`: the companion app reads the numbered words, calls Groq `openai/gpt-oss-20b` with a strict JSON schema, validates each mark and writes both files. It makes one call per new song and reuses the saved file after that. The plugin never calls the network.
- Key: the companion app reads only `%APPDATA%\LiftoffLyrics\groq.key` with only the key inside. A missing key gives one plain message. The key is never written to the repo, `Settings.cfg`, logs, status files, cache files, error text or exported `.emph` files. `*.key` and `groq.key` are in `.gitignore`.
- `Add AI emphasis automatically (default off)` (1.161.16): with both this and `AI emphasis (uses Groq)` on, the companion app assumes AI emphasis is wanted for each song and makes the marks by itself, with no button press. It works once per song state: a song with its saved `.emph.json` is skipped, and the same song twice in a row with no change does no work. With the option on, closing the window hides the app to the tray (`Open` or `Exit` in the tray menu) and adds one Windows start entry (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `LiftoffLyricsControl`); turning it off removes the entry. A missing key, network error or rejected answer leaves the song on rule-based emphasis with one plain log line and never blocks the game. The key stays at `%APPDATA%\LiftoffLyrics\groq.key` and is never logged.
- Auto refresh (1.161.16): the plugin watches the current song's lyric file, its `.emph.json` and the local audio file on one background thread. When one changes (two equal reads), it loads the new words and emphasis, or the replaced audio file, for the same song without opening the app. The current spot, look, offset, remembered spots and all saved data stay. No file work runs on the game frame; the slow song poll only passes the current song and takes a finished result. The log gets one plain line for each change.

## Keys in the game

These are the default keys. You can change them in
`BepInEx\config\com.freebuff.liftofflyrics.cfg` in section `9 - Keys`.

| Key | What it does |
| --- | --- |
| `F1` | Tap sync. The first press turns it on. Press it on the beat of a line to move the words. Ctrl with F1 forgets the tap shift for this song. |
| `F2` | Open or close the in-game control window. Esc also closes it. |
| `F3` | Align the first sung line to now. With `Remember timing per song` on, it saves the offset for this audio length; with it off, it applies live only and is not saved. Press once when the first line starts after an extra intro. Numpad 9 undoes it. |
| `F6` | Step through the word styles: Neon, Channel, LED, Block, Metal and Off. Shift with F6 moves to the next line colour. |
| `F7` | Write the first run report. Numpad Enter does the same when the self-test screen is closed. |
| `F8` | Open the song picker. |
| `F9` | The placement debug overlay. Shows where the next words are planned before they land, then the landed spot of the nearest word. It starts off. |
| `F10` | The placement self-test screen. Opens and writes `logs\report.txt`, shows the current view, and measures again as you turn or move. Press F10 or Esc to close it and clear it. Press Numpad Enter or Enter to save `logs\selftest-<time>.txt` and update `logs\report.txt`. |
| `~` | Show or hide the status card in the bottom-right corner for a few seconds. It shows the mod version and only the new switches that are on: `Spot memory`, `Next line preview`, `Song look memory`, `Nudge` and `Keep middle clear`. The title is `Liftoff Lyrics 1.161.55`, the header is `Switches that are on:`, and when none are on it says `No new switches are on.` Press the `~` (backquote) key again to hide it. Nothing is drawn unless pressed; the existing F6 word-style toggle is unchanged. |
| `Numpad 0` | Open or close the settings menu. |
| `Numpad 1` | Turn words on the level on or off. |
| `Numpad 2` | Toggle on-screen lyrics. Shows or hides the current lyric line on screen, inside the safe area and clear of the HUD. |
| `Numpad 3` | Turn gate words on or off, with no collider in the way. |
| `Numpad 4` | Step through the word styles: Neon, Channel, LED, Block, Metal and Off. Shift with Numpad 4 moves to the next line colour. |
| `Numpad 5` | Show or hide the corner panel with the current state and errors. |
| `Numpad 6` | Go to the next lyric set or file. Hold it for 0.7 s, or press it twice within 0.8 s, to look up fresh lyrics online for this song. |
| `Numpad 7` | Move the words 100 ms earlier. |
| `Numpad 8` | Move the words 100 ms later. |
| `Numpad 9` | Forget the timing for this recording: clears the live and saved offset and the old song-only fallback. Other recordings of the song keep theirs. |
| `Numpad +` | This song starts now: move the whole song so line one starts now. |
| `Numpad -` | Play or pause the local song. With no song file, start the words at 0:00. |
| `Numpad /` | Go to the next size: Small, Medium, Large. |
| `Numpad *` | Change the flat test view: walls, gates, off. For the monitor only; it switches off in VR. |
| `Numpad .` | Run the 12 second demo proof and write `liftofflyrics-proof.txt`. It ends with one plain PASS or FAIL line on screen and in the file, and changes no saved setting. |
| `Numpad =` | All words off and on (cost meter). Turn all words off, then on again, while the cost meter keeps counting. |
| `Numpad Enter` | Write the report files now. On the self-test screen, save the self-test file and update `logs\report.txt`. |
| `[` / `]` | Nudge line left / right | With `Nudge the current line` on: slide the showing line 0.10 m along its surface, max 0.50 m each way. |
| `;` / `'` | Nudge line turn left / right | With `Nudge the current line` on: turn the showing line 5 degrees, max 15 degrees each way. |
| Ctrl+Backspace | Reset nudge on this song | With `Nudge the current line` on: clear every saved spot for this song. |
| `Enter` | In a list or screen, choose the selected item. On the self-test screen, save the self-test file. |
| `Esc` | Close the open screen, menu or window. |
| `Backspace` | Delete one letter in the song picker or Song Finder. With `Nudge the current line` on and no text field open: reset the current line to fresh placement. |
| `Tab` | In the song picker, sort by title, artist or length. |
| `Up` | Move up the list in the song picker, or the result list in Song Finder. |
| `Down` | Move down the list in the song picker, or the result list in Song Finder. |
| `Page Up` | Move up one page in the song picker. |
| `Page Down` | Move down one page in the song picker. |
| `Shift` | With Numpad 4 or F6, move to the next line colour. |
| `Ctrl` | With F1, forget the tap shift for this song. |

Screen notes:

- Settings menu: Numpad 7 and Numpad 8 move. Numpad + changes the value.
  Numpad 9, Numpad 0 or Esc closes and saves.
- Song picker: type to search. Up, Down, Numpad 7 or Numpad 8 scroll.
  Page Up and Page Down move a page. Enter plays. Tab sorts.
  Backspace deletes a letter. Esc closes.
- Song Finder: Numpad 7 and Numpad 8 move. Enter searches or downloads.
  Backspace or Esc goes back. Numpad 0 closes the menu.
- Self-test screen: Numpad Enter or Enter saves. Esc closes.

## Control app

Double-click `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe` to open
the desktop control app. It works with the game closed. The status area shows
the game state, version, song, source, playback time, watcher, listening state,
lyric line, the first-run state (what is loaded, the song and lyric file counts and
the one next step) and last message.

`Song` tab:

- `Previous`, `Next`: go to the previous or next song.
- `Play / Pause`: play or pause the song.
- `Next playlist`: go to the next playlist.
- `Start listening`, `Stop listening`: start or stop listening to the media session.
- `1.0 s earlier`, `0.1 s earlier`, `0.1 s later`, `1.0 s later`: move the words earlier or later for this song.
  The offset is negative for earlier and positive for later.
- `Align first line to now`: while the first sung line is starting, press once to align. With `Remember timing per song` on, it saves the offset for this audio length; with it off, it applies live only and is not saved. Use this for a song with an extra intro. The status line shows `Aligned first line to now; saved for this recording.` when the game sends it.
- `Save offset for this recording`: save the offset for this audio length.
- `Reset to 0.0 s`: reset the offset to zero for this recording (undo align too). Clears the saved offset for this recording and the old song-only fallback; other recordings of the song keep theirs.
- `Tap the beat (F1)`: the same as the F1 tap sync key. The first press turns tap sync on; press once on the beat of a line.
- `Song list (F8)`: open the in-game song list, the same as the F8 song list key. The F2 window closes first if it is open.
- `Next line colour`: use the next line colour.

`Look` tab:

- `Word style` list: Neon, Channel, LED, Block, Metal or Off.
- `Word style` list: Neon, Channel, LED, Block or Metal.
- `Sign style (default Neon):` list: Neon, Rooftop, Industrial, Marquee, Bracket or Painted. Neon is the current look and stays the default; a bad or missing value falls back to Neon. Rooftop is a steel scaffold sign, Industrial is channel letters with a lit tube, Marquee is a vintage bulb sign, Bracket is a glass tube on a wall arm, Painted is one thick extruded metal letter with weathered blue paint, a raised painted rim and an inset white plastic face. Placement, timing, emphasis, most recent colour and wrap stay the same with every style, and F6 keeps the old look.
- `Look quality` list: Low, Normal or High.
- `Backing plate`, `Shadow and spill`: turn the glass backing plate or wall shadow on or off.
- `Emphasis colour, gold (default on)`: turn the gold and warm-white emphasis look and swell on or off. Off gives the old look. The F2 window calls this `Accent colour, gold` and has the same on/off switch.
- `Most recent word colour (default off)`: colour only the newest word warm white until the next one lands. An emphasised word always keeps the emphasis colour, so the most-recent colour never overrides it.
- `Both colours on`: one switch that turns `Emphasis colour, gold` and `Most recent word colour` both on or both off in one click. It shows on only when both colour switches are on.
- Emphasised words get an extra look on top of the emphasis colour, glow and swell: the word sits in the middle at full size and full colour, slightly larger (a small centred bulge, up to 1.06 of its normal size). Above it, four ghost copies of the same word repeat upward; below it, four ghost copies repeat downward. The nearest copy on each side is nearly the main size (96%), and each copy further from the main word is smaller and fainter (down to 44% size and 8% opacity), so the runs grow toward the main word and vanish into the distance. The upper run stays upright and flat. The lower run is mirrored top to bottom and slanted 30 degrees away from the viewer, so it reads as a flipped echo hanging under the word. The ghost copies are attached to the word sign, so the whole set moves, turns and fades with it as one object. They share the word mesh, are built once only for an emphasised word and add no per-frame work. The effect resets cleanly on line change, song end and pause. Normal words keep the old look.
- `AI emphasis (uses Groq) (default off)`: turn on the app action that asks Groq for named emphasis marks. The plugin never calls the network.
- `Add AI emphasis automatically (default off)`: with `AI emphasis (uses Groq)` also on, the app adds the AI marks for each new song by itself on a background thread and sends one plain log line to the mod. It stays in the tray while on, starts with Windows in the background, and needs no button press. Off keeps the manual `Make AI marks` button as the only AI action.
- `Remember lyric spots (default off)`: remember the spot each lyric line used in `LineSpots.txt` next to `Songs.txt`, keyed by song and map, and reuse it next time on the same map after the normal safety checks. Off reads and writes nothing in the cache.
- `Faint next line preview (default off)`: in the last 1.5 s before the next line starts, show the first 3 words very faintly (alpha 0.16, no glow, effects or shadow) at its safe planned spot. It hides at line start, when no safe spot exists, and when it would touch a live word. Off draws nothing.
- `Remember song look (default off)`: remember the preset (distance and size), the sign scale (word height) and the max search distance he set by hand for each song in `SongLooks.txt` next to `Songs.txt` and `LineSpots.txt`, and restore them when the mod would otherwise use defaults. Active AI emphasis or an active preset wins. Off reads and writes nothing.
- `Nudge the current line (default off)`: let `[` / `]` slide the showing line 0.10 m left/right along its surface (max 0.50 m each way) and `;` / `'` turn it 5 degrees (max 15 degrees each way), with words upright and on the wall. Each move passes the normal placement check and saves the spot in `LineSpots.txt`; off makes the keys do nothing.
- `Groq API key (AI emphasis)`: paste your Groq API key in the masked field and press `Save key`. The key is saved only on this PC in `%APPDATA%\LiftoffLyrics\groq.key`, outside the game and the repo, and is never logged. Leave the field empty and press `Save key` to remove the saved key. Git ignores `*.key` and `groq.key`.
- `Make AI marks`: read the numbered words of the current song, ask Groq for marks, validate them and write the `.emph.json` and `.emph.txt` next to the lyrics.
- `Keep the middle of the view clear (default off)`: with a fresh line spot that would cover the middle of the view, move it to the nearest safe spot clearly to one side or above, within the normal distance and size limits. If no clear spot exists, the normal spot is kept. Saved spots, hand-nudged spots and AI emphasis are never changed. Off keeps 1.161.11 placement and look byte for byte the same.
- `Quiet while paused or in a menu (default off)`: while the game is paused or a game menu is open, stop drawing the lyrics and stop all lyric work: no lines, no ghost preview, no status card, and no per-frame work or frame cost. On resume the current line returns at its spot with no skipped-time replay and no jump to a later line. Off keeps exact 1.161.14 behaviour, including lines staying up while paused.
- `Hold finished lines a little longer (default off)`: hold each finished line fully on screen for a fixed 1.5 seconds more after its last word is due, then fade normally over 1.2 seconds. The next line still wins: if the next line starts during the hold, the new line takes over and the old line goes, with no overlap past the next line start. Word show times and the song clock do not drift; only the finished line leaves later. It must reset cleanly on pause, song change and map change: pause freezes the line with the song clock, and song, seek and map changes clear all placed words. Off keeps exact 1.161.15 timing.
- `Real bloom (HDR emissive) (default on)`: when the game has a real bloom pass confirmed on an HDR game camera (`PostProcessLayer` with an active `Bloom` profile, or an enabled `AmplifyBloom`), the neon signs write HDR emissive values above white (gain 2.20 in a bright room, 1.70 at night, bright word layer 1.15 more, ceiling 6.0; ghost copies gain 1.45, ceiling 4.0) with a dark albedo, so the glow comes from the game's own bloom. The painted halo, extra glow copies and texture halo are not drawn with it, so the halo is never drawn twice. Emphasis glow and the ghost copies keep working with it. If no real bloom is confirmed, the old painted halo stays and the look is unchanged. Off keeps the exact old look and runs no probe. When on, the check runs once per map and is cached; nothing runs per frame.
- `Use game neon material (default off)`: on, the lyric signs use a usable neon sign material found in the running game (a material or shader with `neon` in its name and a loaded shader with an emission colour slot), cloned for the mod with HDR emission. The F7 report has two lines: `Real bloom` says whether a real bloom pass was confirmed, and `Game neon material` names the materials and shaders found, their emission colour and intensity, and the names found by reflection in the loaded assemblies. If no usable game neon material exists, our own material stays and the report says why. Off keeps our own material and runs no probe. The asset-file name scan is dropped because it read up to 24 game files of 24 MB each (about 3.3 s CPU and 262 MB of allocations in the worst case).
- `Steep wall words in tight areas (default off)`: when on, three short probes at placement choice (left wall, right wall and ceiling, never a map scan) tell a tight area from an open room: close walls on both sides (hallway, gap at most 4.2 m), a narrow gap (at most 2.4 m) or a low ceiling (at most 1.6 m above the eye). In a tight area, walls at a steep angle to the view direction (about 56.6 degrees or more) may hold words within 4 m of the player, up to 80 degrees off the view centre, as long as they stay upright, flat on the wall, face the eye at least 0.25 (not squashed or foreshortened past readability) and keep the normal readable letter size. Off, or in an open room, placement and rays are exactly as before. The probes and the few extra steep wall rays run only when a placement scan is chosen, never per frame.
- Data backup group: `Export data` opens a file picker and writes one file holding the exact contents of `LineSpots.txt`, `SongLooks.txt`, `Songs.txt`, `LyricOffsets.txt`, the `Music` folder, the `lyrics` folder, the `prediction` folder and the plugin config (`BepInEx\config\com.freebuff.liftofflyrics.cfg`), plus a short header with the format, version and date. `Import data` opens a file picker, checks the whole file, copies old files first (`<file>.before-import-<date>` next to each file), then writes the data back. Files or folders missing from the export and extra files in the plugin folder do not break import. A bad, partial, corrupt or newer-format file is refused with one plain message and never changes existing data. If a local file is newer than the export, import asks first with No as the safe default and does not overwrite it without a Yes. While a song is playing, it asks plainly to stop the song or import now for the next song. With no user files at all the plugin starts clean on defaults. Both buttons work with the game closed and never send a mod command.
- Remembered song data group: a simple list of every song the mod remembers in `LineSpots.txt` and `SongLooks.txt`, with `Song`, `Line spots` and `Saved look` (`Yes` or `No`). Each row has its own `Clear` button, and there is one `Clear all stored song data` button. Both ask first with a plain Yes/No question (No is the safe default). Clear keeps copies of the old files first in the same way Import does (`LineSpots.txt.before-import-<date>` and `SongLooks.txt.before-import-<date>`), and never touches music, lyrics or `Songs.txt`. If the files are missing or damaged, the list says so in one plain line and clears nothing. The game keeps running while the app is open, and the clear takes effect on the next song.
- `Tube thickness`, `Glow strength`: change the LED look numbers.
- `Small`, `Medium`, `Large`: set the word size preset.

`Words & HUD` tab:

- Number boxes: `Word height`, `Max visible words`, `Max search distance` and `Fade out`.
- `HUD docking`: move words to the screen edge when they leave the view.
- `Occlusion docking over 35% hidden`: move words to the screen edge when more than 35% is hidden.
- `Surface words face the player`: legacy no-effect setting kept for old configs. Wall words already turn to face you.
- `Tricks mode`: fixed words with collision, no HUD and a 10 s hold.
- `Midair gate words`: the same as Numpad 3. Turning it off hides the gates at once and never restarts the word.
- `On-screen lyrics`: the same as Numpad 2. Shows or hides the current lyric line clear of the HUD.
- Bad number box input is refused with a short footer message: letters, weird characters, empty, negative, too big or too precise values are not sent.

`Cues` tab:

- `Remember timing per song (default on)`: save per-song offsets and taps to `LyricOffsets.txt` and `Songs.txt`. Off applies them live only.
- `Words per cue` (1 to 6) and `Max characters per cue` (6 to 40): the cue size used by the words.
- `Change word stay time`: steps through the Word stay time pair (shortest and longest seconds), the same as the keyboard settings menu.
- `Nudge the current line (turn the Look tab switch on too)` group: `Left`, `Right`, `Turn left`, `Turn right`, `Reset line` and `Reset song`. They work only while `Nudge the current line (default off)` is on in the Look tab; `Reset line` returns the current line to fresh placement and `Reset song` clears all saved spots for the song.

Small or high-DPI F2 window: the control window uses short labels, stacked buttons, wrapped text and a short `Close` button. Tab names stay readable, the footer says how to close, and the card scrolls to the end.

`Debug` tab:

- `TOOL KEYS` lists each tool key once with the same name as the config key: `Write the first run report`, `Run the 12 second demo proof`, `All words off and on (cost meter)`, `The placement debug overlay` and `The placement self-test screen`.
- `Diagnostic panel`, `Placement overlay`, `Ghost line`: turn these debug views on or off.
- `Diagnostic log`: add detail to `logs\LiftoffLyrics.log` for 120 seconds, then turn itself off. Normal play logs one start line and errors only. The file is capped at 256 KB and rolls to one old copy.
- `Placement self-test`: run the F10 self-test from the app. F10 in the game also writes `logs\report.txt`.
- `Reset all settings to defaults`: put every setting back to its shipped value.
- `Show report`: show `logs\report.txt` in the app. When it is missing, the app says `Run F10 in the game to write it.`
- `Open report`: open `logs\report.txt` in the default text app.
