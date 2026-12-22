# Handover for a fresh local chat

This note gets a new local chat running on this repo with no migration from Cloud.
Work only in this repo. Do not touch `D:\` unless you are told to.

## What this is

- Liftoff Lyrics, a mod for Liftoff: Micro Drones.
- Lyrics show as 3D neon-style signs around the player, in time with the song.
- This repo is the source and docs for release 1.161.16.

## Where the mod lives

- Source and docs: this repo root.
- Built plugin lands here for packaging: `dist/LiftoffLyrics.dll`.
- Released bytes, when present, live in `dist/LiftoffLyrics-1.161.16.zip`.
- The mod itself installs into the game folder, not this repo:
  `BepInEx/plugins/LiftoffLyrics/` inside the Liftoff Micro Drones folder.

## Current version and last release

- Current version in this repo: **1.161.16**.
- Current HEAD: `aa44cd6 Release 1.161.16: hold finished lines a little longer, off by default`.
- Branch: `main`.
- Tag for the last release: `v1.161.16`.
- Last release zip name: `LiftoffLyrics-1.161.16.zip`.
- Last release SHA-256 from the prior release run: `5d4177e7c7e4bc80b157c5a6df192dc6f93265dff9742b37f82a6889827f9d2b`.
- This repo does not currently hold that zip or a fresh SHA-256 file for it, so do not quote a new hash from this tree until you rebuild and check it.

## What changed recently, one line each

- 1.161.16: hold finished lines a little longer, off by default.
- 1.161.15: quiet while paused or in a menu, off by default, no release.
- 1.161.14: on-demand status card in the bottom-right, off by default, no release.
- 1.161.13: companion app remembered song data list and clear, no release.
- 1.161.12: keep the middle of the view clear, off by default, no release.
- 1.161.11: companion app export and import of per-song data, no release.
- 1.161.10: nudge the current line by hand, off by default, no release.
- 1.161.9: remember the look per song, off by default, no release.
- 1.161.8: faint next-line preview, off by default, no release.
- 1.161.7: remember good lyric spots per song, off by default, no release.
- 1.161.6: safe round, no player-code change, no release.
- 1.161.5: frame pacing pass, no look change, no release.
- 1.161.4: stop mid-song fix and MediaWatcher single instance, no release.
- 1.161.3: AI emphasis cache path fix, no release.
- 1.161.2: clean-folder install emulation and AI emphasis safety checks, no release.
- 1.161.1: Rooftop floor rule, Rooftop detail, Painted texture mapping fix.
- 1.161.0: Painted follows the Blender reference letter for every glyph.
- Also relevant: 1.156.45 tidied install notes into `docs/install-history/` and added a release check that only one `INSTALL_*.md` sits at the repo top.

## The film and flat-screen rule

- Normal play is on the walls and surfaces around the player.
- Numpad `*` is a flat-screen / monitor-only test view. It cycles walls, gates and off.
- That view switches off in VR. Use it only on a flat monitor when needed.

## New switches and where they live

All of these are off by default and are in the companion app Look tab, plus the config file and, for some, the control protocol.

- Hold finished lines a little longer: 1.161.16, Look tab, config, protocol `hold_finished_lines`.
- Quiet while paused or in a menu: 1.161.15, Look tab, config, protocol `quiet_while_paused`.
- On-demand status card: 1.161.14, key `~` by default in section 9 - Keys.
- Remembered song data: 1.161.13, companion app only, Look tab Data backup group.
- Keep the middle of the view clear: 1.161.12, Look tab, config, protocol.
- Data backup export/import: 1.161.11, companion app only, Look tab Data backup group.
- Nudge the current line: 1.161.10, Look tab, keys `[` `]` `;` `'`, protocol.
- Remember song look: 1.161.9, Look tab, config, protocol.
- Faint next line preview: 1.161.8, Look tab, config, protocol.
- Remember lyric spots: 1.161.7, Look tab, config, protocol.

Old word-style keys still work: `F6` or `Numpad 4` step through Neon, Channel, LED, Block, Metal and Off; Shift with either changes the line colour.

## The per-song data files

- `LyricOffsets.txt` next to the plugin: timing shift per recording.
- `Songs.txt` next to the plugin: saved songs list and per-song look/tap data.
- `LineSpots.txt` next to the plugin: saved good line spots when spot memory is on.
- `SongLooks.txt` next to the plugin: saved hand-set look per song when that switch is on.
- `prediction/`: one small cache file per song and map when predictive placement runs.

User folders the installer keeps:
- `Music` for local songs.
- `lyrics` for `.lrc`, `.srt`, `.vtt`, `.txt` files and the online lookup cache.
- `logs`, `control`, and the BepInEx config.

## Companion app areas

- `LiftoffLyricsControl.exe` in the plugin folder is the desktop control app.
- Look tab: the new switches, sign style, preset, word height, data backup, nudge and remembered song data.
- Cues tab: when Nudge is on, it shows Left, Right, Turn left, Turn right, Reset line and Reset song.
- Debug tab: control protocol, status, report and self-test.
- It connects to the game through `control/status.txt` and the control protocol.

## Build and run the tests

1. Install the .NET 8 SDK.
2. Open a terminal in this repo.
3. Build:
   `scripts/build.bat -GameDir "X:\path\to\Liftoff Micro Drones"`
   It prints `OK  dist\LiftoffLyrics.dll` and builds the companion app.
4. Build SourceCheck, then package:
   `scripts/build-sourcecheck.bat`
   `scripts/package.bat`
   The zip is `dist/LiftoffLyrics-1.161.16.zip`.
5. Run the Windows test sheet once against the zip:
   `docs/TESTING.md` release check list, then the numbered sections.
6. Run the offline suite from the built test assembly:
   `dotnet src/LiftoffLyrics.Tests/bin/Release/net8.0/LiftoffLyrics.Tests.dll`
   Expected offline result for 1.161.16: `6091 checks, 0 failed.`
7. Run the companion app self-check with the game closed:
   `LiftoffLyricsControl.exe --selftest`
   Expected: `22 checks, 0 failed.` and exit code 0.

Keep the game closed while you change files.

## Open known limits

- These items were checked offline only and were not viewed in the Unity game.
- The live Windows media session read, window titles and the in-game panel need Windows and a player.
- AI emphasis uses Groq. It is off by default. The key is `%APPDATA%\LiftoffLyrics\groq.key`, and it must never go into the repo.
- Rooftop on a real floor, Painted at distance, and the AI emphasis toggle still need a real in-game check.
- Real frame rate with several signs on screen still needs a game measurement.
- The release zip and its SHA-256 are not present in this repo right now; rebuild and verify before quoting them here.

## Where the bigger docs live

- `SETTINGS.md`: every F and numpad key, settings, defaults, and file notes.
- `BUILD.md`: build and package steps from source.
- `CHANGELOG.md`: full version history.
- `docs/install-history/`: old install notes, newest first.
- `docs/TESTING.md`: Windows test sheet.
- `docs/TUESDAY-CHECK.md`: short Tuesday check.
- `docs/CONTROLS.md`: every key, app button and install step.
- `docs/TROUBLESHOOTING.md`: common problems and what to send.
- `docs/source-routes.md`: where the song comes from.
- `docs/SIGN-STYLES.md`: the sign style design note.
- `docs/lyrics-lookup.md`: online lookup rules.
- `docs/EXTRA-BEGINNING-SYNC.md`: when and how to align the first line.

## First things to read here

1. `README.md`
2. `QUICKSTART.md`
3. `INSTALL_1.161.16.md`
4. `docs/TUESDAY-CHECK.md`
5. `docs/TESTING.md` release check list

## Repo hygiene note for this tree

- There is no `.gitattributes` in this repo. Text files may normalize differently when this repo lands elsewhere.
- The files most likely to look changed after a land are the ones created as CRLF in Git here: `.gitignore`, `BUILD.md`, `FindGame.ps1`, `Install.ps1`, `SETTINGS.md`.
- If that happens again, add or fix a `.gitattributes` that pins text files to LF, and confirm no build step rewrites those files at rest.
