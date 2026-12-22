"""Render MP4 previews of Idle, Run, Crouch_Slide and Attack_Bonk from a 3/4 rear camera.

Uses Blender's built-in FFmpeg encoder (no external ffmpeg needed).
"""
import os
import shutil

import bpy
from mathutils import Vector

ARM = bpy.data.objects["RIG_WarriorKnight"]
AD = ARM.animation_data
SCENE = bpy.context.scene
OUT = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output\preview"

# 3/4 REAR camera, pulled back so the whole silhouette stays in frame
cam = bpy.data.objects.get("Preview_Camera")
if cam is None:
    cam_data = bpy.data.cameras.new("Preview_Camera")
    cam = bpy.data.objects.new("Preview_Camera", cam_data)
    SCENE.collection.objects.link(cam)
cam.data.lens = 45
cam.location = (4.0, 6.1, 2.2)
direction = Vector((0, 0, 0.95)) - cam.location
cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
SCENE.camera = cam

SCENE.render.resolution_x = 640
SCENE.render.resolution_y = 360
SCENE.render.resolution_percentage = 100
SCENE.eevee.taa_render_samples = 16
SCENE.render.image_settings.media_type = "VIDEO"
SCENE.render.image_settings.file_format = "FFMPEG"
SCENE.render.ffmpeg.format = "MPEG4"
SCENE.render.ffmpeg.codec = "H264"
SCENE.render.ffmpeg.constant_rate_factor = "HIGH"
SCENE.render.ffmpeg.ffmpeg_preset = "GOOD"

# old cropped stills from the tight camera
for name in ("Idle", "Run", "Crouch_Slide", "Attack_Bonk"):
    folder = os.path.join(OUT, name)
    if os.path.isdir(folder):
        shutil.rmtree(folder)

PLAN = {"Slide_Enter": 1, "Slide_Loop": 1, "Slide_Hop_Launch": 1}
for name, step in PLAN.items():
    action = bpy.data.actions[name]
    AD.action = action
    if action.slots:
        AD.action_slot = action.slots[0]
    lo, hi = int(action.frame_start), int(action.frame_end)
    SCENE.frame_start = lo
    SCENE.frame_end = hi - 1  # skip the duplicate loop frame
    SCENE.frame_step = step
    SCENE.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(animation=True)
    print("%s.mp4 rendered" % name)

AD.action = None
SCENE.frame_step = 1
SCENE.frame_start = 1
SCENE.frame_end = 54
SCENE.frame_set(1)
SCENE.render.image_settings.media_type = "IMAGE"
SCENE.render.image_settings.file_format = "PNG"
bpy.ops.wm.save_as_mainfile(
    filepath=r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output\warrior_animations.blend",
    compress=True)
print("preview movies done")
