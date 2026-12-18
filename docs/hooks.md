# Hooks: targets, self-check and polling path

## What can be verified here, and what cannot

The Liftoff game assemblies are **not present in this workspace**. The offline build and
proof use the Unity 2021.3.33 reference set in `tools/refs/lib` (UnityEngine modules,
BepInEx 5.4.23.3, 0Harmony 2.9.0.0, real TextMeshPro 3.0.6). The real game (Unity 2022.3)
assemblies can only be checked on the PC where the game is installed. The load-time
self-check therefore works by reflection on whatever assemblies are loaded at run time
and never assumes a name was right.

The reference mod in `testout/lyrical-ref/plugin/main.lua` is a ReSkate Lua plugin. Its
camera and draw access are Lua callbacks (`reskate.camera.get`, `reskate.on("tick")`,
`reskate.on("draw")`, `reskate.on("track_changed")`, `reskate.on("music_seek")`), not
.NET methods, so they cannot be Harmony patch targets. The hooks below are the real
Unity methods the mod can patch; the reference mod's camera callback and draw callback
are the source for wanting a pre-render camera read.

## Hook targets

Each target is recorded in `src/LiftoffLyrics.Core/Hooks.cs` (`HookTargets.All()`) and
written to the report and the log as `PASS` or `NOT FOUND`.

| id | assembly | type | method | signature | where it came from |
| --- | --- | --- | --- | --- | --- |
| `camera-pre-cull` | `UnityEngine.CoreModule` | `UnityEngine.Camera` | `FireOnPreCull` | `static void FireOnPreCull(UnityEngine.Camera)` | Unity 2021.3 reference assembly (`tools/refs/lib/UnityEngine.CoreModule.dll`); reference mod `reskate.camera.get` |
| `camera-pre-render` | `UnityEngine.CoreModule` | `UnityEngine.Camera` | `FireOnPreRender` | `static void FireOnPreRender(UnityEngine.Camera)` | Unity 2021.3 reference assembly (`tools/refs/lib/UnityEngine.CoreModule.dll`); reference mod `reskate.on("draw")` |

Both are private engine callbacks on `UnityEngine.Camera` that Unity itself calls before
culling and before rendering. They exist in the Unity 2021.3 reference assembly and were
resolved by reflection there (the E2E proof patches only the 4-byte method body pointer
of engine-provided methods in its probe copy, as LoadCheck does; names and signatures are
unchanged). **They have not yet been seen in the real Liftoff game assemblies.** The
load-time self-check is what will confirm or deny them on his PC.

## Load-time self-check

`GameHooks.Install` calls `HookSelfCheck.Run(HookTargets.All(), loadedAssemblies)` before
anything else. It runs even when patching is skipped (`Install(false)`), and it never
throws into the load path. For every target it writes exactly one line:

```
PASS  Hook camera-pre-cull: UnityEngine.CoreModule / UnityEngine.Camera / FireOnPreCull / static void FireOnPreCull(UnityEngine.Camera) found in UnityEngine.CoreModule. Source: Unity 2021.3 ref + reference mod camera.get
```

or, if the game does not have that method with that signature:

```
NOT FOUND  Hook camera-pre-render: UnityEngine.CoreModule / UnityEngine.Camera / FireOnPreRender / static void FireOnPreRender(UnityEngine.Camera) was not found in loaded assemblies (method static void FireOnPreRender(UnityEngine.Camera) not found on UnityEngine.Camera). Source: Unity 2021.3 ref + reference mod draw
```

The lines go to `LogOutput.log` and to the `report.txt` lines `PASS  Hook <id>: ...` /
`NOT FOUND  Hook <id>: ...`, and to the 30 s failsafe diagnosis under `Hooks:`.

## All-or-nothing patches and the polling path

**1.42.0: polling is the default, not the fallback.** `InitHooks` calls
`GameHooks.Install(false)` unless the config setting `Use Harmony camera hooks` is true
(default false). The self-check still runs on every load and logs every PASS or NOT FOUND
line, but no Harmony instance is created and no patch is made by default. The report and
state JSON say `drawPath: polling` or `drawPath: patched`.

When Harmony is requested, patching is all-or-nothing. If any target is not PASS (for
example `NOT FOUND` or no real method), or if any `Harmony.Patch` throws, every patch is
removed with `UnpatchSelf()` and `_useCameraHook` stays false. The status line is one of:

- `patched 2/2 hook(s)`
- `off: <id> NOT PASS; polling path active`
- `off: patch failed: <reason>; polling path active`
- `off by request; polling path active (camera MainCamera in Update, media on its thread)`
- `off: no hook targets were checked; polling path active`

## The two independent draw paths (1.42.0)

The load self-test draws `TEST` through the main mesh/TMP path first. If that path cannot
create, show or measure the word, it disables the mesh and tries a world-space `Canvas`
with Unity's built-in `UnityEngine.UI.Text` and a built-in or OS font. The exact report
line is `selftest: drawn: mesh`, `selftest: drawn: canvas` or
`selftest: failed: <reason>`. If both fail, both reasons are written to the log and the
report only and the game carries on. The state JSON field `wordPath` is `mesh`, `canvas`
or `none`.

In the game the words use whichever path passed: the normal wall/gate/overlay mesh path
when the self-test says `mesh`, or the world-space Canvas line view when it says `canvas`.
`SelfTestView` and the headless proof share the same `WordDrawRouter` selection rules;
the mesh check rejects a missing/unsupported material shader or font so a broken TMP
setup cannot falsely report `drawn: mesh`. The Canvas words run in their own guarded part,
so a fault in the wall painter cannot stop them. The headless unit proof draws `TEST` and
a known three-line stanza through both paths, forces the Canvas path by disabling the mesh
path, checks `wordPath` in the state JSON for each case, and checks that both failing
keeps both reasons without a throw. The real Unity Canvas view is not executed in this
workspace; it is proved by compilation, the load check and the E2E type checks only.

## The one-key demo proof (1.43.0, timing in 1.44.0)

`Numpad .` (config `KeyProof`) stops the current song line, measures 120 idle frames with
no words drawn, then plays the built-in `DemoTimeline` of 12 fixed words over 12 seconds
from the start, with no music and no internet. `DemoView` draws the same words with
whichever path passed the load self-test: the mesh/TMP path or the world-space Canvas path.
While the demo runs, one small bottom line says `PROOF <drawn>/<total>`; it is removed at
the end. The proof finishes with nine PASS or FAIL lines in `liftofflyrics-proof.txt`: the
six existing lines (plugin loaded, camera found, draw path set, words drawn from the demo,
media session read, report written) followed by the three frame timing lines (`frame: idle
<x> ms avg over 120 frames`, `frame: demo <y> ms avg over the demo`, `frame: delta <y-x>
ms`). The delta line passes when demo minus idle is at or below 0.30 ms and shows the
number either way. Frames with the settings menu open are not measured; a game load or a
scene change marks the run `invalid` with the reason on all three frame lines. The same
nine lines are in `liftofflyrics-report.txt` and the `proof` array of
`liftofflyrics-state.json`. If no word draws, the words line names both paths and their
failure reasons on one line. `Collect.ps1` copies the proof file and names it in
`missing.txt` when absent. The demo timeline is separate from `LyricTrack` and never
replaces a real song. In 1.44.0 the cheap per-frame costs are trimmed too: the Canvas
word stanza is cached per track/line so an unchanged word set causes zero string builds,
each piece reuses one material and one mesh, and text is assigned only when it changes;
the log names the word update count for the 12-second demo (12). The headless unit proof
simulates the run through the production `ProofSession` (its `DemoPlayback` clock and the
120-frame idle plus demo sampling) and the real `WordDrawRouter`, checks all nine PASS
lines with values, checks the 0.30 ms boundary and an invalid move/load with its reason,
checks zero string builds for an unchanged word set, checks a forced both-path failure
names both reasons on one line, and checks the report and state JSON carry the same nine
lines. The real Unity `DemoView`, frame sampling in the game, and the on-screen `PROOF`
line are not executed here; they are proved by compilation, the load check, the headless
simulation and E2E type checks only.

The polling path uses no Harmony patches at all:

- **Camera:** `PollingRoute<Camera>.ReadInUpdate` reads `Camera.main` on every `Update`.
  If it is missing or is an interface camera (`CameraChoice.LooksLikeUi`), the level
  camera picker runs. The counter checks prove every `Update` reads `Camera.main` again,
  with no cached camera.
- **Song:** `WindowsMediaSession` starts a named background thread
  (`LiftoffLyricsMedia`) that reads the Windows media session; the game thread copies the
  latest snapshot without blocking. Off Windows the thread reports why WinRT is missing
  and exits; the watcher-script route then carries the song.

## Proof in this workspace

- `src/LiftoffLyrics.E2E` runs the hook self-check through reflection on the Unity
  references and gets `PASS` for both targets; calls `Install(false)` and proves it
  returns false, creates no `Harmony` instance (`_harmony` is null), creates no patch and
  reports `polling path active`; starts the media session worker thread; and forces a
  throw in each of the 26 parts one at a time through the real `FaultGuard`,
  `FirstRunReport` and conductor queue. `e2e-26` shows the PASS lines.
- `src/LiftoffLyrics.Tests` checks `HookSelfCheck` PASS and NOT FOUND lines, the exact
  timer edges at 30 s, one-shot firing, reset on a new song, cancel after a piece is
  drawn, the diagnosis builder, and the polling route counts.
- `src/LiftoffLyrics.LoadCheck` resolves every type and member the built plugin asks for
  against the real reference assemblies, including `HarmonyLib.Harmony` and
  `UnityEngine.Camera.FireOnPreCull` / `FireOnPreRender`.
- `src/LiftoffLyrics.Sim` runs the shipped placement and paint path headless with no
  Unity and no Harmony.

## Least sure hook

`camera-pre-render` (`UnityEngine.Camera.FireOnPreRender`) is the least sure to exist in
the game: it is a private engine callback and may not be present or callable in the
game's Unity 2022.3 Mono build. The exact report line that would say it is missing is:

```
NOT FOUND  Hook camera-pre-render: UnityEngine.CoreModule / UnityEngine.Camera / FireOnPreRender / static void FireOnPreRender(UnityEngine.Camera) was not found in loaded assemblies (<detail>). Source: Unity 2021.3 ref + reference mod draw
```
