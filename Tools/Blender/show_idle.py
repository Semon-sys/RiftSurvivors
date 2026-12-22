import bpy

# ---- 1. make the warrior animate in the current tab: Idle as the active action
arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
idle = bpy.data.actions["Idle"]
ad.action = idle
if idle.slots:
    ad.action_slot = idle.slots[0]
scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 49
scene.frame_set(1)

# keep the viewport focused on the warrior
for ob in bpy.data.objects:
    if ob.name.startswith("Shot_") or ob.name == "Preview_Camera" or ob.type in {"CAMERA", "LIGHT"}:
        ob.hide_set(True)

# ---- 2. GPU backend / vsync preferences (fps suspects)
prefs = bpy.context.preferences
system = prefs.system
print("gpu_backend:", getattr(system, "gpu_backend", "n/a"))
view = prefs.view
print("ui_scale:", view.ui_scale, "render_aa:", getattr(view, "render_aa", "n/a"))
edit = prefs.edit
print("use_negative_frames:", edit.use_negative_frames)

bpy.ops.wm.save_as_mainfile(
    filepath=r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output\warrior_animations.blend",
    compress=True)
print("saved: Idle assigned, range 1-49, shot objects hidden")
