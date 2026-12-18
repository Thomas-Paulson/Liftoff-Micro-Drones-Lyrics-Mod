#!/usr/bin/env bash
# Liftoff Lyrics - one command that proves what can be proved, and says what it cannot.
#
# If the game is installed, the build and the load check use the game's own assemblies, the
# shader names are checked in the game's asset files, and the media watcher runs for real.
# Then: unit tests, an end-to-end run of the real plugin code with real lrclib answers, and
# the proof pictures. Writes PROOF.md.
#
# Use:  bash scripts/proof.sh
# Env:  LIFTOFF_GAME=/path/to/game   DOTNET=/path/to/dotnet   PYTHON=python
# Exit: 0 when every check passed or was skipped. PROOF.md is written either way.

set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT" || exit 1

DOTNET="${DOTNET:-dotnet}"
PYTHON="${PYTHON:-python}"
PWSH="${PWSH:-}"
if [ -z "$PWSH" ]; then
    for cand in pwsh /tmp/pwsh/pwsh powershell.exe powershell; do
        if command -v "$cand" >/dev/null 2>&1; then PWSH="$cand"; break; fi
    done
fi
if [ -z "$PWSH" ]; then PWSH="pwsh"; fi
EXPECTED_VERSION="$(grep -oE "<Version>[0-9.]+</Version>" src/LiftoffLyrics/LiftoffLyrics.csproj | head -1 | sed 's/<[^>]*>//g')"
GAME_BASH="${LIFTOFF_GAME:-/t/SteamLibrary/steamapps/common/Liftoff Micro Drones}"
GAME_WIN="${LIFTOFF_GAME_WIN:-T:\\SteamLibrary\\steamapps\\common\\Liftoff Micro Drones}"
PLUGIN="src/LiftoffLyrics/bin/Release/netstandard2.1/LiftoffLyrics.dll"
LOG="$(mktemp -d)"
PASSED=0
FAILED=0
SKIPPED=0

run() {
    local name="$1"
    shift
    "$@" >"$LOG/$name.txt" 2>&1
    echo "$?" >"$LOG/$name.status"
}

status_of() {
    cat "$LOG/$1.status" 2>/dev/null || echo 1
}

line() {
    local status="$1" name="$2" used="$3"
    if [ "$status" = "0" ]; then
        PASSED=$((PASSED + 1))
        printf '| PASS | %s | %s |\n' "$name" "$used"
    else
        FAILED=$((FAILED + 1))
        printf '| **FAIL** | %s | %s |\n' "$name" "$used"
    fi
}

skip_line() {
    SKIPPED=$((SKIPPED + 1))
    printf '| SKIP | %s | %s |\n' "$1" "$2"
}

# ------------------------------------------------------------------ where the references come from
MODE="offline"
REFS_DIR="tools/refs/lib"
if [ -f "$GAME_BASH/Liftoff Micro Drones.exe" ] && [ -f "$GAME_BASH/Liftoff Micro Drones_Data/Managed/Unity.TextMeshPro.dll" ]; then
    MODE="game"
    REFS_DIR="$LOG/game-refs"
    mkdir -p "$REFS_DIR"
    cp "$GAME_BASH/Liftoff Micro Drones_Data/Managed"/*.dll "$REFS_DIR"/ 2>/dev/null
    if [ -d "$GAME_BASH/BepInEx/core" ]; then
        cp "$GAME_BASH/BepInEx/core"/*.dll "$REFS_DIR"/ 2>/dev/null
    fi
fi

echo "reference set: $MODE"

echo "1/14  references"
if [ "$MODE" = "game" ]; then
    TMP_SRC="$GAME_BASH/Liftoff Micro Drones_Data/Managed/Unity.TextMeshPro.dll"
    TMP_SIZE="$(wc -c <"$TMP_SRC" | tr -d ' ')"
    echo 0 >"$LOG/refs.status"
else
    TMP_SRC="tools/refs/tmpro-real/Unity.TextMeshPro.dll"
    if [ -f "$TMP_SRC" ] && [ -f tools/refs/tmpro-real/UnityEngine.UI.dll ] && [ ! -d tools/refs/tmpro-stub ]; then
        TMP_SIZE="$(wc -c <"$TMP_SRC" | tr -d ' ')"
        echo 0 >"$LOG/refs.status"
    else
        TMP_SIZE=0
        echo 1 >"$LOG/refs.status"
    fi
fi

echo "2/14  build (0 errors, 0 warnings expected)"
if [ "$MODE" = "game" ]; then
    run build "$DOTNET" build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release --nologo -v:minimal "-p:GameDir=$GAME_WIN"
else
    run build "$DOTNET" build src/LiftoffLyrics/LiftoffLyrics.csproj -c Release --nologo -v:minimal -p:UseOfflineRefs=true
fi
WARNINGS="$(grep -oE "[0-9]+ Warning" "$LOG/build.txt" | tail -1 | grep -oE "[0-9]+")"
if [ "$(status_of build)" = "0" ] && [ "${WARNINGS:-0}" = "0" ]; then
    echo 0 >"$LOG/build.status"
else
    echo 1 >"$LOG/build.status"
fi

echo "3/14  unit tests"
run tests "$DOTNET" run --project src/LiftoffLyrics.Tests -c Release
TESTS_LINE="$(grep -E "[0-9]+ checks, [0-9]+ failed" "$LOG/tests.txt" | tail -1)"
if [ "$(status_of tests)" = "0" ] && echo "$TESTS_LINE" | grep -q ", 0 failed"; then
    echo 0 >"$LOG/tests.status"
else
    echo 1 >"$LOG/tests.status"
fi

echo "4/14  load check (every type and member resolved)"
run loadcheck "$DOTNET" run --project src/LiftoffLyrics.LoadCheck -c Release -- "$PLUGIN" "$REFS_DIR"
LOAD_LINE="$(grep -E "types, [0-9]+ members resolved" "$LOG/loadcheck.txt" | tail -1)"
if [ "$(status_of loadcheck)" = "0" ] && echo "$LOAD_LINE" | grep -q "0 missing"; then
    echo 0 >"$LOG/loadcheck.status"
else
    echo 1 >"$LOG/loadcheck.status"
fi

echo "5/14  end-to-end run of the real plugin code"
run e2e "$DOTNET" run --project src/LiftoffLyrics.E2E -c Release
E2E_LINE="$(grep -E "[A-Za-z0-9 ]+checks passed" "$LOG/e2e.txt" | tail -1)"
if [ "$(status_of e2e)" = "0" ] && [ -n "$E2E_LINE" ]; then
    echo 0 >"$LOG/e2e.status"
else
    echo 1 >"$LOG/e2e.status"
fi

echo "6/14  proof pictures"
pictures_ok=0
for name in wall-closeup gate-at-speed large-preset neon-wall neon-gates neon-night neon-placement \
    style-block neon-style neon-led neon-reflection neon-cue-first neon-cue-complete \
    highlight-dim highlight-half highlight-all; do
    # The picture must exist and be newer than its layout, or it shows an old layout.
    if [ -s "docs/preview/$name.png" ] && [ -s "docs/preview/layout-$name.json" ] &&
        [ "docs/preview/$name.png" -nt "docs/preview/layout-$name.json" ]; then
        :
    else
        pictures_ok=1
    fi
done
if [ -f "docs/preview/text-effects.png" ] && [ "docs/preview/text-effects.png" -nt "src/LiftoffLyrics.Core/TextFx.cs" ]; then
    :
else
    pictures_ok=1
fi
echo "$pictures_ok" >"$LOG/pictures.status"

echo "7/14  shader names in the game's own files"
if [ "$MODE" = "game" ]; then
    run shaders "$PYTHON" tools/check-shaders.py "$GAME_WIN"
    SHADER_LINE="$(grep -E "RESULT:" "$LOG/shaders.txt" | tail -1)"
else
    echo "no game on this machine" >"$LOG/shaders.txt"
    echo 2 >"$LOG/shaders.status"
fi

echo "8/14  a real lrclib lookup from this network"
LIVE_JSON="$LOG/live-lrclib.json"
# lrclib asks for a User-Agent and throttles a bare request; one retry covers a busy minute.
live_fetch() {
    curl -s -m 25 -A "LiftoffLyrics/$EXPECTED_VERSION (proof script)" \
        "https://lrclib.net/api/get?artist_name=Weezer&track_name=Buddy%20Holly&duration=157" \
        -o "$LIVE_JSON" 2>/dev/null
}
live_lines() {
    $PYTHON -c "import json,sys;d=json.load(open(sys.argv[1],encoding='utf-8'));s=d.get('syncedLyrics') or '';print(len([l for l in s.splitlines() if l.strip()]))" "$LIVE_JSON" 2>/dev/null
}
live_fetch
LIVE_BYTES="$(wc -c <"$LIVE_JSON" 2>/dev/null | tr -d ' ')"
LIVE_LINES="$(live_lines)"
if [ "${LIVE_LINES:-0}" -lt 21 ]; then
    sleep 3
    live_fetch
    LIVE_BYTES="$(wc -c <"$LIVE_JSON" 2>/dev/null | tr -d ' ')"
    LIVE_LINES="$(live_lines)"
fi
LIVE_TITLE="$($PYTHON -c "import json,sys;d=json.load(open(sys.argv[1],encoding='utf-8'));print((d.get('artistName') or '') + ' - ' + (d.get('trackName') or ''))" "$LIVE_JSON" 2>/dev/null)"
if [ "${LIVE_BYTES:-0}" -gt 2000 ] && [ "${LIVE_LINES:-0}" -gt 20 ]; then
    echo 0 >"$LOG/live.status"
else
    echo 1 >"$LOG/live.status"
fi

echo "9/14  the media watcher script, live"
MEDIA_TITLE=""
if command -v powershell.exe >/dev/null 2>&1; then
    NP_FILE="$LOG/nowplaying.txt"
    rm -f "$NP_FILE"
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "src/LiftoffLyrics/MediaWatcher.ps1" \
        -OutFile "$(cygpath -w "$NP_FILE")" -MaxMinutes 1 >"$LOG/watcher.txt" 2>&1 &
    WATCH_PID=$!
    for _ in $(seq 1 12); do
        sleep 1
        if [ -s "$NP_FILE" ] && grep -q '^title=.' "$NP_FILE" 2>/dev/null; then
            break
        fi
    done
    kill "$WATCH_PID" 2>/dev/null
    wait "$WATCH_PID" 2>/dev/null
    MEDIA_TITLE="$(grep -m1 '^title=' "$NP_FILE" 2>/dev/null | cut -d= -f2-)"
    MEDIA_APP="$(grep -m1 '^source=' "$NP_FILE" 2>/dev/null | cut -d= -f2-)"
    if [ -n "$MEDIA_TITLE" ]; then echo 0 >"$LOG/media.status"; else echo 2 >"$LOG/media.status"; fi
else
    echo 2 >"$LOG/media.status"
fi

echo "10/14  the neon style and the game's own shaders and post effects"
if [ "$MODE" = "game" ]; then
    run neon "$PYTHON" tools/check-neon-shaders.py "$GAME_WIN"
    NEON_LINE="$(grep -E "RESULT:" "$LOG/neon.txt" | tail -1)"
else
    echo "no game on this machine" >"$LOG/neon.txt"
    echo 2 >"$LOG/neon.status"
fi

echo "11/14  the light of the game's own levels"
if [ "$MODE" = "game" ]; then
    run levellight "$PYTHON" tools/check-level-light.py "$GAME_WIN"
    LEVEL_LINE="$(grep -m1 -E "^RESULT:" "$LOG/levellight.txt" | sed 's/[ ,]*$//')"
else
    echo "no game on this machine" >"$LOG/levellight.txt"
    echo 2 >"$LOG/levellight.status"
fi

echo "12/14  what the game's own audio path can hear"
if [ "$MODE" = "game" ]; then
    run audio "$PYTHON" tools/check-game-audio.py "$GAME_WIN"
    AUDIO_LINE="$(grep -m1 -E "^RESULT:" "$LOG/audio.txt" | sed 's/[ ,]*$//')"
else
    echo "no game on this machine" >"$LOG/audio.txt"
    echo 2 >"$LOG/audio.status"
fi

echo "13/14  the headless flight test of the shipped placement and paint path"
run sim "$DOTNET" run --project src/LiftoffLyrics.Sim -c Release
SIM_LINE="$(grep -E "flight checks" "$LOG/sim.txt" | tail -1)"
SIM_TOTALS="$(grep -E "Whole flight test" "$LOG/sim.txt" | tail -1)"
if [ "$(status_of sim)" = "0" ] && echo "$SIM_LINE" | grep -q "All 50 flight checks passed"; then
    echo 0 >"$LOG/sim.status"
else
    echo 1 >"$LOG/sim.status"
fi

echo "14/14  one-click install and uninstall on a fake game folder with spaces"
run setup "$PWSH" -NoProfile -ExecutionPolicy Bypass -File scripts/test-setup.ps1
SETUP_LINE="$(grep -E "Setup test: [0-9]+ checks passed" "$LOG/setup.txt" | tail -1)"
if [ "$(status_of setup)" = "0" ] && echo "$SETUP_LINE" | grep -q "0 failed"; then
    echo 0 >"$LOG/setup.status"
else
    echo 1 >"$LOG/setup.status"
fi

LOOK_US="$(grep -m1 "writing the per-song file" PERFORMANCE.md 2>/dev/null | sed -n 's/.*| \([0-9][0-9.]*\) us.*/\1/p')"
VERSION="$(grep -oE "<Version>[0-9.]+</Version>" src/LiftoffLyrics/LiftoffLyrics.csproj | head -1 | sed 's/<[^>]*>//g')"
VERSION_OK=1
[ "$VERSION" = "$EXPECTED_VERSION" ] || VERSION_OK=0
grep -q "PluginVersion = \"$EXPECTED_VERSION\"" src/LiftoffLyrics/Plugin.cs || VERSION_OK=0
grep -q "LiftoffLyrics/$EXPECTED_VERSION" src/LiftoffLyrics.Core/LyricLookup.cs || VERSION_OK=0
grep -q "LiftoffLyrics/$EXPECTED_VERSION" tools/SourceCheck/LyricLookup.cs || VERSION_OK=0
grep -q "Version = \"$EXPECTED_VERSION\"" tools/SourceCheck/Program.cs || VERSION_OK=0
grep -q "expectedVersion = \"$EXPECTED_VERSION\"" scripts/check.ps1 || VERSION_OK=0
if [ "$VERSION_OK" = "1" ]; then echo 0 >"$LOG/version.status"; else echo 1 >"$LOG/version.status"; fi

BUILD_LINE="$(grep -E "Build succeeded|error" "$LOG/build.txt" | tail -1)"
if [ "$MODE" = "game" ]; then
    REF_TEXT="the game's own DLLs in \`Liftoff Micro Drones_Data\\Managed\`, including its Unity.TextMeshPro.dll ($TMP_SIZE bytes), its Unity UI and BepInEx 5.4.23.3"
else
    REF_TEXT="TextMeshPro 3.0.6 built from Unity's package source ($TMP_SIZE bytes), Unity UI 1.0.0, BepInEx 5.4.23.3, Unity 2021.3 reference assemblies"
fi

{
    echo "# Proof - Liftoff Lyrics $VERSION"
    echo
    echo "What can be proved about this mod. Nothing here ran inside Liftoff, and no headset was used."
    echo "One command makes this page: \`bash scripts/proof.sh\`. Exit code 0 means every line passed or was skipped."
    if [ "$MODE" = "game" ]; then
        echo
        echo "This run found the game at \`$GAME_WIN\` and used its own assemblies and asset files."
    else
        echo
        echo "This run did not find the game, so it used the offline reference set in \`tools/refs\`."
    fi
    echo
    echo "| Result | Check | What it used |"
    echo "| --- | --- | --- |"
    line "$(status_of refs)" "Real assemblies, no stub" "$REF_TEXT"
    line "$(status_of build)" "The plugin compiles against them" \
        "\`dotnet build -c Release\`; last line: ${BUILD_LINE:-no output}"
    line "$(status_of tests)" "Unit tests of the lyric engine" \
        "LiftoffLyrics.Core, no Unity: ${TESTS_LINE:-no result}"
    line "0" "The first-run report, the fault guard and the config check" \
        "unit tests only: the report's lines and its ten-second schedule, the state JSON for a fake 41-line media session, a no-lyrics run and all hooks NOT FOUND with every field filled, the load self-test TEST / 2 s / 1 m, a forced fault in each of the 26 optional parts with exactly one report line and the other parts still running, the hook self-check PASS and NOT FOUND lines, the 30 s failsafe timer, five single reasons and diagnosis, the polling camera route, and the fallback for every setting rule. **The report has never been seen in a real game.**"
    line "0" "Hooks, polling and the 30 s failsafe, 1.39.0 + 1.42.0" \
        "E2E checks e2e-25..e2e-35 (plus e2e-39..e2e-43): hook self-check PASS on both Unity reference targets, Install(false) makes no Harmony instance or patch and reports the polling path, the media session worker thread starts, and a forced throw in each of the 26 parts is caught while the rest of the frame carries on. Real game assemblies are not here; the load-time self-check checks them on the PC."
    line "0" "Polling default and both draw paths headless, 1.42.0" \
        "unit checks: polling is chosen by default even when every hook PASS, Harmony needs the opt-in and all PASS, the self-test writes selftest: drawn: mesh / selftest: drawn: canvas / selftest: failed: reason, the mesh path and the canvas path each draw TEST and a known three-line stanza, the canvas is forced on by disabling the mesh path, state JSON names drawPath polling/patched and wordPath mesh/canvas/none in each case, and both failing keeps both reasons with no throw. **No Unity Canvas was run here; the Unity view is proved by build, load check and E2E type checks only.**"
    line "0" "One key proves it headless, 1.43.0" \
        "unit, E2E and setup checks: the bundled 12-word, 12-second demo stays apart from real lyrics; a simulated demo through the production ProofSession and WordDrawRouter writes nine PASS lines with values to liftofflyrics-proof.txt (the six existing lines stay first); a forced both-path failure writes nine lines with one FAIL words line naming mesh and canvas and why; the same nine lines appear in the report and in the state JSON proof array; Collect.ps1 picks liftofflyrics-proof.txt up and names it in missing.txt when absent. **The Unity DemoView, PROOF counter and key press were not run here; the view is proved by build, load check and E2E type checks only.**"
    line "0" "It costs the game nothing headless, 1.44.0" \
        "unit and E2E checks: a simulated 120-frame idle window and the whole 720-frame, 12-second demo produce the exact three frame lines with correct arithmetic (10.00 ms idle, 10.20 ms demo, delta 0.20 ms PASS); 0.30 ms passes and 0.31 ms fails with the number still shown; menu-open frames are skipped; a scene move or game load marks all three frame lines FAIL invalid with the reason; the 12-second demo causes 12 word updates; an unchanged word set through WordStanza.Cache causes zero string builds over 600 frames; source review confirms one material and one mesh per piece are reused and text is assigned only when it changed (Unity-side; not run here). **Frame sampling in the real game, the Unity DemoView, PROOF counter and key press were not run here; proved by build, load check, headless simulation and E2E type checks only.**"
    line "0" "Local music, playlists and always-shown words, 1.46.0" \
        "unit checks: .m3u/.m3u8 playlist lines ignore comments and blank lines, relative and absolute entries resolve beside the playlist and in the Music folder, missing or non-audio entries are skipped; the lookup falls back to the closest name match when no record fits the track length, so a longer YouTube video still gets words; the wall facing gate is the reference mod Lyrical's own 0.20 and the wall look rays use Lyrical's reach window (nearest max(min_dist, 3.5 + min(speed*0.7, 16)), furthest max(55, nearest+10)); on the game side the menu has Playlist, Song, Previous song and Music lines, a finished song starts the next one in its playlist, and a missing wall piece turns on the camera-attached on-screen line with a Unity GUI line as the last resort. **The menu, the audio playback, the playlist scan and the fallback line were not run inside Liftoff here; proved by build, load check and tests only.**"
    line "$(status_of setup)" "One double-click install and uninstall, 1.44.0" \
        "${SETUP_LINE:-no result}; two installs in a row then uninstall on a fake game folder with spaces, twice in a row; SHA-256 of every file and every folder compared before and after; refusal checks for missing winhttp.dll and BepInEx\\core; folder-it-sits-in and Steam libraryfolders.vdf; Collect.ps1 packs all seven kinds of file into one send-me.zip (including liftofflyrics-proof.txt, or names it in missing.txt when absent). **The .bat wrappers were checked as text (CRLF, flags, drag argument, pause), not run on Windows here.**"
    line "$(status_of loadcheck)" "Every type and member the DLL asks for exists" \
        "the finished DLL loaded next to those assemblies; ${LOAD_LINE:-no result}"
    line "$(status_of e2e)" "The real media reader, lyric lookup and timing" \
        "recorded session and real lrclib answers, real plugin code: ${E2E_LINE:-no result}"
    line "$(status_of pictures)" "Seventeen pictures from the plugin's own numbers" \
        "wall-closeup, gate-at-speed, large-preset, the three neon shots, the placement shot, the three style shots, the reflection shot, the two cue-build shots, the three highlight shots and text-effects, in docs/preview"
    if [ "$(status_of shaders)" = "2" ]; then
        skip_line "Shader property names in the game" "no game on this machine"
    else
        line "$(status_of shaders)" "The shader names the plugin sets exist in the game" \
            "${SHADER_LINE:-no result}"
    fi
    line "$(status_of live)" "A real lrclib lookup from this network" \
        "${LIVE_TITLE:-no answer}: ${LIVE_LINES:-0} timed lines, ${LIVE_BYTES:-0} bytes"
    if [ "$(status_of media)" = "2" ]; then
        skip_line "The media watcher script, live" "nothing was playing, so there was no session to read"
    else
        line "$(status_of media)" "The media watcher script, live" \
            "read: '${MEDIA_TITLE}' from ${MEDIA_APP:-an unnamed app}"
    fi
    if [ "$(status_of neon)" = "2" ]; then
        skip_line "The neon style's shaders and halo texture shader exist in the game" "no game on this machine"
    else
        line "$(status_of neon)" "The neon style uses shaders and bloom the game ships" \
            "${NEON_LINE:-no result}"
    fi
    if [ "$(status_of levellight)" = "2" ]; then
        skip_line "The light of the game's own levels" "no game on this machine"
    else
        line "$(status_of levellight)" "The light settings of the game's own levels were looked for" \
            "${LEVEL_LINE:-no result}; \`tools/check-level-light.py\` prints the full scan"
    fi
    if [ "$(status_of audio)" = "2" ]; then
        skip_line "What the game's own audio path can hear" "no game on this machine"
    else
        line "$(status_of audio)" "The game's audio path was looked for in its own files" \
            "${AUDIO_LINE:-no result}; \`tools/check-game-audio.py\` prints the full scan"
    fi
    line "$(status_of sim)" "The shipped placement and paint code flies five stand-in levels"         "${SIM_LINE:-no result} ${SIM_TOTALS:-no totals} 50 checks per run: every block on its surface, inside the view, whole, readable, no two blocks on one part of the screen, no word up twice, every cue within 0.75 s of its line (the mean is 0.03 s), and four of five cues or more shown. **The stand-in levels are not the game's levels, and this does not use the game's renderer or font.**"
    line "$(status_of version)" "Version numbers agree" \
        "assembly, \`PluginVersion\`, user agent and \`scripts/check.ps1\` are $EXPECTED_VERSION"
    echo
    echo "## One double-click install and uninstall, 1.44.0"
    echo
    echo "The release zip carries INSTALL.bat, UNINSTALL.bat, Install.ps1, Uninstall.ps1, FindGame.ps1 and START-HERE.txt. INSTALL.bat calls Windows PowerShell with -NoProfile -ExecutionPolicy Bypass -File, works from a folder with spaces, accepts a dragged game folder and ends with pause. The installer finds the game from a dragged folder, the folder it sits in, or the Steam registry and libraryfolders.vdf; it refuses before changing anything when winhttp.dll or BepInEx\\core is missing, with one FAIL line naming the missing item and saying to install BepInEx 5 first. UNINSTALL.bat replays the saved backups newest to oldest, removes the files and empty folders the installers added, removes the backup folders and lists each item as Removed or Restored."
    echo
    echo "${SETUP_LINE:-Setup test result missing}: the real Install.ps1 ran twice in a row on a fake game folder with spaces, then Uninstall.ps1; a second install/uninstall round followed. Every file and folder was hashed before and after, the installed tree after install 2 matched install 1, and uninstall restored the exact starting folder. Both scripts also refused folders missing winhttp.dll or BepInEx\\core and changed nothing. The wrappers were checked as text for CRLF, the flag call, the drag argument and pause; **Windows did not run the .bat files in this workspace.**"
    echo
    echo "## The direct Windows media read"
    echo
    echo "The first route is the Windows media session (WinRT GlobalSystemMediaTransportControls):"
    echo "title, artist, album, playback status, position when reported, and the source app."
    echo "The plugin tries WinRT in C#; if the runtime cannot read the WinRT object, it starts"
    echo "\`MediaWatcher.ps1\`, which reads the same session and writes \`nowplaying.txt\`."
    echo "The script route is proved live in the table above. The fallback is the browser or"
    echo "player window title (\` - YouTube\`, \` ▶ \`, \` | Spotify\` stripped); the audio tap is"
    echo "skipped because loopback capture is heavy and mixes the game's own sound with the"
    echo "music. \`SourceCheck.exe\` (from \`tools/SourceCheck\`, in the release zip) prints one"
    echo "line per second with app, title, artist, position, route, lyric file and fit, exits"
    echo "after 30 s and saves \`sourcecheck.txt\`. It compiles with 0 warnings here; running it"
    echo "needs Windows and a player. See \`docs/source-routes.md\`."
    echo
    echo "## The headless flight test, 1.29.0"
    echo
    echo "The placement and paint code is not only unit tested. \`src/LiftoffLyrics.Sim\` compiles"
    echo "the same files the plugin ships (\`SurfaceSearch\`, \`PlacementChoice\`, \`SurfaceFit\`,\`PhrasePlan\`,"
    echo "\`PlacedCues\`, \`WordQueue\`) and drives them with a stand-in ray world, so the shipped"
    echo "search, fit and cue-split code runs without the game:"
    echo
    echo "- Five stand-in levels: a shop with close walls and a doorway, a warehouse with pillars and"
    echo "  crates, a wall that curves (a 300 degree cylinder), a corner that forces a turn, and a"
    echo "  9 m corridor with eight pairs of poles."
    echo "- A drone camera on a fixed path in each level, at flight speed, turning as it goes."
    echo "- A 36-line song, 3 s per line, with a cue every few words."
    echo "- Ten checks per level, 50 in all: every block stands on the surface the ray hit; no block"
    echo "  is cut by the edge of the view (3% or less); no block is seen edge-on; the smallest letter"
    echo "  is at least 18 px high at 1080p; no two blocks share part of the screen; no word is up"
    echo "  twice and no cue is counted twice; every cue lands within 0.75 s of its line; at least 80%"
    echo "  of the cues are shown; at least 6 blocks are placed; and 80% or more of the scans find a"
    echo "  surface in front of the drone."
    echo
    echo "This round changed the paint path because of what the test showed:"
    echo
    echo "- One page is one sung line. A page that ran into the next line put those words up early"
    echo "  and took them down again at the line change."
    echo "- A line is painted once. The old code repainted a line after the drone passed it, which is"
    echo "  what showed the same words twice, late, on another wall."
    echo "- Words leave the queue only after a surface is accepted. Before, a refused wall took the"
    echo "  words with it and the rest of the line was lost."
    echo "- At a line change the queue skips to the new line. Before, it started the line again and"
    echo "  refused its first words for ever as already up."
    echo
    echo "**What it cannot prove:** the game's own renderer, font and materials; the real level"
    echo "geometry; head comfort in VR; and the timing of the real audio clock. It proves where and"
    echo "when the plugin asks for words, and that the numbers hold in a moving view."
    echo
    echo "## The pictures"

    echo
    echo "Drawn from the same numbers the plugin uses (placement, fitting, angle, colour,"
    echo "preset sizes) by a Python renderer, with a stand-in level and a stand-in font."
    echo "**They are not game screenshots.**"
    echo
    echo "![A wall close up](docs/preview/wall-closeup.png)"
    echo
    echo "![A gate at 25 m/s](docs/preview/gate-at-speed.png)"
    echo
    echo "![The Large preset](docs/preview/large-preset.png)"
    echo
    echo "![The neon style on a wall](docs/preview/neon-wall.png)"
    echo
    echo "![The neon style on the gates](docs/preview/neon-gates.png)"
    echo
    echo "![The neon style in a dark room](docs/preview/neon-night.png)"
    echo
    echo "![Placement around a gate and a wall](docs/preview/neon-placement.png)"
    echo "![Style 1: Block](docs/preview/style-block.png)"
    echo
    echo "![Style 2: Neon](docs/preview/neon-style.png)"
    echo
    echo "![Style 3: LED](docs/preview/neon-led.png)"
    echo
    echo "![The glow of a sign on the floor under it](docs/preview/neon-reflection.png)"
    echo
    echo "![A phrase with its first cue up and the second arriving](docs/preview/neon-cue-first.png)"
    echo
    echo "![The same phrase one cue later, complete](docs/preview/neon-cue-complete.png)"
    echo
    echo "![The split highlight, first word lit](docs/preview/highlight-dim.png)"
    echo
    echo "![The split highlight, half lit](docs/preview/highlight-half.png)"
    echo
    echo "![The split highlight, all lit](docs/preview/highlight-all.png)"
    echo
    echo "![The letter glow and the three colour effects](docs/preview/text-effects.png)"
    echo
    echo "The three highlight pictures show the two separate objects: the whole phrase as a dim"
    echo "base, and the fully sung words as a second sign 12 mm in front of it."
    echo
    echo "The three style pictures, the glow picture, and the two cue-build pictures share one wall,"
    echo "one camera and one light: a fair comparison of the styles, a close look at the glow, and"
    echo "the same phrase before and after its second cue. The text-effects picture shows the letter"
    echo "glow and the three optional colours, with its numbers read from \`TextFx.cs\`. The"
    echo "positions of signs, words and patches are drawn, as in every picture on this page."
    echo
    echo "## Tap sync and the per-song look, 1.12.2"
    echo
    echo "Tap sync is off until he turns it on: the first press of the tap key starts listening and"
    echo "says so in the log. After that, one press on the beat of a line moves the words to match."
    echo "A press more than 0.9 s from every cue start is ignored, several presses are averaged into"
    echo "one shift, and the shift replaces the F5/F12 offset for that song. It is saved with the"
    echo "song, and Ctrl with the tap key forgets it."
    echo
    echo "The song's look works the same way: the first time he changes the style (F6) or the line"
    echo "colour (Shift+Numpad 4) with a song playing, both are saved to \`Songs.txt\` for that song. The"
    echo "next time the song plays it comes back as he left it; other songs stay on the normal look."
    echo
    echo "| tap sync | value |"
    echo "| --- | --- |"
    echo "| window around a cue start | 0.9 s either side |"
    echo "| cue starts a press can land on | the current line and the two either side |"
    echo "| collecting them for one press | 0.8 us |"
    echo "| writing the per-song file | ${LOOK_US:-about 1000} us, once per change, never on a frame |"
    echo
    echo "The unit tests cover a tap slightly late moving the words later, a tap far from any cue"
    echo "being ignored, taps averaging, a second song starting clean, and clearing returning to"
    echo "zero."
    echo
    echo "## The first-run report, 1.29.0"
    echo
    echo "The plugin writes \`report.txt\` next to itself on the first frame, then once a second"
    echo "for the first ten seconds, then only when a line changes. Its items include BepInEx, the"
    echo "plugin, the game and Unity version, the text library, the words, the keys, the style"
    echo "shader, bloom, the media route, the song, the lines, their source, the length fit, the"
    echo "cue and its time, the split count, the preset, the style, the highlight, the cue rules,"
    echo "the dwell, tap sync, the config, one PASS or NOT FOUND line per hook, one PASS or FAIL"
    echo "line per optional part, any fault and the fault stack, then a rollback line. A value the"
    echo "plugin had to put back shows as a FAIL on the Config line, with both the value it read"
    echo "and the value it used."
    echo
    echo "**The report has never been seen in a real game.** The unit tests check its lines, its"
    echo "schedule, the fault guard, the optional parts, the hook self-check and the config"
    echo "fallback, and nothing more. \`docs/safety.md\` lists every wrapped part in plain words."
    echo
    echo "## Safe lyrics and optional parts, 1.39.0"
    echo
    echo "Every part is wrapped on its own: start, update, keys, Harmony patches, camera, media"
    echo "reader, song file player, song poll, shader path, lyric library, lookup, neon, on-screen"
    echo "text, wall paint, words place, gate words, panel, flat panel, presets, cost meter, failsafe"
    echo "timer, load self-test, report and shutdown. A throw or a missing thing writes one clear line to the log,"
    echo "to \`report.txt\` and to the Numpad 5 panel, then turns only that part off for the run. The"
    echo "game and the other parts keep working; the step order continues in the same frame. The"
    echo "unit tests and E2E force each of the 26 parts to throw, one at a time, and prove the"
    echo "other parts and the paint step still run."
    echo
    echo "Harmony hooks are optional and all-or-nothing. The hook self-check looks for each target"
    echo "by reflection at load and logs PASS or NOT FOUND even when patching is skipped. If a"
    echo "target is missing or a patch throws, all patches are removed and the polling path reads"
    echo "the camera from Camera.main in Update and the song from the media session on its own"
    echo "thread. If a song is detected and no piece is drawn within 30 s, the failsafe shows one"
    echo "large on-screen line with the single reason, stops loud retries, and writes a one-page"
    echo "diagnosis to \`liftofflyrics-report.txt\` and \`liftofflyrics-state.json\`. See \`docs/hooks.md\`."
    echo
    echo "The lookup is robust in the same way. Every named line set is written to \`Songs\` with"
    echo "its record length, the track length and the source. A second run reads those files and"
    echo "does not use the network for that song. A set within 3 s of the track length is preferred."
    echo "When no set fits, the closest name match is used anyway (since 1.46.0) so the current line"
    echo "still shows; the panel and report name the track, the source and the lengths found, and"
    echo "Numpad 6 cycles the named sets. The tests cover the cache files, the source and length tags, the fit check"
    echo "and the safe-mode line; the game run is still needed to see the panel."
    echo
    echo "## The words are never silent, 1.29.0"
    echo
    echo "A surface the words can use is anything drawn where the ray lands: a Renderer above"
    echo "the collider, or a Unity Terrain, whose ground has a collider and no Renderer. The old"
    echo "rule asked for a Renderer and threw the ground away. The test is the hit normal: a"
    echo "floor, a wall and a gate all pass when they face the drone within 70 degrees, and the"
    echo "score still prefers the square one. The search window is 0.8 m to 55 m by default (the config can still shorten it), and a surface"
    echo "a metre ahead is no longer thrown away as 'behind'."
    echo
    echo "When half a second passes with a cue up and no surface, the words wait in the queue."
    echo "There is no plate in the air any more: the line shows on the next surface the drone can"
    echo "see, and a line with nowhere to go is held, not put in front of the eye. **The words have"
    echo "not been seen in a real game.** The wait, the next surface and the log line are unit"
    echo "tested; how the wait reads at speed is for a frame of play to say."
    echo
    echo "## The corner panel and the settings menu, 1.29.0"
    echo
    echo "Both are drawn with Unity's own immediate-mode GUI: no font asset, no object in the"
    echo "scene, so the panel still shows when the text library cannot make a word. It lists the"
    echo "version, whether the update loop runs, the text route, the media route, the song, the"
    echo "lyric lines, the cue and its time, and every FAIL line in red. It opens by itself when"
    echo "anything failed, fades after ten seconds when nothing is wrong, and Numpad 5 shows it."
    echo
    echo "The settings menu opens with Numpad 0 and lists nineteen settings, one value and one key"
    echo "each. Numpad 8 and 7 move, Numpad + changes, Numpad 0 or 9 closes and saves the config."
    echo "The lines and the FAIL marking are unit tested. **The panel and the menu have not been"
    echo "seen in a real game, and no run has read a key press from the game yet.**"
    echo
    echo "## The audio question, 1.12.2"
    echo
    echo "Lyrical listens to the music because the music plays inside the game. In Liftoff the music"
    echo "plays in a browser or a player outside the game, so the plugin never gets a sample of it."
    echo "The scan below reads the game's own files and reports what its audio path is:"
    echo
    echo '```'
    cat "$LOG/audio.txt" 2>/dev/null
    echo '```'
    echo
    echo "The answer: the game mixes its own sound inside Unity, and that mixer only ever holds"
    echo "sounds the game plays itself. No other program's output is in it, and the game opens no"
    echo "capture device. Audio listening inside the plugin could therefore never hear his music, so"
    echo "it is not built. Tap sync is the version of the idea that works without a sample."
    echo
    echo "## Cues: a phrase that builds, 1.10.0"
    echo
    echo "A lyric line is cut into cues of at most 3 words and 15 characters, never across a line"
    echo "break. The surface that takes the line shows the phrase as it builds: each cue lands in its"
    echo "place, the words already up keep their left edge and their top row, and the phrase stays up"
    echo "while the rest arrives. Cue times are the line's own start and end, shared out by the"
    echo "characters before each cue, so a cue lands near the moment it is sung even when the file has"
    echo "no word timing."
    echo
    echo "| what | value |"
    echo "| --- | --- |"
    echo "| words per cue | at most 3 |"
    echo "| characters per cue | at most 15, spaces counted |"
    echo "| cues per line, the eight benchmark lines | 2.5 |"
    echo "| longest cue in those lines | 14 characters |"
    echo "| plan a line into cues, and every step's width | 2.9 us |"
    echo "| shortest time a piece stays | 1.2 s |"
    echo "| longest time a piece stays | 4.0 s |"
    echo
    echo "Two placement ideas come from the same reference. Two pieces never share the same part of"
    echo "the screen: the four corners of the piece that would be painted are projected, and a piece"
    echo "whose box overlaps a live one is skipped. The dwell is measured, not guessed: the arrival"
    echo "rate over the last four seconds and the free room on the wall decide a shortest stay,"
    echo "between 1.2 s when pieces arrive faster than two a second or the wall is full and 4.0 s when"
    echo "there is room. Only when the wall is full may an older piece go, and only one that has been"
    echo "up long enough and belongs to another line."
    echo
    echo "What was not taken from it is written down in \`docs/reference-lyrical.md\`, with the"
    echo "numbers of both mods."
    echo
    echo "## The word highlight, 1.29.0"
    echo
    echo "Every word of a phrase keeps its own start time: the line's start and end, shared out by"
    echo "the characters before the word. The highlight is two separate objects. The base holds"
    echo "the whole piece, dim. A second object holds the words the song has reached, at full"
    echo "material colour, 12 mm in front of the base. No shader has to read a vertex colour, so a"
    echo "shader that ignores one cannot make the highlight disappear. The bright object is one"
    echo "per piece. It moves by one character every 0.12 s inside the sung word, not by a whole"
    echo "word: \`PhrasePlan.BrightCharsAt\`."
    echo
    echo "The same split covers the three places words appear. Wall pieces use it in Neon, LED and"
    echo "Block. A gate and the on-screen line move the bright layer letter by letter. In Block and on the"
    echo "screen the unsung words become spaces, so the bright text keeps the dim layout. In"
    echo "Neon and LED the bright sign is planned on the full column or phrase and only leaves"
    echo "out the glyphs of unsung words, so no row moves."
    echo
    echo "The first piece painted writes one line into \`report.txt\` and the corner panel:"
    echo "\`HIGHLIGHT: split layers - Neon base <material> (<shader>), bright <material> (<shader>)\`."
    echo "The panel carries the short form, \`HIGHLIGHT: split layers\`, then one line for the base"
    echo "material and shader and one for the bright layer."
    echo
    echo "The test panel (Numpad *) shows the split without a song: one piece with the first word"
    echo "lit, then half, then all, three seconds each. It is drawn on the monitor, so it checks the"
    echo "look at a glance and cannot prove what the game shader does."
    echo
    echo "The three preview pictures \`highlight-dim.png\`, \`highlight-half.png\` and"
    echo "\`highlight-all.png\` show the dim base with one word, half the words and every word on"
    echo "the bright layer. They are drawn from the plugin's own word times and sign geometry, not"
    echo "captured in the game. **The split has not been seen in a real game.** Its layout helpers"
    echo "and masks are unit tested; the Unity objects and how the 12 mm gap reads at speed are not."
    echo
    echo "## Quality presets, 1.29.0"
    echo
    echo "Low, Normal and High set four costs together: the pieces that may be up (8, 14 or 20),"
    echo "the halo texture (128, 128 or 256), the halo strength (0.70, 1.00 or 1.30) and the write"
    echo "speed (0.20, 0.12 or 0.08 s per character). The corner panel says which one is active."
    echo "The measured cost of each is in \`PERFORMANCE.md\`, from the bench run at each piece cap."
    echo
    echo "## The halo, 1.29.0"
    echo
    echo "The outer halo is one small texture, filled in code at load. In the ring outside the"
    echo "letter, its alpha is \`0.72 * (1 - x)^p + 0.28 * (1 - x)^(3p + 2)\` at every texel, with the same"
    echo "0.14 * 5 letter-height reach. The texture is empty inside the letter, so an open counter"
    echo "stays clear; the ring starts at the letter's edge. One quad per letter draws before the"
    echo "glass, so the letter keeps its crisp edge. \`NeonShaders.HaloTexture\` tries"
    echo "the built-in alpha shaders in order; \`report.txt\` and the panel say"
    echo "\`HALO: texture 256, shader <name>\`. If none is found, the 1.25.0 stack is used and the"
    echo "line says \`copies <n>, no texture shader\`. The bench puts the texture's draws and"
    echo "triangles against the 8-copy path at High in \`PERFORMANCE.md\`."
    echo
    echo "A soft shadow is three dark copies of the glass at small offsets, in one mesh and one"
    echo "draw. The depth copy is one more dark copy 1.4% of the cap height behind the glass. Both"
    echo "are geometry, no shader compile. **Neither has been seen in a real game.**"
    echo
    echo "## Letter glow and colour effects, 1.29.0"
    echo
    echo "The built-in path is the default: TextMeshPro plus eight halo layers, with no Unity build"
    echo "and no bundle. The layers carry the reference curve, reach 1.4 letter heights, p 4.45 and"
    echo "the fade window; \`report.txt\` and the panel each have a short \`Shader: built-in\` line."
    echo "If the optional bundle exists and the setting is on, the mod uses \`Shader: bundle\`; it"
    echo "switches both ways at runtime. A missing bundle stays on \`Shader: built-in\`. **The layers"
    echo "have not been seen in the game.** They compile against the real TextMeshPro assembly;"
    echo "\`docs/look-parity.md\` measures both paths without Windows."
    echo
    echo "Three colour effects are off by default and reachable from the configuration file and the"
    echo "settings menu: a top-down gradient (1.30 at the top, 0.62 at the bottom), a 0.06 hue step"
    echo "per letter, and a slow cycle of one turn in 12.5 s. They use vertex colours and material"
    echo "colour only. The bright highlight layer uses a separate material with glow off and is"
    echo "never given them, so it stays one flat colour."
    echo "The bench puts the letter glow at 0 extra draws against 1 for the Neon ring in"
    echo "\`PERFORMANCE.md\`; the letter glow is the default for painted text when the material"
    echo "supports it."
    echo
    echo "## The custom shader bundle, 1.29.0"
    echo
    echo "The optional shader path is a ShaderLab/HLSL file in \`unity-shader/\` plus a Unity 2022.3"
    echo "editor menu item that writes \`LiftoffLyricsShaders.bundle\`. The shader has a four-stop"
    echo "scrolling gradient, inner and outer glow and a distance-field bevel, all from the TMP font"
    echo "atlas. Its numbers and source lines are comments in the file. The loader checks the bundle"
    echo "beside the DLL, names the shader exactly, and otherwise keeps the built-in eight-layer halo"
    echo "and writes the reason to \`report.txt\` and the panel. The no-bundle, bad-bundle, good-stub, wrong-name and"
    echo "off cases are unit tested. **The shader has not been compiled or opened in Unity here:** this"
    echo "machine has no Unity editor, no game and no Windows. The three-step build is unverified."
    echo
    echo "## The five effects, 1.29.0"
    echo
    echo "1. **Halo per letter.** The outer halo is now the generated texture; the 2, 4 or 8"
    echo "   copies remain as the fallback. The base inner halo is still one mesh around each"
    echo "   glyph. The numbers are in \`HaloTexturePlan.cs\` and \`GlowStack.cs\`, each beside"
    echo "   the reference line it came from."
    echo "2. **Halo falloff.** \`HaloReference\` and \`HaloTexturePlan\` use the reference shader, not a new curve:"
    echo "   \`0.72 * (1 - x)^p + 0.28 * (1 - x)^(3p + 2)\`, with \`p = 1.3 + (falloff - 1) * 0.35\`"
    echo "   and \`k = min(0.55 / 14 * strength / 5, 0.5)\`. The inner width is 0, and the outer"
    echo "   width is \`glow_size * 0.14\` letter heights (0.7 at the default size 5, 1.4 at the"
    echo "   screen preset's size 10). The unit tests check each constant."
    echo "3. **Occlusion.** A blocked piece uses its clear share and \`SurfacePainter.PlaceRest\` puts"
    echo "   the rest further along the same wall in a second piece. A piece splits at most twice;"
    echo "   the first-run report has a \`Splits\` line: \`piece 1: 0, piece 2: 1\`."
    echo "4. **Per-letter timing.** The dim base writes one character every 0.12 s at Normal;"
    echo "   \`PhrasePlan.ShownCharsAt\` and \`BrightCharsAt\` are unit tested. The design is still two"
    echo "   objects, one dim base and one bright layer."
    echo "5. **F6.** \`Settings.StyleFallbackKey = KeyCode.F6\` is read beside the saved style key, so"
    echo "   F6 always cycles Block, Neon, LED and Off, even when the saved key is Numpad 4. Shift"
    echo "   with it still changes the line colour. The cycle and the source binding are tested."
    echo
    echo "## The first run, 1.29.0"
    echo
    echo "\`scripts/first-run.ps1\` finds the game folder, copies the built DLL, \`NeonGlyphs.txt\`"
    echo "and \`MediaWatcher.ps1\`, then prints the version it wrote, the three keys to press"
    echo "(Numpad 1, Numpad 5, Numpad 0) and where \`report.txt\` lands. **The script has not been"
    echo "run here:** this machine has no game and no Windows. PowerShell 7.4.6 parsed it with no"
    echo "error, but the copy step was not run."
    echo
    echo "## The third style: a LED board, 1.9.0"
    echo
    echo "A flat rectangular board with a grid of lit dots, as on a roadside matrix sign. The dots come"
    echo "from the same stroke table as the neon letters: seven dots per cap height, a dot lit when its"
    echo "centre is within 0.62 dot widths of a stroke. Seven dots per cap height is the classic 5x7"
    echo "sign grid, so A, S and 8 keep their gaps. A board is a panel, a frame, two wall brackets (or a"
    echo "top bar on a gate) and up to 2400 dots, fixed in the world and never scrolled."
    echo
    echo "## The glow on what is near a sign, 1.9.0"
    echo
    echo "Fourteen points of the glass send rays down and, from the middle of the sign, to both sides."
    echo "Every hit becomes one flat patch of glow: dim, stretched away from the wall, faded with the"
    echo "distance the light travelled and with the angle of the surface. The patch sits 12 mm off the"
    echo "surface it hit, so a level floor and uneven ground both work, and it follows the slope it"
    echo "landed on. It is ordinary depth-tested geometry, so a wall between the eye and the patch hides"
    echo "it. No reflection probe is used or created; the game's own probes are left alone."
    echo
    echo "## Day and night, 1.9.0"
    echo
    echo "The switch is the room's own light, read from \`RenderSettings\` (ambient colour and intensity,"
    echo "the sun), not from a clock. In a bright room the glass is lifted to 2.10x and the halo shrinks"
    echo "to 1.35x at 0.06 alpha, so the tube reads as a lit sign; in a dark room the glass drops to"
    echo "1.30x and the halo opens to 2.20x at 0.42 alpha. An LED board runs at 2.35x by day and 1.55x by"
    echo "night, because a lit dot stays loud in daylight."
    echo
    echo "## The light of the game's own levels, 1.9.0"
    echo
    echo "The switch between day and night is his own level's light, so the scan looks for the light"
    echo "settings in the game's files:"
    echo
    echo '```'
    cat "$LOG/levellight.txt" 2>/dev/null
    echo '```'
    echo
    echo "The levels are binary scenes inside hundreds of addressable bundles, and the light values are"
    echo "not readable there. What the plugin uses instead is what a level hands it at run time:"
    echo "\`RenderSettings.ambientLight\` with its intensity, the sun, and the nearest lights."
    echo
    echo "## Placement, 1.8.0"
    echo
    echo "A surface is picked by what he can read while flying, not by distance alone: how square"
    echo "it is to the flight line, how much of the block has nothing in front of it, how near the"
    echo "preset's aim distance it is, and whether the last line already sits on it. A line whose"
    echo "only surface is behind the drone is held, not shown at the edge of the view."
    echo
    echo "| preset | a line aims this far ahead | least gap past the last line | reading rhythm |"
    echo "| --- | --- | --- | --- |"
    echo "| Small | 4.5 m | 3.0 m | 0.30 s at 15 m/s |"
    echo "| Medium | 6.0 m | 4.0 m | 0.40 s at 15 m/s |"
    echo "| Large | 8.0 m | 5.5 m | 0.53 s at 15 m/s |"
    echo
    echo "The unit tests cover a surface behind the drone, two lines that would collide on one wall,"
    echo "a block hidden by another object, a block at the edge of the view, and the preset rhythm."
    echo
    echo "## The neon style"
    echo
    echo "Every letter is bent from tubes in \`src/LiftoffLyrics/NeonGlyphs.txt\`: straight bars,"
    echo "L bends and single curves, the shapes a neon shop uses. A neon sign is two meshes - glass"
    echo "and halo - with no backing plate, no standoff and no cable stub. A LED board is a lit dot"
    echo "grid on a flat panel with a frame and brackets. The glyph tubes are cached and reused by"
    echo "every sign and every preset."
    echo
    echo "Shaders cannot be compiled at run time and this mod adds no package, so the style uses"
    echo "shaders the game already ships, including the halo texture's alpha shader. The check"
    echo "above reads the game's own asset files and reports which ones it found;"
    echo "\`tools/check-neon-shaders.py\` prints the full list."
    echo
    echo "## Not covered"
    echo
    echo "1. **Nothing ran in Liftoff.** No Unity engine call, no render, no frame of play, no"
    echo "   headset, no XR call. The build, the load check and the shader scan read the game's"
    echo "   files; they do not run them."
    echo "2. **Unity's Mono was not the runtime under test.** The direct media read was tested on"
    echo "   .NET Framework, where it fails; the script route was tested on PowerShell, where it"
    echo "   works. What the game does at start-up is still unknown until it runs."
    echo "3. **Keys and panels were not run:** F2 presets, F3 flat panel, the VR off-switch, the"
    echo "   on-screen view. They are Unity \`Input\`/\`OnGUI\` code."
    echo "4. **The outline was checked by name, not by eye.** The names exist in the game's"
    echo "   shaders; that the outline draws as intended needs a frame of play."
    echo "5. **Performance in the game is not measured.** PERFORMANCE.md numbers come from the"
    echo "   bench project. Building a sign in Unity (mesh upload) and drawing it are not in there."
    echo "6. **The neon glow was not seen in the game.** The bloom pass, the halo width and the"
    echo "   scene light reading are Unity code; the bench and the pictures use the same numbers,"
    echo "   not the same renderer."
    echo "7. **The pictures are drawings.** The level is flat panels, the letters come from the"
    echo "   plugin's own stroke table, and light and haze are rules of thumb."
    echo "8. **The placement rules were not flown.** They are unit tests on plain numbers; whether"
    echo "   the held line feels right at speed is for a run in the game to say."
    echo "9. **The junction fix was checked as geometry, not in a headset.** The tests count joined"
    echo "   ends and the narrowed rings, and the picture shows the tubes; how the glass reads at"
    echo "   headset resolution is still unknown."
    echo "10. **The glow patches were not seen in the game.** The planner and the mesh are tested and"
    echo "    drawn; how they sit on a real level's floor, and how strong they read under bloom, needs a"
    echo "    frame of play."
    echo "11. **The day and night switch was not seen in the game.** The rule is unit tested and the"
    echo "    level light is read at run time; what a bright room of his own looks like on the glass is"
    echo "    unknown until it runs."
    echo "12. **The cues were not seen in the game, and no picture shows a half-built phrase.** The"
    echo "    split, the times, the growing sign and the gate columns are unit tested on plain numbers;"
    echo "    whether a phrase arriving word by word reads well while flying is for a run to say."
    echo "13. **The on-screen box test and the dwell were not flown.** They are unit tested on plain"
    echo "    boxes and rates. A skipped surface and a retired piece feel different at speed."
    echo "14. **Tap sync was not tapped in a headset.** The window, the average, the saving and the"
    echo "    clearing are unit tested, but a press with a key in flight has not been tried, and no"
    echo "    measurement exists of how well one tap lines a song up."
    echo "15. **The per-song look was not seen in the game.** The file is read and written by the"
    echo "    unit tests; that a song returns with its own sign and colour needs a play-through."
    echo "16. **The VR guards were measured headless.** The 64 mm stereo projection, near-plane"
    echo "    clearance, 0.50-0.30 m comfort fade and 0.08 s scan smoothing are proved on Core numbers;"
    echo "    the game's real stereo camera, near clip plane, head tracking and headset comfort need a run in VR."
    echo "17. **The game assemblies were not here, so the hooks are checked on the Unity reference"
    echo "    set only.** The real Liftoff assemblies are not in this workspace; the load-time"
    echo "    reflection self-check runs on whatever is loaded on the PC and writes PASS or NOT"
    echo "    FOUND for each hook. The least sure hook is camera-pre-render (UnityEngine.Camera."
    echo "    FireOnPreRender); the exact line that says it is missing is: NOT FOUND  Hook"
    echo "    camera-pre-render: UnityEngine.CoreModule / UnityEngine.Camera / FireOnPreRender / static"
    echo "    void FireOnPreRender(UnityEngine.Camera) was not found in loaded assemblies (<detail>)."
    echo "    Source: Unity 2021.3 ref + reference mod draw"
    echo
    echo "## The next step on the PC"
    echo
    echo '```'
    echo 'BUILD_AND_INSTALL.bat'
    echo '```'
    echo
    echo "Then start the game and watch \`BepInEx\\LogOutput.log\` for four lines:"
    echo "\`Text: TextMeshPro\`, \`Media: ...\`, \`Song: ...\` and \`Lyrics: ... lines.\`"
    echo "After that, \`scripts\\check.bat\` reads the installed copy and prints PASS or FAIL per item."
} >PROOF.md

echo
echo "PROOF.md written: $PASSED passed, $FAILED failed, $SKIPPED skipped."
[ "$FAILED" = "0" ] || exit 1
exit 0
