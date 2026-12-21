#!/usr/bin/env python3
"""Offline preview renders of the sign styles, painted from the real geometry.

Geometry and textures come from testout/sign-render-data.bin, written by
tools/SignRender (which calls the shipping LiftoffLyrics.Core SignGeometry.Build
and FontWordBuilder.Build for the Neon font word). This script only paints:
orthographic camera, one fixed light for every style, flat shading and edges.
It uses only the Python standard library (no PIL, no numpy).

    dotnet run --project tools/SignRender -c Release
    python3 tools/render-sign-styles.py
"""
import math
import os
import struct
import zlib

DATA = "testout/sign-render-data.bin"
OUT = "docs/renders"
PW, PH = 1200, 300          # one panel
CW, CH = 860, 216           # one panel in the contact sheet
STYLES = ["Neon", "Rooftop", "Industrial", "Marquee", "Bracket", "Painted"]
TEXTS = [("hello", "HELLO WORLD"), ("long", "Flying through the night")]
VIEWS = [("front", 0.0, 0.0), ("45", 42.0, 16.0)]

# Base colours per style and part. The light and the camera do not change per style.
PALETTE = {
    "Neon": {"lit": (255, 138, 61), "glass": (246, 142, 84), "metal": (22, 24, 28),
             "paint": (40, 42, 46), "detail": (30, 30, 32), "glassAlpha": 0.3},
    "Rooftop": {"lit": (255, 224, 170), "metal": (172, 178, 186), "paint": (36, 98, 68),
                "detail": (118, 62, 38), "glassAlpha": 0.0},
    "Industrial": {"lit": (255, 236, 196), "metal": (190, 194, 200), "paint": (26, 46, 96),
                   "detail": (14, 16, 20), "glassAlpha": 0.0},
    "Marquee": {"lit": (255, 226, 166), "metal": (184, 168, 132), "paint": (142, 30, 26),
                "detail": (120, 66, 40), "glassAlpha": 0.0},
    "Bracket": {"lit": (255, 232, 190), "metal": (168, 172, 178), "paint": (46, 54, 60),
                "detail": (40, 34, 30), "glass": (150, 198, 232), "glassAlpha": 0.28},
    "Painted": {"lit": (245, 244, 238), "metal": (170, 172, 176), "paint": (255, 255, 255),
                "detail": (120, 76, 48), "glassAlpha": 0.0},
}
TEXTURE_FOR = {"metal": "Steel", "paint": "Paint", "detail": "Rust", "lit": "Face"}
LIGHT = (-0.36, 0.56, 0.76)
LIGHT_N = math.sqrt(sum(c * c for c in LIGHT))
LIGHT = tuple(c / LIGHT_N for c in LIGHT)
AMBIENT = 0.34
DIFFUSE = 0.78

# Small 3x5 bitmap font for labels.
FONT = {
    "A": ["010", "101", "111", "101", "101"], "B": ["110", "101", "110", "101", "110"],
    "C": ["011", "100", "100", "100", "011"], "D": ["110", "101", "101", "101", "110"],
    "E": ["111", "100", "110", "100", "111"], "F": ["111", "100", "110", "100", "100"],
    "G": ["011", "100", "101", "101", "011"], "H": ["101", "101", "111", "101", "101"],
    "I": ["111", "010", "010", "010", "111"], "J": ["001", "001", "001", "101", "010"],
    "K": ["101", "101", "110", "101", "101"], "L": ["100", "100", "100", "100", "111"],
    "M": ["101", "111", "111", "101", "101"], "N": ["110", "101", "101", "101", "101"],
    "O": ["010", "101", "101", "101", "010"], "P": ["110", "101", "110", "100", "100"],
    "Q": ["010", "101", "101", "111", "011"], "R": ["110", "101", "110", "101", "101"],
    "S": ["011", "100", "010", "001", "110"], "T": ["111", "010", "010", "010", "010"],
    "U": ["101", "101", "101", "101", "111"], "V": ["101", "101", "101", "101", "010"],
    "W": ["101", "101", "111", "111", "101"], "X": ["101", "101", "010", "101", "101"],
    "Y": ["101", "101", "010", "010", "010"], "Z": ["111", "001", "010", "100", "111"],
    "0": ["111", "101", "101", "101", "111"], "1": ["010", "110", "010", "010", "111"],
    "2": ["110", "001", "010", "100", "111"], "3": ["110", "001", "010", "001", "110"],
    "4": ["101", "101", "111", "001", "001"], "5": ["111", "100", "110", "001", "110"],
    "6": ["011", "100", "111", "101", "111"], "7": ["111", "001", "010", "010", "010"],
    "8": ["111", "101", "111", "101", "111"], "9": ["111", "101", "111", "001", "110"],
    "-": ["000", "000", "111", "000", "000"], " ": ["000", "000", "000", "000", "000"],
    "(": ["010", "100", "100", "100", "010"], ")": ["010", "001", "001", "001", "010"],
    ":": ["000", "010", "000", "010", "000"], "/": ["001", "001", "010", "100", "100"],
    "D": ["110", "101", "101", "101", "110"],
}


def read_data(path):
    with open(path, "rb") as f:
        blob = f.read()
    pos = 0

    def take(fmt):
        nonlocal pos
        size = struct.calcsize(fmt)
        value = struct.unpack_from(fmt, blob, pos)
        pos += size
        return value if len(value) > 1 else value[0]

    def take_str():
        nonlocal pos
        # BinaryWriter string: 7-bit encoded length prefix, then UTF-8 bytes.
        size = 0
        shift = 0
        while True:
            b = blob[pos]
            pos += 1
            size |= (b & 0x7f) << shift
            if b < 0x80:
                break
            shift += 7
        text = blob[pos:pos + size].decode("utf-8")
        pos += size
        return text

    version = take("<i")
    assert version == 1, version
    textures = {}
    for _ in range(take("<i")):
        name = take_str()
        size = take("<i")
        pixels = blob[pos:pos + size * size * 4]
        pos += size * size * 4
        textures[name.lower()] = (size, pixels)
    items = []
    for _ in range(take("<i")):
        style = take_str()
        key = take_str()
        label = take_str()
        width = take("<d")
        height = take("<d")
        parts = []
        for _ in range(take("<i")):
            part = take_str()
            count = take("<i")
            tris = []
            for _ in range(count):
                values = struct.unpack_from("<20f", blob, pos)
                pos += 80
                tris.append(values)
            parts.append((part, tris))
        items.append({"style": style, "key": key, "label": label, "width": width,
                      "height": height, "parts": parts})
    return textures, items


def texel(textures, name, u, v, cx, cy, cz):
    entry = textures.get(name.lower()) if name else None
    if entry is None:
        return 190, 190, 190
    size, pixels = entry
    iu = int((u * 1.0) % 1.0 * size) % size
    iv = int((v * 1.0) % 1.0 * size) % size
    o = (iv * size + iu) * 4
    return pixels[o], pixels[o + 1], pixels[o + 2]


def transform(x, y, z, yaw, pitch):
    ya = math.radians(yaw)
    pa = math.radians(pitch)
    # Yaw around Y: positive turns the right side toward the viewer.
    xv = x * math.cos(ya) - z * math.sin(ya)
    zv = x * math.sin(ya) + z * math.cos(ya)
    # Pitch down: camera looks slightly down at the sign.
    yv = y * math.cos(pa) - zv * math.sin(pa)
    zw = y * math.sin(pa) + zv * math.cos(pa)
    return xv, yv, zw


class Canvas:
    def __init__(self, w, h, bg):
        self.w = w
        self.h = h
        self.r = bytearray([bg[0]]) * (w * h)
        self.g = bytearray([bg[1]]) * (w * h)
        self.b = bytearray([bg[2]]) * (w * h)

    def span(self, y, x0, x1, col):
        if y < 0 or y >= self.h:
            return
        if x0 < 0:
            x0 = 0
        if x1 > self.w:
            x1 = self.w
        n = x1 - x0
        if n <= 0:
            return
        o = y * self.w + x0
        self.r[o:o + n] = bytes([col[0]]) * n
        self.g[o:o + n] = bytes([col[1]]) * n
        self.b[o:o + n] = bytes([col[2]]) * n

    def line(self, x0, y0, x1, y1, col):
        dx = abs(x1 - x0)
        dy = abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx - dy
        w = self.w
        h = self.h
        r, g, b = self.r, self.g, self.b
        while True:
            if 0 <= x0 < w and 0 <= y0 < h:
                o = y0 * w + x0
                r[o] = col[0]
                g[o] = col[1]
                b[o] = col[2]
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 > -dy:
                err -= dy
                x0 += sx
            if e2 < dx:
                err += dx
                y0 += sy

    def text(self, x, y, text, col, scale=3):
        for ch in text.upper():
            glyph = FONT.get(ch, FONT[" "])
            for row, bits in enumerate(glyph):
                for col_i, bit in enumerate(bits):
                    if bit == "1":
                        for yy in range(scale):
                            for xx in range(scale):
                                px = x + col_i * scale + xx
                                py = y + row * scale + yy
                                if 0 <= px < self.w and 0 <= py < self.h:
                                    o = py * self.w + px
                                    self.r[o] = col[0]
                                    self.g[o] = col[1]
                                    self.b[o] = col[2]
            x += 4 * scale
        return x

    def blit(self, other, ox, oy):
        w, h = other.w, other.h
        for y in range(h):
            ty = oy + y
            if ty < 0 or ty >= self.h:
                continue
            sx0 = max(0, -ox)
            sx1 = min(w, self.w - ox)
            if sx1 <= sx0:
                continue
            so = y * w + sx0
            do = ty * self.w + ox + sx0
            n = sx1 - sx0
            self.r[do:do + n] = other.r[so:so + n]
            self.g[do:do + n] = other.g[so:so + n]
            self.b[do:do + n] = other.b[so:so + n]

    def save(self, path):
        w, h = self.w, self.h
        raw = bytearray()
        for y in range(h):
            raw.append(0)
            o = y * w
            row = bytearray(w * 3)
            row[0::3] = self.r[o:o + w]
            row[1::3] = self.g[o:o + w]
            row[2::3] = self.b[o:o + w]
            raw += row

        def chunk(tag, data):
            return (struct.pack(">I", len(data)) + tag + data +
                    struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff))

        png = b"\x89PNG\r\n\x1a\n"
        png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
        png += chunk(b"IDAT", zlib.compress(bytes(raw), 6))
        png += chunk(b"IEND", b"")
        with open(path, "wb") as f:
            f.write(png)


def collect_tris(item, textures, yaw, pitch):
    style = item["style"]
    palette = PALETTE[style]
    out = []
    for part, tris in item["parts"]:
        if part == "halo":
            continue  # glow plane: not real geometry, not painted
        if part == "glass" and palette.get("glassAlpha", 0.0) == 0.0:
            continue
        if part == "shadow":
            continue
        base = palette.get(part)
        if base is None:
            base = (128, 128, 128)
        tex_name = TEXTURE_FOR.get(part)
        for values in tris:
            pts = []
            for k in range(3):
                x, y, z, nx, ny, nz = values[k * 6:k * 6 + 6]
                pts.append(transform(x, y, z, yaw, pitch))
            u, v = values[18], values[19]
            p0, p1, p2 = pts
            ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
            vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
            fx = uy * vz - uz * vy
            fy = uz * vx - ux * vz
            fz = ux * vy - uy * vx
            fl = math.sqrt(fx * fx + fy * fy + fz * fz)
            if fl < 1e-12:
                continue
            fx, fy, fz = fx / fl, fy / fl, fz / fl
            if part == "lit":
                shade = 0.94
            elif part == "glass" and style == "Neon":
                # The glass shell is lit by the gas inside it: paint it as a warm tube body so
                # the angle view shows the full round tube, not only the bright core.
                shade = 0.84
            else:
                d = abs(fx * LIGHT[0] + fy * LIGHT[1] + fz * LIGHT[2])
                shade = AMBIENT + DIFFUSE * d
            if part == "paint" and style == "Painted":
                tex_name = "WornBlue"
            if tex_name is not None and part != "lit":
                tr, tg, tb = texel(textures, tex_name, u, v, *p0)
            elif part == "lit" and style != "Neon":
                tr, tg, tb = texel(textures, "Face", u, v, *p0)
            else:
                tr, tg, tb = (200, 200, 200)
            fr = min(1.25, tr / 195.0)
            fg = min(1.25, tg / 195.0)
            fb = min(1.25, tb / 195.0)
            col = (max(0, min(255, int(base[0] * fr * shade))),
                   max(0, min(255, int(base[1] * fg * shade))),
                   max(0, min(255, int(base[2] * fb * shade))))
            # Painter's key: the farthest vertex, so a long backing plate is always
            # painted before the smaller letter parts in front of it.
            depth = min(p0[2], p1[2], p2[2])
            out.append((depth, pts, col, (fx, fy, fz), part))
    if style == "Rooftop":
        # 1.161.1: show the roof floor under the standing sign so the feet and base plates
        # can be seen sitting flat on it. Painted first (very low depth), behind every part.
        w = item["width"]
        x0, x1 = -0.25, w + 0.25
        z0, z1 = -0.30, 0.40
        corners = [
            transform(x0, 0.0, z0, yaw, pitch),
            transform(x1, 0.0, z0, yaw, pitch),
            transform(x1, 0.0, z1, yaw, pitch),
            transform(x0, 0.0, z1, yaw, pitch),
        ]
        floor_col = (118, 122, 128)
        for tri, shade in (((0, 1, 2), 0.92), ((0, 2, 3), 1.0)):
            pts = [corners[i] for i in tri]
            col = tuple(max(0, min(255, int(c * shade))) for c in floor_col)
            out.append((-1e6, pts, col, (0.0, 1.0, 0.0), "floor"))
    return out


def fill_tri(canvas, sx0, sy0, sx1, sy1, sx2, sy2, col):
    if sy0 > sy1:
        sx0, sy0, sx1, sy1 = sx1, sy1, sx0, sy0
    if sy1 > sy2:
        sx1, sy1, sx2, sy2 = sx2, sy2, sx1, sy1
    if sy0 > sy1:
        sx0, sy0, sx1, sy1 = sx1, sy1, sx0, sy0
    ymin = max(0, int(math.floor(sy0 + 0.5)))
    ymax = min(canvas.h - 1, int(math.ceil(sy2 - 0.5)))
    if ymax < ymin:
        return
    span_h = sy2 - sy0
    if span_h < 1e-9:
        return
    for y in range(ymin, ymax + 1):
        yc = y + 0.5
        if yc < sy0 or yc > sy2:
            continue
        xa = sx0 + (sx2 - sx0) * ((yc - sy0) / span_h)
        if yc < sy1:
            h = sy1 - sy0
            xb = sx0 + (sx1 - sx0) * ((yc - sy0) / h) if h > 1e-9 else sx1
        else:
            h = sy2 - sy1
            xb = sx1 + (sx2 - sx1) * ((yc - sy1) / h) if h > 1e-9 else sx2
        if xa > xb:
            xa, xb = xb, xa
        canvas.span(y, int(round(xa)), int(round(xb)), col)


def render_panel(item, textures, key, view, yaw, pitch, scale, ox, oy, w, h, mode):
    bg = (244, 245, 247) if mode == "wire" else (28, 30, 34)
    canvas = Canvas(w, h, bg)
    tris = collect_tris(item, textures, yaw, pitch)
    tris.sort(key=lambda t: t[0])
    cx = w * 0.5 + ox
    cy = h * 0.5 + oy
    if mode == "shaded":
        for depth, pts, col, normal, part in tris:
            s = [(cx + p[0] * scale, cy - p[1] * scale) for p in pts]
            if (s[0][1] > h + 2 and s[1][1] > h + 2 and s[2][1] > h + 2):
                continue
            fill_tri(canvas, s[0][0], s[0][1], s[1][0], s[1][1], s[2][0], s[2][1], col)
    else:
        style = item["style"]
        edge = (214, 92, 36) if style == "Neon" else (32, 36, 44)
        edge_light = (255, 148, 84) if style == "Neon" else (150, 158, 170)
        drawn = set()
        for depth, pts, col, normal, part in tris:
            if part == "floor":
                continue
            if normal[2] <= 0.02:
                continue
            s = [(int(round(cx + p[0] * scale)), int(round(cy - p[1] * scale))) for p in pts]
            for a, b in ((0, 1), (1, 2), (2, 0)):
                pa, pb = s[a], s[b]
                k = (pa, pb) if pa <= pb else (pb, pa)
                if k in drawn:
                    continue
                drawn.add(k)
                canvas.line(pa[0], pa[1], pb[0], pb[1], edge if depth > 0.0 else edge_light)
    return canvas


def bounds_for(items, key, yaw, pitch, style_filter=None):
    xmin = ymin = 1e9
    xmax = ymax = -1e9
    for item in items:
        if item["key"] != key:
            continue
        if style_filter is not None and item["style"] != style_filter:
            continue
        for part, tris in item["parts"]:
            if part in ("halo", "shadow"):
                continue
            for v in tris:
                for k in range(3):
                    x, y, z = v[k * 6:k * 6 + 3]
                    xv, yv, zv = transform(x, y, z, yaw, pitch)
                    if xv < xmin:
                        xmin = xv
                    if xv > xmax:
                        xmax = xv
                    if yv < ymin:
                        ymin = yv
                    if yv > ymax:
                        ymax = yv
    return xmin, ymin, xmax, ymax


def main():
    textures, items = read_data(DATA)
    os.makedirs(OUT, exist_ok=True)
    # One framing per text and view, shared by all five styles so they compare fairly.
    framing = {}
    for key, _ in TEXTS:
        for view, yaw, pitch in VIEWS:
            bounds = bounds_for(items, key, yaw, pitch)
            framing[(key, view)] = bounds

    for item in items:
        for view, yaw, pitch in VIEWS:
            xmin, ymin, xmax, ymax = framing[(item["key"], view)]
            bw = xmax - xmin
            bh = ymax - ymin
            scale = min((PW - 60) / bw, (PH - 50) / bh)
            ox = -((xmin + xmax) * 0.5) * scale
            oy = ((ymin + ymax) * 0.5) * scale
            for mode in ("shaded", "wire"):
                panel = render_panel(item, textures, item["key"], view, yaw, pitch, scale, ox, oy,
                                     PW, PH, mode)
                panel.text(14, 12, item["style"] + "  " + view + " DEG", (236, 238, 242) if mode == "shaded" else (40, 44, 52), 3)
                path = os.path.join(OUT, "%s-%s-%s-%s.png" % (
                    item["style"].lower(), item["key"], view, mode))
                panel.save(path)
        print("rendered", item["style"], item["key"])

    # Contact sheets: 5 style rows x 2 views per mode and text.
    for key, label in TEXTS:
        for mode in ("shaded", "wire"):
            bg = (22, 24, 28) if mode == "shaded" else (236, 238, 242)
            sheet = Canvas(CW * 2, (CH + 26) * len(STYLES) + 10, bg)
            sheet.text(18, 6, "HELLO WORLD" if key == "hello" else "FLYING THROUGH THE NIGHT",
                       (236, 238, 242) if mode == "shaded" else (30, 34, 40), 3)
            sheet.text(CW + 18, 6, "FRONT" if True else "", (236, 238, 242) if mode == "shaded" else (30, 34, 40), 3)
            for row, style in enumerate(STYLES):
                item = next(i for i in items if i["style"] == style and i["key"] == key)
                y = 30 + row * (CH + 26)
                for col, (view, yaw, pitch) in enumerate(VIEWS):
                    xmin, ymin, xmax, ymax = framing[(key, view)]
                    bw = xmax - xmin
                    bh = ymax - ymin
                    scale = min((CW - 40) / bw, (CH - 34) / bh)
                    ox = -((xmin + xmax) * 0.5) * scale
                    oy = ((ymin + ymax) * 0.5) * scale
                    panel = render_panel(item, textures, key, view, yaw, pitch, scale, ox, oy,
                                         CW, CH, mode)
                    sheet.blit(panel, col * CW, y)
                    sheet.text(col * CW + 12, y + 8, style + " " + view + " DEG",
                               (236, 238, 242) if mode == "shaded" else (50, 54, 62), 2)
            path = os.path.join(OUT, "compare-%s-%s.png" % (key, mode))
            sheet.save(path)
            print("wrote", path)


if __name__ == "__main__":
    main()
