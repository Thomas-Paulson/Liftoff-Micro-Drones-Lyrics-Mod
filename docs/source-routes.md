# Where the song comes from: routes, position and proof

Liftoff Lyrics never plays or downloads music. It asks Windows what is playing, finds the
lyrics for that song, and follows the player's clock. This page lists the routes in order,
says why one route is skipped, and shows how to run `SourceCheck.exe` for proof.

## The routes, in order

Every route logs the one it used (`route=` in `sourcecheck.txt`, the `Source:` line in the
Numpad 5 panel, and one line in `LogOutput.log`).

1. **Windows media session (WinRT).** The same session the Windows volume flyout shows:
   GlobalSystemMediaTransportControls. It gives the title, artist, album, playback status,
   the position when the player reports one, and the source app. One reader covers Spotify,
   Chrome, Edge, Firefox, YouTube Music, VLC and any other player that reports to Windows.
   It is polled at most twice a second (0.5 s). A timeline that never updates and stays at
   0:00 is not a position, so that player runs on our own clock.
   * In the game the plugin first tries WinRT directly from C#. That call is guarded; if
     the runtime cannot read the WinRT object, the plugin starts `MediaWatcher.ps1`, which
     reads the same Windows session and writes `nowplaying.txt` next to the plugin.
   * `SourceCheck.exe` reads the session with typed WinRT from .NET Framework. It is the
     same session and the same parsing rules as the plugin.
2. **Browser or player window title.** When the media session gives no title, the mod reads
   the window titles of open browsers (Chrome, Edge, Firefox, Brave, Opera, Vivaldi) and
   desktop players (VLC, foobar2000, Winamp, MusicBee, AIMP, iTunes, MediaMonkey, Spotify).
   It strips ` - YouTube`, ` ▶ `, ` | Spotify` and the YouTube Music suffix. YouTube, YouTube
   Music and Spotify titles are read song first; VLC and the other desktop players are read
   artist first. A dash inside a name stays (`Jay-Z - 99 Problems`) and an idle player window
   that names only itself is not a song. This route gives title and artist only, no position
   and no length; the best exact-name lyric set is used, and the 3 s rule applies again
   when a player reports the length.
3. **Audio tap: skipped.** Measuring the song from the loopback audio device was considered
   and skipped on purpose. A full WASAPI loopback capture is heavy for a frame-budgeted
   game plugin, needs native COM audio code, and records every sound the PC makes: the
   game's own audio is mixed into the same stream, so the "first sound" cannot be trusted
   as the start of the song. Instead the mod runs its own clock from the last position the
   player gave (or 0:00) and resyncs on the next position.
4. **Manual keys.** They work with every route above:
   * `Numpad -` starts the song from 0:00 when there is no local song file (and plays or
     pauses the file when there is one).
   * `Numpad +` moves the whole song so line one starts now.
   * `F1` taps the beat (`Ctrl+F1` forgets the tap).
   * `Numpad 7` / `Numpad 8` nudge every word 100 ms earlier or later.
   * `Numpad 9` forgets the saved timing for this song.

## Position: live or our own clock

* **Live position:** when the player reports a position (the media session gives one; the
  window title route does not), the mod follows it. Between polls the frame clock advances
  the lyric time, and the follow rule glides ahead or back by up to 0.15 s so the words do
  not stutter. A jump of 2 s or more, or any jump backwards, is a seek: the words jump
  with it.
* **Own clock:** when no player gives a position, the mod runs on its own clock from the
  last known position (0:00 at the start) and resyncs as soon as a new position arrives.
* **Pause:** the words hold exactly where they are, with a live position or on our own clock.
* **Manual start:** `Numpad -` (or `Numpad +`) switches to the manual clock. The words run
  from the place you set, and the player's later reports do not pull them back; the next
  song returns to the player.
* **Track change:** a new title or artist restarts the lyric lookup for the new song.

## Lyrics for anything you play

Lookup order, all kept in `lyrics\` with the track length and the source:

1. your own file in `lyrics\` whose name matches artist and title;
2. a cached result for this song in `lyrics\` as `Artist - Song.lrc`;
3. online lookup: LRCLIB title/artist searches, then LRCLIB keyword searches, then
   lrcmux.dev (Deezer, KuGou and YouTube Music) and then lyrics.ovh plain lyrics.
   Synced lyrics are taken when one fits within 3 s; plain lyrics are used only when no synced result fits.
   The lookup sends no account, machine name or listening history. A miss is cached for a
   day with a short note. A broken reply from one source moves to the next source; a
   timeout or offline error shows one `Problem:` line on the `Numpad 5` panel and the own
   clock keeps time. `Numpad 6` cycles sets/files on a short press; a long press or a
   second press fetches a fresh online copy. `docs/lyrics-lookup.md` has the full rules
   and the 20-title cleaning table.

The **3 s fit rule** stays whenever both lengths are known: a set is used only when its
length is within 3 s of the track. A browser-title route states no track length, so the
best exact-name set is used then; the rule returns as soon as a player reports the length.
If nothing fits, the words stay off and the panel says what it found:
`Lyrics: no fit: track 214 s; lrclib.net 210 s, 245 s. Words off; press Numpad 6 for the next set.`

## The Numpad 5 panel

The panel has a `Source:` line with the player app, the route, and whether the position is
live or our own clock. For example:

```
Source: chrome, Windows media session, position live
Source: firefox, browser or player window title, position on our own clock
Source: Spotify, Windows media session, position on our own clock
Source: no player, manual keys, manual start at 0:00
```

## SourceCheck: proof without the game

`SourceCheck.exe` sits in the release zip (it is built from `tools/SourceCheck`). It prints
one line per second for 30 seconds, then exits on its own and saves `sourcecheck.txt` next
to itself.

### Run it in three steps

1. Unzip the release zip into the game root and double-click `SourceCheck.exe` (or run
   `SourceCheck.exe --seconds 30` in a command window).
2. While it counts, start a song on YouTube, YouTube Music, Spotify or VLC and let it play.
3. Wait for it to close (30 s), then send `sourcecheck.txt`.

### What the proof looks like when it works

```
Liftoff Lyrics SourceCheck 1.156.26 - what the mod sees, without the game
Routes in order: 1. Windows media session (WinRT)   2. browser or player window title   3. manual keys in the game
Audio tap: skipped. Windows loopback capture is heavy and mixes the game's own sound with the music.
Media session: open.

[19:02:11 +2.0 s] app=chrome | route=Windows media session | title=Artist - Song (Official Video) | artist=Artist | position=42.5 s (live) | lyric=Artist - Song.lrc | fit=214 s against track 214 s, fits within 3 s
[19:02:12 +3.0 s] app=chrome | route=Windows media session | title=Artist - Song (Official Video) | artist=Artist | position=43.5 s (live) | lyric=Artist - Song.lrc | fit=214 s against track 214 s, fits within 3 s
...
Summary
Seconds with a song: 28 of 30 (media session 28, window title 0, none 2)
Last song: Artist - Song (Official Video)
Lyric file: Artist - Song.lrc
Fit: 214 s against track 214 s, fits within 3 s
Result: PASS - the player, the song and a fitting lyric file were read.
Saved: ...\sourcecheck.txt
Send sourcecheck.txt to show which route read the song.
```

A title-only read (the window-title fallback) shows
`route=browser or player window title` and `position=none (own clock)`; the `fit` column then
says `length not stated; track 0 s, check the timing` because the title route reports no
track length. Exit codes:
`0` = player, song and a fitting lyric file were read; `1` = the song was read but no lyric
set fits; `2` = no player reported a song.

### What was checked, and what was not

* Checked here: `SourceCheck.exe` compiles with 0 warnings against .NET Framework 4.7.2 and
  the Windows SDK contracts; the parsers and the lyric rules it shares with the plugin are
  covered by the offline tests (browser titles, saved media-session samples, fuzzy match,
  fit rule, own clock vs live position).
* Not checked here: the live WinRT read, the window titles and the in-game panel need
  Windows and a player. `SourceCheck.exe` is the check for that: run it and send
  `sourcecheck.txt`.
