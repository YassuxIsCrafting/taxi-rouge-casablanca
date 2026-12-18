"""
GTA CASABLANCA - prepare the Meshy-generated taxi for the city (Blender 5.x, headless):
  blender --background --factory-startup --python import_meshy_taxi.py -- <in_glb> <out_fbx> [preview_png]

Source: Tools/Meshy/taxi.glb (Meshy 6 Lite, CC BY 4.0, see ASSET_SOURCES.md), ~110k triangles, front towards -X.
  - rotate so the front faces -Y (project convention -> +Z in Unity), 3.9 m long, wheels on z = 0, centred;
  - decimate to ~6k triangles (a parked prop seen from the street);
  - export FBX + URP textures (Textures/ next to it): BaseColor, Normal, MetallicSmoothness.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
IN_GLB, OUT_FBX = argv[0], argv[1]
PREVIEW = argv[2] if len(argv) > 2 else ""
LENGTH, TARGET_TRIS = 3.9, 6000

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=IN_GLB)
car = [o for o in bpy.data.objects if o.type == "MESH"][0]
for o in list(bpy.data.objects):
    if o is not car: bpy.data.objects.remove(o)
car.parent = None
bpy.context.view_layer.objects.active = car; car.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
car.rotation_mode = "XYZ"                                # glTF import leaves a quaternion mode
car.rotation_euler = (0, 0, math.radians(90))          # front: -X -> -Y
bpy.ops.object.transform_apply(rotation=True)
me = car.data
co = np.array([v.co[:] for v in me.vertices])
k = LENGTH / (co[:, 1].max() - co[:, 1].min())
c = (co.max(0) + co.min(0)) / 2
for v in me.vertices:
    v.co = Vector(((v.co.x - c[0]) * k, (v.co.y - c[1]) * k, (v.co.z - co[:, 2].min()) * k))
me.update()
car.name = me.name = "Taxi"
tris0 = sum(len(p.vertices) - 2 for p in me.polygons)
dec = car.modifiers.new("dec", "DECIMATE"); dec.ratio = TARGET_TRIS / tris0
bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.object.shade_smooth()
tris = sum(len(p.vertices) - 2 for p in me.polygons)

# URP textures (same layout as the protagonist): glTF metallic = B, roughness = G
TEX = os.path.join(os.path.dirname(os.path.abspath(OUT_FBX)), "Textures")
os.makedirs(TEX, exist_ok=True)
roles = {}
for n in me.materials[0].node_tree.nodes:
    if n.type != "TEX_IMAGE": continue
    for l in n.outputs["Color"].links:
        if l.to_socket.name == "Base Color": roles["BaseColor"] = n.image
        elif l.to_node.type == "NORMAL_MAP": roles["Normal"] = n.image
        elif l.to_node.type in ("SEPARATE_COLOR", "SEPRGB"): roles["MR"] = n.image
def save(img, name, px=None):
    w, h = img.size
    out = bpy.data.images.new(name, w, h, alpha=True)
    out.colorspace_settings.name = img.colorspace_settings.name
    out.pixels.foreach_set(px if px is not None else np.array(img.pixels[:], dtype=np.float32))
    out.filepath_raw = os.path.join(TEX, name + ".png"); out.file_format = "PNG"; out.save()
save(roles["BaseColor"], "Taxi_BaseColor")
save(roles["Normal"], "Taxi_Normal")
mr = np.array(roles["MR"].pixels[:], dtype=np.float32).reshape(-1, 4)
ms = np.zeros_like(mr); ms[:, 0] = ms[:, 1] = ms[:, 2] = mr[:, 2]; ms[:, 3] = 1.0 - mr[:, 1]
save(roles["MR"], "Taxi_MetallicSmoothness", ms.ravel())

if PREVIEW:
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.color_type = "TEXTURE"; sc.display.shading.light = "STUDIO"
    sc.render.resolution_x = sc.render.resolution_y = 600
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.6, 0.65, 0.7)
    cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = Vector((4.5, -6.5, 3.0)); cam.rotation_euler = (Vector((0, 0, 0.7)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = PREVIEW; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

bpy.ops.object.select_all(action="DESELECT"); car.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.abspath(OUT_FBX), use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                         mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
dims = [round(float(x), 2) for x in (np.array([v.co[:] for v in me.vertices]).max(0) - np.array([v.co[:] for v in me.vertices]).min(0))]
print(f"TAXI_DONE tris {tris0} -> {tris} dims={dims} textures={sorted(roles)}")
