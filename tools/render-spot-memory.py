#!/usr/bin/env python3
"""Draw the before/after lyric-spot preview from testout/spot-memory-preview.txt.

The numbers come from the offline spot check, which uses the real Core placement
and safety code. Only the drawing is Python (standard library only)."""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "spot-memory-preview.txt")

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


def lines_of():
    record = []
    off = []
    on = []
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
            kind = parts[0]
            if kind == "REC" and len(parts) >= 10:
                record.append({
                    "line": int(parts[1]), "text": parts[2], "surface": parts[3],
                    "surface_point": triple(parts[4]), "spot": triple(parts[5]),
                    "right": triple(parts[6]), "up": triple(parts[7]),
                    "width": float(parts[8]), "height": float(parts[9]),
                })
            elif kind in ("OFF", "ON") and len(parts) >= 12:
                item = {
                    "index": int(parts[1]), "line": int(parts[2]), "text": parts[3],
                    "surface": parts[4], "surface_point": triple(parts[5]),
                    "spot": triple(parts[6]), "right": triple(parts[7]),
                    "up": triple(parts[8]), "width": float(parts[9]),
                    "height": float(parts[10]), "saved": parts[11] == "1",
                }
                (off if kind == "OFF" else on).append(item)
    return record, off, on, meta


def corners(item):
    spot, right, up = item["spot"], item["right"], item["up"]
    hw, hh = item["width"] * 0.5, item["height"] * 0.5
    return [
        tuple(spot[i] - right[i] * hw - up[i] * hh for i in range(3)),
        tuple(spot[i] + right[i] * hw - up[i] * hh for i in range(3)),
        tuple(spot[i] + right[i] * hw + up[i] * hh for i in range(3)),
        tuple(spot[i] - right[i] * hw + up[i] * hh for i in range(3)),
    ]


def draw_box(canvas, item, x0, top, z0, scale, fill, outline, grow=0):
    pts = []
    for corner in corners(item):
        px = x0 + (corner[0] + 5.0) * scale
        pz = z0 + (corner[2] + 4.0) * scale
        pts.append((px, pz))
    bx0 = min(p[0] for p in pts)
    bx1 = max(p[0] for p in pts)
    by0 = min(p[1] for p in pts)
    by1 = max(p[1] for p in pts)
    if bx1 - bx0 < 5:
        mid = (bx0 + bx1) * 0.5
        bx0, bx1 = mid - 2.5, mid + 2.5
    if by1 - by0 < 5:
        mid = (by0 + by1) * 0.5
        by0, by1 = mid - 2.5, mid + 2.5
    bx0 -= grow
    by0 -= grow
    bx1 += grow
    by1 += grow
    canvas.polygon([(bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1)], fill, outline)
    return (bx0 + bx1) * 0.5, (by0 + by1) * 0.5


def draw_scene(path, before, record, off, on, meta):
    canvas = Canvas(1240, 930, BG)
    heading = "BEFORE: FEATURE OFF (FRESH PLACEMENT)" if before else \
              "AFTER: FEATURE ON (RECORDED SPOTS USED)"
    canvas.text(40, 24, "SPOT MEMORY - " + heading, TEXT, 3)
    canvas.text(40, 62,
                "SAME SONG ON THE SAME MAP. GREEN = RECORDED LINE SPOT, AMBER = PLACED WORD. "
                "CAMERA B IS SHIFTED SO FRESH PLACEMENT LANDS ELSEWHERE.",
                MUTED, 2)

    words = off if before else on
    x0, z0, scale = 80, 108, 46.0
    x1 = x0 + 10.0 * scale
    z1 = z0 + 13.0 * scale

    # Floor and grid.
    canvas.polygon([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], (26, 32, 40), GRID)
    for gx in range(-4, 5):
        px = x0 + (gx + 5.0) * scale
        canvas.line(px, z0, px, z1, (35, 42, 52), 1)
    for gz in range(-3, 9):
        py = z0 + (gz + 4.0) * scale
        canvas.line(x0, py, x1, py, (35, 42, 52), 1)

    # Walls: back, left, right, and the front wall with its doorway gap.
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

    # Pillar box.
    px0 = x0 + (1.4 + 5.0) * scale
    px1 = x0 + (2.1 + 5.0) * scale
    pz0 = z0 + (5.0 + 4.0) * scale
    pz1 = z0 + (5.7 + 4.0) * scale
    canvas.polygon([(px0, pz0), (px1, pz0), (px1, pz1), (px0, pz1)],
                   rsl.GREEN_FILL, GREEN)
    canvas.text(px1 + 8, pz0 + 6, "PILLAR", GREEN, 1)

    # Camera B.
    cam_x = x0 + (-0.75 + 5.0) * scale
    cam_z = z0 + (-1.8 + 4.0) * scale
    canvas.circle(cam_x, cam_z, 6, CYAN)
    canvas.text(cam_x + 10, cam_z - 8, "CAMERA B", CYAN, 1)
    fwd_x = cam_x + 0.14 * 4.0 * scale
    fwd_z = cam_z + 1.0 * 4.0 * scale
    canvas.line(cam_x, cam_z, fwd_x, fwd_z, CYAN, 1)

    # Recorded line spots as green target boxes on both images.
    for item in record:
        draw_box(canvas, item, x0, z0, z0, scale, (28, 64, 44), GREEN, 5)

    # Placed words in amber.
    for item in words:
        cx, cy = draw_box(canvas, item, x0, z0, z0, scale, AMBER, AMBER_EDGE)
        label = str(item["index"] + 1)
        if item["saved"]:
            label += "*"
        tw = canvas.text_width(label, 2)
        canvas.text(cx - tw / 2, cy - 5, label, AMBER_DARK, 2)

    # Side summary panel.
    panel_x = 590
    canvas.text(panel_x, 128, "LINE SPOTS", TEXT, 2)
    canvas.text(panel_x, 156, "GREEN = RECORDED (RUN A)", GREEN, 1)
    canvas.text(panel_x, 174, "AMBER* = USED RECORDED", AMBER, 1)
    canvas.text(panel_x, 192, "AMBER = FRESH PLACEMENT", AMBER, 1)
    y = 228
    for item in record:
        sp = item["surface_point"]
        canvas.text(panel_x, y, "LINE %d: %s" % (item["line"] + 1, item["text"].upper()), TEXT, 2)
        canvas.text(panel_x, y + 18,
                    "  RECORDED  (%0.2f, %0.2f, %0.2f) %s" % (sp[0], sp[1], sp[2], item["surface"]),
                    GREEN, 1)
        first_off = next((w for w in off if w["line"] == item["line"] and w["index"] == min(
            [x["index"] for x in off if x["line"] == item["line"]] or [-1])), None)
        first_on = next((w for w in on if w["line"] == item["line"] and w["index"] == min(
            [x["index"] for x in on if x["line"] == item["line"]] or [-1])), None)
        if first_off:
            p = first_off["surface_point"]
            canvas.text(panel_x, y + 34,
                        "  OFF       (%0.2f, %0.2f, %0.2f)" % (p[0], p[1], p[2]), AMBER, 1)
        if first_on:
            p = first_on["surface_point"]
            canvas.text(panel_x, y + 50,
                        "  ON        (%0.2f, %0.2f, %0.2f)%s" %
                        (p[0], p[1], p[2], "  SAVED" if first_on["saved"] else ""),
                        AMBER if not first_on["saved"] else GREEN, 1)
        y += 92

    # Word lists below the map.
    y = z1 + 28
    canvas.text(40, y, "PLACED WORDS (NUMBER: WORD ON SURFACE)", TEXT, 2)
    y += 24
    for order, item in enumerate(words):
        sp = item["surface_point"]
        line = "%d%s %s  (%0.2f, %0.2f, %0.2f)  %s" % (
            item["index"] + 1, "*" if item["saved"] else "", item["text"],
            sp[0], sp[1], sp[2], item["surface"])
        col = order // 4
        row = order % 4
        canvas.text(40 + col * 580, y + row * 18,
                    line, AMBER if not item["saved"] else GREEN, 1)
    meta_line = "RECORDED SPOTS: %d.  BEFORE WORDS: %d.  AFTER WORDS: %d." % (
        len(record), len(off), len(on))
    canvas.text(40, 900, meta_line, MUTED, 1)
    canvas.write_png(path)
    print("wrote", os.path.relpath(path, ROOT), canvas.w, "x", canvas.h)


def main():
    record, off, on, meta = lines_of()
    out_dir = os.path.join(ROOT, "testout", "previews")
    os.makedirs(out_dir, exist_ok=True)
    draw_scene(os.path.join(out_dir, "spot_memory_off.png"), True, record, off, on, meta)
    draw_scene(os.path.join(out_dir, "spot_memory_on.png"), False, record, off, on, meta)


if __name__ == "__main__":
    main()
