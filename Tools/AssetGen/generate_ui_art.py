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
# "Sunlit Arcade Dungeon" - exact hex values from the creative-director spec.

INK = (9, 7, 13, 255)               # 09070D outer border / text outline
INK_SOFT = (20, 16, 28, 255)
PLUM = (27, 22, 36, 255)            # 1B1624 panel fill
PLUM_DEEP = (17, 13, 24, 255)       # 110D18 inset well
PLUM_HI = (79, 68, 102, 255)        # 4F4466 top / left bevel
PLUM_EDGE = (45, 38, 61, 255)       # 2D263D secondary button
PLUM_EDGE_HI = (62, 52, 84, 255)    # 3E3454 secondary hover
GOLD = (255, 184, 46, 255)          # FFB82E molten gold CTA
GOLD_TOP = (255, 243, 176, 255)     # FFF3B0
GOLD_HI = (255, 240, 166, 255)      # FFF0A6 gold / hover bevel
GOLD_LO = (158, 83, 0, 255)         # 9E5300
GOLD_DEEP = (143, 86, 0, 255)
CYAN = (56, 232, 255, 255)          # 38E8FF
CYAN_HI = (168, 248, 255, 255)
CYAN_LO = (14, 110, 134, 255)
CRIMSON = (217, 56, 72, 255)        # D93848
CRIMSON_HI = (255, 122, 133, 255)   # FF7A85
CRIMSON_LO = (122, 21, 33, 255)
WHITE = (244, 241, 234, 255)        # F4F1EA warm parchment white

PARCHMENT = (244, 241, 234, 255)
PARCHMENT_DEEP = (185, 175, 200, 255)
EMERALD = (56, 229, 107, 255)
SAPPHIRE = (58, 166, 255, 255)
AMETHYST = (200, 92, 255, 255)
RUBY = (217, 56, 72, 255)
MAGENTA = (255, 92, 200, 255)
LIME = (56, 229, 107, 255)
GREY = (185, 175, 200, 255)
GREY_DEEP = (36, 31, 49, 255)

# frame colour, deep companion (UiTheme.Rarity / RarityDeep)
RARITY = {
    "common": (216, 222, 233, 255),     # D8DEE9 / 4C566A
    "uncommon": (56, 229, 107, 255),    # 38E56B / 176B33
    "rare": (58, 166, 255, 255),        # 3AA6FF / 154D8C
    "epic": (200, 92, 255, 255),        # C85CFF / 5E1D85
    "legendary": (255, 208, 54, 255),   # FFD036 / 8F5600
}

RARITY_DEEP = {
    "common": (76, 86, 106, 255),
    "uncommon": (23, 107, 51, 255),
    "rare": (21, 77, 140, 255),
    "epic": (94, 29, 133, 255),
    "legendary": (143, 86, 0, 255),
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


def slab(c, x, y, w, h, rim, face, hi=None, lo=None, cut=2, rim_depth=2, inset=1):
    """Chunky slab from the spec: 3px ink border + 2px bevel (hi top/left, lo bottom/right).

    Decoration stays inside the 9-slice border so stretching never smears a corner pixel.
    Returns the flat face rectangle.
    """
    hi = hi or PLUM_HI
    lo = lo or INK

    c.rect(x, y, w, h, INK)
    c.cut_corners(x, y, w, h, cut)

    # 2px bevel ring starting after the 3px ink border.
    bx, by = x + 3, y + 3
    bw, bh = w - 6, h - 6
    c.rect(bx, by, bw, bh, lo)
    for i in range(rim_depth):
        c.hline(bx + i, by + i, bw - i * 2, hi)
        c.vline(bx + i, by + i + 1, bh - i * 2 - 2, hi)

    # Flat face, one ink seam between bevel and fill.
    inner = 3 + rim_depth
    c.frame(inner, inner, w - inner * 2, h - inner * 2, INK)
    inner += 1
    face_x, face_y = x + inner, y + inner
    face_w, face_h = w - inner * 2, h - inner * 2
    c.rect(face_x, face_y, face_w, face_h, face)
    c.hline(face_x, face_y, face_w, shade(face, 0.10))
    c.vline(face_x, face_y, face_h, shade(face, 0.06))
    c.hline(face_x, face_y + face_h - 1, face_w, shade(face, -0.28))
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


def make_panel(name, face=PLUM, accent=GOLD, rim_hi=PLUM_HI):
    c = Canvas(64, 64)
    slab(c, 0, 0, 64, 64, PLUM, face, hi=rim_hi, lo=INK, cut=3)

    # Inner trim line and corner rivets, all inside the 18px slice border.
    c.frame(10, 10, 44, 44, shade(rim_hi, -0.30))
    c.frame(11, 11, 42, 42, shade(face, -0.42))
    for (sx, sy) in ((7, 7), (54, 7), (7, 54), (54, 54)):
        stud(c, sx, sy, accent, 3)

    # Subtle plate seams near the edges (still inside the border band).
    c.hline(18, 6, 28, shade(rim_hi, -0.10))
    c.hline(18, 57, 28, shade(face, -0.30))
    c.save(name)


def make_well():
    """Recessed inset well: ink on top/left, plum highlight on bottom/right."""
    c = Canvas(64, 64)
    c.rect(0, 0, 64, 64, PLUM_DEEP)
    c.cut_corners(0, 0, 64, 64, 2)
    c.hline(2, 2, 60, INK)
    c.vline(2, 2, 60, INK)
    c.hline(2, 61, 60, PLUM_HI)
    c.vline(61, 2, 60, PLUM_HI)
    c.rect(4, 4, 56, 56, PLUM_DEEP)
    c.hline(4, 4, 56, shade(PLUM_DEEP, -0.35))
    c.vline(4, 4, 56, shade(PLUM_DEEP, -0.35))
    c.frame(9, 9, 46, 46, shade(PLUM_HI, -0.55))
    c.save("panel_well")


def make_button(name, face, hi, lo, glow=None, pressed=False, disabled=False):
    """Chunky arcade button: ink border, 2px bevel, flat face and optional corner sparks."""
    c = Canvas(64, 40)
    c.rect(0, 0, 64, 40, INK)
    c.cut_corners(0, 0, 64, 40, 2)

    if disabled:
        face = GREY_DEEP
        hi = (58, 52, 72, 255)
        lo = INK

    top, bottom = (lo, hi) if pressed else (hi, lo)

    # 2px bevel ring, then the face.
    c.rect(2, 2, 60, 36, lo)
    c.hline(2, 2, 60, top)
    c.hline(3, 3, 58, top)
    c.vline(2, 2, 36, top)
    c.vline(3, 3, 34, top)

    face_y = 5 if not pressed else 6
    c.rect(4, face_y, 56, 40 - face_y - 4, face)
    c.frame(6, face_y + 2, 52, 40 - face_y - 8, shade(face, -0.30))

    if not disabled and not pressed:
        # Center shine strip plus a soft lower reflection.
        c.hline(10, face_y + 3, 44, shade(hi, 0.28))
        c.hline(10, face_y + 4, 44, shade(hi, 0.10))
        c.hline(10, 34, 44, shade(lo, 0.18))

    if glow is not None:
        # Corner sparks, kept inside the 12px 9-slice band.
        for (gx, gy) in ((4, 4), (58, 4), (4, 34), (58, 34)):
            c.set(gx, gy, glow)
            c.set(gx + (1 if gx < 32 else -1), gy, shade(glow, -0.2))
            c.set(gx, gy + (1 if gy < 20 else -1), shade(glow, -0.2))
    c.save(name)


def make_button_pressed():
    make_button("button_gold_pressed", shade(GOLD, -0.12), GOLD_LO, GOLD_TOP, pressed=True)


def make_slot():
    """Inset icon-slot frame: plum well, bevel and cyan corner tick marks."""
    c = Canvas(32, 32)
    c.rect(0, 0, 32, 32, INK)
    c.cut_corners(0, 0, 32, 32, 1)
    c.rect(2, 2, 28, 28, PLUM_DEEP)
    c.hline(2, 2, 28, INK)
    c.vline(2, 2, 28, INK)
    c.hline(2, 29, 28, PLUM_HI)
    c.vline(29, 2, 28, PLUM_HI)
    c.frame(6, 6, 20, 20, shade(PLUM_HI, -0.35))
    for (x, y) in ((5, 5), (25, 5), (5, 25), (25, 25)):
        c.set(x, y, CYAN_LO)
        c.set(x + 1, y, CYAN_LO)
    c.save("panel_slot")


def make_banner():
    """Ribbon banner: swallowtail ends, gold trim, warm plum body."""
    w, h = 128, 48
    c = Canvas(w, h)
    body = PLUM
    body_hi = PLUM_HI
    body_lo = shade(PLUM, -0.45)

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
    deep = RARITY_DEEP[name]
    hi = shade(rarity, 0.45)
    lo = shade(rarity, -0.5)

    c.rect(0, 0, w, h, INK)
    c.cut_corners(0, 0, w, h, 3)

    # Rarity frame with a lit top/left edge.
    c.rect(2, 2, w - 4, h - 4, rarity)
    c.hline(4, 2, w - 8, hi)
    c.vline(2, 4, h - 8, hi)
    c.hline(4, h - 3, w - 8, lo)
    c.vline(w - 3, 4, h - 8, lo)

    c.rect(5, 5, w - 10, h - 10, INK)
    c.rect(7, 7, w - 14, h - 14, shade(deep, -0.35))
    c.frame(10, 10, w - 20, h - 20, shade(rarity, -0.10))
    c.frame(11, 11, w - 22, h - 22, deep)

    # Warm obsidian-plum face; the rarity lives in the frame, not in a flat colour block.
    c.rect(13, 13, w - 26, h - 26, PLUM)
    c.hline(13, 13, w - 26, shade(PLUM, -0.30))

    # Chunky pixel corner gems (inside the 22px border).
    for (gx, gy) in ((9, 9), (w - 10, 9), (9, h - 10), (w - 10, h - 10)):
        diamond(c, gx, gy, INK, 3)
        diamond(c, gx, gy, rarity, 2)
        c.set(gx - 1, gy - 1, hi)
        c.set(gx, gy - 1, hi)

    # Small mid-edge gems keep the frame readable when stretched tall.
    diamond(c, 7, h // 2, shade(rarity, -0.2), 1)
    diamond(c, w - 8, h // 2, shade(rarity, -0.2), 1)

    if name == "legendary":
        for i in range(7):
            c.set(w - 12 - i, 8 + i, GOLD_HI)
            c.set(w - 13 - i, 8 + i, shade(GOLD, -0.1))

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
    slab(c, 0, 0, 64, 64, PLUM, PLUM_DEEP, hi=PLUM_HI, lo=INK, cut=2)
    c.frame(9, 9, 46, 46, shade(PLUM_HI, -0.4))
    c.frame(10, 10, 44, 44, CYAN_LO)
    for (x, y) in ((7, 7), (53, 7), (7, 53), (53, 53)):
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
    # Shield: steel guard used behind the HUD level badge.
    "icon_shield": """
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

    make_panel("panel_dark")
    make_panel("panel_wood", accent=GOLD_HI, rim_hi=(151, 118, 66, 255))
    make_well()
    make_slot()
    make_button("button_gold", GOLD, GOLD_TOP, GOLD_LO)
    make_button("button_gold_hover", shade(GOLD, 0.16), GOLD_HI, GOLD_LO, glow=CYAN)
    make_button_pressed()
    make_button("button_cyan", PLUM_EDGE, PLUM_HI, INK)
    make_button("button_cyan_hover", PLUM_EDGE_HI, CYAN, INK, glow=CYAN)
    make_button("button_danger", CRIMSON, CRIMSON_HI, CRIMSON_LO)
    make_button("button_disabled", GREY_DEEP, (58, 52, 72, 255), INK, disabled=True)
    make_banner()

    for name, color in RARITY.items():
        make_card(name, color)

    make_bar("bar_hp", CRIMSON, CRIMSON_HI, CRIMSON_LO, segmented=True)
    make_bar("bar_shield", (66, 160, 240, 255), (150, 220, 255, 255), (30, 80, 140, 255), glow=True)
    make_bar("bar_xp", CYAN, (220, 255, 255, 255), CYAN_LO, glow=True)
    make_bar("bar_xp_gold", GOLD, GOLD_TOP, GOLD_LO, glow=True)
    make_bar("bar_boss", (196, 64, 132, 255), (255, 150, 210, 255), (92, 22, 70, 255), 20, glow=True)
    make_bar("bar_recall", GOLD, GOLD_TOP, GOLD_LO)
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
