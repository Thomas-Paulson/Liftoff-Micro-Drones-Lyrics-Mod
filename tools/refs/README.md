# Offline reference assemblies (developer only — never shipped, never installed)

These files let the plugin be **compiled and type-checked on a machine that does not have
Liftoff: Micro Drones installed**. They are not part of the mod and must not be copied into
the game folder.

## What is in here

| Path | What it is | Source |
| --- | --- | --- |
| `lib/UnityEngine.*Module.dll` | Real Unity reference assemblies, netstandard2.0 build, assembly version `0.0.0.0` (same as a real Unity player) | nuget.org `UnityEngine.Modules` **2021.3.33** |
| `lib/BepInEx.dll` | Real BepInEx **5.4.23.3** (the version installed in the game) | github.com/BepInEx/BepInEx release `v5.4.23.3`, SHA-256 checked |
| `lib/0Harmony.dll`, `0Harmony20.dll`, `BepInEx.Harmony.dll` | HarmonyX / BepInEx Harmony shims that ship with 5.4.23.3 | same release, SHA-256 checked |
| `tmpro-real/Unity.TextMeshPro.dll` | **Real** TextMeshPro **3.0.6**, compiled from Unity's own package source | `download.packages.unity.com/com.unity.textmeshpro` 3.0.6, `Scripts/Runtime` |
| `tmpro-real/UnityEngine.UI.dll` | Unity UI 1.0.0 from source, compile-time base class of `TMP_Text` only | `github.com/needle-mirror/com.unity.ugui` |
| `tmpro-real/members.txt` | Every member of the old stub, looked up in the real TMP assembly | generated |
| `refs.props` | MSBuild file that adds all of the above as `Reference` items with `Private=false` | — |
| `probe/` | A small BepInEx plugin that uses every Unity/BepInEx/TMP member the real plugin needs. If it builds, the API surface is correct | — |

There is no stub any more. Up to 1.5.0 the build compiled against a hand-written
`Unity.TextMeshPro` stub, and that stub declared `TMP_FontAsset.material` as a property while the
real assembly inherits it as a field from `TMP_Asset`. The plugin therefore emitted a call to a
getter that does not exist in the game, which `src/LiftoffLyrics.LoadCheck` now finds. The stub
is deleted; the build uses the real assembly.

## How to use it

In the plugin `.csproj`, import the props file only for the offline check:

```xml
<Import Project="..\..\tools\refs\refs.props" Condition="'$(UseOfflineRefs)' == 'true'" />
```

Then, without the game:

```
bash tools/refs/fetch-lib.sh
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release /p:UseOfflineRefs=true
```

Rebuild the real TextMeshPro and Unity UI DLLs from the public sources:

```
bash tools/refs/tmpro-real/build-real-tmpro.sh
dotnet build tools/refs/probe/Probe.csproj -c Release      # API sanity check
```

## API notes found while building this (differences from the usual assumptions)

* `TextMeshPro.renderer` is typed **`Renderer`**, not `MeshRenderer`.
* `TMP_Text.fontSharedMaterial` is `virtual Material`; assigning it swaps the shared
  material (no clone). `TMP_Text.color` is an override of `MaskableGraphic.color`.
* `TMP_Text.ForceMeshUpdate(bool ignoreActiveState = false, bool forceTextReparsing = false)`.
* `TMP_Settings.defaultFontAsset` has a **getter only**.
* `TMP_FontAsset.material` is a **field on `TMP_Asset`**, not a property of `TMP_FontAsset`.
* `TMP_FontAsset.CreateFontAsset(Font, int samplingPointSize, int atlasPadding,
  GlyphRenderMode, int atlasWidth, int atlasHeight,
  AtlasPopulationMode = Dynamic, bool enableMultiAtlasSupport = true)`.
* `AtlasPopulationMode` in 3.0.6 has only `Static` and `Dynamic`.
* `GlyphRenderMode` lives in `UnityEngine.TextCore.LowLevel` and already exists in
  `UnityEngine.TextCoreFontEngineModule` — do not stub it.
* `ShaderUtilities.ID_*` ids are avoided: the plugin uses the literal shader property
  names `_OutlineWidth`, `_OutlineColor`, `_FaceColor`, `_FaceDilate`.
* `Input` is in `UnityEngine.InputLegacyModule`, `Physics` in `UnityEngine.PhysicsModule`,
  `Font`/`TextMesh` in `UnityEngine.TextRenderingModule`.
* `Camera.onPreCull` is a static event (`Camera.CameraCallback`), usable to find the camera
  that actually renders.

## Size / git

`lib/` is about 3.8 MB and `tmpro-real/` about 0.6 MB of third-party binaries. Leave them out
of the shipped zip; they are only needed by a developer who wants to compile without the game.
