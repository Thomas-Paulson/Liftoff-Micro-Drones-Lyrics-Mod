#!/usr/bin/env python3
"""Render font-outline word meshes without the game or a GPU."""

import math
import os

from PIL import Image, ImageDraw
from fontTools.ttLib import TTFont

# Values copied from the C# builders. Each key names the constant it mirrors.
CONSTANTS = {
    "max_segments": 8,          # FontMeshBuilder.MaxSegments
    "cap_height": 100.0,        # FontWordBuilder capHeight used by the offline check
    "flatness": 0.5,            # GlyphOutline.FlattenedContours argument in FontWordBuilder
    "neon_tube_radius": 0.05,   # BuildNeon tubeRadius = 0.05 * capHeight
    "channel_depth": 0.12,      # BuildChannel depth = 0.12 * capHeight
    "channel_standoff": 0.03,   # BuildChannel standOff = 0.03 * capHeight
    "block_depth": 0.08,        # BuildBlock depth = 0.08 * capHeight
    "led_depth": 0.03,          # BuildLed depth = 0.03 * capHeight
    "word_gap": 0.08,           # FontWordBuilder xCursor step = capHeight * 0.08
    "space_width": 0.35,        # FontWordBuilder whitespace step = capHeight * 0.35
}

FONT_PATH = os.path.join("tools", "fonts", "ArchivoBlack-Regular.ttf")
OUT_DIR = os.path.join("docs", "previews")
IMAGE_SIZE = (800, 600)
GREEN = (0, 220, 90)


def flatten_quad(out, p0, p1, p2, flatness):
    dx = p2[0] - p0[0]
    dy = p2[1] - p0[1]
    length = math.hypot(dx, dy)
    if length < 1e-12:
        dist = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    else:
        dist = abs(dx * (p0[1] - p1[1]) - (p0[0] - p1[0]) * dy) / length
    if dist <= flatness or len(out) > 20000:
        out.append(p2)
        return
    q0 = ((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5)
    q1 = ((p1[0] + p2[0]) * 0.5, (p1[1] + p2[1]) * 0.5)
    r = ((q0[0] + q1[0]) * 0.5, (q0[1] + q1[1]) * 0.5)
    flatten_quad(out, p0, q0, r, flatness)
    flatten_quad(out, r, q1, p2, flatness)


def flatten_contour(points, flatness):
    # points: list of (x, y, on_curve)
    expanded = []
    n = len(points)
    for i, point in enumerate(points):
        expanded.append(point)
        nxt = points[(i + 1) % n]
        if (not point[2]) and (not nxt[2]):
            expanded.append(((point[0] + nxt[0]) * 0.5,
                            (point[1] + nxt[1]) * 0.5, True))
    start = 0
    for i, point in enumerate(expanded):
        if point[2]:
            start = i
            break
    rot = expanded[start:] + expanded[:start]
    if not rot or not rot[0][2]:
        return []
    result = [(rot[0][0], rot[0][1])]
    i = 1
    m = len(rot)
    while i < m:
        if rot[i][2]:
            result.append((rot[i][0], rot[i][1]))
            i += 1
        else:
            ctrl = rot[i]
            if i + 1 < m:
                end = rot[i + 1]
            else:
                end = rot[0]
            if end[2]:
                endpoint = (end[0], end[1])
                i += 2
            else:
                endpoint = ((ctrl[0] + end[0]) * 0.5,
                            (ctrl[1] + end[1]) * 0.5)
                i += 1
            flatten_quad(result, result[-1], (ctrl[0], ctrl[1]), endpoint, flatness)
    if len(result) > 1:
        first = result[0]
        last = result[-1]
        if abs(first[0] - last[0]) < 1e-9 and abs(first[1] - last[1]) < 1e-9:
            result.pop()
    return result


def glyph_contours(font, ch):
    cmap = font.getBestCmap()
    glyph_name = cmap[ord(ch)]
    glyph = font["glyf"][glyph_name]
    contours = []
    current = []

    class PointPen:
        def beginPath(self):
            nonlocal current
            current = []

        def addPoint(self, pt, segmentType=None, smooth=False, name=None, **kwargs):
            current.append((float(pt[0]), float(pt[1]), segmentType is not None))

        def endPath(self):
            if current:
                contours.append(current)

        def closePath(self):
            self.endPath()

    glyph.drawPoints(PointPen(), font["glyf"])
    flat_list = []
    for contour in contours:
        flat = flatten_contour(contour, CONSTANTS["flatness"])
        if len(flat) >= 3:
            flat_list.append(flat)
    return flat_list


def clamp_segments(value):
    if value < 3:
        return 3
    if value > CONSTANTS["max_segments"]:
        return CONSTANTS["max_segments"]
    return value


def build_neon(contours, cap_height, segments):
    radius = CONSTANTS["neon_tube_radius"] * cap_height
    segments = clamp_segments(segments)
    edges = set()
    for contour in contours:
        n = len(contour)
        def point(i, s):
            p = contour[i]
            prev = contour[(i + n - 1) % n]
            nxt = contour[(i + 1) % n]
            tx = nxt[0] - prev[0]
            ty = nxt[1] - prev[1]
            tlen = math.hypot(tx, ty)
            if tlen < 1e-12:
                tx, ty, tlen = 1.0, 0.0, 1.0
            tx /= tlen
            ty /= tlen
            nx = -ty
            ny = tx
            ang = (2.0 * math.pi * s) / segments
            cos = math.cos(ang)
            sin = math.sin(ang)
            ox = nx * cos * radius
            oy = ny * cos * radius
            oz = sin * radius
            return (p[0] + ox, p[1] + oy, oz)
        for i in range(n):
            for s in range(segments):
                snext = (s + 1) % segments
                a = point(i, s)
                b = point(i, snext)
                edges.add(frozenset((a, b)))
                inext = (i + 1) % n
                c = point(inext, s)
                edges.add(frozenset((a, c)))
    return [tuple(sorted(edge, key=lambda q: q)) for edge in edges]


def build_extruded(contours, depth):
    edges = set()
    for contour in contours:
        n = len(contour)
        for i in range(n):
            a = contour[i]
            b = contour[(i + 1) % n]
            edges.add(frozenset(((a[0], a[1], 0.0), (b[0], b[1], 0.0))))
            edges.add(frozenset(((a[0], a[1], -depth), (b[0], b[1], -depth))))
            edges.add(frozenset(((a[0], a[1], 0.0), (a[0], a[1], -depth))))
    return [tuple(sorted(edge, key=lambda q: q)) for edge in edges]


def layout_word(font, word, style, cap_height, y_offset):
    upem = font["head"].unitsPerEm
    scale = cap_height / max(1.0, upem)
    x_cursor = 0.0
    edges = []
    for ch in word:
        contours = glyph_contours(font, ch)
        if not contours:
            x_cursor += cap_height * CONSTANTS["space_width"]
            continue
        flat_contours = contours
        xs = [p[0] for contour in flat_contours for p in contour]
        xmin = min(xs)
        xmax = max(xs)
        glyph_width = (xmax - xmin) * scale
        if style == "neon":
            tube_radius = CONSTANTS["neon_tube_radius"] * cap_height
            font_edges = build_neon(flat_contours, cap_height, CONSTANTS["max_segments"])
            depth = None
        elif style == "channel":
            depth = CONSTANTS["channel_depth"] * cap_height
            font_edges = build_extruded(flat_contours, depth)
        elif style == "block":
            depth = CONSTANTS["block_depth"] * cap_height
            font_edges = build_extruded(flat_contours, depth)
        elif style == "led":
            depth = max(0.01, CONSTANTS["led_depth"] * cap_height * 0.35)
            font_edges = build_extruded(flat_contours, depth)
        else:
            font_edges = []

        for edge in font_edges:
            a, b = edge
            def transform(point):
                return (
                    (point[0] + xmin) * scale + x_cursor,
                    point[1] * scale + y_offset,
                    point[2] * scale,
                )
            edges.append((transform(a), transform(b)))
        x_cursor += glyph_width + cap_height * CONSTANTS["word_gap"]
    return edges


def project(point, yaw, pitch, scale, offset_x, offset_y):
    x, y, z = point
    cy = math.cos(yaw)
    sy = math.sin(yaw)
    x1 = x * cy - z * sy
    z1 = x * sy + z * cy
    cx = math.cos(pitch)
    sx = math.sin(pitch)
    y1 = y * cx - z1 * sx
    z2 = y * sx + z1 * cx
    return (x1 * scale + offset_x, y1 * scale + offset_y, z2)


def render_edges(edges, size):
    image = Image.new("RGB", size, (0, 0, 0))
    draw = ImageDraw.Draw(image)
    if not edges:
        return image
    yaw = math.radians(32)
    pitch = math.radians(22)
    projected = []
    for a, b in edges:
        projected.append((project(a, yaw, pitch, 1.0, 0.0, 0.0),
                          project(b, yaw, pitch, 1.0, 0.0, 0.0)))
    xs = [p[0] for pair in projected for p in pair]
    ys = [p[1] for pair in projected for p in pair]
    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    pad = 40
    scale = min((size[0] - 2 * pad) / max(1e-9, max_x - min_x),
                (size[1] - 2 * pad) / max(1e-9, max_y - min_y))
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    for a, b in projected:
        x1 = (a[0] - cx) * scale + size[0] * 0.5
        y1 = (a[1] - cy) * scale + size[1] * 0.5
        x2 = (b[0] - cx) * scale + size[0] * 0.5
        y2 = (b[1] - cy) * scale + size[1] * 0.5
        draw.line((x1, y1, x2, y2), fill=GREEN, width=1)
    return image


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    font = TTFont(FONT_PATH)
    styles = ["neon", "channel", "led", "block"]
    images = {}
    for style in styles:
        edges = []
        edges.extend(layout_word(font, "NOTE", style, CONSTANTS["cap_height"], 28))
        edges.extend(layout_word(font, "OPEN", style, CONSTANTS["cap_height"], -28))
        image = render_edges(edges, IMAGE_SIZE)
        path = os.path.join(OUT_DIR, style if style != "led" else "led" + ".png")
        # Keep requested names: neon.png, channel.png, led.png, block.png
        name = {"neon": "neon.png", "channel": "channel.png",
                "led": "led.png", "block": "block.png"}[style]
        path = os.path.join(OUT_DIR, name)
        image.save(path)
        images[style] = (path, image.size)
    # Combined sheet
    sheet = Image.new("RGB", (IMAGE_SIZE[0] * 2, IMAGE_SIZE[1] * 2), (0, 0, 0))
    positions = {"neon": (0, 0), "channel": (IMAGE_SIZE[0], 0),
                 "led": (0, IMAGE_SIZE[1]), "block": (IMAGE_SIZE[0], IMAGE_SIZE[1])}
    for style, pos in positions.items():
        img = Image.open(os.path.join(OUT_DIR, {"neon": "neon.png", "channel": "channel.png",
                                                "led": "led.png", "block": "block.png"}[style]))
        sheet.paste(img, pos)
    sheet_path = os.path.join(OUT_DIR, "sheet.png")
    sheet.save(sheet_path)
    for style in styles:
        name = {"neon": "neon.png", "channel": "channel.png",
                "led": "led.png", "block": "block.png"}[style]
        path = os.path.join(OUT_DIR, name)
        print(path, Image.open(path).size)
    print(sheet_path, sheet.size)


if __name__ == "__main__":
    main()
