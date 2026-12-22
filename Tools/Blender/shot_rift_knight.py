"""Set up ground, lights, camera and render the Rift Knight; then save the .blend.

Idempotent: re-running replaces the shot setup and re-renders.
The knight itself (RiftKnight collection) is left untouched.
"""
import math
import os

import bpy
import bmesh
from mathutils import Vector

OUTPUT_DIR = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output"
SHOT_OBJECTS = ("Shot_Ground", "Shot_Platform", "Shot_Sun", "Shot_Fill", "Shot_Camera")

os.makedirs(OUTPUT_DIR, exist_ok=True)


def make_mat(name, color, roughness=1.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def look_at(obj, target):
    direction = Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


# ---- purge previous shot objects (and the startup defaults)
scene = bpy.context.scene
for name in SHOT_OBJECTS + ("Cube", "Light", "Camera"):
    ob = bpy.data.objects.get(name)
    if ob:
        bpy.data.objects.remove(ob, do_unlink=True)
for block in list(bpy.data.meshes):
    if block.users == 0:
        bpy.data.meshes.remove(block)

# ---- ground + hex platform
bm = bmesh.new()
bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=20)
me = bpy.data.meshes.new("Shot_Ground")
bm.to_mesh(me)
bm.free()
ground = bpy.data.objects.new("Shot_Ground", me)
ground.location = (0, 0, -0.001)
ground.data.materials.append(make_mat("RK_Ground", (0.13, 0.15, 0.19)))
scene.collection.objects.link(ground)

bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=6,
                      radius1=1.15, radius2=1.15, depth=0.06)
me = bpy.data.meshes.new("Shot_Platform")
bm.to_mesh(me)
bm.free()
for p in me.polygons:
    p.use_smooth = False
platform = bpy.data.objects.new("Shot_Platform", me)
platform.location = (0, 0, -0.031)  # top face flush with z=0
platform.data.materials.append(make_mat("RK_Platform", (0.07, 0.24, 0.26)))
scene.collection.objects.link(platform)

# ---- lights: warm sun from the front right, cool fill from the back left
sun_data = bpy.data.lights.get("Shot_Sun")
if sun_data is None:
    sun_data = bpy.data.lights.new("Shot_Sun", type="SUN")
sun_data.energy = 4.0
sun_data.color = (1.0, 0.96, 0.88)
sun_data.angle = math.radians(2.5)
sun = bpy.data.objects.get("Shot_Sun")
if sun is None:
    sun = bpy.data.objects.new("Shot_Sun", sun_data)
    scene.collection.objects.link(sun)
sun.location = (4, -5, 7)
look_at(sun, (0, 0, 0))

fill_data = bpy.data.lights.get("Shot_Fill")
if fill_data is None:
    fill_data = bpy.data.lights.new("Shot_Fill", type="AREA")
fill_data.energy = 55
fill_data.size = 3.0
fill_data.color = (0.45, 0.70, 1.0)
fill = bpy.data.objects.get("Shot_Fill")
if fill is None:
    fill = bpy.data.objects.new("Shot_Fill", fill_data)
    scene.collection.objects.link(fill)
fill.location = (-2.6, 1.8, 2.2)
look_at(fill, (0, 0, 1.0))

# ---- dark slate world
world = scene.world
if world is None:
    world = bpy.data.worlds.new("RK_World")
    scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
bg.inputs["Color"].default_value = (0.045, 0.055, 0.075, 1.0)
bg.inputs["Strength"].default_value = 1.0

# ---- camera: three-quarter front view of the knight
cam_data = bpy.data.cameras.get("Shot_Camera")
if cam_data is None:
    cam_data = bpy.data.cameras.new("Shot_Camera")
cam_data.lens = 42
cam = bpy.data.objects.get("Shot_Camera")
if cam is None:
    cam = bpy.data.objects.new("Shot_Camera", cam_data)
    scene.collection.objects.link(cam)
cam.location = (2.92, -4.20, 1.60)
look_at(cam, (0, -0.10, 1.00))
scene.camera = cam

# ---- render
engine = next(item.identifier for item in
             bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items
             if "EEVEE" in item.identifier)
scene.render.engine = engine
scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGB"
scene.render.filepath = os.path.join(OUTPUT_DIR, "rift_knight.png")

bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUTPUT_DIR, "rift_knight.blend"),
                            compress=True)
print("render saved: %s" % scene.render.filepath)
print("blend saved: %s" % os.path.join(OUTPUT_DIR, "rift_knight.blend"))
print("engine: %s" % engine)
