#!/usr/bin/env python3
"""Rift Survivors UI pixel-art generator.

Deterministic, hard-edged pixel art (no anti-aliasing, no blur) for the chunky
Megabonk-style uGUI overhaul. Every texture is drawn on an RGBA raster with
integer rectangles and saved straight to Resources so the runtime can load it
with Resources.Load<Texture2D>("Art/UI/<name>").

Families:
    panels / buttons  9-slice slabs (panel_dark, panel_wood, button_gold,
                      button_gold_pressed, button_cyan, banner)
    card frames       5 rarity frames (card_common ... card_legendary)
    bars              horizontal, horizontally tileable fills + minimap frame
    icons             32x32 glyphs (16x16 designs scaled 2x)

Alongside each PNG a TextureImporter .meta is written with Point filtering,
no mipmaps and uncompressed output so the art stays crisp without an editor
pass. Pass --no-meta to skip them.

Usage:
    python Tools/AssetGen/generate_ui_art.py [--no-meta]
"""

from __future__ import annotations

import hashlib
import os
import sys

try:
    from PIL import Image
except ImportError:  # pragma: no cover - PIL is expected on this machine
    Image = None

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_UI = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Art", "UI")

# Toggled by --no-meta; module level so Canvas.save stays a plain method.
WRITE_META = True

# ------------------------------------------------------------------ palette

INK = (10, 8, 16, 255)
INK_SOFT = (24, 20, 34, 255)

SLATE_FACE = (21, 25, 40, 255)
SLATE_FACE_DEEP = (14, 17, 28, 255)
SLATE_RIM = (45, 55, 84, 255)
SLATE_HI = (92, 110, 156, 255)
SLATE_LO = (10, 12, 20, 255)

WOOD_FACE = (54, 34, 18, 255)
WOOD_FACE_DEEP = (38, 23, 11, 255)
WOOD_RIM = (112, 70, 34, 255)
WOOD_HI = (172, 114, 58, 255)
WOOD_LO = (32, 18, 8, 255)

GOLD = (243, 179, 44, 255)
GOLD_HI = (255, 228, 132, 255)
GOLD_LO = (168, 102, 10, 255)

CYAN = (44, 214, 234, 255)
CYAN_HI = (152, 246, 255, 255)
CYAN_LO = (14, 116, 136, 255)

WHITE = (246, 246, 250, 255)

PARCHMENT = (232, 214, 178, 255)
PARCHMENT_DEEP = (196, 172, 128, 255)
EMERALD = (74, 200, 112, 255)
SAPPHIRE = (72, 142, 255, 255)
AMETHYST = (178, 92, 255, 255)
RUBY = (226, 58, 72, 255)
MAGENTA = (255, 46, 178, 255)
LIME = (140, 255, 66, 255)
GREY = (120, 126, 138, 255)
GREY_DEEP = (52, 56, 66, 255)

RARITY = {
    "common": (176, 176, 160, 255),
    "uncommon": (74, 200, 112, 255),
    "rare": (72, 142, 255, 255),
    "epic": (178, 92, 255, 255),
    "legendary": (255, 196, 48, 255),
}


def shade(color, amount):
    """Move a color toward black (amount < 0) or white (amount > 0)."""
    r, g, b, a = color
    if amount >= 0:
        t = amount
        return (int(r + (255 - r) * t), int(g + (255 - g) * t), int(b + (255 - b) * t), a)
    t = -amount
    return (int(r * (1 - t)), int(g * (1 - t)), int(b * (1 - t)), a)


# ------------------------------------------------------------------- raster


class Canvas:
    """Small RGBA raster with integer-only drawing helpers."""

    def __init__(self, width, height, fill=(0, 0, 0, 0)):
        self.width = width
        self.height = height
        self.px = [fill] * (width * height)

    def set(self, x, y, color):
        if 0 <= x < self.width and 0 <= y < self.height:
            self.px[y * self.width + x] = color

    def get(self, x, y):
        if 0 <= x < self.width and 0 <= y < self.height:
            return self.px[y * self.width + x]
        return (0, 0, 0, 0)

    def rect(self, x, y, w, h, color):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.set(xx, yy, color)

    def hline(self, x, y, w, color):
        self.rect(x, y, w, 1, color)

    def vline(self, x, y, h, color):
        self.rect(x, y, 1, h, color)

    def frame(self, x, y, w, h, color, thickness=1):
        for i in range(thickness):
            self.hline(x + i, y + i, w - 2 * i, color)
            self.hline(x + i, y + h - 1 - i, w - 2 * i, color)
            self.vline(x + i, y + i, h - 2 * i, color)
            self.vline(x + w - 1 - i, y + i, h - 2 * i, color)

    def cut_corners(self, x, y, w, h, size=1, color=(0, 0, 0, 0)):
        for i in range(size):
            span = size - i
            for j in range(span):
                self.set(x + j, y + i, color)
                self.set(x + w - 1 - j, y + i, color)
                self.set(x + j, y + h - 1 - i, color)
                self.set(x + w - 1 - j, y + h - 1 - i, color)

    def image(self):
        img = Image.new("RGBA", (self.width, self.height))
        img.putdata(self.px)
        return img

    def save(self, name):
        os.makedirs(OUT_UI, exist_ok=True)
        path = os.path.join(OUT_UI, name + ".png")
        self.image().save(path, optimize=False)
        if WRITE_META:
            write_texture_meta(path, name)
        return path


# ------------------------------------------------------------- meta writer

META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 256
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
{platforms}
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {{fileID: 21037, guid: 0000000000000000e000000000000000, type: 0}}
"""

PLATFORM_TEMPLATE = """  - serializedVersion: 4
    buildTarget: {target}
    maxTextureSize: 256
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0"""

PLATFORMS = ["DefaultTexturePlatform", "Standalone", "Android", "WebGL", "iOS"]


def write_texture_meta(png_path, name):
    """Writes a Point-filtered, uncompressed TextureImporter meta next to the PNG."""
    guid = hashlib.md5(("RiftSurvivors.UI.Art." + name).encode("utf-8")).hexdigest()
    platforms = "\n".join(PLATFORM_TEMPLATE.format(target=t) for t in PLATFORMS)
    meta = META_TEMPLATE.format(guid=guid, platforms=platforms)
    with open(png_path + ".meta", "w", encoding="utf-8", newline="\n") as handle:
        handle.write(meta)


FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_folder_meta():
    """Folder metas are normally made by the editor; the tool writes them so the art folder is complete."""
    path = OUT_UI + ".meta"
    if os.path.exists(path):
        return
    guid = hashlib.md5(b"RiftSurvivors.UI.Art.Folder").hexdigest()
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(FOLDER_META_TEMPLATE.format(guid=guid))


# --------------------------------------------------------------- primitives


def slab(c, x, y, w, h, rim, face, hi=None, lo=None, cut=2, rim_depth=3, inset=2):
    """Chunky outlined slab: thick dark outline, beveled rim, dark inner line, flat face.

    The decoration stays within (outline + rim_depth + inset + 2) pixels of the edge so a
    9-slice border of 12-18 keeps every corner pixel intact.
    """
    hi = hi or shade(rim, 0.35)
    lo = lo or shade(rim, -0.45)

    c.rect(x, y, w, h, INK)
    c.cut_corners(x, y, w, h, cut)

    # Three-pixel ink outline, then the warm rim ring.
    outline = 3
    rim_y = y + outline
    rim_h = h - outline * 2
    c.rect(x + outline, rim_y, w - outline * 2, rim_h, rim)
    c.hline(x + outline, rim_y, w - outline * 2, hi)
    c.vline(x + outline, rim_y + 1, rim_h - 2, hi)
    c.hline(x + outline, y + h - outline - 1, w - outline * 2, lo)
    c.vline(x + w - outline - 1, rim_y + 1, rim_h - 2, lo)

    inner = outline + rim_depth + 1
    c.rect(x + inner, y + inner, w - inner * 2, h - inner * 2, INK_SOFT)
    face_x, face_y = x + inner + inset, y + inner + inset
    face_w, face_h = w - (inner + inset) * 2, h - (inner + inset) * 2
    c.rect(face_x, face_y, face_w, face_h, face)
    c.hline(face_x, face_y, face_w, shade(face, 0.12))
    c.vline(face_x, face_y, face_h, shade(face, 0.07))
    c.hline(face_x, face_y + face_h - 1, face_w, shade(face, -0.25))
    return face_x, face_y, face_w, face_h


def stud(c, x, y, color=GOLD, size=2):
    c.rect(x, y, size, size, INK)
    c.rect(x, y, size - 1, size - 1, color)
    c.set(x, y, shade(color, 0.5))


def diamond(c, x, y, color, radius=2):
    for dy in range(-radius, radius + 1):
        span = radius - abs(dy)
        c.hline(x - span, y + dy, span * 2 + 1, color)


# ------------------------------------------------------------------ panels


def make_panel(name, rim, face):
    c = Canvas(64, 64)
    slab(c, 0, 0, 64, 64, rim, face, cut=3, rim_depth=4, inset=3)

    # Inner trim line and corner rivets, all inside the 18px slice border.
    c.frame(10, 10, 44, 44, shade(rim, 0.22))
    c.frame(11, 11, 42, 42, shade(face, -0.35))
    for (sx, sy) in ((7, 7), (54, 7), (7, 54), (54, 54)):
        stud(c, sx, sy, GOLD if rim is WOOD_RIM else shade(rim, 0.55), 3)

    # Subtle plate seams near the edges (still inside the border band).
    c.hline(18, 6, 28, shade(rim, 0.12))
    c.hline(18, 57, 28, shade(rim, -0.25))
    c.save(name)


def make_button(name, base, hi, lo, glow=None, pressed=False, disabled=False):
    c = Canvas(64, 40)
    c.rect(0, 0, 64, 40, INK)
    c.cut_corners(0, 0, 64, 40, 2)

    if disabled:
        base = GREY_DEEP
        hi = shade(GREY, 0.05)
        lo = shade(GREY_DEEP, -0.4)

    # Top-lit bevel normally; inverted when pressed.
    c.rect(2, 2, 60, 36, shade(base, -0.28 if pressed else 0.0))
    c.hline(4, 2, 56, lo if pressed else hi)
    c.vline(2, 4, 32, shade(base, 0.12))
    c.hline(4, 37, 56, hi if pressed else lo)
    c.vline(61, 4, 32, shade(base, -0.25))

    face_y = 6 if not pressed else 8
    c.rect(6, face_y, 52, 28, shade(base, -0.06 if pressed else 0.10))
    c.hline(6, face_y, 52, lo if pressed else hi)
    c.hline(6, face_y + 27, 52, hi if pressed else lo)
    c.frame(6, face_y, 52, 28, shade(base, -0.18))

    if not disabled and not pressed:
        # Center shine strip plus a soft lower reflection.
        c.rect(12, face_y + 4, 40, 3, shade(hi, 0.25))
        c.rect(12, face_y + 22, 40, 2, shade(base, -0.12))

    if glow is not None:
        # Corner sparks, kept inside the 12px 9-slice band.
        for (gx, gy) in ((4, 4), (58, 4), (4, 34), (58, 34)):
            c.set(gx, gy, glow)
            c.set(gx + (1 if gx < 32 else -1), gy, shade(glow, -0.2))
            c.set(gx, gy + (1 if gy < 20 else -1), shade(glow, -0.2))
    c.save(name)


def make_button_pressed():
    make_button("button_gold_pressed", GOLD, GOLD_HI, GOLD_LO, pressed=True)


def make_slot():
    """Inset icon-slot frame: dark well with a cyan-lit rim and corner tick marks."""
    c = Canvas(32, 32)
    slab(c, 0, 0, 32, 32, SLATE_RIM, (16, 18, 30, 235), cut=1, rim_depth=2, inset=2)
    c.frame(9, 9, 14, 14, shade(SLATE_RIM, 0.05))
    for (x, y) in ((5, 5), (25, 5), (5, 25), (25, 25)):
        c.set(x, y, CYAN_LO)
        c.set(x + 1, y, CYAN_LO)
    c.save("panel_slot")


def make_banner():
    """Ribbon banner: swallowtail ends, gold trim, dark indigo body."""
    w, h = 128, 48
    c = Canvas(w, h)
    body = (46, 26, 70, 255)
    body_hi = (86, 52, 124, 255)
    body_lo = (28, 14, 44, 255)

    def inset(y):
        t = 1.0 - abs(2.0 * y / (h - 1) - 1.0)
        return int(round(10 * t))

    # Layered swallowtail silhouette: ink, gold, soft ink, body.
    for y in range(h):
        n = inset(y)
        c.hline(n, y, w - n * 2, INK)
        c.hline(n + 2, y, w - (n + 2) * 2, GOLD)
        c.hline(n + 4, y, w - (n + 4) * 2, INK_SOFT)
        c.hline(n + 6, y, w - (n + 6) * 2, body)

    # Bevel lines on the body.
    c.hline(20, 10, w - 40, body_hi)
    c.hline(20, h - 11, w - 40, body_lo)
    c.hline(20, 6, w - 40, GOLD_HI)

    # Folded shadow tails near the notches.
    for y in range(16, h - 16, 4):
        c.rect(8, y, 4, 2, shade(body, -0.4))
        c.rect(w - 12, y, 4, 2, shade(body, -0.4))

    # Corner diamonds (inside the 32px side slice).
    for (dx, dy) in ((14, 10), (w - 16, 10), (14, h - 12), (w - 16, h - 12)):
        diamond(c, dx, dy, GOLD_HI, 1)

    c.save("banner")


# -------------------------------------------------------------- card frames


def make_card(name, rarity):
    w, h = 96, 128
    c = Canvas(w, h)
    dark = (16, 18, 30, 250)
    deep = (10, 11, 20, 252)
    if name == "common":
        dark = (30, 28, 24, 250)
        deep = (20, 18, 15, 252)
    hi = shade(rarity, 0.45)
    lo = shade(rarity, -0.45)

    c.rect(0, 0, w, h, INK)
    c.cut_corners(0, 0, w, h, 3)

    c.rect(2, 2, w - 4, h - 4, rarity)
    c.hline(4, 2, w - 8, hi)
    c.vline(2, 4, h - 8, hi)
    c.hline(4, h - 3, w - 8, lo)
    c.vline(w - 3, 4, h - 8, lo)

    c.rect(6, 6, w - 12, h - 12, INK_SOFT)
    c.rect(8, 8, w - 16, h - 16, shade(rarity, -0.15))
    c.rect(10, 10, w - 20, h - 20, dark)
    c.frame(14, 14, w - 28, h - 28, shade(rarity, -0.05))
    c.frame(15, 15, w - 30, h - 30, deep)

    # Inner face stays flat so the 9-slice stretch is invisible.
    c.rect(18, 18, w - 36, h - 36, deep)

    # Ornate corner blocks (inside the 22px border).
    for (cx, cy, sx, sy) in ((8, 8, 1, 1), (w - 9, 8, -1, 1), (8, h - 9, 1, -1), (w - 9, h - 9, -1, -1)):
        c.rect(min(cx, cx + sx * 6), min(cy, cy + sy * 6), 7, 7, INK)
        c.rect(min(cx, cx + sx * 5), min(cy, cy + sy * 5), 6, 6, rarity)
        c.rect(min(cx, cx + sx * 3), min(cy, cy + sy * 3), 4, 4, hi)
        diamond(c, cx + sx * 2, cy + sy * 2, dark, 1)

    # Mid-edge gems sit in the corner slices only when placed near the corners.
    diamond(c, 8, h // 2, rarity, 2)
    diamond(c, w - 9, h // 2, rarity, 2)

    # Corner gems and shine: higher rarities read brighter at a glance.
    gem = hi if name in ("epic", "legendary") else rarity
    gem_radius = 2 if name == "legendary" else 1
    for (gx, gy) in ((10, 10), (w - 11, 10), (10, h - 11), (w - 11, h - 11)):
        diamond(c, gx, gy, gem, gem_radius)

    if name == "legendary":
        for i in range(7):
            c.set(w - 13 - i, 9 + i, GOLD_HI)
            c.set(w - 14 - i, 9 + i, shade(GOLD, -0.1))

    c.save("card_" + name)


# --------------------------------------------------------------------- bars


def make_bar(name, base, hi, lo, height=16, segmented=False, glow=False):
    """Full-bleed horizontal fill: vertical shading + a seamless notch rhythm."""
    w = 64
    c = Canvas(w, height, fill=INK)
    c.hline(0, 0, w, INK)
    c.hline(0, height - 1, w, INK)

    c.rect(0, 1, w, height - 2, base)
    c.hline(0, 1, w, hi)
    c.hline(0, 2, w, shade(base, 0.22))
    c.hline(0, height - 3, w, lo)
    c.hline(0, height - 2, w, shade(base, -0.25))

    # Notches every 16px (64 % 16 == 0) keep the texture tileable.
    for x in range(0, w, 16):
        c.vline(x, 1, height - 2, shade(base, -0.30))
        c.vline(x + 1, 2, height - 4, shade(base, 0.12))

    if segmented:
        # Hard ink separators read as chunky arcade cells.
        for x in range(0, w, 16):
            c.vline(x, 1, height - 2, INK)
            c.vline(x + 1, 2, height - 4, shade(hi, 0.2))

    if glow:
        c.hline(0, 2, w, shade(hi, 0.45))
        for x in range(4, w, 12):
            c.set(x, 3, shade(hi, 0.7))
            c.set(x + 1, 3, hi)

    c.save(name)


def make_minimap_frame():
    c = Canvas(64, 64)
    slab(c, 0, 0, 64, 64, SLATE_RIM, (12, 14, 24, 230), cut=2, rim_depth=3, inset=2)
    c.frame(10, 10, 44, 44, CYAN_LO)
    c.frame(11, 11, 42, 42, shade(SLATE_RIM, -0.2))
    for (x, y) in ((8, 8), (52, 8), (8, 52), (52, 52)):
        stud(c, x, y, CYAN, 3)
    for x in range(22, 42, 6):
        c.rect(x, 5, 2, 2, CYAN)
        c.rect(x, 57, 2, 2, CYAN)
    for y in range(22, 42, 6):
        c.rect(5, y, 2, 2, CYAN)
        c.rect(57, y, 2, 2, CYAN)
    c.save("minimap_frame")


# -------------------------------------------------------------------- icons

ICON_PALETTES = {
    "k": INK,
    "w": WHITE,
    "s": (205, 216, 232, 255),
    "S": (126, 142, 166, 255),
    "g": GOLD,
    "G": GOLD_LO,
    "c": CYAN,
    "C": CYAN_LO,
    "b": (86, 152, 255, 255),
    "B": (32, 74, 176, 255),
    "v": (178, 100, 255, 255),
    "V": (92, 42, 154, 255),
    "e": (78, 214, 124, 255),
    "E": (30, 118, 70, 255),
    "r": (242, 66, 82, 255),
    "R": (150, 30, 46, 255),
    "o": (255, 152, 44, 255),
    "O": (188, 78, 18, 255),
    "n": (144, 92, 50, 255),
    "N": (88, 50, 24, 255),
    "p": (255, 126, 176, 255),
    "y": (255, 232, 120, 255),
    "l": LIME,
    "L": (70, 150, 20, 255),
    "m": MAGENTA,
    "M": (150, 20, 100, 255),
}

ICONS = {
    # Sword: silver blade, gold guard and pommel, leather grip.
    "icon_weapon": """
.......kk.......
......kwsk......
......kwsk......
......kwsk......
......kwsk......
......kwsk......
......kwsk......
..kkkkkwskkkkk..
..kgggkwskgggk..
..kGGGkwskGGGk..
..kkkkkwskkkkk..
.......knk......
.......knk......
.......knk......
......kgggk.....
.......kk.......
""",
    # Tome: violet cover, page edge, gold clasp.
    "icon_tome": """
................
..kkkkkkkkkkkk..
..kvvvvvvvvvwk..
..kvVVVVVVVvwk..
..kvVgggggVvwk..
..kvVgGGGgVvwk..
..kvVgGwGgVvwk..
..kvVgGGGgVvwk..
..kvVgggggVvwk..
..kvVVVVVVVvwk..
..kvvvvvvvvvwk..
..kkkkkkkkkkkk..
................
................
................
................
""",
    # Q primary: cyan lightning bolt.
    "icon_ability_q": """
................
..........kkk...
.........kcck...
........kcck....
.......kcck.....
......kcck......
.....kccccck....
....kkkkcck.....
........kcck....
.......kcck.....
......kcck......
.....kcck.......
....kcck........
...kcck.........
...kCk..........
....k...........
""",
    # RMB secondary: cyan orb with sparkles.
    "icon_ability_rmb": """
................
......kkkk......
....kkcccckk....
...kccwccwcck...
..kcccccccccck..
..kccwccccwcck..
..kccccwwcccck..
..kccccwwcccck..
..kccwccccwcck..
..kcccccccccck..
...kccwccwcck...
....kkcccckk....
......kkkk......
................
................
................
""",
    # R ultimate: violet crown with gold gems.
    "icon_ability_r": """
................
................
..kk........kk..
..kvk......kvk..
..kvvk.kk.kvvk..
..kvvvkggkvvvk..
..kvvvgGGgvvvk..
..kvvvgGggvvvk..
..kvvvgGGgvvvk..
..kvvvvggvvvvk..
..kvvvvvvvvvvk..
...kkkkkkkkkk...
................
................
................
................
""",
    # F summoner: cyan rift ring.
    "icon_summoner_f": """
................
......kkkk......
....kkcccckk....
...kcckkkkcck...
..kcck....kcck..
..kck..kk..kck..
.kcck.kcck.kcck.
.kck..kcck..kck.
.kck..kcck..kck.
.kcck.kcck.kcck.
..kck..kk..kck..
..kcck....kcck..
...kcckkkkcck...
....kkcccckk....
......kkkk......
................
""",
    # V summoner: steel-cyan shield.
    "icon_summoner_v": """
................
....kkkkkkkk....
...kbsssssssbk..
..kssssssssssk..
..ksswwsswwssk..
..ksswwsswwssk..
..kssssssssssk..
..kssssssssssk..
..kssssssssssk..
...kssssssssk...
...kssssssssk...
....kssssssk....
.....kssssk.....
......kssk......
.......kk.......
................
""",
    # Keystone: violet gem.
    "icon_keystone": """
................
.......kk.......
......kvvk......
.....kvwvvk.....
....kvwvvvvk....
...kvwvvvvvvk...
..kvwvvvvvvvvk..
..kvvvvvvvvvvk..
..kvvvvvvvvvVk..
...kvvvvvvvvk...
....kvvvvvvk....
.....kvvvvk.....
......kvVk......
.......kk.......
................
................
""",
    # Gold coin.
    "icon_gold": """
................
......kkkk......
....kkggggkk....
...kggwwggggk...
..kggwggggggGk..
..kgwggggggGGk..
.kgggggggggGGGk.
.kgggggggggGGGk.
.kgggggggggGGGk.
.kgggggggggGGGk.
..kgggggggGGGk..
..kGgggggGGGGk..
...kGGGGGGGGk...
....kkGGGGkk....
......kkkk......
................
""",
    # Silver coin with an embossed diamond.
    "icon_silver": """
................
......kkkk......
....kksssskk....
...ksswwssssk...
..ksswssssssSk..
..kswssssssSSk..
.ksssssssssSSSk.
.kssssSSSSsSSSk.
.ksssSwwwwSSSSk.
.kssswwwSwwSSSk.
..ksssSwwSsSSk..
..kSsssSSsSSSk..
...kSSSSSSSSk...
....kkSSSSkk....
......kkkk......
................
""",
    # Treasure chest.
    "icon_chest": """
................
...kkkkkkkkkk...
..knnnnnnnnnnk..
..knNnnnnnnNnk..
..knnnnnnnnnnk..
.kkkkkkkkkkkkkk.
.kggggggggggggk.
.kggkkkkkkkkggk.
.kggkNNNNNNkggk.
.kggkNgNNgNkggk.
.kggkNNNNNNkggk.
.kggkkkkkkkkggk.
.kggggggggggggk.
..kkkkkkkkkkkk..
................
................
""",
    # Shrine obelisk.
    "icon_shrine": """
................
.......kk.......
......kvvk......
......kvwk......
.....kvwwvk.....
.....kvwwvk.....
.....kvvvvk.....
....kvvvvvvk....
....kvvvvvvk....
...kvvvvvvvvk...
..kkkkkkkkkkkk..
..kssssssssssk..
..ksSssssssSsk..
..kkkkkkkkkkkk..
................
................
""",
    # Boss skull.
    "icon_boss": """
................
......kkkk......
....kksssskk....
...ksswwwwssk...
..kswwwwwwwwsk..
..kswwkwwkwwsk..
..kswwkwwkwwsk..
..kswwwwwwwwsk..
..kswkkwwkkswk..
...kswwwwwwsk...
....kswkkwsk....
.....kksskk.....
......kkkk......
................
................
................
""",
    # Drakes.
    "icon_drake_ember": """
................
........kk......
.......kok......
......kook......
......koook.....
.....koooook....
....koooooook...
....kooowooook..
...kooowwwoook..
...koowwwwwoook.
...koowwwwwoook.
...kooowwwoook..
....koooooook...
.....kkooook....
.......kkkk.....
................
""",
    "icon_drake_tide": """
................
.......kk.......
......kbbk......
.....kbbbbk.....
....kbbbbbbk....
....kbwbbbbk....
...kbbwbbbbbk...
...kbwbbbbbbk...
...kbbbbbbbbk...
...kbbbbbbbbk...
....kbbbbbbk....
....kbbbbbbk....
.....kbbbbk.....
......kkkk......
................
................
""",
    "icon_drake_terra": """
................
................
.......kk.......
......kwwk......
.....kwwwwk.....
....kwwwwwwk....
...kwwkkkkwwk...
..kwweeeeeewwk..
.keeeeeeeeeeeek.
.keeeeeeeeeeeek.
.kkkkkkkkkkkkkk.
................
................
................
................
................
""",
    "icon_drake_storm": """
................
.....kkkkkk.....
...kksssssskk...
..ksSssssssSsk..
..kssssssssssk..
...kkkkkkkkkk...
.......kck......
......kcck......
.....kccccck....
........kcck....
.......kcck.....
......kcck......
.....kcck.......
.....kCk........
................
................
""",
    # Heart.
    "icon_heart": """
................
...kkk....kkk...
..krrrk..krrrk..
.krwwrrkkrrrrrk.
.krwwrrrrrrrrrk.
.krrrrrrrrrrrrk.
.krrrrrrrrrrrrk.
..krrrrrrrrrrk..
...krrrrrrrrk...
....krrrrrrk....
.....krrrrk.....
......krrk......
.......kk.......
................
................
................
""",
    # Speedometer boot with motion lines.
    "icon_speed": """
................
................
.......kkkk.....
......knnnnk....
......knnnnk....
......knnnnk....
......knnnnkk...
......knnnnnnk..
......knnnnnnnk.
......knnnnnnk..
......kkkkkkkk..
................
..kk.kk.kk......
..kc.ck.ck......
................
................
""",
    # Refresh: circular arrows with gold heads.
    "icon_refresh": """
................
.....kkkkkk.....
...kkcccccckkk..
..kkcc....kkck..
..kcc.....kck...
.kcc.......kk...
.kc.............
.kc.............
.kc.............
.kcc............
..kcc.......kk..
..kkcc....kkck..
...kkcccccckkk..
.....kkkkkk.....
................
................
""",
    # Banish: crossed-out circle.
    "icon_banish": """
................
.....kkkkkk.....
....krrrrrrk....
...krrk..krrk...
..krrkk..kkrrk..
..krk.kkkk.krk..
..krk..kk..krk..
..krk..kk..krk..
..krk.kkkk.krk..
..krrkk..kkrrk..
...krrk..krrk...
....krrrrrrk....
.....kkkkkk.....
................
................
................
""",
    # Skip: double fast-forward.
    "icon_skip": """
................
....k....k......
...kck..kck.....
..kcck.kcck.....
.kccck.kccck....
kcccckkcccck....
kcccckkcccck....
.kccck.kccck....
..kcck.kcck.....
...kck..kck.....
....k....k......
................
................
................
................
................
""",
    # Shop: merchant coin bag.
    "icon_shop": """
................
.......kk.......
......kggk......
.....kggggk.....
....kggggggk....
...kgwgggggggk..
...kggggggggk...
...kggkkkkggk...
...kgkwwwwkgk...
...kgkwwwwkgk...
...kggkkkkggk...
...kggggggggk...
....kkkkkkkk....
................
................
................
""",
    # Portal: swirling rift gate.
    "icon_portal": """
................
....kkkkkkkk....
...kvvvvvvvvk...
..kvkkkkkkkkvk..
..kvkcccccckvk..
.kvkcccccccckvk.
.kvkcckkkkcckvk.
.kvkcckkkkcckvk.
.kvkcccccccckvk.
..kvkcccccckvk..
..kvkkkkkkkkvk..
...kvvvvvvvvk...
....kkkkkkkk....
................
................
................
""",
    # Pot: breakable clay pot with a gold band.
    "icon_pot": """
................
.....kkkkkk.....
....knnnnnnk....
...knNNNNNNnk...
...knggggggnk...
...knggggggnk...
...knnnnnnnnk...
...knNnnnnNnk...
...knnnnnnnnk...
....knnnnnnk....
.....kkkkkk.....
................
................
................
................
................
""",
    # Clock: stopwatch.
    "icon_clock": """
................
.......kk.......
......kggk......
.....kkkkkk.....
....kcccccck....
...kcc....cck...
...kc..kk..ck...
...kc.kkkk.ck...
...kc.kkkk.ck...
...kcc.kk.cck...
....kcc..cck....
.....kcccck.....
......kkkk......
................
................
................
""",
    # Lock: padlock.
    "icon_lock": """
................
......kkkk......
....kk....kk....
....k......k....
...kkkkkkkkkk...
...kggggggggk...
...kggggggggk...
...kgggkkgggk...
...kgggkkgggk...
...kggggggggk...
...kggggggggk...
...kkkkkkkkkk...
................
................
................
................
""",
    # Check: lime tick.
    "icon_check": """
................
................
............kk..
...........kek..
..........kek...
.........kek....
..kk....kek.....
..kek..kek......
...kekkek.......
....keeek.......
.....kkk........
................
................
................
................
................
""",
    # Chevrons.
    "icon_arrow_l": """
................
................
.......kk.......
......kck.......
.....kck........
....kck.........
...kck..........
...kck..........
....kck.........
.....kck........
......kck.......
.......kk.......
................
................
................
................
""",
    "icon_arrow_r": """
................
................
.......kk.......
.......kck......
........kck.....
.........kck....
..........kck...
..........kck...
.........kck....
........kck.....
.......kck......
.......kk.......
................
................
................
................
""",
    # Dice: d6 with pips.
    "icon_dice": """
................
...kkkkkkkkkk...
...kwwwwwwwwk...
...kwkkwwkkwk...
...kwkkwwkkwk...
...kwwwwwwwwk...
...kwwkkkkwwk...
...kwwkkkkwwk...
...kwkkwwkkwk...
...kwkkwwkkwk...
...kwwwwwwwwk...
...kkkkkkkkkk...
................
................
................
................
""",
    # Powerup: sparkling star.
    "icon_powerup": """
................
.......kk.......
.......kyk......
......kyyyk.....
..kkkkkyyykkkk..
..kyyyyyyyyyyk..
...kyyyyyyyyk...
....kyyyyyyk....
....kyyyyyyk....
...kyyykkyyyk...
..kyyyk..kyyyk..
..kyk......kyk..
..kk........kk..
................
................
................
""",
}

ICON_SIZE = 16
ICON_SCALE = 2


def render_icon(name, rows):
    c = Canvas(ICON_SIZE * ICON_SCALE, ICON_SIZE * ICON_SCALE)
    palette = ICON_PALETTES
    lines = [line for line in rows.strip("\n").split("\n")]
    if len(lines) > ICON_SIZE:
        raise ValueError("%s has %d rows (max %d)" % (name, len(lines), ICON_SIZE))
    for gy, line in enumerate(lines):
        if len(line) > ICON_SIZE:
            raise ValueError("%s row %d is %d wide (max %d)" % (name, gy, len(line), ICON_SIZE))
        for gx, char in enumerate(line):
            if char == ".":
                continue
            color = palette.get(char)
            if color is None:
                raise ValueError("%s uses unknown palette char %r" % (name, char))
            c.rect(gx * ICON_SCALE, gy * ICON_SCALE, ICON_SCALE, ICON_SCALE, color)
    c.save(name)


# --------------------------------------------------------------------- main


def build_all(write_meta=True):
    global WRITE_META
    WRITE_META = write_meta

    make_panel("panel_dark", SLATE_RIM, SLATE_FACE)
    make_panel("panel_wood", WOOD_RIM, WOOD_FACE)
    make_slot()
    make_button("button_gold", GOLD, GOLD_HI, GOLD_LO)
    make_button("button_gold_hover", GOLD_HI, WHITE, GOLD, glow=CYAN_HI)
    make_button_pressed()
    make_button("button_cyan", CYAN, CYAN_HI, CYAN_LO)
    make_button("button_cyan_hover", CYAN_HI, WHITE, CYAN, glow=GOLD_HI)
    make_button("button_disabled", GREY, GREY, GREY_DEEP, disabled=True)
    make_banner()

    for name, color in RARITY.items():
        make_card(name, color)

    make_bar("bar_hp", (226, 58, 72, 255), (255, 128, 128, 255), (132, 26, 38, 255), segmented=True)
    make_bar("bar_shield", (66, 160, 240, 255), (150, 220, 255, 255), (30, 80, 140, 255), glow=True)
    make_bar("bar_xp", (58, 208, 226, 255), (150, 246, 255, 255), (24, 110, 130, 255), glow=True)
    make_bar("bar_boss", (176, 58, 220, 255), (240, 130, 255, 255), (92, 22, 120, 255), 20, glow=True)
    make_bar("bar_recall", (238, 168, 46, 255), (255, 226, 130, 255), (150, 92, 10, 255))
    make_minimap_frame()

    for name, rows in ICONS.items():
        render_icon(name, rows)

    if WRITE_META:
        write_folder_meta()


def main(argv):
    if Image is None:
        print("Pillow is required: python -m pip install pillow")
        return 1
    write_meta = "--no-meta" not in argv
    build_all(write_meta)
    files = sorted(f for f in os.listdir(OUT_UI) if f.endswith(".png"))
    print("Generated %d PNGs%s in %s" % (len(files), "" if write_meta else " (no metas)", OUT_UI))
    for f in files:
        print("  " + f)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
