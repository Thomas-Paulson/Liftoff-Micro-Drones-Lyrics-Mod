#!/usr/bin/env python3
"""Pack the project source into dist/LiftoffLyrics-<version>-source.zip.

Skips build output, caches and the dist folder itself, so the zip holds only what is
needed to build and check the plugin again.

    python tools/zip-source.py
"""

import os
import re
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SKIP_DIRS = {".git", "bin", "obj", "dist", "testout", "__pycache__", ".vs", ".idea", "Temp"}
SKIP_FILES = {".DS_Store"}


def version():
    with open(os.path.join(ROOT, "src", "LiftoffLyrics", "LiftoffLyrics.csproj"), encoding="utf-8") as handle:
        match = re.search(r"<Version>\s*([^<\s]+)\s*</Version>", handle.read())
    return match.group(1) if match else "0.0.0"


def main():
    number = version()
    target = os.path.join(ROOT, "dist", "LiftoffLyrics-" + number + "-source.zip")
    os.makedirs(os.path.dirname(target), exist_ok=True)
    count = 0
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for folder, dirs, files in os.walk(ROOT):
            dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
            for name in files:
                if name in SKIP_FILES:
                    continue
                full = os.path.join(folder, name)
                relative = os.path.relpath(full, ROOT)
                if relative.startswith("dist" + os.sep):
                    continue
                archive.write(full, relative)
                count += 1
    size = os.path.getsize(target) / 1024.0
    print("wrote", target, "({0} files, {1:.0f} KB)".format(count, size))


if __name__ == "__main__":
    main()
