#!/usr/bin/env python3
"""Rift Survivors pixel-art texture generator.

Deterministic, crisp pixel art (no anti-aliasing, no dithering, no blur) for the
six textures in the asset manifest.  Uses Pillow when available and falls back
to a pure-stdlib zlib PNG writer otherwise.

Output goes to Resources (runtime loading, "Art/Textures/<name>") and to the
Art folder for the manifest.

Usage:
    python Tools/AssetGen/generate_textures.py
"""

from __future__ import annotations

import math
import os
import random
import struct
import zlib

try:
    from PIL import Image
    HAVE_PIL = True
except ImportError:  # pragma: no cover - exercised on machines without Pillow
    Image = None
    HAVE_PIL = False

# Allow forcing the stdlib fallback so it can be tested where Pillow exists.
if os.environ.get("RIFT_TEX_NO_PIL") == "1":
    HAVE_PIL = False

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES_TEXTURES = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Art", "Textures")
ART_TEXTURES = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Art", "Textures")

REQUIRED = ["tex_grass", "tex_desert", "tex_stone", "tex_wood",
            "tex_palette_atlas", "tex_portal_swirl"]


# ------------------------------------------------------------------- raster

class Canvas:
    """Tiny RGBA raster shared by the Pillow and fallback writers."""

    def __init__(self, width, height, fill=(0, 0, 0, 0)):
        self.width = width
        self.height = height
        self.data = bytearray(bytes(fill) * (width * height))

    def set(self, x, y, color):
        if 0 <= x < self.width and 0 <= y < self.height:
            if len(color) == 3:
                color = (color[0], color[1], color[2], 255)
            i = (y * self.width + x) * 4
            self.data[i:i + 4] = bytes(color)

    def set_wrap(self, x, y, color):
        self.set(x % self.width, y % self.height, color)

    def rect(self, x, y, w, h, color):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.set(xx, yy, color)

    def rect_wrap(self, x, y, w, h, color):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.set_wrap(xx, yy, color)

    def save(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        if HAVE_PIL:
            image = Image.frombytes("RGBA", (self.width, self.height), bytes(self.data))
            image.save(path, optimize=False)
        else:
            write_png_fallback(self.width, self.height, self.data, path)
        return path


def write_png_fallback(width, height, rgba, path):
    """Minimal RGBA PNG encoder: filter 0 per row, zlib compression."""
    if len(rgba) != width * height * 4:
        raise ValueError("RGBA buffer is %d bytes, expected %d"
                         % (len(rgba), width * height * 4))
    stride = width * 4
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        raw += rgba[y * stride:(y + 1) * stride]

    def chunk(tag, payload):
        body = tag + payload
        return (struct.pack(">I", len(payload)) + body
                + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF))

    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    blob = (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", header)
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
            + chunk(b"IEND", b""))
    with open(path, "wb") as handle:
        handle.write(blob)


# ------------------------------------------------------------------ palettes

GRASS = [(24, 52, 16), (31, 68, 21), (44, 94, 30), (58, 122, 38),
         (79, 156, 48), (108, 194, 64)]
DESERT = [(138, 101, 48), (168, 127, 63), (201, 164, 92), (224, 192, 122),
          (242, 221, 160)]
STONE = [(58, 62, 68), (69, 74, 80), (90, 95, 102), (110, 116, 124),
         (127, 134, 142), (45, 48, 53)]
WOOD = [(58, 36, 18), (74, 46, 22), (90, 56, 27), (107, 68, 34),
        (125, 82, 42), (46, 28, 14)]


# ---------------------------------------------------------------- textures

def tex_grass():
    """Mottled turf with blocky blades and dark patches."""
    rng = random.Random(7)
    c = Canvas(64, 64)
    for y in range(0, 64, 2):
        for x in range(0, 64, 2):
            c.rect(x, y, 2, 2, rng.choice(GRASS[:3]))
    for _ in range(110):                              # blades
        x, y = rng.randrange(64), rng.randrange(64)
        color = rng.choice(GRASS[2:5])
        for k in range(rng.choice([1, 2, 2, 3, 4])):
            c.set_wrap(x, y - k, color)
    for _ in range(20):                               # dark patches
        c.rect_wrap(rng.randrange(64), rng.randrange(64), rng.choice([2, 3]), 2, GRASS[0])
    for _ in range(10):                               # highlight tufts
        c.rect_wrap(rng.randrange(64), rng.randrange(64), 2, 1, GRASS[5])
    return c


def tex_desert():
    """Sand with wavy dune ripples, grit and tiny rocks."""
    rng = random.Random(11)
    c = Canvas(64, 64)
    for y in range(0, 64, 2):
        for x in range(0, 64, 2):
            c.rect(x, y, 2, 2, rng.choice(DESERT[:3]))
    for y in range(0, 64, 8):                         # ripples
        phase = rng.choice([0, 1, 2])
        for x in range(64):
            wave = int(round(2.0 * math.sin((x + phase * 4) * math.pi / 16.0)))
            yy = y + wave
            c.set_wrap(x, yy, DESERT[1])
            c.set_wrap(x, yy + 1, DESERT[3])
    for _ in range(70):                               # grit
        x, y = rng.randrange(64), rng.randrange(64)
        c.set_wrap(x, y, rng.choice([DESERT[0], DESERT[2], DESERT[4]]))
    for _ in range(8):                                # pebbles
        c.rect_wrap(rng.randrange(64), rng.randrange(64), 2, 2, DESERT[0])
    return c


def tex_stone():
    """Offset brick wall with mortar seams, speckle and cracks."""
    rng = random.Random(3)
    c = Canvas(64, 64)
    c.rect(0, 0, 64, 64, STONE[0])                    # mortar background
    for row in range(8):                              # rows of 8px bricks
        y = row * 8
        offset = 8 if row % 2 else 0
        for col in range(-1, 5):
            x = col * 16 + offset
            base = rng.choice(STONE[1:5])
            c.rect_wrap(x + 1, y + 1, 14, 6, base)
            c.rect_wrap(x + 1, y + 1, 14, 1, STONE[4])   # top light
            c.rect_wrap(x + 1, y + 6, 14, 1, STONE[0])   # bottom shade
    for _ in range(60):                               # speckle
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(STONE))
    for _ in range(4):                                # cracks
        x, y = rng.randrange(64), rng.randrange(64)
        for _ in range(rng.choice([3, 4, 6])):
            c.set_wrap(x, y, STONE[5])
            x += rng.choice([-1, 1, 0])
            y += rng.choice([0, 1, 1])
    return c


def tex_wood():
    """Horizontal planks with wavy grain and knots."""
    rng = random.Random(5)
    c = Canvas(64, 64)
    for plank in range(4):
        y0 = plank * 16
        base = rng.choice(WOOD[2:5])
        c.rect(0, y0, 64, 16, base)
        c.rect(0, y0, 64, 1, WOOD[0])                 # seam
        for _ in range(3):                            # grain lines
            gy = y0 + rng.randrange(2, 15)
            amp = rng.choice([0, 1, 2])
            for x in range(64):
                yy = gy + int(round(amp * math.sin(x * math.pi / 16.0)))
                c.set(x, yy, rng.choice([WOOD[1], WOOD[3]]))
        if rng.random() < 0.7:                        # knot
            kx, ky = rng.randrange(6, 58), y0 + rng.randrange(4, 12)
            c.rect(kx, ky, 3, 2, WOOD[1])
            c.set(kx + 1, ky, WOOD[0])
            c.set(kx, ky + 1, WOOD[3])
        c.rect(0, y0 + 14, 64, 1, WOOD[1])            # lower plank shade
    for _ in range(40):                              # nail speckle
        c.set(rng.randrange(64), rng.randrange(64), WOOD[0])
    return c


def _hsv(h, s, v):
    """h in [0,1), s/v in [0,1] -> 8-bit RGB."""
    i = int(h * 6.0)
    f = h * 6.0 - i
    p, q, t = v * (1 - s), v * (1 - s * f), v * (1 - s * (1 - f))
    r, g, b = [(v, t, p), (q, v, p), (p, v, t),
               (p, q, v), (t, p, v), (v, p, q)][i % 6]
    return (int(r * 255), int(g * 255), int(b * 255), 255)


def tex_palette_atlas():
    """128x128 atlas of 16x16 swatches: game roles on row 0, HSV ramp below."""
    c = Canvas(128, 128)
    roles = [(26, 242, 255), (255, 38, 191), (140, 255, 51), (255, 179, 26),
             (166, 77, 255), (255, 51, 64), (3, 4, 11), (17, 19, 33),
             (230, 230, 240), (10, 10, 14), (255, 214, 170), (192, 199, 210),
             (255, 205, 60), (107, 68, 34), (79, 156, 48), (120, 60, 20)]
    for col, rgb in enumerate(roles):
        c.rect(col * 8, 0, 8, 8, rgb + (255,))
    for row in range(1, 16):
        band = row - 1
        saturation = 0.35 + 0.65 * ((band % 8) / 7.0)
        value = 0.45 + 0.55 * ((band // 8) / 1.0 if band < 8 else 1.0)
        if band >= 8:
            saturation = 0.20 + 0.30 * ((band % 8) / 7.0)
        for col in range(16):
            rgb = _hsv(col / 16.0, saturation, min(1.0, value))
            c.rect(col * 8, row * 8, 8, 8, rgb)
    return c


def tex_portal_swirl():
    """128x128 spiral of hard-edged portal bands with a bright core."""
    colors = [(10, 8, 24), (40, 18, 70), (88, 32, 140), (166, 77, 255),
              (26, 242, 255), (255, 38, 191), (220, 250, 255)]
    c = Canvas(128, 128, fill=colors[0])
    cx = cy = 63.5
    for y in range(128):
        for x in range(128):
            dx, dy = x - cx, y - cy
            r = math.hypot(dx, dy)
            if r > 62.0:
                c.set(x, y, colors[0])
                continue
            if r < 5.0:
                c.set(x, y, colors[6])
                continue
            angle = math.atan2(dy, dx) + math.pi          # 0..2pi
            band = int(r / 4.0) + int(angle / (math.pi / 5.0))
            c.set(x, y, colors[band % 5 + 1] if r > 10 else colors[6])
    return c


TEXTURES = [
    ("tex_grass", tex_grass),
    ("tex_desert", tex_desert),
    ("tex_stone", tex_stone),
    ("tex_wood", tex_wood),
    ("tex_palette_atlas", tex_palette_atlas),
    ("tex_portal_swirl", tex_portal_swirl),
]


# --------------------------------------------------------------------- main

def main():
    names = [name for name, _ in TEXTURES]
    if names != REQUIRED:
        raise SystemExit("texture name mismatch: %s != %s" % (names, REQUIRED))
    print("[textures] writer: %s" % ("Pillow" if HAVE_PIL else "stdlib zlib PNG fallback"))
    total = 0
    for name, factory in TEXTURES:
        canvas = factory()
        for directory in (RES_TEXTURES, ART_TEXTURES):
            path = canvas.save(os.path.join(directory, name + ".png"))
            if directory == RES_TEXTURES:
                size = os.path.getsize(path)
                total += size
                print("%-20s %3dx%-3d %6d bytes -> %s"
                      % (name, canvas.width, canvas.height, size, path))
    print("[textures] done: %d textures, %.1f KiB per copy" % (len(TEXTURES), total / 1024.0))
    print("[textures] skipped: none")


if __name__ == "__main__":
    main()
