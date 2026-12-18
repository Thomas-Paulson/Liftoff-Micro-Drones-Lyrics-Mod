# What keeps the game up

One fault in one part of the mod must never take Liftoff down. Every part is wrapped on
its own. When a part throws, or something it needs is missing, the wrapper catches it,
writes one clear line to `LogOutput.log` and the report, opens the `Numpad 5` panel, and
**turns only that part off for the rest of the run**. The game keeps running and every
other part keeps working, on this song and the next.

There is no global safe mode any more. A failed part is not retried and a new song does
not reset it; only the failsafe timer resets for a new song. The panel shows one line:

```
Parts: 21 on, 2 off: Harmony patches, shader path
```

and one red line per failed part:

```
FAIL  Part shader path: off: no usable text library; neon letters are used
```

The same `Part <name>: off: <reason>` line goes into `report.txt`, and the 30 s failsafe
diagnosis carries one `PASS` or `FAIL` line for every part.

## Entry points the game calls

| entry point | when it runs | what the guard does |
| --- | --- | --- |
| `Plugin.Awake` | once, when BepInEx loads the plugin | catches; writes the reason and stack to the log and a small `report.txt`; the game starts without the mod |
| `Plugin.OnDestroy` | once, when BepInEx unloads the plugin | catches; the shutdown finishes |
| `LyricRuntime.Update` | every frame | catches the whole loop, then runs each step below in its own guard; a failed step never stops the steps after it |
| camera hook / camera poll | every frame | with Harmony this is the prefix on `Camera.FireOnPreCull` / `FireOnPreRender`; with no patches it is `Camera.main` read in `Update`; a throw turns only the camera part off |
| `LyricRuntime.OnGUI` | every frame, for the panel and menu | catches; tries one plain fallback label, then turns the panel off; the words, keys and game carry on |
| `LyricRuntime.OnDestroy` | when the object is destroyed | catches; every cleanup has its own catch, so one stuck object never stops the rest |
| `FlatTagView.OnGUI` | every frame while the test panel is on | catches; the monitor panel goes away |
| `LyricFetcher` worker | on its own thread, for a network lookup | catches; sends the reason and stack to the game thread, which turns only the lookup part off |

## The parts inside a session

All 26 are listed in `Parts.All()`. Each has its own guard, its own note for the
diagnosis, and its own off state.

| part | what it does |
| --- | --- |
| `start` | reads the settings and starts every optional part in its own guard |
| `update` | the whole frame loop; the last catch if a guard itself fails |
| `keys` | reads the keys you press |
| `Harmony patches` | optional camera patches; all-or-nothing, polling path if off or missing |
| `camera` | chooses the eye camera (hooked or polling) |
| `media reader` | reads the Windows media session, watcher file or window title |
| `song file player` | local song file clock |
| `song poll` | combines the sources into the conductor and ticks the own clock |
| `shader path` | TextMeshPro / custom bundle, with neon letters as a separate fallback |
| `lyric library` | local `.lrc`, `.srt`, `.txt` files |
| `lookup` | online lrclib.net lookup and its cache |
| `neon` | neon stroke table and shaders |
| `on-screen text` | the on-screen words |
| `wall paint` | places and paints words in the level |
| `words place` | chooses where the next piece goes |
| `gate words` | the midair gate words |
| `Canvas words` | the world-space Canvas fallback words |
| `panel` | the `Numpad 5` panel and settings menu |
| `flat panel` | the `Numpad *` flat test view |
| `presets` | Small / Medium / Large presets |
| `cost meter` | own-work frame time meter |
| `failsafe timer` | 30 s no-piece diagnosis and one large one-reason line |
| `load self-test` | draws TEST for 2 s 1 m ahead at start and writes `selftest: drawn` or `selftest: failed: <reason>` |
| `demo proof` | `Numpad .` runs the 120-frame idle window and built-in 12 s demo, shows `PROOF drawn/total` and writes `liftofflyrics-proof.txt` with nine PASS/FAIL lines (six existing plus three frame timing lines; delta passes at 0.30 ms or less; a menu-open window is skipped, a game load or scene change marks the timing invalid) |
| `report` | `report.txt`, `liftofflyrics-report.txt`, `liftofflyrics-state.json`, `liftofflyrics-proof.txt` and the failsafe file |
| `shutdown` | disposes every object, each in its own catch |

## Harmony hooks and the polling path

The Harmony patch layer is optional. At load the mod checks both hook targets by
reflection and logs `PASS` or `NOT FOUND` for each, even when patching is skipped. If any
target is missing or any patch throws, all patches are removed and the mod runs on the
polling path: the camera is read from `Camera.main` in `Update`, and the song is read from
the Windows media session on its own background thread. See `docs/hooks.md` for the hook
table and the proof.

## The 30 s failsafe

The failsafe timer starts when a song is detected. If no piece has been drawn within
30 s, one large on-screen line gives the single reason (no lyrics found, media reader off,
draw path off, hook missing, shader off), loud log retries stop, and one page is written
to `liftofflyrics-report.txt` with one line for every part, the hook self-check lines, the
camera and media route, the lyric and word state, the timer, and the last log lines. It
fires once per song. The load self-test does not count as a drawn lyric piece.

## Tests here

The unit tests force each of the 26 parts to throw, one at a time, and prove the guard
keeps the other parts running and writes one report line. The end-to-end run does the same
through the real guard, report and conductor queue, proves the hook self-check on the
Unity references, proves `Install(false)` makes no Harmony instance or patch and runs the
polling path, and starts the media session worker thread. See `PROOF.md`.
