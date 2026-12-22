#!/usr/bin/env python3
"""Draw the before/after manual line nudge preview from testout/nudge-preview.txt.

The numbers come from RoundOneOneSixOneTenCheck, which uses the real Core nudge
rules and normal placement checks. Only the drawing is Python (standard library).
"""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "nudge-preview.txt")
OUT = os.path.join(ROOT, "testout", "previews")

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
    meta = {}
    base = None
    nudge = None
    checks = {}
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
            if parts[0] in ("BASE", "NUDGE") and len(parts) >= 9:
                item = {
                    "text": parts[1], "kind": parts[2],
                    "point": triple(parts[3]), "right": triple(parts[4]),
                    "up": triple(parts[5]), "width": float(parts[6]),
                    "height": float(parts[7]), "label": parts[8] if len(parts) > 8 else "",
                    "note": parts[9] if len(parts) > 9 else parts[8],
                }
                if parts[0] == "BASE":
                    base = item
                else:
                    nudge = item
            elif parts[0] == "CHECK" and len(parts) >= 3:
                checks[parts[1]] = parts[2] == "1"
    return meta, base, nudge, checks


def corners(item):
    point, right, up = item["point"], item["right"], item["up"]
    hw, hh = item["width"] * 0.5, item["height"] * 0.5
    return [
        tuple(point[i] - right[i] * hw - up[i] * hh for i in range(3)),
        tuple(point[i] + right[i] * hw - up[i] * hh for i in range(3)),
        tuple(point[i] + right[i] * hw + up[i] * hh for i in range(3)),
        tuple(point[i] - right[i] * hw + up[i] * hh for i in range(3)),
    ]


def draw_scene(path, on, meta, base, nudge, checks):
    canvas = Canvas(1240, 820, BG)
    heading = "AFTER: NUDGE ON (SAVED SPOT)" if on else "BEFORE: NUDGE OFF (FRESH PLACEMENT)"
    canvas.text(40, 24, "MANUAL LINE NUDGE - " + heading, TEXT, 3)
    canvas.text(40, 62,
                "WALL FACE VIEW. AMBER = ORIGINAL SPOT. CYAN = NUDGED SPOT "
                "(SLIDE RIGHT " + meta.get("slide_m", "?") + " m, TURN LEFT " +
                meta.get("turn_deg", "?") + " DEG).",
                MUTED, 2)

    half_w = float(meta.get("wall_half_width", "2.0"))
    half_h = float(meta.get("wall_half_height", "1.5"))
    wall_cy = 2.0
    scale = 170.0
    cx = 340.0
    cy = 430.0

    def px(x):
        return cx + x * scale

    def py(y):
        return cy - (y - wall_cy) * scale

    wx0, wx1 = px(-half_w), px(half_w)
    wy0, wy1 = py(wall_cy - half_h), py(wall_cy + half_h)
    canvas.polygon([(wx0, wy0), (wx1, wy0), (wx1, wy1), (wx0, wy1)],
                   (26, 32, 40), GREEN)
    for gx in range(-4, 5):
        canvas.line(px(gx * 0.5), wy0, px(gx * 0.5), wy1, (35, 42, 52), 1)
    for gy in range(-4, 5):
        canvas.line(wx0, py(wall_cy + gy * 0.5), wx1, py(wall_cy + gy * 0.5),
                    (35, 42, 52), 1)
    canvas.text(wx0 + 8, wy0 + 8, "WALL FACE (SURFACE)", GREEN_DIM, 2)

    # Original spot as a dashed amber outline.
    base_pts = [(px(c[0]), py(c[1])) for c in corners(base)]
    canvas.polygon(base_pts, (38, 30, 18), AMBER_DARK)
    for i in range(4):
        a = base_pts[i]
        b = base_pts[(i + 1) % 4]
        canvas.dashed_line(a[0], a[1], b[0], b[1], AMBER, 3, 8, 5)
    canvas.text(base_pts[3][0] + 6, base_pts[3][1] - 26, "ORIGINAL", AMBER, 2)
    canvas.text(base_pts[3][0] + 6, base_pts[3][1] - 10, base["text"], AMBER, 1)

    if on and nudge:
        nudge_pts = [(px(c[0]), py(c[1])) for c in corners(nudge)]
        canvas.polygon(nudge_pts, (20, 44, 52), CYAN)
        for i in range(4):
            a = nudge_pts[i]
            b = nudge_pts[(i + 1) % 4]
            canvas.line(a[0], a[1], b[0], b[1], CYAN, 3)
        mid_x = sum(p[0] for p in nudge_pts) / 4.0
        mid_y = sum(p[1] for p in nudge_pts) / 4.0
        canvas.text(mid_x - 58, mid_y - 6, nudge["text"], (220, 245, 250), 2)
        canvas.text(nudge_pts[0][0] + 6, nudge_pts[0][1] + 22,
                    "NUDGED (SAVED)", CYAN, 2)
        # Arrow from original centre to nudged centre.
        ocx = sum(p[0] for p in base_pts) / 4.0
        ocy = sum(p[1] for p in base_pts) / 4.0
        canvas.line(ocx, ocy + 34, mid_x, mid_y + 34, CYAN, 2)
        canvas.text((ocx + mid_x) * 0.5 - 20, mid_y + 44, "SLIDE", CYAN, 1)

    # Side panel.
    pxx = 760
    canvas.text(pxx, 140, "CHECK PANEL", TEXT, 3)
    canvas.text(pxx, 188, "Song: " + meta.get("title", "Preview Song"), TEXT, 2)
    canvas.text(pxx, 220, "Line: " + base["text"], AMBER, 2)
    canvas.text(pxx, 268, "FEATURE OFF" if not on else "FEATURE ON", CYAN, 3)
    if on and nudge:
        canvas.text(pxx, 310, "Slide: " + meta.get("slide_m", "?") + " m right", TEXT, 2)
        canvas.text(pxx, 342, "Turn: " + meta.get("turn_deg", "?") + " deg left", TEXT, 2)
        canvas.text(pxx, 374, "Spot: (" + ", ".join("%.2f" % v for v in nudge["point"]) + ")", MUTED, 2)
        canvas.text(pxx, 406, "Words stay upright and on the wall.", MUTED, 2)
        canvas.text(pxx, 452, "Normal checks on the moved spot:", TEXT, 2)
        canvas.text(pxx, 486, "wall fit valid: " + ("YES" if checks.get("nudged_valid") else "NO"),
                    GREEN if checks.get("nudged_valid") else AMBER, 2)
        canvas.text(pxx, 518, "blocker in front refused: " + ("YES" if not checks.get("blocker_valid", True) else "NO"),
                    GREEN if not checks.get("blocker_valid", True) else AMBER, 2)
        canvas.text(pxx, 550, "wall ledge refused: " + ("YES" if not checks.get("ledge_valid", True) else "NO"),
                    GREEN if not checks.get("ledge_valid", True) else AMBER, 2)
        canvas.text(pxx, 598, "Saved to LineSpots.txt in the background:", TEXT, 2)
        canvas.text(pxx, 630, "same per-song spot memory as 1.161.7.", MUTED, 2)
        canvas.text(pxx, 686, "LIMITS: 0.10 m per press, max 0.50 m.", MUTED, 2)
        canvas.text(pxx, 718, "5 deg per press, max 15 deg.", MUTED, 2)
    else:
        canvas.text(pxx, 310, "Keys do nothing and cost nothing.", TEXT, 2)
        canvas.text(pxx, 342, "The line stays at fresh placement.", MUTED, 2)
        canvas.text(pxx, 390, "No saved-nudge read, write or step.", MUTED, 2)
        canvas.text(pxx, 438, "Spot memory, next line preview and", MUTED, 2)
        canvas.text(pxx, 470, "song look memory work as in 1.161.9.", MUTED, 2)

    canvas.write_png(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    meta, base, nudge, checks = load()
    if not base or not nudge:
        raise SystemExit("testout/nudge-preview.txt has no BASE/NUDGE records")
    off_path = os.path.join(OUT, "nudge_off.png")
    on_path = os.path.join(OUT, "nudge_on.png")
    draw_scene(off_path, False, meta, base, nudge, checks)
    draw_scene(on_path, True, meta, base, nudge, checks)
    print("wrote", off_path)
    print("wrote", on_path)


if __name__ == "__main__":
    main()
