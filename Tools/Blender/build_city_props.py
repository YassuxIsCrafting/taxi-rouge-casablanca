"""
GTA CASABLANCA - city props builder (Blender 5.x, headless):
  blender --background --factory-startup --python build_city_props.py -- <out_dir> [preview_dir]

Builds ORIGINAL low-poly props for the fictional city and exports one FBX per prop (Y-up, metres, transforms baked):
  Palm (Washingtonia-like), Lamp (double street lamp), Ficus (street tree), Fountain (Moorish basin),
  Container (shipping container), Bench, Mosque (original landmark: prayer hall, arcades, green tile roofs,
  square minaret with lantern). Origin of every prop = ground contact point, facing -Y (-> +Z in Unity).
"""
import bpy, bmesh, math, sys, os, random
from mathutils import Vector as V, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "props"
PREVIEW = argv[1] if len(argv) > 1 else ""
random.seed(11)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

MATS = {}
def mat(name, rgb, rough=0.7, metal=0.0):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal; m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m

class Builder:
    """Accumulates geometry into one bmesh with per-face material slots."""
    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.mats = []
    def slot(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)
    def _tag(self, before, m):
        i = self.slot(m)
        for f in self.bm.faces:
            if f not in before: f.material_index = i
    def box(self, center, size, m, rot_z=0.0, bevel=0.0):
        before = set(self.bm.faces)
        mtx = Matrix.Translation(V(center)) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Diagonal(V((*size, 1)))
        bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        self._tag(before, m)
    def cyl(self, base, height, r0, r1, m, segs=10, cap=True):
        before = set(self.bm.faces)
        mtx = Matrix.Translation(V(base) + V((0, 0, height / 2)))
        bmesh.ops.create_cone(self.bm, cap_ends=cap, segments=segs, radius1=r0, radius2=r1, depth=height, matrix=mtx)
        self._tag(before, m)
    def sphere(self, center, scale, m, segs=10, rings=6):
        before = set(self.bm.faces)
        mtx = Matrix.Translation(V(center)) @ Matrix.Diagonal(V((*scale, 1)))
        bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=mtx)
        self._tag(before, m)
    def tube(self, pts, radii, m, segs=8):
        """Tube along a polyline (used for trunks)."""
        before = set(self.bm.faces); rings = []
        for i, p in enumerate(pts):
            p = V(p); d = (V(pts[min(i + 1, len(pts) - 1)]) - V(pts[max(i - 1, 0)])).normalized()
            u = d.cross(V((0, 1, 0)) if abs(d.y) < 0.9 else V((1, 0, 0))).normalized(); w = d.cross(u)
            rings.append([self.bm.verts.new(p + (u * math.cos(a) + w * math.sin(a)) * radii[i])
                          for a in [2 * math.pi * k / segs for k in range(segs)]])
        for i in range(len(rings) - 1):
            for k in range(segs):
                self.bm.faces.new((rings[i][k], rings[i][(k + 1) % segs], rings[i + 1][(k + 1) % segs], rings[i + 1][k]))
        self.bm.faces.new(list(reversed(rings[-1])))
        self._tag(before, m)
    def leaf(self, root, direction, length, width, droop, m, segs=6):
        """Two-sided frond strip: a drooping blade made of thin quads (doubled so both faces render)."""
        before = set(self.bm.faces)
        d = V(direction).normalized(); side = d.cross(V((0, 0, 1))).normalized()
        if side.length < 0.1: side = V((1, 0, 0))
        pts = []
        for i in range(segs + 1):
            t = i / segs
            p = V(root) + d * length * t + V((0, 0, -droop * length * t * t))
            w = width * math.sin(math.pi * min(1.0, t * 1.15 + 0.08)) * (1 - 0.3 * t)
            pts.append((p + side * w, p - side * w))
        uv = self.bm.loops.layers.uv.verify(); along = {}          # across the blade, metres from the root (stem and ribs are drawn by the shader)
        for back in (False, True):  # separate vertices for the back face so both sides render
            left = [self.bm.verts.new(a) for a, _ in pts]; right = [self.bm.verts.new(c) for _, c in pts]
            mid = [self.bm.verts.new((a + c) / 2) for a, c in pts]             # the stem runs along these
            for i in range(segs + 1): along[left[i]] = (0.0, length * i / segs); along[right[i]] = (1.0, length * i / segs); along[mid[i]] = (0.5, length * i / segs)
            for i in range(segs):
                for a, c in ((left, mid), (mid, right)):
                    if back: self.bm.faces.new((a[i + 1], c[i + 1], c[i], a[i]))
                    else: self.bm.faces.new((a[i], c[i], c[i + 1], a[i + 1]))
        for f in self.bm.faces:
            if f not in before:
                for l in f.loops: l[uv].uv = along[l.vert]
        self._tag(before, m)
    def finish(self, smooth=False):
        me = bpy.data.meshes.new(self.name)
        pass  # winding is authored explicitly (two-sided fronds must keep opposite normals)
        self.bm.to_mesh(me); self.bm.free()
        for m in self.mats: me.materials.append(m)
        o = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(o)
        if smooth:
            for p in me.polygons: p.use_smooth = True
        return o

def export(obj, name):
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    path = os.path.join(OUT, f"{name}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"PROP {name} tris={tris} mats={len(obj.data.materials)}")
    return tris

def preview(obj, name, dist, h):
    if not PREVIEW: return
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
    sc.render.resolution_x = sc.render.resolution_y = 600
    sc.world = sc.world or bpy.data.worlds.new("w"); sc.world.color = (0.62, 0.68, 0.74)
    cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = V((dist * 0.75, -dist, h * 0.75 + dist * 0.25)); cam.rotation_euler = (V((0, 0, h * 0.45)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cd.lens = 40
    sc.render.filepath = os.path.join(PREVIEW, f"prop_{name}.png"); bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

TRUNK = (0.42, 0.33, 0.24); FROND = (0.20, 0.36, 0.13); WHITE = (0.92, 0.91, 0.88); GREEN_TILE = (0.10, 0.38, 0.26)

# ---------------------------------------------------------------- Palm (tall Washingtonia-like, ~14 m)
def palm():
    reset(); b = Builder("Palm"); bark = mat("PROP_PalmBark", TRUNK, 0.9); leaf = mat("PROP_PalmLeaf", FROND, 0.7)
    lean = V((random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), 0))
    pts = [V((0, 0, 0)) + lean * (t * t) + V((0, 0, 13.0 * t)) for t in [i / 8 for i in range(9)]]
    b.tube(pts, [0.32 - 0.12 * (i / 8) for i in range(9)], bark, segs=8)
    top = pts[-1]
    b.sphere(top + V((0, 0, -0.4)), (0.55, 0.55, 0.9), bark, 8, 6)        # dead-frond "skirt"
    for k in range(14):
        a = 2 * math.pi * k / 14 + random.uniform(-0.1, 0.1)
        up = random.uniform(-0.15, 0.55)
        b.leaf(top, (math.cos(a), math.sin(a), up), random.uniform(3.2, 4.0), 0.55, 0.55, leaf)
    o = b.finish(); export(o, "Palm"); preview(o, "Palm", 16, 14)

# ---------------------------------------------------------------- Lamp (double arm, 8 m)
def lamp():
    reset(); b = Builder("Lamp"); metal = mat("PROP_LampMetal", (0.12, 0.13, 0.14), 0.45, 0.6); glow = mat("PROP_LampGlass", (0.95, 0.9, 0.75), 0.2)
    b.cyl((0, 0, 0), 0.6, 0.16, 0.12, metal, 10)
    b.cyl((0, 0, 0.6), 7.4, 0.09, 0.06, metal, 10)
    for s in (1, -1):
        b.box((0.65 * s, 0, 7.85), (1.3, 0.08, 0.08), metal)
        b.box((1.25 * s, 0, 7.72), (0.55, 0.28, 0.14), metal)
        b.box((1.25 * s, 0, 7.62), (0.45, 0.22, 0.05), glow)
    o = b.finish(); export(o, "Lamp"); preview(o, "Lamp", 9, 8)

# ---------------------------------------------------------------- Ficus (street tree, ~7 m)
def ficus():
    reset(); b = Builder("Ficus"); bark = mat("PROP_FicusBark", (0.36, 0.32, 0.27), 0.9); crown = mat("PROP_FicusLeaves", (0.16, 0.30, 0.12), 0.8)
    b.tube([V((0, 0, 0)), V((0.1, 0, 1.6)), V((0.05, 0.1, 2.8))], [0.26, 0.2, 0.16], bark, 8)
    for i in range(9):
        a = random.uniform(0, 6.28); r = random.uniform(0.6, 1.8)
        b.sphere((math.cos(a) * r, math.sin(a) * r, random.uniform(3.4, 5.6)), (random.uniform(1.4, 2.0),) * 2 + (random.uniform(1.0, 1.5),), crown, 10, 7)
    o = b.finish(smooth=True); export(o, "Ficus"); preview(o, "Ficus", 10, 7)

# ---------------------------------------------------------------- Fountain (octagonal Moorish basin, 8 m)
def fountain():
    reset(); b = Builder("Fountain"); stone = mat("PROP_FountainStone", (0.86, 0.84, 0.78), 0.7)
    tile = mat("PROP_FountainZellige", (0.10, 0.42, 0.40), 0.3); water = mat("PROP_FountainWater", (0.18, 0.42, 0.50), 0.05)
    b.cyl((0, 0, 0), 0.7, 4.0, 4.0, stone, 8)
    b.cyl((0, 0, 0.05), 0.68, 3.7, 3.7, tile, 8)
    b.cyl((0, 0, 0.55), 0.02, 3.6, 3.6, water, 8)
    b.cyl((0, 0, 0.6), 1.6, 0.45, 0.35, stone, 8)
    b.cyl((0, 0, 2.2), 0.25, 1.4, 1.2, stone, 8)
    b.cyl((0, 0, 2.45), 0.9, 0.22, 0.12, stone, 8)
    b.sphere((0, 0, 3.45), (0.25, 0.25, 0.25), stone, 8, 6)
    o = b.finish(); export(o, "Fountain"); preview(o, "Fountain", 10, 4)

# ---------------------------------------------------------------- Container (12 m, ribbed)
def container():
    reset(); b = Builder("Container")
    colors = [(0.55, 0.12, 0.08), (0.10, 0.28, 0.45), (0.15, 0.38, 0.20), (0.75, 0.55, 0.12)]
    steel = mat("PROP_ContainerSteel", colors[0], 0.6, 0.3)
    b.box((0, 0, 1.3), (2.44, 12.0, 2.6), steel)
    rib = mat("PROP_ContainerRib", tuple(c * 0.8 for c in colors[0]), 0.6, 0.3)
    for i in range(16):
        y = -5.6 + i * 0.75
        for s in (1, -1): b.box((1.24 * s, y, 1.3), (0.06, 0.12, 2.5), rib)
    o = b.finish(); export(o, "Container"); preview(o, "Container", 16, 3)

# ---------------------------------------------------------------- Bench
def bench():
    reset(); b = Builder("Bench"); wood = mat("PROP_BenchWood", (0.42, 0.28, 0.16), 0.8); iron = mat("PROP_BenchIron", (0.1, 0.1, 0.1), 0.5, 0.6)
    for x in (-0.8, 0.8): b.box((x, 0, 0.22), (0.08, 0.5, 0.44), iron)
    for k in range(3): b.box((0, -0.18 + k * 0.16, 0.46), (1.9, 0.13, 0.04), wood)
    for k in range(2): b.box((0, 0.26, 0.62 + k * 0.16), (1.9, 0.04, 0.12), wood)
    o = b.finish(); export(o, "Bench"); preview(o, "Bench", 4, 1)

# ---------------------------------------------------------------- Mosque (original landmark)
def mosque():
    reset(); b = Builder("Mosque")
    white = mat("PROP_MosqueWhite", WHITE, 0.6); green = mat("PROP_MosqueGreenTile", GREEN_TILE, 0.35)
    stone = mat("PROP_MosqueStone", (0.80, 0.74, 0.62), 0.75); dark = mat("PROP_MosqueOpening", (0.08, 0.07, 0.06), 0.9)
    gold = mat("PROP_MosqueGold", (0.85, 0.65, 0.25), 0.3, 0.9); zellige = mat("PROP_MosqueZellige", (0.12, 0.40, 0.42), 0.3)
    # base podium
    b.box((0, 0, 0.6), (120, 90, 1.2), stone)
    # prayer hall
    b.box((0, 12, 1.2 + 8), (90, 50, 16), white)
    # green tiled hipped roof: a row of low pyramids
    for i in range(5):
        x = -36 + i * 18
        b.cyl((x, 12, 17.2), 6.5, 13.5, 1.5, green, 4)
    b.box((0, 12, 17.0), (92, 52, 0.6), green)
    # arcade along the front (-Y): pillars + dark arched openings
    for i in range(15):
        x = -42 + i * 6
        b.box((x, -13.3, 6.0), (1.4, 1.4, 9.6), white)
        b.box((x + 3, -12.9, 4.5), (4.2, 0.4, 6.6), dark)
        b.sphere((x + 3, -12.9, 7.8), (2.1, 0.22, 1.6), dark, 10, 5)
    b.box((0, -13.6, 11.6), (92, 2.0, 1.6), white)
    b.box((0, -14.65, 2.0), (88, 0.15, 1.2), zellige)          # zellige dado
    # courtyard (sahn) in front, low walls
    b.box((0, -40, 1.5), (100, 1.2, 3.0), white); b.box((-49.5, -27, 1.5), (1.2, 27, 3.0), white); b.box((49.5, -27, 1.5), (1.2, 27, 3.0), white)
    b.cyl((0, -27, 1.2), 0.6, 5.0, 5.0, zellige, 8)             # ablution fountain
    # square minaret at the front corner: shaft, recessed arch panels, gallery, lantern, dome, finial
    mx, my, s = 52, -36, 12.0
    b.box((mx, my, 1.2 + 32), (s, s, 64), stone)
    for lvl in range(4):
        z = 10 + lvl * 13
        for (dx, dy, sx, sy) in ((0, -s / 2 - 0.05, 6.0, 0.3), (0, s / 2 + 0.05, 6.0, 0.3), (-s / 2 - 0.05, 0, 0.3, 6.0), (s / 2 + 0.05, 0, 0.3, 6.0)):
            b.box((mx + dx, my + dy, z + 3.5), (sx, sy, 7.0), zellige)
            b.box((mx + dx * 1.01, my + dy * 1.01, z + 3.0), (sx * 0.55 if sx > 1 else sx, sy * 0.55 if sy > 1 else sy, 4.5), dark)
    b.box((mx, my, 66.0), (s + 1.6, s + 1.6, 1.6), white)       # gallery cornice
    b.box((mx, my, 67.2), (s + 1.6, s + 1.6, 0.8), green)       # crenellation band
    b.box((mx, my, 72.0), (5.5, 5.5, 9.0), stone)               # lantern
    b.box((mx, my, 72.5), (5.6, 5.6, 3.0), zellige)
    b.sphere((mx, my, 77.2), (2.6, 2.6, 2.2), green, 12, 8)     # small dome
    for k, r in enumerate((0.7, 0.55, 0.42)):
        b.sphere((mx, my, 80.2 + k * 1.5), (r, r, r), gold, 10, 6)
    b.cyl((mx, my, 79.0), 6.0, 0.12, 0.08, gold, 6)
    o = b.finish(); export(o, "Mosque"); preview(o, "Mosque", 150, 80)

os.makedirs(OUT, exist_ok=True)
if PREVIEW: os.makedirs(PREVIEW, exist_ok=True)
for fn in (palm, lamp, ficus, fountain, container, bench, mosque):
    MATS.clear(); fn()
print("PROPS_DONE")
