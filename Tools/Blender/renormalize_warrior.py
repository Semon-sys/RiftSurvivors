"""Re-normalize the warrior exactly like the game's MeasureBounds (enabled renderers only).

Visible meshes (body + ink outline) -> 1.8u tall, lowest visible point on z=0.
Bakes the correction into the armature and mesh data so object transforms stay identity.
"""
import bpy
from mathutils import Vector

ARM = bpy.data.objects["RIG_WarriorKnight"]
VISIBLE = [bpy.data.objects["SM_WarriorKnight"], bpy.data.objects["SM_WarriorKnight_Ink"]]
ALL = [ARM] + [ob for ob in bpy.data.objects if ob.name.startswith("SM_WarriorKnight")]


def bounds(objects):
    bpy.context.view_layer.update()
    mins = [min((ob.matrix_world @ Vector(c))[i] for ob in objects for c in ob.bound_box) for i in range(3)]
    maxs = [max((ob.matrix_world @ Vector(c))[i] for ob in objects for c in ob.bound_box) for i in range(3)]
    return mins, maxs


mins, maxs = bounds(VISIBLE)
scale = 1.8 / (maxs[2] - mins[2])
ARM.scale = (scale, scale, scale)
ARM.location.z = -mins[2] * scale
bpy.context.view_layer.update()

for ob in bpy.context.selected_objects:
    ob.select_set(False)
for ob in ALL:
    ob.select_set(True)
bpy.context.view_layer.objects.active = ARM
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

mins, maxs = bounds(VISIBLE)
print("scale applied: %.4f  visible height: %.4fu  min z: %.5f" % (scale, maxs[2] - mins[2], mins[2]))
print("arm matrix identity:", ARM.matrix_world == ARM.matrix_world.Identity(4))
