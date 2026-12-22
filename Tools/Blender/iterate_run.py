"""Build three Run phasings as copies of the warrior blend and report where they are saved.

Variant A: seam at passing, with low keys      1 P | 5 C | 6 C-low | 9 P | 13 C | 14 C-low | 17
Variant B: seam at contact, with low keys      1 C | 2 C-low | 6 P | 9 C | 10 C-low | 14 P | 17
Variant D: seam at contact, symmetric spacing   1 C | 5 P | 9 C | 13 P | 17
"""
import importlib.util

import bpy

MODULE = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\animate_warrior.py"
OUT = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output"

spec = importlib.util.spec_from_file_location("anim_mod", MODULE)
anim = importlib.util.module_from_spec(spec)
spec.loader.exec_module(anim)

VARIANTS = {
    "A": ({1: anim.run_passing(True), 5: anim.run_contact(False), 6: anim.run_contact(False, low=True),
           9: anim.run_passing(False), 13: anim.run_contact(True), 14: anim.run_contact(True, low=True)},
          (5, 6, 13, 14)),
    "B": ({1: anim.run_contact(False), 2: anim.run_contact(False, low=True), 6: anim.run_passing(False),
           9: anim.run_contact(True), 10: anim.run_contact(True, low=True), 14: anim.run_passing(True)},
          (1, 2, 9, 10)),
    "D": ({1: anim.run_contact(False), 5: anim.run_passing(False), 9: anim.run_contact(True),
           13: anim.run_passing(True)},
          (1, 9)),
}

ad = anim.AD
for name, (keys, ground) in VARIANTS.items():
    keys[17] = keys[1]
    old = bpy.data.actions.get("Run")
    if old:
        bpy.data.actions.remove(old)
    anim.build_clip("Run", keys, loop=True, ground=ground, floor="all", length=17)
    target = rf"{OUT}\warrior_run_{name}.blend"
    bpy.ops.wm.save_as_mainfile(filepath=target, compress=True, copy=True)
    print("saved variant", name, target)

# restore the main blend's Run (variant A) in the session
anim.main()
