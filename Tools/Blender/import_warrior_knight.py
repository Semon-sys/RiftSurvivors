"""Import the exact in-game knight asset (char_warrior_custom.fbx) into the live Blender session.

1:1 with the game:
- same FBX mesh/rig the player uses (PlayerController.WarriorResourcePath)
- body = URP Lit equivalent: BaseColor + Emission textures (Point filter), smoothness 0.14
- ink outline shell = unlit near-black (0.012, 0.014, 0.024), backface culled
- normalized like the game: 1.8u tall, feet on the origin (WarriorHeight)

Idempotent: re-running replaces the WarriorKnight collection only.
"""
import os

import bpy
from mathutils import Vector

MODELS = r"C:\Users\PC\Projects\RiftSurvivors\Assets\Rift\Resources\Art\Models"
FBX = os.path.join(MODELS, "char_warrior_custom.fbx")
TEX_BASE = os.path.join(MODELS, "char_warrior_custom_basecolor.png")
TEX_EMIT = os.path.join(MODELS, "char_warrior_custom_emission.png")
COLLECTION = "WarriorKnight"
TARGET_HEIGHT = 1.8  # PlayerController.WarriorHeight
INK = (0.012, 0.014, 0.024)


def purge():
    coll = bpy.data.collections.get(COLLECTION)
    if coll:
        for ob in list(coll.all_objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.collections.remove(coll)
    # leftovers from a previous import that escaped the collection
    for ob in list(bpy.data.objects):
        if ob.name.startswith("char_warrior_custom") or ob.name.startswith("RIG_WarriorKnight"):
            bpy.data.objects.remove(ob, do_unlink=True)
    for arm in list(bpy.data.armatures):
        if arm.users == 0:
            bpy.data.armatures.remove(arm)
    for me in list(bpy.data.meshes):
        if me.users == 0:
            bpy.data.meshes.remove(me)


def load_image(path):
    image = bpy.data.images.get(os.path.basename(path))
    if image is None:
        image = bpy.data.images.load(path, check_existing=True)
    return image


def tex_node(nodes, image):
    node = nodes.new("ShaderNodeTexImage")
    node.image = image
    node.interpolation = "Closest"  # FilterMode.Point in the game
    node.extension = "CLIP"
    return node


def body_material(mat):
    """URP Lit equivalent: BaseMap + EmissionMap, smoothness 0.14, EmissionColor white*1.1."""
    mat.use_nodes = True
    tree = mat.node_tree
    tree.nodes.clear()
    out = tree.nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)
    bsdf = tree.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    base = tex_node(tree.nodes, load_image(TEX_BASE))
    base.location = (-300, 150)
    tree.links.new(base.outputs["Color"], bsdf.inputs["Base Color"])

    emission = tex_node(tree.nodes, load_image(TEX_EMIT))
    emission.location = (-300, -150)
    tree.links.new(emission.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.1
    bsdf.inputs["Roughness"].default_value = 0.86  # 1 - smoothness 0.14
    bsdf.inputs["Metallic"].default_value = 0.0

    mat.use_backface_culling = False
    return mat


def ink_material(mat):
    """URP Unlit ink shell, backface culled so only the outline is visible."""
    mat.use_nodes = True
    tree = mat.node_tree
    tree.nodes.clear()
    out = tree.nodes.new("ShaderNodeOutputMaterial")
    emission = tree.nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (*INK, 1.0)
    emission.inputs["Strength"].default_value = 1.0
    tree.links.new(emission.outputs["Emission"], out.inputs["Surface"])
    mat.use_backface_culling = True
    return mat


def shade(material):
    if material is None:
        return "none"
    if "ink" in material.name.lower():
        ink_material(material)
        return "ink"
    body_material(material)
    return "body"


purge()
scene = bpy.context.scene
coll = bpy.data.collections.new(COLLECTION)
scene.collection.children.link(coll)

before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=FBX)
imported = [ob for ob in bpy.data.objects if ob not in before]
for ob in imported:
    for user_coll in list(ob.users_collection):
        user_coll.objects.unlink(ob)
    coll.objects.link(ob)

bpy.context.view_layer.update()

# ---- normalize like SpawnWarriorModel: 1.8u tall, feet on the origin
roots = [ob for ob in imported if ob.parent is None]
meshes = [ob for ob in imported if ob.type == "MESH"]
mins = [min((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
maxs = [max((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
height = maxs[2] - mins[2]
scale = TARGET_HEIGHT / height

root_empty = bpy.data.objects.get("Warrior_Root")
if root_empty:
    bpy.data.objects.remove(root_empty, do_unlink=True)
root_empty = bpy.data.objects.new("Warrior_Root", None)
root_empty.empty_display_size = 0.5
coll.objects.link(root_empty)
for ob in roots:
    ob.parent = root_empty
    ob.matrix_parent_inverse = root_empty.matrix_world.inverted()
root_empty.scale = (scale, scale, scale)
bpy.context.view_layer.update()
mins = [min((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
root_empty.location = (-0.0, -0.0, -mins[2])
bpy.context.view_layer.update()

# ---- materials + collision proxy hiding
shaded = {}
hidden = []
for ob in imported:
    if "_COL" in ob.name.upper():
        ob.hide_render = True
        ob.hide_viewport = True
        hidden.append(ob.name)
        continue
    if ob.type != "MESH":
        continue
    for slot in ob.material_slots:
        key = slot.material.name if slot.material else "none"
        if key not in shaded:
            shaded[key] = shade(slot.material)

mins = [min((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
maxs = [max((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
tris = sum(len(p.vertices) - 2 for ob in meshes if not ob.hide_render for p in ob.data.polygons)
print("imported %d objects (%d meshes, %d tris), materials %s"
      % (len(imported), len(meshes), tris, shaded))
print("hidden proxies: %s" % hidden)
print("bounds min=(%.3f, %.3f, %.3f) max=(%.3f, %.3f, %.3f) height=%.3fu"
      % (*mins, *maxs, maxs[2] - mins[2]))
