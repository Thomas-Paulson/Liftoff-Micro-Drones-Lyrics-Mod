#!/usr/bin/env python3
"""Draw the preview pictures from docs/preview/layout-*.json.

The geometry, the surface choice, the fitting and the colours come from the plugin code
(src/LiftoffLyrics.Preview). This script only paints: it puts a stand-in level texture on
each surface, warps a bold glyph tile onto each word quad (perspective correct), and adds
the dark outline the plugin uses. The shadow is drawn only when a word asks for one.

    /tmp/venv/bin/python tools/render-previews.py
"""

import glob
import json
import os
import textwrap

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = "docs/preview"
W, H = 1920, 1080
TILE_PX = 512
FONT_CANDIDATES = [
    "tools/fonts/ArchivoBlack-Regular.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    "C:/Windows/Fonts/ariblk.ttf",
]
FONT_PATH = next((p for p in FONT_CANDIDATES if os.path.exists(p)), FONT_CANDIDATES[0])
RNG = np.random.default_rng(7)


# --------------------------------------------------------------------------- textures

def _noise(base, amount):
    n = RNG.normal(0.0, amount, base.shape[:2])[:, :, None]
    return np.clip(base.astype(np.float32) + n, 0, 255).astype(np.uint8)


def tex_brick(base=(120, 62, 52), mortar=(150, 143, 133), brick_h=64, brick_w=128):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = mortar
    rows = TILE_PX // brick_h
    for r in range(rows):
        offset = (brick_w // 2) if r % 2 else 0
        for c in range(-1, TILE_PX // brick_w + 1):
            x0 = c * brick_w + offset + 5
            y0 = r * brick_h + 5
            x1 = x0 + brick_w - 10
            y1 = y0 + brick_h - 10
            j = RNG.integers(-16, 16)
            colour = (np.clip(base[0] + j, 0, 255), np.clip(base[1] + j * 0.7, 0, 255),
                      np.clip(base[2] + j * 0.6, 0, 255))
            cv2.rectangle(img, (x0, max(0, y0)), (min(TILE_PX - 1, x1), min(TILE_PX - 1, y1)),
                          (int(colour[2]), int(colour[1]), int(colour[0])), -1)
    return _noise(img, 9)


def tex_concrete(base=(118, 118, 112)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    for y in range(0, TILE_PX, 170):
        cv2.line(img, (0, y), (TILE_PX, y), (base[2] - 26, base[1] - 26, base[0] - 26), 5)
    for x in (0, 256):
        cv2.line(img, (x, 0), (x, TILE_PX), (base[2] - 18, base[1] - 18, base[0] - 18), 3)
    for _ in range(9):
        cx, cy = RNG.integers(0, TILE_PX, 2)
        cv2.circle(img, (int(cx), int(cy)), int(RNG.integers(18, 70)),
                   (base[2] - 10, base[1] - 10, base[0] - 8), -1)
    return _noise(img, 10)


def tex_wood(base=(122, 82, 44)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    plank = 96
    for i, x in enumerate(range(0, TILE_PX, plank)):
        j = RNG.integers(-14, 14)
        img[:, x:x + plank] = (np.clip(base[2] + j, 0, 255), np.clip(base[1] + j, 0, 255),
                               np.clip(base[0] + j, 0, 255))
        cv2.line(img, (x, 0), (x, TILE_PX), (30, 20, 10), 4)
        for _ in range(5):
            gy = int(RNG.integers(0, TILE_PX))
            cv2.line(img, (x + 6, gy), (x + plank - 6, gy + int(RNG.integers(-4, 4))),
                     (60, 42, 22), 1)
    return _noise(img, 7)


def tex_glass(base=(38, 46, 54)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    for y in range(TILE_PX):
        t = y / TILE_PX
        img[y, :] = (int(base[2] * (0.7 + 0.5 * t)), int(base[1] * (0.7 + 0.5 * t)),
                     int(base[0] * (0.75 + 0.5 * t)))
    cv2.line(img, (0, 0), (TILE_PX, TILE_PX), (120, 140, 150), 10)
    for x in (170, 342):
        cv2.rectangle(img, (x - 7, 0), (x + 7, TILE_PX), (26, 26, 28), -1)
    return img


def tex_sign(base=(236, 232, 222)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    cv2.rectangle(img, (0, 0), (TILE_PX - 1, TILE_PX - 1), (40, 40, 44), 12)
    # Bar marks, not words: the sign is part of the level, not a lyric.
    for i in range(4):
        x = 40 + i * 118
        cv2.rectangle(img, (x, 190), (x + 86, 250), (70, 70, 76), -1)
    cv2.rectangle(img, (40, 300), (300, 330), (110, 110, 118), -1)
    return img


def tex_billboard(base=(30, 34, 40)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    # Poster art on a flat panel: no border, so the texture tiles without a seam cross.
    cv2.rectangle(img, (0, 0), (TILE_PX - 1, TILE_PX - 1), (28, 90, 150), -1)
    cv2.circle(img, (340, 190), 130, (240, 170, 60), -1)
    cv2.rectangle(img, (40, 330), (330, 380), (235, 235, 230), -1)
    cv2.rectangle(img, (40, 402), (240, 436), (235, 235, 230), -1)
    cv2.rectangle(img, (40, 470), (300, 486), (200, 205, 210), -1)
    return img


def tex_road(base=(64, 66, 70)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    for _ in range(40):
        cx, cy = RNG.integers(0, TILE_PX, 2)
        cv2.circle(img, (int(cx), int(cy)), int(RNG.integers(6, 40)), (58, 60, 64), -1)
    cv2.line(img, (0, 256), (TILE_PX, 256), (76, 78, 82), 6)
    return _noise(img, 12)


def tex_pavement(base=(126, 124, 116)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    for y in range(0, TILE_PX, 128):
        cv2.line(img, (0, y), (TILE_PX, y), (96, 94, 88), 4)
    for x in range(0, TILE_PX, 128):
        cv2.line(img, (x, 0), (x, TILE_PX), (96, 94, 88), 4)
    return _noise(img, 8)


def tex_farwall(base=(96, 104, 118)):
    img = np.zeros((TILE_PX, TILE_PX, 3), np.uint8)
    img[:, :] = (base[2], base[1], base[0])
    for y in range(40, TILE_PX, 120):
        for x in range(30, TILE_PX, 100):
            cv2.rectangle(img, (x, y), (x + 60, y + 70), (128, 136, 152), -1)
    return _noise(img, 5)


TEXTURES = {
    "brick": lambda: tex_brick(),
    "brick2": lambda: tex_brick(base=(150, 118, 96), mortar=(168, 160, 150)),
    "concrete": tex_concrete,
    "wood": tex_wood,
    "shopglass": tex_glass,
    "shopsign": tex_sign,
    "billboard": tex_billboard,
    "road": tex_road,
    "pavement": tex_pavement,
    "farwall": tex_farwall,
}

_cache = {}


def texture(name):
    """Textures are built in OpenCV order (BGR); the frame is RGB."""
    if name not in _cache:
        maker = TEXTURES.get(name, tex_concrete)
        _cache[name] = cv2.cvtColor(maker(), cv2.COLOR_BGR2RGB)
    return _cache[name]


# --------------------------------------------------------------------------- drawing

def draw_surface(frame, surface):
    pts = np.array(surface["points"], np.float32)
    mask = np.zeros((H, W), np.uint8)
    cv2.fillPoly(mask, [pts.astype(np.int32)], 255)

    tile = texture(surface["material"])
    uvs = np.array(surface["uv"], np.float32)
    # Source points in tile pixels, in the same corner order.
    src = np.stack([uvs[:, 0] * TILE_PX, uvs[:, 1] * TILE_PX], axis=1).astype(np.float32)
    matrix = cv2.getPerspectiveTransform(src, pts)

    xs, ys = np.meshgrid(np.arange(W, dtype=np.float32), np.arange(H, dtype=np.float32))
    ones = np.ones_like(xs)
    grid = np.stack([xs, ys, ones], axis=-1).reshape(-1, 3).T
    try:
        inv = np.linalg.inv(matrix)
    except np.linalg.LinAlgError:
        return

    uv = inv @ grid
    uv /= np.where(np.abs(uv[2]) < 1e-6, 1e-6, uv[2])
    mapx = np.mod(uv[0], TILE_PX).astype(np.float32).reshape(H, W)
    mapy = np.mod(uv[1], TILE_PX).astype(np.float32).reshape(H, W)
    sampled = cv2.remap(tile, mapx, mapy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)

    shade = float(surface.get("shade", 1.0))
    fog = float(surface.get("fog", 0.0))
    painted = sampled.astype(np.float32) * shade
    painted = painted * (1.0 - fog) + np.array([120, 128, 140], np.float32) * fog
    painted = np.clip(painted, 0, 255).astype(np.uint8)

    sel = mask > 0
    frame[sel] = painted[sel]


def word_tile(text, colour, box_w, box_h, outline_px):
    """A bold glyph tile with a dark outline, sized to the word box in metres."""
    cap = 260
    size = int(cap / 0.72)
    outline_px = int(round(outline_px))
    font = ImageFont.truetype(FONT_PATH, size)
    pad = max(24, outline_px * 3)
    bbox = font.getbbox(text, stroke_width=outline_px)
    tw = max(8, bbox[2] - bbox[0] + pad * 2)
    th = max(8, bbox[3] - bbox[1] + pad * 2)
    img = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.text((pad - bbox[0], pad - bbox[1]), text, font=font, fill=colour + (255,),
              stroke_width=outline_px, stroke_fill=(12, 10, 9, 255))

    target_h = 220
    aspect = (box_w / box_h) if box_h > 0 else 1.0
    target_w = max(8, int(target_h * aspect))
    img = img.resize((target_w, target_h), Image.LANCZOS)
    return img


def warp_onto(frame, img, quad, alpha=1.0):
    tile = np.array(img)
    th, tw = tile.shape[:2]
    # Quad corners are bottom-left, bottom-right, top-right, top-left; image rows go down.
    src = np.array([[0, th], [tw, th], [tw, 0], [0, 0]], np.float32)
    dst = np.array(quad, np.float32)
    matrix = cv2.getPerspectiveTransform(src, dst)
    warped = cv2.warpPerspective(tile, matrix, (W, H), flags=cv2.INTER_LINEAR,
                                 borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = (warped[:, :, 3:4].astype(np.float32) / 255.0) * alpha
    rgb = warped[:, :, :3].astype(np.float32)
    frame[:, :] = frame * (1.0 - a) + rgb * a


def hex_rgb(value):
    value = value.lstrip("#")
    return (int(value[0:2], 16), int(value[2:4], 16), int(value[4:6], 16))


def draw_word(frame, word, outline_frac):
    quad = np.array(word["quad"], np.float32)
    if (quad[:, 0].max() < 0 or quad[:, 0].min() > W or quad[:, 1].max() < 0
            or quad[:, 1].min() > H):
        return

    # Metres from the projected quad: width along the top edge, height along the side.
    top = np.linalg.norm(quad[2] - quad[3])
    side = np.linalg.norm(quad[3] - quad[0])
    if side < 1:
        return

    box_w = max(0.02, top / max(1e-3, side))
    colour = hex_rgb(word["colour"])

    alpha = float(word.get("alpha", 1.0))
    if word.get("shadow") and word.get("shadowQuad"):
        shadow = word_tile(word["text"], (8, 6, 6), box_w, 1.0, 0)
        warp_onto(frame, shadow, word["shadowQuad"], 0.85 * alpha)

    main = word_tile(word["text"], colour, box_w, 1.0, 22 * outline_frac / 0.18)
    warp_onto(frame, main, word["quad"], alpha)


def sky(frame):
    for y in range(H):
        t = y / H
        top = np.array([34, 40, 52], np.float32)
        bottom = np.array([126, 132, 140], np.float32)
        frame[y, :] = top * (1 - t * 0.9) + bottom * (t * 0.9)


def caption_box(img, caption):
    """A box in the corner that says where the picture comes from. Always visible."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(layer)
    font = ImageFont.truetype(FONT_PATH, 21)
    lines = textwrap.wrap(caption, 56) or [caption]
    pad = 14
    box_w = int(max(draw.textlength(line, font=font) for line in lines)) + pad * 2
    box_h = len(lines) * 28 + pad * 2
    right = W - 44
    left = right - box_w
    top = 34
    draw.rounded_rectangle((left, top, right, top + box_h), radius=10,
                           fill=(16, 18, 24, 236), outline=(214, 168, 74, 255), width=2)
    y = top + pad
    for line in lines:
        draw.text((left + pad, y), line, font=font, fill=(255, 238, 196, 255))
        y += 28
    base = img.convert("RGBA")
    base.alpha_composite(layer)
    return base.convert("RGB")


def annotate(frame, scene):
    img = Image.fromarray(frame)
    title_font = ImageFont.truetype(FONT_PATH, 30)
    body_font = ImageFont.truetype(FONT_PATH, 19)
    small = ImageFont.truetype(FONT_PATH, 16)
    notes = scene.get("notes", [])

    # The proof pictures can have a bright wall behind the words, so the small print gets a
    # dark backdrop. The 1.2.0 pictures have no caption and are drawn exactly as before.
    if scene.get("caption"):
        probe = ImageDraw.Draw(img)
        ends = [probe.textlength(scene["title"], font=title_font),
                probe.textlength(scene["subtitle"], font=body_font)]
        ends += [probe.textlength(n, font=small) for n in notes]
        ends.append(probe.textlength(scene["footer"], font=small))
        width = int(max(ends)) + 36
        overlay = Image.new("RGBA", img.size, (0, 0, 0, 0))
        shade = ImageDraw.Draw(overlay)
        shade.rounded_rectangle((24, 20, 44 + width, 116 + len(notes) * 26 + 10), radius=10,
                                fill=(12, 14, 18, 225))
        shade.rounded_rectangle((24, H - 58, 44 + width, H - 18), radius=8,
                                fill=(12, 14, 18, 200))
        img = Image.alpha_composite(img.convert("RGBA"), overlay).convert("RGB")

    draw = ImageDraw.Draw(img)
    draw.text((44, 34), scene["title"], font=title_font, fill=(238, 238, 238))
    draw.text((44, 78), scene["subtitle"], font=body_font, fill=(176, 180, 188))
    y = 116
    for note in notes:
        draw.text((44, y), note, font=small, fill=(156, 162, 172))
        y += 26
    draw.text((44, H - 40), scene["footer"], font=small, fill=(140, 146, 156))
    caption = scene.get("caption")
    if caption:
        img = caption_box(img, caption)
    return np.array(img)


def render(path):
    with open(path, "r", encoding="utf-8") as handle:
        scene = json.load(handle)

    frame = np.zeros((H, W, 3), np.uint8)
    sky(frame)
    for surface in scene["surfaces"]:
        draw_surface(frame, surface)
    for word in scene["words"]:
        draw_word(frame, word, float(word.get("outline", 0.18)))
    frame = annotate(frame, scene)

    name = scene["name"]
    out = os.path.join(OUT, name + ".png")
    Image.fromarray(frame).save(out, optimize=True)
    print("wrote", out, len(scene["words"]), "words,", len(scene["surfaces"]), "surfaces")


OLD_SHOTS = ["after-turn", "low-pass", "midair-gate-8m", "spread", "two-walls"]


def main():
    # The neon and LED pictures are drawn by render-neon.py, which knows the tubes and dots.
    files = sorted(p for p in glob.glob(os.path.join(OUT, "layout-*.json"))
                   if not os.path.basename(p).startswith("layout-neon-") and
                   not os.path.basename(p).startswith("layout-highlight-"))
    # The 1.2.0 pictures first, in their old order: the texture noise is drawn in file
    # order, so this keeps those five PNG files byte for byte the same as before.
    files.sort(key=lambda p: (OLD_SHOTS.index(os.path.basename(p)[7:-5])
                              if os.path.basename(p)[7:-5] in OLD_SHOTS else len(OLD_SHOTS),
                              os.path.basename(p)))
    for path in files:
        render(path)


if __name__ == "__main__":
    main()
