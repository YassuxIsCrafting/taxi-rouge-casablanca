# Renders the game's logo (transparent PNG) for the launcher:  blender -b --factory-startup -P render_logo.py -- out.png
import bpy, sys, math
out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y = 1600, 640
sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
sc.view_settings.view_transform = "Standard"

def mat(name, rgb, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = 0.35
    if emit: b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    return m

def text(body, size, y, extrude, m, bevel=0.02):
    bpy.ops.object.text_add(location=(0, y, 0))
    t = bpy.context.object; t.data.body = body; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"
    t.data.size = size; t.data.extrude = extrude; t.data.bevel_depth = bevel; t.data.space_character = 1.05
    t.rotation_euler = (math.radians(90), 0, 0); t.location = (0, 0, y)
    t.data.materials.append(m); return t

red = mat("Red", (0.78, 0.06, 0.05)); gold = mat("Gold", (0.98, 0.72, 0.18), 0.4); white = mat("White", (0.95, 0.93, 0.88))
text("TAXI ROUGE", 1.55, 0.55, 0.18, red, 0.035)
text("CASABLANCA", 0.62, -0.75, 0.08, gold, 0.015)
# roof sign under the title, like a taxi light
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.05, -0.2)); bar = bpy.context.object
bar.scale = (3.4, 0.05, 0.03); bar.data.materials.append(gold)

bpy.ops.object.camera_add(location=(0, -12, -0.05), rotation=(math.radians(90), 0, 0)); cam = bpy.context.object
cam.data.type = "ORTHO"; cam.data.ortho_scale = 11.5; sc.camera = cam
bpy.ops.object.light_add(type="AREA", location=(-4, -6, 5)); L = bpy.context.object; L.data.energy = 450; L.data.size = 6
L.rotation_euler = (math.radians(50), 0, math.radians(-30))
bpy.ops.object.light_add(type="SUN", location=(3, -5, 2)); S = bpy.context.object; S.data.energy = 1.2; S.rotation_euler = (math.radians(70), 0, math.radians(25))
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[1].default_value = 0.35
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("LOGO_DONE", out)
