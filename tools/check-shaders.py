#!/usr/bin/env python3
"""Check the shader property names the plugin sets against the game's own asset files.

The plugin sets these on the TextMeshPro material (src/LiftoffLyrics/TextRig.cs):

    _OutlineWidth   float
    _OutlineColor   colour
    OUTLINE_ON      shader keyword

If a name is wrong the words still exist but they can be invisible. This tool looks for
each name in the game's Unity asset files and prints PASS or FAIL for each one.

Usage:  python tools/check-shaders.py [game folder]
Exit:   0 when every name was found, 1 otherwise.
"""
import glob
import os
import sys

NAMES = [
    ("_OutlineWidth", "float, the outline width"),
    ("_OutlineColor", "colour, the outline colour"),
    ("OUTLINE_ON", "shader keyword that switches the outline on"),
    ("_FaceColor", "colour, the face of the letters (sanity check: TMP text is here at all)"),
]

DEFAULT_GAME = r"T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"


def find_game():
    if len(sys.argv) > 1:
        return sys.argv[1]
    env = os.environ.get("LIFTOFF_GAME")
    if env:
        return env
    return DEFAULT_GAME


def main():
    game = find_game()
    data = os.path.join(game, "Liftoff Micro Drones_Data")
    files = sorted(glob.glob(os.path.join(data, "*.assets")))
    print("Shader names the plugin sets, looked for in the game's asset files")
    print("game:  " + game)
    if not files:
        print("FAIL: no .assets files found. Pass the game folder as the first argument.")
        return 1

    blobs = []
    for path in files:
        with open(path, "rb") as handle:
            blobs.append((os.path.basename(path), handle.read()))

    failed = 0
    for name, what in NAMES:
        needle = name.encode("ascii")
        hits = [label for label, blob in blobs if needle in blob]
        if hits:
            print("PASS  %-14s %-58s in %s" % (name, what, ", ".join(hits[:3])))
        else:
            failed += 1
            print("FAIL  %-14s %-58s not found in %d asset file(s)" % (name, what, len(blobs)))

    print("")
    if failed:
        print("RESULT: %d name(s) missing. The plugin would set a property the shader does not have."
              % failed)
        return 1

    print("RESULT: every property name and keyword the plugin sets exists in the game's shaders.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
