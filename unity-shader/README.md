# Liftoff Lyrics custom shader bundle

This is the small Unity project that builds the optional custom TMP SDF shader. The mod is
shipped with the custom path **off**: it uses the game's TextMeshPro glow and needs nothing
from Unity. Turning the custom shader on is a separate choice.

The shader has, per pixel:

- a four-stop stroke gradient that scrolls;
- a soft outer glow and a soft inner glow;
- a bevel lit from the distance-field offset;
- only the TMP font atlas, with no other texture and no new art.

The reference numbers and their source lines are comments in
`Assets/LiftoffLyrics/Shaders/LiftoffLyricsTMP.shader`.

## What you need

- Windows.
- Unity **2022.3 LTS**, any patch level (the project file names 2022.3.62f1; Unity Hub offers
  to open it with another 2022.3 patch if that is what you have).
- The game folder that contains `BepInEx` and `Liftoff Micro Drones.exe`.

## Three steps at the PC

1. Put the whole `unity-shader` folder inside the game folder, beside `BepInEx`. Its path is
   then, for example,
   `D:\SteamLibrary\steamapps\common\Liftoff\unity-shader`. Keep the folder name.
2. Open that folder as a project in Unity Hub with Unity 2022.3 LTS. Wait for the first
   import to finish. The Project window shows `Assets/LiftoffLyrics`.
3. In Unity's menu bar click **Liftoff Lyrics > Build shader bundle**. Unity builds the
   Windows asset bundle and copies it into the mod's plugin folder:
   `BepInEx\plugins\LiftoffLyrics\LiftoffLyricsShaders.bundle`.

Then start the game. Press **Numpad 0** to open the settings menu and change
**Custom TMP shader** from `off` to `on`. The next painted words, on-screen line and gate words
use the custom shader. The setting is saved when the menu closes.

## What a successful build shows

In the Unity Console:

```
Liftoff Lyrics: PASS built Liftoff Lyrics/TMP SDF Custom and copied it to
...\BepInEx\plugins\LiftoffLyrics\LiftoffLyricsShaders.bundle
```

The file `LiftoffLyricsShaders.bundle` exists beside `LiftoffLyrics.dll`. Its size is about
one kilobyte or more; it starts with the bytes `UnityFS`.

In the game, with the setting on, `report.txt` has a line like:

```
PASS  Text shader  shader Liftoff Lyrics/TMP SDF Custom from
      ...\BepInEx\plugins\LiftoffLyrics\LiftoffLyricsShaders.bundle
```

The corner panel (Numpad 5) shows the same `Shader:` line. The words should show a moving
four-colour gradient, a soft glow, and a lit bevel. The bright sung layer stays flat, so it
does not get a second glow. **F6** still cycles the word style on either path.

With the setting off, or with no bundle, the line says the custom shader is off or why the
bundle is missing, and the words keep the built-in eight-layer halo (or the Neon ring when TMP has no
glow). No exception is thrown.

## If the shader does not load

1. Check that `LiftoffLyricsShaders.bundle` is in
   `BepInEx\plugins\LiftoffLyrics\`, beside `LiftoffLyrics.dll`, with exactly that name.
2. In the game press Numpad 0 and turn **Custom TMP shader** on. The report and panel say
   `bundle missing`, `bundle not usable`, or `has no shader named ...`.
3. Send these three things:
   - `BepInEx\LogOutput.log`
   - `BepInEx\plugins\LiftoffLyrics\report.txt`
   - the exact red Unity Console line, and whether the `.bundle` file is there.

The shader is compiled by Unity on the PC, not by the mod. If Unity's Console names a shader
compile error, send that line too: it points at the exact shader line to fix.

## Project layout

```
unity-shader/
  Assets/LiftoffLyrics/Shaders/LiftoffLyricsTMP.shader   the shader
  Assets/LiftoffLyrics/Editor/BuildShaderBundle.cs       the menu item
  Packages/manifest.json                                 TextMeshPro
  ProjectSettings/ProjectVersion.txt                     Unity 2022.3
```

The editor script writes a normal Unity asset bundle. The mod loads it with
`AssetBundle.LoadFromFile`, finds the shader by the exact name
`Liftoff Lyrics/TMP SDF Custom`, and swaps the text material only when the master setting
is on. If anything is missing it keeps the built-in eight-layer halo and writes the reason to `report.txt`
and the panel.
