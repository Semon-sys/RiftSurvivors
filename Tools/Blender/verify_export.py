"""Re-import an exported FBX in a disposable background Blender and verify it.

Usage: blender -b --factory-startup -P verify_export.py -- <file.fbx>
"""
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
path = argv[0]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)

objects = list(bpy.data.objects)
armatures = [ob for ob in objects if ob.type == "ARMATURE"]
meshes = [ob for ob in objects if ob.type == "MESH"]
print("objects:", [(ob.name, ob.type) for ob in objects])
print("bones:", [len(a.data.bones) for a in armatures])

# measure the bind pose, not whatever action the importer left active
if armatures:
    armatures[0].data.pose_position = "REST"
    if armatures[0].animation_data:
        armatures[0].animation_data.action = None
    bpy.context.view_layer.update()

mins = [min((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
maxs = [max((ob.matrix_world @ Vector(c))[i] for ob in meshes for c in ob.bound_box) for i in range(3)]
print("REST mesh bounds min=%s max=%s height=%.3f width_x=%.3f depth_y=%.3f"
      % (tuple(round(v, 3) for v in mins), tuple(round(v, 3) for v in maxs),
         maxs[2] - mins[2], maxs[0] - mins[0], maxs[1] - mins[1]))


def fcurves_of(action):
    curves = []
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                curves.extend(bag.fcurves)
    return curves


actions = sorted(bpy.data.actions, key=lambda a: a.name)
print("actions (%d):" % len(actions))
for action in actions:
    lo, hi = action.frame_range
    curves = fcurves_of(action)
    scale_curves = [fc for fc in curves if "scale" in fc.data_path]
    worst = 0.0
    for fc in scale_curves:
        for kp in fc.keyframe_points:
            worst = max(worst, abs(kp.co.y - 1.0))
    print("  %-46s %5.1f-%5.1f  curves=%3d scale_curves=%d max|scale-1|=%.6f"
          % (action.name, lo, hi, len(curves), len(scale_curves), worst))

arm = armatures[0] if armatures else None
if arm:
    print("arm scale:", tuple(round(v, 4) for v in arm.scale))
    print("arm matrix:")
    for row in arm.matrix_world:
        print("   ", tuple(round(v, 4) for v in row))
