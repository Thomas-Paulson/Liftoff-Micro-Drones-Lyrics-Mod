#!/usr/bin/env python3
"""Draw the offline song layout as a top-down and side-view PNG.

The numbers come from testout/song-layout.txt, which the test writes from the real
Core placement code. Only the drawing is Python. It uses the standard library only,
so it needs no GPU and no image package.
"""
import binascii
import os
import re
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "testout", "song-layout.txt")
OUT = os.path.join(ROOT, "docs", "previews", "song_layout.png")
PERWORD_OUT = os.path.join(ROOT, "docs", "previews", "song_layout_perword.png")
SPLIT_SRC = os.path.join(ROOT, "testout", "song-layout-split.txt")
SPLIT_OUT = os.path.join(ROOT, "docs", "previews", "song_layout_split.png")

BG = (20, 23, 28)
PANEL = (31, 37, 45)
GRID = (44, 52, 62)
MUTED = (150, 160, 172)
TEXT = (232, 236, 240)
GREEN = (72, 199, 116)
GREEN_DIM = (45, 122, 76)
GREEN_FILL = (42, 112, 74)
AMBER = (255, 176, 32)
AMBER_EDGE = (255, 226, 140)
AMBER_DARK = (52, 35, 4)
CYAN = (112, 214, 235)

# A 3 x 5 bitmap font: each string is one row.
FONT = {
    "A": ["010", "101", "111", "101", "101"],
    "B": ["110", "101", "110", "101", "110"],
    "C": ["011", "100", "100", "100", "011"],
    "D": ["110", "101", "101", "101", "110"],
    "E": ["111", "100", "110", "100", "111"],
    "F": ["111", "100", "110", "100", "100"],
    "G": ["011", "100", "101", "101", "011"],
    "H": ["101", "101", "111", "101", "101"],
    "I": ["111", "010", "010", "010", "111"],
    "J": ["001", "001", "001", "101", "010"],
    "K": ["101", "101", "110", "101", "101"],
    "L": ["100", "100", "100", "100", "111"],
    "M": ["101", "111", "111", "101", "101"],
    "N": ["101", "111", "111", "111", "101"],
    "O": ["010", "101", "101", "101", "010"],
    "P": ["110", "101", "110", "100", "100"],
    "Q": ["010", "101", "101", "111", "011"],
    "R": ["110", "101", "110", "101", "101"],
    "S": ["011", "100", "010", "001", "110"],
    "T": ["111", "010", "010", "010", "010"],
    "U": ["101", "101", "101", "101", "111"],
    "V": ["101", "101", "101", "101", "010"],
    "W": ["101", "101", "111", "111", "101"],
    "X": ["101", "101", "010", "101", "101"],
    "Y": ["101", "101", "010", "010", "010"],
    "Z": ["111", "001", "010", "100", "111"],
    "0": ["111", "101", "101", "101", "111"],
    "1": ["010", "110", "010", "010", "111"],
    "2": ["110", "001", "010", "100", "111"],
    "3": ["110", "001", "010", "001", "110"],
    "4": ["101", "101", "111", "001", "001"],
    "5": ["111", "100", "110", "001", "110"],
    "6": ["011", "100", "111", "101", "111"],
    "7": ["111", "001", "010", "010", "010"],
    "8": ["111", "101", "111", "101", "111"],
    "9": ["111", "101", "111", "001", "110"],
    ".": ["000", "000", "000", "000", "010"],
    ",": ["000", "000", "000", "010", "100"],
    ":": ["000", "010", "000", "010", "000"],
    ";": ["000", "010", "000", "010", "100"],
    "-": ["000", "000", "111", "000", "000"],
    "/": ["001", "001", "010", "100", "100"],
    "=": ["000", "111", "000", "111", "000"],
    "+": ["000", "010", "111", "010", "000"],
    "(": ["010", "100", "100", "100", "010"],
    ")": ["010", "001", "001", "001", "010"],
    "#": ["101", "111", "101", "111", "101"],
    "[": ["110", "100", "100", "100", "110"],
    "]": ["011", "001", "001", "001", "011"],
    "_": ["000", "000", "000", "000", "111"],
    "'": ["010", "010", "000", "000", "000"],
    "%": ["101", "001", "010", "100", "101"],
    " ": ["000", "000", "000", "000", "000"],
}


class Canvas:
    def __init__(self, width, height, colour):
        self.w = width
        self.h = height
        self.pix = bytearray(bytes(colour) * (width * height))

    def put(self, x, y, colour):
        if x < 0 or y < 0 or x >= self.w or y >= self.h:
            return
        i = (y * self.w + x) * 3
        self.pix[i] = colour[0]
        self.pix[i + 1] = colour[1]
        self.pix[i + 2] = colour[2]

    def fill_rect(self, x0, y0, x1, y1, colour):
        x0 = max(0, int(x0))
        y0 = max(0, int(y0))
        x1 = min(self.w, int(x1))
        y1 = min(self.h, int(y1))
        if x1 <= x0 or y1 <= y0:
            return
        row = bytes(colour) * (x1 - x0)
        for y in range(y0, y1):
            i = (y * self.w + x0) * 3
            self.pix[i:i + len(row)] = row

    def circle(self, cx, cy, radius, colour):
        r = max(0.5, radius)
        x0 = int(cx - r)
        x1 = int(cx + r) + 1
        y0 = int(cy - r)
        y1 = int(cy + r) + 1
        r2 = r * r
        for y in range(y0, y1):
            for x in range(x0, x1):
                if (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2:
                    self.put(x, y, colour)

    def line(self, x0, y0, x1, y1, colour, width=1):
        dx = x1 - x0
        dy = y1 - y0
        steps = int(max(abs(dx), abs(dy))) + 1
        radius = max(0.5, width * 0.5)
        for i in range(steps + 1):
            t = i / float(steps)
            self.circle(x0 + dx * t, y0 + dy * t, radius, colour)

    def dashed_line(self, x0, y0, x1, y1, colour, width=2, dash=8, gap=5):
        length = ((x1 - x0) ** 2 + (y1 - y0) ** 2) ** 0.5
        if length <= 0.0:
            return
        ux = (x1 - x0) / length
        uy = (y1 - y0) / length
        pos = 0.0
        while pos < length:
            end = min(length, pos + dash)
            self.line(x0 + ux * pos, y0 + uy * pos, x0 + ux * end, y0 + uy * end, colour, width)
            pos += dash + gap

    def polygon(self, points, fill, outline=None):
        if len(points) < 3:
            return
        min_y = int(min(p[1] for p in points))
        max_y = int(max(p[1] for p in points)) + 1
        for y in range(max(0, min_y), min(self.h, max_y)):
            sy = y + 0.5
            xs = []
            for i in range(len(points)):
                x1, y1 = points[i]
                x2, y2 = points[(i + 1) % len(points)]
                if (y1 <= sy < y2) or (y2 <= sy < y1):
                    xs.append(x1 + (sy - y1) * (x2 - x1) / (y2 - y1))
            xs.sort()
            for i in range(0, len(xs) - 1, 2):
                x0 = max(0, int(xs[i]))
                x1 = min(self.w, int(xs[i + 1]) + 1)
                for x in range(x0, x1):
                    self.put(x, y, fill)
        if outline is not None:
            for i in range(len(points)):
                a = points[i]
                b = points[(i + 1) % len(points)]
                self.line(a[0], a[1], b[0], b[1], outline, 1)

    def text_width(self, text, scale=2):
        return max(0, len(text) * 4 * scale - scale)

    def text(self, x, y, text, colour, scale=2):
        cursor = x
        for ch in text.upper():
            rows = FONT.get(ch, FONT[" "])
            for ry in range(5):
                row = rows[ry]
                for rx in range(3):
                    if row[rx] == "1":
                        self.fill_rect(cursor + rx * scale, y + ry * scale, cursor + (rx + 1) * scale,
                                       y + (ry + 1) * scale, colour)
            cursor += 4 * scale
        return cursor

    def center_text(self, cx, y, text, colour, scale=2):
        self.text(cx - self.text_width(text, scale) / 2, y, text, colour, scale)

    def write_png(self, path):
        raw = bytearray()
        stride = self.w * 3
        for y in range(self.h):
            raw.append(0)
            raw.extend(self.pix[y * stride:(y + 1) * stride])

        def chunk(kind, data):
            return (struct.pack(">I", len(data)) + kind + data +
                    struct.pack(">I", binascii.crc32(kind + data) & 0xFFFFFFFF))

        header = struct.pack(">IIBBBBB", self.w, self.h, 8, 2, 0, 0, 0)
        png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) +
               chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))
        parent = os.path.dirname(path)
        if parent:
            os.makedirs(parent, exist_ok=True)
        with open(path, "wb") as handle:
            handle.write(png)


def parse_triple(value):
    value = value.strip().strip("()")
    parts = [p.strip() for p in value.split(",")]
    return tuple(float(p) for p in parts)


def parse_result(path):
    words = []
    skipped = []
    meta = {}
    room = {
        "min_x": -5.0, "max_x": 5.0, "min_z": -4.0, "max_z": 9.0, "floor_y": 0.0,
        "door_min_x": -1.0, "door_max_x": 1.0, "door_top": 2.3,
        "pillar_min_x": 1.4, "pillar_max_x": 2.1, "pillar_min_z": 5.0,
        "pillar_max_z": 5.7, "pillar_top": 4.6, "ceiling_y": 3.0,
        "back_top": 3.0, "front_top": 3.0,
    }
    camera = (0.0, 1.7, -1.5)
    with open(path, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.strip()
            if not line:
                continue
            if line.startswith("#"):
                body = line[1:].strip()
                if ":" in body:
                    key, value = body.split(":", 1)
                    meta[key.strip()] = value.strip()
                match = re.search(
                    r"room: x\[([-0-9.]+), ([-0-9.]+)\] z\[([-0-9.]+), ([-0-9.]+)\] floor y=([-0-9.]+) "
                    r"doorway x\[([-0-9.]+), ([-0-9.]+)\] y\[([-0-9.]+), ([-0-9.]+)\] "
                    r"pillar x\[([-0-9.]+), ([-0-9.]+)\] z\[([-0-9.]+), ([-0-9.]+)\]", body)
                if match:
                    vals = [float(v) for v in match.groups()]
                    room.update(min_x=vals[0], max_x=vals[1], min_z=vals[2], max_z=vals[3],
                                floor_y=vals[4], door_min_x=vals[5], door_max_x=vals[6],
                                door_top=vals[8], pillar_min_x=vals[9], pillar_max_x=vals[10],
                                pillar_min_z=vals[11], pillar_max_z=vals[12])
                ceiling = re.search(r"ceiling y=([-0-9.]+)", body)
                if ceiling:
                    room["ceiling_y"] = float(ceiling.group(1))
                    room["back_top"] = room["ceiling_y"]
                    room["front_top"] = room["ceiling_y"]
                match = re.search(r"camera: \(([-0-9.]+), ([-0-9.]+), ([-0-9.]+)\)", body)
                if match:
                    camera = tuple(float(v) for v in match.groups())
                continue
            parts = [p.strip() for p in line.split("|")]
            if parts[0] == "SKIP" and len(parts) >= 5:
                skipped.append({
                    "time": float(parts[1]),
                    "line": int(parts[2]),
                    "text": parts[3],
                    "reason": parts[4],
                })
                continue
            if len(parts) < 12:
                continue
            words.append({
                "index": int(parts[0]),
                "time": float(parts[1]),
                "line": int(parts[2]),
                "text": parts[3],
                "surface": parts[4],
                "spot": parse_triple(parts[5]),
                "scale": float(parts[6]),
                "width": float(parts[7]),
                "height": float(parts[8]),
                "right": parse_triple(parts[9]),
                "up": parse_triple(parts[10]),
                "still": parts[11],
                "score": float(parts[12]) if len(parts) > 12 else 0.0,
                "clear": float(parts[13]) if len(parts) > 13 else 1.0,
                "square": float(parts[14]) if len(parts) > 14 else 0.0,
                "eye": float(parts[15]) if len(parts) > 15 else 0.0,
                "overlap": float(parts[16]) if len(parts) > 16 else 0.0,
            })
    return words, skipped, meta, room, camera


def word_corners(word):
    spot = word["spot"]
    right = word["right"]
    up = word["up"]
    hw = word["width"] * 0.5
    hh = word["height"] * 0.5
    return [
        (spot[0] - right[0] * hw - up[0] * hh,
         spot[1] - right[1] * hw - up[1] * hh,
         spot[2] - right[2] * hw - up[2] * hh),
        (spot[0] + right[0] * hw - up[0] * hh,
         spot[1] + right[1] * hw - up[1] * hh,
         spot[2] + right[2] * hw - up[2] * hh),
        (spot[0] + right[0] * hw + up[0] * hh,
         spot[1] + right[1] * hw + up[1] * hh,
         spot[2] + right[2] * hw + up[2] * hh),
        (spot[0] - right[0] * hw + up[0] * hh,
         spot[1] - right[1] * hw + up[1] * hh,
         spot[2] - right[2] * hw + up[2] * hh),
    ]


def bbox_of(points):
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    return min(xs), min(ys), max(xs), max(ys)


def draw_index(canvas, cx, cy, number, inside=True):
    label = str(number)
    scale = 2
    tw = canvas.text_width(label, scale)
    th = 5 * scale
    if inside:
        canvas.text(cx - tw / 2, cy - th / 2, label, AMBER_DARK, scale)
    else:
        canvas.fill_rect(cx - tw / 2 - 2, cy - th / 2 - 2, cx + tw / 2 + 2, cy + th / 2 + 2, (15, 18, 22))
        canvas.text(cx - tw / 2, cy - th / 2, label, AMBER, scale)


def draw_top(canvas, words, room, camera, left, top, scale):
    def px(x):
        return left + (x - room["min_x"]) * scale

    def pz(z):
        return top + (z - room["min_z"]) * scale

    x0, x1 = px(room["min_x"]), px(room["max_x"])
    z0, z1 = pz(room["min_z"]), pz(room["max_z"])
    canvas.fill_rect(x0, z0, x1 + 1, z1 + 1, PANEL)
    for x in range(int(room["min_x"]), int(room["max_x"]) + 1):
        canvas.line(px(x), z0, px(x), z1, GRID, 1)
    for z in range(int(room["min_z"]), int(room["max_z"]) + 1):
        canvas.line(x0, pz(z), x1, pz(z), GRID, 1)

    # Pillar footprint.
    canvas.fill_rect(px(room["pillar_min_x"]), pz(room["pillar_min_z"]),
                     px(room["pillar_max_x"]), pz(room["pillar_max_z"]), GREEN_FILL)
    canvas.line(px(room["pillar_min_x"]), pz(room["pillar_min_z"]),
                px(room["pillar_max_x"]), pz(room["pillar_min_z"]), GREEN, 2)
    canvas.line(px(room["pillar_min_x"]), pz(room["pillar_max_z"]),
                px(room["pillar_max_x"]), pz(room["pillar_max_z"]), GREEN, 2)
    canvas.text(px(room["pillar_max_x"]) + 8, pz(room["pillar_min_z"]) + 4, "PILLAR", GREEN, 1)

    # Four walls with the open doorway gap in the front wall.
    canvas.line(px(room["min_x"]), pz(room["min_z"]), px(room["max_x"]), pz(room["min_z"]), GREEN, 6)
    canvas.line(px(room["min_x"]), pz(room["min_z"]), px(room["min_x"]), pz(room["max_z"]), GREEN, 6)
    canvas.line(px(room["max_x"]), pz(room["min_z"]), px(room["max_x"]), pz(room["max_z"]), GREEN, 6)
    canvas.line(px(room["min_x"]), pz(room["max_z"]), px(room["door_min_x"]), pz(room["max_z"]), GREEN, 6)
    canvas.line(px(room["door_max_x"]), pz(room["max_z"]), px(room["max_x"]), pz(room["max_z"]), GREEN, 6)
    # The lintel sits above the gap; show it as a thin dashed line.
    canvas.dashed_line(px(room["door_min_x"]), pz(room["max_z"]),
                       px(room["door_max_x"]), pz(room["max_z"]), GREEN_DIM, 2, 5, 4)
    canvas.center_text((px(room["door_min_x"]) + px(room["door_max_x"])) / 2,
                       pz(room["max_z"]) + 12, "DOORWAY GAP", MUTED, 1)

    # Camera and field-of-view edges.
    cx, cz = px(camera[0]), pz(camera[2])
    canvas.line(cx, cz, x0, pz(room["max_z"]), (66, 78, 92), 1)
    canvas.line(cx, cz, x1, pz(room["max_z"]), (66, 78, 92), 1)
    canvas.circle(cx, cz, 5, CYAN)
    canvas.text(cx + 9, cz - 5, "CAMERA", CYAN, 1)

    # Amber word boxes, projected on the floor plan. A wall word is a thin bar here
    # because its height runs up the wall; keep a minimum visible thickness.
    label_points = []
    for word in words:
        corners = word_corners(word)
        pts = [(px(p[0]), pz(p[2])) for p in corners]
        bx0, by0, bx1, by1 = bbox_of(pts)
        if bx1 - bx0 < 4:
            mid = (bx0 + bx1) / 2
            bx0, bx1 = mid - 2, mid + 2
        if by1 - by0 < 4:
            mid = (by0 + by1) / 2
            by0, by1 = mid - 2, mid + 2
        pts = [(bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1)]
        canvas.polygon(pts, AMBER, AMBER_EDGE)
        label_points.append(((bx0 + bx1) / 2, (by0 + by1) / 2, word["index"],
                             bx1 - bx0 >= 10 and by1 - by0 >= 9))
    for lx, ly, number, inside in label_points:
        draw_index(canvas, lx, ly, number, inside)

    canvas.center_text((x0 + x1) / 2, top - 28, "TOP-DOWN (CEILING OMITTED)", TEXT, 2)
    canvas.text(x0, top + 6, "BACK WALL", GREEN_DIM, 1)
    canvas.text(x1 - 58, top + 6, "LOW CEILING", GREEN_DIM, 1)


def draw_side(canvas, words, room, camera, left, baseline, scale):
    def pz(z):
        return left + (z - room["min_z"]) * scale

    def py(y):
        return baseline - y * scale

    z0, z1 = pz(room["min_z"]), pz(room["max_z"])

    # Floor, back wall, flat low ceiling and the front wall with its doorway gap.
    canvas.line(z0, py(room["floor_y"]), z1, py(room["floor_y"]), GREEN, 6)
    canvas.line(z0, py(room["floor_y"]), z0, py(room["ceiling_y"]), GREEN, 6)
    canvas.line(z0, py(room["ceiling_y"]), z1, py(room["ceiling_y"]), GREEN, 6)
    canvas.line(z1, py(room["floor_y"]), z1, py(room["door_top"]), GREEN_DIM, 3)
    canvas.dashed_line(z1, py(room["floor_y"]), z1, py(room["door_top"]), GREEN, 3, 7, 5)
    canvas.line(z1, py(room["door_top"]), z1, py(room["ceiling_y"]), GREEN, 6)

    # Pillar in elevation, cut off by the low ceiling.
    pillar_top = min(room["pillar_top"], room["ceiling_y"])
    canvas.fill_rect(pz(room["pillar_min_z"]), py(pillar_top),
                     pz(room["pillar_max_z"]), py(room["floor_y"]), GREEN_FILL)
    canvas.line(pz(room["pillar_min_z"]), py(pillar_top),
                pz(room["pillar_max_z"]), py(pillar_top), GREEN, 2)
    canvas.text(pz(room["pillar_max_z"]) + 8, py(pillar_top) + 8, "PILLAR", GREEN, 1)

    canvas.text(z0 + 8, py(room["ceiling_y"]) - 18,
                "LOW CEILING Y = %.0f M" % room["ceiling_y"], GREEN, 1)
    canvas.text(z1 - 78, py(room["door_top"]) + 6, "DOORWAY GAP", MUTED, 1)
    canvas.text(z1 - 72, py(room["floor_y"]) + 12, "FRONT WALL", GREEN, 1)

    cx = pz(camera[2])
    cy = py(camera[1])
    canvas.circle(cx, cy, 5, CYAN)
    canvas.text(cx + 9, cy - 5, "CAMERA", CYAN, 1)

    # Word boxes in elevation looking along X. Front-wall words show as thin vertical
    # bars because their width runs along X; floor words show as thin bars on the floor.
    label_points = []
    for word in words:
        corners = word_corners(word)
        pts = [(pz(p[2]), py(p[1])) for p in corners]
        bx0, by0, bx1, by1 = bbox_of(pts)
        if bx1 - bx0 < 4:
            mid = (bx0 + bx1) / 2
            bx0, bx1 = mid - 2, mid + 2
        if by1 - by0 < 4:
            mid = (by0 + by1) / 2
            by0, by1 = mid - 2, mid + 2
        canvas.fill_rect(bx0, by0, bx1, by1, AMBER)
        canvas.line(bx0, by0, bx1, by0, AMBER_EDGE, 1)
        canvas.line(bx1, by0, bx1, by1, AMBER_EDGE, 1)
        canvas.line(bx1, by1, bx0, by1, AMBER_EDGE, 1)
        canvas.line(bx0, by1, bx0, by0, AMBER_EDGE, 1)
        inside = bx1 - bx0 >= 10 and by1 - by0 >= 10
        if inside:
            lx, ly = (bx0 + bx1) / 2, (by0 + by1) / 2
        else:
            lx = bx1 + 8 if bx1 + 22 < canvas.w else bx0 - 8
            ly = max(112, by0 - 3)
        label_points.append((lx, ly, word["index"], inside))
    for lx, ly, number, inside in label_points:
        draw_index(canvas, lx, ly, number, inside)

    canvas.center_text((pz(room["min_z"]) + pz(room["max_z"])) / 2, baseline - 330,
                       "SIDE VIEW (LOOKING ALONG X)", TEXT, 2)
    canvas.text(pz(room["min_z"]) + 8, baseline + 22,
                "Z = BACK -4 M TO FRONT +9 M; FLOOR Y = 0", MUTED, 1)


def parse_split_result(path):
    data = {}
    with open(path, "r", encoding="utf-8") as handle:
        for raw in handle:
            line = raw.strip()
            if not line.startswith("#"):
                continue
            body = line[1:].strip()
            if ":" not in body:
                continue
            key, value = body.split(":", 1)
            data[key.strip()] = value.strip()
    for key in ["original_width", "left_width", "right_width", "gap", "full_width",
                "left_share", "right_share", "min_share", "cap_height", "word_height",
                "pillar_shadow_left", "pillar_shadow_right", "gap_wall_left", "gap_wall_right"]:
        if key in data:
            data[key] = float(data[key])
    for key in ["word_center", "left_center", "right_center"]:
        if key in data:
            data[key] = parse_triple(data[key])
    return data


def draw_dimension(canvas, x0, x1, y, label, colour, label_colour=TEXT, scale=2):
    canvas.line(x0, y, x1, y, colour, 2)
    canvas.line(x0, y - 8, x0, y + 8, colour, 2)
    canvas.line(x1, y - 8, x1, y + 8, colour, 2)
    canvas.center_text((x0 + x1) / 2, y - 10 - 5 * scale, label, label_colour, scale)


def render_split():
    if not os.path.exists(SPLIT_SRC):
        return
    data = parse_split_result(SPLIT_SRC)
    canvas = Canvas(1500, 1010, BG)

    canvas.text(40, 22, "LIFTOFF LYRICS - SPLIT WORD AROUND THE PILLAR", TEXT, 3)
    line_text = data.get("line", "?")
    left_text = data.get("left_text", "?").upper()
    right_text = data.get("right_text", "?").upper()
    word = data.get("word", "?").upper()
    canvas.text(40, 58,
                ("LINE: %s. THE MIDDLE WORD '%s' SPLITS INTO '%s' + '%s' AROUND THE PILLAR SHADOW."
                 % (line_text.upper(), word, left_text, right_text)), MUTED, 2)

    # Left: the front wall as the camera sees it, with the pillar shadow drawn as a band.
    left = 100
    top = 140
    scale = 210.0
    wall_x0 = 1.0
    wall_x1 = 5.0
    wall_h = 2.3

    def px(x):
        return left + (x - wall_x0) * scale

    def py(y):
        return top + (wall_h - y) * scale

    canvas.center_text((px(wall_x0) + px(wall_x1)) / 2, top - 32,
                       "FRONT WALL RIGHT SEGMENT - VIEW FROM THE CAMERA", TEXT, 2)
    canvas.fill_rect(px(wall_x0), py(wall_h), px(wall_x1), py(0.0), PANEL)
    for gx in [1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0]:
        canvas.line(px(gx), py(0.0), px(gx), py(wall_h), GRID, 1)
    for gy in [0.5, 1.0, 1.5, 2.0]:
        canvas.line(px(wall_x0), py(gy), px(wall_x1), py(gy), GRID, 1)

    canvas.line(px(wall_x0), py(0.0), px(wall_x1), py(0.0), GREEN, 5)
    canvas.line(px(wall_x0), py(wall_h), px(wall_x1), py(wall_h), GREEN, 5)
    canvas.line(px(wall_x0), py(0.0), px(wall_x0), py(wall_h), GREEN, 5)
    canvas.line(px(wall_x1), py(0.0), px(wall_x1), py(wall_h), GREEN, 5)
    canvas.text(px(wall_x0) + 6, py(0.0) + 12, "X = 1 M (DOORWAY EDGE)", GREEN_DIM, 1)
    canvas.text(px(wall_x1) - 74, py(0.0) + 12, "X = 5 M", GREEN_DIM, 1)

    shadow_left = data["pillar_shadow_left"]
    shadow_right = data["pillar_shadow_right"]
    canvas.fill_rect(px(shadow_left), py(wall_h), px(shadow_right), py(0.0), (35, 82, 58))
    x = px(shadow_left) + 4
    while x < px(shadow_right):
        canvas.line(x, py(0.0), x, py(wall_h), GREEN_DIM, 1)
        x += 9
    canvas.line(px(shadow_left), py(wall_h), px(shadow_right), py(wall_h), GREEN, 2)
    canvas.line(px(shadow_left), py(0.0), px(shadow_right), py(0.0), GREEN, 2)
    canvas.center_text((px(shadow_left) + px(shadow_right)) / 2, py(wall_h) + 16,
                       "PILLAR SHADOW", GREEN, 2)
    canvas.center_text((px(shadow_left) + px(shadow_right)) / 2, py(0.0) - 34,
                       "GAP %.3f M" % data["gap"], GREEN, 2)

    word_center = data["word_center"]
    cap = data["cap_height"]
    word_h = data["word_height"]
    piece_top = py(word_center[1] + word_h * 0.5)
    piece_bottom = py(word_center[1] - word_h * 0.5)
    gap_left = data["gap_wall_left"]
    gap_right = data["gap_wall_right"]
    left_x0 = gap_left - data["left_width"]
    right_x1 = gap_right + data["right_width"]

    for x0, x1, label in [(left_x0, gap_left, left_text), (gap_right, right_x1, right_text)]:
        canvas.fill_rect(px(x0), piece_top, px(x1), piece_bottom, AMBER)
        canvas.line(px(x0), piece_top, px(x1), piece_top, AMBER_EDGE, 2)
        canvas.line(px(x1), piece_top, px(x1), piece_bottom, AMBER_EDGE, 2)
        canvas.line(px(x1), piece_bottom, px(x0), piece_bottom, AMBER_EDGE, 2)
        canvas.line(px(x0), piece_bottom, px(x0), piece_top, AMBER_EDGE, 2)
        ts = 16
        while ts > 3 and (canvas.text_width(label, ts) > (px(x1) - px(x0)) - 18 or
                          5 * ts > (piece_bottom - piece_top) - 18):
            ts -= 1
        canvas.center_text((px(x0) + px(x1)) / 2, (piece_top + piece_bottom) / 2 - 2.5 * ts,
                           label, (20, 23, 28), ts)

    # Leader lines and dimension bars below the wall.
    bottom = py(0.0)
    for gx in [left_x0, gap_left, gap_right, right_x1]:
        canvas.dashed_line(px(gx), bottom + 2, px(gx), bottom + 170, MUTED, 1, 5, 5)
    dim_y = bottom + 94
    draw_dimension(canvas, px(left_x0), px(gap_left), dim_y,
                   "%s %.3f M" % (left_text, data["left_width"]), AMBER, AMBER, 2)
    draw_dimension(canvas, px(gap_left), px(gap_right), dim_y,
                   "GAP %.3f M" % data["gap"], GREEN, GREEN, 2)
    draw_dimension(canvas, px(gap_right), px(right_x1), dim_y,
                   "%s %.3f M" % (right_text, data["right_width"]), AMBER, AMBER, 2)
    draw_dimension(canvas, px(left_x0), px(right_x1), dim_y + 58,
                   "FULL SPLIT WIDTH %.3f M = %.3f + %.3f + %.3f" % (
                       data["full_width"], data["left_width"], data["gap"], data["right_width"]),
                   TEXT, TEXT, 2)
    canvas.center_text((px(left_x0) + px(right_x1)) / 2, dim_y + 28,
                       "ORIGINAL WHOLE WORD WIDTH %.3f M (CAP HEIGHT %.3f M)" % (
                           data["original_width"], cap), MUTED, 1)

    # Right: top-down projection from the camera through the pillar to the wall.
    inset_left = 1060
    inset_top = 140
    inset_scale = 44.0
    z_min = -1.5
    x_min = -0.5

    def tx(x):
        return inset_left + (x - x_min) * inset_scale

    def tz(z):
        return inset_top + (z - z_min) * inset_scale

    canvas.center_text(inset_left + 150, inset_top - 32, "TOP-DOWN: PILLAR SHADOW", TEXT, 2)
    canvas.fill_rect(tx(1.0), tz(-1.5), tx(5.0), tz(9.0), PANEL)
    canvas.line(tx(1.0), tz(9.0), tx(5.0), tz(9.0), GREEN, 5)
    canvas.dashed_line(tx(1.0), tz(9.0), tx(-0.5), tz(9.0), GREEN_DIM, 2, 6, 4)
    canvas.text(tx(1.0) + 6, tz(9.0) + 10, "FRONT WALL Z=9 M", GREEN_DIM, 1)

    # Pillar footprint.
    canvas.fill_rect(tx(1.4), tz(5.0), tx(2.1), tz(5.7), GREEN_FILL)
    canvas.line(tx(1.4), tz(5.0), tx(2.1), tz(5.0), GREEN, 2)
    canvas.line(tx(1.4), tz(5.7), tx(2.1), tz(5.7), GREEN, 2)
    canvas.text(tx(2.1) + 8, tz(5.0) - 4, "PILLAR", GREEN, 1)

    # Camera and the two rays that touch the pillar's shadow edges.
    cam_x, cam_y = tx(0.0), tz(-1.5)
    canvas.circle(cam_x, cam_y, 5, CYAN)
    canvas.text(cam_x + 9, cam_y - 5, "CAMERA", CYAN, 1)
    canvas.line(cam_x, cam_y, tx(shadow_left), tz(9.0), MUTED, 1)
    canvas.line(cam_x, cam_y, tx(shadow_right), tz(9.0), MUTED, 1)
    canvas.line(tx(shadow_left), tz(9.0), tx(shadow_right), tz(9.0), AMBER, 6)
    canvas.text(tx(shadow_left) - 44, tz(9.0) - 24, "GAP", AMBER, 2)
    canvas.circle(tx(word_center[0]), tz(9.0), 3, CYAN)
    canvas.text(tx(word_center[0]) - 34, tz(9.0) - 42, "'%s'" % word, CYAN, 1)

    # Footer: the numbers the checks print.
    canvas.line(40, 812, canvas.w - 40, 812, GRID, 1)
    canvas.text(40, 828, "SPLIT CHECK", TEXT, 2)
    footer = [
        ("RESULT: SPLIT  |  %s %.3f M (%.1f%%)  +  GAP %.3f M  +  %s %.3f M (%.1f%%)  =  %.3f M"
         % (left_text, data["left_width"], data["left_share"] * 100.0, data["gap"],
            right_text, data["right_width"], data["right_share"] * 100.0, data["full_width"]), AMBER),
        ("GAP WALL X: %.3f TO %.3f M  |  PILLAR SHADOW X: %.3f TO %.3f M  |  BOTH PIECES STAY ON Z=9 M, Y=%.3f M"
         % (gap_left, gap_right, shadow_left, shadow_right, word_center[1]), GREEN),
        ("REQUIRED MINIMUM: %.0f%% EACH PIECE  |  LETTERS KEEP ORDER: %s + %s = %s"
         % (data["min_share"] * 100.0, left_text, right_text, word), MUTED),
        ("REFUSED CASE: '%s' AT THE SAME SPOT -> %s (NO CUT GIVES TWO 30%% PIECES); PICK ANOTHER SPOT"
         % (data.get("refused_word", "?").upper(), data.get("refused_reason", "?").upper()), MUTED),
    ]
    for i, (line, colour) in enumerate(footer):
        scale_text = 2 if len(line) <= 105 else 1
        canvas.text(40, 858 + i * 26, line, colour, scale_text)

    canvas.write_png(SPLIT_OUT)
    print("wrote", os.path.relpath(SPLIT_OUT, ROOT), canvas.w, "x", canvas.h)


def render_song(path, per_word):
    words, skipped, meta, room, camera = parse_result(SRC)
    rows = max(1, (max(1, len(words) + len(skipped)) + 2) // 3)
    height = 1040 + max(0, rows - 7) * 18
    canvas = Canvas(1500, height, BG)

    if per_word:
        canvas.text(40, 22, "LIFTOFF LYRICS - PER-WORD PLACEMENT AROUND THE ROOM", TEXT, 3)
        subtitle = ("%s LINES, %s PLACED, %s SKIPPED. EACH WORD IS TESTED AND SCORED ON ITS OWN; "
                    "GREEN = ROOM, AMBER = WORD BOXES."
                    % (meta.get("lines", "?"), meta.get("words", str(len(words))),
                       meta.get("skipped", str(len(skipped)))))
    else:
        canvas.text(40, 22, "LIFTOFF LYRICS - OFFLINE SONG LAYOUT", TEXT, 3)
        subtitle = ("%s LINES, %s PLACED, %s SKIPPED IN THE FAKE ROOM. "
                    "GREEN = ROOM, AMBER = WORD BOXES."
                    % (meta.get("lines", "?"), meta.get("words", str(len(words))),
                       meta.get("skipped", str(len(skipped)))))
    canvas.text(40, 58, subtitle, MUTED, 2)

    top_scale = 50.0
    draw_top(canvas, words, room, camera, 80, 132, top_scale)

    side_scale = 50.0
    side_left = 700
    baseline = 430
    draw_side(canvas, words, room, camera, side_left, baseline, side_scale)

    # Legend below the views: one compact line per word, best scores shown.
    canvas.line(40, 812, canvas.w - 40, 812, GRID, 1)
    canvas.text(40, 826, "WORDS PLACED ONE BY ONE (INDEX, WORD, TIME, SURFACE, SCORE C/S/E)",
                TEXT, 2)
    col_width = 480
    for i, word in enumerate(words):
        col = i // 7
        row = i % 7
        x = 40 + col * col_width
        y = 848 + row * 18
        text = ("%d %s  T=%.2f  %s  %.3f (%.2f/%.2f/%.2f)"
                % (word["index"], word["text"], word["time"], word["surface"],
                   word["score"], word["clear"], word["square"], word["eye"]))
        canvas.text(x, y, text, TEXT, 1)

    skip_y = 848 + 7 * 18 + 6
    for i, item in enumerate(skipped):
        line = ("SKIPPED: %s  T=%.2f  LINE %d  -  %s"
                % (item["text"], item["time"], item["line"], item["reason"]))
        canvas.text(40, skip_y + i * 18, line, AMBER, 1)

    meta_y = skip_y + max(1, len(skipped)) * 18 + 6
    meta_line = ("WINDOW %s: MAX VISIBLE %s; FADES %s, WINDOW DISPOSES %s, END DISPOSES %s; "
                 "CANDIDATES SCORED %s; BEST SCORE CHECKS %s." % (
                     meta.get("window_limit", "?"), meta.get("max_visible", "?").split(" ")[0],
                     meta.get("window_fades", "?"), meta.get("window_disposes", "?"),
                     meta.get("end_disposes", "?"),
                     str(meta.get("clearance", "?")).split(" ")[0],
                     str(meta.get("best_checks", "?")).split(" ")[0]))
    canvas.text(40, meta_y, meta_line, MUTED, 2 if len(meta_line) <= 110 else 1)

    canvas.write_png(path)
    print("wrote", os.path.relpath(path, ROOT), canvas.w, "x", canvas.h,
          "with", len(words), "placed and", len(skipped), "skipped")


def main():
    render_song(OUT, False)
    render_song(PERWORD_OUT, True)


if __name__ == "__main__":
    main()
    render_split()
