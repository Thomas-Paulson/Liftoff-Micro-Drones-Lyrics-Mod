# Bug hunt 10 - Liftoff Lyrics 1.134.0

Read-only review of 1.134.0 in `/workspace/chats/413f0ead2afb596e523a5b84` (branch `freebuff/413f0ead2afb596e523a5b84`). No code or existing doc was changed, no build or test was run, and `T:` and `D:` were not touched. Earlier reports `docs/bug-hunt-9.md`, `docs/bug-hunt-8.md` and `docs/RULES-AUDIT.md` were read first. No Windows, game or app run was made.

## Summary

| ID | Severity | Area | Finding |
|----|----------|------|---------|
| M1 | Medium | Title cleaning | A bullet or middle dot before or after removed noise stays in the title as a dangling `•` in artist-first titles (`Get Lucky •`) |
| M2 | Medium | Edge profiles | The profile gate still lets a capitalized headline (`Today's News`) pass and still rejects real profiles with a period or a 3-word apostrophe (`John A. Smith`, `Thomas's Work Laptop`) |
| M3 | Medium | Song-first dots | A Spotify title whose artist starts with a label word (`Official Hige Dandism`, `Live`) no longer splits, so the artist is empty and the title has a bullet |
| M4 | Medium | Timing / offsets | `StartNow` at more than 10 minutes, then one Nudge, clamps the offset to +600 s, jumps the words forward and saves 600 s |

Count: **4 Medium**.

---

## M1 - Dangling bullet or middle dot after noise removal (Medium)

**What is wrong.** In 1.134.0 `SplitDashes` no longer splits on `\u2022` / `\u00b7` in artist-first titles (`src/LiftoffLyrics.Core/SourceReading.cs:962-975`). `TitleClean` does not treat a bullet or middle dot as a separator (`IsSeparator`, `src/LiftoffLyrics.Core/TitleClean.cs:478-482`) and its final trims do not remove them (`Clean` return, `TitleClean.cs:79`; `DropTrailingWord`, `TitleClean.cs:448-475`). When a noise phrase is removed next to a bullet, the bullet is left behind:

- `Daft Punk - Get Lucky • Official Video - YouTube` -> title `Get Lucky •`
- `Daft Punk - Get Lucky • Lyrics - YouTube` -> title `Get Lucky •`
- `Daft Punk - Get Lucky • Official Audio - YouTube` -> title `Get Lucky •`

`Clean("Get Lucky • Official Video")` removes ` Official Video` but stops at the bullet, and `DropTrailingWord` removes `Lyrics` the same way. `SearchTitles` then sends `Get Lucky •` with no form without the bullet.

**What Thomas sees in game.** The panel and log show `Get Lucky •`. The lookup query carries `•`, so the structured, keyword and plain queries miss or pick another song, and no lyrics or wrong lyrics show.

**Smallest safe fix.** Add `\u2022` and `\u00b7` to `TitleClean.IsSeparator`, and trim them at both ends of the result in `Clean` (for example `text.Trim(' ', '-').Trim(' ', '\u2022', '\u00b7').Trim()`), so removed noise takes its bullet with it and a trailing bullet is not saved. Add checks for the three titles above.

---

## M2 - Edge profile gate is still too loose and too strict (Medium)

**What is wrong.** In `IsPlainName` (`src/LiftoffLyrics.Core/SourceReading.cs:422-492`):

- The apostrophe rule allows any 2-word name whose second word starts with a capital (`nextName`, `SourceReading.cs:485`). So the M4 headline `The Story - YouTube - Today's News - Microsoft Edge` (capital N) still passes as a profile, and the tab parses as song `The Story` with site `youtube`.
- The period rule rejects every name with a period and more than one word (`SourceReading.cs:477-480`). A real profile `Daft Punk - Get Lucky - YouTube - John A. Smith - Microsoft\u200b Edge` or `Mr. Thomas` is rejected, so `TryParse` returns false.
- The apostrophe rule rejects a 3-word name such as `Thomas's Work Laptop` (`continue` at `SourceReading.cs:482-489`; only 2-word names pass).
- A whole-bracket profile `[Work]` is rejected at `SourceReading.cs:430-435` even though square brackets are accepted inside a name.

**What Thomas sees in game.** A news/article tab can still start a song and show wrong or no lyrics. With the window-title route active, a tab in an Edge profile named `John A. Smith` or `Thomas's Work Laptop` is ignored, so no song starts and no lyrics show.

**Smallest safe fix.** For the apostrophe rule, allow up to 3 words when every word after the first starts with a capital, but reject a 2-word `'s` name when the second word is a common news word (`News`, `Headlines`, `Update`, `Weather`, `Sports`, `Traffic`). For the period rule, accept a short multi-word name when every word after the first starts with a capital (initials and abbreviations such as `John A. Smith`, `Mr. Thomas`) instead of rejecting all of them. Keep rejecting lowercase headline forms such as `Today's news` and `U.S. update`. Add tests for `Today's News`, `John A. Smith` and `Thomas's Work Laptop`.

---

## M3 - Song-first title not split when the artist starts with a label word (Medium)

**What is wrong.** `SplitDashes(..., splitDots: true)` skips the dot split whenever the text after the dot starts with any word in `DotLabels` (`StartsWithDotLabel`, `src/LiftoffLyrics.Core/SourceReading.cs:920-936`; `SourceReading.cs:967-968`). The test only needs labels such as `Live` to stay with the song, but the check matches any artist name that merely starts with a label word:

- `Pretender · Official Hige Dandism | Spotify` -> not split; title `Pretender · Official Hige Dandism`, artist empty
- `Overcome · Live | Spotify` (band Live) -> not split; title `Overcome · Live`, artist empty

**What Thomas sees in game.** For these Spotify songs the artist is lost, the title keeps the bullet, and the lookup misses or picks another song. The words do not show or are wrong.

**Smallest safe fix.** Make the guard accept only a real label phrase, not an arbitrary name that starts with a label word: treat the remainder as a label when it equals a label, or starts with `live at`, `live from`, `live in`, or a label plus ` version` / ` mix` / ` edit` / ` remaster`. Keep the existing `Beyoncé • Live` and `Get Lucky • Daft Punk` checks; add a check for `Pretender · Official Hige Dandism | Spotify`.

---

## M4 - StartNow above 600 s followed by Nudge clamps to 600 s and saves it (Medium)

**What is wrong.** `StartNow` sets the offset with `_clock.ShiftOffset(_clock.Position)` (`src/LiftoffLyrics.Core/LyricConductor.cs:749-760`), and `ShiftOffset` has no limit (`src/LiftoffLyrics.Core/LyricClock.cs:249-255`). Any later manual nudge calls `LyricConductor.Nudge` (`LyricConductor.cs:641-656`), which calls `_clock.Nudge` (`LyricClock.cs:214-221`) where `Offset + seconds` is clamped to `MaxOffsetSeconds` (600 s). `Nudge` then saves the clamped offset to `LyricOffsets.txt` through `RecordingOffsets.Set`.

Example: a 15-minute mix plays at position 720 s. `This song starts now` makes offset 720 and time 0. One press of Numpad 7 or 8 wants 719.9 or 720.1, clamps the offset to 600, and moves the time to 120 s. The words jump 120 s forward, and 600 s is saved for that song.

**What Thomas sees in game.** On tracks longer than 10 minutes (long mixes, live sets, videos), one nudge after `This song starts now` makes the lyrics jump ahead by the time past 10 minutes, and the song gets a permanent `+600 s` offset on later plays.

**Smallest safe fix.** In `LyricConductor.Nudge`, when `Offset` is already outside the limit from `StartNow` (`_manualOwn` or `Math.Abs(_clock.Offset) > LyricClock.MaxOffsetSeconds`), apply the step with `_clock.ShiftOffset(seconds)` and skip saving the temporary shift. Keep the normal clamp and save for a normal offset.

---

## Checked and clean

- **Plain `(100) Song` fallback:** `SearchTitles` keeps the full title first and adds `Song`; the cache file name keeps `(100)`, the key and name match agree, and the displayed title is the original title after lookup. No wrong hit or name change was found from the fallback order.
- **Counters, marks and Edge tails:** clear counters before a mark, with no space or ending in `+`; real `(99) Problems`, `(100) Years`, `(24) Hours` after marks and in multi-tab tails; play/pause/stop marks with counters before and after them all behave as intended.
- **Word placement and replacement:** the more-than-3-words-ago rule across lines, the good-spot/free-spot check, protection of current, docked, HUD, fading and behind-camera words, the collision check against other live words, and the previous-line last-word end cue showed no new high or medium bug.
- **Docking and HUD:** the hidden/occluded/behind-camera rules, the whole-number 35% compare (`blocked*100 > total*35`), docking at most 3 words per line and trimming the earliest docked word, `BeginDock` fade timing and gap fill showed no new high or medium bug.
- **Timing and offsets (apart from M4):** positive/negative offsets, the 600 s limit on saved and live offsets, reset and clear, accept of format 2 markers, and the one-time old-timing notice are consistent.
- **Song lookup and cache:** bad replies and non-200 answers are not cached as misses, a real miss is kept 24 h with the lookup version, timeout/offline clears an old miss and shows the offline message, and cached hits do not touch the network.
- **Files and installer:** atomic writes with temp file and replace, the 400-entry cap, backup/restore of user files, upgrade leftovers and uninstall includes showed no new high or medium bug.
- **Control app and media watcher:** protocol commands, status handling, pause/seek detection and atomic watching output showed no new high or medium bug.
