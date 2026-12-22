"""Prep the warrior rig for the Megabonk-style animation set (brief section 3).

- Unparent everything from Warrior_Root, apply ALL object transforms
- Re-parent meshes to the armature (identity matrices)
- Wipe the original FBX actions / NLA so only the 10 new clips export
- 30 fps

Idempotent. Run through the agent bridge in the live session.
"""
import bpy

ARM = bpy.data.objects["RIG_WarriorKnight"]
MESHES = [bpy.data.objects[n] for n in ("SM_WarriorKnight", "SM_WarriorKnight_Ink",
                                       "SM_WarriorKnight_COL")]


def deselect_all():
    for ob in bpy.context.selected_objects:
        ob.select_set(False)


# ---- 1. detach from the normalization empty, keeping world transforms
deselect_all()
targets = [ARM] + MESHES
for ob in targets:
    ob.select_set(True)
bpy.context.view_layer.objects.active = ARM
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
for ob in targets:
    ob.select_set(False)
empty = bpy.data.objects.get("Warrior_Root")
if empty:
    bpy.data.objects.remove(empty, do_unlink=True)

# ---- 2. apply ALL object transforms (brief: Ctrl+A -> All Transforms)
for ob in targets:
    ob.select_set(True)
bpy.context.view_layer.objects.active = ARM
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for ob in targets:
    ob.select_set(False)

# ---- 3. re-parent the skinned meshes to the armature (identity)
for mesh in MESHES:
    mesh.parent = ARM
    mesh.matrix_parent_inverse.identity()
    mesh.matrix_world.identity()

# ---- 4. drop the original import actions and NLA tracks
ad = ARM.animation_data
if ad:
    ad.action = None
    for track in list(ad.nla_tracks):
        ad.nla_tracks.remove(track)
for action in list(bpy.data.actions):
    bpy.data.actions.remove(action)

# ---- 5. frame rate
scene = bpy.context.scene
scene.render.fps = 30
scene.render.fps_base = 1.0
scene.frame_start = 1
scene.frame_end = 49

# reset the pose
for pb in ARM.pose.bones:
    pb.location = (0, 0, 0)
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.scale = (1, 1, 1)
bpy.context.view_layer.update()

# ---- report
from mathutils import Vector
mins = [min((ob.matrix_world @ Vector(c))[i] for ob in MESHES if ob.name != "SM_WarriorKnight_COL"
            for c in ob.bound_box) for i in range(3)]
maxs = [max((ob.matrix_world @ Vector(c))[i] for ob in MESHES if ob.name != "SM_WarriorKnight_COL"
            for c in ob.bound_box) for i in range(3)]
print("arm matrix identity:", ARM.matrix_world == ARM.matrix_world.Identity(4))
print("arm scale:", tuple(ARM.scale), "fps:", scene.render.fps)
print("height: %.3fu  min z: %.4f" % (maxs[2] - mins[2], mins[2]))
print("actions left:", len(bpy.data.actions), "nla tracks:", len(ad.nla_tracks) if ad else 0)
print("bone count:", len(ARM.data.bones))
