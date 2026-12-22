import bpy

path = r"C:\Users\PC\AppData\Local\Temp\opencode\sculta_try\flange.glb"
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=path)
imported = [ob for ob in bpy.data.objects if ob not in before]
for ob in imported:
    if ob.type == "MESH":
        me = ob.data
        print("mesh:", ob.name, "verts", len(me.vertices), "faces", len(me.polygons),
              "dims", tuple(round(v, 3) for v in ob.dimensions),
              "materials", [m.name for m in me.materials if m])
    bpy.data.objects.remove(ob, do_unlink=True)
print("imported and cleaned up")
