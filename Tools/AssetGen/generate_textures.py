#!/usr/bin/env python3
"""Rift Survivors pixel-art texture generator.

Deterministic, crisp pixel art (no anti-aliasing, no dithering, no blur) with a
vibrant, high-contrast palette.  Uses Pillow when available and falls back to a
pure-stdlib zlib PNG writer otherwise.

Every texture is written to Resources (runtime loading, "Art/Textures/<name>")
and to the Art folder for the asset manifest.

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

REQUIRED = [
    "tex_grass", "tex_dirt_path", "tex_cliff", "tex_sand",
    "tex_sandstone", "tex_crystal", "tex_basalt",
    "tex_desert", "tex_stone", "tex_wood",
    "tex_palette_atlas", "tex_portal_swirl", "tex_cliff_moss", "tex_moss_ground", "tex_cliff_earth",
]


# ------------------------------------------------------------------- raster

class Canvas:
    """Tiny RGBA raster shared by the Pillow and fallback writers."""

    def __init__(self, width, height, fill=(0, 0, 0, 0)):
        if len(fill) == 3:
            fill = (fill[0], fill[1], fill[2], 255)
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
# Vibrant, high-contrast ramps (dark -> bright) instead of muddy gray-browns.

GRASS = [(14, 34, 18), (24, 54, 24), (36, 78, 30), (52, 102, 38),
         (76, 126, 46), (106, 158, 60)]
DIRT = [(56, 40, 24), (84, 60, 36), (116, 84, 50), (148, 110, 66),
        (182, 140, 90), (212, 176, 124)]
CLIFF = [(44, 56, 76), (62, 78, 102), (86, 106, 132), (116, 140, 168),
         (154, 180, 204), (204, 224, 238)]
SAND = [(188, 128, 40), (216, 160, 58), (238, 190, 88), (250, 218, 124),
        (255, 240, 172)]
SANDSTONE = [(120, 72, 36), (160, 100, 48), (196, 132, 66), (224, 166, 96),
             (246, 202, 140)]
CRYSTAL = [(52, 12, 96), (88, 24, 156), (132, 44, 214), (190, 72, 255),
           (255, 88, 212), (104, 244, 255)]
BASALT = [(16, 16, 24), (26, 26, 36), (40, 40, 54), (58, 58, 76),
          (255, 92, 36), (255, 160, 48)]
MOSS = [(30, 40, 24), (46, 64, 32), (66, 92, 40), (96, 128, 52),
        (140, 168, 72), (196, 214, 120)]
MOSS_GROUND = [(34, 48, 28), (46, 64, 34), (60, 82, 42), (78, 102, 50),
               (98, 124, 58), (126, 150, 72)]
WOOD = [(70, 34, 12), (98, 52, 18), (128, 70, 24), (158, 94, 34),
        (190, 122, 48), (222, 158, 72)]


# ---------------------------------------------------------------- textures

def tex_grass():
    """Vivid emerald turf with chunky clumps, tall blades and tiny flowers."""
    rng = random.Random(7)
    c = Canvas(64, 64)
    for y in range(0, 64, 4):
        for x in range(0, 64, 4):
            c.rect(x, y, 4, 4, rng.choice(GRASS[1:4]))
    for _ in range(48):                              # blocky clumps
        x, y = rng.randrange(64), rng.randrange(64)
        w, h = rng.choice([(3, 2), (4, 3), (2, 2)])
        base = rng.choice(GRASS[2:4])
        c.rect_wrap(x, y, w, h, base)
        c.rect_wrap(x, y + h, w, 1, GRASS[0])         # shadow under the clump
        c.rect_wrap(x, y - 1, w, 1, GRASS[4])         # lit top edge
    for _ in range(150):                             # tall blades
        x, y = rng.randrange(64), rng.randrange(64)
        tall = rng.choice([2, 3, 3, 4, 5])
        lit = rng.choice(GRASS[3:6])
        for k in range(tall):
            c.set_wrap(x, y - k, lit if k < tall - 1 else GRASS[5])
            if k > 0 and rng.random() < 0.25:
                c.set_wrap(x + 1, y - k, lit)
        c.set_wrap(x, y + 1, GRASS[0])
    for _ in range(18):                              # bright tufts
        c.rect_wrap(rng.randrange(64), rng.randrange(64), 2, 1, GRASS[5])
    for _ in range(14):                              # mossy earth patches
        x, y = rng.randrange(64), rng.randrange(64)
        w, h = rng.choice([(2, 1), (3, 2), (2, 2)])
        c.rect_wrap(x, y, w, h, DIRT[1] if rng.random() < 0.35 else GRASS[0])
    for _ in range(9):                               # flowers
        x, y = rng.randrange(64), rng.randrange(64)
        color = rng.choice([(255, 236, 120), (255, 128, 196), (255, 255, 255)])
        c.set_wrap(x, y, color)
        c.set_wrap(x, y + 1, GRASS[1])
    return c


def tex_dirt_path():
    """Warm ochre trail with chunky wheel ruts, grit and rounded pebbles."""
    rng = random.Random(13)
    c = Canvas(64, 64)
    for y in range(0, 64, 4):
        for x in range(0, 64, 4):
            c.rect(x, y, 4, 4, rng.choice(DIRT[1:4]))
    for y in range(0, 64, 16):                       # chunky wavy ruts
        phase = rng.choice([0, 1, 2])
        for x in range(64):
            wave = int(round(2.0 * math.sin((x + phase * 5) * math.pi / 12.0)))
            yy = y + wave
            c.set_wrap(x, yy, DIRT[0])
            c.set_wrap(x, yy + 1, DIRT[1])
            c.set_wrap(x, yy - 1, DIRT[4])
    for _ in range(90):                             # grit
        x, y = rng.randrange(64), rng.randrange(64)
        c.set_wrap(x, y, rng.choice(DIRT[2:6]))
    for _ in range(14):                             # pebbles
        x, y = rng.randrange(64), rng.randrange(64)
        w = rng.choice([2, 3])
        c.rect_wrap(x, y, w, 2, DIRT[5])
        c.rect_wrap(x, y + 2, w, 1, DIRT[1])
        c.set_wrap(x + w - 1, y, DIRT[3])
    return c


def tex_cliff():
    """Angular blue-slate rock faces with vertical blocky striations."""
    rng = random.Random(3)
    c = Canvas(64, 64, fill=CLIFF[1])
    x = 0
    while x < 64:                                   # vertical column striations
        w = rng.choice([3, 4, 5, 6, 8])
        tone = rng.choice(CLIFF[1:5])
        c.rect(x, 0, w, 64, tone)
        c.rect(x, 0, 1, 64, CLIFF[0])                # dark seam
        c.rect(x + 1, 0, 1, 64, CLIFF[5])            # lit edge
        x += w
    y = rng.randrange(6, 14)
    while y < 64:                                   # horizontal strata breaks
        c.rect(0, y, 64, 1, CLIFF[0])
        c.rect(0, y + 1, 64, 1, rng.choice(CLIFF[3:6]))
        for _ in range(4):                          # block splits
            c.rect(rng.randrange(64), y, 1, rng.randrange(3, 8), CLIFF[0])
        y += rng.randrange(9, 18)
    for _ in range(50):                             # speckle
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(CLIFF))
    for _ in range(6):                              # cracks
        x, y = rng.randrange(64), rng.randrange(64)
        for _ in range(rng.choice([4, 5, 7])):
            c.set_wrap(x, y, CLIFF[0])
            x += rng.choice([-1, 1, 0])
            y += rng.choice([0, 1, 1])
    return c


def tex_sand():
    """Golden sand with bold crest ripples, grit and shell specks."""
    rng = random.Random(11)
    c = Canvas(64, 64)
    for y in range(0, 64, 4):
        for x in range(0, 64, 4):
            c.rect(x, y, 4, 4, rng.choice(SAND[1:4]))
    for y in range(0, 64, 8):                        # bold ripples
        phase = rng.choice([0, 1, 2, 3])
        for x in range(64):
            wave = int(round(2.4 * math.sin((x + phase * 4) * math.pi / 13.0)))
            yy = y + wave
            c.set_wrap(x, yy, SAND[1])               # trough shadow
            c.set_wrap(x, yy + 1, SAND[4])           # bright crest
            c.set_wrap(x, yy + 2, SAND[3])
    for _ in range(80):                             # grit
        x, y = rng.randrange(64), rng.randrange(64)
        c.set_wrap(x, y, rng.choice(SAND))
    for _ in range(8):                              # shells
        x, y = rng.randrange(64), rng.randrange(64)
        c.set_wrap(x, y, (255, 248, 230))
        c.set_wrap(x + 1, y, (255, 196, 200))
    return c


def tex_sandstone():
    """Layered canyon sandstone: blocky strata bands, seams and chips."""
    rng = random.Random(23)
    c = Canvas(64, 64, fill=SANDSTONE[1])
    y = 0
    while y < 64:
        band = rng.randrange(5, 12)
        base = rng.choice(SANDSTONE[1:4])
        c.rect(0, y, 64, band, base)
        c.rect(0, y, 64, 2, SANDSTONE[0])                        # deep seam
        c.rect(0, y + 2, 64, 1, SANDSTONE[4])                    # lit lip
        x = rng.randrange(0, 16)
        while x < 64:                                           # block splits
            c.rect(x, y + 1, 1, band - 1, SANDSTONE[0])
            x += rng.randrange(10, 22)
        y += band
    for _ in range(60):                                         # grain
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(SANDSTONE))
    for _ in range(8):                                          # chips
        x, y = rng.randrange(64), rng.randrange(64)
        c.rect_wrap(x, y, 2, 2, SANDSTONE[0])
        c.set_wrap(x, y, SANDSTONE[4])
    return c


def tex_crystal():
    """Faceted amethyst shards with magenta bodies and cyan edge glints."""
    rng = random.Random(31)
    c = Canvas(64, 64, fill=CRYSTAL[0])
    for _ in range(14):                              # shards
        cx, cy = rng.randrange(64), rng.randrange(64)
        half_w = rng.randrange(2, 6)
        half_h = rng.randrange(6, 16)
        body = rng.choice(CRYSTAL[2:5])
        for y in range(-half_h, half_h + 1):
            span = int(round(half_w * (1 - abs(y) / float(half_h + 1))))
            for x in range(-span, span + 1):
                c.set_wrap(cx + x, cy + y, body)
            if span > 0:
                c.set_wrap(cx - span, cy + y, CRYSTAL[5])        # glint edge
                c.set_wrap(cx + span, cy + y, CRYSTAL[1])        # shadow edge
    for _ in range(30):                             # sparkle
        c.set_wrap(rng.randrange(64), rng.randrange(64), CRYSTAL[5])
    return c


def tex_basalt():
    """Charcoal volcanic cells split by glowing ember fissures."""
    rng = random.Random(17)
    c = Canvas(64, 64, fill=BASALT[1])
    for _ in range(20):                             # cooled cells
        x, y = rng.randrange(64), rng.randrange(64)
        w, h = rng.randrange(6, 16), rng.randrange(6, 16)
        c.rect_wrap(x, y, w, h, rng.choice(BASALT[1:4]))
        c.rect_wrap(x, y, w, 1, BASALT[3])           # lit top edge
        c.rect_wrap(x, y + h - 1, w, 1, BASALT[0])   # shadow base
    for _ in range(10):                             # ember fissures
        x, y = rng.randrange(64), rng.randrange(64)
        length = rng.randrange(8, 22)
        for _ in range(length):
            ember = rng.choice(BASALT[4:6])
            c.set_wrap(x, y, ember)
            if rng.random() < 0.5:
                c.set_wrap(x + 1, y, ember)
            x += rng.choice([-1, 0, 1])
            y += rng.choice([0, 1, 1])
    for _ in range(40):                             # ash speckle
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(BASALT[:4]))
    return c


def tex_cliff_moss():
    """Mossy earthy cliff wall: blocky strata, lit column edges and hanging moss caps."""
    rng = random.Random(29)
    c = Canvas(64, 64, fill=MOSS[1])
    x = 0
    while x < 64:                                   # vertical column striations
        w = rng.choice([4, 5, 6, 7])
        tone = rng.choice(MOSS[1:4])
        c.rect(x, 0, w, 64, tone)
        c.rect(x, 0, 1, 64, MOSS[0])                 # dark seam
        c.rect(x + 1, 0, 1, 64, MOSS[4])             # lit edge
        x += w
    y = rng.randrange(5, 12)
    while y < 64:                                   # horizontal strata breaks
        c.rect(0, y, 64, 1, MOSS[0])
        c.rect(0, y + 1, 64, 1, rng.choice(MOSS[3:5]))
        y += rng.randrange(8, 16)
    for _ in range(12):                             # moss caps on ledges
        mx, my = rng.randrange(64), rng.randrange(64)
        w = rng.randrange(3, 9)
        c.rect_wrap(mx, my, w, rng.randrange(1, 4), MOSS[4])
        c.rect_wrap(mx, my + 1, w, 1, MOSS[0])
    for _ in range(50):                             # speckle
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(MOSS))
    return c


CLIFF_EARTH = [(46, 30, 22), (74, 50, 34), (104, 72, 46), (136, 98, 62),
               (168, 126, 80), (204, 164, 108)]
MOSS_LEDGE = [(66, 84, 40), (90, 110, 48)]


def tex_cliff_earth():
    """Warm packed-earth cliff: broad strata blocks, dark seams and mossy ledges."""
    rng = random.Random(67)
    c = Canvas(64, 64, fill=CLIFF_EARTH[1])
    y = 0
    while y < 64:                                   # strata bands
        band = rng.randrange(6, 14)
        c.rect(0, y, 64, band, rng.choice(CLIFF_EARTH[1:4]))
        c.rect(0, y, 64, 1, CLIFF_EARTH[0])          # deep seam
        c.rect(0, y + 1, 64, 1, CLIFF_EARTH[4])      # lit lip
        x = rng.randrange(0, 20)
        while x < 64:                               # block splits
            c.rect(x, y + 1, 1, band - 1, CLIFF_EARTH[0])
            x += rng.randrange(12, 26)
        y += band
    for _ in range(10):                             # big flat faces
        x, yy = rng.randrange(64), rng.randrange(64)
        w, h = rng.randrange(6, 16), rng.randrange(4, 10)
        c.rect_wrap(x, yy, w, h, rng.choice(CLIFF_EARTH[2:5]))
        c.rect_wrap(x, yy + h - 1, w, 1, CLIFF_EARTH[0])
    for _ in range(10):                             # mossy ledges
        x, yy = rng.randrange(64), rng.randrange(64)
        c.rect_wrap(x, yy, rng.randrange(4, 12), rng.randrange(1, 3), rng.choice(MOSS_LEDGE))
    for _ in range(40):                             # grit
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(CLIFF_EARTH))
    return c


def tex_moss_ground():
    """Soft moss carpet: broad flat patches, sparse blades and tiny earth flecks."""
    rng = random.Random(53)
    c = Canvas(64, 64)
    for y in range(0, 64, 8):                        # broad 8x8 base blocks
        for x in range(0, 64, 8):
            c.rect(x, y, 8, 8, rng.choice(MOSS_GROUND[1:4]))
    for _ in range(24):                             # big dark / light patches
        x, y = rng.randrange(64), rng.randrange(64)
        w, h = rng.choice([(5, 4), (7, 5), (4, 6), (6, 3)])
        tone = rng.choice([MOSS_GROUND[0], MOSS_GROUND[2], MOSS_GROUND[4]])
        c.rect_wrap(x, y, w, h, tone)
    for _ in range(60):                             # short blades
        x, y = rng.randrange(64), rng.randrange(64)
        lit = rng.choice(MOSS_GROUND[3:6])
        for k in range(rng.choice([1, 2, 2, 3])):
            c.set_wrap(x, y - k, lit)
        c.set_wrap(x, y + 1, MOSS_GROUND[0])
    for _ in range(10):                             # earth flecks
        c.rect_wrap(rng.randrange(64), rng.randrange(64), rng.choice([1, 2]), 1, DIRT[0])
    return c


def tex_desert():
    """Legacy alias texture: sun-bleached dunes with warm shadow bands."""
    rng = random.Random(41)
    c = Canvas(64, 64)
    for y in range(0, 64, 2):
        for x in range(0, 64, 2):
            c.rect(x, y, 2, 2, rng.choice(SAND[:3]))
    for y in range(0, 64, 9):
        for x in range(64):
            wave = int(round(2.4 * math.sin(x * math.pi / 16.0)))
            c.set_wrap(x, y + wave, SAND[4])
            c.set_wrap(x, y + wave + 1, SAND[1])
    for _ in range(50):
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(SAND))
    return c


def tex_stone():
    """Offset cool stone bricks with mortar seams, speckle and cracks."""
    rng = random.Random(5)
    c = Canvas(64, 64)
    c.rect(0, 0, 64, 64, CLIFF[0])                   # mortar background
    for row in range(8):                             # rows of 8px bricks
        y = row * 8
        offset = 8 if row % 2 else 0
        for col in range(-1, 5):
            x = col * 16 + offset
            base = rng.choice(CLIFF[1:5])
            c.rect_wrap(x + 1, y + 1, 14, 6, base)
            c.rect_wrap(x + 1, y + 1, 14, 1, CLIFF[5])   # top light
            c.rect_wrap(x + 1, y + 6, 14, 1, CLIFF[0])   # bottom shade
    for _ in range(60):                              # speckle
        c.set_wrap(rng.randrange(64), rng.randrange(64), rng.choice(CLIFF))
    for _ in range(4):                               # cracks
        x, y = rng.randrange(64), rng.randrange(64)
        for _ in range(rng.choice([3, 4, 6])):
            c.set_wrap(x, y, CLIFF[0])
            x += rng.choice([-1, 1, 0])
            y += rng.choice([0, 1, 1])
    return c


def tex_wood():
    """Horizontal warm planks with wavy grain and knots."""
    rng = random.Random(9)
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
                c.set(x, yy, rng.choice([WOOD[1], WOOD[4]]))
        if rng.random() < 0.7:                        # knot
            kx, ky = rng.randrange(6, 58), y0 + rng.randrange(4, 12)
            c.rect(kx, ky, 3, 2, WOOD[1])
            c.set(kx + 1, ky, WOOD[0])
            c.set(kx, ky + 1, WOOD[5])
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
    ("tex_dirt_path", tex_dirt_path),
    ("tex_cliff", tex_cliff),
    ("tex_sand", tex_sand),
    ("tex_sandstone", tex_sandstone),
    ("tex_crystal", tex_crystal),
    ("tex_basalt", tex_basalt),
    ("tex_desert", tex_desert),
    ("tex_stone", tex_stone),
    ("tex_wood", tex_wood),
    ("tex_palette_atlas", tex_palette_atlas),
    ("tex_portal_swirl", tex_portal_swirl),
    ("tex_cliff_moss", tex_cliff_moss),
    ("tex_moss_ground", tex_moss_ground),
    ("tex_cliff_earth", tex_cliff_earth),
]


# --------------------------------------------------------------------- main

def main():
    names = [name for name, _ in TEXTURES]
    if names != REQUIRED:
        raise SystemExit("texture name mismatch: %s != %s" % (names, REQUIRED))
    print("[textures] writer: %s" % ("Pillow" if HAVE_PIL else "stdlib zlib PNG fallback"))
    total = 0
    written = 0
    for name, factory in TEXTURES:
        canvas = factory()
        for directory in (RES_TEXTURES, ART_TEXTURES):
            path = canvas.save(os.path.join(directory, name + ".png"))
            written += 1
            if directory == RES_TEXTURES:
                size = os.path.getsize(path)
                total += size
                print("%-20s %3dx%-3d %6d bytes -> %s"
                      % (name, canvas.width, canvas.height, size, path))
    print("[textures] done: %d textures, %d files, %.1f KiB per copy"
          % (len(TEXTURES), written, total / 1024.0))
    print("[textures] skipped: none")


if __name__ == "__main__":
    main()
