# Liftoff Lyrics 1.66.0 - performance

## Session caps

The 1.58 suite's fake 2 hour session at 90 fps keeps these hard caps: 1024 meshes, 512 materials,
32 textures, 20000 prediction cells and 256 queued words. The check prints the caps and
the start, peak, end-of-run and shutdown counts. Shutdown leaves zero counts.

## Stage costs and budget

Every frame, the mod times its own work in seven named stages:

- `scan surfaces` - finding wall, floor and gate spots for the view.
- `score letters` - checking each letter and scoring the candidate spots.
- `place a word` - building the phrase and placing a word on its spot.
- `build a mesh` - building a word or glyph mesh and its level change.
- `paint` - updating the placed word patches.
- `prediction` - the small move and spot prediction model.
- `overlay` - the on-screen panel, menu and placement overlay.

Each stage keeps the last 600 frames and reports average, worst and p99 in milliseconds.
The whole mod has a budget of **0.5 ms average** and **1.0 ms worst** per frame. The
`Stage budget` line says `PASS` or `FAIL`.

The 1.58 neon look has three quality levels: Low (4 tube sides, 1 glow layer, 1 shadow
copy, 2 standoffs, 0.15 ms per word), Normal (5 sides, 2 glow layers, 1 shadow copy, 4
standoffs, 0.25 ms) and High (6 sides, 3 glow layers, 2 shadow copies, 4 standoffs, 0.30
ms). The 1.58 quality proof measured the warm word build at Low 0.089 ms, Normal
0.133 ms and High 0.123 ms (median of 168 single-word builds with warm glyphs; 0 glyph
builds during timing), all under the stated costs. This came from removing a second full
mesh copy, building the wall shadow in one pass and caching the split glass and gas glyph
parts. The suite checks the budget on each quality level; neon words use a 2600 triangle
target to stay cheap. On a fail it names every stage over budget and the whole mod's
average and worst numbers. See `docs/QUALITY.md` for the full proof.

Where the stage lines land:

- `F9` placement overlay (while open).
- `BepInEx\plugins\LiftoffLyrics\logs\stage-costs.txt` (written with the `F7` report).
- `F7` fault report, `== Stage costs ==` section, plus the `Stage budget` and `Closed UI`
  lines.
- The run report (`liftofflyrics-report.txt` in the game root).

The budget, stage meter and file are always on and cost only a few stopwatch reads per
frame. The `F9` overlay and `F7` report are off or on demand.

## What repeated work is cut

- One mesh is built per unique letter (per style, level and quality) and reused by every
  word. The letter mesh cache and counters are visible in the offline checks.
- Each letter advance width is cached per font size, so the fitter and word builder do not
  read the font again for every word.
- Surface hits for the same camera point, view direction and word are reused for 0.5 s.
  A moved point, a turned view, a new word or an older hit scans again.
- Letters whose box is already off screen skip every visibility, edge, flat and floor ray.
  They are counted as `off screen` and cannot win a spot.
- Only one word mesh builds in a frame. Placement and sign prefetch share the one slot;
  other due words stay queued and build one per frame.

## Song picker with 520 songs

The picker sorts the catalog once when it is applied, then typing filters the sorted
list without a new sort. On the offline suite a 520-song library stays under the 0.5 ms
per-frame budget: open median 0.198 ms (p99 0.217 ms), scroll median 0.003 ms (p99
0.010 ms), typing to search median 0.038 ms (p99 0.076 ms) and select median 0.031 ms
(p99 0.038 ms). The last 10 played songs are kept at the top and saved in `Recent songs`.

## Folder options

The 1.66.0 folder check resolves the song, lyric and cache folders once at start and scans the same lyric folders as before. It adds no per-frame work. The suite prints `3066 checks, 0 failed.`

## Frame smoothing and hitch cost

The 1.65.0 check runs one full line at 90, 72 and 60 fps, and again with a forced 0.4 s
hitch in the middle of the 0.12 s word fade. Every frame step is clamped to 0.5 s and a
step over 0.1 s pauses the fades for that frame. On the final run the largest fade step
was **0.0500** per frame (limit 0.05), the largest position change was **0.000000 m**, and
the worst frame was **0.0110 ms** (budget 0.5 ms). After the hitch the line reads fully
and fades out on time.

## Catch up frame cost

The 1.64.0 catch-up check runs the same full 4 minute song at 90 fps with a dense sheet
(350 lines cued every 0.5 s, faster than the 0.6 s line gate). Stale waiting lines drop
until the oldest waiting line is within 1.5 s of its cue. On the final run **294** lines
started and **56** stale lines dropped; the longest queue wait is **1.500 s** (limit
1.5 s plus one gate), with **0** spot changes, **0** overlap frames and **0** frames
showing more than one line fading in. The worst frame is **0.1076 ms** (budget 0.5 ms).

## Calm arrival frame cost

The 1.63.0 calm-arrival check runs a full 4 minute song at 90 fps with a dense sheet
(350 lines cued every 0.5 s, faster than the 0.6 s line gate). On the final run every
line starts in order with **0** dropped lines and **0** frames showing more than one
line fading in. The longest queue wait is **34.900 s**; the worst frame is **0.0949 ms**
(budget 0.5 ms). Each word fades in over **0.12 s** at its sung time.

## Line takeover frame cost

The 1.62.0 line-takeover check runs a 30 s soak at 90 fps with 600 line spawns on the
final suite run. It counts **0** spot changes, **0** overlap frames and **0** dropped
lines; all 600 lines are placed. The worst soak frame is **0.0066 ms** (budget 0.5 ms).
The blocked fading spot is rejected as `over fading line`, the old line fades over
**0.35 s**, and the wrap fade skew is **0.000 s**.

## Smooth spawn frame cost

The 1.61.0 smooth-spawn check times the line spot choice and fade-in update on the final
suite run at **0.0219 ms** (budget 0.5 ms). It also proves 0 spot changes per line, a
largest per-frame position change of **0.000000 m**, a largest angle change of
**0.0000 deg**, and the 0.25 s fade-in. The chosen spot is **10.2 deg** from the view
centre; the side spot is **44.3 deg**.

## Reading comfort frame cost

The 1.60.0 reading-comfort checks time each new operation on the final suite run:
hold/fade alpha update for 12 pieces **0.0004 ms**, long-line break and both parts placed
**0.1050 ms**, bright current-word range **0.0001 ms**, and skip with queue and ghost clear
**0.0131 ms**. Every one is under the 0.5 ms budget. The long-line check also proves a
5-word line breaks at `steady` into 3.65 m and 3.36 m parts at the same 0.35 m cap height,
and a narrow spot that would shrink the word is refused.

## Closed UI

The song picker (`F8`) and the `F10` self-test cost nothing while closed. Each closed
check is a timed bool test with no loop, no draw and no work call. The `Closed UI` line
shows the closed average for each and the work call count; it says `PASS` when both are
zero and the average is at or under 0.001 ms. It appears on `F9`, in `stage-costs.txt`,
in the `F7` report and in the run report.

## What was measured before

The profiler records one frame while at least one wall word is visible. It stores:

- frame time in milliseconds
- visible words
- total triangles
- draw calls

It is off by default. When off, it costs one bool check per frame and does no other work.

The frame time is the game's own frame time from Unity. It is not a GPU timer. The word,
triangle and draw counts are the wall words only. They do not include the game, the
on-screen words or the gate words.

## Where the frame profile numbers land

Set `Profile frames = true` in `BepInEx/config/LiftoffLyrics.cfg`. Then press `F7` in the
game. The report file is:

`liftofflyrics-report.txt` in the game root (beside `Liftoff.exe`).

Look for the line:

`PASS  Frame profile: min ... ms, avg ... ms, worst ... ms; words ...; triangles ...; draw calls ...`

The same line is in the report after a normal quit. If the setting is off, the line says
`off (set Profile frames to true)`. The fault report from `F7` is
`BepInEx\plugins\LiftoffLyrics\logs\report-<song>-<time>.txt`. It holds the frame profile
line, the stage costs, the word counts and the last 50 events.

The profiler keeps the last 600 frames. It starts again when the game starts.

## Word detail by distance

Each wall word uses one of three mesh levels. Close uses the full tube segments (5 per
outline point). Mid uses fewer (3). Far uses a flat front with a plain return. A small
word stays Close up to 10 m; past 10 m it uses Mid, or Far past 22 m when its letters fill
5% of the view height or less. A word whose letters fill 6% of the view height or more
stays Close at any distance. A 1.5 m and 0.4% view-height guard stops a word at a
threshold from flipping every frame.

A level change is allowed only while the word is fading (or not yet fully shown), never
on a fully visible word. The outline, size and place of the word do not change, so the
switch is not a visible pop. Only one word mesh builds in a frame.

## What a good Quest 3 run looks like

Quest 3 runs at 72, 90 or 120 Hz. At 72 Hz one frame has 13.9 ms. At 90 Hz it has 11.1 ms.

A good run at 72 Hz:

- average frame time 11 to 13 ms
- worst frame under 16 ms
- no repeated spikes over 20 ms
- visible words at the limit (12 by default), or one more while a word fades
- draw calls steady, not climbing over the song

The mod's own work should stay under 0.5 ms on a busy line and under 1.0 ms at its worst.
The `F9` stage lines and `stage-costs.txt` show which stage is high: scan, score, place,
mesh build, paint, prediction or overlay. If a stage is over budget, that line names it.
If the frame is still close to the refresh budget, lower `Visible words`, use the Low
quality preset, or turn off the wall words.

These are target numbers, not measurements from a Quest 3 here. The offline checks do not
run Unity, a headset or the game. Use the `F7` report and `stage-costs.txt` from the
headset to get the real numbers.

## How to get the numbers

1. Open `BepInEx/config/LiftoffLyrics.cfg`.
2. Set `Profile frames = true`.
3. Start the game and play a song with wall words on.
4. Fly so the words are in view for at least 10 seconds.
5. Press `F7`.
6. Open `liftofflyrics-report.txt` in the game root, and
   `BepInEx\plugins\LiftoffLyrics\logs\stage-costs.txt`.
7. Read the `Frame profile`, `Stage budget` and stage lines.

Press `F7` again after another run to replace the numbers with the new 600-frame window.
