import bpy

prefs = bpy.context.preferences
prefs.system.gpu_backend = "OPENGL"
bpy.ops.wm.save_userpref()
print("gpu backend preference saved:", prefs.system.gpu_backend)


def _quit():
    bpy.ops.wm.quit_blender()
    return None


# reply to the bridge first, quit a moment later
bpy.app.timers.register(_quit, first_interval=0.4)
print("quitting Blender in 0.4s - relaunching after")
