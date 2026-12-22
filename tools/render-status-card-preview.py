#!/usr/bin/env python3
"""Draw the 1.161.14 status card preview from testout/status-card-preview.txt.

The card text comes from the real Core StatusCard helper through the offline test.
Only the drawing is Python (standard library). The bitmap font is uppercase.
"""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "status-card-preview.txt")
OUT = os.path.join(ROOT, "testout", "previews", "status_card_preview.png")

spec = importlib.util.spec_from_file_location("render_song_layout",
    os.path.join(ROOT, "tools", "render-song-layout.py"))
rsl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rsl)

# The shared bitmap font has no tilde; add one for the backquote key label.
rsl.FONT["~"] = ["010", "101", "000", "000", "000"]

Canvas = rsl.Canvas
BG, GRID, GREEN, GREEN_DIM, AMBER, CYAN, TEXT, MUTED = (
    rsl.BG, rsl.GRID, rsl.GREEN, rsl.GREEN_DIM, rsl.AMBER, rsl.CYAN, rsl.TEXT, rsl.MUTED)
CARD_BG = (8, 10, 14)
TITLE = (237, 245, 255)
HINT = (184, 199, 219)
SWITCH_ON = (140, 242, 153)


def load():
    rows = {}
    with open(SRC, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split("|")
            if parts[0] in ("ALL", "MIXED", "NONE"):
                rows[parts[0]] = parts[1:]
    return rows


def card(canvas, x0, y0, width, lines, alpha=1.0):
    line_h = 24
    pad = 14
    height = pad * 2 + line_h * len(lines)
    canvas.fill_rect(x0, y0, x0 + width, y0 + height, CARD_BG)
    for x, y in ((x0, y0), (x0 + width - 2, y0), (x0, y0 + height - 2), (x0 + width - 2, y0 + height - 2)):
        pass
    canvas.line(x0, y0, x0 + width, y0, GREEN_DIM, 1)
    canvas.line(x0, y0 + height, x0 + width, y0 + height, GREEN_DIM, 1)
    canvas.line(x0, y0, x0, y0 + height, GREEN_DIM, 1)
    canvas.line(x0 + width, y0, x0 + width, y0 + height, GREEN_DIM, 1)
    y = y0 + pad
    for i, text in enumerate(lines):
        colour = TITLE if i == 0 else (HINT if i == 1 else SWITCH_ON)
        canvas.text(x0 + pad, y, text.upper(), colour, 2)
        y += line_h
    return height


def main():
    rows = load()
    if "ALL" not in rows or "MIXED" not in rows or "NONE" not in rows:
        raise SystemExit("testout/status-card-preview.txt is missing a section")
    canvas = Canvas(1240, 840, BG)
    canvas.text(40, 24, "STATUS CARD (~ BACKQUOTE): ON DEMAND, BOTTOM-RIGHT CORNER, 4 SECONDS", TEXT, 3)
    canvas.text(40, 60, "NOTHING IS DRAWN UNLESS PRESSED. THE SAME KEY HIDES IT AGAIN.", MUTED, 2)

    # Mock game view with the card in its real corner spot.
    sx0, sy0, sw, sh = 40, 105, 1160, 350
    canvas.fill_rect(sx0, sy0, sx0 + sw, sy0 + sh, (26, 30, 36))
    for i in range(1, 6):
        canvas.line(sx0, sy0 + sh * i / 6.0, sx0 + sw, sy0 + sh * i / 6.0, GRID, 1)
    for i in range(1, 9):
        canvas.line(sx0 + sw * i / 9.0, sy0, sx0 + sw * i / 9.0, sy0 + sh, GRID, 1)
    canvas.text(sx0 + 18, sy0 + 16, "MOCK GAME VIEW (NO HUD OR OSD TEXT ADDED)", MUTED, 2)
    card_w = 360
    # Mixed state: card is bottom-right with a 12 px edge gap.
    lines = rows["MIXED"]
    card_h = 28 + 24 * len(lines)
    card(canvas, sx0 + sw - card_w - 12, sy0 + sh - card_h - 12, card_w, lines)
    canvas.text(60, sy0 + sh + 16, "BOTTOM-RIGHT CORNER, MIXED SWITCHES: ONLY SPOT MEMORY AND NUDGE ARE LISTED.", CYAN, 2)

    # All on card.
    y = 530
    canvas.text(40, y, "ALL FIVE NEW SWITCHES ON", GREEN, 2)
    card(canvas, 40, y + 28, 360, rows["ALL"])
    canvas.text(460, y, "ALL FIVE OFF", AMBER, 2)
    card(canvas, 460, y + 28, 360, rows["NONE"])
    canvas.text(860, y, "EXACT WORDING", MUTED, 2)
    canvas.text(860, y + 36, "LIFTOFF LYRICS 1.161.14", TEXT, 2)
    canvas.text(860, y + 62, "SWITCHES THAT ARE ON:", HINT, 2)
    canvas.text(860, y + 88, "SPOT MEMORY", SWITCH_ON, 2)
    canvas.text(860, y + 114, "NEXT LINE PREVIEW", SWITCH_ON, 2)
    canvas.text(860, y + 140, "SONG LOOK MEMORY", SWITCH_ON, 2)
    canvas.text(860, y + 166, "NUDGE", SWITCH_ON, 2)
    canvas.text(860, y + 192, "KEEP MIDDLE CLEAR", SWITCH_ON, 2)
    canvas.text(460, y + 28 + 130, "NO NEW SWITCHES ARE ON.", HINT, 2)

    canvas.text(40, 790, "HIDDEN: NO DRAW CALLS, NO CARD LINES BUILT, 0 BYTES IN 200000 HIDDEN TICKS. F6 IS UNCHANGED.", MUTED, 2)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    canvas.write_png(OUT)
    print("wrote " + OUT)


if __name__ == "__main__":
    main()
