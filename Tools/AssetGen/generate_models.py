#!/usr/bin/env python3
"""Rift Survivors low-poly OBJ model generator.

Deterministic, pure Python standard library.  Every model is a fixed stack of
convex primitives (boxes, frustums, pyramids, prisms, octahedra, cylinders)
placed with per-part transforms - no randomness at all, so repeated runs are
byte-identical.

Output rules (from Docs/MEGABONK_CONTRACT.md):
  * Y-up, pivot at the feet/base, flat-shaded faces with outward normals,
    simple per-face planar UVs.
  * One .obj per model, no .mtl (materials are assigned at runtime).
  * Each mesh is written to Resources for runtime loading
    (Resources.Load path "Art/Models/<name>") and copied to the Art folder
    for the asset manifest.

Usage:
    python Tools/AssetGen/generate_models.py
"""

from __future__ import annotations

import math
import os

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES_MODELS = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Resources", "Art", "Models")
ART_MODELS = os.path.join(PROJECT_ROOT, "Assets", "Rift", "Art", "Models")

# Exact model names locked by the asset path manifest in the contract.
REQUIRED = [
    "char_knight", "char_fox", "char_skelly", "char_brawler", "char_mage", "char_climber",
    "enemy_slime", "enemy_goblin", "enemy_skeleton", "enemy_brute", "enemy_bomber",
    "enemy_wisp", "enemy_miniboss", "enemy_stage_boss",
    "prop_pine_tree", "prop_cactus", "prop_rock", "prop_pot_normal", "prop_pot_silver",
    "prop_chest", "prop_shrine_charge", "prop_shrine_greed", "prop_shrine_curse",
    "prop_statue_moai", "prop_duplicator", "prop_boss_portal",
    "wpn_sword", "wpn_bow", "wpn_bone", "wpn_staff", "wpn_hammer", "wpn_aura_ring",
    "pickup_xp_gem", "pickup_coin", "pickup_silver", "pickup_powerup_orb",
]


# ------------------------------------------------------------------ primitives
# Every primitive is centred on the origin and returns a list of polygon faces
# (each face is a list of (x, y, z) points).  Winding is fixed automatically by
# MeshBuilder.add() using an outward-normal test, so primitives only need to be
# convex shells.

def prim_box(w, h, d):
    hx, hy, hz = w / 2.0, h / 2.0, d / 2.0
    v = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz),
         (-hx, hy, -hz), (hx, hy, -hz), (hx, hy, hz), (-hx, hy, hz)]
    return [
        [v[0], v[1], v[2], v[3]],
        [v[4], v[7], v[6], v[5]],
        [v[0], v[4], v[5], v[1]],
        [v[1], v[5], v[6], v[2]],
        [v[2], v[6], v[7], v[3]],
        [v[3], v[7], v[4], v[0]],
    ]


def prim_frustum(base_w, base_d, top_w, top_d, h):
    hy = h / 2.0
    b = [(-base_w / 2, -hy, -base_d / 2), (base_w / 2, -hy, -base_d / 2),
         (base_w / 2, -hy, base_d / 2), (-base_w / 2, -hy, base_d / 2)]
    t = [(-top_w / 2, hy, -top_d / 2), (top_w / 2, hy, -top_d / 2),
         (top_w / 2, hy, top_d / 2), (-top_w / 2, hy, top_d / 2)]
    faces = [[b[3], b[2], b[1], b[0]], [t[0], t[1], t[2], t[3]]]
    for i in range(4):
        j = (i + 1) % 4
        faces.append([b[i], b[j], t[j], t[i]])
    return faces


def prim_pyramid(base_w, base_d, h):
    hy = h / 2.0
    b = [(-base_w / 2, -hy, -base_d / 2), (base_w / 2, -hy, -base_d / 2),
         (base_w / 2, -hy, base_d / 2), (-base_w / 2, -hy, base_d / 2)]
    apex = (0.0, hy, 0.0)
    return [[b[3], b[2], b[1], b[0]]] + [[b[i], b[(i + 1) % 4], apex] for i in range(4)]


def prim_prism(w, h, d):
    """Triangular prism: ridge along +Z, flat bottom at -h/2."""
    hx, hy, hz = w / 2.0, h / 2.0, d / 2.0
    a, b, c = (-hx, -hy, -hz), (hx, -hy, -hz), (0.0, hy, -hz)
    a2, b2, c2 = (-hx, -hy, hz), (hx, -hy, hz), (0.0, hy, hz)
    return [
        [a, b, c], [b2, a2, c2],
        [a, c, c2, a2], [c, b, b2, c2], [b, a, a2, b2],
    ]


def prim_octa(rx, ry, rz):
    top, bot = (0.0, ry, 0.0), (0.0, -ry, 0.0)
    eq = [(rx, 0.0, 0.0), (0.0, 0.0, rz), (-rx, 0.0, 0.0), (0.0, 0.0, -rz)]
    faces = []
    for i in range(4):
        j = (i + 1) % 4
        faces.append([eq[i], eq[j], top])
        faces.append([eq[j], eq[i], bot])
    return faces


def prim_cylinder(r, h, n=8):
    hy = h / 2.0
    ring = [(r * math.cos(2 * math.pi * i / n), -hy, r * math.sin(2 * math.pi * i / n))
            for i in range(n)]
    top = [(x, hy, z) for x, _, z in ring]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append([ring[i], ring[j], top[j], top[i]])
    faces.append(list(reversed(ring)))
    faces.append(top)
    return faces


# --------------------------------------------------------------- mesh builder

def _avg(points):
    n = float(len(points))
    return (sum(p[0] for p in points) / n,
            sum(p[1] for p in points) / n,
            sum(p[2] for p in points) / n)


def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _newell(face):
    """Robust polygon normal (unnormalised)."""
    nx = ny = nz = 0.0
    for i in range(len(face)):
        x1, y1, z1 = face[i]
        x2, y2, z2 = face[(i + 1) % len(face)]
        nx += (y1 - y2) * (z1 + z2)
        ny += (z1 - z2) * (x1 + x2)
        nz += (x1 - x2) * (y1 + y2)
    return (nx, ny, nz)


def _normalize(v):
    length = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    if length < 1e-12:
        return None
    return (v[0] / length, v[1] / length, v[2] / length)


def _rotation_matrix(rx, ry, rz):
    """Euler XYZ in degrees, applied X then Y then Z (R = Rz * Ry * Rx)."""
    rx, ry, rz = math.radians(rx), math.radians(ry), math.radians(rz)
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)
    return (
        (cz * cy, cz * sy * sx - sz * cx, cz * sy * cx + sz * sx),
        (sz * cy, sz * sy * sx + cz * cx, sz * sy * cx - cz * sx),
        (-sy, cy * sx, cy * cx),
    )


def _apply(m, p):
    return (m[0][0] * p[0] + m[0][1] * p[1] + m[0][2] * p[2],
            m[1][0] * p[0] + m[1][1] * p[1] + m[1][2] * p[2],
            m[2][0] * p[0] + m[2][1] * p[1] + m[2][2] * p[2])


class MeshBuilder:
    """Accumulates flat-shaded, outward-facing polygons with per-face UVs."""

    def __init__(self, name):
        self.name = name
        self.verts = []
        self.uvs = []
        self.normals = []
        self.faces = []
        self.height = 0.0
        self.width = 0.0
        self.depth = 0.0

    # -- low level ---------------------------------------------------------
    def add(self, faces, pos=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0)):
        matrix = _rotation_matrix(rot[0], rot[1], rot[2])
        source = [p for face in faces for p in face]
        center = _avg(source)
        transformed = [[_add(_apply(matrix, p), pos) for p in face] for face in faces]
        t_center = _add(_apply(matrix, center), pos)
        for face in transformed:
            if len(face) < 3:
                continue
            normal = _normalize(_newell(face))
            if normal is None:
                continue
            if _dot(normal, _sub(_avg(face), t_center)) < 0.0:
                face.reverse()
                normal = (-normal[0], -normal[1], -normal[2])
            self._emit(face, normal)

    def _emit(self, face, normal):
        base = len(self.verts)
        for p in face:
            self.verts.append(p)
            self.normals.append(normal)
        axis = max(range(3), key=lambda i: abs(normal[i]))
        if axis == 0:
            planar = [(p[2], p[1]) for p in face]
        elif axis == 1:
            planar = [(p[0], p[2]) for p in face]
        else:
            planar = [(p[0], p[1]) for p in face]
        us = [u for u, _ in planar]
        vs = [v for _, v in planar]
        u_min, u_max = min(us), max(us)
        v_min, v_max = min(vs), max(vs)
        du = (u_max - u_min) or 1.0
        dv = (v_max - v_min) or 1.0
        for u, v in planar:
            self.uvs.append(((u - u_min) / du, (v - v_min) / dv))
        self.faces.append(tuple(base + i for i in range(len(face))))

    # -- placement helpers (y is the BOTTOM of the part) ---------------------
    def box(self, w, h, d, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0)):
        self.add(prim_box(w, h, d), (x, y + h / 2.0, z), rot)

    def frustum(self, base_w, base_d, top_w, top_d, h, x=0.0, y=0.0, z=0.0,
                rot=(0.0, 0.0, 0.0)):
        self.add(prim_frustum(base_w, base_d, top_w, top_d, h),
                 (x, y + h / 2.0, z), rot)

    def pyramid(self, base_w, base_d, h, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0)):
        self.add(prim_pyramid(base_w, base_d, h), (x, y + h / 2.0, z), rot)

    def prism(self, w, h, d, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0)):
        self.add(prim_prism(w, h, d), (x, y + h / 2.0, z), rot)

    def octa(self, rx, ry, rz, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0)):
        """y is the CENTRE of the octahedron."""
        self.add(prim_octa(rx, ry, rz), (x, y, z), rot)

    def cyl(self, r, h, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0), n=8):
        self.add(prim_cylinder(r, h, n), (x, y + h / 2.0, z), rot)

    # -- finish ------------------------------------------------------------
    def finish(self, target=None, mode="height"):
        """Re-centre the pivot at the base, then optionally scale to a target."""
        xs = [p[0] for p in self.verts]
        ys = [p[1] for p in self.verts]
        zs = [p[2] for p in self.verts]
        cx = (min(xs) + max(xs)) / 2.0
        cz = (min(zs) + max(zs)) / 2.0
        min_y = min(ys)
        self.verts = [(x - cx, y - min_y, z - cz) for x, y, z in self.verts]
        self.height = max(ys) - min_y
        self.width = max(xs) - min(xs)
        self.depth = max(zs) - min(zs)
        if target:
            if mode == "maxdim":
                current = max(self.width, self.height, self.depth)
            else:
                current = self.height
            if current > 1e-9:
                scale = target / current
                self.verts = [(x * scale, y * scale, z * scale) for x, y, z in self.verts]
                self.height *= scale
                self.width *= scale
                self.depth *= scale

    # -- output ------------------------------------------------------------
    def to_obj(self):
        lines = ["# Rift Survivors generated model - deterministic, do not edit by hand",
                 "o " + self.name]
        for x, y, z in self.verts:
            lines.append("v %.6f %.6f %.6f" % (x, y, z))
        for u, v in self.uvs:
            lines.append("vt %.6f %.6f" % (u, v))
        for nx, ny, nz in self.normals:
            lines.append("vn %.6f %.6f %.6f" % (nx, ny, nz))
        for face in self.faces:
            lines.append("f " + " ".join("%d/%d/%d" % (i + 1, i + 1, i + 1) for i in face))
        return "\n".join(lines) + "\n"


def _add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


# ------------------------------------------------------------------- registry

BUILDERS = []


def model(fn):
    BUILDERS.append(fn)
    return fn


# =============================================================== characters
# Humanish cast: ~1.6-1.8 units tall, readable silhouette at a distance.

@model
def char_knight(m):
    """Armoured knight: helmet crest, pauldrons, visor."""
    for s in (-1, 1):
        m.box(0.17, 0.62, 0.20, x=0.13 * s)          # legs
        m.box(0.21, 0.10, 0.27, x=0.13 * s)          # boots
    m.box(0.50, 0.12, 0.30, y=0.58)                  # belt
    m.box(0.48, 0.50, 0.30, y=0.66)                  # torso
    m.box(0.54, 0.18, 0.34, y=0.80)                  # chest plate
    for s in (-1, 1):
        m.box(0.24, 0.16, 0.32, x=0.36 * s, y=1.04)  # pauldrons
        m.box(0.14, 0.42, 0.16, x=0.36 * s, y=0.62)  # arms
        m.box(0.17, 0.14, 0.19, x=0.36 * s, y=0.50)  # gauntlets
    m.box(0.30, 0.30, 0.30, y=1.18)                  # head
    m.box(0.34, 0.14, 0.34, y=1.46)                  # helm cap
    m.pyramid(0.09, 0.30, 0.26, y=1.60)              # crest
    m.box(0.26, 0.04, 0.03, y=1.28, z=0.155)         # visor slit
    m.finish(1.80)


@model
def char_fox(m):
    """Fox rogue: pointed ears, snout, bushy angled tail."""
    for s in (-1, 1):
        m.box(0.15, 0.55, 0.17, x=0.11 * s)
        m.box(0.16, 0.10, 0.23, x=0.11 * s)          # paws
    m.box(0.40, 0.14, 0.26, y=0.50)                  # hips
    m.box(0.42, 0.42, 0.26, y=0.62)                  # torso
    for s in (-1, 1):
        m.box(0.12, 0.40, 0.14, x=0.26 * s, y=0.66)  # arms
    m.box(0.32, 0.28, 0.30, y=1.04)                  # head
    m.box(0.14, 0.12, 0.18, y=1.10, z=0.20)          # snout
    for s in (-1, 1):
        m.pyramid(0.14, 0.08, 0.30, x=0.10 * s, y=1.30)  # pointed ears
    m.add(prim_frustum(0.18, 0.18, 0.36, 0.36, 0.62), (0.0, 0.78, -0.30), (48, 0, 0))
    m.finish(1.70)


@model
def char_skelly(m):
    """Skeleton hero: bare skull, ribcage, stick limbs."""
    for s in (-1, 1):
        m.box(0.08, 0.72, 0.10, x=0.10 * s)
        m.box(0.11, 0.10, 0.15, x=0.10 * s)          # feet
    m.box(0.28, 0.12, 0.16, y=0.72)                  # pelvis
    m.box(0.08, 0.52, 0.08, y=0.82)                  # spine
    for i in range(3):
        m.box(0.30, 0.06, 0.16, y=0.86 + i * 0.11)   # ribs
    m.box(0.22, 0.06, 0.14, y=1.20)                  # clavicle
    for s in (-1, 1):
        m.box(0.07, 0.46, 0.08, x=0.22 * s, y=0.78)  # arms
        m.box(0.09, 0.12, 0.10, x=0.22 * s, y=0.68)  # hands
    m.box(0.28, 0.26, 0.26, y=1.28)                  # skull
    m.box(0.20, 0.08, 0.20, y=1.22)                  # jaw
    for s in (-1, 1):
        m.box(0.06, 0.05, 0.03, x=0.06 * s, y=1.38, z=0.13)  # eye sockets
    m.finish(1.70)


@model
def char_brawler(m):
    """Brawler: massive fists and shoulders over short legs."""
    for s in (-1, 1):
        m.box(0.22, 0.55, 0.24, x=0.15 * s)
        m.box(0.25, 0.12, 0.30, x=0.15 * s)          # feet
    m.box(0.52, 0.16, 0.30, y=0.52)                  # belt
    m.box(0.62, 0.52, 0.36, y=0.62)                  # chest
    m.box(0.68, 0.14, 0.38, y=1.00)                  # upper chest
    for s in (-1, 1):
        m.box(0.30, 0.24, 0.36, x=0.45 * s, y=1.04)  # shoulders
        m.box(0.18, 0.40, 0.20, x=0.45 * s, y=0.64)  # arms
        m.box(0.24, 0.20, 0.24, x=0.45 * s, y=0.46)  # fists
    m.box(0.26, 0.24, 0.26, y=1.16)                  # head
    m.box(0.10, 0.16, 0.10, y=1.40)                  # topknot
    m.finish(1.75)


@model
def char_mage(m):
    """Mage: long robe, wide hat brim, tall pointed hat, diamond beard."""
    m.frustum(0.56, 0.44, 0.34, 0.28, 1.00)          # robe
    m.box(0.40, 0.08, 0.28, y=0.60)                  # sash
    m.box(0.36, 0.22, 0.24, y=0.92)                  # chest
    for s in (-1, 1):
        m.box(0.11, 0.36, 0.13, x=0.23 * s, y=0.88)  # arms
        m.box(0.12, 0.10, 0.14, x=0.23 * s, y=0.80)  # hands
    m.box(0.26, 0.26, 0.26, y=1.12)                  # head
    m.octa(0.11, 0.15, 0.07, y=1.02, z=0.10)         # beard
    m.box(0.56, 0.06, 0.56, y=1.36)                  # hat brim
    m.pyramid(0.36, 0.36, 0.42, y=1.40)             # pointed hat
    m.finish(1.70)


@model
def char_climber(m):
    """Climber: backpack, bedroll, cap with a brim."""
    for s in (-1, 1):
        m.box(0.15, 0.58, 0.17, x=0.11 * s)
        m.box(0.16, 0.10, 0.23, x=0.11 * s)          # shoes
    m.box(0.40, 0.14, 0.24, y=0.54)                  # hips
    m.box(0.42, 0.46, 0.24, y=0.66)                  # torso
    m.box(0.36, 0.38, 0.18, y=0.72, z=-0.20)         # backpack
    m.box(0.40, 0.10, 0.20, y=1.06, z=-0.18)         # bedroll
    for s in (-1, 1):
        m.box(0.12, 0.38, 0.14, x=0.26 * s, y=0.70)  # arms
    m.box(0.28, 0.26, 0.26, y=1.10)                  # head
    m.frustum(0.34, 0.34, 0.26, 0.26, 0.10, y=1.36)  # cap
    m.box(0.30, 0.04, 0.16, y=1.34, z=0.16)          # brim
    m.finish(1.65)


# ================================================================== enemies
# 0.8-1.4 units tall except the stage boss (~3.5).

@model
def enemy_slime(m):
    """Squat blob with a domed top, eyes and a drip."""
    m.frustum(0.70, 0.70, 0.50, 0.50, 0.45)
    m.frustum(0.50, 0.50, 0.24, 0.24, 0.30, y=0.44)
    for s in (-1, 1):
        m.box(0.09, 0.09, 0.03, x=0.13 * s, y=0.50, z=0.20)  # eyes
    m.box(0.18, 0.04, 0.03, y=0.40, z=0.24)                  # mouth
    m.octa(0.12, 0.08, 0.12, x=0.30, y=0.08)                 # drip blob
    m.finish(0.90)


@model
def enemy_goblin(m):
    """Goblin: oversized sideways ears and a long nose."""
    for s in (-1, 1):
        m.box(0.12, 0.36, 0.14, x=0.09 * s)
    m.box(0.36, 0.14, 0.20, y=0.34)                  # hips
    m.box(0.40, 0.34, 0.22, y=0.46)                  # torso
    for s in (-1, 1):
        m.box(0.10, 0.30, 0.12, x=0.24 * s, y=0.46)  # arms
        m.box(0.12, 0.10, 0.14, x=0.24 * s, y=0.38)  # hands
    m.box(0.26, 0.24, 0.24, y=0.80)                  # head
    m.box(0.12, 0.08, 0.14, y=0.82, z=0.17)          # nose
    for s in (-1, 1):
        m.add(prim_pyramid(0.10, 0.06, 0.34), (0.24 * s, 0.94, 0.0), (0, 0, -55 * s))
    m.finish(1.10)


@model
def enemy_skeleton(m):
    """Small skeleton mob: skull, jaw and two rib bars."""
    for s in (-1, 1):
        m.box(0.06, 0.50, 0.08, x=0.09 * s)
    m.box(0.26, 0.10, 0.14, y=0.50)                  # pelvis
    m.box(0.07, 0.40, 0.07, y=0.58)                  # spine
    for i in range(2):
        m.box(0.24, 0.05, 0.12, y=0.62 + i * 0.10)   # ribs
    for s in (-1, 1):
        m.box(0.06, 0.34, 0.07, x=0.18 * s, y=0.56)  # arms
    m.box(0.24, 0.22, 0.22, y=0.96)                  # skull
    m.box(0.16, 0.06, 0.16, y=0.90)                  # jaw
    m.finish(1.20)


@model
def enemy_brute(m):
    """Brute: slab shoulders far wider than the tiny head."""
    for s in (-1, 1):
        m.box(0.20, 0.45, 0.22, x=0.14 * s)
    m.box(0.56, 0.50, 0.34, y=0.40)                  # torso
    m.box(0.66, 0.20, 0.40, y=0.78)                  # shoulder slab
    for s in (-1, 1):
        m.box(0.34, 0.26, 0.36, x=0.42 * s, y=0.84)  # huge shoulders
        m.box(0.16, 0.36, 0.18, x=0.42 * s, y=0.46)  # arms
        m.box(0.20, 0.16, 0.20, x=0.42 * s, y=0.30)  # fists
    m.box(0.22, 0.20, 0.22, y=0.94)                  # tiny head
    m.finish(1.40)


@model
def enemy_bomber(m):
    """Bomber: round octa body, stubby legs, lit fuse."""
    m.octa(0.34, 0.36, 0.34, y=0.50)                 # round body
    for s in (-1, 1):
        m.box(0.10, 0.20, 0.12, x=0.14 * s)          # legs
        m.box(0.08, 0.12, 0.08, x=0.30 * s, y=0.44)  # hands
        m.box(0.08, 0.08, 0.03, x=0.12 * s, y=0.54, z=0.30)  # eyes
    m.box(0.05, 0.22, 0.05, y=0.82, rot=(0, 0, 12))   # fuse
    m.octa(0.08, 0.08, 0.08, y=1.06)                  # spark
    m.finish(1.00)


@model
def enemy_wisp(m):
    """Wisp: floating orb core with four hanging tendrils."""
    m.octa(0.22, 0.26, 0.22, y=0.90)                 # orb core
    for i in range(4):
        angle = math.radians(90 * i)
        x = 0.12 * math.cos(angle)
        z = 0.12 * math.sin(angle)
        m.add(prim_box(0.05, 0.50, 0.05), (x, 0.62, z),
              (0, math.degrees(angle), 12 if i % 2 else -12))
    m.octa(0.10, 0.10, 0.10, x=0.26, y=0.95)         # side wisps
    m.octa(0.08, 0.08, 0.08, x=-0.24, y=0.80)
    m.finish(1.20)


@model
def enemy_miniboss(m):
    """Mini boss: horned, caped and broader than a brute."""
    for s in (-1, 1):
        m.box(0.22, 0.50, 0.24, x=0.16 * s)
        m.box(0.26, 0.10, 0.30, x=0.16 * s)          # feet
    m.box(0.60, 0.55, 0.36, y=0.44)                  # torso
    m.box(0.72, 0.18, 0.42, y=0.86)                  # shoulder guard
    for s in (-1, 1):
        m.box(0.30, 0.24, 0.34, x=0.48 * s, y=0.92)  # shoulders
        m.box(0.16, 0.40, 0.18, x=0.48 * s, y=0.52)  # arms
    m.box(0.28, 0.26, 0.28, y=1.00)                  # head
    for s in (-1, 1):
        m.pyramid(0.12, 0.10, 0.30, x=0.12 * s, y=1.24, rot=(0, 0, -25 * s))  # horns
    m.add(prim_frustum(0.44, 0.10, 0.16, 0.04, 0.60), (0, 0.55, -0.28), (18, 0, 0))
    m.finish(1.40)


@model
def enemy_stage_boss(m):
    """Stage boss: 3.5-unit horned colossus."""
    for s in (-1, 1):
        m.box(0.50, 1.10, 0.55, x=0.35 * s)          # legs
        m.box(0.56, 0.20, 0.65, x=0.35 * s)          # feet
    m.box(1.30, 0.50, 0.80, y=1.00)                  # pelvis
    m.box(1.50, 1.10, 0.90, y=1.45)                  # torso
    m.box(1.80, 0.30, 1.00, y=2.40)                  # shoulder slab
    for s in (-1, 1):
        m.box(0.80, 0.55, 0.80, x=1.10 * s, y=2.30)  # shoulders
        m.box(0.38, 1.00, 0.42, x=1.10 * s, y=1.30)  # arms
        m.box(0.46, 0.36, 0.46, x=1.10 * s, y=1.00)  # fists
    m.box(0.60, 0.55, 0.55, y=2.65)                  # head
    m.box(0.70, 0.18, 0.62, y=3.12)                  # brow
    for s in (-1, 1):
        m.pyramid(0.22, 0.18, 0.70, x=0.40 * s, y=3.15, rot=(0, 0, -35 * s))  # horns
    m.pyramid(0.50, 0.20, 0.40, y=2.45, z=-0.55)     # back spike
    m.finish(3.50)


# ==================================================================== props
# Scaled to their role in the world.

@model
def prop_pine_tree(m):
    """Tiered pine tree."""
    m.box(0.34, 1.20, 0.34)                          # trunk
    m.pyramid(1.50, 1.50, 1.10, y=0.80)
    m.pyramid(1.20, 1.20, 1.00, y=1.60)
    m.pyramid(0.90, 0.90, 0.90, y=2.30)
    m.pyramid(0.55, 0.55, 0.70, y=2.95)
    m.finish(3.40)


@model
def prop_cactus(m):
    """Saguaro cactus with two raised arms."""
    m.frustum(0.30, 0.30, 0.24, 0.24, 1.10)          # column
    m.frustum(0.24, 0.24, 0.12, 0.12, 0.15, y=1.09)  # cap
    for s in (-1, 1):
        m.box(0.26, 0.14, 0.18, x=0.20 * s, y=0.50)  # elbow
        m.box(0.16, 0.45, 0.18, x=0.36 * s, y=0.60)  # raised arm
        m.frustum(0.16, 0.18, 0.10, 0.12, 0.10, x=0.36 * s, y=1.04)
    m.finish(1.40)


@model
def prop_rock(m):
    """Clustered boulder."""
    m.octa(0.45, 0.32, 0.38, y=0.30)
    m.octa(0.28, 0.22, 0.30, x=0.35, y=0.18)
    m.octa(0.22, 0.30, 0.20, x=-0.30, y=0.20, z=0.10)
    m.finish(0.80)


@model
def prop_pot_normal(m):
    """Clay pot."""
    m.box(0.22, 0.05, 0.22)                          # foot
    m.frustum(0.30, 0.30, 0.40, 0.40, 0.35, y=0.05)  # belly
    m.frustum(0.40, 0.40, 0.26, 0.26, 0.12, y=0.39)  # neck
    m.cyl(0.17, 0.05, y=0.52)                        # rim
    m.finish(0.55)


@model
def prop_pot_silver(m):
    """Silver pot: taller neck, metal band and a lid."""
    m.box(0.24, 0.06, 0.24)
    m.frustum(0.32, 0.32, 0.42, 0.42, 0.36, y=0.06)
    m.box(0.46, 0.06, 0.46, y=0.24)                  # band
    m.frustum(0.42, 0.42, 0.28, 0.28, 0.14, y=0.41)
    m.cyl(0.18, 0.05, y=0.56)
    m.frustum(0.22, 0.22, 0.10, 0.10, 0.10, y=0.61)  # lid
    m.finish(0.60)


@model
def prop_chest(m):
    """Treasure chest with a domed lid and a lock."""
    m.box(0.80, 0.45, 0.50)                          # base
    m.box(0.84, 0.08, 0.54, y=0.10)                  # lower trim
    m.box(0.86, 0.06, 0.56, y=0.43)                  # lid rim
    m.prism(0.80, 0.28, 0.50, y=0.44)                # domed lid
    m.box(0.16, 0.20, 0.08, y=0.28, z=0.28)          # lock
    for s in (-1, 1):
        m.box(0.08, 0.50, 0.54, x=0.36 * s, y=0.04)  # side bands
    m.finish(0.80)


@model
def prop_shrine_charge(m):
    """Charge shrine: pedestal with a floating crystal."""
    m.frustum(0.70, 0.70, 0.50, 0.50, 0.30)
    m.frustum(0.50, 0.50, 0.35, 0.35, 0.50, y=0.29)
    m.box(0.50, 0.10, 0.50, y=0.80)                  # cap
    for s in (-1, 1):
        m.pyramid(0.10, 0.10, 0.30, x=0.20 * s, y=0.90, rot=(0, 0, -20 * s))
    m.octa(0.20, 0.32, 0.20, y=1.25)                 # floating crystal
    m.finish(1.70)


@model
def prop_shrine_greed(m):
    """Greed shrine: pedestal with stacked coins and a gem."""
    m.frustum(0.70, 0.70, 0.50, 0.50, 0.30)
    m.frustum(0.50, 0.50, 0.32, 0.32, 0.50, y=0.29)
    m.box(0.50, 0.10, 0.50, y=0.80)
    m.cyl(0.22, 0.08, y=0.90)
    m.cyl(0.18, 0.08, y=0.98)
    m.octa(0.16, 0.26, 0.16, y=1.30)
    m.finish(1.70)


@model
def prop_shrine_curse(m):
    """Curse shrine: pedestal with a spiked skull orb."""
    m.frustum(0.70, 0.70, 0.50, 0.50, 0.30)
    m.frustum(0.50, 0.50, 0.32, 0.32, 0.50, y=0.29)
    m.box(0.50, 0.10, 0.50, y=0.80)
    m.box(0.24, 0.22, 0.24, y=1.10)                  # skull block
    for s in (-1, 1):
        m.pyramid(0.08, 0.08, 0.26, x=0.18 * s, y=1.06, rot=(0, 0, -40 * s))  # spikes
    m.octa(0.10, 0.14, 0.10, y=1.36)                 # floating flame
    m.finish(1.70)


@model
def prop_statue_moai(m):
    """Moai head statue on a plinth."""
    m.box(0.90, 0.20, 0.80)                          # plinth
    m.box(0.70, 1.80, 0.60, y=0.20)                  # head block
    m.box(0.74, 0.16, 0.66, y=0.20)                  # base lip
    m.box(0.56, 0.50, 0.70, y=0.45)                  # brow mass
    m.box(0.22, 0.70, 0.50, y=1.00, z=0.22)          # nose
    m.box(0.78, 0.16, 0.24, y=0.90, z=0.28)          # brow ridge
    for s in (-1, 1):
        m.box(0.14, 0.60, 0.30, x=0.36 * s, y=0.80, z=0.08)  # ears
    m.box(0.50, 0.16, 0.10, y=1.52, z=0.28)          # mouth
    m.finish(2.20)


@model
def prop_duplicator(m):
    """Duplicator station: machine core between two pods."""
    m.frustum(0.90, 0.90, 0.70, 0.70, 0.30)          # base
    m.box(0.60, 0.70, 0.60, y=0.30)                  # core
    m.box(0.70, 0.10, 0.70, y=0.90)                  # top plate
    m.frustum(0.30, 0.30, 0.60, 0.60, 0.30, y=1.00)  # funnel
    for s in (-1, 1):
        m.cyl(0.14, 0.35, x=0.45 * s, y=0.20)        # pods
        m.octa(0.10, 0.12, 0.10, x=0.45 * s, y=0.62)  # pod gems
    m.octa(0.16, 0.20, 0.16, y=1.45)                 # top orb
    m.finish(1.60)


@model
def prop_boss_portal(m):
    """Boss portal: spiked gate frame around a segmented swirl."""
    for s in (-1, 1):
        m.box(0.40, 2.20, 0.40, x=0.90 * s)          # pillars
        m.box(0.50, 0.30, 0.50, x=0.90 * s)          # pillar bases
        m.pyramid(0.20, 0.20, 0.50, x=0.90 * s, y=2.20)  # spikes
    m.box(2.20, 0.35, 0.45, y=2.05)                  # lintel
    m.box(1.30, 0.20, 0.30, y=2.40)                  # top ornament
    for i in range(6):
        angle = math.radians(60 * i)
        m.add(prim_box(0.50, 0.18, 0.12),
              (0.55 * math.cos(angle), 1.30 + 0.55 * math.sin(angle), 0.0),
              (0, 0, math.degrees(angle)))
    m.finish(2.80)


# ================================================================== weapons

@model
def wpn_sword(m):
    """Straight sword: blade, tip, guard, grip, pommel."""
    m.box(0.05, 0.18, 0.05, y=0.02)                  # grip
    m.octa(0.06, 0.06, 0.06, y=0.02)                 # pommel
    m.box(0.24, 0.05, 0.06, y=0.20)                  # guard
    m.box(0.10, 0.50, 0.02, y=0.25)                  # blade
    m.pyramid(0.10, 0.02, 0.14, y=0.74)              # tip (slight overlap, no coplanar faces)
    m.finish(0.90)


@model
def wpn_bow(m):
    """Recurved bow with a straight string."""
    m.box(0.05, 0.30, 0.05, y=0.25)                  # grip
    for s in (-1, 1):
        m.add(prim_box(0.04, 0.32, 0.04), (0.06 * s, 0.52, 0.0), (0, 0, -20 * s))
        m.add(prim_box(0.04, 0.30, 0.04), (0.15 * s, 0.76, 0.0), (0, 0, -45 * s))
    m.box(0.015, 0.86, 0.015, y=0.08)                # string
    m.finish(0.80)


@model
def wpn_bone(m):
    """Bone club with knobbly ends."""
    m.box(0.08, 0.32, 0.08)                          # shaft
    m.octa(0.16, 0.14, 0.16, y=0.36)                 # head knob
    m.octa(0.10, 0.10, 0.10, x=0.12, y=0.42)
    m.octa(0.09, 0.09, 0.09, x=-0.10, y=0.30)
    m.finish(0.60)


@model
def wpn_staff(m):
    """Mage staff with a pronged orb."""
    m.box(0.05, 0.75, 0.05)                          # shaft
    m.box(0.10, 0.06, 0.10, y=0.70)                  # collar
    m.octa(0.13, 0.16, 0.13, y=0.86)                 # orb
    for s in (-1, 1):
        m.pyramid(0.05, 0.05, 0.18, x=0.08 * s, y=0.78, rot=(0, 0, -30 * s))
    m.finish(0.90)


@model
def wpn_hammer(m):
    """War hammer: long handle, heavy head."""
    m.box(0.06, 0.50, 0.06)                          # handle
    m.octa(0.05, 0.04, 0.05, y=0.02)                 # pommel
    m.box(0.34, 0.18, 0.18, y=0.46)                  # head
    m.box(0.40, 0.06, 0.22, y=0.52)                  # rim
    m.finish(0.75)


@model
def wpn_aura_ring(m):
    """Flat octagonal aura ring with four floating studs."""
    for i in range(8):
        angle = math.radians(45 * i)
        m.add(prim_box(0.26, 0.06, 0.08),
              (0.30 * math.cos(angle), 0.03, 0.30 * math.sin(angle)),
              (0, -math.degrees(angle), 0))
    for i in range(4):
        angle = math.radians(90 * i + 45)
        m.octa(0.05, 0.16, 0.05, x=0.42 * math.cos(angle), y=0.18,
               z=0.42 * math.sin(angle))
    m.finish(0.80, mode="maxdim")


# ================================================================== pickups

@model
def pickup_xp_gem(m):
    """XP gem: upright octahedron."""
    m.octa(0.14, 0.18, 0.14, y=0.18)
    m.finish(0.35)


@model
def pickup_coin(m):
    """Gold coin: standing disc with a centre boss."""
    m.add(prim_cylinder(0.14, 0.04, 10), (0.0, 0.15, 0.0), (90, 0, 0))
    m.octa(0.06, 0.06, 0.06, y=0.15)
    m.finish(0.30)


@model
def pickup_silver(m):
    """Silver shard: small ingot with a crystal on top."""
    m.frustum(0.30, 0.20, 0.22, 0.14, 0.12, y=0.06)
    m.octa(0.10, 0.08, 0.08, y=0.16)
    m.finish(0.30)


@model
def pickup_powerup_orb(m):
    """Powerup orb: glowing core with four fins."""
    m.octa(0.16, 0.20, 0.16, y=0.20)
    for i in range(4):
        angle = math.radians(90 * i + 45)
        m.box(0.06, 0.10, 0.06, x=0.20 * math.cos(angle), y=0.14,
              z=0.20 * math.sin(angle))
    m.finish(0.45)


# ===================================================================== main

def build_all():
    meshes = []
    for builder in BUILDERS:
        mesh = MeshBuilder(builder.__name__)
        builder(mesh)
        meshes.append(mesh)
    return meshes


def write_mesh(mesh, directory):
    os.makedirs(directory, exist_ok=True)
    path = os.path.join(directory, mesh.name + ".obj")
    with open(path, "w", encoding="ascii", newline="\n") as handle:
        handle.write(mesh.to_obj())
    return path


def main():
    meshes = build_all()
    names = [mesh.name for mesh in meshes]
    missing = [name for name in REQUIRED if name not in names]
    extra = [name for name in names if name not in REQUIRED]
    duplicates = sorted({name for name in names if names.count(name) > 1})
    if missing or extra or duplicates:
        raise SystemExit("model name mismatch: missing=%s extra=%s duplicates=%s"
                         % (missing, extra, duplicates))

    total_faces = 0
    total_bytes = 0
    print("[models] %d meshes -> %s" % (len(meshes), RES_MODELS))
    print("[models] %d meshes -> %s (manifest copy)" % (len(meshes), ART_MODELS))
    print("%-22s %6s %6s %7s %7s %7s" % ("name", "faces", "verts", "height", "width", "depth"))
    for mesh in meshes:
        for directory in (RES_MODELS, ART_MODELS):
            path = write_mesh(mesh, directory)
            if directory == RES_MODELS:
                total_bytes += os.path.getsize(path)
        total_faces += len(mesh.faces)
        print("%-22s %6d %6d %7.2f %7.2f %7.2f"
              % (mesh.name, len(mesh.faces), len(mesh.verts),
                 mesh.height, mesh.width, mesh.depth))
    print("[models] done: %d models, %d faces, %.1f KiB per copy"
          % (len(meshes), total_faces, total_bytes / 1024.0))
    print("[models] skipped: none")


if __name__ == "__main__":
    main()
