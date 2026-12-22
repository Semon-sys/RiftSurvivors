import bpy

arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
action = bpy.data.actions["Run"]
ad.action = action
ad.action_slot = action.slots[0]
scene = bpy.context.scene

scene.frame_set(1)
first = {pb.name: (pb.matrix.to_quaternion().copy(), pb.matrix.translation.copy()) for pb in arm.pose.bones}
scene.frame_set(17)
for pb in arm.pose.bones:
    q0, t0 = first[pb.name]
    dq = q0.rotation_difference(pb.matrix.to_quaternion()).angle
    dt = (t0 - pb.matrix.translation).length
    if dq > 0.002 or dt > 0.0005:
        print("%-12s dq=%.4f deg dt=%.5f m" % (pb.name, dq * 57.2958, dt))
ad.action = None
