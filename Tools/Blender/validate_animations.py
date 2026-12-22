"""Validate the 10 clips at mesh level: floor clipping, weapon arc, loop seams, scale keys.
Also saves the working .blend.
"""
import bpy

ARM = bpy.data.objects["RIG_WarriorKnight"]
BODY = bpy.data.objects["SM_WarriorKnight"]
AD = ARM.animation_data
scene = bpy.context.scene
LOOPS = {"Idle", "Run", "Air_Fall", "Crouch_Slide", "Slide_Loop"}
AIRBORNE = {"Air_Fall"}

rows = []
for action in sorted(bpy.data.actions, key=lambda a: a.name):
    AD.action = action
    if action.slots:
        AD.action_slot = action.slots[0]
    lo, hi = int(action.frame_start), int(action.frame_end)
    mesh_min, mesh_at = 1e9, 0
    weapon_z = []
    first_pose = last_pose = None
    for f in range(lo, hi + 1):
        scene.frame_set(f)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = BODY.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        mz = min(v.co.z for v in mesh.vertices)
        evaluated.to_mesh_clear()
        if mz < mesh_min:
            mesh_min, mesh_at = mz, f
        weapon_z.append(ARM.pose.bones["weapon"].tail.z)
        if f == lo:
            first_pose = [(pb.matrix.to_quaternion().copy(), pb.matrix.translation.copy()) for pb in ARM.pose.bones]
        if f == hi:
            last_pose = [(pb.matrix.to_quaternion().copy(), pb.matrix.translation.copy()) for pb in ARM.pose.bones]
    seam = "-"
    if action.name in LOOPS:
        worst_q = max(q0.rotation_difference(q1).angle for (q0, _), (q1, _) in zip(first_pose, last_pose))
        worst_t = max((t0 - t1).length for (_, t0), (_, t1) in zip(first_pose, last_pose))
        seam = "match" if (worst_q < 0.003 and worst_t < 1e-4) else "MISMATCH(%.4f,%.5f)" % (worst_q, worst_t)
    scale_keys = 0
    for fc in action.fcurves if hasattr(action, "fcurves") else []:
        if "scale" in fc.data_path:
            scale_keys += 1
    rows.append((action.name, lo, hi, round(mesh_min, 3), mesh_at,
                 round(min(weapon_z), 2), round(max(weapon_z), 2),
                 seam if action.name in LOOPS else "-", scale_keys))

print("%-14s %3s-%-3s %7s %4s %6s %6s %8s %5s"
      % ("clip", "lo", "hi", "meshMin", "@f", "wpnLo", "wpnHi", "seam", "scl"))
for r in rows:
    print("%-14s %3d-%-3d %7.3f %4d %6.2f %6.2f %8s %5d" % r)

AD.action = None
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(
    filepath=r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output\warrior_animations.blend",
    compress=True)
print("blend saved: warrior_animations.blend")
