#!/usr/bin/env python3
"""Draw docs/preview/text-effects.png: the optional letter colour effects, and the glow.

This is a drawing, not a game screenshot. The numbers come from
src/LiftoffLyrics.Core/TextFx.cs and TextGlowPlan: top gain 1.30, bottom gain 0.62,
a hue step of 0.06 per letter, one cycle in 12.5 s, and the glow alpha from the
reference's strength 3. The glow itself is drawn as a blur around the glyph shape;
the game draws it in the TextMeshPro shader.

    /tmp/llvenv/bin/python tools/render-text-effects.py
"""

import colorsys
import os
import re

from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 1600, 1000
OUT = "docs/preview/text-effects.png"
SOURCE = os.path.join("src", "LiftoffLyrics.Core", "TextFx.cs")
with open(SOURCE, "r", encoding="utf-8") as handle:
    TEXT_FX = handle.read()

def constant(name):
    match = re.search(r"const (?:double|int) " + name + r"\s*=\s*([0-9.]+)", TEXT_FX)
    if not match:
        raise SystemExit("missing " + name + " in " + SOURCE)
    return float(match.group(1))

TOP_GAIN = constant("TopGain")
BOTTOM_GAIN = constant("BottomGain")
HUE_STEP = constant("LetterHueStep")
CYCLE_SECONDS = constant("CycleSeconds")

FONT_CANDIDATES = [
    "tools/fonts/ArchivoBlack-Regular.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    "C:/Windows/Fonts/ariblk.ttf",
]


def font(size):
    for path in FONT_CANDIDATES:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def rgb(hex_text):
    text = hex_text.lstrip("#")
    return tuple(int(text[i:i + 2], 16) for i in (0, 2, 4))


def shift(rgb_colour, turns):
    r, g, b = (c / 255.0 for c in rgb_colour)
    h, s, v = colorsys.rgb_to_hsv(r, g, b)
    r, g, b = colorsys.hsv_to_rgb((h + turns) % 1.0, s, v)
    return (int(round(r * 255)), int(round(g * 255)), int(round(b * 255)))


def background():
    img = Image.new("RGB", (W, H), (17, 19, 25))
    draw = ImageDraw.Draw(img)
    for y in range(H):
        t = y / float(H)
        colour = (int(17 + 12 * t), int(19 + 14 * t), int(25 + 16 * t))
        draw.line([(0, y), (W, y)], fill=colour)
    # A plaster wall, so the glow has something to fall on.
    for y in range(0, H, 132):
        draw.line([(0, y), (W, y)], fill=(28, 30, 38), width=2)
    return img


def phrase_mask(phrase, face, spacing):
    widths = [face.getlength(ch) for ch in phrase]
    width = int(sum(widths) + spacing * (len(phrase) - 1)) + 40
    mask = Image.new("L", (width, 300), 0)
    draw = ImageDraw.Draw(mask)
    x = 20
    for ch, advance in zip(phrase, widths):
        draw.text((x, 0), ch, font=face, fill=255)
        x += advance + spacing
    return mask


def place_characters(frame, phrase, face, x, y, base, effect, seconds=0.0):
    """Draw each letter separately so the gradient and hue step stay inside one letter."""
    spacing = 16
    mask_all = phrase_mask(phrase, face, spacing)
    # The wide soft glow first: a blurred copy of the whole shape, in the line colour.
    glow = Image.new("RGB", (W, H), (0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gx = x
    for ch in phrase:
        gd.text((gx, y), ch, font=face, fill=tuple(int(c * 0.62) for c in base))
        gx += face.getlength(ch) + spacing
    glow = glow.filter(ImageFilter.GaussianBlur(15))
    from PIL import ImageChops
    frame.paste(ImageChops.add(frame, glow), (0, 0))

    # Then each glyph, coloured by the effect that is on.
    gx = x
    for index, ch in enumerate(phrase):
        advance = face.getlength(ch)
        glyph = Image.new("L", (int(advance) + 30, 300), 0)
        ImageDraw.Draw(glyph).text((5, 0), ch, font=face, fill=255)

        colour = base
        if effect == "offset":
            colour = shift(base, index * HUE_STEP)
        elif effect == "cycle":
            colour = shift(base, seconds / CYCLE_SECONDS)

        layer = Image.new("RGB", glyph.size, colour)
        if effect == "gradient":
            pixels = layer.load()
            for yy in range(glyph.size[1]):
                gain = BOTTOM_GAIN + (TOP_GAIN - BOTTOM_GAIN) * (1.0 - yy / 299.0)
                for xx in range(glyph.size[0]):
                    if glyph.getpixel((xx, yy)) == 0:
                        continue
                    r, g, b = pixels[xx, yy]
                    pixels[xx, yy] = (min(255, int(r * gain)), min(255, int(g * gain)),
                                      min(255, int(b * gain)))

        # A tight hot edge, as the shader's inner glow would give.
        tight = glyph.filter(ImageFilter.MaxFilter(5))
        frame.paste(layer, (int(gx) - 5, y), tight)
        gx += advance + spacing


def label(draw, title, subtitle, note):
    draw.text((64, 48), title, font=font(38), fill=(238, 240, 246))
    draw.text((64, 100), subtitle, font=font(20), fill=(168, 176, 190))
    draw.text((64, H - 42), note, font=font(17), fill=(136, 144, 158))


def main():
    base = rgb("ff8a3d")
    face = font(92)
    small = font(22)
    rows = [
        ("Off (the default)", "flat", 0.0),
        ("Top-down gradient", "gradient", 0.0),
        ("Per-letter colour offset", "offset", 0.0),
        ("Slow colour cycle at 3.1 s", "cycle", 3.1),
    ]

    frame = background()
    draw = ImageDraw.Draw(frame)
    for r, (name, effect, seconds) in enumerate(rows):
        y = 205 + r * 185
        draw.text((64, y + 34), name, font=small, fill=(188, 196, 210))
        place_characters(frame, "OPEN COUNTERS", face, 400, y - 8, base, effect, seconds)

    label(draw, "Painted letters: glow and three colour effects",
          "Letter glow is on by default and follows each letter shape, so an O keeps its open counter.",
          "Drawn from TextFx and TextGlowPlan values, not a game screenshot. The glow is a blur here; the game draws it in TextMeshPro.")
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    frame.save(OUT, optimize=True)
    print("wrote", OUT, frame.size)


if __name__ == "__main__":
    main()
