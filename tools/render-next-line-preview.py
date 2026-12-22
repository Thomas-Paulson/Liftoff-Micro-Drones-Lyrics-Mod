#!/usr/bin/env python3
"""Draw the before/after faint next-line preview from testout/next-line-preview.txt.

The numbers come from RoundOneOneSixOneEightCheck, which uses the real Core
placement and preview state. Only the drawing is Python (standard library only).
"""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "next-line-preview.txt")

spec = importlib.util.spec_from_file_location("render_song_layout",
    os.path.join(ROOT, "tools", "render-song-layout.py"))
rsl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rsl)

Canvas = rsl.Canvas
BG, GRID, GREEN, GREEN_DIM, AMBER, AMBER_EDGE, AMBER_DARK, CYAN, TEXT, MUTED = (
    rsl.BG, rsl.GRID, rsl.GREEN, rsl.GREEN_DIM, rsl.AMBER, rsl.AMBER_EDGE,
    rsl.AMBER_DARK, rsl.CYAN, rsl.TEXT, rsl.MUTED)


def triple(text):
    return tuple(float(v) for v in text.split(","))


def load():
    live = []
    ghost = None
    meta = {}
    with open(SRC, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.strip()
            if not line:
                continue
            if line.startswith("#"):
                body = line[1:].strip()
                if ":" in body:
                    key, value = body.split(":", 1)
                    meta[key.strip()] = value.strip()
                continue
            parts = [p.strip() for p in line.split("|")]
            if parts[0] == "LIVE" and len(parts) >= 8:
                live.append({
                    "index": int(parts[1]), "text": parts[2],
                    "point": triple(parts[3]), "right": triple(parts[4]),
                    "up": triple(parts[5]), "width": float(parts[6]),
                    "height": float(parts[7]),
                })
            elif parts[0] == "GHOST" and len(parts) >= 7:
                ghost = {
                    "text": parts[1], "point": triple(parts[2]),
                    "right": triple(parts[3]), "up": triple(parts[4]),
                    "width": float(parts[5]), "height": float(parts[6]),
                }
    return meta, live, ghost


def draw_scene(path, on, meta, live, ghost):
    canvas = Canvas(1240, 930, BG)
    heading = "AFTER: FEATURE ON (FAINT PREVIEW)" if on else "BEFORE: FEATURE OFF (NO PREVIEW)"
    canvas.text(40, 24, "NEXT-LINE PREVIEW - " + heading, TEXT, 3)
    canvas.text(40, 62,
                "SAME SONG AND CAMERA. AMBER = LIVE LINE WORDS. "
                "FAINT BLUE = NEXT-LINE PREVIEW AT ITS SAFE PLANNED SPOT (ALPHA 0.16, NO GLOW, NO SHADOW).",
                MUTED, 2)

    x0, z0, scale = 70, 108, 43.0
    x1 = x0 + 10.0 * scale
    z1 = z0 + 13.0 * scale
    canvas.polygon([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], (26, 32, 40), GRID)
    for gx in range(-4, 5):
        px = x0 + (gx + 5.0) * scale
        canvas.line(px, z0, px, z1, (35, 42, 52), 1)
    for gz in range(-3, 9):
        py = z0 + (gz + 4.0) * scale
        canvas.line(x0, py, x1, py, (35, 42, 52), 1)

    canvas.line(x0, z0, x1, z0, GREEN, 6)
    canvas.line(x0, z0, x0, z1, GREEN, 6)
    canvas.line(x1, z0, x1, z1, GREEN, 6)
    door_a = x0 + (-1.0 + 5.0) * scale
    door_b = x0 + (1.0 + 5.0) * scale
    canvas.line(x0, z1, door_a, z1, GREEN, 6)
    canvas.line(door_b, z1, x1, z1, GREEN, 6)
    canvas.dashed_line(door_a, z1, door_b, z1, GREEN_DIM, 3, 7, 5)
    canvas.text(door_a + 6, z1 + 8, "DOORWAY", GREEN_DIM, 1)
    canvas.text(x0 + 8, z0 + 8, "BACK WALL", GREEN_DIM, 1)
    px0 = x0 + (1.4 + 5.0) * scale
    px1 = x0 + (2.1 + 5.0) * scale
    pz0 = z0 + (5.0 + 4.0) * scale
    pz1 = z0 + (5.7 + 4.0) * scale
    canvas.polygon([(px0, pz0), (px1, pz0), (px1, pz1), (px0, pz1)],
                   rsl.GREEN_FILL, GREEN)
    canvas.text(px1 + 8, pz0 + 6, "PILLAR", GREEN, 1)

    cam_x = x0 + (0.0 + 5.0) * scale
    cam_z = z0 + (-1.5 + 4.0) * scale
    canvas.circle(cam_x, cam_z, 6, CYAN)
    canvas.text(cam_x + 10, cam_z + 8, "CAMERA (0, 1.7, -1.5)", CYAN, 1)

    for word in live:
        wx = x0 + (word["point"][0] + 5.0) * scale
        wz = z0 + (word["point"][2] + 4.0) * scale
        hw = max(22.0, word["width"] * scale * 0.5)
        hh = 10.0
        canvas.polygon([(wx - hw, wz - hh), (wx + hw, wz - hh),
                        (wx + hw, wz + hh), (wx - hw, wz + hh)],
                       AMBER, AMBER_EDGE)
        canvas.text(wx - 10, wz - 5, word["text"], (20, 14, 8), 2)
        canvas.line(cam_x, cam_z, wx, wz, AMBER_DARK, 1)

    if on and ghost:
        gx = x0 + (ghost["point"][0] + 5.0) * scale
        gz = z0 + (ghost["point"][2] + 4.0) * scale
        hw = max(28.0, ghost["width"] * scale * 0.55)
        hh = 12.0
        faint_fill = (34, 46, 58)
        faint_edge = (96, 128, 158)
        faint_text = (126, 162, 194)
        canvas.polygon([(gx - hw, gz - hh), (gx + hw, gz - hh),
                        (gx + hw, gz + hh), (gx - hw, gz + hh)],
                       faint_fill, faint_edge)
        canvas.text(gx - 52, gz - 5, ghost["text"], faint_text, 2)
        canvas.line(cam_x, cam_z, gx, gz, (70, 96, 120), 1)

    # Side panel with the plain facts.
    pxx = 600
    canvas.text(pxx, 140, "BEFORE/AFTER CHECK", TEXT, 3)
    canvas.text(pxx, 190, "Song: " + meta.get("title", "Preview Song"), TEXT, 2)
    canvas.text(pxx, 222, "Live line: " + meta.get("live", ""), AMBER, 2)
    canvas.text(pxx, 254, "Next line: " + meta.get("next", ""), MUTED, 2)
    canvas.text(pxx, 310, "FEATURE OFF" if not on else "FEATURE ON", CYAN, 3)
    if on and ghost:
        canvas.text(pxx, 350, "Preview shows: " + ghost["text"], TEXT, 2)
        canvas.text(pxx, 382, "Preview spot: (" + ", ".join("%.2f" % v for v in ghost["point"]) + ")", TEXT, 2)
        canvas.text(pxx, 414, "Preview size: %.2f x %.2f m" % (ghost["width"], ghost["height"]), MUTED, 2)
        canvas.text(pxx, 446, "Alpha 0.16; plain text only; no glow, effects or shadow.", MUTED, 2)
        canvas.text(pxx, 478, "Hidden at line start and whenever the spot is not safe.", MUTED, 2)
        canvas.text(pxx, 510, "Hidden if its box touches a live word.", MUTED, 2)
    else:
        canvas.text(pxx, 350, "No preview is drawn and no extra work runs.", TEXT, 2)
        canvas.text(pxx, 382, "The live line looks exactly like 1.161.7.", MUTED, 2)

    canvas.text(pxx, 570, "LIVE WORDS (REAL PLACEMENT)", AMBER, 2)
    y = 606
    for word in live:
        canvas.text(pxx, y, "%s  at (%.2f, %.2f, %.2f)  %.2f x %.2f m" % (
            word["text"], word["point"][0], word["point"][1], word["point"][2],
            word["width"], word["height"]), MUTED, 2)
        y += 30

    canvas.text(pxx, 736, "TOP-DOWN ROOM MAP (x right, z down)", GREEN_DIM, 2)
    canvas.text(pxx, 768, "FakeRoom: x[-5, 5] z[-4, 9], doorway x[-1, 1], pillar x[1.4, 2.1] z[5, 5.7]", MUTED, 1)
    canvas.text(pxx, 800, "Preview lead time: 1.5 s before the next line starts. First 3 words only.", MUTED, 2)
    canvas.text(pxx, 850, "Rendered from the real Core placement and preview state checks.", MUTED, 1)

    canvas.write_png(path)
    print("wrote %s %d x %d" % (path, canvas.w, canvas.h))


def main():
    meta, live, ghost = load()
    out_dir = os.path.join(ROOT, "testout", "previews")
    os.makedirs(out_dir, exist_ok=True)
    draw_scene(os.path.join(out_dir, "next_line_ghost_off.png"), False, meta, live, ghost)
    draw_scene(os.path.join(out_dir, "next_line_ghost_on.png"), True, meta, live, ghost)


if __name__ == "__main__":
    main()
