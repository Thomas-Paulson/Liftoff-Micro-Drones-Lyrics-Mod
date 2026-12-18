# Bug hunt 9 - Liftoff Lyrics 1.133.0

Read-only review of 1.133.0 (`/workspace/chats/bb337e05532814ace4c5f4db`). No code or existing doc was changed, no build or test was run, and `T:` and `D:` were not touched. Earlier reports `docs/bug-hunt.md` through `docs/bug-hunt-8.md` and the rules audits were read first.

## Summary

| ID | Severity | Area | Finding |
|----|----------|------|---------|
| M1 | Medium | Tab counters | Real numbered names such as `(99) Problems` and `(100) Years` are stripped after a play/pause mark or in an Edge multi-tab window; an artist starting with a counter is damaged the same way |
| M2 | Medium | Tab counters | Unambiguous counters such as `(99+)` and 3-digit `(100)` are still kept in a plain title with a space after them and no mark or Edge tail |
| M3 | Medium | Separators | `SplitDashes` splits middle dots and bullets inside a real artist or song name, such as `Beyoncé • Live` |
| M4 | Medium | Edge profiles | The relaxed `IsPlainName` now lets a non-music Edge/Chrome tab with punctuation in its profile or decoration segment parse as a song |
| M5 | Medium | Edge profiles | Real Edge profile names with `&`, `+`, a comma or a colon are still rejected |

Count: **5 Medium**.

---

## M1 - Real numbered names are stripped after a mark or in an Edge multi-tab window (Medium)

**What is wrong.** `StripTitleCounter` treats a leading counter as clear whenever `forceCounter` is true, a state mark comes before it, or the full title has an Edge multi-tab tail (`src/LiftoffLyrics.Core/SourceReading.cs:720-721`). `TryParse` passes `HasEdgeTabCount(windowTitle)` as `forceCounter` (`SourceReading.cs:544`), and `PlayerTitle.TryParse` uses the same counter removal (`src/LiftoffLyrics.Core/WindowTitles.cs:352`). So a real song or artist name starting with `(digits)` loses that prefix in these cases:

- `(99) Problems - YouTube and 1 more page - Personal - Microsoft Edge` -> title `Problems`
- `▶ (100) Years - Artist - YouTube` or `▶ (100) Years - VLC media player` -> title `Years`
- `(100) Band - Song - YouTube and 1 more page - Personal - Microsoft Edge` -> artist `Band`

This also affects `(24) Hours` in the same positions. A normal Edge window with two or more tabs is the common Edge title, so the Edge tail is not a safe sign that a counter is a tab counter.

**What Thomas sees in game.** Such a song gets the wrong name and artist in the panel and log, and the lyric lookup misses or picks the wrong lyrics. An artist starting with a counter is damaged too.

**Smallest safe fix.** For a counter followed by a space, do not let an Edge multi-tab tail or a mark before the counter alone make it clear. Keep stripping when the counter is followed by a state mark, when it has no space after it, or when it ends in `+`. Also send the unstripped title as a second lookup form when a prefix was removed. Add tests for `(99) Problems` / `(100) Years` in an Edge multi-tab window and after `▶`.

---

## M2 - Clear counters such as `(99+)` and `(100)` are kept in plain titles (Medium)

**What is wrong.** In `StripTitleCounter`, `clear` is false when the counter has a space after it, no mark is next to it, and the title has no Edge tail (`src/LiftoffLyrics.Core/SourceReading.cs:711-725`). So these keep the counter:

- `(99+) Song - YouTube Music` -> title `(99+) Song`
- `(99+) Song | Spotify` -> title `(99+) Song`
- `(100) Song - YouTube Music` -> title `(100) Song`

`TitleClean.Clean` keeps `(99+)` because it is not a noise bracket, so the counter reaches display and lyric lookup. The `+` form is always a tab counter; the 3-digit form cannot be told apart from a real name such as `(100) Years` by the text alone.

**What Thomas sees in game.** The counter stays in the song name. The lookup misses or finds another song, so no lyrics or wrong lyrics show.

**Smallest safe fix.** Treat any `(digits+)` counter as clear even when it has a space after it. For plain `(n)` counters, keep the real `(100) Years` name but try both the clean title and the title without the leading `(n)` in lyric lookup when the title has a site suffix. Add tests for `(99+) Song - YouTube Music`, `(99+) Song | Spotify`, and `(100) Song - YouTube Music`.

---

## M3 - Middle dots and bullets split real names instead of staying in the name (Medium)

**What is wrong.** `SplitDashes` always splits on `\u00b7` (middle dot) and `\u2022` (bullet), without checking spacing or the site (`src/LiftoffLyrics.Core/SourceReading.cs:947-949`). `TryParse` (`SourceReading.cs:553`) and `PlayerTitle.TryParse` (`src/LiftoffLyrics.Core/WindowTitles.cs:358`) both call it. A real name containing a bullet or middle dot is cut in two:

- `Beyoncé • Live - YouTube` -> parts `Beyoncé`, `Live`; artist `Beyoncé`, title `Live`
- `Beyoncé • Live | Spotify` -> title `Beyoncé`, artist `Live`
- `AC•DC - Back in Black - YouTube` -> title `Back in Black`, artist `AC` (the second part `DC` joins the title)

Hyphens inside `AC-DC`, `Jay-Z` and `T-Pain` stay whole because unspaced hyphens are not split, but middle dots and bullets do not have that protection. A title with several separators is also fragmented into extra parts.

**What Thomas sees in game.** The wrong artist and song appear, and lyric lookup fails or finds the wrong lyrics.

**Smallest safe fix.** Do not split middle dots or bullets in artist-first YouTube/player titles, and only split them for the song-first sites whose tab format actually uses `Song · Artist` / `Song • Artist`. Keep the original text as a lookup fallback when a split happens. Add regression tests for `Beyoncé • Live - YouTube`, `Beyoncé • Live | Spotify`, and keep the existing `Get Lucky • Daft Punk | Spotify` test passing.

---

## M4 - Relaxed `IsPlainName` lets a non-music tab with punctuation parse as a song (Medium)

**What is wrong.** `IsPlainName` now accepts apostrophes, periods, parentheses, unspaced hyphens and up to 64 characters (`src/LiftoffLyrics.Core/SourceReading.cs:482-511`). `IsProfilePrefix` and `IsBrowserDecoration` use it for the text around the browser name. A non-music tab whose title has a delimited music-site word and a headline-like segment with that punctuation now passes `TryFindSiteSuffix`:

- `The Story - YouTube - Today's news - Microsoft Edge`
- `News - Spotify - U.S. update - Microsoft Edge`
- `Report - YouTube - (Update) - Microsoft Edge`

Before 1.133.0 the apostrophe, period or parentheses made `IsPlainName` fail, so these were rejected. Now `Today's news` / `U.S. update` is taken as an Edge profile name and the tab starts a song named `The Story` or `News`. The title parser also accepts a long article-like segment up to 64 characters as a profile.

**What Thomas sees in game.** A news/article tab can start a song and show wrong or no lyrics, or outrank the real music window.

**Smallest safe fix.** Keep punctuation acceptance for short profile names, but reject a profile/decor segment that looks like a headline (for example reject names with punctuation plus several words, long names with punctuation, or leading/trailing sentence punctuation). Add regression tests for the three titles above; they must return false from `LooksLikeMusicTab` and `TryParse`.

---

## M5 - Real Edge profiles with `&`, `+`, comma or colon are still rejected (Medium)

**What is wrong.** `IsPlainName` still uses a strict character whitelist (`src/LiftoffLyrics.Core/SourceReading.cs:503-507`). Characters that are valid in a custom Edge profile name, such as `&`, `+`, `,` and `:`, are rejected. Examples:

- `Daft Punk - Get Lucky - YouTube - Thomas & Work - Microsoft Edge`
- `Daft Punk - Get Lucky - YouTube - Work, Home - Microsoft Edge`

`IsBrowserSuffix` rejects the title, so `TryParse` returns false and the Edge tab is ignored.

**What Thomas sees in game.** With the window-title route active, no song starts and no lyrics show for any tab in that Edge profile.

**Smallest safe fix.** Add common profile punctuation (`&`, `+`, `,`, `:`, `[`, `]`) to the `IsPlainName` whitelist while keeping the rejection of `|`, spaced hyphens, long dashes and names over 64 characters. Add a test with `Thomas & Work` and `Work, Home`.

---

## Checked and clean

- **Mark checks with counters:** counters before a mark (`(100) ▶`, `(99+) ⏸`), after a mark (`▶ (99)`, `⏸ (100)`) and with no space (`(100)▶`) all detect the mark correctly. No separate missed or misread mark case was found.
- **Unspaced names:** `AC-DC`, `Jay-Z` and `T-Pain` stay whole in `SplitDashes`.
- **Edge basics:** real Edge single-tab, profile, InPrivate, multi-tab and zero-width-space titles still parse when the profile uses only allowed characters.
- **Wider quick pass:** the HUD trim first-survivor slide, old-timing notice memory, late-length offset save, lookup retry and installer/uninstaller user-file rules showed no new high or medium bug beyond the earlier reports. No Windows, game, app or build run was made, so these were not checked live.
