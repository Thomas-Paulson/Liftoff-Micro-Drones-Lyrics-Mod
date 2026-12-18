# Build Liftoff Lyrics

1. Install the .NET 8 SDK or Visual Studio with MSBuild.
2. Open a terminal in this folder.
3. Run:

```
scripts\BUILD_AND_INSTALL.bat
```

This calls `scripts\build.ps1` and then `scripts\install.ps1`.

If you want to set the game folder by hand, run:

```
scripts\BUILD_AND_INSTALL.bat -GameDir "T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
```

The build command is:

```
dotnet build src\LiftoffLyrics\LiftoffLyrics.csproj -c Release -p:GameDir="T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
```

4. A good build ends with:

```
OK  dist\LiftoffLyrics.dll
```

5. The DLL must end up in:

```
BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll
```

6. If BepInEx or the game DLLs are missing, the build script prints one red line and stops. Fix that file or folder, then run it again.