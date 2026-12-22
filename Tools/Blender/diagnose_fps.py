import bpy
import gpu

arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
scene = bpy.context.scene
print("file:", bpy.data.filepath)
print("gpu vendor:", gpu.platform.vendor_get())
print("gpu renderer:", gpu.platform.renderer_get())
print("gpu version:", gpu.platform.version_get())
print("scene fps:", scene.render.fps, "frame:", scene.frame_current, "range:", scene.frame_start, scene.frame_end)
print("objects:", len(bpy.data.objects), "meshes:", len(bpy.data.meshes), "actions:", len(bpy.data.actions))
print("active action:", ad.action.name if ad and ad.action else None)
print("nla tracks:", [(t.name, t.mute) for t in ad.nla_tracks] if ad else None)
print("armature hide:", arm.hide_viewport, arm.hide_get())
