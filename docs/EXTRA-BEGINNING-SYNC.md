# Extra-beginning sync (1.114.0; per-recording offsets in 1.116.0)

Some audio has an extra beginning before the song itself starts: a long instrumental
intro, a spoken intro, or a video intro before the music. The lyric file still uses the
original song times, so the words can be early by the length of that extra beginning.

## The chosen approach: Align first line to now

There is one explicit action for this. While the **first sung lyric line** is starting,
press the key or click the button **once**:

- In game: press `F3` (configurable in `BepInEx\config\com.freebuff.liftofflyrics.cfg`, section
  `9 - Keys`, entry `Align first line to now`).
- In the companion app (`LiftoffLyricsControl.exe`): on the `Song` tab, click
  `Align first line to now`.
- In the in-game F2 control window: click `Align first line to now`.

With `Remember timing per song` on, the mod saves the offset for this audio length and
uses it from that moment on and on the next play of the same audio length.
With it off, it applies live only and is not saved. From 1.116.0 the saved key is the cleaned artist
and title plus the audio length rounded to a 5 s bucket (for example
`artist|title|240`); old song-only lines are still read as a fallback. The companion app
shows one quiet hint, `Length differs; align if line one is off.`, when the audio and
timed lyric lengths differ by more than 3 s and no offset is active.

## How it works

The lyric clock follows `Position - offset`, so a positive offset shows words later. The
mod knows the first timed lyric line's start time (`FirstLineStart`) and the player's raw
playback position (`Position`). The align action sets:

```
offset = Position - FirstLineStart
```

Example: the lyric file's first line is at `0:08`. The video has 30 seconds of intro
before the song, so the first sung line actually starts when the player says `0:38`.
Press align at `0:38`; the offset becomes `0:38 - 0:08 = +30 s`. The lyric clock now
reads `0:08` at the press and the first line starts right then.

The next time that song plays, the saved `+30 s` offset is restored, so no press is
needed unless the intro length is different.

The action is one press and immediate. There is no waiting for a slow intro, no "maybe"
offset, and no automatic change to other songs.

## Why it cannot be wrong silently

- It does not guess. The mod does **not** try to detect silence, an intro, or when the
  singing starts. It only does the exact arithmetic above from the first timed lyric
  line and the playback position.
- It refuses with a plain message when it cannot be sure:
  - no song playing: `f3: no song playing to align`
  - no lyrics loaded yet: `no lyrics loaded for this song yet`
  - plain lyrics with no timestamped lines: `this lyric has no timed lines to align`
  - paused song: `song is not playing`
  - no usable playback time yet: `no playback time yet`
  - needed offset over 600 seconds: `the needed offset is over 600 s`
- If it saves but the file cannot be written, it says
  `aligned, but could not save the offset` instead of claiming success.
- Pressing it by mistake is visible at once (the words jump to line one) and is easy to
  correct: press it again when the first line really starts, or undo it.

## When it is needed

Use it only when the played audio has an extra beginning before the song's normal
start, for example:

- a music video with a spoken skit, trailer or long instrumental intro;
- a live recording with a longer intro than the lyric file;
- a video with silence or a logo before the music.

It works with both timing modes: **word timing** and **line timing**. It works when the
media player reports a playback position and when the mod runs its own clock from the
first song detection (a browser title with no live position can still be aligned at the
first sung line).

If a song only has plain untimed lyrics, align refuses and names that reason.

## How to undo it

- In game: press `Numpad 9` (`Forget the timing for this recording`). This clears
  the live offset, the saved offset for this recording and the old song-only fallback.
- In the companion app: click `Reset to 0.0 s`.
- In the F2 control window: click `Reset to 0.0 s`.
- Or close the game and remove the song's line from `LyricOffsets.txt`.

All of these clear the live offset and the saved offset for the current recording plus
the old song-only fallback. Other audio lengths of the same song keep their own saved
offsets. The saved offset limit is 600 seconds; a normal single nudge stays within
10 seconds.

## What the app shows

The companion app already shows the current `Offset:` value and the `Timing:` label
(`word timing` or `line timing`). After a successful align, the offset status reads
`Aligned first line to now; saved for this recording.`

No key bindings, grouping, placement, look, or other songs are changed by align.
