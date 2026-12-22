"""Create warrior_preview_all.blend: all 10 clips laid out sequentially on one NLA track.

The main working file stays untouched (strips stashed + Idle assigned).
"""
import bpy

ARM = bpy.data.objects["RIG_WarriorKnight"]
AD = ARM.animation_data
SCENE = bpy.context.scene
OUT = r"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\output"

ORDER = ["Idle", "Run", "Jump_Start", "Air_Fall", "Land", "Crouch_Slide",
         "Attack_Bonk", "Hit_React", "Death", "Victory_Emote"]

# build the preview track
track = AD.nla_tracks.new()
track.name = "Preview_All"
start = 1
for name in ORDER:
    action = bpy.data.actions[name]
    strip = track.strips.new(name, int(start), action)
    strip.action_frame_start = action.frame_start
    strip.action_frame_end = action.frame_end
    strip.name = name
    start = strip.frame_end + 8  # small gap between clips
track.mute = False
AD.action = None  # let the NLA stack play

SCENE.frame_start = 1
SCENE.frame_end = int(start)
SCENE.frame_set(1)

bpy.ops.wm.save_as_mainfile(filepath=OUT + r"\warrior_preview_all.blend", compress=True, copy=True)
print("preview file saved: warrior_preview_all.blend  timeline 1-%d" % int(start))
print("clips:", [(s.name, int(s.frame_start), int(s.frame_end)) for s in track.strips])
