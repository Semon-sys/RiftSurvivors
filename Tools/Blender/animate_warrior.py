"""Author the 10 fun/expressive Megabonk-style clips for RIG_WarriorKnight.

Anti-rigidity rules built into the system:
- OFFSETS: every bone group keys at its own time (hips lead; chest +2; head/arms +3;
  weapon/plume +4), so no limb hits an extreme on the same frame.
- Poses drive the pelvis (drop/tilt/twist) with the chest counter-twisting.
- Explicit overshoot keys and 2-3 frame impact holds; tight key spacing = snappy.
- Asymmetric left/right limbs everywhere.

Conventions (world axes, character faces -Y):
- torso bones point up:  rx>0 lean forward | ry>0 tilt left | rz>0 twist left
- arm/leg bones point down: rx>0 swing backward | rx<0 swing forward
- elbow (forearm): rx<0 bends forward ; knee (shin): rx>0 bends back
- feet: rx>0 toes down | rx<0 toes up ; left side of the body is +X
"""
import math

import bpy
from bpy_extras import anim_utils
from mathutils import Quaternion, Vector

ARM = bpy.data.objects["RIG_WarriorKnight"]
BODY = bpy.data.objects["SM_WarriorKnight"]
AD = ARM.animation_data or ARM.animation_data_create()
SCENE = bpy.context.scene
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
RAD = math.radians
TAU = math.tau

# lag per bone group: hips lead, everything else trails (rule 1)
OFFSETS = {
    "pelvis": 0,
    "thigh.L": 0, "thigh.R": 0, "shin.L": 1, "shin.R": 1,
    "foot.L": 1, "foot.R": 1, "toe.L": 2, "toe.R": 2,
    "spine": 1, "chest": 2, "neck": 2, "head": 3,
    "clavicle.L": 2, "clavicle.R": 2,
    "upper_arm.L": 2, "upper_arm.R": 2,
    "forearm.L": 3, "forearm.R": 3, "hand.L": 3, "hand.R": 3,
    "weapon": 4, "plume": 4, "cape": 4, "tabard": 3,
}


# ------------------------------------------------------------------ helpers
def rest_q(bone):
    return ARM.data.bones[bone].matrix_local.to_quaternion()


def local_rot(bone, rx=0, ry=0, rz=0):
    q = Quaternion(Z, RAD(rz)) @ Quaternion(Y, RAD(ry)) @ Quaternion(X, RAD(rx))
    r = rest_q(bone)
    return r.inverted() @ q @ r


def local_loc(bone, v):
    return rest_q(bone).inverted() @ Vector(v)


def legs(thigh_l=0, shin_l=0, foot_l=0, toe_l=0, thigh_r=0, shin_r=0, foot_r=0, toe_r=0):
    return {
        "thigh.L": {"rx": thigh_l}, "shin.L": {"rx": shin_l},
        "foot.L": {"rx": foot_l}, "toe.L": {"rx": toe_l},
        "thigh.R": {"rx": thigh_r}, "shin.R": {"rx": shin_r},
        "foot.R": {"rx": foot_r}, "toe.R": {"rx": toe_r},
    }


def arms(ua_l=0, out_l=0, el_l=0, ua_r=0, out_r=0, el_r=0):
    return {
        "upper_arm.L": {"rx": ua_l, "ry": out_l}, "forearm.L": {"rx": el_l},
        "upper_arm.R": {"rx": ua_r, "ry": out_r}, "forearm.R": {"rx": el_r},
    }


def torso(lean=0, tilt=0, twist=0, head_pitch=0, head_yaw=0):
    return {
        "pelvis": {}, "spine": {"rx": lean * 0.4, "rz": twist * 0.35},
        "chest": {"rx": lean * 0.6, "ry": tilt, "rz": twist * 0.65},
        "neck": {"rx": -lean * 0.2},
        "head": {"rx": head_pitch - lean * 0.25, "rz": head_yaw},
    }


def secondary(plume=0, cape=0, tabard=0):
    return {"plume": {"rx": plume}, "cape": {"rx": cape}, "tabard": {"rx": tabard}}


def pelvis(z=0.0, x=0.0, y=0.0, rx=0, ry=0, rz=0):
    spec = {"rx": rx, "ry": ry, "rz": rz}
    if z or x or y:
        spec["loc"] = (x, y, z)
    return {"pelvis": spec}


def merge(*parts):
    out = {}
    for part in parts:
        for bone, spec in part.items():
            if isinstance(spec, dict):
                out.setdefault(bone, {}).update(spec)
            else:
                out[bone] = spec
    return out


# ------------------------------------------------------------------ clip builder
def mesh_min_z(frame):
    SCENE.frame_set(frame)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = BODY.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    mz = min(v.co.z for v in mesh.vertices)
    evaluated.to_mesh_clear()
    return mz


def pelvis_curves(action):
    bag = anim_utils.action_ensure_channelbag_for_slot(action, AD.action_slot)
    return [fc for fc in bag.fcurves if fc.data_path == 'pose.bones["pelvis"].location']


def ground_action(action, frames, target=0.004):
    AD.action = action
    if action.slots:
        AD.action_slot = action.slots[0]
    curves = pelvis_curves(action)
    for frame in frames:
        for _ in range(3):
            mz = mesh_min_z(frame)
            delta = target - mz
            if abs(delta) < 0.002:
                break
            local = local_loc("pelvis", (0, 0, delta))
            for fc in curves:
                kp = next((k for k in fc.keyframe_points if abs(k.co.x - frame) < 0.5), None)
                if kp is None:
                    kp = fc.keyframe_points.insert(frame, fc.evaluate(frame))
                kp.co.y += local[fc.array_index]
                fc.update()
    AD.action = None


def sync_loop_seam(action):
    AD.action = action
    if action.slots:
        AD.action_slot = action.slots[0]
    lo, hi = int(action.frame_start), int(action.frame_end)
    cycle = hi - lo
    for fc in pelvis_curves(action):
        value = fc.evaluate(lo)
        for target_frame in (hi, lo - cycle):
            kp = next((k for k in fc.keyframe_points if abs(k.co.x - target_frame) < 0.5), None)
            if kp is not None:
                kp.co.y = value
                fc.update()
    AD.action = None


def clear_floor(action, lo, hi, target=0.004):
    AD.action = action
    if action.slots:
        AD.action_slot = action.slots[0]
    curves = pelvis_curves(action)
    fixed = []
    for _ in range(2):
        changed = False
        for f in range(int(lo), int(hi) + 1):
            mz = mesh_min_z(f)
            if mz < -0.006:
                local = local_loc("pelvis", (0, 0, target - mz))
                for fc in curves:
                    kp = next((k for k in fc.keyframe_points if abs(k.co.x - f) < 0.5), None)
                    if kp is None:
                        kp = fc.keyframe_points.insert(f, fc.evaluate(f))
                    kp.co.y += local[fc.array_index]
                    fc.update()
                fixed.append((f, round(mz, 3)))
                changed = True
        if not changed:
            break
    AD.action = None
    return fixed


def build_clip(name, keys, loop=False, ground=(), floor=None, length=None):
    """keys: {frame: pose}. Loop clips must have their last key equal to the first.
    Every bone keys at frame + OFFSETS[bone] (offset timing)."""
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    AD.action = action

    frames = sorted(keys)
    merged, current = [], {}
    for f in frames:
        current = merge(current, keys[f])
        merged.append((f, dict(current)))

    if loop:
        cycle = frames[-1] - frames[0]
        padded = [(f - cycle, spec) for f, spec in merged]
        padded += merged
        padded += [(f + cycle, spec) for f, spec in merged]
        merged = padded

    per_bone = {}
    snap_frame = None
    for f, spec in merged:
        snap = bool(spec.get("__snap__"))
        if snap:
            snap_frame = f
        for bone, value in spec.items():
            if bone.startswith("__") or not isinstance(value, dict):
                continue
            t = f if snap else f + OFFSETS.get(bone, 0)
            per_bone.setdefault(bone, []).append((t, value))

    previous = {}
    for bone, entries in per_bone.items():
        if snap_frame is not None:
            entries = [e for e in entries if e[0] <= snap_frame]
        pb = ARM.pose.bones[bone]
        for t, value in sorted(entries, key=lambda e: e[0]):
            q = local_rot(bone, value.get("rx", 0), value.get("ry", 0), value.get("rz", 0))
            if bone in previous and q.dot(previous[bone]) < 0:
                q.negate()
            previous[bone] = q.copy()
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=t, group=bone)
            if "loc" in value:
                pb.location = local_loc(bone, value["loc"])
                pb.keyframe_insert("location", frame=t, group=bone)

    slot = AD.action_slot
    bag = anim_utils.action_ensure_channelbag_for_slot(action, slot)
    for fcurve in bag.fcurves:
        for kp in fcurve.keyframe_points:
            kp.interpolation = "BEZIER"
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"

    action.use_frame_range = True
    action.frame_start = frames[0]
    action.frame_end = length if length is not None else frames[-1]

    AD.action = None
    if ground:
        ground_action(action, ground)
    if loop:
        sync_loop_seam(action)
    fixed = []
    if floor is not None:
        lo, hi = (frames[0], action.frame_end) if floor == "all" else floor
        fixed = clear_floor(action, lo, hi)
        if loop:
            sync_loop_seam(action)

    AD.action = None
    print("clip %-14s %2d-%3d  curves %d  grounded %s  floor %s"
          % (name, action.frame_start, action.frame_end, len(bag.fcurves),
             list(ground), fixed if fixed else "clean"))
    return action


# ================================================================== 1. Idle
def idle_keys():
    """Cocky arcade-fighter double-beat bounce with look-around and weapon heft."""
    keys = {}
    for f in range(1, 50, 3):
        t = (f - 1) / 48.0
        dip = 0.5 + 0.5 * math.cos(4 * TAU * t)   # 4 bounces per cycle
        sway = math.sin(2 * TAU * t)              # lateral hip sway
        look = math.sin(TAU * t)                  # one look left-right per cycle
        nod = math.cos(6 * TAU * t)
        keys[f] = merge(
            pelvis(z=-0.02 - 0.05 * dip, x=0.02 * sway, ry=-2 + 3 * sway, rz=5 + 4 * sway),
            legs(thigh_l=-8 - 8 * dip, shin_l=14 + 14 * dip, foot_l=-6 - 6 * dip,
                 thigh_r=-3 - 6 * dip, shin_r=9 + 12 * dip, foot_r=-5 - 5 * dip),
            torso(lean=5 + 3 * dip, head_pitch=-4 + 2 * dip, head_yaw=11 * look),
            {"chest": {"rz": -7 - 5 * sway, "ry": 2 * sway},
             "head": {"ry": 7 - 5 * sway, "rx": -4 - 3 * dip + 2 * nod},
             "clavicle.L": {"ry": -5 * sway - 2 * dip},
             "clavicle.R": {"ry": 5 * sway + 2 * dip}},
            arms(ua_l=8 + 3 * dip, out_l=-22, el_l=-58 + 6 * dip,
                 ua_r=-6 - 4 * dip, out_r=13 + 3 * sway, el_r=-24 - 4 * dip),
            secondary(plume=6 + 6 * dip, cape=3 + 3 * dip, tabard=3 + 2 * dip),
            {"weapon": {"rx": -12 + 8 * dip, "ry": 4 * sway, "rz": 12 + 3 * sway}},
        )
    return keys


# ================================================================== 2. Run
def run_passing(support_left):
    if support_left:
        legspec = legs(thigh_l=12, shin_l=28, foot_l=-2, thigh_r=-32, shin_r=96, foot_r=-10)
        armspec = arms(ua_l=10, out_l=-18, el_l=-48, ua_r=8, out_r=10, el_r=-42)
        hip = pelvis(z=0.05, x=0.035, ry=3, rz=-4)
        chest_rz = 6
    else:
        legspec = legs(thigh_l=-32, shin_l=96, foot_l=-10, thigh_r=12, shin_r=28, foot_r=-2)
        armspec = arms(ua_l=8, out_l=-10, el_l=-42, ua_r=10, out_r=18, el_r=-48)
        hip = pelvis(z=0.05, x=-0.035, ry=-3, rz=4)
        chest_rz = -6
    return merge(
        hip, legspec, armspec,
        torso(lean=21, head_pitch=-5),
        {"chest": {"rz": chest_rz}, "head": {"rz": 5 if support_left else -5}},
        secondary(plume=14, cape=12, tabard=8),
        {"weapon": {"rx": 8}},
    )


def run_contact(left_forward, low=False):
    drop = -0.065 if low else -0.04
    if left_forward:
        legspec = legs(thigh_l=-56, shin_l=16, foot_l=-14, thigh_r=40, shin_r=32, foot_r=30)
        armspec = arms(ua_l=44, out_l=-14, el_l=-40, ua_r=-50, out_r=10, el_r=-36)
        twist, head_yaw = 10, -6
    else:
        legspec = legs(thigh_l=40, shin_l=32, foot_l=30, thigh_r=-56, shin_r=16, foot_r=-14)
        armspec = arms(ua_l=-50, out_l=-10, el_l=-36, ua_r=44, out_r=14, el_r=-40)
        twist, head_yaw = -10, 6
    return merge(
        pelvis(z=drop, rz=twist * 0.8),
        legspec, armspec,
        torso(lean=24, twist=twist, head_pitch=-6),
        {"chest": {"rz": -twist * 1.3}, "head": {"rz": head_yaw, "ry": -3}},
        secondary(plume=22, cape=18, tabard=12),
        {"weapon": {"rx": -6, "ry": 6}},
    )


RUN_KEYS = {
    1: run_contact(False),
    2: run_contact(False, low=True),      # weight acceptance undershoot
    6: run_passing(False),
    9: run_contact(True),
    10: run_contact(True, low=True),
    14: run_passing(True),
    17: None,
}
RUN_KEYS[17] = RUN_KEYS[1]


# ================================================================== 3. Jump_Start
JUMP_KEYS = {
    1: merge(pelvis(z=-0.02, ry=-2, rz=3),
             legs(thigh_l=-8, shin_l=14, foot_l=-6, thigh_r=-3, shin_r=9, foot_r=-5),
             arms(ua_l=8, out_l=-20, el_l=-58, ua_r=-6, out_r=12, el_r=-26),
             torso(lean=6, head_pitch=-3, head_yaw=4),
             secondary(plume=5, cape=3, tabard=2)),
    2: merge(pelvis(z=-0.12, rz=5),
             legs(thigh_l=-35, shin_l=50, foot_l=-15, thigh_r=-40, shin_r=58, foot_r=-16),
             arms(ua_l=22, out_l=-14, el_l=-30, ua_r=28, out_r=8, el_r=-12),
             torso(lean=12, head_pitch=-2),
             secondary(plume=-4, cape=-5, tabard=-3)),
    3: merge(pelvis(z=-0.20, rz=7),
             legs(thigh_l=-62, shin_l=84, foot_l=-24, thigh_r=-66, shin_r=88, foot_r=-25),
             arms(ua_l=46, out_l=-8, el_l=-10, ua_r=48, out_r=6, el_r=-8),
             torso(lean=22, head_pitch=-8),
             secondary(plume=-10, cape=-10, tabard=-6)),
    5: merge(pelvis(z=0.12, rz=10),
             legs(thigh_l=-90, shin_l=24, foot_l=-8, thigh_r=10, shin_r=6, foot_r=18),
             arms(ua_l=-120, out_l=-26, el_l=-12, ua_r=-112, out_r=30, el_r=-8),
             torso(lean=-6, twist=6, head_pitch=-14),
             secondary(plume=26, cape=24, tabard=18),
             {"weapon": {"rx": -24}, "head": {"ry": 5}}),
    6: merge(pelvis(z=0.16, rz=12),
             legs(thigh_l=-96, shin_l=20, foot_l=-6, thigh_r=14, shin_r=4, foot_r=22),
             arms(ua_l=-128, out_l=-30, el_l=-14, ua_r=-120, out_r=34, el_r=-10),
             torso(lean=-8, twist=8, head_pitch=-16),
             secondary(plume=32, cape=30, tabard=22)),
    7: merge(pelvis(z=0.10, rz=8),
             legs(thigh_l=-80, shin_l=40, foot_l=-10, thigh_r=2, shin_r=16, foot_r=12),
             arms(ua_l=-105, out_l=-24, el_l=-22, ua_r=-100, out_r=26, el_r=-18),
             torso(lean=4, twist=4, head_pitch=-10),
             secondary(plume=24, cape=22, tabard=16)),
}


# ================================================================== 4. Air_Fall
def air_keys():
    keys = {}
    for f in range(1, 20, 3):
        t = (f - 1) / 18.0
        kick = math.sin(3 * TAU * t)          # fast leg wiggle
        flutter = math.sin(5 * TAU * t)       # faster plume flutter
        keys[f] = merge(
            pelvis(z=0.03 + 0.01 * kick, x=0.01 * kick, ry=3 * kick, rz=-4),
            legs(thigh_l=-48 - 6 * kick, shin_l=72 + 6 * kick, foot_l=8,
                 thigh_r=18 + 5 * kick, shin_r=30 - 5 * kick, foot_r=22),
            arms(ua_l=-14 + 6 * kick, out_l=-52 - 6 * kick, el_l=-30,
                 ua_r=8 - 6 * kick, out_r=48 + 6 * kick, el_r=-24),
            torso(lean=12, twist=6, head_pitch=-8),
            {"chest": {"rz": -9}, "head": {"ry": 6 + 3 * kick, "rz": -6},
             "clavicle.L": {"ry": -3}, "clavicle.R": {"ry": 3}},
            secondary(plume=16 + 6 * flutter, cape=14 + 4 * flutter, tabard=10),
            {"hand.R": {"rx": 14}, "weapon": {"rx": 14, "ry": -10, "rz": 6 * flutter}},
        )
    return keys


# ================================================================== 5. Land
LAND_KEYS = {
    1: merge(pelvis(z=0.02, rz=-3),
             legs(thigh_l=-30, shin_l=40, foot_l=-4, thigh_r=-24, shin_r=34, foot_r=-2),
             arms(ua_l=-16, out_l=-30, el_l=-26, ua_r=-12, out_r=28, el_r=-22),
             torso(lean=8, head_pitch=-6),
             secondary(plume=18, cape=16, tabard=12)),
    2: merge(pelvis(z=-0.22, rz=-5),
             legs(thigh_l=-58, shin_l=86, foot_l=-18, thigh_r=-54, shin_r=82, foot_r=-16),
             arms(ua_l=-34, out_l=-42, el_l=-16, ua_r=-28, out_r=40, el_r=-14),
             torso(lean=18, head_pitch=2),
             secondary(plume=-12, cape=-14, tabard=-10),
             {"head": {"ry": -4}, "clavicle.L": {"ry": -6}, "clavicle.R": {"ry": 6}}),
    3: merge(pelvis(z=-0.23, rz=-5),
             legs(thigh_l=-60, shin_l=88, foot_l=-18, thigh_r=-56, shin_r=84, foot_r=-16),
             torso(lean=19, head_pitch=3),
             secondary(plume=-4, cape=-6, tabard=-4)),
    5: merge(pelvis(z=0.01, rz=-2),
             legs(thigh_l=-6, shin_l=10, foot_l=-4, thigh_r=-4, shin_r=8, foot_r=-4),
             arms(ua_l=-6, out_l=-16, el_l=-40, ua_r=-4, out_r=14, el_r=-26),
             torso(lean=3, head_pitch=-4),
             secondary(plume=12, cape=9, tabard=6)),
    6: merge(pelvis(z=-0.02, rz=-2),
             legs(thigh_l=-9, shin_l=15, foot_l=-6, thigh_r=-6, shin_r=12, foot_r=-5),
             torso(lean=5, head_pitch=-3),
             secondary(plume=7, cape=5, tabard=3)),
}


# ================================================================== 6. Crouch_Slide
def slide_keys():
    keys = {}
    for f in range(1, 18, 2):
        t = (f - 1) / 16.0
        rattle = math.sin(4 * TAU * t)       # high-speed chassis rattle
        keys[f] = merge(
            pelvis(z=-0.55, rx=-10, ry=-3, rz=6),
            legs(thigh_l=-84, shin_l=10, foot_l=-26, toe_l=-8,
                 thigh_r=-16, shin_r=102, foot_r=30),
            arms(ua_l=-24 + 2 * rattle, out_l=-48, el_l=-14,
                 ua_r=24 - 2 * rattle, out_r=46, el_r=-16),
            torso(lean=-30, twist=-8, head_pitch=14),
            {"chest": {"rz": 10 + 2 * rattle, "rx": -20},
             "head": {"ry": 4 + 2 * rattle, "rz": -5},
             "clavicle.L": {"ry": 2 * rattle}, "clavicle.R": {"ry": -2 * rattle}},
            secondary(plume=-16 + 3 * rattle, cape=-22, tabard=-14 + 2 * rattle),
            {"hand.R": {"rx": 20}, "weapon": {"rx": 10, "rz": 14 + 3 * rattle}},
        )
    return keys


# ================================================================== 7. Attack_Bonk
ATTACK_KEYS = {
    1: merge(pelvis(z=-0.03, rz=-4),
             legs(thigh_l=-12, shin_l=18, foot_l=-6, thigh_r=-6, shin_r=12, foot_r=-6),
             arms(ua_l=-10, out_l=-14, el_l=-34, ua_r=-14, out_r=12, el_r=-30),
             torso(lean=6, head_pitch=-3),
             secondary(plume=4, cape=3, tabard=2),
             {"weapon": {"rx": -10}, "hand.R": {"rx": -8}}),
    4: merge(pelvis(z=-0.01, rz=10, ry=3),
             legs(thigh_l=-18, shin_l=22, foot_l=-6, thigh_r=-4, shin_r=10, foot_r=-8),
             arms(ua_l=-30, out_l=-20, el_l=-46, ua_r=-150, out_r=26, el_r=-40),
             torso(lean=-12, twist=-24, head_pitch=-12, head_yaw=-10),
             {"chest": {"rz": -18, "ry": -4}, "head": {"ry": -6},
              "clavicle.R": {"ry": 10}},
             secondary(plume=-12, cape=-10, tabard=-6),
             {"hand.R": {"rx": -24}, "weapon": {"rx": -30, "ry": 10}}),
    5: merge(pelvis(z=0.0, rz=12, ry=4),
             legs(thigh_l=-20, shin_l=24, foot_l=-6, thigh_r=-2, shin_r=8, foot_r=-8),
             arms(ua_l=-34, out_l=-22, el_l=-48, ua_r=-160, out_r=28, el_r=-42),
             torso(lean=-16, twist=-28, head_pitch=-14, head_yaw=-12),
             {"chest": {"rz": -22}, "clavicle.R": {"ry": 12}},
             secondary(plume=-18, cape=-14, tabard=-9),
             {"weapon": {"rx": -36, "ry": 12}}),
    7: merge(pelvis(z=-0.10, rz=-8),
             legs(thigh_l=-30, shin_l=40, foot_l=-10, thigh_r=-24, shin_r=34, foot_r=-10),
             arms(ua_l=12, out_l=-8, el_l=-16, ua_r=30, out_r=6, el_r=-4),
             torso(lean=30, twist=16, head_pitch=16, head_yaw=8),
             {"chest": {"rz": 20, "ry": 2}, "head": {"ry": 4}},
             secondary(plume=26, cape=24, tabard=16),
             {"hand.R": {"rx": 30}, "weapon": {"rx": 34}}),
    8: merge(pelvis(z=-0.11, rz=-9),
             legs(thigh_l=-32, shin_l=42, foot_l=-10, thigh_r=-26, shin_r=36, foot_r=-10),
             torso(lean=33, twist=18, head_pitch=18, head_yaw=9),
             {"chest": {"rz": 23}},
             secondary(plume=32, cape=28, tabard=18),
             {"hand.R": {"rx": 34}, "weapon": {"rx": 40}}),
    9: merge(pelvis(z=-0.10, rz=-8),
             torso(lean=30, twist=16, head_pitch=15, head_yaw=8),
             secondary(plume=20, cape=18, tabard=12),
             {"hand.R": {"rx": 28}, "weapon": {"rx": 32}}),
    10: merge(torso(lean=31, head_pitch=16),
              {"weapon": {"rx": 35}, "plume": {"rx": 24}}),
}


# ================================================================== 8. Hit_React
HIT_KEYS = {
    1: merge(pelvis(z=-0.03, rz=-4),
             legs(thigh_l=-12, shin_l=18, foot_l=-6, thigh_r=-6, shin_r=12, foot_r=-6),
             arms(ua_l=-10, out_l=-14, el_l=-34, ua_r=-14, out_r=12, el_r=-30),
             torso(lean=6, head_pitch=-3),
             secondary(plume=4, cape=3, tabard=2)),
    3: merge(pelvis(z=-0.06, rz=6, ry=-4),
             legs(thigh_l=-20, shin_l=30, foot_l=-10, thigh_r=-12, shin_r=20, foot_r=-8),
             arms(ua_l=18, out_l=-26, el_l=-20, ua_r=16, out_r=24, el_r=-18),
             torso(lean=-16, twist=8, head_pitch=-26),
             {"chest": {"rz": -10, "rx": -14}, "head": {"ry": -8},
              "clavicle.L": {"ry": -10}, "clavicle.R": {"ry": 10}},
             secondary(plume=-18, cape=-16, tabard=-10),
             {"weapon": {"rx": 14}}),
    4: merge(pelvis(z=-0.05, rz=5),
             torso(lean=-20, twist=9, head_pitch=-30),
             {"chest": {"rz": -12, "rx": -16}},
             secondary(plume=-22, cape=-18, tabard=-12),
             arms(ua_l=22, out_l=-28, el_l=-18, ua_r=20, out_r=26, el_r=-16)),
    5: merge(pelvis(z=-0.04, rz=2),
             torso(lean=10, twist=-3, head_pitch=8),
             {"clavicle.L": {"ry": 0}, "clavicle.R": {"ry": 0}},
             secondary(plume=12, cape=9, tabard=6),
             arms(ua_l=-4, out_l=-16, el_l=-30, ua_r=-8, out_r=14, el_r=-26)),
}


# ================================================================== 9. Death
DEATH_KEYS = {
    1: merge(pelvis(z=-0.03),
             legs(thigh_l=-12, shin_l=18, foot_l=-6, thigh_r=-6, shin_r=12, foot_r=-6),
             arms(ua_l=-10, out_l=-14, el_l=-34, ua_r=-14, out_r=12, el_r=-30),
             torso(lean=6, head_pitch=-3),
             secondary(plume=4, cape=3, tabard=2)),
    4: merge(pelvis(z=0.06, rz=12, ry=5),
             legs(thigh_l=-20, shin_l=30, foot_l=-8, thigh_r=-10, shin_r=18, foot_r=-8),
             arms(ua_l=-70, out_l=-28, el_l=-12, ua_r=-64, out_r=26, el_r=-10),
             torso(lean=-14, twist=-10, head_pitch=-20),
             {"head": {"ry": -10, "rz": 14}},
             secondary(plume=-22, cape=-20, tabard=-14),
             {"weapon": {"rx": -16}}),
    8: merge(pelvis(z=-0.05, rz=6, ry=-4),
             legs(thigh_l=-26, shin_l=40, foot_l=-10, thigh_r=-14, shin_r=26, foot_r=-10),
             arms(ua_l=30, out_l=-36, el_l=-16, ua_r=26, out_r=34, el_r=-14),
             torso(lean=18, twist=8, head_pitch=12),
             {"head": {"ry": 8}},
             secondary(plume=16, cape=12, tabard=8)),
    14: merge(pelvis(z=-0.28, rx=22, rz=-4),
              legs(thigh_l=-36, shin_l=48, foot_l=-8, thigh_r=-24, shin_r=40, foot_r=-8),
              arms(ua_l=-44, out_l=-30, el_l=-14, ua_r=-38, out_r=28, el_r=-12),
              torso(lean=42, head_pitch=-8),
              secondary(plume=-14, cape=-12, tabard=-8)),
    18: merge(pelvis(z=-0.52, rx=46, rz=-6),
              legs(thigh_l=14, shin_l=16, foot_l=8, thigh_r=16, shin_r=18, foot_r=8),
              arms(ua_l=-8, out_l=-58, el_l=-18, ua_r=-6, out_r=56, el_r=-16),
              torso(lean=62, head_pitch=-22),
              {"chest": {"rz": 6}, "head": {"ry": 10, "rz": -8}},
              secondary(plume=-26, cape=-22, tabard=-16),
              {"hand.R": {"rx": 12}, "weapon": {"rx": 22, "ry": -22}}),
    20: merge(pelvis(z=-0.48, rx=45, rz=-6),
              torso(lean=58, head_pitch=-18),
              secondary(plume=-16, cape=-14, tabard=-10)),
    22: merge(pelvis(z=-0.52, rx=46, rz=-6),
              torso(lean=62, head_pitch=-24),
              secondary(plume=-22, cape=-18, tabard=-14),
              {"head": {"ry": 12}}),
}


# ================================================================== 10. Victory_Emote
VICTORY_KEYS = {
    1: merge(pelvis(z=-0.02, ry=-2, rz=3),
             legs(thigh_l=-8, shin_l=14, foot_l=-6, thigh_r=-3, shin_r=9, foot_r=-5),
             arms(ua_l=8, out_l=-20, el_l=-58, ua_r=-6, out_r=12, el_r=-26),
             torso(lean=5, head_pitch=-3),
             secondary(plume=5, cape=3, tabard=2)),
    6: merge(pelvis(z=-0.14, rz=4),
             legs(thigh_l=-34, shin_l=50, foot_l=-16, thigh_r=-30, shin_r=44, foot_r=-14),
             arms(ua_l=30, out_l=-12, el_l=-18, ua_r=34, out_r=10, el_r=-14),
             torso(lean=15, head_pitch=6),
             secondary(plume=-8, cape=-8, tabard=-6)),
    10: merge(pelvis(z=0.14, rz=8),
              legs(thigh_l=-10, shin_l=30, foot_l=14, thigh_r=8, shin_r=6, foot_r=20),
              arms(ua_l=-50, out_l=-34, el_l=-28, ua_r=-150, out_r=14, el_r=-12),
              torso(lean=-10, twist=-8, head_pitch=-18),
              secondary(plume=28, cape=26, tabard=20),
              {"weapon": {"rx": -20}}),
    14: merge(pelvis(z=-0.06, rz=2),
              legs(thigh_l=-24, shin_l=36, foot_l=-12, thigh_r=-20, shin_r=30, foot_r=-10),
              arms(ua_l=-30, out_l=-28, el_l=-26, ua_r=-120, out_r=14, el_r=-18),
              torso(lean=8, head_pitch=-4),
              secondary(plume=6, cape=4, tabard=2)),
    18: merge(pelvis(z=-0.02, rz=-4),
              legs(thigh_l=-10, shin_l=16, foot_l=-6, thigh_r=-6, shin_r=12, foot_r=-6),
              arms(ua_l=-36, out_l=-32, el_l=-30, ua_r=-172, out_r=8, el_r=-6),
              torso(lean=-14, twist=6, head_pitch=-22),
              {"chest": {"rz": -8}, "head": {"ry": 6, "rz": 8}},
              secondary(plume=30, cape=28, tabard=22),
              {"hand.R": {"rx": -12}, "weapon": {"rx": -24}}),
    21: merge(pelvis(z=-0.05, rz=-2),
              torso(lean=-10, head_pitch=-16),
              secondary(plume=18, cape=16, tabard=12),
              {"weapon": {"rx": -16}}),
    26: merge(pelvis(z=0.0, rz=-6),
              legs(thigh_l=-4, shin_l=8, foot_l=-2, thigh_r=-10, shin_r=16, foot_r=-6),
              arms(ua_l=-38, out_l=-30, el_l=-28, ua_r=-165, out_r=10, el_r=-10),
              torso(lean=-12, twist=-6, head_pitch=-20),
              {"chest": {"rz": 8}, "head": {"ry": -6, "rz": -8}},
              secondary(plume=26, cape=24, tabard=18),
              {"weapon": {"rx": -22}}),
    30: merge(pelvis(z=-0.06, rz=-6),
              legs(thigh_l=-4, shin_l=8, foot_l=-2, thigh_r=-12, shin_r=18, foot_r=-6),
              arms(ua_l=-36, out_l=-30, el_l=-28, ua_r=-160, out_r=12, el_r=-12),
              torso(lean=-8, twist=-6, head_pitch=-16),
              secondary(plume=16, cape=14, tabard=10)),
    34: merge(pelvis(z=0.0, rz=-2),
              legs(thigh_l=-8, shin_l=12, foot_l=-4, thigh_r=-4, shin_r=8, foot_r=-4),
              arms(ua_l=-40, out_l=-32, el_l=-26, ua_r=-172, out_r=8, el_r=-6),
              torso(lean=-14, twist=4, head_pitch=-22),
              {"chest": {"rz": -6}, "head": {"ry": 5, "rz": 6}},
              secondary(plume=28, cape=26, tabard=20),
              {"weapon": {"rx": -26}}),
    40: merge(pelvis(z=-0.04, rz=4),
              legs(thigh_l=-12, shin_l=18, foot_l=-8, thigh_r=-8, shin_r=12, foot_r=-6),
              arms(ua_l=-24, out_l=-26, el_l=-32, ua_r=-140, out_r=12, el_r=-14),
              torso(lean=2, twist=-4, head_pitch=-8),
              {"head": {"rz": -6, "ry": -4}},
              secondary(plume=10, cape=8, tabard=6)),
    46: merge(pelvis(z=-0.05, rz=-4),
              legs(thigh_l=-8, shin_l=12, foot_l=-6, thigh_r=-12, shin_r=18, foot_r=-8),
              arms(ua_l=-26, out_l=-24, el_l=-30, ua_r=-146, out_r=10, el_r=-12),
              torso(lean=4, twist=4, head_pitch=-6),
              {"head": {"rz": 6, "ry": 4}},
              secondary(plume=12, cape=10, tabard=8)),
    50: merge(pelvis(z=-0.03, rz=0),
              legs(thigh_l=-9, shin_l=14, foot_l=-6, thigh_r=-7, shin_r=12, foot_r=-6),
              arms(ua_l=-12, out_l=-18, el_l=-40, ua_r=-40, out_r=13, el_r=-26),
              torso(lean=4, head_pitch=-4),
              secondary(plume=8, cape=6, tabard=4),
              {"weapon": {"rx": -12}}),
}


# ================================================================== 11. Slide package
AIR_POSE = air_keys()[1]  # Air_Fall frame 1, the bunnyhop surf pose


def slide_loop_pose(bump=0.0, sway=0.0, pump=0.0, flutter=0.0):
    """Reckless halfpipe power-slide: boot ski forward, back leg tucked, pelvis ~0.3m,
    torso 34 deg back and twisted, left hand skimming the dirt, right arm high and wide."""
    return merge(
        pelvis(z=-0.48 + 0.025 * bump, rx=-8, ry=-4 + 2.5 * sway, rz=6 + 2 * sway),
        legs(thigh_l=-86 + 2 * bump, shin_l=10 - 3 * bump, foot_l=-28 + 4 * bump, toe_l=-10 + 3 * bump,
             thigh_r=-14, shin_r=112 - 2 * bump, foot_r=30),
        arms(ua_l=-6 + 3 * bump, out_l=-58 - 3 * sway, el_l=-8,
             ua_r=-118 + 10 * pump, out_r=44 + 4 * sway, el_r=-18),
        torso(lean=-34 + 2 * bump, twist=-14 + 3 * sway, head_pitch=18 - 2 * bump),
        {"chest": {"rz": 12 + 4 * sway, "ry": -3 * sway},
         "head": {"ry": 5 + 3 * sway, "rz": -6},
         "clavicle.L": {"ry": 3 * flutter}, "clavicle.R": {"ry": -3 * flutter}},
        secondary(plume=-18 + 5 * flutter, cape=-24 + 2 * flutter, tabard=-14 + 2 * bump),
        {"hand.L": {"rx": 10}, "hand.R": {"rx": 18},
         "weapon": {"rx": 8, "rz": 16 + 4 * flutter}},
    )


# uneven terrain chatter: two micro-bumps per 16 frames, not a robotic sine.
# Frame 1 is the midpoint of frames 14 and 4 on every channel so the seam is speed-smooth.
SLIDE_BUMP = {1: 0.375, 4: 1.0, 7: -0.35, 11: 0.75, 14: -0.25, 17: 0.375}
SLIDE_SWAY = {1: 0.3, 4: 0.8, 7: 0.1, 11: -0.9, 14: -0.2, 17: 0.3}
SLIDE_PUMP = {1: -0.3, 4: 0.3, 7: 0.9, 11: -0.3, 14: -0.9, 17: -0.3}
SLIDE_FLUTTER = {1: 0.0, 4: 1.0, 7: -0.6, 11: 0.8, 14: -1.0, 17: 0.0}


def slide_loop_keys():
    keys = {f: slide_loop_pose(SLIDE_BUMP[f], SLIDE_SWAY[f], SLIDE_PUMP[f], SLIDE_FLUTTER[f])
            for f in (1, 4, 7, 11, 14)}
    keys[17] = keys[1]
    return keys


SLIDE_LOOP_KEYS = slide_loop_keys()

SLIDE_ENTER_KEYS = {
    1: merge(pelvis(z=-0.30, rx=10, rz=4),
             legs(thigh_l=-60, shin_l=30, foot_l=-15, thigh_r=-24, shin_r=70, foot_r=10),
             arms(ua_l=-30, out_l=-50, el_l=-10, ua_r=-60, out_r=50, el_r=-12),
             torso(lean=16, twist=-6, head_pitch=4),
             secondary(plume=22, cape=18, tabard=12),
             {"weapon": {"rx": -6, "rz": 10}}),
    3: merge(pelvis(z=-0.56, rx=-12, ry=-5, rz=8),
             legs(thigh_l=-88, shin_l=8, foot_l=-30, toe_l=-12,
                  thigh_r=-16, shin_r=116, foot_r=32),
             arms(ua_l=2, out_l=-64, el_l=-4, ua_r=-110, out_r=48, el_r=-16),
             torso(lean=-44, twist=-16, head_pitch=26),
             {"chest": {"rz": 14, "ry": -4}, "head": {"ry": 6, "rz": -8},
              "clavicle.L": {"ry": -6}, "clavicle.R": {"ry": 8}},
             secondary(plume=26, cape=22, tabard=16),
             {"hand.L": {"rx": 18}, "hand.R": {"rx": 22}, "weapon": {"rx": 14, "rz": 20}}),
    4: merge(pelvis(z=-0.58, rx=-14, ry=-6, rz=9),
             torso(lean=-46, twist=-18, head_pitch=28),
             {"chest": {"rz": 15}, "head": {"ry": 7}},
             secondary(plume=-30, cape=-26, tabard=-18),
             {"weapon": {"rx": 18}}),
    5: merge(pelvis(z=-0.50, rx=-6, ry=-3, rz=6),
             torso(lean=-36, twist=-13, head_pitch=20),
             {"chest": {"rz": 13}},
             secondary(plume=-12, cape=-16, tabard=-10)),
    6: merge(SLIDE_LOOP_KEYS[1], {"__snap__": True}),  # exact Slide_Loop frame 1
}

SLIDE_HOP_KEYS = {
    1: slide_loop_pose(0.5, 0.3, -0.5, 0.4),
    2: merge(pelvis(z=-0.40, rx=-6, ry=-2, rz=4),
             arms(ua_l=18, out_l=-40, el_l=-2, ua_r=-80, out_r=30, el_r=-16),
             torso(lean=-14, twist=-6, head_pitch=10),
             {"hand.L": {"rx": 26}},
             secondary(plume=-4, cape=-8, tabard=-4)),
    4: merge(pelvis(z=0.10, rz=-6),
             legs(thigh_l=-24, shin_l=34, foot_l=12, thigh_r=-96, shin_r=92, foot_r=-12),
             arms(ua_l=-105, out_l=-34, el_l=-18, ua_r=-145, out_r=26, el_r=-10),
             torso(lean=6, twist=10, head_pitch=-10),
             {"chest": {"rz": -10}, "head": {"ry": -6}},
             secondary(plume=26, cape=24, tabard=18),
             {"weapon": {"rx": -20}}),
    5: merge(pelvis(z=0.16, rz=-8),
             legs(thigh_l=-16, shin_l=26, foot_l=16, thigh_r=-104, shin_r=100, foot_r=-16),
             arms(ua_l=-115, out_l=-38, el_l=-14, ua_r=-152, out_r=30, el_r=-8),
             torso(lean=2, twist=12, head_pitch=-12),
             secondary(plume=32, cape=30, tabard=22)),
    7: merge(AIR_POSE, {"__snap__": True}),  # exact Air_Fall frame 1
}


# ================================================================== run
def main():
    CLIPS = [
        ("Idle", idle_keys(), True, range(1, 50, 3), "all", 49),
        ("Run", RUN_KEYS, True, (1, 2, 9, 10), "all", 17),
        ("Jump_Start", JUMP_KEYS, False, (1, 2, 3), (1, 4), 7),
        ("Air_Fall", air_keys(), True, (), None, 19),
        ("Land", LAND_KEYS, False, (2, 3), (2, 6), 6),
        ("Crouch_Slide", slide_keys(), True, range(1, 18, 2), "all", 17),
        ("Slide_Enter", SLIDE_ENTER_KEYS, False, (1, 3, 4, 5, 6), "all", 6),
        ("Slide_Loop", SLIDE_LOOP_KEYS, True, (1, 4, 7, 11, 14, 17), "all", 17),
        ("Slide_Hop_Launch", SLIDE_HOP_KEYS, False, (1, 2), (1, 3), 7),
        ("Attack_Bonk", ATTACK_KEYS, False, (1, 4, 5, 7, 8, 9, 10), "all", 13),
        ("Hit_React", HIT_KEYS, False, (1, 3, 4, 5), "all", 8),
        ("Death", DEATH_KEYS, False, (1, 4, 8, 14, 18, 20, 22), "all", 26),
        ("Victory_Emote", VICTORY_KEYS, False, (1, 6, 14, 18, 21, 26, 30, 34, 40, 46, 50), "all", 54),
    ]

    # idempotent: drop everything from a previous run
    AD.action = None
    for track in list(AD.nla_tracks):
        AD.nla_tracks.remove(track)
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)

    built = []
    for name, keys, loop, ground, floor, length in CLIPS:
        built.append(build_clip(name, keys, loop=loop, ground=ground, floor=floor, length=length))

    # stash each action on its own muted NLA track (exported as separate takes)
    for action in built:
        track = AD.nla_tracks.new()
        track.name = action.name
        strip = track.strips.new(action.name, 1, action)
        strip.name = action.name
        strip.action_frame_start = action.frame_start
        strip.action_frame_end = action.frame_end
        track.mute = True

    AD.action = None
    SCENE.frame_set(1)
    print("done: %d actions, %d nla tracks" % (len(bpy.data.actions), len(AD.nla_tracks)))


main()
