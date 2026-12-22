import time

import bpy

scene = bpy.context.scene
arm = bpy.data.objects["RIG_WarriorKnight"]
ad = arm.animation_data
act = bpy.data.actions["Run"]
ad.action = act
if act.slots:
    ad.action_slot = act.slots[0]

# warm-up
for f in range(1, 20):
    scene.frame_set(f)

t0 = time.perf_counter()
n = 0
for _ in range(3):
    for f in range(1, 20):
        scene.frame_set(f)
        n += 1
dt = (time.perf_counter() - t0) / n
print("depsgraph eval per frame: %.1f ms -> max %.0f fps from scene eval alone"
      % (dt * 1000, 1 / dt))

t0 = time.perf_counter()
depsgraph = bpy.context.evaluated_depsgraph_get()
for _ in range(10):
    depsgraph.update()
print("depsgraph.update: %.1f ms" % ((time.perf_counter() - t0) / 10 * 1000))

ad.action = None
scene.frame_set(1)
