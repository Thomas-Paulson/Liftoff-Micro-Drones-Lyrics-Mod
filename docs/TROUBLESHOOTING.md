# Liftoff Lyrics - troubleshooting

This page helps you find and fix the common problems with Liftoff Lyrics.
Keep the game closed while you change files.
All plugin files and folders are under:

`<game folder>\BepInEx\plugins\LiftoffLyrics\`

The two files to check first for most problems are:

- `BepInEx\LogOutput.log` - the log of the mod and the game.
- `logs\report.txt` - the short report shown by the control app.

The control app reads `control\status.txt`. The mod writes it while the game
runs. The per-song timing file is `LyricOffsets.txt`, next to the plugin.
Your lyric files are in `lyrics`. Your local song files are in `Music`.

## 1. No lyrics show at all

**What you see:** A song plays, but no words show in the world or on the HUD.
The `Numpad 5` corner panel or the control app shows one of these lines:

- `no lyrics found for this song`
- `no lyric file in the lyrics folder`
- `no readable lyric file`
- `local lyrics are off`
- `no song playing`

The log may also show `Lyrics: folder not found:`, `Lyrics: could not read`,
`the bad or empty lyric file was skipped.`, `Lyric file is empty:`,
`Lyric file is corrupt:`, or `media watcher could not start`.

**Check first:** Look at the `Numpad 5` panel and check that the `lyrics`
folder has a lyric file for the playing song. A good file name is
`Artist - Song.lrc`. The folder also accepts `.srt`, `.vtt` and `.txt`.

**Fix:**

1. Press `Numpad 5` to open the corner panel. Read the problem line.
2. Make sure the song is actually playing. If you use a local file, put it in
   `Music` and open the song picker with `F8`.
3. Put a matching lyric file in `lyrics`. Use the same artist and song name
   as the playing song. Press `Numpad 6` for a short press to try the next
   lyric set or file.
4. To get fresh lyrics online, hold `Numpad 6` for 0.7 s, or press it twice
   within 0.8 s. Online lookup must be on in the BepInEx config.
5. If there is no song source at all, press `Numpad -` to start the words at
   0:00 while your player plays the song.
6. Check `BepInEx\config\com.freebuff.liftofflyrics.cfg` if the `Lyrics folder` points to a
   different folder. Put it back to `lyrics` when in doubt.
7. Check `BepInEx\LogOutput.log` for the line `Lyrics: folder not found:` or
   `Lyrics: could not read`. If the log says
   `Problem: no song is playing after 10 s. Start a song, or press F7 / Numpad Enter for the report.`,
   the mod cannot see your player. Start playback in one player and try again.

## 2. The wrong song's lyrics show

**What you see:** The words belong to a different song or artist. The control
app `Song` line, `control\status.txt`, or the `Numpad 5` panel names another
song. The log line starting with `Lyrics:` names the file that was chosen.

**Check first:** Check the `Song` and `Source` lines in the control app,
`control\status.txt`, or the in-game control window (`F2`). Make sure the mod
sees the right artist and title.

**Fix:**

1. Play the song from one player only. Close other players or browser tabs
   that also report a song.
2. Open the song picker with `F8` and choose the right local song from `Music`.
   A local file name should be `Artist - Song.mp3`, `Artist - Song.ogg` or
   `Artist - Song.wav`.
3. If the song name is right but the words are wrong, press `Numpad 6` for a
   short press to go to the next lyric set or file.
4. Hold `Numpad 6` for 0.7 s, or press it twice within 0.8 s, to ask for a
   fresh online set for this song.
5. Look in `lyrics` for an old or wrong file with a similar name. Rename or
   remove it, then press `Numpad 6` again.
6. Check `LyricOffsets.txt` for a line for the wrong song. Each line starts
   with `artist|title` and then a tab and seconds. Remove a wrong line while
   the game is closed.
7. Check `logs\report.txt` for the `Song:` and `Source:` lines. Check
   `BepInEx\LogOutput.log` for the `Lyrics:` line that names the chosen file.

## 3. Lyrics are early or late

**What you see:** Words appear before or after the singer. The control app
`Offset` line is not 0.0 s. The `Numpad 5` panel shows a `Shift:` value. The
log may show `Timing: LyricOffsets.txt not found; offsets default to 0.0 s.`,
`Timing: LyricOffsets.txt is corrupt`, `Timing: LyricOffsets.txt has bad data`,
or `Timing: LyricOffsets.txt could not be saved`.

**Check first:** Check the `Offset` line in the control app or the `Shift:`
line on the `Numpad 5` panel. Then check `LyricOffsets.txt` next to the plugin.

**Fix:**

1. Press `Numpad 7` to move the words 100 ms earlier. Press `Numpad 8` to move
   them 100 ms later. Positive is later. Nudging stops at +/-600.0 s and shows
   `offset must be between -600.0 and 600.0 s`.
   If you saved an offset with 1.122.0 or earlier, that version had the sign
   backwards. Existing unmarked lines are left unchanged and never flipped, so an
   old positive value now moves words later, opposite of before. The companion
   app shows a one-time notice when an unmarked file loads; saving writes the
   `format 2` marker. The app remembers that it showed this notice in
   `control\old-timing-notice.txt`; it stays away on later app starts until
   `LyricOffsets.txt` or `Songs.txt` changes. If the `control` folder is not writable,
   the notice shows once per app run and the app still works without an error.
   Press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again. Values saved by 1.123.0 or newer are already correct.
2. In the control app, use `-1.0 s`, `-0.1 s`, `+0.1 s` or `+1.0 s`, then press
   `Save offset for this recording`.
3. Press `Numpad 9` to forget the timing for this recording. This also clears a tap
   shift saved for the song, the saved offset for this recording and the old
   song-only fallback. Start again from 0.0 s.
4. Use tap sync with `F1`: the first press turns tap sync on. Press `F1` on the
   beat of a line. `Ctrl` with `F1` forgets the tap shift for this song.
5. Open `LyricOffsets.txt` with Notepad. A good line is one key, one tab, and a
   number of seconds. The new key is `artist|title|length` (the audio length in
   a 5 s bucket); old `artist|title` lines still work as a fallback. Positive is
   later. Keep the number between -600.0 and 600.0 seconds. Delete a bad line and
   save the file as UTF-8.
6. Check `Songs.txt` next to the plugin. It keeps the tap shift for each song.
   A bad tap line can make the words early or late. Remove the line while the
   game is closed.
7. If the words still do not match, the lyric file may be for another version
   of the song. Press `Numpad 6` to pick another set.
8. For a music video or audio with an extra beginning (long intro, spoken intro or
   video intro), press `F3` once while the first sung lyric line is starting, or
   click `Align first line to now` in the control app or F2 window. The mod saves
   the exact offset for this audio length when `Remember timing per song` is on.
   With it off, the offset applies live only and is not saved. It does not guess
   an intro; if there is no timed lyric, the song is paused, or there is no
   playback time, it says so with a short message. Press `Numpad 9` or
   `Reset to 0.0 s` to undo it.

## 4. No words appear in the world, and they only show on the HUD

**What you see:** Words only show at the edge of your view or in the HUD area.
No signs show on the walls. The `Numpad 5` panel may say `the level words are off`,
`all words are off for the cost meter`, `the style is Off`, or
`No game camera found yet. Words are painted from the drone camera, so they will start once you fly.`.
The hint may say `word style is off`.

**Check first:** Press `Numpad 5` and check whether the level words are on.
Then press `Numpad 1` to turn the level words on or off.

**Fix:**

1. Press `Numpad 1`. The log line `Words on the level are`
   means the world words were turned off. Press it again to turn them on.
2. Press `Numpad =` if all words were turned off for the cost meter. It turns
   all words off, then back on. Look for `all words are off for the cost meter`.
3. Look near the middle of a wall in front of you. The mod places words on
   walls or surfaces in the world, not over the HUD text.
4. Press `Numpad 2` to turn the on-screen lyric line on or off. It logs
   `Keys: on-screen lyrics on.` or `Keys: on-screen lyrics off.` It does not
   turn the world words back on; use `Numpad 1` for that.
5. In the control app, open `Words & HUD` and turn `HUD docking` and
   `Occlusion docking over 35% hidden` off. Then words stay on the wall when
   they leave your view or are partly hidden. With docking on, the docked word
   sits centre-left and slides smoothly from its wall spot to the HUD. If it pops in or sits top-left, check that the installed plugin and control app are 1.161.30.
   If a HUD line is missing a word from the gap (for example `with` in `Never a frown with golden brown`), check that the installed plugin is 1.161.30.
   If duplicate HUD words show or a word hidden by an object does not dock, check that the installed plugin is 1.161.30.
   If an extra intro makes the words early, press `F3` once when the first sung line starts (or click `Align first line to now`); `Numpad 9` undoes it if needed. With `Remember timing per song` on, the mod saves the offset for this audio length, so the album version and a long-intro video of the same song keep separate offsets; with it off, it applies live only and is not saved. Old song-only lines still work as a fallback.
   If the app shows `Length differs; align if line one is off.`, the audio and timed lyric lengths differ by more than 3 s and no offset is active; press `F3` once at the first sung line if the words are early. The line is a quiet hint only and does not change timing.
   The control app shows `Timing:` with `word timing` or `line timing` beside the lyric
   line. `Timing:` followed by - means no lyric line is active or the app and mod versions
   do not match. If the words still spread across the centre, or the timing label is wrong, tell
   me which song is playing and send the `Lyrics:` lines from BepInEx\LogOutput.log.
6. Press `Numpad 3` to check gate words separately. Gate words are the words
   between the gates. They are not the wall words.
7. If the log says `No game camera found yet.`, load a level and start flying.
   If it says `the style is Off`, turn the word style back on with
   `Numpad 4` or `F6` and check the log.
8. For a monitor test only, press `Numpad *` to cycle the flat view through
   walls, gates and off. It switches off in VR.

## 5. The control app says it cannot reach the mod

**What you see:** The control app shows `Game not running`,
`Game running - waiting for status`, `Status: waiting for the mod status file`,
`Status file is old; waiting for the mod.`, `Status file is corrupt:`,
`Plugin folder not found`, with the plugin folder instruction in the footer.
The mod log may show `Control status:`, `status file is read-only`, or
`Control bridge could not start:`.

**Check first:** Start the game and load a level. Then check that
`control\status.txt` exists and has a new time in it.

**Fix:**

1. Start the game. The control app works with the game closed, but it cannot
   show live game status without the mod.
2. Open the app from `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsControl.exe`,
   or put it back in that folder if you copied it somewhere else.
3. If the app says `Game not running`, start Liftoff and load a level.
4. If the app says `Game running - waiting for status`, wait a few seconds.
   Then check that `control\status.txt` exists under the plugin folder.
5. If the status file is old, the game may be paused, stuck or closed. Close
   the game fully, start it again and load a level.
6. If the status file is corrupt, the mod backs it up as
   `control\status.txt.bad-<time>` and writes a fresh one. If the status file
   is read-only, clear the Read-only tick in its Properties, or check the
   `Control status:` line in `BepInEx\LogOutput.log`.
7. Check `BepInEx\LogOutput.log` for `Control bridge could not start:`. If the
   `control` folder is read-only or blocked, make it writable.
8. If the app shows `Status file is corrupt:` or
   `status file is corrupt; waiting for the mod`, wait for the mod to write a
   fresh status file. If it stays, send the app footer line and the log.
9. An old command file is ignored, backed up as `.bad-<time>` and removed after
   10 s. The log shows `Control command ignored:` and
   `The file is old or bad; it is removed after 10 s.` You do not need to do
   anything.

## 6. A file was skipped or backed up as `.bad-<time>`

**What you see:** A file with the same name as a mod file and a `.bad-<time>`
ending. Examples are `LyricOffsets.txt.bad-20261217-103346`,
`status.txt.bad-20261217-103346` and `logs\report.txt.bad-20261217-103346`.
The log has one plain line for the file. Common lines are:

- `Settings: no settings file yet; defaults are used.`
- `Timing: LyricOffsets.txt is corrupt`
- `Timing: LyricOffsets.txt has bad data`
- `Timing: LyricOffsets.txt could not be saved`
- `Songs: Songs.txt not found; the normal look is used.`
- `Songs: Songs.txt is corrupt`
- `Lyrics: folder not found:`
- `Lyrics: could not read`
- `the bad or empty lyric file was skipped.`
- `the song folder could not be read:`

**Check first:** Open `BepInEx\LogOutput.log` and read the one line for that
file. It says if the file was missing, empty, corrupt, read-only, had the
wrong encoding or had a value that was too big.

**Fix:**

1. Keep the `.bad-<time>` file until you have sent it. It is the old file, not
   the new file. The mod starts a fresh file with a good default.
2. To fix a text file, open it with Notepad. Save it as UTF-8. Remove broken
   letters, empty lines with no data, and very large numbers. Then rename it
   back to the real file name while the game is closed.
3. For `LyricOffsets.txt`, use one line for each recording:
   `artist|title|length`, then a tab, then seconds (old `artist|title` lines still
   load as a fallback). Positive means later. The largest
   saved offset is 600.0 s (a normal single nudge stays within 10.0 s). A bad
   line is backed up; good lines are kept. A missing
   file gives 0.0 s with the line
   `Timing: LyricOffsets.txt not found; offsets default to 0.0 s.`.
4. For a lyric file, save it as UTF-8, do not leave it empty, and use `.lrc`,
   `.srt`, `.vtt` or `.txt`. A Latin-1 file with accents is read with a plain
   note; it is not skipped. A file with broken bytes is skipped with
   `Lyrics: could not read` and
   `the bad or empty lyric file was skipped.`.
5. For `LyricOffsets.txt` or `Songs.txt`, remove the broken line and save.
   For a whole bad file, let the mod make a fresh one and start with 0.0 s or
   the normal look.
6. If the log says `Timing: LyricOffsets.txt could not be saved`, clear the
   Read-only tick on `LyricOffsets.txt` or its folder. The offset still works
   for the current session.
7. For `Music`, a missing folder is made for you. An empty or corrupt playlist
   is skipped with one plain note. A bad `Music` path gives
   `the song folder could not be read:`. Check the `Song folder` in
   `BepInEx\config\com.freebuff.liftofflyrics.cfg`.
8. If a file is missing, it does not get a `.bad-<time>` copy. The mod uses a
   default and says so once. For example:
   `Settings: no settings file yet; defaults are used.`.

## 7. F10 report missing

**What you see:** You press `F10`, but `logs\report.txt` is not there. The
control app `Debug` tab says
`logs\report.txt: not found. Run F10 in the game to write it.`. Or the game root has
no `liftofflyrics-report.txt`.

**Check first:** Check the folder `BepInEx\plugins\LiftoffLyrics\logs`. Press
`F10` in a level. That opens the placement self-test and writes
`logs\report.txt` at once. While the screen is open, `Numpad Enter` or `Enter`
saves `logs\selftest-<time>.txt` and updates `logs\report.txt`.

**Fix:**

1. Load a level first. `F10` opens the placement self-test screen. The mod
   writes `logs\report.txt` when the screen opens. The report has the mod
   version, BepInEx version, game version, VR or flat, song, lyric file name,
   style, playback rate, offset, placed word count, frame rate average, the last
   200 log lines and the F10 checks. It is about 64 KB at most; the oldest log
   lines drop first. It never includes the Windows user name, full folder
   paths, Steam id, IP address or headset serial; song and lyric names are file
   names only.
2. While the screen is open, press `Numpad Enter` or `Enter` to save
   `logs\selftest-<time>.txt` and update `logs\report.txt`.
3. Close the self-test screen with `F10` or `Esc`. Then press `F7` or
   `Numpad Enter` to write the first-run report to the game root:
   `liftofflyrics-report.txt` and `liftofflyrics-state.json`. That key also
   writes a bug report such as `logs\report-<song>-<time>.txt`.
4. Check `BepInEx\LogOutput.log` for:
   - `Report: wrote logs\report.txt.`
   - `Report: could not write logs\report.txt:`
   - `Report file: wrote`
   - `Report file: could not write in`
   - `Self-test: could not write logs\selftest-<time>.txt:`
   - `Failsafe: no piece drawn 30 s after a song was detected; wrote`
5. If the log says it could not write, clear the Read-only tick on the `logs`
   folder and on `logs\report.txt`, check free disk space, and try again. The
   mod logs what failed and what to do, and keeps running.
6. If `logs\report.txt.bad-<time>` exists, the old report was corrupt. The mod
   saved a copy and wrote a fresh one. Send the `.bad-<time>` file too.
7. In the control app `Debug` tab, press `Show report` or `Open report` to
   check `logs\report.txt`. If the app cannot find the plugin folder, put the
   app back in `BepInEx\plugins\LiftoffLyrics\`.
8. Normal play logs one start line and errors only. For a fault, open F2
   `Debug` and turn `Diagnostic log` on (or set `Diagnostic log = true` in
   `BepInEx\config\com.freebuff.liftofflyrics.cfg` and restart). It adds
   detail for 120 seconds and turns itself off. The mod log is
   `logs\LiftoffLyrics.log`; it is capped at 256 KB and rolls to one old copy,
   `logs\LiftoffLyrics.log.old`.

## Files to send

When you ask for help, send these files:

- `BepInEx\LogOutput.log`
- `logs\report.txt`
- the newest `logs\report-<song>-<time>.txt` or `logs\selftest-<time>.txt`
- `control\status.txt` if the control app has a problem
- `LyricOffsets.txt` if the problem is timing
- any `.bad-<time>` files named in the log

You can run `Collect.bat` in the game folder to make `send-me.zip` with the
main files. Tell me the song, what you did, and what you saw.
