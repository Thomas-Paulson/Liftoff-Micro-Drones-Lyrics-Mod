# Online lyrics lookup

When a known song has no matching lyric file, Liftoff Lyrics first asks lrc.red
(`https://lrc.red`) for a word-timed file. If that misses, it asks LRCLIB
(`https://lrclib.net`), then lrcmux.dev (`https://api.lrcmux.dev`) and
lyrics.ovh (`https://api.lyrics.ovh`) for the words. All four are free and
need no key.

**Privacy in one line: the lookup sends only cleaned song title forms and artist
to lrc.red, lrclib.net, lrcmux.dev and lyrics.ovh; it sends no account, machine
name, or listening history.**

## A few small searches per song change

Since 1.109.0 the lookup also reads an `Artist - Song` pair from a channel-name
title, and a synced hit can get exact word timing from lrcmux.

- **Embedded pair:** if the reported artist is a channel name and the title holds
  `Artist - Song` (for example `thesmallaxe5 - Badfinger - Baby blue`), the
  lookup also searches the pair `Badfinger` / `Baby blue` in every source group.
  This finds Badfinger's Baby Blue.
- **Word timing:** local enhanced LRC `<mm:ss.xx>` word tags and cached lyrics
  give exact per-word start times. After a synced hit from LRCLIB or lrcmux,
  the lookup makes one request to
  `GET https://api.lrcmux.dev/get?artist=<artist>&title=<title>&duration=<seconds>&format=json`.
  When the answer has real timed words (Deezer, KuGou or another lrcmux source),
  it is stored as enhanced LRC with `[ll-source:lrcmux.dev]` and the detail says
  `word-synced lyrics found on lrcmux.dev (<Provider>)`. A failed, line-only or
  mismatched answer keeps the original synced hit. Lines without word timing,
  and plain lyrics, keep the old character-share timing.

The mod tries four free source groups for one song, in order, and stops at the
first match:

1. **LRCLIB title and artist:** up to eight documented searches for the primary
   and embedded pairs, with the artist and then title-only forms,
   `GET https://lrclib.net/api/search?track_name=<title>&artist_name=<artist>`.
2. **LRCLIB keywords:** up to four documented `q=` searches with the cleaned
   artist and title (`GET https://lrclib.net/api/search?q=<artist title>`).
   Keywords match any field, so these find records where the artist and title
   are swapped or spelled a different way.
3. **lrcmux:** up to four LRCLIB-compatible searches at
   `GET https://api.lrcmux.dev/compat/lrclib/api/search?track_name=<title>&artist_name=<artist>`.
   lrcmux aggregates Deezer, KuGou and YouTube Music, so it adds synced lyrics
   when LRCLIB has no match.
4. **lyrics.ovh:** up to three plain-lyrics requests at
   `GET https://api.lyrics.ovh/v1/<artist>/<title>` when both artist and title
   are known.

- The title forms are: the full cleaned title, the title without a trailing
  bracket note such as `(Breaking Bad)`, and the title without a trailing
  `- ...` part. Each form is tried with the cleaned artist, then with no artist
  parameter where the source allows it. This finds `Baby Blue` for
  `Badfinger - Baby Blue (Breaking Bad)` and still works when no artist is
  reported.
- No account, key, machine name or history is sent. The word-sync `/get`
  request sends the cleaned artist, title and rounded song length only when a
  synced hit is already found.
- An empty answer or a 404 moves to the next form or source. A broken reply
  from one source moves to the next source. A timeout or an offline error stops
  at once so the lookup does not stall.
- A synced result (`syncedLyrics`) is taken when there is one that fits the
  track's length within 3 s; a plain result (`plainLyrics` or lyrics.ovh) is used
  only if no synced result fits. When no record fits the length (a longer
  YouTube video is common), the closest name match is used anyway since 1.46.0,
  synced first, so the current line always has words to show. Keyword and
  multi-provider results also accept swapped artist/title or a close spelling,
  with the same length rule.
- Plain lyrics cached with the mod's header tags show line by line at the
  existing plain-text line time.
- The searches run on a background thread. The game thread never waits for them.

## Cache in the lyrics folder

Both hits and misses are kept under
`BepInEx/plugins/LiftoffLyrics/lyrics/` as normal `.lrc` files:

- **Hit:** `Artist - Song.lrc`, with `[ti:]`, `[ar:]`, `[length:]`, `[ll-id:]`,
  `[ll-source:lrclib.net]`, `[ll-source:lrcmux.dev]` or `[ll-source:lyrics.ovh]`,
  `[ll-track:]`, then the lyric lines. The second play finds this file in the
  lyrics folder and needs no network. Its source in the log and panel stays the
  service name; it is not called your own lyric file.
- **Miss:** the same `Artist - Song.lrc` name with a short `[ll-note:]` line and
  `[ll-miss:]` / `[ll-miss-until:]` / `[ll-lookup:4]` tags. The miss is reused for
  24 hours, so the same song is not asked again for a day. A miss from 1.107.0 or
  older has no `[ll-lookup:4]` tag and is asked again once with the new search. A miss, a downloaded set or a word-timing mark never overwrites a real lyric
  file or a cached hit; an online cache file is still replaced. The lyric library and `Numpad 6` file cycle skip miss
  notes. A user's own lyric file in the same folder is not counted as an online
  hit, so a wrong-length file does not block the lookup.

## Title cleaning

Noise is stripped before the request, while the real title stays whole. Brackets
that carry a real part of the title, such as `(Live at the Forum '76)`, stay;
noise brackets such as `(Official Video)` and `[HD]` go. ` - Topic` and a `VEVO`
suffix are removed from artist and title. `feat.` / `ft.` and the guest credit
after them are removed. Twenty real messy player titles are tested in the unit
suite (`TestTitles` in `src/LiftoffLyrics.Tests/Program.cs`), and all 20 clean
correctly:

| Player title | Cleaned title |
| --- | --- |
| Foster The People - Pumped Up Kicks (Official Video) | Foster The People - Pumped Up Kicks |
| Tame Impala - The Less I Know The Better [HD] | Tame Impala - The Less I Know The Better |
| Daft Punk - Get Lucky (Official Audio) ft. Pharrell Williams | Daft Punk - Get Lucky |
| Adele - Hello - Topic | Adele - Hello |
| The Weeknd - Blinding Lights (Official Music Video) | The Weeknd - Blinding Lights |
| Billie Eilish - bad guy [Official Video] | Billie Eilish - bad guy |
| Mark Ronson - Uptown Funk feat. Bruno Mars (Official Video) | Mark Ronson - Uptown Funk |
| Coldplay - Yellow (Official Lyric Video) [4K] | Coldplay - Yellow |
| Queen - Bohemian Rhapsody (Official Video Remastered) | Queen - Bohemian Rhapsody |
| Nirvana - Smells Like Teen Spirit (Official Music Video) [HD] | Nirvana - Smells Like Teen Spirit |
| a-ha - Take On Me (Official Video) | a-ha - Take On Me |
| Rick Astley - Never Gonna Give You Up (Official Music Video) | Rick Astley - Never Gonna Give You Up |
| Tame Impala - Let It Happen VEVO | Tame Impala - Let It Happen |
| Eagles - Hotel California (Live at the Forum '76) [HD] | Eagles - Hotel California (Live at the Forum '76) |
| Gotye - Somebody That I Used To Know (feat. Kimbra) [Official Video] | Gotye - Somebody That I Used To Know |
| Imagine Dragons - Believer (Lyrics) | Imagine Dragons - Believer |
| Ed Sheeran - Shape of You [Official Lyric Video] | Ed Sheeran - Shape of You |
| Linkin Park - In The End (Official Video) [HD] | Linkin Park - In The End |
| Dua Lipa - Levitating feat. DaBaby (Official Music Video) | Dua Lipa - Levitating |
| The Kid LAROI, Justin Bieber - STAY (Official Video) | The Kid LAROI, Justin Bieber - STAY |

## Quiet failures and the Numpad 5 panel

If there is no network, no match, a reply slower than 5 seconds, or a broken
reply, the lookup stops quietly on its background thread. At most six title and
artist searches, two keyword searches, three lrcmux searches and two lyrics.ovh
requests are tried for a miss. A broken reply from one source moves to the next
source; a timeout or offline error stops the search at once.
The corner panel (`Numpad 5`) shows the existing one-line `Problem:` with the
reason, for example:

`Problem: lyrics lookup timed out (lrclib.net took longer than 5 s); the own clock keeps time.`

The words stay off when no lyric set fits, the game keeps running, and the
own-clock timing carries on. A failed lookup is cached as a miss for a day too,
so the same song does not hammer the network.

## Numpad 6: next file, or a fresh online lookup

A short press of `Numpad 6` keeps the old job: the next lyric set that fits, or
the next lyric file in `lyrics/`. A **long press** (0.7 s) or a **second press**
within 0.8 s asks LRCLIB for a fresh copy for the current song. A fresh request
skips the cache and cached miss, and writes the new result as `Artist - Song.lrc`.
The key list in the settings menu and the report both say this.

## Setting and report

`Look up lyrics online` in `8 - Online lyrics` turns the lookup off or on. It is
**on by default**. When it is off, no online request is made and the panel and
report say the lookup is off. The first-run report file includes a plain state
line, for example:

`PASS  Online lookup: on (lrclib.net, timeout 5 s)`

or

`PASS  Online lookup: off`

## Local fake-server test

`TestFakeLookupServer` in `src/LiftoffLyrics.Tests/Program.cs` stands up a local
HTTP server on `127.0.0.1` and runs the whole `LyricLookup.Fetch` path against
it:

| Case | Server reply | What is checked |
| --- | --- | --- |
| Hit | JSON list with plain and synced results | first search request with only `track_name` and `artist_name`, plus one word-sync try (2 requests); synced result chosen; `Test Artist - Clean Song.lrc` written; second play reuses it with no new network requests; fresh request bypasses it; the real plugin `LyricFetcher` path is checked in E2E against its own fake server |
| Miss | `[]` | miss reported after the LRCLIB structured and keyword searches, lrcmux and lyrics.ovh (5 requests); `Nobody - Unheard Song.lrc` written with `[ll-note:]`, `[ll-lookup:4]` and 24 h expiry; second play makes no request; after 24 h the searches are made again; fresh request bypasses the miss |
| Timeout | connection held open for 700 ms with a 150 ms client limit | `Timeout` reported and cached as a miss; one request; returns without blocking the caller |
| Bad reply | `200` with `<html>not json</html>` | `BadReply` reported and cached as a miss; one request per source group (4 requests) |
| Offline | refused localhost connection | `Offline` reported and cached as a miss |

The unit run includes the lookup cases above, the 3 s fit rule on synced results,
the 20 messy titles, and `LyricFindCheck` for the shorter title forms, LRCLIB
keyword search, lrcmux fallback, lyrics.ovh plain lyrics, old-miss refresh, the
embedded `Badfinger` / `Baby blue` pair, enhanced LRC word tags, the lrcmux `/get`
word-sync upgrade and the line-only fallback to the old timing. The lyrics-folder test also proves miss notes are
skipped by match and file cycle.
The end-to-end run (`src/LiftoffLyrics.E2E`, 35 checks, all passing) also starts
the real plugin `LyricFetcher` worker against a local fake server: it checks the
single cleaned request, the written `Fake Artist - Fake Song.lrc`, a second play
reusing the cache with zero network requests, the cached hit keeping its
`lrclib.net` source, miss notes skipped by the lyric library, and a user's own
file not counting as an online hit.
