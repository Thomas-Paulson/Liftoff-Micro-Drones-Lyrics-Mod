# Liftoff Lyrics 1.153.0

Lyrics as 3D signs, fixed in the world around the player, in time with the song.
BepInEx 5.4 mod for Liftoff: Micro Drones (Unity 2022.3, SteamVR / Quest 3).

## Quick start
1. Install **BepInEx 5.4** in your Liftoff Micro Drones game folder.
2. Unzip the **whole** `LiftoffLyrics-1.153.0.zip` into one folder. Double-click **`INSTALL.bat`**. It finds the game folder, backs up old files and copies the mod. If it cannot find the game, drag the game folder onto `INSTALL.bat`.
3. Start Liftoff Micro Drones and play a song. The mod follows YouTube (Chrome), YouTube Music, Spotify and other players that report to Windows. To use your own audio, put song files in `BepInEx\plugins\LiftoffLyrics\Music` and matching lyric files in `BepInEx\plugins\LiftoffLyrics\lyrics` (`.lrc`, `.srt`, `.vtt` or `.txt`), then pick a song with `F8`.
4. Keys: `F3` aligns the first sung line to now for a long intro; `Numpad 7` / `Numpad 8` move the words 0.1 s earlier / later; `Numpad 9` resets the timing; `F2` opens the in-game control window; `Numpad 0` opens the settings menu.
5. To open the desktop control app, double-click `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`. It works with the game closed.

**Uninstall:** double-click `UNINSTALL.bat` in the unzipped folder. It puts the old files back and removes the mod. If you copied the `BepInEx` folder by hand instead of using `INSTALL.bat`, delete `<game folder>\BepInEx\plugins\LiftoffLyrics` yourself.

See [docs/CONTROLS.md](docs/CONTROLS.md) for every key, the control app buttons and all install steps. See [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) for fixes to common problems.

## Install
1. Install BepInEx 5.4 in the game folder.
2. Unzip `LiftoffLyrics-1.153.0.zip` into a folder, then run `INSTALL.bat` with the game folder, or copy the `BepInEx` folder from the zip into your game folder. The plugin files go in `<game folder>\BepInEx\plugins\LiftoffLyrics\`. Keep your existing `Music` and `lyrics` folders; `INSTALL.bat` keeps your songs, lyric files, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and config, and never overwrites them.
3. The zip includes one sample lyric, `example.lrc`. `INSTALL.bat` adds it only when you have no song files and no lyric files yet. A manual copy of the `BepInEx` folder also includes it.
4. Check that all six plugin files are next to each other in `<game folder>\BepInEx\plugins\LiftoffLyrics\`: `LiftoffLyrics.dll`, `LiftoffLyricsControl.exe`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`, `MediaWatcher.ps1` and `SourceCheck.exe`.
5. Start the game. The words show with no key press.

## Round 29 bug hunt 16 fixes (1.141.0)
- **Restored tap and look writes:** `SongStore` keeps tap and look write failures apart, so a failed colour save for the same song no longer makes its restored tap show as `Tap sync is live only. Not saved.`
- **Zero-offset status:** after a failed offset clear or save, the zero-shift status says `Live offset is 0.0 s, but LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.` instead of `no offset saved`.
- **Player docs:** `SETTINGS.md` and `docs/EXTRA-BEGINNING-SYNC.md` state the `Remember timing per song` on/off rule for `F3`, and the error text says `aligned, but could not save the offset`.
- **Check scripts:** `scripts/check.ps1` and `scripts/proof.sh` take the version from the plugin csproj and no longer expect 1.50.0.
- **Checks and release:** `Round29Check` adds 4 offline checks; full suite prints `4356 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.141.0.md` in place of `INSTALL_1.140.0.md`.
- **Windows check:** see the Windows test sheet, section 50 (in the source tree only).

## Round 28 bug hunt 15 fixes (1.140.0)
- **StartNow status:** `This song starts now` clears the aligned flag, and a zero live offset says `Live offset is 0.0 s, but the saved offset ... is still in LyricOffsets.txt and will apply on the next play.` when a saved offset exists.
- **Restored tap per song:** `SongStore` tracks unsaved keys per song with `IsTapSaved`, so a failed look write for another song or a failed bad-line rewrite in `Load` no longer makes a restored tap show as `Tap sync is live only. Not saved.`
- **Config help:** the `Tap the beat` and `Align first line to now` help text now states the `Remember timing per song` on/off rule and says `for this audio length`; `PublishCheck` guards both phrases.
- **Checks and release:** `Round28Check` adds 3 offline checks; full suite prints `4352 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.140.0.md` in place of `INSTALL_1.139.0.md`.
- **Windows check:** see the Windows test sheet, section 49 (in the source tree only).

## Round 27 bug hunt 14 fixes (1.139.0)
- **Failed offset clear:** a failed `LyricOffsets.txt` clear stays marked unsaved, reports not saved, and retries the write on the next Clear or Save.
- **Failed tap clear:** `Songs.txt` remembers pending tap clears, so `Ctrl+F1`, nudge, reset, StartNow and Align retry the write until it succeeds instead of reporting forgotten.
- **Stale tap warning:** while a tap clear is pending, the app status and report warn that the saved offset may be overridden by the old tap shift in `Songs.txt` instead of saying saved.
- **Numpad - error:** with no local song, `Numpad -` shows the 0:00 hint and log only when `StartNow` did not fail on the `Songs.txt` tap clear.
- **Restored tap status:** `Songs.txt` loads with `LastSaveOk` true, so a saved tap shift shows as saved before any write.
- **Align timing docs:** troubleshooting section 4, Quick start and `docs/CONTROLS.md` now say the `F3` align saves for this audio length only when `Remember timing per song` is on, and applies live only when it is off.
- **No-song colour:** a colour change with no song logs `live only; not saved` and no longer says `for every song`.
- **Checks and release:** `Round27Check` adds 7 offline checks; full suite prints `4349 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.139.0.md` in place of `INSTALL_1.138.0.md`.
- **Windows check:** see the Windows test sheet, section 48 (in the source tree only).

## Round 26 bug hunt 13 fixes (1.138.0)
- **StartNow with a negative offset:** in the no-media branch, `This song starts now` now clears the live offset and starts at 0:00, so line one is not skipped.
- **Remember timing off status:** with `Remember timing per song` off, an `F3` align says it was not saved, and the app says `Timing memory is off; aligned for this session only.` Save refuses with a timing-memory message.
- **Failed offset write:** a failed `LyricOffsets.txt` write stays in memory for the session, but the app and report no longer say `Saved for this recording.` They say not saved or `Not saved (could not save the offset).`
- **Look save status:** a colour change says `saved for this song` only when `Songs.txt` was written. Otherwise it says timing memory is off or live only and not saved.
- **Tap clear failure:** a failed tap clear in `Songs.txt` now shows `could not update Songs.txt; the old tap shift may come back` instead of saying forgotten or saved.
- **Troubleshooting:** the offset limit message is `offset must be between -600.0 and 600.0 s`; `Numpad 9` clears the old value and `F3` or a nudge sets it again; the `F3` align saves for this audio length when `Remember timing per song` is on and applies live only when it is off.
- **Checks and release:** `Round26Check` adds 6 offline checks; full suite prints `4342 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.138.0.md` in place of `INSTALL_1.137.0.md`.
- **Windows check:** see the Windows test sheet, section 47 (in the source tree only).

## Round 25 bug hunt 12 fixes (1.137.0)
- **StartNow:** `This song starts now` starts line one now with a saved offset or tap shift in place. Tap sync is dropped first, and the offset shifts by the position minus the saved offset.
- **Nudge during tap sync:** a nudge while tap sync is active keeps the tap shift, moves the words one step from where they are, and saves the new value.
- **Remember timing off:** with `Remember timing per song` off, Align and `Save offset for this recording` no longer write `LyricOffsets.txt`. Align still applies live and says it was not saved; Save refuses.
- **Tap sync status:** the hint, log and app say saved only when `Songs.txt` was written. Otherwise they say the tap shift is live only.
- **Package batch:** `scripts/package.bat` now returns the `package.ps1` exit code, so a failed package exits with 1.
- **Troubleshooting:** the extra-intro step says `Numpad 9` undoes the `F3` align if needed, not to press it right after `F3`.
- **Checks and release:** `Round25Check` adds 6 offline checks; full suite prints `4336 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.137.0.md` in place of `INSTALL_1.136.0.md`.
- **Windows check:** see the Windows test sheet, section 46 (in the source tree only).

## Round 24 bug hunt 11 fixes (1.136.0)
- **Package script:** `scripts/package.ps1` now copies `LiftoffLyricsControl.exe` and ships exactly the 29 files in `RELEASE-FILES.txt`. A zip built with it installs and matches the release check. No dev or test files ship.
- **Nudge saving:** after `StartNow` or `Numpad -` below 600 s, a nudge changes and saves the live offset again, as normal nudging does.
- **Save above 600 s:** pressing `Save offset for this recording` after `StartNow` above 600 s is refused with `offset must be between -600.0 and 600.0 s`. What is saved and what the app reports now agree.
- **Docs versions:** `docs/TROUBLESHOOTING.md` now names the current plugin version. All release docs said 1.136.0, and a release check guarded the current version.
- **Checks and release:** `Round24Check` adds 5 offline checks and the release docs check adds 1; full suite prints `4330 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.136.0.md` in place of `INSTALL_1.135.0.md`.
- **Windows check:** see the Windows test sheet, section 45 (in the source tree only).

## Round 23 bug hunt 10 fixes (1.135.0)
- **Dangling separators:** a bullet, middle dot or dash left at either end after noise removal is cleaned, so `Get Lucky • Official Video` becomes `Get Lucky`. A separator inside a real name such as `AC•DC` or `Beyoncé • Live` stays.
- **Edge profiles:** a capitalized headline such as `Today's News` is rejected. Real profiles such as `John A. Smith`, `Mr. Thomas`, `Thomas's Work Laptop` and `[Work]` are accepted, and earlier rejected cases still fail.
- **Song-first dots:** song-first Spotify titles split when the artist starts with `Official`, `Live`, `Lyrics` or `Audio`, while labels such as `Live at Wembley` or `Official Video` stay with the song.
- **StartNow and 600 s:** `This song starts now` past 600 s then one nudge moves by the step without clamping to 600 s, jumping the words or saving. A normal offset still clamps and saves at 600 s.
- **Checks and release:** `Round23Check` adds 4 offline checks; full suite prints `4324 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.135.0.md` in place of `INSTALL_1.134.0.md`.
- **Windows check:** see the Windows test sheet, section 44 (in the source tree only).

## Round 22 bug hunt 9 fixes (1.134.0)
- **Numbered names and counters:** real names such as `(99) Problems`, `(100) Years` and `(24) Hours` keep their prefix after a play or pause mark and in Edge multi-tab windows. A clear counter before a mark, with no space after it, or ending in `+` is removed. `(99+)` and unspaced `(100)` counters are removed, and lyric lookup tries both forms for a plain `(100) Song`.
- **Middle dots and bullets:** middle dots and bullets inside real names such as `Beyoncé • Live` and `AC•DC` stay in the name in artist-first YouTube, VLC and Spotify titles. Song-first `Song · Artist` forms still split, and labels such as `Live` stay with the song.
- **Edge profiles:** article-like punctuation segments no longer pass as music tabs. Real profiles with `&`, `+`, a comma, a colon, apostrophes, brackets, periods or unspaced hyphens still parse.
- **Checks and release:** `Round22Check` adds 5 offline checks; full suite prints `4320 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.134.0.md` in place of `INSTALL_1.133.0.md`.
- **Windows check:** see the Windows test sheet, section 43 (in the source tree only).

## Round 21 bug hunt 8 fixes (1.133.0)
- **Tab counters and real names:** a leading `(n)` tab counter is removed only when it is clearly a counter: before or after a play, pause or stop mark, with no space after it, or in a title with an Edge multi-tab tail. Real names such as `(1) Song`, `(12) Hits`, `(1999) Song` and `(500) Days` keep their prefix. Play, pause and stop mark checks work with counters of any length.
- **Dashes and bullets:** en, em, figure and minus dashes, middle dots and bullets now split the artist and song name in browser and player titles.
- **Renamed Edge profiles:** profiles with an apostrophe, brackets, a period, an unspaced hyphen or a longer name now count as music tabs and parse correctly. Article titles with spaced hyphens or pipes and names over 64 characters are still rejected.
- **Checks and release:** `Round21Check` adds 3 offline checks; full suite prints `4315 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.133.0.md` in place of `INSTALL_1.132.0.md`.
- **Windows check:** see the Windows test sheet, section 42 (in the source tree only).

## Round 20 bug hunt 7 fixes (1.132.0)
- **Edge titles:** Edge windows with more than one tab (`and 1 more page`, `and 16 more pages`) and windows with a renamed profile now count as music tabs and parse to the right artist and song. A plain non-music tab still fails.
- **Chrome Incognito:** real `Google Chrome (Incognito)` music tabs now count as playing under the normal Chrome rules.
- **Numbered names:** only a short 1-2 digit tab counter followed by a space is removed. Real names such as `(1999) Song` and `(500) Days` stay intact.
- **Checks and release:** `Round20Check` adds 3 offline checks; full suite prints `4312 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.132.0.md` in place of `INSTALL_1.131.0.md`.
- **Windows check:** see the Windows test sheet, section 41 (in the source tree only).

## Round 19 bug hunt 6 fixes (1.131.0)
- **Old-timing notice:** with a stale `control\old-timing-notice.txt` and a read-only `control` folder, the app shows the notice once per run instead of reopening it on every poll.
- **Real Edge titles:** Edge window titles with its zero-width space, and `InPrivate` before the browser, count for normal, profile and private windows. Playing titles start words; paused ones do not.
- **HUD trim:** the first surviving docked word now slides to its new place after a trim instead of snapping, including with `Words per cue` 1.
- **Tab counter:** a leading `(n)` tab counter is removed from the artist and song name before lyric lookup and display.
- **Checks and release:** `Round19Check` adds 4 offline checks; full suite prints `4309 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.131.0.md` in place of `INSTALL_1.130.0.md`.
- **Windows check:** see the Windows test sheet, section 40 (in the source tree only).

## Round 18 bug hunt 5 fixes (1.130.0)
- **Gate row order:** split gate cues read in lyric order for 1, 2 and 3 rows per column, with the left column filled before the right.
- **HUD trim:** the earliest live docked cue fades out smoothly in place instead of popping away. The remaining HUD words are re-laid out in lyric order with no gap or overlap.
- **Browser titles:** Chrome profile, Firefox private and Edge InPrivate music tabs count as playing; paused ones do not. Play, pause or stop symbols inside song names no longer misreport play state.
- **Install notes:** `INSTALL.txt` and the current INSTALL note list `Songs.txt` with the kept user files.
- **Notice wording:** README now matches the old-timing notice memory: remembered per timing-file change, with a once-per-run fallback when the control folder is read-only.
- **Checks and release:** `Round18Check` adds 9 offline checks; full suite prints `4305 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.130.0.md` in place of `INSTALL_1.129.0.md`.
- **Windows check:** see the Windows test sheet, section 39 (in the source tree only).

## Round 17 release-candidate consolidation (1.129.0)
- **Changelog:** every version from 1.118.0 to 1.129.0 has one short, plain-language note about what a player would notice.
- **One test sheet:** `docs/TESTING.md` starts with one ordered Release check list for Windows, collected from the still-relevant checks in sections 28 to 38.
- **Old-timing notice memory:** the app stores it in `control\old-timing-notice.txt`. If the `control` folder is not writable, the notice shows once per app run and the app still works without an error.
- **Installer and uninstaller:** both keep `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` (including the notice memory) and BepInEx config. The end messages now name `Songs.txt` too.
- **Checks and release:** full suite prints `4295 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.129.0.md` in place of `INSTALL_1.128.0.md`.
- **Windows check:** start with the Release check list at the top of `docs/TESTING.md`.

## Round 16 bug hunt 4 fixes (1.128.0)
- **Window titles:** a paused regular YouTube tab no longer counts as playing; a playing YouTube tab needs its triangle. Other pause glyphs are rejected. A playing foreground player beats a playing background browser. A news or article title with a site word is not a music tab.
- **HUD and replacement:** the HUD trims live docked cues to at most three words in lyric order, and a 4-6 word cue is not docked as one piece. A cue at the end of the previous line can be replaced when old enough and free; current, docked and HUD words stay protected.
- **Fade and gates:** fade completes smoothly at low frame rates (20, 15, 10 and 5 fps) with no step over 1/3 and no freeze from sustained hitch frames. Fade-out uses the active fade-out span. A 6-word gate cue splits across rows in lyric order and continues across gates with no stall.
- **Docs and notice:** shipped docs match the current fade and play rules. The old-timing notice stays away on later app starts until `LyricOffsets.txt` or `Songs.txt` changes.
- **Checks and release:** new `Round16Check` adds 11 offline checks. Full suite prints `4292 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.128.0.md` in place of `INSTALL_1.127.0.md`.
- **Windows check:** see the Windows test sheet, section 38 (in the source tree only).

## Round 15 wording pass (1.127.0)
- **Short clear player text:** rewrote unclear, long, contradictory and jargon messages in the plugin and control app. The offset is called `offset`, the on-screen word area is called `HUD`, saved timing is called `saved timing`, and `F8` opens the `song picker`.
- **One status error in the app:** a stale, corrupt or unreadable status file now shows its error only in the footer, and a missing plugin folder is not repeated on the status line and footer. The F2 and app offset labels no longer repeat the default beside the offset status.
- **Clearer labels and errors:** the app group says `Offset (this song)` and `HUD`; F2 says `Word size` and `Line colour`; the report hint says `Run F10 in the game, then press Numpad Enter to write it`; `logs\report.txt` shows `characters`; lookup errors and hint lines use plain words; song picker row count says `songs`; Song Finder says `lyric files`.
- **Checks and release:** new `Round15Check` adds 1 offline check for every required message key, old forbidden wording and one-place app errors. Full suite prints `4280 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.127.0.md` in place of `INSTALL_1.126.0.md`.
- **Windows check:** see the Windows test sheet, section 37 (in the source tree only).

## Round 14 upgrade path pass (1.126.0)
- **Upgrade and uninstall:** upgrade from 1.118.0 or 1.122.0 keeps `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` and BepInEx config. Old shader files, root leftovers and stale docs are backed up and removed. Uninstall now removes those old leftovers too instead of restoring them, and keeps the user files. `Songs.txt` is protected like `LyricOffsets.txt`. `Verify.ps1` passes on the upgraded folder.
- **Crash safety:** full, empty or cut `.tmp` files beside a marked `LyricOffsets.txt` or `Songs.txt` do not change the real file or show the legacy notice. A failed save leaves the marked file intact. Empty or cut files do not show the notice wrongly.
- **App notice:** shorter, clearer text. It says to press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. The app remembers that it showed this notice in `control\old-timing-notice.txt`; it stays away on later app starts until `LyricOffsets.txt` or `Songs.txt` changes. If the `control` folder is not writable, the notice shows once per app run. It shows only from a valid status, and only when an unmarked file has entries.
- **Checks and release:** `Round14Check` adds 4 offline checks. Full suite prints `4279 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.126.0.md` in place of `INSTALL_1.125.0.md`.
- **Windows check:** see the Windows test sheet, section 36 (in the source tree only).

## Round 13 bug-hunt fixes (1.125.0)
- **Old saved offsets and tap shifts:** `LyricOffsets.txt` and `Songs.txt` now carry a `format 2` marker on save. Files from 1.122.0 and earlier and files from 1.123.0/1.124.0 have the same unmarked layout, so they cannot be told apart safely; values are left unchanged and never flipped. When an unmarked file with entries loads, the companion app shows a one-time notice: an old value from 1.122.0 or earlier now moves words later, opposite of before; press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values from 1.123.0 or newer are correct. Saving writes the marker.
- **Play state (1.128.0):** Chrome, Edge, Firefox, YouTube Music, Spotify and desktop player titles count as playing unless they carry a pause or stop mark. Regular YouTube counts as playing only with its leading play mark, because YouTube removes that mark when paused. A playing foreground player beats a playing background browser, and a site word in a news or article title is not a music tab.
- **Cues and fade:** Words per cue 4 to 6 now gives 4-, 5- and 6-word cues. Characters per cue always applies, with at least one word per cue. Fade in reaches full over the configured `Fade in (s)` time at 30, 60 and 90 fps, with no pop.
- **HUD, replacement and docs:** the HUD dock limit counts words, not phrases (at most three words from one line). Cross-line replacement uses line-relative word places and the old phrase's own word times. The align formula in `docs/CONTROLS.md` and the internal intro-sync note are corrected.
- **Checks and release:** new `Round13Check` adds 10 offline checks; full suite prints `4275 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.125.0.md` in place of `INSTALL_1.124.0.md`.
- **Windows check:** see the Windows test sheet, section 35 (in the source tree only).

## Round 12 end-to-end check (1.124.0)
- **Offset wording:** positive offsets, `[offset:+500]`, Numpad 8 and the `later` buttons move words later. Numpad 7 and `earlier` move words earlier. F3 align saves a positive offset for an extra intro. The plugin, app, config text and shipped docs agree.
- **Saved offsets from 1.122.0 and earlier:** older versions had the offset sign backwards. Existing `LyricOffsets.txt` entries are left unchanged, because old files and 1.123.0 or newer files have the same format and cannot be told apart. A positive saved value from 1.122.0 or earlier now moves words later, opposite of before. To fix an affected recording, press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values saved by 1.123.0 or newer are already correct.
- **3-word cues and layout:** a 10-word line, a one-word line and a line after a long gap show cues 3 + 3 + 3 + 1, 1, and 3 + 2. Wall rows and HUD wrap keep every word in order inside the margins with no overlap. A late gap word docks at its own time and all words stay in lyric order.
- **Clean package:** the zip unpacks cleanly in a fresh folder with all 29 manifest entries. Installer coverage and the uninstaller backup manifest are checked. Shipped docs do not tell the user to open the test sheet or old release notes that are not in the zip.
- **Checks and release:** new `Round12Check` adds 5 offline checks; full suite prints `4265 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.124.0.md` in place of `INSTALL_1.123.0.md`.
- **Windows check:** see the Windows test sheet, section 34 (in the source tree only).

## Round 11 rules audit (1.123.0)
- **Cue groups:** the runtime uses the configured cue size again. The default is 3 words, so a normal 7-word line is 3 + 3 + 1 and a single word only when the line has one word left.
- **Offset sign:** positive offsets, `[offset:+500]`, Numpad 8 and the `later` buttons all move words later; Numpad 7 and `earlier` move them earlier. Align saves a positive offset for an extra intro.
- **Startup and paused tabs:** a loaded but paused local song or a paused/idle browser or player window starts no song and no lookup at startup. Music-site titles count as playing unless they have a pause or stop mark; regular YouTube needs its play mark. A bad service reply (server error, HTML error page or empty body) is not saved as a 24 h miss.
- **Fade in (1.128.0):** wall and HUD words use the `Fade in (s)` setting, default 0.25 s, with a 1/3 per-frame cap for very low frame rates and an isolated hitch hold that does not freeze.
- **Replacement and HUD docking:** an old live word from the line before can be replaced when it is more than 3 words ago, and the old spot must be clear of other live words. A showing word behind or outside the view is marked seen and docks to the HUD. The 35% occlusion rule stays per word; HUD gap fill keeps earlier docked words in place and slides later ones only to keep lyric order.
- **Clean package:** the dead On-screen line menu item is gone, docs no longer promise an on-screen line, `SETTINGS.md` links only shipped docs, and the developer design note is not in the zip. `Install.ps1` counts `.vtt` lyric files as existing lyrics.
- **Checks and release:** new `Round11Check` adds 11 offline checks; full suite prints `4260 checks, 0 failed.` The zip has 29 entries (`RELEASE-FILES.txt`), with `INSTALL_1.123.0.md` in place of `INSTALL_1.122.0.md`.
- **Windows check:** see the Windows test sheet, section 33 (in the source tree only).

## Round 10 rules conformance (1.122.0)
- **Local music stops at the end:** after the first local song ends, nothing starts by itself. The next song waits for `Numpad -`, the song picker or the control app. Startup was already paused; first start and song end now have direct checks.
- **HUD occlusion boundary:** 35% hidden exactly never docks, including totals where binary rounding used to push the share over the limit. One sample over 35% docks. Two separately hidden words in one line dock in order with no gap.
- **Rules with new direct checks:** a far wall (20 m) or an already-full nearby wall is never picked over a nearby good wall; a replacement word copies the old spot pose and size and turns to face the player; a floor word on a 35-degree down look is upright, flat, faces the player and keeps one height.
- **No look or feature change:** word placement, HUD layout, replacement rule and approved look are unchanged.
- **Checks and release:** new `Round10Check` adds 9 offline checks; full suite prints `4248 checks, 0 failed.` The zip stays at 30 entries (`RELEASE-FILES.txt`), now with `INSTALL_1.122.0.md` in place of `INSTALL_1.121.0.md`.
- **Windows check:** see the Windows test sheet, section 32 (in the source tree only).

## Round 9 bug hunt 2 (1.121.0)
- **Manual lyric file:** a manual choice (`Numpad 6`) is tied to the song it was chosen for. A new song does its own local or online lookup instead of inheriting the old file.
- **Backward clock step:** the control bridge no longer deletes new app commands as stale after a backward Windows clock step.
- **Title match:** the fuzzy and loose lookup tiers now use the same title rule as exact matching, so `Hello` does not match `Hello Goodbye`. Radio-edit, live and typo matches still work.
- **Verify:** a missing `lyrics` folder is a PASS (the mod creates it on first start), and a failed Desktop copy of `verify.txt` is a note, not an install FAIL.
- **Quit during lookup:** quitting no longer waits up to 5.5 s for a background network request. The worker is a background thread and dies with the process.
- **On-screen overlay docs:** `SETTINGS.md`, `docs/CONTROLS.md`, `README.md` and the config text now say `Numpad 2` clears old HUD text. The old `On-screen lyrics at start` setting has no effect.
- **Already fixed in 1.119.0/1.120.0:** atomic saves, upgrade cleanup, busy lookup queue retry, F2 screen fit, saved offset late length and the missing-lookup reason keep their existing tests.
- **Checks and release:** new `Round9Check` adds 7 offline checks; full suite prints `4239 checks, 0 failed.` The zip stays at 30 entries (`RELEASE-FILES.txt`), now with `INSTALL_1.121.0.md` in place of `INSTALL_1.120.0.md`.
- **Windows check:** see the Windows test sheet, section 31 (in the source tree only).

## Round 8 player files (1.120.0)
- **Watcher safety:** `MediaWatcher.ps1` writes `nowplaying.txt` to a flushed temp file and swaps it in, so a reader never sees a half line while a title changes every second. Title, artist, album, source and state stay on one line, tabs and control characters become spaces, emoji stay whole, and very long text is capped (1000 characters for title, 500 for artist, album and source). Browser window titles up to 2048 characters are read instead of skipped.
- **Installer paths and permissions:** `INSTALL.bat` and `UNINSTALL.bat` create folders with .NET (`Directory.CreateDirectory`) and replace files with `File.Replace` plus a copy fallback, so paths with spaces, `[`/`]`, OneDrive and non-English user names work. A folder you cannot write shows a short message: close the game, then run as administrator or move the game to a folder you can write to. Running install twice is still safe.
- **Honest verify:** `Verify.bat` fails when `sourcecheck.txt` has no `Result:` line instead of passing it. `SourceCheck.exe` writes its report through a flushed temp file and says only what it proved. `Verify.bat` stays open on failure.
- **Messages:** F2 and the app say `Saved for this recording`; the app no longer shows the missing-status message twice; a missing watcher helper says `the helper file is missing; reinstall the mod`.
- **Checks and release:** new `Round8Check` adds 10 offline checks; full suite prints `4232 checks, 0 failed.` The zip stays at 30 entries (`RELEASE-FILES.txt`), now with `INSTALL_1.120.0.md` in place of `INSTALL_1.119.0.md`.
- **Windows check:** see the Windows test sheet, section 30 (in the source tree only).

## Round 7 hardening (1.119.0)
- **Atomic saves:** `LyricOffsets.txt`, `Songs.txt`, lyrics cache and control status are written to a flushed temp file and swapped in with `File.Replace`. A game quit or power cut mid-save leaves the complete old file or the complete new file, never a half-written one.
- **Round 6 edge cases:** the 400-entry cap note says `one old entry was removed`; saving an offset from the app or F2 window keeps it when the audio length arrives late; a command written just before the game starts still runs; a busy lookup queue keeps the song unasked and retries it until queued.
- **Upgrade cleanup:** `INSTALL.bat` backs up and removes old shader bundles, old shader folders and stale docs from earlier versions, so nothing loads twice or confuses the player.
- **Tiny screens and long names:** the F2 window fits tiny or high-DPI screens and shortens long or emoji titles and status lines without cutting a character pair; the companion app keeps the same short labels and ellipsis.
- **No network and clear messages:** an offline lookup returns quickly, writes no miss note and says `lyrics lookup could not reach lrclib.net`; a missing lookup service now says `online lookup is not available` instead of doing nothing.
- **Checks and release:** new `Round7Check` adds 11 offline checks; full suite prints `4222 checks, 0 failed.` The zip stays at 30 entries (`RELEASE-FILES.txt`), now with `INSTALL_1.119.0.md` in place of `INSTALL_1.118.0.md`.
- **Windows check:** install 1.119.0 over an older install, confirm `BepInEx\plugins\LiftoffLyrics` has no old shader bundle, old `shader`/`shaders` folder or stale docs, and confirm `Verify.bat` passes. Play a song, save an offset from F2 before the length arrives, press the fresh lookup key rapidly on a slow connection, unplug the network on a fresh PC and check the clear message and normal game play, and open F2 on a tiny or high-DPI window with a long emoji song title. Close and reopen the game while the app is open.

## Bug hunt fixes (1.118.0)
- **Watcher numbers on every Windows language:** `MediaWatcher.ps1` now sets the invariant culture, so `nowplaying.txt` writes `12.345` with a dot on German, French, Polish and other comma-decimal Windows PCs. `NowPlayingFile.Parse` also accepts a comma decimal when there is no dot and ignores non-finite numbers.
- **Late audio length offset:** a saved per-recording offset now applies when the player reports the audio length after the song starts. A manual nudge, align, reset or tap in the same play is never overwritten.
- **Full lookup queue:** `LyricFetcher.Request` returns false when its queue is full. The song is not marked asked, the 2-second retry asks again, and the fresh-lookup key says `lyric lookup is busy; try again in a moment` instead of claiming a lookup is running.
- **Safe LRC numbers:** `[offset:NaN]`, `[offset:1e999]`, `[offset:-Infinity]` and overflow timestamps are ignored. Valid lines stay timed. `SrtParser` already had this guard.
- **Safe now-playing and clock numbers:** `position=NaN`, `position=1e999`, `updated=NaN` and other non-finite values are rejected; `LyricClock` ignores NaN and Infinity in `Start`, `Seek`, `Follow`, `Tick` and offset setters.
- **Partly bad offset and song files:** a file with good lines and bad lines now rewrites the good lines to disk after the `.bad-<time>` backup. They are no longer kept only in memory and lost on exit.
- **Late length re-check:** when the real audio length arrives after an automatic lyric choice, the automatic choice is checked once more against the new length. Manual file choices and `NextFile` choices are kept.
- **Wrong-length manual file:** choosing a local file that does not fit now clears the old manual track and words; the automatic retry does not bring them back. `UseTrack(null)` clears the track.
- **Tighter online title match:** `LyricPick.NamesMatch` uses the whole-title rules, so `Hello` does not match `Hello Goodbye`. Label extras such as `Official Video` and `From the Movie X` still match.
- **400-entry cap:** `LyricOffsets.txt` and `Songs.txt` keep up to 400 entries. Adding a new entry at the cap removes the oldest and writes a note. The newest entry is saved, not silently dropped.
- **Control poll clock step:** a backward wall-clock step resets the control poll cooldown, so the app reconnects and commands run again.
- **600 s nudge limit:** in-session nudges stop at +/-600.0 s, the same as the saved limit, and show `offset limit is 600.0 s`. The clock and saved value always agree.
- **No stale app commands:** command files left from an earlier game session are ignored and removed; a fresh command still runs. `_done` keeps undeletable paths, so a command cannot run twice.
- **Invariant log and status numbers:** runtime logs, fit text and playlist logs use `CultureInfo.InvariantCulture`, so support logs stay dotted and easy to compare.
- **Lone surrogate title fix:** `RemoveEmoji` drops an unpaired UTF-16 surrogate without dropping the next character.
- **Checks and release:** new `BugHuntCheck` adds 15 checks; full suite prints `4211 checks, 0 failed.` The zip stays at 30 entries (`RELEASE-FILES.txt`), now with `INSTALL_1.118.0.md` in place of `INSTALL_1.117.0.md`. `INSTALL.bat` now ends by mentioning `Verify.bat`.
- **Windows check:** install 1.118.0 on Windows, ideally with a comma-decimal display language if available. Run `Verify.bat`, play a song with online lyrics, play a saved per-recording offset song whose duration loads late, check LRC files with bad offset tags and now-playing text with `NaN`, then check a partial bad `LyricOffsets.txt`/`Songs.txt` keeps its good lines after a game restart. Nudge past 600 s to see the limit hint. Run `UNINSTALL.bat` and confirm a clean folder.

## Publish readiness and small fixes (1.117.0)
- **Clean release zip:** the zip now has 30 entries and only what a player needs. It no longer ships the `unity-shader` project, old test sheets (`TEST-SHEET.md`, `READY_TO_TEST.md`, `REPORT.md`), stale `USAGE.md`, or developer docs (`TESTING.md`, `audit-1to1.md`, `hooks.md`, `look-parity.md`, `placement-parity.md`, `safety.md`). `RELEASE-FILES.txt` in the repo lists every release entry.
- **First screen and docs:** the README starts with a short Quick start and an accurate install and uninstall path. `QUICKSTART.md`, `SETTINGS.md`, `START-HERE.txt` and `INSTALL.txt` are refreshed for 1.117.0. Current docs now name the real config file `BepInEx\config\com.freebuff.liftofflyrics.cfg`, the LED-only style, the per-recording offset key (`artist|title|length`) and the real `Numpad 9` and `Numpad +` actions.
- **Clearer labels and errors:** the app and F2 buttons say `Save offset for this recording`, and the aligned status says `saved for this recording`. A failed offset save during a nudge or reset now shows a short error instead of a silent 0.0 s hint. The save error wording is shorter: `could not save the offset`.
- **Installer and uninstaller:** `UNINSTALL.bat` now stops with a clear failure message and a nonzero exit code if PowerShell fails. `UNINSTALL.bat` with no backup folder explains that a manual copy must be removed by hand. `INSTALL.bat` ends with the player next step (start the game and play a song) instead of a debug proof step.
- **Offline checks:** new `PublishCheck` adds 10 checks for the clean quick start, release file list, current docs, labels, scripts and save-failure feedback. The full suite prints `4196 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.117.0.zip` has 30 entries listed in `RELEASE-FILES.txt`, with updated docs and `INSTALL_1.117.0.md` in place of `INSTALL_1.116.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** unzip into a clean folder on a clean PC and follow only the README Quick start: install BepInEx, run INSTALL.bat, run Verify.bat, start the game and play a song with lyrics, then a song with a long intro and press F3. Check the app shows `Save offset for this recording` and the hint. Make `LyricOffsets.txt` read-only, nudge or press Reset, and confirm a short error appears instead of a false saved message. Run UNINSTALL.bat and confirm the game folder has no Liftoff Lyrics files or backup folder left.

## Recording offsets and length hint (1.116.0)
- **Offsets per recording:** a saved offset now belongs to the recording, not only the song name: cleaned artist, title and audio length rounded to a 5 s bucket (for example `artist|title|240` in `LyricOffsets.txt`). The album version and a long-intro video of the same song keep separate offsets. Old song-only lines are still read as a fallback so existing offsets keep working. `Numpad 9` / `Reset to 0.0 s` clears the live offset and the saved offset for this recording plus the old fallback; other recordings of the song keep theirs. Setting a recording back to 0.0 s also removes the old fallback. `Align first line to now` is unchanged: one key or click, no guessing.
- **Quiet length hint:** when both the audio length and the lyric file length are known (timed lyrics only) and differ by more than 3 s, the companion app shows one short line under the timing status: `Length differs; align if line one is off.` It is hidden when an offset is active or saved for this recording. There is no in-game popup and no other new text.
- **Docs:** the player guide for intro sync is `docs/EXTRA-BEGINNING-SYNC.md`; no developer design note ships.
- **Small fixes:** the `Aligned first line to now; saved for this song.` status is tied to the recording identity, so switching between two versions of the same song does not show a stale aligned status, and it resets on a song change. The app clears the hint line when disconnected or the plugin folder is missing.
- **Offline checks:** new `RecordingOffsetCheck` adds 17 checks for key format, two recordings of one song, old song-only fallback, clearing, the length hint rules, protocol/app/runtime wiring, the aligned status reset, hint label reset and the copied design doc. The full suite prints `4186 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.116.0.zip` has 45 entries: the 44 files from 1.115.0 plus the then-new design note (not shipped since 1.123.0), with updated docs and `INSTALL_1.116.0.md` in place of `INSTALL_1.115.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- **Windows check:** install 1.116.0. Play an old song that already has a saved offset to confirm it still applies. Play two versions of the same song (album and long-intro video): align the video with F3, confirm the album version starts at 0.0 s or its own saved offset, and return to the video. Confirm the app shows `Length differs; align if line one is off.` only when the offset is 0.0 s and hides it after align or reset. Press `Numpad 9` / Reset to confirm both the live and saved recording offset clear while the other version stays. Confirm there is no new in-game popup.

## Feel and robustness pass (1.115.0)
- **UI choices:** the companion app and F2 nudge buttons now read `1.0 s earlier`, `0.1 s earlier`, `0.1 s later` and `1.0 s later`: plain earlier/later labels beside the seconds. `F3` stays the align key; it is the only live F3 binding and the docs match. The F2 timing section shows one short `Timing:` line (`word timing`, `line timing` or `-`), like the app. The settings menu has no align entry because the key, F2 button and app button are enough.
- **HUD:** a landed HUD word moved by a late gap word now slides to its new slot instead of snapping. A gap word that has not appeared yet no longer docks early or shifts the HUD before its time.
- **Song changes and lookup:** Next, Previous, Next playlist and the next-song key clear old words before the new local file loads. A lookup miss or failure is forgotten on song end and when another song starts, so returning or replaying in the same session retries; a fresh cached miss still blocks network calls and local lyric files still need no lookup.
- **App footer:** after a status-file error, the first good status clears that footer error; a command error stays until the next command succeeds.
- **Offline checks:** the suite prints `4169 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.115.0.zip` has 44 entries: the same files as 1.114.0, with updated docs and `INSTALL_1.115.0.md` in place of `INSTALL_1.114.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds.
- **Windows check:** in game, let a HUD word land then let a late gap word arrive; landed words must slide, not jump. Turn away so a not-yet-shown gap word would dock early; it must wait. Use Next, Previous and Next playlist on local songs; old words must clear while the next file loads. Play a song with no lyrics, switch away and back, and replay it; the lookup retries. In the app, make the status file old or corrupt then healthy; the footer error must clear. Try the new earlier/later buttons and the F2 `Timing:` line.

## Extra-beginning sync and feel pass (1.114.0)
- **Extra-beginning sync:** when the played audio has an extra beginning (a long instrumental intro, spoken intro or video intro), press `F3` once while the first sung lyric line is starting (default key, configurable), or click `Align first line to now` in the companion app or the F2 control window. The mod saves the exact offset for that song so line one starts now and stays in time on the next play. It never guesses or detects an intro; it refuses with a plain reason when there is no timed lyric, no playback time, the song is paused, or the needed offset is over 600 s.
- **App status:** the companion app shows the current `Offset:` and the `Timing:` line (`word timing` or `line timing`); after align it reads `Aligned first line to now; saved for this song.` See [docs/EXTRA-BEGINNING-SYNC.md](docs/EXTRA-BEGINNING-SYNC.md) for how it works, when it is needed and how to undo it.
- **Undo:** press `Numpad 9` or click `Reset to 0.0 s` in the app or F2 window; this clears both the live and saved offset for that song.
- **Feel fixes:** stale messages fixed (the tap-shift log no longer names old keys, and the flat-test caption no longer claims F3); the align success/failure messages are short and explicit. No approved look, grouping, placement or timing rules changed.
- **Offline checks:** the suite prints `4161 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- **Release:** `LiftoffLyrics-1.114.0.zip` has 44 entries: the 42 base files plus new `docs/EXTRA-BEGINNING-SYNC.md`, with updated docs and `INSTALL_1.114.0.md` in place of `INSTALL_1.113.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds.
- **Windows check:** play a song with a long or video intro, press `F3` once as the first lyric line starts, and confirm the line starts at the press and is still in time on the next play; press `Numpad 9` to confirm it returns to 0.0 s. Play a plain-text lyric and confirm align refuses with a short reason.

## Word replacement and fresh-install bug pass (1.113.0)
- Word replacement: an old live word more than three words ago can be replaced by the next word when its own box is a good placement for that next phrase. The next phrase must fit at the old size and facing, be clear of other words, and beat the best free spot. The word being sung now, docked/HUD words and fading words are never replaced. The old word fades out while the new word fades in at the same place; all other words stay still.
- Fresh-install bug pass: UTF-16 lyric files saved by Notepad now load; a timeout or offline lookup is no longer cached for 24 hours, so the next play tries again; garbage SRT/VTT times such as NaN or Infinity are rejected; a broken Unicode character in a song name no longer throws; and a bad curve setting falls back to the default instead of hiding wall words.
- Offline checks: the suite prints `4118 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.113.0.zip` has the same 43 entries as 1.112.0, with updated docs and `INSTALL_1.113.0.md` in place of `INSTALL_1.112.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows check: play a long line with words already on the wall and watch an old word get replaced smoothly by the next one; then try a UTF-16 `.lrc` file and play with no network once to confirm the next play retries.

## Fewer duplicate HUD words and occlusion docking (1.112.0)
- Duplicate words: after a chorus phrase was placed, normal placement also ran in the same frame with the old front phrase. It built a second copy of the same words and moved the queue past the next words. The scan now stops after a chorus phrase, and whole-word placement reserves the words of its own page. This stops the occasional duplicate HUD words.
- Occlusion docking: the occlusion check latched a clear result on the first look. A word that was clear at first and then hidden by an object in front never docked. A clear word now has its own 0.15 s check timer, so checks are spread over frames and do not all probe in one frame. The first check with more than 35% hidden docks the word, and a docked word stays docked.
- Offline checks: the suite prints `4079 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck build: 0 warnings, 0 errors.
- Release: `LiftoffLyrics-1.112.0.zip` has the same 43 entries as 1.111.0, with updated docs and `INSTALL_1.112.0.md` in place of `INSTALL_1.111.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows check: play The Stranglers - Golden Brown or another chorus song with HUD docking on and look for duplicate HUD words. Then fly behind an object so it hides a wall word; the word must dock to the HUD.

## Full words on the HUD and live highlight (1.111.0)
- A multi-word phrase that docks while it is still being written now finishes its full base text before it docks. The HUD gap shows every word. For example, in The Stranglers - Golden Brown the 4-word chorus piece `Never a frown with` used to dock as `Never a frown`, leaving a blank gap where `with` belongs; it now shows `Never a frown with` so the HUD line reads `Never a frown with golden brown`.
- A late gap word placed between two HUD words now takes its lyric place, and the later HUD words move right to keep reading order. A paused phrase that has not started yet stays empty.
- A docked HUD piece also keeps its bright current-word layer moving with the song clock after it docks, so the current word on the HUD is right.
- Offline checks: the suite prints `4075 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.111.0.zip` has the same 43 entries as 1.110.0, with updated docs and `INSTALL_1.111.0.md` in place of `INSTALL_1.110.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows check: play The Stranglers - Golden Brown with HUD docking on and let the line `Never a frown with golden brown` dock. The HUD line must include `with` in the gap, and the bright word must move with the song.

## Companion app shows lyric timing (1.110.0)
- The companion app (`LiftoffLyricsControl.exe`) now shows a bold `Timing:` line beside `Lyric line:`. It shows `word timing` when the current line has exact per-word start times. It shows `line timing` when the line uses line timing with the old character-share word timing. It shows `-` when no lyric line is active or when an older mod does not send the timing mode.
- The mod sends a new optional `timing_mode` status key every 250 ms. Protocol 1 and every old status key stay the same: an old app ignores the extra key, and a new app reads an old status file with an empty timing label.
- Offline checks: the suite prints `4071 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.110.0.zip` has the same 43 entries as 1.109.0, with updated docs and `INSTALL_1.110.0.md` in place of `INSTALL_1.109.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. In the app, play a song with word timing and check `Timing: word timing`; play a line-timed song and check `Timing: line timing`.

## HUD flight, left column and exact word timing (1.109.0)
- HUD flight: a word behind the camera or too close now starts its slide at the matching left or right screen edge at HUD size, so it stays visible and flies in instead of popping in at the HUD. Docked words skip the near-plane comfort guard and overlap guard while they fly.
- Centre-left column: HUD words wrap at the centre line (`CentreLeftRightX = 0.50`), so they stay in the centre-left column out of the way of the centre view. Only a very long single word may use the full safe row width.
- Earlier words fly too: when a hidden word goes to the HUD, all earlier live words of its line fly with it in lyric order; later words stay on the wall. In `love is a long, long road`, hiding `a` flies `love is a` and keeps `long, long road`.
- Exact word timing: enhanced LRC `<mm:ss.xx>` word tags give real per-word start times in local files and cached lyrics. A synced hit from LRCLIB or lrcmux gets one lrcmux `/get?format=json` request to add word timing. Lines without word timing, and plain lyrics, keep the old character-share timing.
- Baby Blue search: a channel name title such as `thesmallaxe5 - Badfinger - Baby blue` also searches the embedded `Badfinger` / `Baby blue` pair, so Badfinger's Baby Blue is found.
- Cache: new miss files carry `[ll-lookup:4]`; an older miss is asked again once. A new miss still lasts 24 hours.
- Offline checks: the suite prints `4069 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.109.0.zip` has the same 43 entries as 1.108.1, with updated docs and `INSTALL_1.109.0.md` in place of `INSTALL_1.108.1.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. In game, let a hidden word fly in and check that it starts at a screen edge, stays in the centre-left column, brings its earlier words first, and moves word by word on a song with word timing. Try `thesmallaxe5 - Badfinger - Baby blue` again.

## Installer package fix (1.108.1)
- The release zip now includes `READY_TO_TEST.md` at its root. `INSTALL.bat` and `Install.ps1` already require this file, and they stop at the source file check before changing any game file when it is missing. The 1.108.0 zip was missing it.
- No plugin code or behavior changed from 1.108.0.
- Offline checks: the suite still prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.108.1.zip` has 43 entries: the 42 files from 1.108.0 plus `READY_TO_TEST.md` at the root, with `INSTALL_1.108.1.md` in place of `INSTALL_1.108.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows check: unzip `LiftoffLyrics-1.108.1.zip` into a new folder and run `INSTALL.bat` with your game folder. The installer must print `PASS Source files`, `PASS Install files`, `PASS Verify` and `PASS Done`, and must keep your Music and lyrics files.

## Smooth HUD dock and more lyric sources (1.108.0)
- HUD dock transition: the docked word no longer jumps to the HUD slot and fades in from zero. It keeps its current brightness and slides and scales smoothly from its wall spot to the HUD slot over 0.30 s. The old wall ghost copy is gone, so there is no extra fading copy or pop-in.
- HUD place: the first docked word now sits at the centre-left HUD point `(0.26, 0.5)`, not the top-left corner. Later words flow right and down from it, and earlier words keep their fixed place.
- Search harder: after the documented LRCLIB title and artist searches, the lookup now tries LRCLIB keyword `q=` searches. These find records where the artist and title are swapped or spelled a different way.
- More sources: if LRCLIB still has no match, the lookup asks lrcmux.dev (Deezer, KuGou and YouTube Music) for synced lyrics, then lyrics.ovh for plain lyrics. A broken answer from one source moves to the next source; a timeout or offline error stops the search.
- Plain lyrics: cached plain lyrics with the mod header tags now show line by line with the existing plain-text line time, instead of parsing as zero lines.
- Cache: new miss files carry `[ll-lookup:3]`. A miss from 1.107.0 or older is asked again once with the new sources; a new miss still lasts 24 hours.
- Offline checks: `LyricFindCheck` has 26 checks, including swapped keyword results, the lrcmux fallback, plain lyrics.ovh lyrics and a broken-LRCLIB fallback. `HudLineCheck` checks the centre-left point and `LookAroundCheck` checks the smooth slide without a ghost or alpha pop.
- Checks: the offline suite prints `4051 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.108.0.zip` has the same 42 entries as 1.107.0, with the updated docs and `INSTALL_1.108.0.md` in place of `INSTALL_1.107.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: let a word dock and check that it slides smoothly to centre-left, then play a song that missed before and check the log for the source (`lrclib.net`, `lrcmux.dev` or `lyrics.ovh`).

## Better lyric search (1.107.0)
- Audit: the online lookup made one search with the full cleaned title and artist. A title with an extra note such as `Badfinger - Baby Blue (Breaking Bad)` searched for `Baby Blue (Breaking Bad)` and missed. A missing or unusual artist also stopped the only search.
- Search: the lookup now tries up to six documented LRCLIB searches: the full title with the artist, the title without a trailing bracket note such as `(Breaking Bad)`, the title without a trailing `- ...` part, and the same title forms with no artist. It stops at the first match, and stops at once on a timeout, an offline error or a broken reply. It sends no account, machine name or listening history.
- Cache: a miss from an older version is asked again once, so the better search applies at once. A new miss still lasts 24 hours.
- Music videos: the lookup ignores extra words in a video title, but it cannot know how much silence or intro is at the start of a video. Use `Numpad 7` or `Numpad 8`, or the control app, to set the offset for that song and save it. The offset is kept per song in `LyricOffsets.txt`.
- Offline checks: new `LyricFindCheck` has 18 checks. It fails before this change and passes after: `Baby Blue (Breaking Bad)` is found through `Baby Blue`, a title alone tries the shorter title, a trailing dash part is removed, a 404 still falls back, a timeout stops the search, and an old cached miss is asked again. It writes `testout/lyric-find.txt`.
- Checks: the offline suite prints `4044 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.107.0.zip` has the same 42 entries as 1.106.0, with the updated docs and `INSTALL_1.107.0.md` in place of `INSTALL_1.106.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: play a song whose title has an extra note, such as `Badfinger - Baby Blue (Breaking Bad)`; the plain title `Baby Blue` must be found. For a video with a long intro, move the words with `Numpad 8` and save the offset.

## Focused bug pass (1.106.0)
- Audit: a focused low-risk pass over the 1.105.0 plugin code found six concrete defects that could show on a first run: `(Verse 2)` and `(Chorus 2)` were treated as lyric words; an unclosed `<`, `{` or `[` hid real words after it; a bad or missing local lyric file logged two warnings; a failed offset save still reported success; a stopped player at the end of a song could start the same song again; and a paused local song yielded to a stopped external player.
- Fixes: numeric marker tokens are ignored by `LyricLineFilter`; `HasRealWords` keeps scanning after an unclosed opener and `SrtParser.StripTags` drops only the opener; the runtime logs the bad-file warning only when the library did not already log it; `NudgeFile.LastSaveOk` makes `WindowSaveOffset` show `SaveOffsetFailed`; `LyricConductor` keeps a stopped ended song ended while a replay from 0:00 still starts; and `UseLocalSource()` makes a paused local song yield only to an external player that is playing.
- Offline checks: new `BugPassCheck` has 7 checks. Six fail on 1.105.0 and pass after the fixes; the replay guard passes before and after.
- Checks: the offline suite prints `4026 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.106.0.zip` has the same 42 entries as 1.105.0, with the updated docs and `INSTALL_1.106.0.md` in place of `INSTALL_1.105.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: run `Verify.bat`, `LiftoffLyricsControl.exe --selftest` and the offline suite. First in game: a timed `(Verse 2)` marker must not show; `♪ <3 you` must show `3 you`; a bad lyric file must log one warning; a failed offset save must show an error; a stopped song must stay ended; and a paused local song must not be cleared by a stopped external player.

## Windows test sheet (1.105.0)
- Docs only: no plugin code changes in this release. `docs/TESTING.md` now targets 1.105.0 (plugin code matches 1.104.0), states the expected offline result `4019 checks, 0 failed.`, and adds section 14 for non-word lines. The existing 13 sections are kept.
- Test sheet update: section 14 covers markers such as `♪`, `♫`, `...`, dashes, `[Instrumental]`, `(x2)`, lone punctuation and spaces. It checks that no marker shows on the wall, air panel or HUD, that the line before a marker is not cut short, and that the next line starts on time. It also covers `[Chorus] sing it now`, `sing the chorus`, `♪ Hello ♪`, and SRT, VTT and plain text files.
- Docs sweep: README, CHANGELOG, `docs/CONTROLS.md`, `docs/TROUBLESHOOTING.md` and `INSTALL_1.105.0.md` were checked for version strings, offline check count, zip name, the six plugin files and the control app self-check count. Current behaviour and version labels now match 1.105.0.
- Checks: the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.105.0.zip` has the same 42 entries as 1.104.0, with the updated `docs/TESTING.md` and `INSTALL_1.105.0.md` in place of `INSTALL_1.104.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## Non-word lines (1.104.0)
- Audit: the parsers kept lines with only `♪`, `♫`, `...`, dashes, lone punctuation or `(x2)` as lyric lines. Those became 3D words, phrases and HUD slots. In LRC, a marker line between two sung lines also set the previous line's end to the marker time, cutting its cue short. Timed empty or tag-only lines, and `[Instrumental]` or `[Chorus]` alone, were already dropped.
- Change: new `LyricLineFilter` in `LyricParsers.cs` says a line needs at least one letter or digit to become a lyric line. A parenthesised group is ignored only when its whole content is a label or a repeat count, so `(oh yeah)` stays. LRC, SRT, VTT and plain text drop non-word lines before timing, and `LyricTrack.Finish` applies the same rule. A dropped time stays in the gap: the previous line ends at the next real line, not at the marker, and the next line keeps its start time. `[Chorus]` with sung words keeps the words; a line with one real word next to symbols still shows.
- Offline checks: new `NonWordLinesCheck` tests `♪`, `♫`, `...`, dashes, `[Instrumental]`, `(Instrumental)`, `(x2)`, `(2x)`, `(×4)`, lone `?` and `!`, spaces, timed `[Chorus]` and `[Verse 2]`, a multi-time marker, mixed real words, sung labels, SRT, VTT and plain text, and checks that no marker reaches words, HUD or phrases. It writes `testout/non-word-lines.txt` with 24 cases PASS.
- Checks: the offline suite prints `4019 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.104.0.zip` has the same 42 entries as 1.103.0, with `INSTALL_1.104.0.md` in place of `INSTALL_1.103.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.
- Windows checks: play a song with timed markers in its `.lrc` . No marker word must appear on the wall or HUD; the line before a marker must not fade early, and the line after it must start on time. `♪ Hello ♪` must show `Hello`.

## Windows test sheet (1.103.0)

No plugin code changes in this release. `docs/TESTING.md` is one short ordered Windows test
sheet for everything that changed since 1.101.0: song match with messy browser titles,
multi-source priority, end-of-song hold and fade, repeat same song, pause/seek/restart, lyric
format tags and `[offset]`, placement near eye level with no overlap over a full song (wall and
air panel), HUD wrap and hidden-word dock, lyric clock drift and long songs, fault recovery
(rename `lyrics` folder, empty file, fixed file), F10 report fields, control app `--selftest`,
and `Verify.bat`.

Each item gives the setup, the exact thing to look for and the pass condition in one or two
lines. It names the matching `testout\...` report and says whether the item is proved offline
only and still needs a real look in the game. Run it once against `LiftoffLyrics-1.103.0.zip`.

- Checks: the offline suite prints `3994 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning.
- Release: `LiftoffLyrics-1.103.0.zip` has 42 entries: the same files as 1.102.0 plus `docs/TESTING.md`, with `INSTALL_1.103.0.md` in place of `INSTALL_1.102.0.md`; the DLL, app and SourceCheck in the zip are byte equal to the builds. Size and SHA-256 are reported with the release.

## Fault isolation (1.102.0)
- Audit: `LyricRuntime.Update`/`Tick` left `StepScene`, report-key writes, `ApplyWindowCursor`, `UpdateDrawCount`, `StepNotices` and `StepControl` unguarded. `OnGUI` and `OnHookedCamera` turned a part off permanently on a throw. Several frame steps used `FaultGuard`, which turns a part off for the whole run. `MediaSource.Poll` (direct reader, watcher file and window title), `LocalMusic.Update`/`Snapshot`, `SurfacePainter.Update` and placement could throw out to Unity's loop. A bad lyric file or missing `lyrics` folder was never retried after song start, and an empty `LyricOffsets.txt` was not reloaded after a fix.
- Guard: new Core `FaultIsolation` guard runs each independent subsystem in its own guarded call. It logs one warning with the subsystem name (`Part '<name>': <error>. The rest keeps running; retrying.`), suppresses the same subsystem and error for 10 s, keeps the rest of the mod running and retries on the next frame or poll. It never turns a subsystem off. Frame calls use it for scene, camera, keys, window cursor, media, music, song picker, song poll, offsets, lookups, neon, HUD, Canvas, prediction, wall paint, placement, gates, self-test, proof, failsafe, draw count, report, notices, panel and control files. `OnGUI`, the camera hook and `Update` catch any remaining error and retry next frame. `MediaSource` guards the direct media reader, the `nowplaying.txt` watcher and window-title fallback in their own calls.
- Recovery: a bad or empty lyric file is skipped with a warning and retried every 2 s while the song plays; a missing `lyrics` folder is handled without a throw and picked up when created, with the library retried if it failed to start; a fixed lyric file loads without a game restart. `NudgeFile.ReloadIfChanged()` checks the offset file signature once a second: an empty file gives 0.0 s defaults, a fixed or newly saved file reloads while the game runs and applies to the current song. The media reader and watcher file recover on the next poll after a fault or a fixed file.
- Offline checks: new `FaultIsolationCheck` injects a fault into each subsystem in turn, proves the neighbour still runs and the failed subsystem recovers on its next cycle, checks the warning name and 10 s rate limit, checks bad lyric file, missing lyrics folder, empty offset file and watcher file recovery, and writes `testout/fault-isolation.txt`.
- Windows checks: install the zip with `INSTALL.bat` and run `Verify.bat`; run the offline suite and open `testout\fault-isolation.txt` (all checks PASS). Play a song, rename the `lyrics` folder while it plays, then restore it or add a matching lyric file: the guard must log a warning and the words must recover without restarting the game. Repeat with an empty matching `.lrc` file, then fix the file. Empty `LyricOffsets.txt` must give 0.0 s defaults, and saving or writing a valid offset must reload it while the song plays. In `BepInEx\LogOutput.log`, confirm warnings name the failed part (`Part '...'`) and the same error does not repeat within 10 s; game input, the panel and the other words must keep working.
- Checks: the offline suite prints `3993 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning. See `CHANGELOG.md`.

## Complete F10 diagnostics report (1.101.0)
- Audit: the F10 `logs\report.txt` had only the version, time, song, source, last error and rule lines. It did not show the platform or VR state, whether music was playing, paused or stopped, the chosen lyric file and match reason, the per-song offset, the current line and cue time, live phrase and word counts, or the recent errors and warnings.
- Change: the F10 report now has short plain lines for **Platform**, **VR**, **Music source**, **Music state** (playing, paused or stopped), **Song**, **Lyric file**, **Lyric match**, **Per-song offset** (applied and saved), **Line** (number and index), **Cue time**, **Live phrases**, **Word counts** (wall, air and HUD), **Last error**, **Recent errors and warnings** and **Last log lines**, plus the existing rule lines and summary.
- Safety: the report uses the chosen lyric file name only, not its full path; it has no secrets, no full file lists and no whole lyric files. It stays short (last 20 log lines maximum).
- New `DiagnosticsReportCheck` builds a report from a sample state, asserts every field, and writes `testout/diagnostics-report.txt`.
- Windows checks: press F10 in the game and open `logs\report.txt`. Confirm each field is present and correct: platform, VR on or off, music source and state, song, chosen lyric file and match reason, per-song offset, current line index and cue time, live phrases count, wall/air/HUD word counts, recent errors and warnings, and the last log lines. Pause and stop the music to confirm the state changes, then change the offset and press F10 again to confirm the per-song offset line.
- Checks: the offline suite prints `3931 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning. See `CHANGELOG.md`.

## Several music sources at once (1.100.0)
- Priority order: **actively playing > paused > stopped**. The source that holds the audio wins. When two sources have the same state, a real song title beats an advert or site placeholder, then the source already showing the current song wins, then the last source used. The winner stays until its state changes, so two different playing songs do not flap.
- Audit: `MediaSessionPicker` only had a `Playing` true/false flag, so a paused session and a stopped session had the same rank. `MediaWatcher.ps1` and the direct Windows media session reader did not pass a paused or stopped state, and `MediaPick.Choose` could take a paused background title when the direct read had no title.
- Fix: `MediaPlaybackState` adds Playing, Paused and Stopped to media sessions and to `nowplaying.txt` (`state=playing|paused|stopped`; old files with `playing=0` read as paused). The direct session reader, the watcher script, the session picker and `MediaPick` use the same order. Advert or site-only titles get no real-title tie-break, and a paused or stopped background title never replaces a playing source or the current playing words.
- New `SourcesMultiCheck` writes `testout/sources-multi.txt`: 7 cases PASS. Cases: priority playing > paused > stopped; A pauses and B starts; A stops while B plays; B starts the same song A had; two different playing songs keep one winner with no flapping; a background paused or ad-only title does not clear the playing source words; paused/stopped state round-trips through the file, watcher and direct read.
- Checks: the offline suite prints `3917 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning. See `CHANGELOG.md`.

## Lyric file formats and clean words (1.99.0)
- Audit: real downloaded LRC, SRT and VTT files contain more than plain timed text. Checked enhanced LRC word tags like `<00:12.34>` inside a line, several time tags on one line (`[00:10.00][01:20.00]Chorus`), the LRC `[offset:+500]` tag, metadata tags like `[ar:][ti:][al:][by:][length:]`, timed lines with no text, text lines with no time, and SRT/VTT formatting tags like `<i>`, `<b>`, `<font ...>` and `{\an8}`. The parser left raw `{\an8}` and inline `[00:02.00]` tags in LRC text, timed empty LRC lines stayed in the parser result before `Finish`, and plain `.txt` formatting tags reached the words.
- Fix: `LrcParser` now drops a timed line when no words remain after cleanup, so an empty line or a line with only tags is not added. `SrtParser.StripTags` decodes HTML entities first and then strips `<...>`, `{...}` and `[...]` tags, so no raw tag, timestamp or formatting code can reach the 3D words or the HUD. LRC inline cleanup uses the same sanitizer; plain `.txt` lines use it too.
- Supported: enhanced LRC shows the plain words; several time tags repeat the line at each time; `[offset:+500]` moves words 0.5 s later and `[offset:-250]` moves them earlier; known metadata is read and unknown tags are ignored. Timed lines with no text are dropped, and text lines with no time are ignored in LRC, SRT and VTT. SRT/VTT `<i>`, `<b>`, `<font ...>` and `{\an8}` formatting is removed, and VTT header, settings, NOTE and STYLE blocks do not become words.
- New `LyricFormatCheck` writes `testout/lyric-format.txt`: 12 cases PASS, including enhanced LRC, multiple time tags, offset sign, metadata, empty timed lines, untimed text, LRC inline formatting, SRT formatting, SRT empty and untimed blocks, VTT header/settings/formatting, plain text formatting, and a raw-code guard over 11 parsed tracks in line text, words, phrases and HUD quads.
- Checks: the offline suite prints `3909 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning. See `CHANGELOG.md`.

## Placement focus check and eye band (1.98.0)
- Audit: a new 10-minute simulated flight (600 s, 90 fps, 30 three-word phrases; live 3.4 s + fade 1.2 s; live and fading phrases block new spots) measured where every phrase landed. The first table was saved to `testout/placement-report.txt` with words, surface type (wall or air panel), distance at cue, angle from view centre, height from eye level and overlap. It flagged 20 of 30 phrases, all for height: fresh wall spots were only scored for eye level and could land from +1.53 m to +2.13 m or -1.65 m from the eye. No phrase overlapped another.
- Fix: `WordPlacement.Evaluate` now rejects a local wall spot whose phrase centre is more than 1.5 m above or below the eye (`outside eye band`), before it can be used. `FallbackPlacement.NearPlayer` now skips air slots whose panel centre is outside the same 1.5 m band, so an air panel also stays near eye level while looking up or down. Floor look-down spots and the old far rescue path keep their own rules. Changes stay in the placement code; the rules were not loosened.
- Final report in `testout/placement-report.txt`: 30 phrases (15 wall, 15 air panel), distances 7.36 m to 14.37 m, angles 0.0 to 33.2 deg, height -1.35 m to +1.42 m, 0 overlap, 0 phrases with violations, Result PASS. Fresh scans use the nearest valid spot to the view centre; page-follow rows use the page rule.
- New `PlacementFocusCheck` writes the report and checks the flight and fixed rules: wall spots 2.0 m above and 1.8 m below the eye are rejected, a wall spot inside 1.5 m stays valid, and an air panel stays inside 1.5 m of eye level when looking up or down 12 degrees. `PhraseSpacingCheck` also checks that far wall spots outside the band are rejected and that the busy focus wall still wins over a clean farther wall inside the band.
- Checks: the offline suite prints `3896 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors; SourceCheck builds with the existing MSB3245 reference warning. See `CHANGELOG.md`.

## Song match and messy browser titles (1.97.0)
- Audit of lyric file selection: `LyricLibrary.Match` took the first file with score above the threshold, and the file list came from folder scan order. Two equal files therefore depended on scan order and the log did not say why a file won. `NameMatch.Score` gave 25 points for an artist name alone plus 10 and the extension bonus (35), above the threshold of 20, so a file for a different song by the same artist could be picked. `file.Contains(title)` let a short title match a longer different song title, and apostrophes became a word break (`Don't` became `don t`) instead of being ignored.
- Fix: `NameMatch.Evaluate` uses a deliberate order: exact artist and title, exact title, then title contained in track title. Case, spacing, punctuation, apostrophes, dashes and accents are ignored, and bracketed suffixes such as `(Official Video) [HD]` are removed. An artist-only file never matches. A contained title matches only when the extra track words are labels or the artist name, so `Hello` does not match `Hello Goodbye` and `Hello Goodbye` does not match `Hello`.
- Tie rule: a higher rank wins, then `.lrc` > `.srt` > `.vtt` > `.txt`, then deterministic file name order (case-insensitive, then full path). The runtime logs the chosen file and reason with `SafeLogInfo("Lyrics: song match ...")`, including tie count and runner-up; the F10 diagnostics report keeps these log lines. No random file is picked.
- New `SongMatchCheck`: offline cases for exact names, extra suffix, case/punctuation/apostrophe/dash differences, a longer different title in both directions, artist-only, two equally matching files in both creation orders, duplicate exact matches, `.lrc` over `.srt`, non-ASCII accented and Japanese titles, normalization, scoring and runtime log wiring. All cases pass. Report in `testout/song-match.txt`.
- Checks: the offline suite prints `3883 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## End of song and stopping music (1.96.0)
- Audit of the last line and the end of the track: `LineLife.ForLine` ended the last line at the default 3.4 s instead of its full `CueEnd` (up to 3.68 s), so the last phrase could start its fade before its cue span ended. A track that stopped while the last line was still being read raised `Pause` and froze the words forever. A closed player or empty title held the old words forever. A paused player restarted at 0:00 on the same song returned `Resume` with the old line and queue. `SurfacePainter.FadeOut` left the current line, placed line and pending line gate behind.
- Fix: the last line holds through `CueEnd`. `LyricConductor` detects a track end or the end of the last line (`TrackReachedEnd`), keeps the song clock finishing the last line hold (`Finishing`), then raises `Ended` and clears the song, line, queue and offset (`EndSong`). The runtime fades old words on the game clock and clears the ghost and Canvas words on `Ended`. Empty titles and a closed player hold for 1.5 s, then end the song; a pause during the last line still freezes the words. A paused restart at 0:00, a seamless loop and the same song after `Ended` all start clean from 0:00. `SurfacePainter.FadeOut` clears `_seenLine`, `_placedLine`, `_currentLine`, `_lineGate` and the page anchor.
- New `SongEndCheck`: last line hold and fade (18 / 18 phrases, fade starts 29.680 s at cue end, hide 30.880 s, cleared 30.889 s), stop during the last line (stopped 29.630 s, held 180 frames, cleared 30.833 s), lyrics shorter than track / instrumental outro (12 / 12 phrases, cleared 14.611 s and stayed zero through 30.0 s), and immediate repeat of the same song (15 / 15 phrases per play, zero counts before and after). All active counts return to zero in each case. Report in `testout/song-end.txt`. Conductor checks cover pause, early track end, closed player, paused restart, seamless loop and repeat after `Ended`.
- Hour soak after the last-line change: 30 songs, 990 phrases, 3588.3 s (59.8 min), 322950 frames at 90 fps, 58.17 MiB allocation delta, active counts zero. Report in `testout/hour-soak.txt`. Result: PASS.
- Checks: the offline suite prints `3866 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Steady frame cost and hour soak (1.95.0)
- Audit of the per-frame hot path (word windows, HUD line layout, fade updates and placement search): frame updates allocated about 39.8 KB over the full hour, but placement search allocated about 1 MB per phrase. The causes were a new string cache key for every letter measured in `FontWordBuilder.AdvanceWidth`, new candidate objects for every valid spot, new pick-reason strings for every valid spot, a new `PlacedWordShape` for every tested spot, and per-phrase temporary lists in `SurfaceSearch`. The HUD layout made a new plan and row list for every line update, the front phrase rebuilt sprites and text on every update, grade checks ran on unfiltered world data, sorting used lambda closures, and the occlusion and rescue lists had no fixed reuse.
- Fix: `FontWordBuilder` uses a typed `AdvanceKey` struct with a bounded cache (2048 entries); `WordQuery` reuses its measure objects, slot list, curve sample lists and shape; `WordCandidate` reuses its letter scores and pooled candidate records; `SurfaceSearch` reuses its spots, valid list, scratch query and static offset grids; `FormatPickReason` uses a shared builder with fixed-point number appends. `HudLineLayout` reuses its plan, rows and quad list. `SurfacePainter` caches the front phrase, scaled measures, hit delegates and HUD plans, uses static sort comparators, reuses the chorus list, and gates grade updates to idle time. `Cueing.PhrasePlan` caches full phrase text and last-word text, `WordQueue` carries a version number, and history lists are capped (`LineGate.MaxPending = 256`, `LyricConductor.MaxRememberedSongs = 256`, cached patch pool limit 16).
- New `HourSoakCheck`: a simulated 1-hour session of 30 songs (11 lines x 3 phrases each, 3588 s, 322920 frames at 90 fps) using the real placement, fade, retire, HUD docking and gap-fill code. Report in `testout/hour-soak.txt`: allocation delta after warmup 58.17 MiB (`61000800` bytes) with matched first and last 10-song blocks (`20333600` bytes each), frame updates `39840` bytes total, placement `58360560` bytes, setup/other `2600400` bytes; retained heap delta `416` bytes; active counts at end all zero; cached patch pool 5 of 16; 30 / 30 songs clean. Worst frame time is in the report; steady-song frame time does not grow.
- Checks: the offline suite prints `3847 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Look-around dock fade and latch (1.94.0)
- Audit of HUD docking: `DockNow` moved and shrank the same wall patch into the HUD. The old wall word did not fade in place, and the docked word did not fade in at the HUD. The occlusion latch and the docked branch already kept a docked word from returning to the wall, but `ReorderDocked` overwrote `HudSlot` on every update.
- Fix: `DockNow` now calls `CreateDockGhost` before it moves the live patch. The ghost copy stays at the old wall position and rotation and fades out there over the normal fade time (`FadeSeconds`, default 1.2 s), using the game clock and the shown-alpha retire rule. The ghost is outside the HUD board, the cue ledger and the word window, so it cannot duplicate a word or block a cue.
- The live docked copy moves straight to its fixed HUD slot with `DockProgress = 1`, starts at alpha 0, and fades in at the HUD over the normal shown-alpha step. It stays docked until the phrase is done and then fades and retires with its own line timing.
- Latch: the docked branch runs before any view or occlusion test. A docked word is latched for the rest of its phrase and never goes back to the wall when the player looks at it again or when occlusion clears. Over 35% hidden still uses the one-time `HudOcclusionLatch` decision and the same `DockNow` fade path.
- Fixed HUD pose: `HudSlot`, `HudRow`, `HudViewportX`, `HudViewportY` and `HudCapShare` are set once. `HudPose` keeps the word at the same 2.0 m HUD distance, at the same size, upright and facing the camera while the player looks around. `ReorderDocked` no longer changes a placed slot.
- New `LookAroundCheck`: a simulated 90 fps player turns away mid-phrase, looks back, turns away again and looks back while the phrase is still docked. It checks that the wall word fades in place, the phrase docks once and stays latched, the docked word keeps its HUD slot and pose, there is no early retire, no duplicate words, and counts return to zero at the end. Results: docked once at 0.50 s; wall ghost alive mid-fade and retired at 1.70 s after its normal 1.2 s fade; HUD word faded in and retired at 5.20 s; after counts surface 0, ghost 0, HUD 0. Report in `testout/look-around.txt`.
- Checks: the offline suite prints `3831 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## HUD line wrap and safe view margin (1.93.0)
- Audit of the docked HUD line and the gap-fill line: both went through `SurfacePainter.HudPose`. Each docked phrase was one world sign at a fixed 2.0 m distance, placed at `CentreLeftX = 0.26` and `SlotY(rank, count)`. It never wrapped into rows. Every phrase was shrunk as one block if it was wider than 42% of the view, so a long phrase became small instead of moving to a new row. The centred vertical stack was recomputed from the rank and count every frame, so all docked words shifted up or down when another word docked or retired. `CentreXFor` clamped only the left edge, with no explicit check of the right edge, top or bottom of the view.
- New `HudLineLayout` in Core wraps HUD words left to right inside a safe margin (`EdgeMarginX = 0.04`, `EdgeMarginY = 0.06`, word gap 0.35 cap, row gap 0.30 cap). A word that does not fit starts the next row at the left. Rows go top to bottom with a clear gap and never overlap.
- Shrink rule: only a single word wider than a whole row shrinks, and it takes its own row. Normal words keep the full 3% cap height. A 40-word line wraps without shrinking any word in a 16:9 view and uses more rows in a narrow view (0.60 aspect). A 28-letter word shrinks to fit one row and stays readable.
- Fixed placement: docked words stay where they are once placed. `PaintPatch` stores `HudPlaced`, `HudViewportX`, `HudViewportY` and `HudCapShare`. `AssignHudPlacement` appends only the new word to the layout; earlier docked words keep their fixed place. Gap-fill words use the same path and the same safe margin. All HUD words stay upright, face the camera at the same 2.0 m distance, and no two rows overlap and no two words overlap.
- New `HudLineCheck`: typical 9-word line, 40-word line in 16:9, 40 words in a narrow 0.60 view, one 28-letter word, mixed normal and long words, stable placement when more words dock, safe margins, row order, no overlap, and painter wiring. Report in `testout/hud-line.txt`.
- Checks: the offline suite prints `3813 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Long-song clock drift and sleep resume (1.92.0)
- The fallback clock uses real frame seconds: `Time.unscaledDeltaTime` when it is longer than `Time.deltaTime`, so a sleep or focus gap is seen even when Unity clamps its frame delta.
- Fix: an unclamped frame delta let a 0.5 s stall move song time 0.5 s at once, and a 30 s or 5 min sleep or focus gap moved the fallback clock by the whole gap. Song time now moves at most 0.1 s per frame. A stall is paid back smoothly over the next frames, with at most 1.0 s owed.
- Fix: a frame gap of 2.0 s or more is thrown away. The fallback clock stays where it was, or resyncs to the player position on the next fresh media report. It does not add the sleep length and does not dump a burst of old lines.
- Fix: a sleep gap could make the game clock jump past a word's `HideAt`, so the fade finished and the word retired at once. A word now retires only after its shown fade alpha reaches zero; after the hitch frame the fade catches up smoothly over the configured fade step.
- 10 minute simulation at 90 fps: steady frames drift 0.0000 s and end at 600.00 s. With a 0.5 s stall every 30 s (19 hitches), the largest step is 0.1000 s, the largest lag is 0.4111 s, each hitch catches up in 3 to 10 frames, and the clock ends on true time with no replay or skipped line.
- Sleep simulations: 30 s and 5 min gaps leave the fallback clock at the old place with no burst or old line replay. A moved player resyncs once to the player position; a player at the same place resumes where it was.
- New `LongSongCheck`: 8 minutes (480.8 s), 100 lines and 300 phrases at 90 fps. All 300 phrases are placed once and within one frame of the cue (worst delay 0.0099 s). Counts stay bounded and return to zero, and frame time shows no slowdown (first quarter mean 0.0132 ms, last quarter mean 0.0157 ms). Short summary in `testout/long-song.txt`.
- New `LongClockCheck` covers steady drift, hitches, 30 s and 5 min sleep gaps, resync or resume, fades across a gap and source wiring.
- Checks: the offline suite prints `3789 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Bad or missing files (1.89.0)
- Every file the mod reads or writes is safe when it is missing, empty, corrupt, has the wrong encoding, has a huge number or is read-only. The mod reads a good default, labels it as the default, writes one plain line to the error area or log once, and never throws or crashes the plugin.
- A corrupt or empty file is not silently overwritten. The mod copies it to `<name>.bad-<time>` and starts fresh, like the config backup. A read-only file is left in place and the mod says why.
- Files covered: `com.freebuff.liftofflyrics.cfg` / BepInEx config, `LyricOffsets.txt`, `Songs.txt`, `control\status.txt`, `control\commands\*.cmd`, the `lyrics` folder and cache, the `Music` folder and playlists, and the logs and reports. A partly bad offsets or songs file keeps its good lines.
- Bad values: an offset above 10.0 s is rejected, backed up and replaced by 0.0 s. Bad status numbers fall back to safe values. A command with broken characters, an unknown preset or a huge nudge is rejected and logged once. Old or invalid `.cmd` files are backed up and removed after 10 s.
- Control app: a missing, empty, corrupt, read-only or old `status.txt` shows a clear status in the app. It does not crash.
- New `ResilienceCheck` (58 checks): missing, empty, garbage bytes, wrong encoding, huge offset, read-only, corrupt `status.txt`, old `.cmd` file, Latin-1 fallback, UTF-8 BOM, `.bad-<time>` backup, atomic write, status, command, lyrics, cache, Music, playlist and log cases, plus wiring checks.
- Checks: the offline suite prints `3789 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Lyric clock edge cases (1.91.0)
- The lyric clock follows the Windows media session position, the local song file position or its own fallback clock. Pause, seek, restart and track change all use the same clock and word queue.
- Fix: a seek back inside the current line (for example 0.9 s back while playing) was treated as a coarse report and only glided the clock, so the old words stayed and the line did not cut. A real jump back more than 0.75 s now cuts at once. Coarse player reports that step back by less (about 0.6 s in the log) still glide and never jump.
- Fix: a seek back while paused used the 2.0 s play threshold, so a small seek back inside the same line did nothing. A paused player does not move, so any seek over 0.25 s now moves the words at once.
- Fix: a skipped line was put into the 1.5 s line gate with the current game time as its cue time, so a forward jump could replay old lines one after another. Each skipped line now keeps its real late time from the song clock, and lines more than 1.5 s late are dropped.
- Fix: pause now stops the line gate before a new line can start. The current line and song-time fades stay frozen while paused.
- Fix: a stale media session could set a new song at an extrapolated old position. A stale position is no longer believed; the new song starts at 0:00 on the fallback clock.
- Fix: StartNow called `Nudge` and saved its large temporary shift into `LyricOffsets.txt`. It now shifts the clock for this run only, so the saved per-song offset stays as set.
- Kept: the saved per-song offset and the LRC `[offset:]` header stay applied once after pause, resume, seek, restart and track change. Restart clears every placed phrase, HUD word, ghost and Canvas word, queues the first line once and does not duplicate it.
- New `ClockEdgeCheck` (59 checks): pause and resume; seek back inside a line while playing and paused; seek back before the first line; seek forward past several lines; restart from the beginning; track change; offset and header applied once; 1.5 s catch-up drop with no old replay; stale-session fallback clock; StartNow saved offset; and source wiring.
- Checks: the offline suite prints `3789 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Full-song soak (1.88.0)
- Audit of a whole song headless: 60 phrases of 3 words over 20 lines and 210.1 s (3.5 min) at 90 fps. The player walks, turns and stands still. The run uses the real surface search, phrase layout, line timing, word window, HUD docking and HUD gap fill code.
- Leak fix: after the last phrase retired, `SurfacePainter` could keep the last `_taken` spots, `_boxes`, `_wordShapes`, `_hudItems`, `_hudChain`, `_dockTargets` and `_lastPlacedPatch`. `Retire` now clears them when the last patch retires, and `UpdateDock` clears the HUD lists when there is no current line.
- New `SongSoakCheck` (18 checks): 60 phrases placed, 0 skipped, 0 duplicates, 0 cue misses (worst placement delay 0.010 s), 0 appear misses (worst appear delay 0.021 s). Max live at once 5 (peak live 3, peak fading 3), max taken spots 4, max painter patches 5, max cached objects 5 (cap 16), max HUD boxes 3, max timers 5. After the song: live 0, fading 0, taken 0, patches 0, HUD boxes 0, docked 0, timers 0; cached objects 5 (bounded pool).
- Report: `testout/soak.txt` prints phrases placed, max live at once, and counts before and after the song.
- Checks: the offline suite prints `3789 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Lyric file tolerances (1.87.0)
- Audit of the .lrc parser and phrase builder against real-world files: a UTF-8 BOM at the start of a `.txt` file made `LooksLikeLrc` fail, so a BOM LRC file with a `.txt` name was read as plain text and its timestamps became text. A BOM plain text file also kept the BOM on its first line. The `.lrc` parser already handled BOM, CRLF and mixed line endings, curly punctuation, accents, long words, 12-word lines and 1000-line files.
- Fix: `LrcParser.LooksLikeLrc` and `PlainText.Parse` now strip a leading BOM, so a BOM `.txt` file with LRC timestamps is sniffed as LRC and a BOM plain text file starts with clean text. No timestamped line with text is dropped.
- New `LyricToleranceCheck` (36 checks): BOM `.lrc`, BOM `.txt` sniffing and BOM plain text; CRLF, LF and CR mixed line endings; curly apostrophe, curly quotes and dash; accented letters; a 40-character word on its own; a 12-word line; and a 1000-line file. It also checks per-letter fit, line wrap left to right, the 40-character word and a 3-long-word phrase on the air panel, view fit and HUD width fit.
- Fit result: the 40-character word fits by per-letter fit and gets a valid air panel at 10.839 m of 10.839 m; the 3-long-word phrase fits the whole phrase on the air panel at 10.839 m of 10.839 m; both fit the HUD width limit; the 12-word line wraps left to right in 5 rows with no word past the row edge.
- Checks: the offline suite prints `3598 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Retire safety (1.86.0)
- Audit of 1.85.0: when the whole screen was full, `TryPlaceFallbackWord` called `RetireOldestForFallback` and removed the oldest live non-fading word at once to make room for the air panel. That broke the rule that no word may be removed before its own time and fade end. Other paths could also remove a live word early: docked old-line words were retired at the next line start, `DockNow` retired other docked words, `TrimDocked` retired the earliest docked word while live, and `RetireSoon` could shorten a word's fade.
- New 1.86.0 rule: no live word is removed before its own time and fade end. The air fallback no longer retires a live word. If every in-view spot is busy, the new phrase waits in the queue for the next free spot, or goes to the HUD through the 35% occlusion rule, or uses the oldest word's spot only after that word has fully faded and retired. `LineLife.CanRetire` is true only at or after `HideAt`. `RetirePatchWhenDue`, `TrimDocked` and `RetireSoon` keep the word's own `HideAt`; docked words fade out on their own timing.
- New 1.86.0 checks: `RetireSafetyCheck` checks `LineLife.CanRetire` before and at `HideAt`, the word window does not fade a live word in its own time, the old word is removed only after its fade ends (15.70 s), the air fallback has no `RetireOldestForFallback` and no `Retire(` call, and the painter uses `RetirePatchWhenDue` and `LineLife.CanRetire` on docked and window paths.
- New `SimulatedPlayerCheck`: 10 phrases of 3 words while the simulated player walks forward, turns, and stands still. Report in `testout/simulated-player.txt`: Distinct wall surfaces: 3; Distinct spots: 10; 1 air panel; distance at placement 6.90 m to 10.00 m; 1 phrase on the air panel; 3 rows below, 3 new columns, 4 fresh centres. Every spot is within 15 m and 60 deg, every phrase is on one surface, and rows follow the page rule.
- Checks: the offline suite prints `3562 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Phrase page movement (1.85.0)
- Audit of 1.84.0 while moving or turning: the painter checked only the previous phrase screen box, not the 15 m / 60 deg limit. After walking away, the old phrase could still be on screen and its anchor spots were rejected by range, then the close-spot filter could leave no wall hit and fall to the air panel instead of starting fresh at the new view centre. The page anchor had no readable-band limit, so rows could keep stacking down a wall until the floor or screen edge stopped them, low at the player's feet.
- New 1.85.0 rule: the previous phrase anchors the next one only while it is still in view, within the 15 m / 60 deg local limit and not in the face cone after the move. The next row must sit inside the readable band 1.5 m above and below the player's eye level. If the next row would fall below that band, a new column starts on the same wall at its top row near the view centre, with the same cap size, row height and 0.5 m gap. If no wall spot fits, the centre-first air panel is used. Rows never stack below the band. If the next row would sit above the band or the old phrase is out of range or out of view, the anchor is ignored and the next phrase starts fresh at the new view centre.
- 1.85.0 code: `PhrasePagePlacement` adds `ReadableBandMetres = 1.5`, `AnchorInReach`, `InReadableBand`, `BelowReadableBand`, `FollowMode` and `AddNewColumnSpots`. `SortFollowOn` keeps only new-column spots when the next row is below the band, and leaves the fresh scan alone when the anchor is ignored. `SurfacePainter.PageAnchorFor` uses `FollowMode` so an out-of-range, out-of-view or above-band anchor sends no anchor.
- New 1.85.0 checks (24 more, 3544 total): anchor ignored after walking beyond 15 m while the old phrase is still on screen; anchor ignored after a turn out of view; next row below the band starts a new column on the same wall at its top row (0.70 m); new column keeps the 0.5 m gap; no candidate row stacks below the band; a second new column also stays in the band; next row above the band starts fresh near eye level (1.70 m); no new-column wall spot falls to the centre-first air panel clear by 0.59 m; readable-band and wiring checks.
- Checks: the offline suite prints `3544 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Phrase page (1.84.0)
- Audit of 1.83.0 between phrases: phrase 1 was picked near the view centre and then phrase 2 was picked fresh with no link to phrase 1. `UpdateLineAnchor` ran only for single-word legacy pieces, not for phrase pages (`predefinedPage != null`), and `WordQuery.Anchor` was never set from the previous phrase. Phrase 2 used the 1.83.0 spacing order (focus surface first, nearest free spot, cleaner wall) but could still land on another wall or far across the view, for example when a grid spot on a side wall was nearer the view centre than the next free spot below phrase 1. So consecutive phrases could look scattered instead of rows of a lyric page.
- New 1.84.0 rule: while the previous phrase is still in view, the next phrase is placed near it on the same surface as one row below at the same left edge, with the 0.5 m line gap and the same cap size and row height. The row step is the full row box plus the 0.5 m gap. If the wall fits the next phrase, the left edge is the same as the line above; if it does not, the nearest free spot that keeps the phrase close to the previous one is tried (for example beside or above it, or a shifted row), still with the 0.5 m gap and no overlap. If no wall spot stays close, no wall hit is used and the painter takes the centre-first air panel. A turn that puts the previous phrase out of view clears the page anchor and starts fresh at the new view centre with the 1.83.0 scan. A retired phrase never anchors the next one.
- 1.84.0 code: new `PhrasePagePlacement` and `PhrasePageAnchor` in `src/LiftoffLyrics.Core/PhrasePagePlacement.cs` hold the row pitch, left edge, cap size, nearby fallback offsets and close radius. `WordQuery.PageAnchor` carries the anchor. `SurfaceSearch` adds the page row and nearby spots first; `LocalPlacement.SortWordCandidates` still runs, then `PhrasePagePlacement.SortFollowOn` puts the planned page spots first or keeps only close spots. The painter builds the anchor after each phrase placement, gives it to the scan only while the previous phrase screen box is still in view, skips the old line-spot lock and prediction while following on, and clears the anchor on retire and reset.
- Kept rules: phrases are 3 or 1 words on one surface row or one air panel; words never move once placed; the whole phrase faces the player, upright and left to right; no overlap with live or fading words; the 0.5 m line gap; freed spot reuse after full fade; the 15 m / 60 deg local limit; the 35% HUD rule; and the 1.83.0 same-surface, cleaner-wall and fading-phrase rules.
- New `PhrasePageCheck` (20 checks): row pitch and on-screen rule; phrase 2 stays on the same wall one row below phrase 1; same left edge and same cap size when it fits (3.68 m vs 3.49 m phrase widths, 0.000 m left shift, 0.400 m cap); rows never overlap and keep the 0.500 m gap; a turn away puts the old box out of view and starts fresh at the new centre (0.0 deg on the back wall); a blocked row takes the nearest close spot on the wall; no room on the wall falls to the centre-first air panel clear by 0.79 m; scan and painter wiring.
- Checks: the offline suite prints `3520 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Phrase spacing (1.83.0)
- Audit of 1.82.0 between phrases: a fading patch stays in `_patches` until its 1.2 s fade ends and `Retire` removes it. `_taken` holds every patch position, `CollectBoxes` adds every patch screen box and word shape, and `WordPlacement` / `FallbackPlacement` reject a new word that overlaps one or is closer than the 0.5 m line gap. So the normal path did not draw a new phrase over a fading phrase. The gaps were: `SurfaceSearch.VectorHit` threw away a surface sample when its centre point was held, so it could drop a wall before trying its next free spot; free spots sorted only by global view angle and distance, with no same-wall next-spot preference; the spot grid did not leave room for sideways cap growth, so the free spot beside a busy phrase could be missed; two equal-distance walls were not ranked by how many visible words they already held; and a repeated phrase could reuse a cached scan for up to 0.5 s, so the old spot was refused and the painter could fall back instead of scanning the same wall again. If every slot in the screen was full, the air fallback retired the oldest live non-fading piece to make room; it never retired a fading piece and never overlapped one.
- 1.83.0 spacing rules: a new phrase picks the nearest free spot to the view centre that does not overlap a live or fading word and keeps the 0.5 m line gap (`SurfaceGuard.BetweenWordsGapMetres`) from it. The nearest surface sample to the view centre is the focus surface: if its centre spot is busy, the next nearest free spot on that same surface is tried before another surface; a farther surface is used only when the focus surface has no free spot. Two surfaces within 10 percent or 0.5 m count as about the same distance; the one with fewer visible words on it wins, so the cleaner wall beats a cluttered wall. A spot is held while its word is live or fading, and is free again only after the word has fully faded and retired. Words never move once placed.
- 1.83.0 code: `LocalPlacement.AboutSameDistance`, `LocalPlacement.WordsOn` (counts each visible phrase as its cue word count) and `LocalPlacement.SortWordCandidates` hold the new order. `SurfaceSearch` keeps a taken surface sample in word mode so its offset spots can find the next free spot on the same wall; the spot grid steps by one word plus the 0.5 m gap, with an extra 1.25x step for sideways cap growth. `PlacedWordShape.WordCount` carries the cue word count, `ShapeFor` fills it, and the painter invalidates the scan schedule after each placement and on `Retire` so a freed spot and a repeated phrase scan fresh. `TryPlaceFallbackWord` still passes all live and fading boxes and word shapes to the centre-first air panel search; air panels never overlap one.
- Unchanged: phrases are 3 or 1 words on one surface row or one air panel, same cap size and baseline, left to right, small gap, face the player, upright, 15 m / 60 deg local limit, 35% occlusion HUD rule, and words stay fixed once placed.
- New `PhraseSpacingCheck`: same-distance rule and word counts; a new phrase while the old phrase fades stays clear by 0.73 m; the exact fading spot is rejected; spot reuse after full fade returns to the same spot; the next free spot on the same near wall beats a farther wall whose free spot is nearer the view centre (34.1 deg vs 10.8 deg); the cleaner of two equal-distance walls beats the wall with 3 old words while the crowded wall still has a free spot; a new air phrase keeps 0.5 m and no screen overlap from a fading air phrase; painter and fallback wiring checks.
- Checks: the offline suite prints `3500 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Phrase placement (1.82.0)
- Audit of 1.81.0: `UpdateCore` called `TryPlaceWholeWord` with one word and advanced the queue by 1. `CueSheet` knew the cue group, but each word ran its own scan and `WordQuery.Anchor` was never set from `_lineAnchor`, so word 2 and word 3 did not continue the first row. Each word was fitted alone (width of one word), took its own nearest free surface or fallback air slot, got its own cap height from that distance (`LetterHeight.At`), and called fallback one word at a time. So a 3-word cue could land on different walls, different distances or sizes, with one word split around a pillar or on another air panel.
- Change 1.82.0: `PhrasePlacement.CueCount` reads the cue group at the cursor (3 words default, 1 for the last word or a 1-word cue; never across lines), `PhrasePlacement.Text` joins them with one space, and `PhrasePlacement.Page` makes one one-row page. The scan query uses the full phrase text and `AllowSplit = phraseCount <= 1`, so only a surface that fits the whole phrase at one cap height is chosen; the narrow wall is skipped and the next nearest spot that fits wins. `TryPlaceWholeWord` lays the whole `page.Rows[0]` row in one `LetterRow`, registers all letters, adds one patch and advances the queue by the whole group. One mesh gives the same surface, same row, same cap size, same baseline, left-to-right order and one small font-space gap. The gap is checked against the 0.5 m line gap in `WordPlacement` and the air fallback.
- Whole phrase air fallback: when no wall fits, `TryPlaceFallbackWord` passes the full phrase text and page to one `FallbackPlacement.NearPlayer` panel. The painter no longer passes a previous box there, so the panel nearest the view centre is tried first; all 3 words sit whole on that one panel. No runtime phrase split across walls. Words stay fixed once placed; the phrase is chosen before its first cue time; groups of 3 or 1, face the player, upright, the 15 m / 60 deg local limit and the 35% occlusion HUD rule are unchanged.
- New `PhrasePlacementCheck`: 3-word and 1-word cue groups; one surface row and one-row page; same cap size and baseline; left-to-right order; small gap under 0.5 m; narrow near wall skipped for the next wider wall with a whole-phrase fit; a split across walls does not happen; an empty room falls back to one centre-first air panel with all 3 words; painter wiring checks for phrase grouping, split refusal, whole-phrase fallback and the gap rule.
- Checks: the offline suite prints `3482 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Local placement (1.81.0)
- Audit of 1.80.0 placement: `SurfaceSearch.Collect` cast forward, 15 reference look rays and up to 96 view-grid rays. In word mode it kept up to 20 hits and expanded each hit into a 5x5 local grid of test spots (125 per hit). `WordPlacement.Evaluate` enforced surface type, floor pitch, distance (default 200 m; presets 80/200/300), face 1.5 m / 40 deg, 4 m line area, wall fit, upright, curve, word gap 0.5 m, screen fit, overlap, readable cap share and letter visibility. It had no local distance cap or view-centre cap, and sorted by score and distance, not by view centre. If no hit was found, or after a 0.45 s wait, the runtime called `CollectRescue`: a fan to `max(300, MaxDistance)` = 300 m that skipped the line area, anchor and ghost checks and marked hits `Rescue`. If still no spot, `TryPlaceFallbackWord` used `FallbackPlacement.NearPlayer`: a camera-facing air panel at 8 m (then 5 / 3 / 2.2 / 1.2 / 0.8 m if blocked) with a 12x8 slot grid across the whole view, old order starting at left-bottom slot 0. So later words could land on walls up to 300 m away, side walls near the screen edge, or air panels around the view.
- Words stayed in the world: the patch root was set only at placement and never moved; words remained in `_patches` until their line time, fade or window limit ended. `_taken` held each patch point, including fading patches, until `Retire`. While nearby spots filled, later words were pushed farther away, to the rescue wall, or to the air fallback.
- 1.81.0 local rules: word scan capped at 15 m (`LocalPlacement.MaxDistanceMetres`) or the lower user setting, and 60 deg from the view axis (`LineSpotRules.MaxViewAngleDegrees`). Word mode keeps at most 5 sample hits nearest the view (`LocalPlacement.MaxNearbySurfaces`) and at most 2 samples per collider. Valid candidates sort by nearest the centre of view (smallest view angle), then distance, then score; planned line continuation spots stay first. Runtime no longer calls `CollectRescue`; far rescue stays only as a legacy helper for the old calm placement test. Air fallback tries the centre slot first, then outward, and still prefers right of the previous piece when the view angle ties. Free spots are reused after fade: live and fading words block their 1.2 m spot until `Retire`, then the spot is free again. Planned line continuation spots sit 0.5 m apart by row pitch and are not blocked by the 1.2 m hold radius.
- Unchanged: words never move once placed, groups of 3 or 1, face the player, upright, reading rules, surface rules, overlap/gap rules and the 35% occlusion HUD rule.
- New `LocalPlacementCheck`: 15 m and 60 deg limits; nearest-centre spot wins over side wall; all candidates sorted by view angle; live/fading spot blocked and freed spot reused before a farther one; two live words never share a spot; wall behind, 63.4 deg off view and 60 m wall rejected; real painter wiring has no runtime rescue, uses `LocalPlacement.Reach`, and removes a taken spot only at `Retire`.
- Checks: the offline suite prints `3458 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Music sources proof (1.80.0)
- One song now gets the same clean artist, song title, song key, lyric lookup and per-song offset from every music source: YouTube in Chrome (window title and media session), YouTube Music, Spotify and local music files. The key is `artist|song`, for example `rick astley|never gonna give you up`.
- Trace: YouTube in Chrome uses the browser tab `Artist - Song - YouTube` or the media session title `Artist - Song (Official Video) (4K Remaster)`; the channel `Artist - Topic` or `artistVEVO` is cleaned to the artist. YouTube Music and Spotify use the song-first `Song - Artist` title; a trailing `| Spotify` is dropped, and the source label decides the order when the player gives no artist. A local file `Artist - Song.mp3` is split the same way before play.
- Fix: `TitleClean.Key` now uses `TitleClean.ArtistAndTitle`, so a raw media title and the clean pair give the same key for `LyricOffsets.txt`. `LyricConductor` stores the clean artist and title, and uses the source label to tell song-first from artist-first. `TitleClean.RemoveEmoji` keeps `|` and `~` as separators, so `Song - Artist | Spotify` drops the site name. Before this round the YouTube media session key included the artist twice and the Spotify key kept `spotify` in the artist, so lyrics and offsets could miss for the same song.
- New `MusicSourceCheck`: realistic titles for all four sources, same lyric file and lrclib URL, one saved offset applied once on repeated polls, nudge saved under the clean key from a raw title, source switch for the same song, and two open players (Chrome + Spotify) staying on one source for 12, 10 and 8 polls without flipping.
- Checks: the offline suite prints `3458 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Stage cost re-measure (1.78.0)
- Re-ran the five 1.71.0 stage cost checks after the 1.70.0 to 1.77.0 changes. All stay under their 1.71.0 targets. Numbers are from the cloud test machine:
  - Occlusion grid (12 undecided words x 24 rays): median 0.0242 ms, p99 0.0422 ms; target 0.30 ms p99. 1.71.0: 0.042 / 0.059 ms.
  - HUD gap fill (12 words, gap present): median 0.0004 ms, p99 0.0032 ms; target 0.05 ms p99. 1.71.0: 0.0003 / 0.0030 ms.
  - Bridge command poll (4 Hz, empty commands folder): median 0.0048 ms, p99 0.0147 ms, 672 B per poll; target 0.05 ms p99 and 2048 B. 1.71.0: 0.0049 / 0.0162 ms, 672 B.
  - Status formatting (reusable builder): median 0.0053 ms, p99 0.0126 ms, 1584 B; target 0.05 ms p99 and 2048 B. 1.71.0: 0.0061 / 0.0136 ms, 1584 B.
  - Bridge status tick (fresh status + format + queue): median 0.0116 ms, p99 0.1928 ms, 2456 B per poll; target 0.05 ms median, 0.30 ms p99 and 4096 B. 1.71.0: 0.0119 / 0.0754 ms, 2456 B.
- New checks:
  - Diagnostics report text (8 rule lines): median 0.0040 ms, p99 0.0111 ms, 3584 B; target 0.05 ms p99 and 4096 B. The report is only built and written on F10, Numpad Enter or an app self-test request, never per frame or per poll.
  - Media session picker (4 sessions, 2 playing): median 0.0005 ms, p99 0.0007 ms, 0 B; target 0.05 ms p99 and 2048 B. Before this round it was 0.0430 ms median, 0.0954 ms p99 and 9952 B per call; the picker now caches each song key by artist and title. The chosen session and last session are the same.
- Equivalence tests: the report text matches the slow reference on varied inputs; the picker matches the slow reference on 300 varied sequences.
- Checks: the offline suite prints `3413 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Rule audit (1.77.0)
- Audited the ten standing rules against the code. `docs/RULES-AUDIT.md` lists PASS or GAP for each rule with the file and function that proves it.
- One gap was found: the F2 window showed the palette twice, as `Palette` on the Look tab and `Current palette` on the Words tab. The duplicate line was removed from the Words tab. No placement, timing, visual or control protocol changes.
- Checks: the offline suite prints `3406 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Installer safety (1.76.0)
- Before copying, `INSTALL.bat` and `Install.ps1` copy the existing `BepInEx\plugins\LiftoffLyrics` folder to `BepInEx\LiftoffLyrics-backup-<date>` (for example `LiftoffLyrics-backup-20261217-134530`). If that name exists, the installer adds `-2`, `-3` and so on. The backup keeps the full old plugin folder, including `Music`, `lyrics`, `LyricOffsets.txt`, `logs` and `control`.
- Protected paths are never deleted or overwritten: `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs`, `control` (including `old-timing-notice.txt`) and `BepInEx\config`. The sample `lyrics\example.lrc` is added only to an empty setup. The installer reports `Kept folders` at the end.
- Old leftovers are harmless. Old root files in `BepInEx\plugins` (`LiftoffLyrics.dll`, `SourceCheck.exe`, `LiftoffLyricsControl.exe`, `MediaWatcher.ps1`, `ArchivoBlack-Regular.ttf`, `NeonGlyphs.txt`) are copied to the backup, recorded in the manifest and removed. New files are copied to a `.new` file, the old file is removed, then the new file is moved into place. The installer reads every file back, compares its SHA-256 with the zip, and checks that the installed DLL and app versions match the package version.
- The end report lists `Files copied`, `Backup folder`, `Kept folders` and, when old root files were found, `Old leftovers`.
- `Verify.bat` and `Verify.ps1` check that all six plugin files exist in `BepInEx\plugins\LiftoffLyrics`, that old root files are gone, and that the installed DLL and control app versions match the package version. `Verify.ps1` exits with code 1 on any failure; `Verify.bat` shows the failure and returns code 1. Run `Verify.bat` from the unzipped package folder so it can read the package DLL and app versions.
- Checks: offline tests cover the backup folder name and suffix, protected paths, version normalization, installer and verifier script text, batch error handling and a PowerShell bracket/quote lint for `Install.ps1`, `Verify.ps1`, `Uninstall.ps1` and `FindGame.ps1`. The suite prints `3405 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Diagnostics report (1.75.0)
- F10 now adds eight short standing-rule lines below the eleven placement cases: word groups of 3 or 1, words fixed once placed, facing the player, walls and air placement, occlusion over 35% docks to the HUD, HUD gap fill with no gaps, timing source and current offset, and control bridge status file readable. Each line ends with `PASS`, `FAIL` or `SKIPPED`. A check says `PASS` only when it was measured in this run; otherwise it says `SKIPPED` with the reason.
- The F10 selftest log (`logs\selftest-<time>.txt`) carries the same rule lines and their summary.
- F10 also writes one short `logs\report.txt` with the version, song, source, last error and the same rule lines. Numpad Enter on the F10 screen updates it. The control app `Debug` tab has `Show report` and `Open report` buttons for this file.
- No placement, timing, visual or control protocol changes. Protocol 1 stays the same.
- Checks: offline tests cover the rule lines, PASS/FAIL/SKIPPED wording, skipped reasons, the report text and one-file overwrite, the control status read, and the F10/control-app wiring. The suite prints `3390 checks, 0 failed.` The control app self-check prints `22 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Music sources (1.74.0)
- Media session selection: when more than one player reports to Windows, the playing player beats a paused one. If two players still play, the player already used for the current song wins, then the last player used. Two open players no longer swap the song back and forth. The watcher script uses the same rule.
- Source labels: the watcher and mod now report short labels: `YouTube (Chrome)`, `YouTube Music`, `Spotify` and `Local file`. The browser site comes only from a matching browser window title; when no site is known, the label stays `Chrome` and does not guess YouTube. The real song title comes from Windows or the window title; a source label never becomes a song title.
- Status file and control app: `source` carries the short label and `source_detail` is short, such as `media session, position live` or `window title, own clock`. The control app shows `Source: YouTube (Chrome) (media session, position live)`.
- Local files: a local track reports its real file playback position through the shared `LocalPlayback` helper. The rate rule matches 1.67.0: a valid rate is kept, a missing or bad rate is 1x, and the position stops at the file length. A leading track number such as `01 - ` is not part of the artist.
- No placement, timing offset or control protocol changes. Protocol 1 stays the same.
- Checks: offline tests cover multiple sessions, paused vs playing, same-song preference, no flip-flop when a player resumes, source labels for YouTube in Chrome, YouTube Music, Spotify and local files, no guessed title, local file position and rate, and watcher source guards. The suite prints `3367 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Control app hardening (1.73.0)
- The desktop control app now finds the plugin folder when `LiftoffLyricsControl.exe` sits in `BepInEx\plugins\LiftoffLyrics`, in the game folder, in `BepInEx`, in `plugins`, or somewhere else near the game. It also checks the Steam registry and `libraryfolders.vdf` for the Liftoff: Micro Drones folder. Paths with spaces and non-ASCII characters work. `--plugin <folder>` chooses a folder by hand.
- If the plugin folder is missing, the app shows `Plugin folder not found` and one short line. If the game is running but `control\status.txt` does not exist yet, it shows `Game running - waiting for status` instead of `Game not running`.
- Status reads now use a shared reader. It opens `status.txt` with read, write and delete sharing, so the mod can replace the file at the same time. A busy, half-written, stale or bad file changes nothing and never crashes the app. A bad number or time in a status file is clamped or ignored.
- The app catches startup and UI exceptions and shows one short one-line message in the footer or an error box instead of crashing. Footer and status labels keep `&` in song and artist names.
- High-DPI layout: the app declares DPI awareness, scales its layout at 96 DPI, fits the window inside the screen working area and adds scroll bars if the window is larger than the screen. This covers 125%, 150% and 200% scaling and small screens.
- New self-check: `LiftoffLyricsControl.exe --selftest` runs 19 checks without opening a window and prints PASS or FAIL lines. The offline suite runs the same `ControlAppSelfCheck` in temporary folders on Linux or Windows, so paths, Steam library parsing, status reads and one-line errors are checked without a Windows PC.
- The installer copies all six plugin files including `LiftoffLyricsControl.exe`; `Verify.ps1` now reports the control app; `START-HERE.txt` names the six files and the control app.
- Checks: offline tests cover the app self-check (plugin folder discovery with spaces and non-ASCII text, explicit folder, missing folder message, Steam `libraryfolders.vdf` parsing, missing/valid/half-written/stale/bad status reads), source guards for startup and status exceptions, high-DPI scaling, installer files and `START-HERE`. The suite prints `3319 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Timing edge cases (1.72.0)
- Extra intros: when the first lyric cue is well into the song, no line shows for the instrumental intro. The first line turns current at its normal lead time, its cues are not queued before the first cue time, and its alpha is zero until the first cue. A song change or a seek back to the start carries no old lines or old words.
- Starting or scrubbing partway: a new song, a seek while playing or paused, a resume, a late lyric file, a manual file choice or a map change starts the word window at the real playback position. Every cue already gone by the usual 1.2 s late limit is skipped silently, so the HUD does not fill with old words and the first line placed is due now or next. The line gate's catch-up rule is unchanged.
- Missing verses: in a gap between cues (SRT end times or a long LRC gap) the word queue is cleared even when the old line is still the last started line. The last line stays sensible, does not repeat, and fades by the standing line rule; when cues resume the next lines place normally. A lyric file shorter than the song leaves nothing queued or stuck after its last cue.
- No song is hardcoded. The timing uses only the lyric file times and the real playback position.
- Checks: offline tests cover the long intro and old-word clearing, start and scrub partway (playing, paused, late delivery, direct queue limits), SRT and LRC gaps, a lyric file shorter than the song, the 1.5 s catch-up rule, and source wiring for the conductor, queue, painter and runtime. The suite prints `3284 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Smooth spawn cost check (1.71.0)
- No visible behaviour, placement, timing, control app protocol or 1.70.0 error message changes.
- Budgets are targets measured on the cloud test machine, not guesses about the player's PC:
  - Occlusion grid (12 undecided words x 24 rays, when the 0.15 s check runs): median 0.042 ms, p99 0.059 ms; target 0.30 ms p99.
  - HUD gap fill (12 words, gap present): median 0.0003 ms, p99 0.0030 ms; target 0.05 ms p99.
  - Bridge command poll (4 Hz, empty commands folder): median 0.0049 ms, p99 0.0162 ms, 672 B/poll; target 0.05 ms p99 and 2048 B.
  - Status formatting (reusable builder): median 0.0061 ms, p99 0.0136 ms, 1584 B; target 0.05 ms p99 and 2048 B.
  - Bridge status tick (fresh status + format + queue): median 0.0119 ms, p99 0.0754 ms, 2456 B/poll; target 0.05 ms median, 0.30 ms p99 and 4096 B.
- Before this round the bridge status tick on the game thread took 1.36 ms median and 4.38 ms p99, with 12.5 KB of allocations per poll, because it synced the file to disk and made a temp string for each field. Now the status text uses one reusable builder and a background writer; the file content and atomic replace are the same.
- The occlusion and HUD gap-fill code still gives the same decisions as the slow full reference; the suite compares both on generated cases.
- Checks: `3218 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Clear error messages (1.70.0)
- The hint line now shows at the bottom of the view. When a control cannot do its job, the message names the control and the real reason, for example `numpad 1: no lyrics found for this song` or `numpad 1: game not in a level`.
- The same line shows one short message when the lyric file is missing (`no lyric file in the lyrics folder`), when the song has no lyrics (`no lyrics found for this song`), or when the media watcher cannot start (`media watcher could not start: <reason>`).
- The desktop app shows a short status message and the last error in one line in its status area. `control\status.txt` has two new optional keys, `last_error` and `status_message`. Protocol 1, all existing keys and commands, placement, timing and the 1.69.0 app controls are unchanged.
- Checks: `3205 checks, 0 failed.` Plugin build: 0 warnings, 0 errors; app build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Desktop control app (1.69.0)
- Double-click `<game folder>\BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe` to open the control window outside the game. It uses the built-in .NET Framework 4.7.2 (part of Windows 10 and 11), so no extra install is needed.
- It opens with the game closed and shows `Game not running`. With the game open it shows live status: version, current song and source (YouTube (Chrome), YouTube Music, Spotify, local file), playback time, current lyric line, and whether the watcher is running and listening is on.
- The tabs group the controls in plain words: `Song` (previous/next, play/pause, next playlist, start/stop listening, lyric timing `-1.0 s`/`-0.1 s`/`+0.1 s`/`+1.0 s`, `Save offset for this recording`, `Reset to 0.0 s`, next line colour), `Look` (look quality, backing plate, shadow, tube thickness, glow strength, word size presets Small/Medium/Large), `Words & HUD` (word height, max visible words, max distance, fade out, HUD docking, occlusion docking), and `Debug` (diagnostic panel, placement overlay, ghost line, placement self-test). Defaults are printed in the labels.
- The app and mod talk only through files in `<game folder>\BepInEx\plugins\LiftoffLyrics\control\`: the app writes one `.cmd` file at a time under `control\commands\`, the plugin polls four times a second, applies it once and deletes it, and writes `control\status.txt` as a whole file. Missing or half-written files are ignored and the current state stays. The BepInEx config, the F2 window and the number pad menu still work as before.
- New settings `HUD docking` and `Occlusion HUD docking (over 35% hidden)` in `2 - Placement`, both on by default; the F2 window has matching switches. All earlier rules stay: LED-only 3D words, groups of 3 (or 1), words fixed once placed, face the player, walls and air, 35% occlusion HUD docking with no HUD gaps, smooth spawn. Lyric timing from 1.67.0 is unchanged.
- Checks: `3189 checks, 0 failed.` Plugin build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## HUD docking and occlusion (1.68.0)
- A word docks to the HUD only when more than 35% of its text box is hidden. Exactly 35% stays in the world.
- The occlusion check samples a 6 by 4 grid over the word's real text box at its own position, rotation, width and height. It casts from the camera to each sample, ignores UI layers, and stops 25 cm before the text so the wall behind the word is not counted.
- When a word docks, every active word between it and the last HUD word follows in lyric order. A word placed later inside the HUD span docks at once. Gap fill runs after every docking and every word placement, so the HUD word list has no gaps.
- The occlusion decision is latched once for the life of a word. The word never moves after it is placed, so it cannot flicker between the world and the HUD.
- All earlier rules stay: LED-only 3D words, groups of 3 (or 1), words fixed once placed, face the player, walls and air, gap-free HUD, smooth spawn. Lyric timing from 1.67.0 is unchanged.
- Checks: 3138 checks, 0 failed. Plugin build: 0 warnings, 0 errors. See `CHANGELOG.md`.

## Lyric timing (1.67.0)
- The mod starts `MediaWatcher.ps1` beside the direct Windows media read. For YouTube and other browsers its fresh playback position is used for the song, even when the direct read only names the song or gives no usable position. The player's playback rate is kept between polls.
- Timing offset is saved per song in `BepInEx\plugins\LiftoffLyrics\LyricOffsets.txt`. The default is `0.0 s` (no guessed value). Keys: `Numpad 7` = 0.1 s earlier, `Numpad 8` = 0.1 s later, `Numpad 9` = reset to 0.0 s.
- In game, press `F2` and open the `Song` tab in the control window. The `Lyric timing (this recording)` row has `-1.0 s`, `-0.1 s`, `+0.1 s`, `+1.0 s`, `Save offset for this recording` and `Reset to 0.0 s`. The status line says whether the offset is the default, saved, or not saved yet. Positive = words later; negative = earlier.

`UNINSTALL.bat` puts the backup back. Both scripts stop if `winhttp.dll` or
`BepInEx\core` is missing.

## Music
- The mod reads the Windows media session, so a YouTube tab, Spotify, VLC or any player
  that reports to Windows is enough.
- It can also play files from the `Song folder` (default `BepInEx/plugins/LiftoffLyrics/Music`). Put a matching `.lrc` beside each song or in the `Lyrics folder` (default `lyrics`). `.m3u` and `.m3u8` files become playlists. To keep songs and lyrics in one folder, set both folder settings to the same folder.
- Music never starts by itself when the game loads. Press `Numpad -` or use the menu.
- Lyrics come from a local `.lrc` file, or from the online services (LRCLIB, lrcmux and lyrics.ovh) when no file fits.

## Style
LED is the default word style: a flat panel of small lit dots with a frame. `Numpad 4` or `F6`
steps through Neon, Channel, LED, Block, Metal and Off; hold Shift with it to step the line colour. Words are built from the outline font,
not from a text mesh, and glyph meshes are cached per character.
A word is capped at 12000 triangles. A long word is first rebuilt at a lower detail level
and a coarser curve, so its last letters are not cut off. Counters stay open in every style. A wall word uses Close, Mid or Far detail from
the camera distance and its share of the view height. All levels use the same outline,
size and place. A small word leaves the full Close mesh past 10 m, and the level changes
only while the word is fading, so it never pops. One glyph mesh is kept per letter and
reused, and only one word mesh builds per frame.

The seven stage costs (`scan surfaces`, `score letters`, `place a word`, `build a mesh`,
`paint`, `prediction`, `overlay`) show average, worst and p99 on `F9` and in
`logs\stage-costs.txt` and the `F7` report. The whole mod must stay under 0.5 ms average
and 1.0 ms worst; a stage over budget is named on the budget line. Closed song picker
and F10 self-test cost nothing and are measured on the `Closed UI` line.

## Song and lyric folders (1.66.0)
- New `Song folder` setting in section `7 - Lyrics`, default `Music`. `Lyrics folder` is unchanged, default `lyrics`. Both take a folder name under the plugin folder or a full path, such as `D:\LiftoffLyrics\songs`.
- To keep songs and lyrics in one folder, set `Song folder` and `Lyrics folder` to the same folder. Lyrics beside the song files are found too.
- The lookup cache follows the `Lyrics folder` by default unless `Cache folder` is set to its own folder. Empty or bad folder values fall back to the defaults with one note in the log.
- A newer install keeps existing songs and lyrics. The zip has no `Music` or `lyrics` files, and `INSTALL.bat` reports how many files it kept.
- Checks: default `Music` and `lyrics`; custom relative and full paths; one shared folder scanned once; separate folders and lyrics beside songs found; installer keeps existing files. The offline suite prints `3066 checks, 0 failed.` See `CHANGELOG.md`.

## Smooth under hitches (1.65.0)
- Every frame step is clamped to at most 0.5 s. A step over 0.1 s is treated as a hitch: the line fade and the word fade pause for that frame.
- Fade and word timing use the real time since the cue. The shown fade progress moves by the configured fade step, capped at 1/3 of alpha per frame at very low frame rates (1.128.0). One isolated hitch frame over 0.1 s holds the fade; sustained low frame rates do not freeze. Fade-out uses the active fade-out span (1.2 s default), not the fade-in limit.
- The placed line stays put, so a hitch causes no line movement or snap.
- Checks at 90, 72 and 60 fps, at 20, 15, 10 and 5 fps, and with a forced 0.4 s hitch in the middle of a word fade: the fade reaches full, stays under the low-fps cap, keeps position change at 0.000000 m and fades out on time.
- The offline suite prints `3044 checks, 0 failed.` See `CHANGELOG.md`.

## Catch up (1.64.0)
- The queue no longer lets a line wait 35 s. If the oldest waiting line is more than 1.5 s behind its cue, it is dropped and the queue moves to the next waiting line until the oldest is within 1.5 s.
- Only stale lines are dropped. The line that is currently due is never dropped.
- `Line catch up (s)` in section `3 - Timing` sets the limit from 0.5 to 3.0 s. The default is 1.5 s.
- Re-run of the 4 minute dense soak at 90 fps: 21600 frames, 350 lines, 294 started, 56 stale lines dropped, longest queue wait 1.500 s, 0 spot changes, 0 overlap frames, 0 frames with more than one line fading in, worst frame 0.1076 ms (budget 0.5 ms).
- The F10 self-test file still lists spot changes, overlap frames, dropped lines, worst frame and longest queue wait, and now prints the catch up limit.
- `docs/SMOOTH-SPAWN.md` explains the catch up rule in plain words. The offline suite prints `3031 checks, 0 failed.` See `CHANGELOG.md`.

## Calm arrival (1.63.0)
- Each word fades in over 0.12 s starting when the word is sung. Words appear in place in order and never pop on.
- No more than one new line starts every 0.6 s. Faster-cued lines wait in order in the queue and none are dropped.
- A full 4 minute song at 90 fps with a dense sheet (350 lines cued every 0.5 s) starts every line: longest queue wait 34.900 s, 0 frames with more than one line fading in, worst frame 0.0949 ms (budget 0.5 ms).
- The F10 self-test file lists spot changes, overlap frames, dropped lines, worst frame and longest queue wait.
- `docs/SMOOTH-SPAWN.md` explains the spot rules, reject list, fade times and queue limit in plain words. The offline suite prints `3023 checks, 0 failed.` See `CHANGELOG.md`.

## Smooth line takeover (1.62.0)
- A new line never appears on top of the line that is fading out. The fading line's rectangle is a blocked area for the new line's spot pick.
- If no clean spot exists, the old line fades out faster over 0.35 s so the new line can take its place. The new line is never dropped and never shrinks.
- The line anchor stays smooth when you turn fast: the spot is chosen once and the line stays put while you turn. Only the next line uses your new view.
- Wrap parts of the same line share one smooth fade-in. The second part never pops in later than 0.05 s after the first.
- Measured on the final run: 30 s soak at 90 fps, 600 line spawns, 600 placed, 0 spot changes, 0 overlap frames, 0 dropped lines; worst frame 0.0066 ms. The offline suite prints `3013 checks, 0 failed.` See `CHANGELOG.md`.

## Smooth spawn (1.61.0)
- One line, one spot: the spot is picked once when the line becomes due and never moves or re-picks while the line is up. No flicker between two spots.
- The line fades in place over 0.25 s with no pop and no snap to a new angle. Words appear in place, in order, and never jump.
- A spot is rejected if any part of the line is behind you, too close to your face, cut by a wall edge, or more than 60 degrees off where you look. Among valid spots, the one nearest the centre of your view wins.
- Once placed, the spot stays valid for the whole line time. If you move so it becomes invalid, the line stays where it is and fades out. It never teleports.
- Measured on the final run: 0 spot changes per line, largest per-frame position change 0.000000 m, largest angle change 0.0000 deg, spawn frame 0.0219 ms (budget 0.5 ms). The offline suite prints `3004 checks, 0 failed.` See `CHANGELOG.md`.

## Reading comfort (1.60.0)
- A line stays fully up until the next line is due, then fades out in 1.2 s. A line never vanishes in the middle of its own time.
- A long line that cannot fit in the 4 m line area breaks at the best word and places the second part on the next valid spot. Text is never shrunk below the size setting to force a fit.
- The current word is a little brighter than the rest of the line and moves with the timing. `Bright current word` in section `3 - Timing` is on by default; off keeps the whole line even.
- A skip is one hard cut with no old fade and no ghost; pause finishes any half-written word and holds the line.
- Frame times on the final run: hold/fade 0.0004 ms, long-line break and both parts 0.1050 ms, bright word 0.0001 ms, skip 0.0131 ms, all under the 0.5 ms budget. The offline suite prints `2995 checks, 0 failed.` See `CHANGELOG.md`.

## Smooth song picker (1.59.0)
- A big library stays smooth: with 520 songs, open median 0.198 ms, scroll 0.003 ms, typing to search 0.038 ms and select 0.031 ms, all under the 0.5 ms budget.
- Search matches title or artist. The last 10 played songs sit at the top of the list, newest first, and stay there after a restart.
- The picker look and keys are unchanged. The offline suite prints `2973 checks, 0 failed.` See `CHANGELOG.md`.

## Quality proof (1.58.0)
- No new features. `docs/QUALITY.md` gives one concrete bar for placement, look, song picker, performance and stability, with the measured number and proof for each.
- Measured: letter fit 0.000 mm, glass overhang 11.196 mm, curve tilt 1.78 deg, word gap 500.0 mm, line spread 2.13 m, fade 23 frames at 90 fps, tube 2480 triangles per Normal word (whole sign 2600), stage model 0.28 / 0.38 / 0.43 ms, warm word build 0.089 / 0.133 / 0.123 ms (Low / Normal / High), and a 2 hour session under every cap with zero counts at shutdown.
- The weakest area was performance. Before the fix the warm word build was 0.304 / 0.405 / 0.482 ms; it is now 0.089 / 0.133 / 0.123 ms, inside the stated 0.15 / 0.25 / 0.30 ms costs. `TEST-SHEET.md` is now a 10 minute in-game checklist, one line per check, with a pass or fail box and the key to press.

## Session stability (1.57.0)
- A song change, map change, seek or restart clears all old words, the queue and the ghost line before the new line can show. Pause finishes any half-written word.
- A map change forgets the old prediction view and loads only the right per-song per-map cache file. No old-map spot is reused.
- Long sessions are checked by a fake 2 hour run at 90 fps with a song change, a map change, two seeks and a picker open and close. Caps: 1024 meshes, 512 materials, 32 textures, 20000 prediction cells, 256 queued words. The test prints caps and start, peak and end counts; shutdown leaves zero.
- A bad cache file, font or `.lrc` file logs one clear line, is skipped and never crashes or shows a broken word.
- On exit the mod saves the prediction cache, writes the report and joins every worker thread. See `CHANGELOG.md`.

## Neon sign look (1.56.0)
- Each Neon letter is a round tube with rounded joints and the same tube size across the
  word. Each tube has an outer glass part with a fresnel edge that picks up the sky and
  room light, and a bright gas part inside.
- A thin dark backing plate and small standoffs sit behind each sign at the surface angle;
  on a curved wall the plate bends with the letters. The plate and tube cast a soft wall
  shadow, and the glow adds a faint light spill around the sign.
- A cheap layered screen-space glow sits on the sign (no post effect) and grows a little
  when you get closer.
- Settings in `4 - Look`: `Neon tube thickness` (0.032, range 0.012-0.060), `Neon glow
  strength` (1.0, range 0-2), `Neon backing plate` (on), `Neon shadow and wall spill` (on)
  and `Neon look quality` (Low, Normal or High). Costs per word: Low 0.15 ms (4 tube
  sides, 1 glow layer, 1 shadow copy, 2 standoffs), Normal 0.25 ms (5 sides, 2 glow
  layers, 1 shadow copy, 4 standoffs), High 0.30 ms (6 sides, 3 glow layers, 2 shadow
  copies, 4 standoffs).
- `F6` still cycles all styles and the old Channel, LED, Block and old direct neon path
  are unchanged.

## Keys
| Key | Action |
| --- | --- |
| `Numpad 1` | Words on the level on/off |
| `Numpad 2` | Remove old on-screen HUD text |
| `Numpad 3` | Gate words on/off |
| `Numpad 4` / `F6` | Word style: Neon, Channel, LED, Block, Metal, Off (hold Shift: next line colour) |
| `Numpad 5` | Corner panel |
| `Numpad 6` | Next lyric set or file; long press fetches fresh lyrics |
| `Numpad 7` / `Numpad 8` | Words 100 ms earlier / later |
| `Numpad 9` | Forget the timing for this song |
| `Numpad +` | This song starts now |
| `Numpad -` | Play or pause the local song |
| `Numpad /` | Size: Small, Medium, Large |
| `Numpad *` | Flat test view |
| `Numpad =` | All words off and on, with the cost meter |
| `Numpad .` | Proof |
| `F1` | Tap sync |
| `F2` | Control window (Song / Look / Words / Debug; per-song timing controls) |
| `F7` | Fault report file in `logs\report-<song>-<time>.txt` |
| `F8` | Song picker |
| `F9` | Placement debug overlay with stage costs and budget (off by default) |
| `F10` | Placement self-test screen; `Numpad Enter` saves `logs\selftest-<time>.txt` |
| `Numpad 0` | Settings menu |

## Song picker
`F8` opens the song picker. It lists every song in the `Song folder` (default `Music`) with its title,
artist and length. The song that is playing has a `[playing]` mark; a selected song that
is still loading has a `[loading]` mark. Typing filters by title or artist; the typed filter
text shows at the top of the list and a clear line says when nothing matches. The last 10 played
songs sit at the top of the list, newest first, and survive a restart. `Tab` sorts
by title, artist or length (shortest first), and the row count shows shown rows of total
rows. `Up`/`Down`, `Numpad 7`/`8` or the stick scrolls: a held stick speeds up, then slows
near either end of the list. `Enter` plays, `Backspace` deletes a letter and `Esc` closes.

The list loads in the background on a worker thread. Opening, scrolling and drawing the
menu do no file scan, lyric parse or mesh build. Picking a song stops the old song, clears
the old words and starts the new file. Rows have one fixed height, the scroll eases to its
target, and the highlight stays in view. The last picked song, the scroll place and the
last 10 played songs are saved in the settings file; a missing or bad value falls back to
the first song, the top row or an empty recent list.

## Menu and Song Finder
`Numpad 0` opens the menu: Playlist, Song, Previous song, Music, Song Finder, Rescan
music folder. `7`/`8` move, `+` changes, `9`, `0` or `Escape` closes and saves.

Song Finder searches Internet Archive for audio and lrclib.net for synced lyrics.
`Enter` searches, `Enter` on a result downloads, `Backspace` or `Escape` goes back.
One download runs at a time. Closing the menu cancels it and removes partial files.
A network failure shows one status line and the menu stays usable.

## Words in the world
- Each letter is scored on its own: fully visible, inside the wall edge, on a flat spot,
  clear of other words and clear of the floor line. A word's spot score is its worst
  letter, so one bad letter rules the spot out.
- A line reads left to right, top to bottom. When it does not fit, the rest wraps to the
  left of the next row below, never above it or to the right. All words of a line stay
  within 4 m (`Line area radius (m)`, default 4 m) of the first word of that line.
- A placed word is calm: every letter keeps its exact spot for the life of that word.
  Turning the view, flying past or a changed prediction never hides or moves it.
- On a curved surface each letter follows the local curve. Neighbouring letters tilt at
  most 10 degrees, the word stays level across the curve, and a surface that bends more
  than 25 degrees over the word is rejected.
- Every word keeps a clear gap of 0.25 m around it and 0.5 m from every other word. No
  word overlaps another word or the ghost outline.
- No word is placed on a surface closer than 1.5 m inside 40 degrees of the view axis, so
  he never gets a word he cannot focus on.
- A word fades in over 0.25 s (`Fade in (s)`) and fades out only when its window ends,
  the next line takes over, or the line is over. It is never hidden for being behind the
  view or left at speed.
- A word is placed between `Min distance (m)` (default 1 m, range 1 to 15 m) and
  `Max distance (m)` (default 200 m, range 1 to 350 m) from the player.
- A floor spot needs the view aimed at least 30 degrees below level. A level or upward
  view never gets one. Text always stays upright to the player.
- When no normal spot scores well enough, a due word goes to a marked fallback near the
  player. No word is skipped or dropped.
- The base holds the whole phrase, dim. A second sign holds the sung words at full colour,
  12 mm in front. Unsung words keep their place.
- Letters write in one at a time. A letter never moves after it is placed.
- All words are 3D signs on walls, surfaces or the air panel. There is no on-screen
  overlay.
- The words stay fixed in the world when the player turns or moves.

## Placement self-test (F10)
Press `F10` for a panel in front of you. It runs eleven checks near the player: a level view
at a wall, a long line on a narrow wall, a level look at the floor, a 35 degree look down at
the floor, an empty area, a ramp, a ceiling, a rail, a post, a curved wall and a cluttered
wall. Each line says what it
tested, what happened, and `PASS` or `FAIL`. The bottom shows the total, for example
`11 of 11 passed`. Every line and the `Limits:` line print the calm and clean limits:
distance 1-15 m, line area 4 m, fade in 0.25 s, clear gap 0.25/0.5 m, no face spot under
1.5 m inside 40 deg, and curve tilt 10 deg with bend 25 deg. Press `Numpad Enter` on the screen to write
`logs\selftest-<time>.txt`. Press `F10` or `Esc` to close it and clear its words. The test
never touches the song and costs nothing while closed. The `F7` report adds `Placement
limits`, `Word fade`, `Clutter gaps`, `Curve and face limits`, `Stage costs` and `Closed
UI` PASS lines.

## Build and checks
The plugin builds against the game's DLLs:

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release
```

Without the game, use the developer references:

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true
```

The offline suite:

```
dotnet run --project src/LiftoffLyrics.Tests -c Release
```

It prints `3093 checks, 0 failed.` and covers the 1.58 quality proof (`docs/QUALITY.md`), calm and clean placement (fixed letters, no flicker over 120 frames, the 4 m line area, wrap order, the 1-15 m eye distance, 0.25 s fade timings, curve tilt 10 deg and bend 25 deg, word gaps 0.25/0.5 m, no word or ghost overlap and the 1.5 m / 40 deg face limit), the font parser, the triangulator (counters
stay holes), every style word build, the triangle budget, the glyph cache, the bright
prefix, lyric timing, placement order, the word window, per-letter scoring and the
worst-letter rule, line wrapping, the marked near-player fallback, the 30-degree floor
pitch gate and upright text, the surface families and their own rules (walls, floors,
ceilings, ramps, curves, rails and posts), per-word pick reasons and the F9 overlay, the
fake rooms for a ramp, low ceiling, pillar circle and rail, the fake flight room and
scripted flight path, the half-second flight record and move classes, the per-song/per-map
2 m cell cache, 60% confidence prediction, safe missing/bad cache files, the ghost line
state and wrong-prediction fallback, the measured fake-run prediction frame cost in
`testout/prediction.txt`, the song picker (background load, smooth scroll, stick acceleration
and end slowdown, filter line, empty line, length sort, row count, clean pick, safe memory
and the measured fake-run menu frame time in `testout/song-picker.txt`), the offline song
layout in a fake room with a low ceiling, the frame profiler and the log prefix. The song
layout previews are `docs/previews/song_layout.png`,
`docs/previews/song_layout_perword.png` and `docs/previews/song_layout_split.png`
(draw them with `python3 tools/render-song-layout.py`).

**The plugin was compiled here with the offline references. It was not run in Liftoff.**
The game, Unity and the headset are not in this workspace. Test the list in `USAGE.md`
in the game before release.

## Files
- `src/LiftoffLyrics` plugin code.
- `src/LiftoffLyrics.Core` font, geometry, timing and placement code.
- `src/LiftoffLyrics.Tests` offline checks.
- `tools/fonts/ArchivoBlack-Regular.ttf` the outline font (SIL Open Font License).
- `USAGE.md` keys, styles and the in-game test list.
- `docs/CONTROLS.md` every key, the control app buttons and the install steps.
- `docs/QUALITY.md` concrete quality bars, measured numbers and proof for 1.58.0.
- `CHANGELOG.md` what changed in each release and why.
