#!/usr/bin/env python3
"""Draw a proof image from testout/surface-pages.txt.

The numbers in that file come from the real fitter (SurfaceFitter.Plan), so the picture
shows exactly which words the plugin would put on which surface. Only the drawing is
Python; the placement logic is the C# that ships in the plugin.
"""
import os
import re
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "surface-pages.txt")
OUT = os.path.join(ROOT, "testout", "proof-storyboard.png")

PX_PER_M = 330
WIDTH = 1200
BG = (24, 27, 32)
BOX = (45, 51, 59)
EDGE = (86, 96, 107)
TEXT = (232, 234, 236)
MUTED = (150, 158, 167)
COLOURS = [(255, 138, 61), (126, 231, 135), (121, 192, 255), (255, 123, 114), (242, 204, 96)]


def font(size, bold=False, mono=False):
    names = []
    if mono:
        names = ["DejaVuSansMono-Bold.ttf" if bold else "DejaVuSansMono.ttf"]
    else:
        names = ["DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"]
    for name in names:
        for base in ("/usr/share/fonts/truetype/dejavu/", "/usr/share/fonts/dejavu/"):
            path = os.path.join(base, name)
            if os.path.exists(path):
                return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def parse(path):
    surfaces = []
    header = re.compile(r"^surface (\d+) \(([0-9.]+) m x ([0-9.]+) m\): (\d+) words")
    current = None
    with open(path, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.rstrip("\n")
            match = header.match(line.strip())
            if match:
                current = {
                    "index": int(match.group(1)),
                    "width": float(match.group(2)),
                    "height": float(match.group(3)),
                    "words": int(match.group(4)),
                    "rows": [],
                }
                surfaces.append(current)
            elif current is not None and line.startswith("    ") and line.strip():
                current["rows"].append(line.strip())
    return surfaces


def main():
    surfaces = parse(SRC)
    title = font(26, bold=True)
    sub = font(15)
    caption = font(14, mono=False)
    row_font = font(21, mono=True)

    height = 150
    for surface in surfaces:
        rows = max(1, len(surface["rows"]))
        height += 30 + rows * 30 + 18 + 58
    height = max(height, 420)

    image = Image.new("RGB", (WIDTH, height), BG)
    draw = ImageDraw.Draw(image)
    draw.text((40, 34), "Liftoff Lyrics - words on surfaces (offline proof)", font=title, fill=TEXT)
    draw.text((40, 72),
              "These rows come from the shipped fitting code. Each surface takes as many words as fit;",
              font=sub, fill=MUTED)
    draw.text((40, 92),
              "the rest carry on to the next surface in song order. Box widths are to scale.",
              font=sub, fill=MUTED)

    y = 132
    for slot, surface in enumerate(surfaces):
        colour = COLOURS[slot % len(COLOURS)]
        box_w = int(min(WIDTH - 120, max(160, surface["width"] * PX_PER_M)))
        rows = max(1, len(surface["rows"]))
        box_h = rows * 30 + 18
        draw.text((40, y - 4),
                  "surface %d - %.2f m x %.2f m - %d words - bottom of the view"
                  % (surface["index"], surface["width"], surface["height"], surface["words"]),
                  font=caption, fill=MUTED)
        draw.rectangle([40, y + 14, 40 + box_w, y + 14 + box_h], fill=BOX, outline=EDGE, width=2)
        for r, row in enumerate(surface["rows"]):
            draw.text((56, y + 24 + r * 30), row, font=row_font, fill=colour)
        y += 14 + box_h + 46

    draw.text((40, y + 6), "Words are fixed in the world once painted. A head turn does not move them.",
              font=sub, fill=MUTED)
    image.save(OUT)
    print("wrote", OUT, image.size)


if __name__ == "__main__":
    main()
