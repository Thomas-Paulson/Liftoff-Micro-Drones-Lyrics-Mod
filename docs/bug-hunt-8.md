# Bug hunt 8 - Liftoff Lyrics 1.132.0

Read-only review, 2026-12-18. No code or existing docs were changed, and no builds or tests were run.
The earlier reports `docs/bug-hunt.md` through `docs/bug-hunt-7.md` and `docs/rules-audit.md` are not in this worktree, so only the code, changelog and Round 18-20 tests were used to avoid repeats.

Result: 3 medium findings, no high findings. The rest of the 1.132.0 browser-title work (Edge multi-tab count and profile stripping, simple Chrome Incognito titles, pause/stop marks, HUD trim, offset saving, notice memory, install/uninstall) showed no clear high or medium bug.

## 1. `StripTitleCounter` cannot tell a real short name from a tab counter (medium)

**What is wrong:** `StripTitleCounter` treats any leading `(1)` to `(99)` followed by a space as a tab counter and removes it. Real names such as `(1) Song`, `(12) Hits` and `(9) Days` lose their prefix. In the other direction, real tab counters that are 3+ digits (`(100)`, `(120)`), `99+`, or have no space (`(1)Song`) are kept, so the song title and lyric lookup include the counter. Because `StartsWithStateMark` uses the same function before checking the play/pause/stop marks, a kept counter also breaks the mark check: `(100) ▶ Song - YouTube` has no detected play mark (regular YouTube is treated as paused), and `(100) ⏸ Song | Spotify - Google Chrome` has no detected pause mark (Spotify is treated as playing).

**Where:** `src/LiftoffLyrics.Core/SourceReading.cs:587-615` (`StripTitleCounter`), used at `:474` (`BrowserTitle.TryParse`), `:563-585` (`StartsWithStateMark`), and `src/LiftoffLyrics.Core/WindowTitles.cs:352` (`PlayerTitle.TryParse`).

**What Thomas sees:** A real song named `(12) Hits` shows as `Hits` and may fetch the wrong lyrics or no lyrics. A site tab with a 3-digit counter shows the counter in the title and likely misses its lyrics; a playing YouTube tab with a 3-digit counter counts as paused, and a paused Spotify tab with one counts as playing.

**Smallest safe fix:** Keep the mark checks independent of the counter rule: let `StartsWithStateMark` skip an optional leading `(digits)` / `(99+)` of any length, with or without a following space. For parsed names, do not remove a leading `(n)` unless it is clearly a tab counter (for example only when the same title carries a play/pause mark or a browser tab-count tail), and keep the unstripped title as a lyric-lookup fallback so real names like `(12) Hits` still resolve.

## 2. `StripMarks` deletes dash and bullet separators before the artist/song split (medium)

**What is wrong:** The `Marks` array includes separator characters (`\u00b7`, `\u2022`, `\u2013`, `\u2014`, `\u2015`, `\u2212`, `\u00bb`, `\u00ab`, `\u203a`, `\u2039`). `StripMarks` replaces every one of them with a space. `TryParse` calls `StripMarks` before `SplitDashes`, and `PlayerTitle.TryParse` does the same. A title that uses an en dash, em dash, bullet or middle dot between artist and song is therefore flattened to spaces before it can be split. `SplitDashes` already handles spaced en/em dashes, so stripping them first defeats it.

**Where:** `src/LiftoffLyrics.Core/SourceReading.cs:136-141` (`Marks`), `:474` and `:705-752` (`StripMarks`), `:756-784` (`SplitDashes`); `src/LiftoffLyrics.Core/WindowTitles.cs:352`.

**What Thomas sees:** A YouTube or Spotify title such as `Daft Punk – Get Lucky - YouTube` or `Artist — Song — YouTube — Mozilla Firefox` is parsed with an empty artist and the merged title `Daft Punk Get Lucky`. The song name is wrong and the lyric lookup usually finds nothing or the wrong song. The existing browser-title test uses a dash between artist and song only with an ASCII separator, so it does not catch this.

**Smallest safe fix:** Stop replacing `\u2013`, `\u2014`, `\u2015`, `\u2212` in `StripMarks` and let `SplitDashes` split them; do the same for `\u00b7`, `\u2022` by adding them as separators in `SplitDashes` (or only remove them at the start/end of the text). Remove the guillemets/dash marks from `Marks` as well, keeping only the play/pause/stop glyphs there.

## 3. Renamed Edge profiles with punctuation or a longer name are rejected (medium)

**What is wrong:** A profile name before or after the browser is accepted only when `IsPlainName` passes. `IsPlainName` rejects any profile name longer than 24 characters, containing an apostrophe, period, parentheses, or any hyphen, pipe or dash. Real renamed Edge profiles can be `Thomas's profile`, `Work - Main`, `Thomas (Work)` or a longer name. Their window titles fail the browser suffix check, so `TryParse` / `LooksLikeMusicTab` reject the tab completely.

**Where:** `src/LiftoffLyrics.Core/SourceReading.cs:419-438` (`IsPlainName`), called from `:348-391` (`IsProfilePrefix`) and `:393-417` (`IsBrowserDecoration`).

**What Thomas sees:** A music tab in an Edge window with such a profile name does not count as a music tab: the window title fallback gives no song, no play state and no lyrics while the window-title route is the only source.

**Smallest safe fix:** Let `IsPlainName` accept apostrophes, periods, parentheses and a hyphen that is not surrounded by spaces, and raise the length limit from 24 to about 64. Keep rejecting extra `" - "` segments and pipes so article titles still fail.
