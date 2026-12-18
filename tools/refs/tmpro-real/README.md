# Real TextMeshPro for the offline build (developer only — never shipped, never installed)

TextMeshPro is not on nuget.org, so the offline build used to compile against a hand-written
stub (`../tmpro-stub`). A stub can only prove that the names we wrote down are self-consistent;
it cannot prove that they match the assembly in the game. This folder removes that doubt.

## What is here

| File | What it is | Where it came from |
| --- | --- | --- |
| `Unity.TextMeshPro.dll` | **The real TextMeshPro 3.0.6**, compiled from Unity's own source | `download.packages.unity.com/com.unity.textmeshpro/-/com.unity.textmeshpro-3.0.6.tgz`, folder `Scripts/Runtime`, no editor code |
| `UnityEngine.UI.dll` | Unity UI 1.0.0, compiled from source. Needed because every `TMP_Text` derives from `MaskableGraphic` | `github.com/needle-mirror/com.unity.ugui` (the public mirror of Unity's built-in package) |
| `ugui-vertexhelper.patch` | The one local change to that Unity UI source (see below) | written here |
| `build-real-tmpro.sh` | Rebuilds both DLLs from the public sources, with no account and no Unity install | written here |
| `members.txt` | Every member of the old stub, looked up in the real assembly, with the exact real signature | generated with Mono.Cecil |

Assembly facts, read back from the built files:

* `Unity.TextMeshPro`, version `0.0.0.0`, no strong-name key — the same identity the game's copy has.
* It references `UnityEngine.CoreModule`, `UnityEngine.UI`, `UnityEngine.UIModule`,
  `UnityEngine.TextRenderingModule`, `UnityEngine.TextCoreFontEngineModule`,
  `UnityEngine.InputLegacyModule`, `UnityEngine.IMGUIModule`.
* `TMP_Text` derives from `UnityEngine.UI.MaskableGraphic`, `TextMeshPro.renderer` is a
  `Renderer`, and `TMP_Settings.defaultFontAsset` has a getter only — all as the plugin expects.

## Is it really the real TextMeshPro?

Yes for the TextMeshPro API: the code compiled here is the 3.0.6 package source, unmodified.
Three checks back that up:

1. The probe in `../probe/Probe.cs` — a small plugin that touches every Unity, BepInEx and TMP
   member the mod uses — compiles against these DLLs with 0 errors.
2. The mod's own sources compile against these DLLs with 0 errors and 0 warnings.
3. `members.txt` compares all 78 members of the old stub with the real assembly. 76 match
   exactly. The 2 that do not are mistakes in the *stub*, not in the plugin:
   * `AtlasPopulationMode.DynamicOS` does not exist in TMP 3.0.6. The plugin never uses it.
   * `TMP_FontAsset.material` is inherited from `TMP_Asset` in the real assembly. The plugin
     reads `font.material`, which compiles either way.

## What is not the real thing

* **Unity UI is not byte-identical to the game's copy.** Unity UI is a built-in package: it is
  not on the public registry. The mirror used here is version 1.0.0 (Unity 2021.1), and
  `VertexHelper` in it stores vertex UVs as `Vector2`, while Unity 2021.2 and newer store them
  as `Vector4`. The patch changes only that private storage, so the file compiles against the
  Unity 2021.3 reference assemblies in `../lib`. Unity UI is a compile-time dependency here
  only: the plugin references no `UnityEngine.UI` type. The game supplies the real one.
* **The Unity assemblies in `../lib` are the public `UnityEngine.Modules` 2021.3.33 reference
  assemblies**, not the game's 2022.3 files. Same public API for everything the plugin uses,
  but not the same bytes.
* **BepInEx and Harmony are the real official binaries.** `BepInEx.dll`, `0Harmony.dll`,
  `0Harmony20.dll` and `BepInEx.Harmony.dll` in `../lib` are byte-for-byte identical
  (SHA-256) to the files inside `BepInEx_win_x64_5.4.23.3.zip` from the BepInEx v5.4.23.3
  GitHub release:
  * `BepInEx.dll` `9fe4a88d4f949fcdb3222a05c1902fec94f99655501e5eb60408543492ce9884`
  * `0Harmony.dll` `1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031`
  * `0Harmony20.dll` `553f73c1beba0f0401612820e2c5ba44bed2e1ec4db96596daea8b4766477070`
  * `BepInEx.Harmony.dll` `05d5a58c532dcd7e95bcc0835243b133c56954b11847f818c105e5b842e4ade3`

## How to use it

`../refs.props` points `RefsTmProDll` at these files. The offline build is unchanged:

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true
```

The same flags also add `UnityEngine.UI.dll`, because the compiler needs the base class of
`TMP_Text`.

To rebuild the two DLLs from the public sources (needs curl, tar, unzip, patch and a .NET SDK):

```
bash tools/refs/tmpro-real/build-real-tmpro.sh
```

The script downloads both packages again, applies the one patch and writes the two DLLs back
into this folder. Nothing from this folder is ever copied into the game.
