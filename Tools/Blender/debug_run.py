import bpy
from bpy_extras import anim_utils

action = bpy.data.actions["Run"]
bag = anim_utils.action_ensure_channelbag_for_slot(action, action.slots[0])
fc = next(f for f in bag.fcurves if f.data_path == 'pose.bones["pelvis"].rotation_quaternion')
print("pelvis key frames:", [int(k.co.x) for k in fc.keyframe_points])
print("action range:", tuple(action.frame_range))
