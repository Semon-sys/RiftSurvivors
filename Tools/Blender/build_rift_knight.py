"""Build a chunky low-poly Rift Knight in the live Blender session (via the agent bridge).

Style: RiftSurvivors art style - low-poly, flat-shaded, chunky proportions,
oversized sword + helmet silhouette, jewel tones on dark slate.
Pivot at the feet (z=0), facing Blender -Y (exports as Unity +Z forward), ~1.8u tall.

Idempotent: re-running removes and rebuilds the knight only.
"""
import math

import bpy
import bmesh
from mathutils import Vector

COLLECTION = "RiftKnight"
ROOT = "RiftKnight_Root"


# ---------------------------------------------------------------- materials
def make_mat(name, color, metallic=0.0, roughness=0.85, emission=None, emission_strength=3.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    for emission_name in ("Emission Color", "Emission"):
        socket = bsdf.inputs.get(emission_name)
        if socket is not None:
            socket.default_value = (*emission, 1.0) if emission else (0.0, 0.0, 0.0, 1.0)
            break
    for strength_name in ("Emission Strength",):
        socket = bsdf.inputs.get(strength_name)
        if socket is not None:
            socket.default_value = emission_strength if emission else 0.0
    return mat


MATS = {}
def mat(key):
    if not MATS:
        MATS["armor"] = make_mat("RK_Armor", (0.04, 0.62, 0.55), roughness=0.55)
        MATS["armor_light"] = make_mat("RK_ArmorLight", (0.07, 0.78, 0.70), roughness=0.5)
        MATS["gold"] = make_mat("RK_Gold", (1.0, 0.72, 0.16), metallic=1.0, roughness=0.32)
        MATS["steel"] = make_mat("RK_Steel", (0.74, 0.78, 0.83), metallic=0.85, roughness=0.4)
        MATS["slate"] = make_mat("RK_Slate", (0.10, 0.11, 0.14), roughness=0.9)
        MATS["navy"] = make_mat("RK_Navy", (0.05, 0.22, 0.28), roughness=0.9)
        MATS["dark"] = make_mat("RK_Dark", (0.015, 0.02, 0.03), roughness=1.0)
        MATS["eyes"] = make_mat("RK_Eyes", (0.10, 1.0, 0.92),
                                emission=(0.10, 1.0, 0.92), emission_strength=5.0)
    return MATS[key]


# ---------------------------------------------------------------- helpers
def purge_collection(name):
    coll = bpy.data.collections.get(name)
    if coll:
        for ob in list(coll.objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.collections.remove(coll)
    ob = bpy.data.objects.get(ROOT)
    if ob:
        bpy.data.objects.remove(ob, do_unlink=True)
    for block in list(bpy.data.meshes):
        if block.users == 0:
            bpy.data.meshes.remove(block)
    for block in list(bpy.data.materials):
        if block.users == 0 and block.name.startswith("RK_"):
            bpy.data.materials.remove(block)


def add_box_uvs(me):
    """Deterministic box-projection UVs (one texel-correct island per face axis)."""
    uv_layer = me.uv_layers.new(name="UVMap")
    if not me.vertices:
        return
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    span = [max(hi[i] - lo[i], 1e-6) for i in range(3)]
    for poly in me.polygons:
        axis = max(range(3), key=lambda i: abs(poly.normal[i]))
        u_idx, v_idx = [(1, 2), (0, 2), (0, 1)][axis]
        for loop_index in poly.loop_indices:
            co = me.vertices[me.loops[loop_index].vertex_index].co
            uv_layer.data[loop_index].uv = ((co[u_idx] - lo[u_idx]) / span[u_idx],
                                            (co[v_idx] - lo[v_idx]) / span[v_idx])


def finish_mesh(me, name):
    for p in me.polygons:
        p.use_smooth = False
    add_box_uvs(me)
    return me


def place(name, mesh, loc, rot=None, material=None, parent=None):
    ob = bpy.data.objects.get(name)
    if ob:
        bpy.data.objects.remove(ob, do_unlink=True)
    ob = bpy.data.objects.new(name, mesh)
    ob.location = loc
    if rot is not None:
        ob.rotation_euler = rot
    if material is not None:
        ob.data.materials.append(material)
    if parent is not None:
        ob.parent = parent
    return ob


def part_box(name, size, loc, rot=None, material=None, parent=None, taper_top=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if taper_top:
        h = size[2] / 2.0
        for v in bm.verts:
            if v.co.z > h * 0.55:
                v.co.x *= 0.08
                v.co.y *= 0.08
                v.co.z += h * 0.10
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return place(name, finish_mesh(me, name), loc, rot, material, parent)


def part_hex(name, radius, depth, loc, rot=None, material=None, parent=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=6,
                          radius1=radius, radius2=radius, depth=depth)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return place(name, finish_mesh(me, name), loc, rot, material, parent)


def look_at(obj, target):
    direction = Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


# ---------------------------------------------------------------- build
purge_collection(COLLECTION)
scene = bpy.context.scene
coll = bpy.data.collections.new(COLLECTION)
scene.collection.children.link(coll)

root = bpy.data.objects.new(ROOT, None)
root.empty_display_size = 0.5
coll.objects.link(root)


def link(ob):
    coll.objects.link(ob)
    return ob


# ---- body (feet at z=0, facing -Y; his right = -X, shield side = +X)
for side in (-1, 1):
    link(part_box("Boot_%s" % ("R" if side < 0 else "L"), (0.30, 0.36, 0.20),
                  (side * 0.17, -0.01, 0.10), material=mat("slate"), parent=root))
    link(part_box("Leg_%s" % ("R" if side < 0 else "L"), (0.22, 0.24, 0.26),
                  (side * 0.15, 0.01, 0.32), material=mat("navy"), parent=root))
    link(part_box("Arm_%s" % ("R" if side < 0 else "L"), (0.16, 0.20, 0.44),
                  (side * 0.42, 0.02, 0.865), material=mat("navy"), parent=root))
    link(part_box("Glove_%s" % ("R" if side < 0 else "L"), (0.20, 0.22, 0.16),
                  (side * 0.42, 0.00, 0.58), material=mat("slate"), parent=root))
    link(part_box("Shoulder_%s" % ("R" if side < 0 else "L"), (0.26, 0.30, 0.15),
                  (side * 0.42, 0.02, 1.13), material=mat("armor_light"), parent=root))

link(part_box("Torso", (0.62, 0.42, 0.55), (0, 0.02, 0.825), material=mat("armor"), parent=root))
link(part_box("Belt", (0.66, 0.46, 0.09), (0, 0.02, 0.505), material=mat("slate"), parent=root))
link(part_box("Buckle", (0.10, 0.05, 0.07), (0, -0.215, 0.505), material=mat("gold"), parent=root))
link(part_box("ChestEmblem", (0.16, 0.04, 0.14), (0, -0.20, 0.90), material=mat("gold"), parent=root))

# ---- helmet
link(part_box("Helmet", (0.44, 0.42, 0.42), (0, 0, 1.31), material=mat("steel"), parent=root))
link(part_box("Visor", (0.30, 0.03, 0.10), (0, -0.215, 1.32), material=mat("dark"), parent=root))
for side in (-1, 1):
    link(part_box("Eye_%s" % ("R" if side < 0 else "L"), (0.07, 0.03, 0.05),
                  (side * 0.08, -0.225, 1.33), material=mat("eyes"), parent=root))
link(part_box("Crest", (0.05, 0.34, 0.20), (0, 0.02, 1.62), material=mat("gold"), parent=root))

# ---- oversized sword in his right glove, blade pointing up-forward
sword_root = bpy.data.objects.new("Sword_Root", None)
sword_root.empty_display_size = 0.4
sword_root.location = (-0.42, 0.04, 0.58)
sword_root.parent = root
link(sword_root)
sword_dir = Vector((-0.25, -0.55, 1.5)).normalized()
sword_root.rotation_euler = sword_dir.to_track_quat("Z", "Y").to_euler()

link(part_box("Sword_Handle", (0.07, 0.07, 0.20), (0, 0, 0.0),
              material=mat("slate"), parent=sword_root))
link(part_box("Sword_Pommel", (0.11, 0.11, 0.08), (0, 0, -0.14),
              material=mat("gold"), parent=sword_root))
link(part_box("Sword_Guard", (0.34, 0.08, 0.07), (0, 0, 0.15),
              material=mat("gold"), parent=sword_root))
link(part_box("Sword_Blade", (0.15, 0.05, 1.25), (0, 0, 0.81),
              material=mat("steel"), parent=sword_root, taper_top=True))

# ---- hex shield on his left arm, facing forward
shield = link(part_hex("Shield", 0.34, 0.07, (0.48, -0.28, 0.68),
                       rot=(math.radians(90), 0, math.radians(-12)),
                       material=mat("armor"), parent=root))
link(part_hex("ShieldBoss", 0.10, 0.10, (0.46, -0.35, 0.68),
              rot=(math.radians(90), 0, math.radians(-12)),
              material=mat("gold"), parent=root))

# ---- report
bpy.context.view_layer.update()
knight_objects = [ob for ob in coll.all_objects]
tris = 0
for ob in knight_objects:
    if ob.type == "MESH":
        tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
top = max((ob.matrix_world @ Vector(ob.bound_box[7])).z for ob in knight_objects
          if ob.type == "MESH")
print("built %d objects, %d tris, height %.2fu (pivot z=0, facing -Y)"
      % (len(knight_objects), tris, top))
