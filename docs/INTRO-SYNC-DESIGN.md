# Intro and extra-beginning sync: design

Status: design record, copied into this branch. The 1.116.0 implementation is described in
the note below; the rest keeps the original design from the second chat.

Date: 2026-12-17.

## Implementation note (1.116.0)

The design below was implemented in 1.116.0. Where the design lists options, this is
what shipped:

- Offsets are saved per recording: cleaned artist, title and audio length rounded to a
  **5 s** bucket, for example `artist|title|240` in `LyricOffsets.txt`. Old song-only
  lines are still read as a fallback, and a recording key wins over the fallback.
- `Numpad 9` / `Reset to 0.0 s` clears the live offset and both the recording key and
  the old song-only fallback. Other recordings of the same song keep their offsets.
- The quiet companion-app hint shows when both lengths are known, the lyric file is
  timed, the difference is more than **3 s**, and no offset is active or saved for this
  recording. Its short wording is `Length differs; align if line one is off.` It is an
  optional `offset_hint` status key under protocol 1. There is no in-game popup and no
  automatic offset.
- `Align first line to now` stays one explicit key/click action (2. above).

## 1. Short answer

Build and polish one explicit action: **"Sync first line"**. The player presses one
key (or clicks one button) at the moment the first sung line starts in the played
audio. The mod then knows the exact raw playback position and sets:

```
offset = raw playback position - first sung line time in the lyric file
```

The mod saves that offset for this audio and uses it on the next play. The player
can press again to correct it, nudge it by 0.1 s, or reset it.

Do not listen to the audio. Do not guess the start of singing. Do not apply an
offset without a clear player action.

The newest code copy (v1.114.0) already has this action as
`Align first line to now` (key `F3`, protocol action `align_here`, button in the
companion app and the F2 window). The first build is therefore not a new detector.
It is the work that makes this action foolproof: clear outcome labels, a key per
audio recording instead of per song name only, the first line shown before the
press, and a clear label for the clock source.

The older code copy (v1.46.0) has no such action. If that branch is the base, port
the v1.114.0 action first.

## 2. What the mod really knows today

I read the code in the newest copy. These are the facts this design uses.

### Lyric timing

- A lyric file can have line timing (`.lrc`, `.srt`, `.vtt`), exact word timing
  (enhanced LRC tags or an lrcmux word-synced result), or plain text with no times.
- The parser drops lines with no real words and sorts the rest by start time. So
  `Lines[0]` is the first timed line that has words, not an empty instrumental
  marker. `IntroAlign` uses that line.
- Online lookup (LRCLIB, lrcmux, lyrics.ovh) prefers synced words. When both the
  track length and the lyric record length are known, the record must be within
  3 s of the track. If nothing fits, the lookup still takes the closest name
  match (synced first) so words are shown.
- Local alternative files are chosen with `Numpad 6`. A long press or second press
  does a fresh online lookup. The lookup picks one result; it does not show a list
  of versions.

### The lyric clock

- `LyricClock.Time = Position - AppliedShift`. `Position` is the raw song position. (Historical design note; the sign was corrected in 1.123.0 and the formula shown here was updated in 1.125.0.)
  `AppliedShift` is the tap shift when one exists, otherwise the saved or manual
  offset. `Nudge` changes the offset. `Tap` sets a tap shift. `Align` clears the
  tap shift and sets one exact offset.
- The mod smooths player reports and fills the gaps with its own timer. A seek of
  2 s or more snaps at once. A report behind the clock is pulled back slowly.
- `AlignFirstLineToNow` uses the raw `_clock.Position` and `_clock.Running`, not
  the shifted time.

### Where the playback position comes from

- **Media session** (Spotify, Chrome, Edge, VLC and other players that report to
  Windows): title, artist, position, duration, rate and playing state.
  `MediaWatcher.ps1` writes them about twice a second; the direct WinRT reader
  works the same way. The position is projected from `LastUpdatedTime` with the
  playback rate. A timeline that never moves and has no update time gives
  `HasPosition = false`.
- **Local file** (the mod plays files from its `Music` folder): position and
  length come from Unity `AudioSource.time` and `clip.length`. The mod owns this
  clock. There is no extra player delay.
- **Browser window title** (when the media session gives no usable position):
  the mod knows the title and runs its own clock from the moment it detects the
  song. `HasPosition` is false. `Numpad -` ("this song starts now") can set that
  clock to zero by hand.

### What the mod stores

- `LyricOffsets.txt` holds one offset per cleaned artist and title, in seconds,
  with 0.01 s precision. `NudgeFile.MaxOffsetSeconds` is 600 s. The offset key is
  `TitleClean.Key(artist, title)`; it does not include length, source, or video.
- Tap sync is stored separately. When both exist, the tap shift overrides the
  saved offset. Align clears the tap shift.
- The companion app and the F2 window show `Offset`, `Timing: word timing` or
  `line timing`, and the offset status. The app shows the raw signed value, for
  example `Offset: -30.0 s (default 0.0 s)` and `Positive = words later.`.

### What the mod cannot know

- The mod cannot hear the audio of Spotify, a browser, VLC, or any other program.
  It does not capture the Windows audio output and does not use a microphone.
- Windows media sessions give timing and metadata, not samples or lyrics.
- Unity can read samples only for clips the mod itself plays from its `Music`
  folder.
- No part of the current code detects silence, an intro, a voice, or the start of
  singing.
- The mod cannot know where the extra beginning ends without the player or a lyric
  file that already matches that audio.

## 3. Options, what they need, and what breaks them

| Option | What it needs | What breaks it | Verdict |
| --- | --- | --- | --- |
| **A. Listen and auto-detect the first sung line** | Audio samples in real time; vocal versus music detection; reliable start-of-singing detection; a way to know which lyric line is being sung | Not possible for external players. Even for local files, an instrumental build, a spoken intro over music, backing vocals, effects, and a live crowd all defeat simple loudness or onset checks. It would guess and sometimes be silently wrong. | Do not build. This is not honest or foolproof. |
| **B. Auto-detect "audio started"** | A playback position or a title appearing | It finds when the audio starts, not when singing starts. Browsers may give no position. A seek, rewind, ad, or late detection moves the start. | The clock already starts from this. It does not solve an extra intro. |
| **C. Guess from the length difference** | A reliable track length and a reliable lyric `[length:]` | The difference may come from an outro, a cut verse, a radio edit, or a wrong length tag. Browser lengths are often missing or rounded. Two audio versions of the same song can share a name. | Show it only as an optional hint. Never apply it as an offset. |
| **D. One-key "sync first line"** (already in v1.114.0) | A timed lyric; a playing song; a usable raw position; the correct first lyric line matching the first sung line in the audio; one press near the first sung line | Human timing error of roughly 0.1 to 0.4 s. Pressing late or early shifts the save. The lyric may start at a later verse or use a different recording. A title-only source runs on the mod's own clock, so late detection is baked into the result. Plain untimed lyrics cannot be aligned. The current save is per song name, so two versions collide. | **Best first approach.** It is exact arithmetic, works with every source, never guesses, and works offline. |
| **E. Alternate lyric versions** | Another synced lyric file that fits this audio (for example a video or live version with the intro in its times), or an online record that fits | No such version may exist. The 3 s length rule rejects a normal version when the audio is 30 s longer. The lookup chooses one result and has no version list. The user must find it and select it with `Numpad 6`. | Useful companion, not the first fix. |
| **F. Save the offset per recording** | A stable key for artist, title, and recording; track length from the player or the local file | Length can be missing (title-only source) or rounded. Titles differ by site noise. Old `LyricOffsets.txt` lines have only the song key. | Do it together with the one-key action. |
| **G. Clear labels in the app and F2 window** | Small text changes and optional extra status keys | Nothing technical. The risk is only to leave two different names for the same thing. | Do it in the first build. |

## 4. Recommended approach

### The experience

1. The mod works with no setup, as it does now. There is no wizard and no blocking
   step. A song without an extra beginning needs no action.
2. The F2 window and the companion app use outcome words:
   - Button: **`Sync first line`**
   - Second line under it: **`Press when the first sung line starts`**
   - Before a press, show the target line text, for example
     `First line: "Is this the real life?"`.
   - Show the playback time and its source, for example
     `Playback: 0:38 (Chrome, live position)` or `Playback: 0:38 (own clock, no player position)`.
3. The player presses `F3` (configurable) or clicks the button once as the first
   sung line starts.
4. The mod does exactly one sum. With first line at `0:08` and raw position
   `0:38`, the new offset is `-30.00 s`. Line one appears at once. The words now
   follow `Position - 30.00 s`.
5. The result is saved for this recording. A short confirmation appears in the
   game and the window, for example:
   `In sync. First line now at 0:38. Saved for this audio (-30.0 s).`
   The app status shows the same meaning in plain words, not only the signed
   number. The signed value can stay as a small second label for support.
6. If the press was a little late or early, the existing `-0.1 s` / `+0.1 s`
   nudge corrects it, or the player presses sync again when the line starts.
   `Reset to 0.0 s` or `Numpad 9` removes the offset.
7. Refusals stay honest and name the real reason: no song, paused song, no lyric
   loaded yet, plain untimed lyric, no usable playback time, or offset over 600 s.
   A failed save says it failed and the offset is kept for this session only.
8. **Optional, quiet hint:** when a song starts and has no saved offset, and the
   mod knows both the track length and the lyric length and they differ by more
   than 3 s, show one small hint that hides by itself:
   `This audio is 30 s longer than the lyric file. Long intro? Press F3 when the first line starts.`
   It never changes timing. It can be turned off in settings. If either length is
   unknown, show no hint. This is the only hint; there is no popup and no forced
   step.

### Saving per recording, not only per song

The current key is cleaned artist and title. That means a video with a 30 s intro
and the album version on Spotify share one offset. After syncing the video, the
album version would play 30 s early. This is the main "foolproof" gap in the
current action.

Use a two-level lookup in `LyricOffsets.txt`:

- **Recording key:** song key plus a length bucket when a track length is known
  (for example, rounded to the nearest 2 s or 5 s; pick one and keep it). Save
  aligned offsets here.
- **Song key:** the current artist and title line. Keep reading it as a fallback
  so old files still work. Save here only when the player gives no usable length.

On start, prefer the recording key. If there is no recording key, use the song
key. The window should say which one is active (`saved for this audio` or
`saved for all versions of this song`). Keep the file human-readable and keep
the 0 s, bad-line, and 600 s rules. The exact bucket size is an implementation
choice; it must tolerate the small length changes of the same file on another
player. Exact duration equality will miss too often.

### Why not auto-apply the length difference?

The difference proves only that the played audio and the lyric file have
different lengths. It does not prove the extra time is at the beginning. It also
cannot prove the two files are the same performance. A silent automatic change
could be wrong and the player would not know. The hint can invite a press. Only
the press saves a value.

### What breaks this approach, and what the player sees

- **Late or early press:** the offset is off by that amount. The player can nudge
  by 0.1 s or press again at the right moment.
- **Wrong first line:** if the lyric starts at a later verse than the audio, or
  the audio skips a verse, aligning line one is wrong for the whole song. The fix
  is to select a lyric version that matches (option E), not to guess. Showing the
  first line text before the press helps the player notice this.
- **Different tempo or cuts in the middle:** one constant offset cannot fix drift
  after the first line. The player can re-sync at the first line of a later
  section only if a later "sync to current line" action is added. That is a
  separate change; do not add it to the first build.
- **No live player position:** the mod uses its own clock. Pressing sync at the
  first sung line still lines up line one from that moment, but any time before
  detection is lost. The window says `own clock` so the player knows. `Numpad -`
  can set the clock start by hand.
- **Wrong lyric version from online lookup:** a longer video may not fit the
  normal synced record. The fallback still shows a close name match. The length
  hint and `Numpad 6` give the player a way to see and change this.
- **Plain `.txt` lyrics:** there are no times to align. The action refuses with a
  plain reason. Do not fake line timing for plain text.
- **Keyboard in a headset:** the action needs one hand on the keyboard or the
  desktop window. If Thomas plays in VR, the sync press must happen before the
  flight (song started on the desktop, then put the headset on) or later on a
  controller binding. No controller binding exists today.
- **`F3` key clash:** the code moved old F-row keys to the number pad because
  the game and other mods use the F row. `F3` is still the new default for this
  action. Check it in the game with the other mods Thomas uses. The key is
  configurable.

## 5. Short implementation steps

The first step is small and builds on v1.114.0. Do not change the arithmetic.

1. **Labels and information (first):**
   - Add the first timed line text and the clock source to the control status as
     optional, additive keys. Keep protocol 1 and all old keys unchanged.
   - In the F2 window and companion app, show the target first line, the playback
     time with its source, and the button `Sync first line` with the hint `Press
     when the first sung line starts`.
   - After a successful sync, show `In sync. Saved for this audio.` and a plain
     `NN.N s earlier` summary next to the signed offset.
   - Keep the existing refusal messages and the `align_here` action name.
2. **Per-recording offset key:**
   - Extend `NudgeFile` and `LyricConductor` to look up and save a recording key
     (song key + rounded track length) when length is known.
   - Read old song-key lines as fallback. Keep the 600 s limit, 0.01 s rounding,
     bad-line quarantine, and atomic write.
   - Show which key is in use and add unit checks for two lengths of one song.
3. **Small corrections next to sync:**
   - Keep the `-0.1 s` / `+0.1 s` buttons near `Sync first line`.
   - Add checks that a second press replaces the offset instead of adding to it,
     and that nudging after sync updates the saved recording key.
4. **Optional quiet length hint (last):**
   - Show it only when both lengths are known, the difference is over 3 s, and no
     recording offset is saved. Add an on/off setting. Never apply an offset from
     it.
5. **Alternate lyric versions (separate follow-up):**
   - Show a length-mismatch line in the lyric status. Keep `Numpad 6` for another
     local file. Do not relax the 3 s lookup rule silently. A version chooser is
     a larger change and should not block the sync work.
6. **Checks:**
   - Extend `AlignHereCheck` with per-recording keys, fallback, and label strings.
   - Keep the existing refusal checks.
   - Do not change look, placement, grouping, or word timing rules.

## 6. What Thomas must test on Windows

Use the built build with the game on Windows. For each case, note the song, the
player, the lyric file, and what happened.

### A. Video with a long intro (Chrome or Edge, live position)

1. Play a video with a long instrumental or spoken intro. Let the words run wrong.
2. Press `F3` once as the first sung line starts.
3. Look for: line one starts at the press; the hint says in sync; the offset is
   saved and is negative when the audio is longer than the lyric file; later lines
   stay in time.
4. Seek back and play again. Stop and play again. Close and reopen the game and
   play again.
5. Pass: line one is in time on every replay without another press.

### B. Local file in the `Music` folder (mod-owned clock)

Repeat case A with a local file that has an extra intro. Use the button in the
F2 window and in the companion app on another song. Pass: same result, and the
app shows `word timing` or `line timing` correctly.

### C. Two versions of the same song

1. Sync a video with a 30+ s intro.
2. Play the normal album version of the same song from Spotify or a local file.
3. Pass: the normal version is still in time. This test will fail on v1.114.0
   because the key is song-only. It must pass after step 2.
4. Open `LyricOffsets.txt` and check that the saved lines are readable.

### D. Refusals and undo

1. Press `F3` with no song. Expect `no song playing to align`.
2. Pause a song and press `F3`. Expect `song is not playing`.
3. Use a plain `.txt` lyric and press `F3`. Expect `this lyric has no timed lines to align`.
4. Press `F3` right after a song starts but before the lyric loads. Expect the
   no-lyrics message.
5. Press `Numpad 9` or `Reset to 0.0 s`. Play again. Pass: the song is raw again.
6. Press `F3` a little late, then use `-0.1 s` or `+0.1 s` to fix it. Pass: the
   correction is saved and lasts on replay.

### E. Sources without a live position

If a title-only source can be tried (for example, with the media watcher stopped
and only a browser window title), check that the window says `own clock` and
that the result is not described as exact. If this is hard to set up, skip it and
say so.

### F. Normal song and key check

1. Play a song with no extra intro and do not press sync. Pass: no change from
   the current behavior.
2. Press `F3` on a normal song at the first line. Pass: the saved offset is
   near zero and the words stay correct.
3. Check `F3` does not clash with the game, the VR mods in use, or Steam.
   If it does, change it under `9 - Keys`, `Align first line to now`.

### G. Windows details

Record the Windows version (10 or 11), the player apps and versions, and whether
the media watcher or the direct reader was active. Send these files with any
failure:

- `BepInEx\LogOutput.log`
- `logs\report.txt`
- `LyricOffsets.txt`
- `control\status.txt` if the app is involved
- the lyric file and the song name or link

## 7. What I need from Thomas

1. Which code copy is the base for the next change: the newest copy (v1.114.0,
   which already has the F3 / `align_here` action) or the older copy (v1.46.0)?
   This design uses the newest copy.
2. Test audio: one long instrumental intro, one spoken intro, and one video intro
   before the music, with the lyric files you use. A short list of song names is
   enough if the files cannot be shared.
3. Do you press sync flat-screen, or in a VR headset? If in a headset, do you want
   a controller button later, or is a desktop press before the flight enough?
4. Do you want the quiet "this audio is longer than the lyric file" hint, and
   should it be on by default?
5. Confirm that offsets should be saved per audio recording (artist, title, and
   length) with old song-only lines kept as a fallback. This changes which offset
   a second version of the same song uses.

No code was changed for this design.
