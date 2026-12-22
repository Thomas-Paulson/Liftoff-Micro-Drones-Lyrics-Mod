#!/usr/bin/env python3
"""Draw the before/after keep-middle-clear preview from testout/centre-clear-preview.txt.

The screen rectangles come from RoundOneOneSixOneTwelveCheck, which uses the real Core
projection and placement rules. Only the drawing is Python (standard library).
"""
import importlib.util
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "centre-clear-preview.txt")
OUT = os.path.join(ROOT, "testout", "previews", "centre_clear_preview.png")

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
    rows = {}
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
            if parts[0] in ("OFF", "ON") and len(parts) >= 8:
                rows[parts[0]] = {
                    "text": parts[1],
                    "rect": tuple(float(v) for v in parts[2:6]),
                    "angle": float(parts[6]),
                    "point": parts[7],
                }
    return meta, rows


def panel(canvas, x0, y0, width, height, title, item, centre, colour, fill, note):
    canvas.fill_rect(x0, y0, x0 + width, y0 + height, (18, 22, 28))
    for i in range(4):
        x = x0 + width * i / 4.0
        canvas.dashed_line(x, y0, x, y0 + height, GRID, 1, 6, 8)
    for i in range(4):
        y = y0 + height * i / 4.0
        canvas.dashed_line(x0, y, x0 + width, y, GRID, 1, 6, 8)
    for i in range(4):
        a = (x0, y0) if i == 0 else (x0 + width, y0) if i == 1 else (x0 + width, y0 + height) if i == 2 else (x0, y0 + height)
        b = (x0 + width, y0) if i == 0 else (x0 + width, y0 + height) if i == 1 else (x0, y0 + height) if i == 2 else (x0, y0)
        canvas.line(a[0], a[1], b[0], b[1], GREEN_DIM, 2)

    def px(vx):
        return x0 + vx * width

    def py(vy):
        return y0 + (1.0 - vy) * height

    # Centre keep-clear area.
    cx0, cy0, cx1, cy1 = centre
    for a, b in (
        ((px(cx0), py(cy0)), (px(cx1), py(cy0))),
        ((px(cx1), py(cy0)), (px(cx1), py(cy1))),
        ((px(cx1), py(cy1)), (px(cx0), py(cy1))),
        ((px(cx0), py(cy1)), (px(cx0), py(cy0))),
    ):
        canvas.dashed_line(a[0], a[1], b[0], b[1], (214, 92, 76), 2, 7, 5)
    canvas.text(px(cx0) + 4, py(cy1) - 16, "CENTRE AREA", (214, 92, 76), 1)

    # Crosshair at the exact screen centre.
    canvas.line(px(0.5) - 8, py(0.5), px(0.5) + 8, py(0.5), (214, 92, 76), 2)
    canvas.line(px(0.5), py(0.5) - 8, px(0.5), py(0.5) + 8, (214, 92, 76), 2)

    # Candidate line rectangle.
    rx0, ry0, rx1, ry1 = item["rect"]
    box = [(px(rx0), py(ry1)), (px(rx1), py(ry1)), (px(rx1), py(ry0)), (px(rx0), py(ry0))]
    canvas.polygon(box, fill)
    for i in range(4):
        a = box[i]
        b = box[(i + 1) % 4]
        canvas.line(a[0], a[1], b[0], b[1], colour, 3)
    mid_x = (box[0][0] + box[2][0]) * 0.5
    mid_y = (box[0][1] + box[2][1]) * 0.5
    canvas.center_text(mid_x, mid_y - 4, item["text"], (235, 244, 250), 1)

    canvas.text(x0, y0 - 28, title, colour, 2)
    canvas.text(x0, y0 + height + 10, note, colour, 2)
    canvas.text(x0, y0 + height + 32,
                "ANGLE %.1f DEG   WORLD (%.2f, %.2f, %.2f)" % (
                    item["angle"], *[float(v) for v in item["point"].split(",")]),
                MUTED, 1)


def main():
    meta, rows = load()
    centre = tuple(float(v) for v in meta.get("centre_box", "0.4,0.38,0.6,0.62").split(","))
    if "OFF" not in rows or "ON" not in rows:
        raise SystemExit("testout/centre-clear-preview.txt has no OFF/ON rows")
    canvas = Canvas(1240, 820, BG)
    canvas.text(40, 24, "KEEP THE MIDDLE OF THE VIEW CLEAR", TEXT, 3)
    canvas.text(40, 62,
                "SCREEN VIEW, 60 DEG, 16:9. AMBER = OFF (MIDDLE). CYAN = ON (CLEAR RIGHT). "
                "RED DASHED = CENTRE AREA.",
                MUTED, 2)
    canvas.text(40, 96, "LINE: " + meta.get("line", "hold the line steady now"), TEXT, 2)
    panel(canvas, 60, 190, 500, 430,
          "FEATURE OFF: NORMAL CENTRE SPOT", rows["OFF"], centre,
          AMBER, AMBER_DARK, "LINE COVERS THE MIDDLE OF THE VIEW")
    panel(canvas, 660, 190, 500, 430,
          "FEATURE ON: SHIFTED TO THE RIGHT", rows["ON"], centre,
          CYAN, (20, 44, 52), "LINE SITS CLEARLY TO ONE SIDE")
    canvas.text(60, 690,
                "THE SHIFTED SPOT IS A NORMAL CANDIDATE THAT PASSES THE SAME SAFETY, DISTANCE AND SIZE CHECKS.",
                MUTED, 2)
    canvas.text(60, 718,
                "IF NO CLEAR SIDE OR ABOVE SPOT PASSES, THE NORMAL CENTRE SPOT IS KEPT. SAVED, NUDGED AND AI EMPHASIS ARE UNCHANGED.",
                MUTED, 2)
    canvas.text(60, 756, "OFF: %.4f .. %.4f X, %.4f .. %.4f Y   ON: %.4f .. %.4f X, %.4f .. %.4f Y" % (
        rows["OFF"]["rect"][0], rows["OFF"]["rect"][2], rows["OFF"]["rect"][1], rows["OFF"]["rect"][3],
        rows["ON"]["rect"][0], rows["ON"]["rect"][2], rows["ON"]["rect"][1], rows["ON"]["rect"][3]),
        GREEN_DIM, 1)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    canvas.write_png(OUT)
    print("wrote " + OUT)


if __name__ == "__main__":
    main()
