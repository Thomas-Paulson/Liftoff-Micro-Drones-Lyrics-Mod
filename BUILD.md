# Build Liftoff Lyrics

1. Install the .NET 8 SDK or Visual Studio with MSBuild.
2. Open a terminal in this folder.
3. Run `BUILD_AND_INSTALL.bat` to build the plugin, copy it into the game folder and
   check the install. It calls `scripts\build.ps1`, `scripts\install.ps1` and
   `scripts\check.bat`.

If the game is not in the default place, pass the folder:

```
BUILD_AND_INSTALL.bat -GameDir "X:\path\to\Liftoff Micro Drones"
```

To build the plugin only, run:

```
scripts\build.bat -GameDir "X:\path\to\Liftoff Micro Drones"
```

The build command is:

```
dotnet build src\LiftoffLyrics\LiftoffLyrics.csproj -c Release -p:GameDir="X:\path\to\Liftoff Micro Drones"
```

Without the game, fetch the public reference assemblies once, then build with offline
references:

```
bash tools/refs/fetch-lib.sh
dotnet build src\LiftoffLyrics\LiftoffLyrics.csproj -c Release -p:UseOfflineRefs=true
```

4. A good build ends with:

```
OK  dist\LiftoffLyrics.dll
```

5. The DLL must end up in:

```
BepInEx\plugins\LiftoffLyrics\LiftoffLyrics.dll
```

6. Build the companion app and `SourceCheck.exe`, then make the release zip:

```
scripts\build.bat -GameDir "X:\path\to\Liftoff Micro Drones"
scripts\build-sourcecheck.bat
scripts\package.bat
```

The zip is `dist\LiftoffLyrics-1.161.16.zip` and follows `RELEASE-FILES.txt`.

7. Run the offline checks from the built test assembly:

```
dotnet src\LiftoffLyrics.Tests\bin\Release\net8.0\LiftoffLyrics.Tests.dll
```

The companion app has its own check with the game closed:

```
LiftoffLyricsControl.exe --selftest
```

If BepInEx or the game DLLs are missing, the build script prints one red line and stops.
Fix that file or folder, then run it again.
