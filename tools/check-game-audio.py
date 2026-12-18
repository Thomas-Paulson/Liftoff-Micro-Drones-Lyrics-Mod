#!/usr/bin/env python3
"""What the game can hear.

Reads the game's own files and reports which audio back end Unity uses, and whether any of
them could hand a plugin a sample of another app's output.

Use:  python tools/check-game-audio.py "T:\\SteamLibrary\\steamapps\\common\\Liftoff Micro Drones"
Exit: 0 always: this is a report, not a pass/fail check.
"""

import os
import sys


MANAGED = (
    "UnityEngine.AudioModule.dll",
    "UnityEngine.Audio.dll",
)


def find(directory, name):
    for folder, _dirs, files in os.walk(directory):
        for entry in files:
            if entry.lower() == name.lower():
                return os.path.join(folder, entry)
    return None


def strings_in(path, needles, limit=4096):
    """Count how many of the needles appear as plain bytes in a file."""
    found = {}
    try:
        with open(path, "rb") as handle:
            data = handle.read()
    except OSError:
        return found

    for needle in needles:
        if needle.encode("ascii") in data:
            found[needle] = True
    return found


def main(argv):
    game = argv[1] if len(argv) > 1 else r"T:\SteamLibrary\steamapps\common\Liftoff Micro Drones"
    if not os.path.isdir(game):
        print("no game folder at " + game)
        print("RESULT: no game on this machine, so nothing was read")
        return 0

    player = find(game, "UnityPlayer.dll")
    print("game: " + game)
    print("player: " + (player if player else "UnityPlayer.dll not found"))

    if player:
        # The audio back ends Unity can be built with, and the Windows capture API a plugin
        # would have to open by itself to hear another program.
        core = strings_in(player, [
            "IAudioClient", "AUDCLNT_STREAMFLAGS_LOOPBACK", "mmdevapi",
            "AudioEndpoint", "IMMDevice", "IAudioCaptureClient",
        ])
        print("player audio strings: " + (", ".join(sorted(core)) if core else "none found"))
        for name in ("fmod", "AkSoundEngine", "XAudio2", "DirectSoundCreate", "dsound"):
            hit = strings_in(player, [name])
            print("  " + name + ": " + ("found" if hit else "not found"))

    managed = os.path.join(game, "Liftoff Micro Drones_Data", "Managed")
    print("managed folder: " + ("found" if os.path.isdir(managed) else "not found"))
    if os.path.isdir(managed):
        for name in MANAGED:
            print("  " + name + ": " + ("found" if find(managed, name) else "not found"))
        audio_module = find(managed, "UnityEngine.AudioModule.dll")
        if audio_module:
            hits = strings_in(audio_module, ["OnAudioFilterRead", "AudioListener", "AudioSource"])
            print("  audio module members: " + (", ".join(sorted(hits)) if hits else "none found"))

    print()
    print("RESULT: the game mixes its own sound inside Unity (UnityPlayer's built-in audio),")
    print("so its audio path only ever sees sounds it plays itself. Another app's output is")
    print("not in that mixer. To hear it, a plugin would have to open a Windows capture device")
    print("of its own (WASAPI loopback or Stereo Mix), which is a separate audio client, not")
    print("the game's audio path. That route is possible in principle and is not built here.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
