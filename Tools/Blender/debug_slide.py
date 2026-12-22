import bpy
from bpy_extras import anim_utils

arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
act = bpy.data.actions["Crouch_Slide"]
ad.action = act
ad.action_slot = act.slots[0]
bpy.context.scene.frame_set(1)
pb = arm.pose.bones["pelvis"]
print("pelvis loc:", tuple(round(v, 3) for v in pb.location),
      "rot:", tuple(round(v, 3) for v in pb.rotation_quaternion))
print("thighR rot:", tuple(round(v, 3) for v in arm.pose.bones["thigh.R"].rotation_quaternion))
bag = anim_utils.action_ensure_channelbag_for_slot(act, ad.action_slot)
print([(fc.data_path.split('"')[1], fc.array_index, round(fc.evaluate(1), 3))
       for fc in bag.fcurves if "pelvis" in fc.data_path and "location" in fc.data_path])
print("bones with loc curves:", sorted({fc.data_path.split('"')[1] for fc in bag.fcurves if fc.data_path.endswith("location")}))
