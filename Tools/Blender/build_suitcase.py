"""
Taxi client's suitcase (Blender 5.x, headless), original shape, no brand:
  blender --background --factory-startup --python build_suitcase.py -- <out.fbx> [preview.png]
Metres, origin on the ground under the middle, wide side facing -Y. Materials: LUG_Leather, LUG_Strap, LUG_Brass.
"""
import bpy, sys, math
from mathutils import Vector as V

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb, rough, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    return m
leather, strap, brass = mat("LUG_Leather", (.30, .13, .055), .48), mat("LUG_Strap", (.10, .045, .02), .55), mat("LUG_Brass", (.62, .43, .16), .25, 1)

parts = []
def box(c, s, m, bevel, segs=2):
    bpy.ops.mesh.primitive_cube_add(size=1, location=c); o = bpy.context.object
    o.scale = s; bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(m)
    b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = segs; b.limit_method = "NONE"
    bpy.ops.object.modifier_apply(modifier="b"); bpy.ops.object.shade_smooth(); parts.append(o); return o

W, D, H, F = .62, .20, .42, .012                               # F: feet
box((0, -.052, F + H/2), (W, .094, H), leather, .022, 3)       # shell
box((0, .052, F + H/2), (W, .094, H), leather, .022, 3)        # lid; the seam between them is real
box((0, 0, F + H/2), (W - .03, .03, H - .03), strap, .004, 1)
for x in (-.19, .19):
    for y in (-.1005, .1005): box((x, y, F + H/2), (.034, .006, H - .02), strap, .002, 1)
    for z in (F - .001, F + H + .001): box((x, 0, z), (.034, D - .01, .006), strap, .002, 1)
    box((x, -.106, F + H*.70), (.046, .007, .040), brass, .003, 1)
for x in (-1, 1):                                              # corner pieces and feet
    for z in (F + .032, F + H - .032):
        for y in (-.052, .052): box((x*(W/2 - .030), y, z), (.068, .099, .068), strap, .020, 2)
    for y in (-.05, .05): box((x*.24, y, F/2), (.03, .03, F + .004), brass, .004, 1)
    box((x*.085, 0, F + H + .012), (.026, .030, .024), brass, .004, 1)
bpy.ops.curve.primitive_bezier_curve_add(); c = bpy.context.object      # handle
p = c.data.splines[0].bezier_points
p[0].co, p[0].handle_left, p[0].handle_right = V((-.085, 0, F+H+.018)), V((-.085, 0, F+H)), V((-.085, 0, F+H+.062))
p[1].co, p[1].handle_left, p[1].handle_right = V((.085, 0, F+H+.018)), V((.085, 0, F+H+.062)), V((.085, 0, F+H))
c.data.bevel_depth = .011; c.data.bevel_resolution = 2; c.data.resolution_u = 8; c.data.materials.append(strap)
bpy.ops.object.convert(target="MESH"); parts.append(bpy.context.object)

bpy.ops.object.select_all(action="DESELECT")
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join(); o = bpy.context.object; o.name = o.data.name = "Suitcase"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.export_scene.fbx(filepath=argv[0], use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False)
print("SUITCASE tris=%d mats=%s dims=%s" % (sum(len(f.vertices) - 2 for f in o.data.polygons), [m.name for m in o.data.materials], tuple(round(x, 3) for x in o.dimensions)))
