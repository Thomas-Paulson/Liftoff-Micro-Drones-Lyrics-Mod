# Developer handover

This note gives a new developer or helper the current state of Liftoff Lyrics and the
shortest path to build, package and test it.

## What this is

- Liftoff Lyrics, a mod for Liftoff: Micro Drones.
- Lyrics show as 3D neon-style signs around the player, in time with the song.
- This repository holds the source, scripts and docs for release 1.161.70.

## Where the mod lives

- Source and docs: this repository root.
- Built plugin for packaging: `dist/LiftoffLyrics.dll`.
- Release package, when built: `dist/LiftoffLyrics-1.161.70.zip`.
- The installed mod lives in the game folder under
  `BepInEx/plugins/LiftoffLyrics/`.

## Current version

- Version in the source and docs: **1.161.70**.
- Branch: `main`.
- Release zip name: `LiftoffLyrics-1.161.70.zip`.
- The release zip is a build output and is not kept in git. Rebuild it with the
  packaging script before sharing it.

## Main features

- Word styles: Neon, Channel, LED, Block, Metal and Off, plus five 3D sign styles
  (`Painted`, `Rooftop`, `Industrial`, `Marquee`, `Bracket`).
- Lyrics from a browser or player through the Windows media session, from local music
  and lyric files, or from the online lookup.
- Optional emphasis effects, AI emphasis with a user-supplied Groq key, split
  highlighting, HUD docking, flat-screen play, alignment, nudging and a companion app.
- The companion app runs beside the game and talks to the plugin through
  `control/status.txt` and the control protocol.

## Build and run the checks

1. Install the .NET 8 SDK.
2. Open a terminal in this repository.
3. Build the plugin against the game DLLs:
   `scripts/build.bat -GameDir "X:\path\to\Liftoff Micro Drones"`
   It prints `OK  dist\LiftoffLyrics.dll` and builds the companion app.
4. Build SourceCheck, then package:
   `scripts/build-sourcecheck.bat`
   `scripts/package.bat`
   The zip is `dist/LiftoffLyrics-1.161.70.zip`.
5. Run the offline suite from the built test assembly:
   `dotnet src/LiftoffLyrics.Tests/bin/Release/net8.0/LiftoffLyrics.Tests.dll`
   All checks must pass with `0 failed`.
6. On a machine without the game, fetch the public reference assemblies once first:
   `bash tools/refs/fetch-lib.sh`
   The suite then compiles the plugin with `-p:UseOfflineRefs=true`.
7. Run the companion app self-check with the game closed:
   `LiftoffLyricsControl.exe --selftest`
   It must end with `22 checks, 0 failed.` and exit code 0.
8. Run the Windows test sheet once against the built zip:
   `docs/TESTING.md` release check list, then the numbered sections.

Keep the game closed while you change installed files.

## Open known limits

- Some items are checked offline only and still need a real in-game check:
  Rooftop on a real floor, Painted at distance, the AI emphasis toggle, and frame rate
  with several signs on screen.
- The live Windows media session read, window titles and the in-game panel need
  Windows and a running player.
- AI emphasis uses Groq. It is off by default. Each user supplies a key in
  `%APPDATA%\LiftoffLyrics\groq.key`; a key must never go into the repository.

## Where the docs live

- `SETTINGS.md`: every F and numpad key, settings, defaults and file notes.
- `BUILD.md`: build and package steps from source.
- `CHANGELOG.md`: full version history.
- `docs/TESTING.md`: Windows test sheet and offline check map.
- `docs/TUESDAY-CHECK.md`: short handover check.
- `docs/CONTROLS.md`: every key, app button and install step.
- `docs/TROUBLESHOOTING.md`: common problems and what to send.
- `docs/source-routes.md`: where the song comes from.
- `docs/SIGN-STYLES.md`: the sign style design note.
- `docs/lyrics-lookup.md`: online lookup rules.
- `docs/EXTRA-BEGINNING-SYNC.md`: when and how to align the first line.
- `docs/SMOOTH-SPAWN.md`: placement and fade rules.

## First things to read

1. `README.md`
2. `QUICKSTART.md`
3. `INSTALL_1.161.70.md`
4. `docs/TESTING.md` release check list
5. `docs/CONTROLS.md`

## Repository hygiene

- `.gitignore` keeps build output, local test output, reference DLLs and API keys out
  of the tree.
- `.gitattributes` keeps text files at LF and Windows script and project files at CRLF.
- Do not commit generated preview images, old install note copies, local test output,
  music files, real lyric files or API keys.
