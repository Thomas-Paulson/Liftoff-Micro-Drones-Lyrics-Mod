#!/usr/bin/env python3
"""Read the game's own files and say which shaders and post effects it ships.

The neon style has to pick shaders the game already has: a plugin cannot compile a shader
at run time, and the mod may not add a package. This script answers three questions with
the game's files, not with memory:

  1. Which unlit / additive shaders exist in the shipped asset files?
  2. Does the game have a bloom post effect, and which one?
  3. Do the shader property names the plugin sets exist?

Use:  python tools/check-neon-shaders.py "T:\\SteamLibrary\\steamapps\\common\\Liftoff Micro Drones"
Exit: 0 when every shader candidate the plugin may use was found.
"""
import os
import re
import sys

# Shader names the plugin tries, in order. Core = the glass, Halo = the outer glow,
# Plate = the backing plate. The first one the game actually ships is used.
CANDIDATES = {
    "core": [
        "Sprites/Default",
        "Particles/Standard Unlit",
        "Unlit/Transparent",
        "Legacy Shaders/Particles/Alpha Blended",
    ],
    "halo": [
        "Legacy Shaders/Particles/Additive",
        "Mobile/Particles/Additive",
        "Particles/Additive",
        "Sprites/Default",
    ],
    "plate": [
        "Standard",
        "Legacy Shaders/Diffuse",
        "Sprites/Default",
    ],
    "texture": [
        "Sprites/Default",
        "Legacy Shaders/Particles/Alpha Blended",
        "Unlit/Transparent",
        "Legacy Shaders/Particles/Additive",
        "Mobile/Particles/Additive",
    ],
}

POST_EFFECTS = [
    ("Unity.Postprocessing.Runtime.dll", "the Unity post-processing stack (v2)"),
    ("AmplifyBloom.dll", "Amplify Bloom"),
    ("AmplifyOcclusion.dll", "Amplify Occlusion"),
    ("AmplifyColor.dll", "Amplify Color"),
]

BLOOM_SHADERS = ["Bloom", "Hidden/PostProcessing", "AmplifyBloom", "PostProcessLayer"]


def asset_files(data_dir):
    names = []
    for entry in sorted(os.listdir(data_dir)):
        path = os.path.join(data_dir, entry)
        if not os.path.isfile(path):
            continue
        if entry.endswith(".assets") or entry == "globalgamemanagers" or entry.startswith("level"):
            names.append(path)
    return names


def read_bytes(path, limit=64 * 1024 * 1024):
    try:
        with open(path, "rb") as handle:
            return handle.read(limit)
    except OSError:
        return b""


def main():
    game = sys.argv[1] if len(sys.argv) > 1 else r"T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
    if not os.path.isdir(game):
        print("game folder not found: " + game)
        return 2

    data_dir = None
    for entry in os.listdir(game):
        candidate = os.path.join(game, entry)
        if entry.endswith("_Data") and os.path.isdir(candidate):
            data_dir = candidate
            break
    if data_dir is None:
        print("no *_Data folder in " + game)
        return 2

    blobs = []
    for path in asset_files(data_dir):
        blobs.append((os.path.basename(path), read_bytes(path)))

    print("asset files read: " + str(len(blobs)) + " from " + data_dir)
    print("")

    print("Shaders the plugin may use")
    found = {}
    for role, names in CANDIDATES.items():
        hits = []
        for name in names:
            needle = name.encode("utf-8")
            where = [label for label, blob in blobs if needle in blob]
            if where:
                hits.append((name, where[0], len(where)))
        found[role] = hits
        if hits:
            for name, first, count in hits:
                print("  %-7s %-40s in %s (%d file(s))" % (role, name, first, count))
        else:
            print("  %-7s none of: %s" % (role, ", ".join(names)))

    print("")
    print("Post effects the game ships")
    managed = os.path.join(data_dir, "Managed")
    bloom = False
    for dll, label in POST_EFFECTS:
        path = os.path.join(managed, dll)
        if os.path.exists(path):
            size = os.path.getsize(path)
            print("  found  %-34s %8d bytes  %s" % (dll, size, label))
            if "Bloom" in dll:
                bloom = True
        else:
            print("  none   %-34s %s" % (dll, label))

    for name in BLOOM_SHADERS:
        needle = name.encode("utf-8")
        where = [label for label, blob in blobs if needle in blob]
        if where:
            print("  string %-24s in %s" % (name, ", ".join(where[:3])))
            if "Bloom" in name:
                bloom = True

    print("")
    print("Shader property names the plugin sets")
    wanted = ["_TintColor", "_Color", "_EmissionColor", "_MainTex", "_Glossiness", "_BaseColor"]
    missing = []
    for name in wanted:
        needle = name.encode("utf-8")
        if any(needle in blob for _, blob in blobs):
            print("  found  " + name)
        else:
            missing.append(name)
            print("  absent " + name + " (the plugin sets it only when the material has it)")

    print("")
    core_ok = bool(found["core"])
    halo_ok = bool(found["halo"])
    plate_ok = bool(found["plate"])
    texture_ok = bool(found["texture"])
    if bloom:
        print("RESULT: bloom is in the game, the glass can glow above white and be picked up by it; "
              "core shader %s, halo shader %s, texture shader %s, plate shader %s"
              % ("found" if core_ok else "MISSING", "found" if halo_ok else "MISSING",
                 "found" if texture_ok else "MISSING", "found" if plate_ok else "MISSING"))
    else:
        print("RESULT: no bloom post effect found in the game files, so the glow is the halo tube only; "
              "texture shader %s" % ("found" if texture_ok else "MISSING"))

    return 0 if (core_ok and halo_ok and plate_ok and texture_ok) else 1


if __name__ == "__main__":
    sys.exit(main())
