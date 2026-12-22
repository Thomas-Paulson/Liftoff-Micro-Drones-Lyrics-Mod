#!/usr/bin/env python3
"""Draw the 1.161.16 Hold finished lines a little longer preview from testout/line-hold-preview.txt.

Times come from RoundOneOneSixOneSixteenCheck using the real Core LineHold and
LineLife rules. Only the drawing is Python (standard library).
"""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "line-hold-preview.txt")
OUT = os.path.join(ROOT, "testout", "previews", "line_hold_preview.png")

spec = importlib.util.spec_from_file_location("render_song_layout",
    os.path.join(ROOT, "tools", "render-song-layout.py"))
rsl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rsl)
Canvas = rsl.Canvas
BG, GRID, GREEN, GREEN_DIM, AMBER, AMBER_EDGE, AMBER_DARK, CYAN, TEXT, MUTED = (
    rsl.BG, rsl.GRID, rsl.GREEN, rsl.GREEN_DIM, rsl.AMBER, rsl.AMBER_EDGE,
    rsl.AMBER_DARK, rsl.CYAN, rsl.TEXT, rsl.MUTED)


def load():
    meta = {}
    with open(SRC, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.strip()
            if not line.startswith("#") or "|" not in line:
                continue
            key, value = line[1:].strip().split("|", 1)
            meta[key.strip()] = value.strip()
    return meta


def timeline(canvas, x0, y0, width, meta, on):
    due = float(meta["last_word_due"])
    off_start = float(meta["off_fade_start"])
    off_hide = float(meta["off_hide_at"])
    on_start = float(meta["on_fade_start"])
    on_hide = float(meta["on_hide_at"])
    fade = float(meta["fade_seconds"])
    scale = width / (on_hide + 1.0)
    canvas.text(x0, y0, "AFTER: HOLD ON" if on else "BEFORE: HOLD OFF", CYAN if on else AMBER, 3)
    # Full line bar, then fade bar. Hold segment is highlighted in green.
    bar_y = y0 + 44
    bar_h = 38
    start = on_start if on else off_start
    hide = on_hide if on else off_hide
    canvas.fill_rect(x0, bar_y, x0 + max(1, int(due * scale)), bar_y + bar_h, GREEN_DIM)
    canvas.fill_rect(x0 + max(1, int(due * scale)), bar_y,
                     x0 + max(1, int(start * scale)), bar_y + bar_h, GREEN)
    canvas.fill_rect(x0 + max(1, int(start * scale)), bar_y,
                     x0 + max(1, int(hide * scale)), bar_y + bar_h, AMBER)
    # Last-word marker.
    mx = x0 + int(due * scale)
    canvas.line(mx, bar_y - 12, mx, bar_y + bar_h + 12, TEXT, 2)
    canvas.text(mx + 6, bar_y - 26, "LAST WORD DUE " + meta["last_word_due"] + " S", TEXT, 2)
    canvas.text(x0 + int(start * scale) + 6, bar_y + bar_h + 14,
                "FADE STARTS " + ("%.2f" % start) + " S", AMBER, 2)
    canvas.text(x0 + int(hide * scale) - 120, bar_y + bar_h + 40,
                "GONE " + ("%.2f" % hide) + " S", MUTED, 2)
    return scale


def main():
    meta = load()
    canvas = Canvas(1280, 760, BG)
    canvas.text(40, 24, "HOLD FINISHED LINES A LITTLE LONGER - FIXED 1.5 S AFTER LAST WORD", TEXT, 3)
    canvas.text(40, 60, "OFF IS EXACT 1.161.15 TIMING. ON ADDS 1.5 S TO THE FADE START, NEVER PAST THE NEXT LINE.",
                MUTED, 2)

    # Mock wall panel showing the held line after its last word.
    wall_x, wall_y, wall_w, wall_h = 40, 120, 1200, 190
    canvas.fill_rect(wall_x, wall_y, wall_x + wall_w, wall_y + wall_h, (26, 32, 40))
    for i in range(1, 8):
        canvas.line(wall_x, wall_y + wall_h * i / 8.0, wall_x + wall_w, wall_y + wall_h * i / 8.0, GRID, 1)
    for i in range(1, 13):
        canvas.line(wall_x + wall_w * i / 13.0, wall_y, wall_x + wall_w * i / 13.0, wall_y + wall_h, GRID, 1)
    canvas.text(wall_x + 18, wall_y + 16, "WALL VIEW: LINE HELD AFTER ITS LAST WORD (FULLY READABLE)", GREEN_DIM, 2)
    canvas.text(wall_x + 140, wall_y + 88, meta.get("line", "LINE 2 WORDS HERE"), (220, 245, 250), 6)
    canvas.text(wall_x + 18, wall_y + 158,
                "FULL ALPHA THROUGH " + ("%.2f" % float(meta["on_fade_start"])) + " S  -  FADE " +
                meta.get("fade_seconds", "1.2") + " S  -  GONE " + ("%.2f" % float(meta["on_hide_at"])) + " S",
                GREEN, 2)

    timeline(canvas, 40, 360, 560, meta, False)
    timeline(canvas, 40, 510, 560, meta, True)

    # Explain the measured numbers on the right.
    px = 650
    canvas.text(px, 360, "MEASURED FROM CORE", TEXT, 3)
    canvas.text(px, 400, "LAST WORD DUE: " + meta["last_word_due"] + " S", TEXT, 2)
    canvas.text(px, 432, "OFF FADE START: " + meta["off_fade_start"] + " S", AMBER, 2)
    canvas.text(px, 464, "ON FADE START: " + meta["on_fade_start"] + " S", GREEN, 2)
    canvas.text(px, 496, "EXTRA HOLD: " + meta["extra_seconds"] + " S", CYAN, 2)
    canvas.text(px, 528, "FADE: " + meta["fade_seconds"] + " S", MUTED, 2)
    canvas.text(px, 576, "NEXT LINE WINS: OLD LINE KEEPS BASELINE TIMING", MUTED, 2)
    canvas.text(px, 608, "WORDS STILL APPEAR AT THE SAME TIMES", MUTED, 2)
    canvas.text(px, 640, "PAUSE FREEZES HOLD. SONG / MAP CHANGE CLEARS.", MUTED, 2)

    canvas.text(40, 720, "PREVIEW: LINE HELD AFTER LAST WORD. OFF = EXACT 1.161.15 PARITY. FIXED 1.5 S, NO CLOCK DRIFT.",
                GREEN_DIM, 2)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    canvas.write_png(OUT)
    print("wrote " + OUT)


if __name__ == "__main__":
    main()
