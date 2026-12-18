# Load-and-resolve check (developer only, never shipped)

This is the proof that the finished `LiftoffLyrics.dll` will not fail to load in the game
because a type or a member is missing. A clean compile is not that proof: the offline build
compiles against stand-in assemblies, and a stand-in can declare a member that the real one
does not have. The compiler is happy, the build is clean, and the game throws
`MissingMethodException` the moment the plugin is loaded.

This check resolves the plugin's metadata against the real assemblies instead.

## Run it

```
dotnet build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true
dotnet run --project src/LiftoffLyrics.LoadCheck -c Release
```

Exit code 0 = every reference resolved. Exit code 1 = something is missing, and the missing
member is printed with the type, the method and the IL offset.

Arguments (both optional):

```
dotnet run --project src/LiftoffLyrics.LoadCheck -c Release -- [plugin.dll] [reference folder]
```

`--verbose` also prints the per-file engine reference list.

## What it does

1. Copies the plugin and every reference DLL into one temporary folder, so the load cannot
   pick up a different copy from somewhere else on the machine.
2. Loads the plugin DLL in a .NET 8 host and forces every type to load: base types,
   interfaces, fields, properties, events, parameters, local variables.
3. Walks the IL of every method of every type (nested and compiler-generated types too) and
   resolves every metadata token: `ResolveType`, `ResolveMethod`, `ResolveField`,
   `ResolveMember`. This is the step that a stub cannot fake.
4. Checks every assembly reference the plugin declares, and prints the version that was found.

## Two adjustments, and why they do not weaken the check

**Engine method bodies.** The Unity reference assemblies (`UnityEngine.*Module.dll`) contain
engine-provided methods that also carry IL. Mono in the game accepts that. The .NET test host
refuses it with `Internal call method with non_NULL RVA`. In the *copied probe files only*, the
4-byte body pointer of those methods is set to zero. Names, signatures and table rows are not
touched, so a lookup for a member is still a lookup in the real metadata. The plugin DLL is
never modified.

**Generic types.** A method inside a generic type definition (`TextPool<T>`) cannot resolve its
own members without a closed type, so it is resolved once as `TextPool<object>`. Same IL.

## What it has already found

Run against the stub that the 1.5.0 build used, it fails with:

```
LiftoffLyrics.TextRig.IsUsable IL+10 token 0x0a000112:
  MissingMethodException: Method not found: 'UnityEngine.Material TMPro.TMP_FontAsset.get_material()'
```

The stub declares `TMP_FontAsset.material` as a **property**. Real TextMeshPro 3.0.6 declares
`material` as a public **field** on `TMP_Asset`. The plugin therefore emitted a call to a
getter that does not exist in the game's assembly. In the game this would throw while the text
rig is created, and the mod would log "Text could not be created" and do nothing.

The fix is in the stub, not in the plugin: declare the field on a `TMP_Asset` base class, as the
real assembly does, then rebuild. Verified here: after that change the plugin builds to a field
load, and this check passes with 0 missing.

## Limits

* It proves that every type and member **exists** with the right signature. It cannot prove
  that a member **behaves** the same, that a shader name exists in the game's bundle, or that
  Unity accepts a serialized field at runtime.
* The reference assemblies are Unity 2021.3 / Unity UI 1.0.0 / TextMeshPro 3.0.6. The game ships
  Unity 2022.3. A member that only exists in 2022.3 is not in this picture; a member that only
  exists in 2021.3 would be missed by the game and is therefore in this picture. Build against
  the game's own `Managed` folder for the release, as `BUILD_AND_INSTALL.bat` does.
* It does not run any game code, any Unity engine method or any XR call.
