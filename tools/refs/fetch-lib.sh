#!/usr/bin/env bash
# Downloads the public reference assemblies used by the offline plugin build.
# Output: tools/refs/lib/ and tools/refs/tmpro-real/Unity.TextMeshPro.dll plus UnityEngine.UI.dll.
# Needs: bash, curl, unzip and a .NET SDK (dotnet 6 or newer).
# Usage: bash tools/refs/fetch-lib.sh
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DOTNET="${DOTNET:-dotnet}"
LIB="$HERE/lib"
TMPRO="$HERE/tmpro-real"
WORK="${TMPDIR:-/tmp}/liftoff-offline-refs"
UNITY_URL="https://api.nuget.org/v3-flatcontainer/unityengine.modules/2021.3.33/unityengine.modules.2021.3.33.nupkg"
BEP_URL="https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.3/BepInEx_win_x64_5.4.23.3.zip"

mkdir -p "$LIB"

if [ ! -f "$LIB/BepInEx.dll" ] || [ ! -f "$LIB/UnityEngine.CoreModule.dll" ]; then
    rm -rf "$WORK"
    mkdir -p "$WORK/unity" "$WORK/bep"
    echo "== UnityEngine.Modules 2021.3.33 from nuget.org"
    curl -fsSL -o "$WORK/unity.nupkg" "$UNITY_URL"
    unzip -q -o "$WORK/unity.nupkg" -d "$WORK/unity"
    chmod -R u+rwX "$WORK/unity"
    cp "$WORK/unity/lib/netstandard2.0"/UnityEngine*.dll "$LIB"/
    echo "== BepInEx 5.4.23.3 from the official GitHub release"
    curl -fsSL -o "$WORK/bep.zip" "$BEP_URL"
    unzip -q -o "$WORK/bep.zip" -d "$WORK/bep"
    cp "$WORK/bep/BepInEx/core/BepInEx.dll" \
       "$WORK/bep/BepInEx/core/0Harmony.dll" \
       "$WORK/bep/BepInEx/core/0Harmony20.dll" \
       "$WORK/bep/BepInEx/core/BepInEx.Harmony.dll" \
       "$LIB"/
    if command -v sha256sum >/dev/null 2>&1; then
        (cd "$LIB" && printf '%s  %s\n' \
            "9fe4a88d4f949fcdb3222a05c1902fec94f99655501e5eb60408543492ce9884" "BepInEx.dll" \
            "1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031" "0Harmony.dll" \
            "553f73c1beba0f0401612820e2c5ba44bed2e1ec4db96596daea8b4766477070" "0Harmony20.dll" \
            "05d5a58c532dcd7e95bcc0835243b133c56954b11847f818c105e5b842e4ade3" "BepInEx.Harmony.dll" |
            sha256sum -c -)
    fi
    rm -rf "$WORK"
fi

if [ ! -f "$TMPRO/Unity.TextMeshPro.dll" ] || [ ! -f "$TMPRO/UnityEngine.UI.dll" ]; then
    DOTNET="$DOTNET" bash "$TMPRO/build-real-tmpro.sh"
fi

echo "OK  offline references in $HERE"
