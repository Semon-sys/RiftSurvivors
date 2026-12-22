import bpy

arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
ad.action = None
bpy.context.scene.frame_set(1)
for pb in arm.pose.bones:
    pb.location = (0, 0, 0)
    pb.rotation_quaternion = (1, 0, 0, 0)
bpy.context.view_layer.update()
pb = arm.pose.bones["pelvis"]
print("rest pelvis head:", round(pb.head.z, 4), "bone head_local:", round(arm.data.bones["pelvis"].head_local.z, 4))
pb.location = (0, -0.6, 0)
bpy.context.view_layer.update()
print("with loc (0,-0.6,0): head z =", round(pb.head.z, 4), "delta:", round(pb.head.z - 1.0348, 4))
pb.location = (0.0, 0.0, 0.0)
pb.location.y = -1.0
bpy.context.view_layer.update()
print("with loc y=-1: head z =", round(pb.head.z, 4), "delta:", round(pb.head.z - 1.0348, 4))
print("use_local_location:", arm.data.bones["pelvis"].use_local_location)
print("pelvis parent:", arm.data.bones["pelvis"].parent.name)
