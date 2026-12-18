#!/usr/bin/env python3
"""Draw the neon and word-highlight pictures from docs/preview/layout-neon-*.json
and docs/preview/layout-highlight-*.json.

The geometry comes from the plugin's own code (src/LiftoffLyrics.Preview uses the shipping
stroke table, typesetter, curl and mounting code). This script only paints: it fills the
stand-in level, then draws each tube path three times - a wide soft halo, the glass, and a
hot core - at the width the real tube would cover on a 1920x1080 screen.

    python tools/render-neon.py
"""

import glob
import json
import math
import os

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

W, H = 1920, 1080
OUT = "docs/preview"
FONT_CANDIDATES = [
    "tools/fonts/ArchivoBlack-Regular.ttf",
    "C:/Windows/Fonts/ariblk.ttf",
    "C:/Windows/Fonts/arialbd.ttf",
]

MATERIALS = {
    "brick": (92, 56, 46),
    "brick2": (80, 62, 52),
    "concrete": (100, 100, 96),
    "pavement": (78, 78, 76),
    "road": (48, 49, 52),
    "wood": (100, 70, 40),
    "farwall": (62, 68, 76),
    "billboard": (54, 60, 68),
}


def font(size):
    for path in FONT_CANDIDATES:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def clamp(value, low=0, high=255):
    return max(low, min(high, int(value)))


def hex_rgb(text):
    text = text.lstrip("#")
    return (int(text[0:2], 16), int(text[2:4], 16), int(text[4:6], 16))


def sky(img, night):
    draw = ImageDraw.Draw(img)
    top = (9, 11, 17) if night > 0.5 else (26, 33, 46)
    bottom = (14, 17, 24) if night > 0.5 else (58, 62, 68)
    for y in range(H):
        t = y / float(H)
        draw.line(
            [(0, y), (W, y)],
            fill=(
                clamp(top[0] + (bottom[0] - top[0]) * t),
                clamp(top[1] + (bottom[1] - top[1]) * t),
                clamp(top[2] + (bottom[2] - top[2]) * t),
            ),
        )


def fill_surface(img, surface, night):
    points = [tuple(p) for p in surface["points"]]
    base = MATERIALS.get(surface["material"], (84, 84, 84))
    shade = surface["shade"] * (0.55 if night > 0.5 else 1.0)
    fog = surface["fog"]
    colour = tuple(clamp(v * shade + 90 * fog) for v in base)

    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).polygon(points, fill=255)

    texture = Image.new("RGB", (W, H), colour)
    paint = ImageDraw.Draw(texture)
    step = 26 if surface["material"] in ("brick", "brick2") else 46
    line = tuple(clamp(v * 0.78) for v in colour)
    for y in range(-H, H * 2, step):
        paint.line([(0, y), (W, y + 8)], fill=line)
    if surface["material"] in ("brick", "brick2"):
        for x in range(-W, W * 2, step * 2):
            paint.line([(x, 0), (x + W // 2, H)], fill=line)
    img.paste(texture, (0, 0), mask)


def tube_pixels(shot, sign):
    view = shot["view"]
    tan_h = math.tan(math.radians(view["hfovDeg"] * 0.5))
    tan_v = tan_h * H / float(W)
    distance = max(0.5, sign["distance"])
    return max(1.6, sign["radius"] * 2.0 / distance / tan_v * H * 0.5)


def glass_colour(colour, warmth, night):
    """Cooler in shade, warmer under a warm lamp, brighter in the dark."""
    cool = (0.90, 0.97, 1.10)
    warm = (1.12, 1.02, 0.88)
    mix = 0.5 + 0.5 * max(-1.0, min(1.0, warmth))
    tint = tuple(cool[i] + (warm[i] - cool[i]) * mix for i in range(3))
    gain = 1.05 + 1.30 * night
    return tuple(clamp(colour[i] * tint[i] * gain) for i in range(3))


def draw_sign(img, shot, sign):
    tube = tube_pixels(shot, sign)
    night = sign.get("night", 0.3)
    colour = hex_rgb(sign["colour"])
    glass = glass_colour(colour, sign.get("warmth", 0.0), night)

    draw = ImageDraw.Draw(img)

    # A neon sign has no backing plate or hardware now; old layout files may still have one.
    plate = sign.get("plate")
    if plate:
        draw.polygon([tuple(p) for p in plate], fill=(21, 22, 26))
        draw.line([tuple(p) for p in plate] + [tuple(plate[0])], fill=(46, 46, 50), width=2)

    for line in sign.get("hardware", []):
        width = max(1, int(round(tube * 0.55)))
        draw.line([tuple(p) for p in line], fill=(56, 56, 60), width=width)

    paths = [[tuple(p) for p in path] for path in sign.get("paths", [])]
    if not paths:
        return

    # Halo: two blurred passes, the wide one dimmer.
    wide = Image.new("RGB", (W, H), (0, 0, 0))
    wd = ImageDraw.Draw(wide)
    for path in paths:
        wd.line(path, fill=tuple(int(c * 0.55) for c in glass), width=max(3, int(tube * 4.2)),
                joint="curve")
    wide = wide.filter(ImageFilter.GaussianBlur(max(2.5, tube * 2.4)))

    tight = Image.new("RGB", (W, H), (0, 0, 0))
    td = ImageDraw.Draw(tight)
    for path in paths:
        td.line(path, fill=tuple(int(c * 0.85) for c in glass), width=max(2, int(tube * 1.9)),
                joint="curve")
    tight = tight.filter(ImageFilter.GaussianBlur(max(1.6, tube * 0.9)))

    img.paste(ImageChops.add(img, wide), (0, 0))
    img.paste(ImageChops.add(img, tight), (0, 0))

    # The glass itself, then the hot centre of the tube.
    draw = ImageDraw.Draw(img)
    hot = tuple(clamp(c * 0.75 + 96) for c in glass)
    for path in paths:
        draw.line(path, fill=glass, width=max(2, int(round(tube))), joint="curve")
    for path in paths:
        draw.line(path, fill=hot, width=max(1, int(round(tube * 0.45))), joint="curve")


def draw_reflection(img, shot):
    """The glow a sign leaves on the floor and the wall: flat patches, blurred, faded."""
    items = shot.get("reflection") or []
    if not items:
        return
    colour = hex_rgb(shot["neon"][0]["colour"]) if shot.get("neon") else (255, 138, 61)

    # A wide, very dim wash, as if the light had gone through a cheap diffuser.
    wash = Image.new("RGB", (W, H), (0, 0, 0))
    wd = ImageDraw.Draw(wash)
    for item in items:
        shade = 0.25 + 0.55 * item.get("a", 0.3)
        wd.polygon([tuple(p) for p in item["p"]], fill=tuple(int(c * shade * 0.55) for c in colour))
    wash = wash.filter(ImageFilter.GaussianBlur(30))
    img.paste(ImageChops.add(img, wash), (0, 0))

    # The patch itself: a stretched, dim copy of the glow, brightest near the sign.
    patch = Image.new("RGB", (W, H), (0, 0, 0))
    pd = ImageDraw.Draw(patch)
    for item in items:
        shade = 0.22 + 0.78 * item.get("a", 0.3)
        pd.polygon([tuple(p) for p in item["p"]], fill=tuple(int(c * shade * 0.62) for c in colour))
    patch = patch.filter(ImageFilter.GaussianBlur(10))
    img.paste(ImageChops.add(img, patch), (0, 0))


def draw_led(img, shot):
    """The matrix board: a dark panel, a frame, and a grid of lit dots."""
    led = shot.get("led")
    if not led:
        return

    colour = hex_rgb(led.get("colour", "#ff8a3d"))
    draw = ImageDraw.Draw(img)

    board = led.get("board")
    if board:
        draw.polygon([tuple(p) for p in board], fill=(14, 15, 19))
        draw.line([tuple(p) for p in board] + [tuple(board[0])], fill=(58, 60, 68), width=3)

    for segment in led.get("frame", []):
        draw.line([tuple(p) for p in segment], fill=(82, 84, 94), width=4)

    dots = led.get("dots", [])
    if not dots:
        return

    glow = Image.new("RGB", (W, H), (0, 0, 0))
    gd = ImageDraw.Draw(glow)
    for x, y, r in dots:
        gd.ellipse([x - r * 1.9, y - r * 1.9, x + r * 1.9, y + r * 1.9],
                   fill=tuple(int(c * 0.42) for c in colour))
    glow = glow.filter(ImageFilter.GaussianBlur(5))
    img.paste(ImageChops.add(img, glow), (0, 0))

    draw = ImageDraw.Draw(img)
    hot = tuple(clamp(c * 0.35 + 92) for c in colour)
    for x, y, r in dots:
        draw.ellipse([x - r * 0.85, y - r * 0.85, x + r * 0.85, y + r * 0.85], fill=hot)


def wrap(text, width):
    words = text.split()
    lines, line = [], ""
    for word in words:
        if len(line) + len(word) + 1 > width:
            lines.append(line)
            line = word
        else:
            line = (line + " " + word).strip()
    if line:
        lines.append(line)
    return lines


def label(img, shot):
    """A thin band at the bottom for the title, and the notes on the wall at the top left."""
    draw = ImageDraw.Draw(img)
    night = max([s.get("night", 0.3) for s in shot.get("neon", [])] or [0.3])
    text_colour = (238, 240, 244)
    muted = (176, 184, 196)

    # Notes: a dark panel top left, over the wall, so no sign is covered.
    lines = []
    for note in shot["notes"][:3]:
        lines.extend(wrap(note, 92))
    panel_top = 104
    panel_height = 20 + len(lines) * 23
    draw.rectangle([40, panel_top, 1040, panel_top + panel_height], fill=(11, 12, 16))
    draw.line([(40, panel_top), (1040, panel_top)], fill=(58, 62, 70), width=1)
    y = panel_top + 12
    for line in lines:
        draw.text((56, y), line, font=font(18), fill=muted)
        y += 23

    caption = shot.get("caption") or ""
    if caption:
        draw.text((64, 34), caption, font=font(19), fill=(152, 160, 172))
    draw.text((64, 62), "Night " + ("on" if night > 0.5 else "off") +
              " - glass and halo from NeonSignGeometry, no plate", font=font(16), fill=(116, 124, 136))

    band = 118
    draw.rectangle([0, H - band, W, H], fill=(8, 9, 12))
    draw.line([(0, H - band), (W, H - band)], fill=(54, 58, 66), width=2)
    draw.text((64, H - band + 16), shot["title"], font=font(36), fill=text_colour)
    draw.text((64, H - band + 66), shot["subtitle"], font=font(22), fill=muted)

    footer = "Drawn from the plugin's own stroke table and geometry, not a game screenshot."
    draw.text((W - 56 - draw.textlength(footer, font=font(15)), H - 34), footer, font=font(15),
              fill=(120, 128, 140))


def render(path):
    with open(path, "r", encoding="utf-8") as handle:
        shot = json.load(handle)

    night = shot.get("neon")
    if night:
        night = max([s.get("night", 0.3) for s in night])
    else:
        night = (shot.get("led") or {}).get("night", 0.3)
    img = Image.new("RGB", (W, H), (12, 14, 20))
    sky(img, night)

    for surface in sorted(shot["surfaces"], key=lambda s: -s["fog"]):
        fill_surface(img, surface, night)

    draw_reflection(img, shot)

    for sign in shot.get("neon", []):
        draw_sign(img, shot, sign)

    draw_led(img, shot)

    label(img, shot)

    target = os.path.join(OUT, shot["name"] + ".png")
    img.save(target)
    print("wrote", target, img.size)


def main():
    files = sorted(glob.glob(os.path.join(OUT, "layout-neon-*.json")) +
                   glob.glob(os.path.join(OUT, "layout-highlight-*.json")))
    if not files:
        print("no layout-neon-*.json found in", OUT)
        return 1
    for path in files:
        render(path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
