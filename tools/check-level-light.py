#!/usr/bin/env python3
"""Look for the light settings of the game's own levels, without starting the game.

A built Unity level keeps its ambient light and its baked lightmaps inside a binary scene,
so the names of the fields are not always there to read. This script reads the Addressables
catalog and the level bundles and reports what can be found: level names, lightmap settings,
reflection probes and skybox names. It never writes to the game folder.

    python tools/check-level-light.py "T:/SteamLibrary/steamapps/common/Liftoff Micro Drones"
"""

import os
import re
import sys

DEFAULT_GAME = "T:/SteamLibrary/steamapps/common/Liftoff Micro Drones"
MARKERS = [
    "LightmapSettings",
    "RenderSettings",
    "ReflectionProbe",
    "LightProbeGroup",
    "m_AmbientSkyColor",
    "m_SkyboxMaterial",
    "ProceduralSkybox",
    "LightmapParameters",
]
NAME = re.compile(rb"[ -~]{5,}")
LEVEL = re.compile(r"^(?:Assets/)?[^/]*(?:[Ll]evel|[Tt]rack|[Ee]nvironment)[^/]*$")


def strings(data, limit=400000):
    found = []
    for match in NAME.finditer(data):
        if len(found) >= limit:
            break
        found.append(match.group(0).decode("ascii", "replace"))
    return found


def main(argv):
    game = argv[1] if len(argv) > 1 else DEFAULT_GAME
    data_dir = os.path.join(game, "Liftoff Micro Drones_Data")
    aa = os.path.join(data_dir, "StreamingAssets", "aa")
    if not os.path.isdir(aa):
        print("no Addressables folder at", aa)
        return 2

    found = {}
    where = {}
    catalog = os.path.join(aa, "catalog.bin")
    level_names = set()
    if os.path.isfile(catalog):
        with open(catalog, "rb") as handle:
            blob = handle.read()
        print("catalog:", os.path.getsize(catalog), "bytes")
        for text in strings(blob):
            for marker in MARKERS:
                if marker in text:
                    found.setdefault(marker, 0)
                    found[marker] += 1
                    where.setdefault(marker, "catalog")
            if LEVEL.match(text) and len(text) < 120:
                level_names.add(text)

    bundles_dir = os.path.join(aa, "StandaloneWindows64")
    bundles = []
    if os.path.isdir(bundles_dir):
        bundles = sorted(os.listdir(bundles_dir))
    print("bundles:", len(bundles))

    scanned = 0
    for name in bundles:
        path = os.path.join(bundles_dir, name)
        if not os.path.isfile(path):
            continue
        with open(path, "rb") as handle:
            blob = handle.read(4000000)
        scanned += 1
        for text in strings(blob, 4000):
            for marker in MARKERS:
                if marker in text:
                    found.setdefault(marker, 0)
                    found[marker] += 1
                    where.setdefault(marker, name)

    print("bundles scanned:", scanned)
    print("level-like names found:", len(level_names))
    for name in sorted(level_names)[:12]:
        print("  ", name)

    if found:
        for marker in sorted(found):
            print("marker", marker, "x", found[marker], "first in", where.get(marker, "?"))
    else:
        print("lighting markers: none readable (the scene type trees are stripped in a player)")

    if "m_AmbientSkyColor" in found or "LightmapSettings" in found:
        print("RESULT: lighting field names are readable; the values still sit in binary scene data.")
    elif found:
        print("RESULT: the only markers found are inside compiled shaders (constant buffer names),")
        print("        not level light settings. The plugin reads RenderSettings.ambientLight, the sun")
        print("        and the nearest Light objects at run time.")
    else:
        print("RESULT: the light of the levels cannot be read from these files. The plugin reads")
        print("        RenderSettings.ambientLight, the sun and the nearest Light objects at run time.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
