"""Export the animated warrior FBX with the brief's exact Unity-safe settings.

Deliverable goes to Tools/Blender/output/SM_WarriorKnight.fbx (a copy is placed
next to the user's source as SM_WarriorKnight_Anim.fbx - the original is untouched).
"""
import bpy

ARM = bpy.data.objects["RIG_WarriorKnight"]
BODY = bpy.data.objects["SM_WarriorKnight"]
INK = bpy.data.objects["SM_WarriorKnight_Ink"]
COL = bpy.data.objects.get("SM_WarriorKnight_COL")
OUT = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output\SM_WarriorKnight.fbx"

# the collision proxy is a child of the body: detach it so it cannot ride along
col_parent = None
if COL is not None:
    col_parent = COL.parent
    COL.parent = None

bpy.ops.object.select_all(action="DESELECT")
for ob in (ARM, BODY, INK):
    ob.select_set(True)
bpy.context.view_layer.objects.active = ARM

bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=True,
    global_scale=1.0,                        # Transform -> Scale 1.00
    apply_scale_options="FBX_SCALE_ALL",     # Apply Scalings: FBX All
    axis_forward="-Z",                      # Forward -Z, Up Y
    axis_up="Y",
    add_leaf_bones=False,                    # Add Leaf Bones OFF
    bake_anim=True,                         # Bake Animation ON
    bake_anim_use_nla_strips=True,           # NLA Strips ON
    bake_anim_use_all_actions=True,          # All Actions ON
    bake_anim_force_startend_keying=True,    # Force Start/End Keying ON
    bake_anim_simplify_factor=0.0,           # Simplify 0.0
    bake_anim_step=1,
)

if COL is not None:
    COL.parent = col_parent

import os
print("exported:", OUT, os.path.getsize(OUT), "bytes")
