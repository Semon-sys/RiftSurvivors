import bpy

arm = bpy.data.objects["RIG_WarriorKnight"]
arm.animation_data.action = None

bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones["pelvis"]
print("pelvis connected before:", eb.use_connect)
print("head before:", tuple(round(v, 4) for v in eb.head))
eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")

for pb in arm.pose.bones:
    pb.location = (0, 0, 0)
    pb.rotation_quaternion = (1, 0, 0, 0)
bpy.context.view_layer.update()

pb = arm.pose.bones["pelvis"]
rest = pb.head.z
pb.location = (0, -0.6, 0)
bpy.context.view_layer.update()
print("rest head: %.4f  with loc -0.6: %.4f  delta: %.4f"
      % (rest, pb.head.z, pb.head.z - rest))
pb.location = (0, 0, 0)
bpy.context.view_layer.update()
print("pelvis connected after:", arm.data.bones["pelvis"].use_connect)
