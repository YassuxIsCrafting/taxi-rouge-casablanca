"""
GTA CASABLANCA - protagonist builder v3 (Blender 5.x, run headless):
  blender --background --factory-startup --python build_protagonist.py -- <out_fbx> <out_blend> [preview_dir]

Builds an ORIGINAL stylised character from scratch, following the project's character sheet
(Docs/Reference/protagonist_reference.webp): young man, curly top with skin fade, short goatee, oversized black hoodie
with white palm-tree embroidery (chest + back), white tee showing at the hem, black cargo pants, black/white high-top
sneakers WITHOUT any brand marks. No external assets.
  - continuous lofted body, smooth distance-based skinning (3 influences), 51 bones incl. fingers
  - in-place actions: Idle, Walk, Run, Jump, Fall (with finger poses)
Convention: character faces -Y (Blender front) -> faces +Z in Unity after FBX export. Units: metres.
"""
import bpy, bmesh, math, sys, os
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = argv[0] if len(argv) > 0 else "protagonist.fbx"
OUT_BLEND = argv[1] if len(argv) > 1 else "protagonist.blend"
PREVIEW = argv[2] if len(argv) > 2 else ""

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
V = Vector

# ------------------------------------------------------------------ materials
def material(name, rgb, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m

MATS = {
    "Skin":      material("PRO_Skin",       (0.56, 0.37, 0.27), 0.5),
    "Lips":      material("PRO_Lips",       (0.44, 0.24, 0.20), 0.45),
    "Stubble":   material("PRO_Stubble",    (0.30, 0.20, 0.15), 0.8),
    "Hair":      material("PRO_Hair",       (0.040, 0.026, 0.020), 0.7),
    "HairCurl":  material("PRO_HairCurl",   (0.075, 0.048, 0.034), 0.65),
    "HairFade":  material("PRO_HairFade",   (0.16, 0.11, 0.085), 0.85),
    "Hoodie":    material("PRO_Hoodie",     (0.030, 0.030, 0.033), 0.95),
    "HoodieDk":  material("PRO_HoodiePocket",(0.042, 0.042, 0.046), 0.95),
    "Rib":       material("PRO_HoodieRib",  (0.020, 0.020, 0.022), 0.98),
    "Embroidery":material("PRO_Embroidery", (0.80, 0.80, 0.78), 0.9),
    "Drawstring":material("PRO_Drawstring", (0.70, 0.70, 0.68), 0.8),
    "TShirt":    material("PRO_TShirt",     (0.88, 0.88, 0.86), 0.9),
    "Pants":     material("PRO_CargoPants", (0.050, 0.050, 0.055), 0.9),
    "PantsDk":   material("PRO_CargoPocket",(0.036, 0.036, 0.040), 0.92),
    "Metal":     material("PRO_Metal",      (0.55, 0.55, 0.55), 0.35, 1.0),
    "ShoeWhite": material("PRO_ShoeWhite",  (0.90, 0.90, 0.89), 0.55),
    "ShoeBlack": material("PRO_ShoeBlack",  (0.035, 0.035, 0.038), 0.45),
    "EyeWhite":  material("PRO_EyeWhite",   (0.85, 0.83, 0.80), 0.25),
    "Iris":      material("PRO_Iris",       (0.20, 0.11, 0.05), 0.2),
    "Pupil":     material("PRO_Pupil",      (0.01, 0.01, 0.01), 0.1),
}
MAT_ORDER = list(MATS.keys())

# Variants (pedestrians): GTA_VARIANT='{"colors": {"Hoodie": [r,g,b], ...}, "palm": false, "curls": 0, "decimate": 0.3}'
import json
VARIANT = json.loads(os.environ.get("GTA_VARIANT", "{}"))
for _k, _rgb in VARIANT.get("colors", {}).items():
    _m = MATS[_k]; _b = _m.node_tree.nodes.get("Principled BSDF")
    _b.inputs["Base Color"].default_value = (*_rgb, 1); _m.diffuse_color = (*_rgb, 1)
CURLS = int(VARIANT.get("curls", 340))
FEMALE, SLEEVES, DRESS = bool(VARIANT.get("female")), VARIANT.get("sleeves", "long"), VARIANT.get("dress")  # dress: None | "djellaba" | "abaya"


# ------------------------------------------------------------------ skeleton (T-pose)
BONES = [  # name, head, tail, parent
    ("Hips", (0, 0, 0.96), (0, 0, 1.06), None),
    ("Spine", (0, 0, 1.06), (0, 0, 1.22), "Hips"),
    ("Chest", (0, 0, 1.22), (0, 0, 1.50), "Spine"),
    ("Neck", (0, 0, 1.50), (0, -0.005, 1.585), "Chest"),
    ("Head", (0, -0.005, 1.585), (0, -0.005, 1.79), "Neck"),
]
FINGERS = {  # name: (base y offset, segment lengths, base radius, base x)
    "Index":  (-0.031, (0.042, 0.026, 0.022), 0.0098, 0.834),
    "Middle": (-0.010, (0.046, 0.029, 0.023), 0.0102, 0.837),
    "Ring":   (0.011, (0.043, 0.027, 0.022), 0.0096, 0.834),
    "Pinky":  (0.030, (0.034, 0.021, 0.019), 0.0085, 0.827),
}
HAND_Z = 1.447
THUMB_BASE = V((0.752, -0.034, 1.438))
THUMB_DIR = V((0.82, -0.42, -0.40)).normalized()
THUMB_LEN = (0.032, 0.026, 0.022)

for side, s in (("Left", 1), ("Right", -1)):
    BONES += [
        (f"{side}Shoulder", (0.03 * s, 0, 1.44), (0.18 * s, 0, 1.45), "Chest"),
        (f"{side}Arm", (0.18 * s, 0, 1.45), (0.47 * s, 0, 1.45), f"{side}Shoulder"),
        (f"{side}ForeArm", (0.47 * s, 0, 1.45), (0.735 * s, 0, 1.447), f"{side}Arm"),
        (f"{side}Hand", (0.735 * s, 0, 1.447), (0.835 * s, 0, 1.447), f"{side}ForeArm"),
        (f"{side}UpLeg", (0.095 * s, 0, 0.93), (0.095 * s, 0.0, 0.51), "Hips"),
        (f"{side}Leg", (0.095 * s, 0.0, 0.51), (0.095 * s, 0.02, 0.09), f"{side}UpLeg"),
        (f"{side}Foot", (0.095 * s, 0.02, 0.09), (0.095 * s, -0.11, 0.03), f"{side}Leg"),
        (f"{side}ToeBase", (0.095 * s, -0.11, 0.03), (0.095 * s, -0.18, 0.03), f"{side}Foot"),
    ]
    for fname, (yoff, lens, _r, bx) in FINGERS.items():
        p = V((bx * s, yoff, HAND_Z))
        parent = f"{side}Hand"
        for i, L in enumerate(lens):
            q = p + V((L * s, 0, 0))
            BONES.append((f"{side}Hand{fname}{i + 1}", tuple(p), tuple(q), parent))
            parent = f"{side}Hand{fname}{i + 1}"; p = q
    p = V((THUMB_BASE.x * s, THUMB_BASE.y, THUMB_BASE.z)); d = V((THUMB_DIR.x * s, THUMB_DIR.y, THUMB_DIR.z))
    parent = f"{side}Hand"
    for i, L in enumerate(THUMB_LEN):
        q = p + d * L
        BONES.append((f"{side}HandThumb{i + 1}", tuple(p), tuple(q), parent))
        parent = f"{side}HandThumb{i + 1}"; p = q

arm_data = bpy.data.armatures.new("Protagonist_Rig")
rig = bpy.data.objects.new("Protagonist", arm_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, h, t, parent in BONES:
    eb = arm_data.edit_bones.new(name)
    eb.head, eb.tail, eb.roll = h, t, 0
    if parent:
        eb.parent = arm_data.edit_bones[parent]; eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
SEG = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm_data.bones}

# ------------------------------------------------------------------ mesh building
parts = []

def _seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (p - (a + ab * t)).length

def skin(obj, bones, power=6.0, allow=None):
    """Smooth weights from distance to bone segments (top 3 influences). allow(bone, p) filters candidates per vertex."""
    groups = {b: obj.vertex_groups.new(name=b) for b in bones}
    mw = obj.matrix_world
    for v in obj.data.vertices:
        p = mw @ v.co
        ws = []
        for b in bones:
            if allow is not None and not allow(b, p): continue
            d = _seg_dist(p, *SEG[b]) + 1e-4
            ws.append((1.0 / d ** power, b))
        ws.sort(reverse=True)
        ws = ws[:3]
        tot = sum(w for w, _ in ws)
        for w, b in ws:
            if w / tot > 0.01: groups[b].add([v.index], w / tot, "REPLACE")

def finalize(obj, bones, subdiv=0, smooth=True, bevel=0.0, power=6.0, allow=None):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if bevel > 0:
        m = obj.modifiers.new("bevel", "BEVEL"); m.width = bevel; m.segments = 3
        bpy.ops.object.modifier_apply(modifier=m.name)
    if subdiv > 0:
        m = obj.modifiers.new("sub", "SUBSURF"); m.levels = subdiv; m.render_levels = subdiv
        bpy.ops.object.modifier_apply(modifier=m.name)
    if smooth: bpy.ops.object.shade_smooth()
    obj.select_set(False)
    skin(obj, bones, power, allow)
    parts.append(obj)
    return obj

def new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for k in MAT_ORDER: me.materials.append(MATS[k])
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    return o

def mi(key): return MAT_ORDER.index(key)

def loft(name, rings, mats, bones, ref_up, segs=20, cap0=True, cap1=True, subdiv=1, power=6.0, allow=None, face_mat=None):
    """rings: [(center, ru, rv, (du, dv) offset optional)], mats: material key per segment (len(rings)-1)."""
    bm = bmesh.new()
    ref_up = V(ref_up)
    loops = []
    n = len(rings)
    for i, r in enumerate(rings):
        c = V(r[0]); ru, rv = r[1], r[2]
        d = (V(rings[min(i + 1, n - 1)][0]) - V(rings[max(i - 1, 0)][0])).normalized()
        u = d.cross(ref_up).normalized(); w = u.cross(d).normalized()
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            ring.append(bm.verts.new(c + u * ru * math.cos(a) + w * rv * math.sin(a)))
        loops.append(ring)
    for i in range(n - 1):
        for k in range(segs):
            f = bm.faces.new((loops[i][k], loops[i][(k + 1) % segs], loops[i + 1][(k + 1) % segs], loops[i + 1][k]))
            f.material_index = mi(mats[i])
            if face_mat is not None:
                k2 = face_mat(f.calc_center_median(), mats[i])
                if k2: f.material_index = mi(k2)
    if cap0:
        c = bm.verts.new(V(rings[0][0]))
        for k in range(segs):
            f = bm.faces.new((c, loops[0][(k + 1) % segs], loops[0][k])); f.material_index = mi(mats[0])
    if cap1:
        c = bm.verts.new(V(rings[-1][0]))
        for k in range(segs):
            f = bm.faces.new((c, loops[-1][k], loops[-1][(k + 1) % segs])); f.material_index = mi(mats[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finalize(new_obj(name, bm), bones, subdiv=subdiv, power=power, allow=allow)

def ellipsoid(name, loc, scale, mat, bones, seg=24, rings=14, deform=None, keep=None, subdiv=0, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    drop = []
    for v in bm.verts:
        unit = v.co.copy()
        if keep and not keep(unit): drop.append(v)
        co = V((unit.x * scale[0], unit.y * scale[1], unit.z * scale[2]))
        if deform: co = deform(co, unit)
        v.co = co
    if drop:
        bmesh.ops.delete(bm, geom=drop, context="VERTS")
    for f in bm.faces: f.material_index = mi(mat)
    m = Matrix.Translation(V(loc)) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y") @ Matrix.Rotation(rot[0], 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return finalize(new_obj(name, bm), bones, subdiv=subdiv)

def box(name, loc, size, mat, bones, rot=(0, 0, 0), bevel=0.0, subdiv=0, smooth=True, allow=None, power=6.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = V((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    for f in bm.faces: f.material_index = mi(mat)
    m = Matrix.Translation(V(loc)) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y") @ Matrix.Rotation(rot[0], 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return finalize(new_obj(name, bm), bones, subdiv=subdiv, bevel=bevel, smooth=smooth, allow=allow, power=power)

# ------------------------------------------------------------------ torso: oversized hoodie over a white tee, cargo pants
import random
random.seed(7)
TORSO = [  # z, half width, half depth, y offset, material of the segment BELOW this ring
    (0.855, 0.090, 0.075, 0.000, "Pants"),
    (0.880, 0.156, 0.110, 0.000, "Pants"),
    (0.925, 0.178, 0.120, 0.004, "Pants"),
    (0.945, 0.180, 0.122, 0.004, "Pants"),
    (0.950, 0.182, 0.124, 0.004, "TShirt"),
    (0.972, 0.190, 0.130, 0.005, "TShirt"),
    (0.975, 0.205, 0.142, 0.006, "Rib"),
    (1.030, 0.203, 0.140, 0.006, "Rib"),
    (1.040, 0.210, 0.146, 0.006, "Hoodie"),
    (1.130, 0.210, 0.145, 0.008, "Hoodie"),
    (1.230, 0.210, 0.142, 0.010, "Hoodie"),
    (1.320, 0.216, 0.142, 0.012, "Hoodie"),
    (1.400, 0.218, 0.138, 0.012, "Hoodie"),
    (1.450, 0.198, 0.122, 0.012, "Hoodie"),
    (1.485, 0.125, 0.092, 0.012, "Hoodie"),
    (1.498, 0.078, 0.072, 0.008, "TShirt"),
    (1.512, 0.057, 0.057, 0.002, "Skin"),
    (1.530, 0.054, 0.054, 0.000, "Skin"),
    (1.600, 0.050, 0.052, 0.004, "Skin"),
]
if FEMALE:   # narrower shoulders and waist, wider hips, a fuller chest
    def _fem(z, hw, hd, yo):
        pts = [(0.85, 1.0, 1.0, 0), (0.95, 1.02, 1.03, 0), (1.04, .93, .96, 0), (1.16, .78, .84, 0), (1.24, .82, .95, -.008), (1.32, .86, 1.08, -.020), (1.40, .84, .95, -.008), (1.45, .84, .92, 0), (1.49, .9, .9, 0), (1.62, .84, .84, 0)]
        for a, b in zip(pts, pts[1:]):
            if a[0] <= z <= b[0]:
                t = (z - a[0]) / (b[0] - a[0]); k = [a[i] + (b[i] - a[i]) * t for i in (1, 2, 3)]
                return hw * k[0], hd * k[1], yo + k[2]
        return hw, hd, yo
    TORSO = [(t[0], *_fem(*t[:4]), t[4]) for t in TORSO]
TORSO_BONES = ["Hips", "Spine", "Chest", "Neck", "Head", "LeftShoulder", "RightShoulder", "LeftUpLeg", "RightUpLeg"]
def torso_allow(b, p):
    if b.endswith("UpLeg"): return p.z < 0.975           # only the crotch/hip area follows the thighs
    if b.endswith("Shoulder"): return p.z > 1.30          # upper chest follows the clavicles
    if b in ("Neck", "Head"): return p.z > 1.43
    if b == "Hips": return p.z < 1.14
    return True
loft("Torso", [((0, t[3], t[0]), t[1], t[2]) for t in TORSO], [t[4] for t in TORSO[1:]],
     TORSO_BONES, ref_up=(0, 1, 0), segs=28, power=5.0, allow=torso_allow)

SHRINK = 0.965  # subdivision pulls the lofted surface inward by ~3.5 %
def torso_surface_y(x, z, face):
    """Y of the (subdivided) torso surface at (x, z); face=-1 front, +1 back."""
    for i in range(len(TORSO) - 1):
        z0, z1 = TORSO[i][0], TORSO[i + 1][0]
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            hw = TORSO[i][1] + (TORSO[i + 1][1] - TORSO[i][1]) * t
            hd = TORSO[i][2] + (TORSO[i + 1][2] - TORSO[i][2]) * t
            yo = TORSO[i][3] + (TORSO[i + 1][3] - TORSO[i][3]) * t
            return yo + face * hd * SHRINK * math.sqrt(max(0.0, 1 - (x / (hw * SHRINK)) ** 2))
    return 0.0

def decal_blobs(name, blobs, mat, face, lift=0.0032):
    """Flat ellipsoids pressed onto the torso surface (embroidery). blobs: (x, z, length, width, angle_rad)."""
    bm = bmesh.new()
    for (x, z, L, W, ang) in blobs:
        y = torso_surface_y(x, z, face) + face * lift
        m = (Matrix.Translation(V((x, y, z))) @ Matrix.Rotation(-face * ang, 4, "Y")
             @ Matrix.Diagonal(V((L, 0.0012, W, 1.0))))
        bmesh.ops.create_uvsphere(bm, u_segments=6, v_segments=4, radius=1.0, matrix=m)
    for f in bm.faces: f.material_index = mi(mat)
    return finalize(new_obj(name, bm), TORSO_BONES, power=5.0, allow=torso_allow)

def palm_tree(name, cx, cz, h, face):
    """Original stylised palm-tree embroidery (trunk + 9 drooping fronds), mirrored for the back."""
    blobs = []
    crown = V((cx + 0.04 * h, 0, cz + 0.22 * h))
    base = V((cx - 0.02 * h, 0, cz - 0.50 * h))
    n = 12
    for i in range(n):              # slightly curved trunk, thicker at the base
        t = i / (n - 1)
        x = base.x + (crown.x - base.x) * t + 0.05 * h * math.sin(t * math.pi)
        z = base.z + (crown.z - base.z) * t
        blobs.append((x, z, 0.026 * h * (1.25 - 0.45 * t), 0.055 * h, math.radians(-8 * math.cos(t * math.pi))))
    for k in range(9):              # fronds fanning out and drooping
        a0 = math.radians(-5 + k * 23.75)          # 0 = right, 180 = left
        length = h * (0.40 if 2 <= k <= 6 else 0.33)
        for j in range(7):
            t = (j + 0.5) / 7
            droop = math.radians(55) * t * t * (1 if math.cos(a0) >= 0 else -1)
            ang = a0 - droop if math.cos(a0) >= 0 else a0 - droop
            px = crown.x + math.cos(a0) * length * t - math.sin(a0) * 0.0
            pz = crown.z + math.sin(a0) * length * t - (0.30 + 0.35 * abs(math.cos(a0))) * length * t * t
            w = 0.045 * h * (1.0 - 0.75 * t) + 0.006 * h
            blobs.append((px, pz, length / 7 * 0.75, w, -math.atan2(pz - crown.z, px - crown.x)))
            # leaflets: small side blobs give the embroidered frond texture
            if j % 2 == 0 and j > 0:
                for sgn in (1, -1):
                    lx = px + sgn * 0.035 * h * math.sin(a0); lz = pz - sgn * 0.035 * h * math.cos(a0)
                    blobs.append((lx, lz, 0.028 * h, 0.009 * h, -math.atan2(pz - crown.z, px - crown.x) + sgn * 0.6))
    if face > 0:  # seen from behind: mirror so it reads the same way
        blobs = [(2 * cx - x, z, L, W, -a) for (x, z, L, W, a) in blobs]
    return decal_blobs(name, blobs, "Embroidery", face)

if VARIANT.get("palm", True):
    palm_tree("PalmChest", 0.098, 1.355, 0.085, -1)   # wearer's left chest
    palm_tree("PalmBack", 0.0, 1.215, 0.29, +1)       # large back print

# kangaroo pocket + side openings, drawstrings, rolled hood
box("KangarooPocket", (0, torso_surface_y(0, 1.095, -1) - 0.0015, 1.095), (0.25, 0.007, 0.125), "HoodieDk", TORSO_BONES,
    bevel=0.008, allow=torso_allow, power=5.0)
for s in (1, -1):
    box(f"PocketEdge{s}", (0.118 * s, torso_surface_y(0.118, 1.10, -1) - 0.003, 1.10), (0.012, 0.008, 0.115), "Rib", TORSO_BONES,
        rot=(0, 0.35 * s, 0), bevel=0.003, allow=torso_allow, power=5.0)
    pts = [((0.030 * s, -0.098, 1.482), 0.0045, 0.0045), ((0.033 * s, torso_surface_y(0.033, 1.43, -1) - 0.006, 1.43), 0.004, 0.004),
           ((0.036 * s, torso_surface_y(0.036, 1.36, -1) - 0.006, 1.36), 0.004, 0.004),
           ((0.038 * s, torso_surface_y(0.038, 1.29, -1) - 0.006, 1.29), 0.004, 0.004)]
    loft(f"Drawstring{s}", pts, ["Drawstring"] * 3, TORSO_BONES, ref_up=(0, 1, 0), segs=8, subdiv=0, power=5.0, allow=torso_allow)
    ellipsoid(f"Aglet{s}", (0.038 * s, torso_surface_y(0.038, 1.283, -1) - 0.006, 1.283), (0.005, 0.005, 0.012), "Metal", ["Spine", "Chest"])
    ellipsoid(f"Eyelet{s}", (0.030 * s, -0.096, 1.478), (0.008, 0.003, 0.008), "Metal", ["Chest"], seg=12, rings=6)
HOOD = []
for i in range(15):
    th = math.radians(-38 + i * (256 / 14))
    x, y = 0.100 * math.cos(th), 0.090 * math.sin(th) + 0.012
    back = max(0.0, math.sin(th))
    HOOD.append(((x, y, 1.478 + 0.040 * back), 0.030 + 0.016 * back, 0.034 + 0.012 * back))
loft("HoodRoll", HOOD, ["Hoodie"] * 14, TORSO_BONES, ref_up=(0, 0, 1), segs=16, power=5.0, allow=torso_allow)
ellipsoid("HoodDrape", (0, 0.106, 1.442), (0.112, 0.026, 0.072), "Hoodie", TORSO_BONES, seg=24, rings=12, keep=lambda c: c.y > -0.2)
parts[-1].vertex_groups.clear(); skin(parts[-1], TORSO_BONES, 5.0, torso_allow)

# ------------------------------------------------------------------ head (young man, curly top with skin fade)
def head_shape(co, unit):
    x, y, z = co
    if unit.z < 0:
        k = -unit.z
        x *= 1 - 0.30 * k ** 1.5
        if unit.y < 0: y *= 1 - 0.08 * k
    if unit.y < -0.6:
        y = -0.6 * 0.105 + (y + 0.6 * 0.105) * 0.55
    if unit.y > 0: y *= 1.06
    if abs(unit.x) > 0.7 and -0.2 < unit.z < 0.4: x *= 0.97
    return V((x, y, z))

HEAD_C = V((0, 0.006, 1.675)); HEAD_S = (0.088, 0.104, 0.117)
ellipsoid("Head", HEAD_C, HEAD_S, "Skin", ["Head"], seg=36, rings=22, deform=head_shape, subdiv=1)
ellipsoid("Jaw", (0, -0.034, 1.603), (0.054, 0.060, 0.042) if FEMALE else (0.064, 0.064, 0.044), "Skin", ["Head"], seg=24, rings=12)
ellipsoid("Chin", (0, -0.074, 1.584), (0.026, 0.021, 0.021), "Skin", ["Head"], seg=16, rings=10)
# light stubble on the jaw line, short goatee and moustache
ellipsoid("JawStubble", (0, -0.035, 1.602), (0.0650, 0.0652, 0.0450), "Stubble", ["Head"], seg=24, rings=12,
          keep=lambda c: c.z < -0.35 and c.y < 0.3)
ellipsoid("Goatee", (0, -0.0755, 1.583), (0.0215, 0.0222, 0.0222), "Stubble", ["Head"], seg=16, rings=10, keep=lambda c: c.z < 0.2 and c.y < 0.2)
ellipsoid("Moustache", (0, -0.0985, 1.6265), (0.023, 0.006, 0.0042), "Stubble", ["Head"], seg=16, rings=8)
ellipsoid("UpperLip", (0, -0.0985, 1.6155), (0.019, 0.0068, 0.0052), "Lips", ["Head"], seg=16, rings=8)
ellipsoid("LowerLip", (0, -0.0968, 1.6050), (0.0180, 0.0078, 0.0068), "Lips", ["Head"], seg=16, rings=8)
loft("NoseBridge", [((0, -0.096, 1.690), 0.0075, 0.006), ((0, -0.106, 1.666), 0.0105, 0.009), ((0, -0.113, 1.648), 0.0100, 0.0092)],
     ["Skin", "Skin"], ["Head"], ref_up=(0, 1, 0), segs=12, subdiv=1)
ellipsoid("NoseTip", (0, -0.1155, 1.6435), (0.0112, 0.0098, 0.0098), "Skin", ["Head"], seg=16, rings=10)
for s in (1, -1):
    ellipsoid(f"NoseWing{s}", (0.0108 * s, -0.1055, 1.6415), (0.0078, 0.0078, 0.0064), "Skin", ["Head"], seg=12, rings=8)
    ex = 0.035 * s
    ellipsoid(f"EyeBall{s}", (ex, -0.0730, 1.686), (0.0150, 0.0110, 0.0110), "EyeWhite", ["Head"], seg=16, rings=10)
    ellipsoid(f"Iris{s}", (ex, -0.0828, 1.686), (0.0070, 0.0025, 0.0070), "Iris", ["Head"], seg=16, rings=8)
    ellipsoid(f"Pupil{s}", (ex, -0.0849, 1.686), (0.0030, 0.0010, 0.0030), "Pupil", ["Head"], seg=12, rings=6)
    ellipsoid(f"UpperLid{s}", (ex, -0.0735, 1.6875), (0.0163, 0.0123, 0.0118), "Skin", ["Head"], seg=16, rings=10, keep=lambda c: c.z > -0.05)
    ellipsoid(f"LowerLid{s}", (ex, -0.0737, 1.6845), (0.0160, 0.0119, 0.0105), "Skin", ["Head"], seg=16, rings=10, keep=lambda c: c.z < -0.40)
    ellipsoid(f"Brow{s}", (0.036 * s, -0.0905, 1.7045), (0.0215, 0.0058, 0.0060), "Hair", ["Head"], seg=16, rings=8, rot=(0, 0.10 * s, 0))
    ellipsoid(f"Ear{s}", (0.087 * s, 0.012, 1.668), (0.013, 0.024, 0.033), "Skin", ["Head"], seg=16, rings=10)
    ellipsoid(f"EarInner{s}", (0.094 * s, 0.010, 1.668), (0.006, 0.014, 0.022), "Lips", ["Head"], seg=12, rings=8)

# skin fade: tight shell on the sides/back, cut around face and ears
def fade_keep(c):
    if c.z < -0.32: return False                    # stops above the neck
    if c.y < -0.15 and c.z < 0.66: return False     # face, forehead and temples stay clear
    if c.y < 0.25 and c.z < 0.05: return False      # cheeks / sideburn area
    if abs(c.x) > 0.75 and -0.40 < c.z < 0.25 and c.y < 0.45: return False  # ears
    return True
ellipsoid("HairFade", HEAD_C, (HEAD_S[0] * 1.014, HEAD_S[1] * 1.012, HEAD_S[2] * 1.012), "HairFade", ["Head"], seg=36, rings=22,
          deform=head_shape, keep=fade_keep, subdiv=1)

# curly top: dark base cap + ~350 scattered curls (one mesh)
CAP_C, CAP_S = V((0, 0.004, 1.708)), V((0.090, 0.106, 0.093))
def cap_keep(c):
    if c.z < 0.10: return False
    if c.y < -0.55 and c.z < 0.45: return False
    return True
ellipsoid("HairCap", tuple(CAP_C), tuple(CAP_S), "Hair", ["Head"], seg=32, rings=18, keep=cap_keep, subdiv=1)
bm = bmesh.new()
curl_faces = []
def add_curl(u, r, mat):
    p = CAP_C + V((u.x * CAP_S.x, u.y * CAP_S.y, u.z * CAP_S.z)) + u * (r * 0.55)
    m = Matrix.Translation(p) @ Matrix.Rotation(random.uniform(0, 6.28), 4, V((random.random(), random.random(), random.random())).normalized()) \
        @ Matrix.Diagonal(V((r, r * 0.85, r * 1.1, 1.0)))
    before = set(bm.faces)
    bmesh.ops.create_uvsphere(bm, u_segments=7, v_segments=5, radius=1.0, matrix=m)
    for f in bm.faces:
        if f not in before: f.material_index = mi(mat)
n = 0
while n < CURLS:
    u = V((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(0.05, 1))).normalized()
    if u.z < 0.22 or (u.y < -0.55 and u.z < 0.45): continue
    add_curl(u, random.uniform(0.0105, 0.0165), "HairCurl" if random.random() < 0.35 else "Hair"); n += 1
for i in range(26 if CURLS > 0 else 0):  # a few curls falling on the forehead
    u = V((random.uniform(-0.45, 0.45), -0.92, random.uniform(0.28, 0.48))).normalized()
    add_curl(u, random.uniform(0.010, 0.014), "Hair" if i % 3 else "HairCurl")
finalize(new_obj("Curls", bm), ["Head"])

# ------------------------------------------------------------------ limbs and hands
for side, s in (("Left", 1), ("Right", -1)):
    ARM = [  # x, radius depth(y), radius height(z), material of the segment BELOW this ring
        (0.11, 0.080, 0.084, "Hoodie"), (0.19, 0.078, 0.082, "Hoodie"), (0.26, 0.070, 0.072, "Hoodie"),
        (0.35, 0.064, 0.065, "Hoodie"), (0.43, 0.060, 0.060, "Hoodie"), (0.47, 0.059, 0.058, "Hoodie"),
        (0.54, 0.058, 0.056, "Hoodie"), (0.62, 0.055, 0.053, "Hoodie"), (0.655, 0.051, 0.049, "Hoodie"),
        (0.668, 0.041, 0.039, "Rib"), (0.703, 0.038, 0.036, "Rib"), (0.706, 0.032, 0.026, "Skin"), (0.730, 0.031, 0.023, "Skin"),
    ]
    if FEMALE: ARM = [(a[0], a[1] * (.66 if a[0] < .2 else .74), a[2] * (.66 if a[0] < .2 else .74), a[3]) for a in ARM]
    if SLEEVES == "short":
        ARM = [(x, ry * (1 if x < .36 else .72), rz * (1 if x < .36 else .72), m if x < .36 else "Skin") for x, ry, rz, m in ARM]
        ARM.insert(4, (0.352, 0.064 * .72, 0.065 * .72, "Skin"))
    if DRESS: ARM = [(x, ry * (1.12 if x < .66 else 1.35), rz * (1.12 if x < .66 else 1.35), m) if m != "Skin" else (x, ry, rz, m) for x, ry, rz, m in ARM]
    loft(f"{side}ArmSkin", [((a[0] * s, 0.0, 1.45 - 0.003 * (a[0] > 0.6)), a[1], a[2]) for a in ARM], [a[3] for a in ARM[1:]],
         [f"{side}Shoulder", f"{side}Arm", f"{side}ForeArm", f"{side}Hand", "Chest"], ref_up=(0, 0, 1), segs=20)
    LEG = [  # z, radius x, radius y, y offset, material
        (0.985, 0.100, 0.105, 0.004, "Pants"), (0.92, 0.102, 0.108, 0.004, "Pants"), (0.82, 0.094, 0.098, 0.0, "Pants"),
        (0.70, 0.087, 0.090, 0.0, "Pants"), (0.60, 0.081, 0.084, 0.0, "Pants"), (0.51, 0.077, 0.080, 0.002, "Pants"),
        (0.42, 0.075, 0.078, 0.006, "Pants"), (0.32, 0.073, 0.076, 0.010, "Pants"), (0.23, 0.071, 0.074, 0.014, "Pants"),
        (0.185, 0.075, 0.079, 0.016, "Pants"), (0.165, 0.079, 0.083, 0.017, "Pants"), (0.150, 0.080, 0.084, 0.018, "Pants"),
    ]
    loft(f"{side}LegSkin", [((0.095 * s, l[3], l[0]), l[1], l[2]) for l in LEG], [l[4] for l in LEG[1:]],
         ["Hips", f"{side}UpLeg", f"{side}Leg", f"{side}Foot"], ref_up=(0, 1, 0), segs=20, power=6.0)
    if FEMALE: LEG = [(l[0], l[1] * .9, l[2] * .9, l[3], l[4]) for l in LEG]
    # cargo pocket with flap and snap on the outer thigh, back pocket
    def leg_rx(z):
        for i in range(len(LEG) - 1):
            if LEG[i + 1][0] <= z <= LEG[i][0]:
                t = (z - LEG[i][0]) / (LEG[i + 1][0] - LEG[i][0]); return LEG[i][1] + (LEG[i + 1][1] - LEG[i][1]) * t
        return 0.08
    ox = 0.095 + leg_rx(0.64) * SHRINK
    leg_bones = ["Hips", f"{side}UpLeg", f"{side}Leg"]
    box(f"{side}CargoPocket", ((ox + 0.002) * s, 0.004, 0.635), (0.010, 0.135, 0.165), "PantsDk", leg_bones, bevel=0.004, power=6.0)
    box(f"{side}CargoFlap", ((ox + 0.0075) * s, 0.004, 0.722), (0.011, 0.142, 0.045), "Pants", leg_bones, bevel=0.004, power=6.0)
    ellipsoid(f"{side}Snap", ((ox + 0.014) * s, 0.004, 0.712), (0.003, 0.007, 0.007), "Metal", [f"{side}UpLeg"], seg=10, rings=6)
    box(f"{side}BackPocket", (0.085 * s, 0.118, 0.905), (0.080, 0.006, 0.085), "PantsDk", TORSO_BONES + leg_bones[1:], bevel=0.004,
        allow=lambda b, p: torso_allow(b, p) if b in TORSO_BONES else True, power=5.0)
    # high-top sneakers (black/white colour blocking, no brand marks)
    fx = 0.095 * s; fb = [f"{side}Foot", f"{side}ToeBase"]
    UPPER = [  # y, z centre, half width, half height, material of the segment BELOW (heel -> toe)
        (0.104, 0.074, 0.036, 0.046, "ShoeBlack"), (0.090, 0.078, 0.050, 0.064, "ShoeBlack"), (0.050, 0.074, 0.054, 0.066, "ShoeBlack"),
        (0.012, 0.068, 0.055, 0.060, "ShoeWhite"), (-0.040, 0.060, 0.055, 0.050, "ShoeWhite"), (-0.084, 0.053, 0.054, 0.040, "ShoeWhite"),
        (-0.112, 0.047, 0.052, 0.034, "ShoeBlack"), (-0.142, 0.041, 0.046, 0.027, "ShoeBlack"), (-0.164, 0.036, 0.032, 0.018, "ShoeBlack"),
    ]
    loft(f"{side}Upper", [((fx, u[0], u[1]), u[2], u[3]) for u in UPPER], [u[4] for u in UPPER[1:]], fb, ref_up=(0, 0, 1), segs=20, power=6.0)
    SOLE = [(0.108, 0.040), (0.090, 0.052), (0.040, 0.056), (-0.030, 0.057), (-0.100, 0.056), (-0.145, 0.050), (-0.172, 0.032)]
    loft(f"{side}Midsole", [((fx, y, 0.023), w + 0.002, 0.016) for y, w in SOLE], ["ShoeWhite"] * 6, fb, ref_up=(0, 0, 1), segs=20, power=6.0)
    loft(f"{side}Outsole", [((fx, y, 0.009), w + 0.004, 0.009) for y, w in SOLE], ["ShoeBlack"] * 6, fb, ref_up=(0, 0, 1), segs=20, power=6.0)
    box(f"{side}Tongue", (fx, -0.030, 0.124), (0.046, 0.060, 0.030), "ShoeBlack", fb, rot=(-0.45, 0, 0), bevel=0.010)
    COLLAR = [((fx, 0.020, 0.090), 0.056, 0.066), ((fx, 0.018, 0.135), 0.062, 0.070), ((fx, 0.016, 0.180), 0.064, 0.068)]
    loft(f"{side}Collar", COLLAR, ["ShoeBlack", "ShoeBlack"], [f"{side}Leg", f"{side}Foot"], ref_up=(0, 1, 0), segs=20, power=6.0)
    for k in range(5):  # white laces crossing the throat
        y = -0.088 + k * 0.019; z = 0.088 + k * 0.0085
        box(f"{side}Lace{k}", (fx, y, z), (0.050, 0.007, 0.006), "ShoeWhite", fb, rot=(-0.45, 0, 0.18 * (1 if k % 2 else -1)), bevel=0.002)
    # palm (back of hand faces +Z in T-pose)
    loft(f"{side}Palm", [((0.712 * s, 0.0, 1.448), 0.030, 0.022), ((0.745 * s, -0.002, 1.448), 0.034, 0.018),
                        ((0.790 * s, -0.001, 1.448), 0.041, 0.016), ((0.832 * s, 0.000, 1.447), 0.042, 0.0135),
                        ((0.842 * s, 0.000, 1.447), 0.036, 0.010)],
         ["Skin"] * 4, [f"{side}Hand", f"{side}ForeArm"], ref_up=(0, 0, 1), segs=16, subdiv=1, power=8.0)
    for fname, (yoff, lens, r0, bx) in FINGERS.items():
        pts = [V((bx * s - 0.012 * s, yoff, HAND_Z))]
        x = bx
        for L in lens:
            x += L; pts.append(V((x * s, yoff, HAND_Z)))
        radii = [r0 * 1.05, r0, r0 * 0.9, r0 * 0.8]
        rings = [(tuple(p), radii[i], radii[i] * 0.88) for i, p in enumerate(pts)]
        bones = [f"{side}Hand"] + [f"{side}Hand{fname}{i + 1}" for i in range(3)]
        loft(f"{side}{fname}", rings, ["Skin"] * 3, bones, ref_up=(0, 0, 1), segs=10, cap0=True, cap1=False, subdiv=1, power=8.0)
        ellipsoid(f"{side}{fname}Tip", tuple(pts[-1]), (radii[-1], radii[-1], radii[-1] * 0.88), "Skin", [f"{side}Hand{fname}3"], seg=10, rings=6)
    tb = V((THUMB_BASE.x * s, THUMB_BASE.y, THUMB_BASE.z)); td = V((THUMB_DIR.x * s, THUMB_DIR.y, THUMB_DIR.z))
    pts = [tb - td * 0.012]; p = tb
    for L in THUMB_LEN:
        p = p + td * L; pts.append(p)
    radii = [0.0135, 0.0125, 0.0112, 0.0098]
    loft(f"{side}Thumb", [(tuple(p), radii[i], radii[i] * 0.9) for i, p in enumerate(pts)], ["Skin"] * 3,
         [f"{side}Hand"] + [f"{side}HandThumb{i + 1}" for i in range(3)], ref_up=(0, 0, 1), segs=10, cap0=True, cap1=False, subdiv=1, power=8.0)
    ellipsoid(f"{side}ThumbTip", tuple(pts[-1]), (0.0098, 0.0098, 0.009), "Skin", [f"{side}HandThumb3"], seg=10, rings=6)


# ------------------------------------------------------------------ outfits of the pedestrian variants
def remove_parts(prefixes):
    for o in [o for o in parts if o.name.startswith(tuple(prefixes))]:
        parts.remove(o); bpy.data.objects.remove(o)

def cut_below(prefix, keep):
    """Deletes the vertices of matching parts for which keep(co) is false (hidden under a robe)."""
    for o in parts:
        if not o.name.endswith(prefix): continue
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep(v.co)], context="VERTS"); bm.to_mesh(o.data); bm.free()

LEG_NAMES = [f"{s}{n}" for s in ("Left", "Right") for n in ("CargoPocket", "CargoFlap", "Snap")]
HAIR_PARTS = ["HairFade", "HairCap", "Curls"]
if VARIANT.get("plain"): remove_parts(["KangarooPocket", "PocketEdge", "Drawstring", "Aglet", "Eyelet"] + LEG_NAMES)
if not VARIANT.get("hood", True): remove_parts(["HoodRoll", "HoodDrape"])
if not VARIANT.get("stubble", True): remove_parts(["JawStubble", "Goatee", "Moustache"])
if FEMALE: remove_parts(["Chin"])
if VARIANT.get("beard"):
    ellipsoid("Beard", (0, -0.040, 1.590), (0.066, 0.070, 0.052), "Stubble", ["Head"], seg=24, rings=14, keep=lambda c: c.z < 0.05 and c.y < 0.45)
    ellipsoid("BeardMoustache", (0, -0.098, 1.6265), (0.030, 0.010, 0.0065), "Stubble", ["Head"], seg=16, rings=8)
if DRESS:
    remove_parts(["LeftBackPocket", "RightBackPocket"])
    cut_below("LegSkin", lambda c: c.z < 0.31)
    cut_below("Torso", lambda c: c.z > 1.03)
    k = 0.90 if FEMALE else 1.0
    ROBE = [(1.16, .178 if FEMALE else .216, .138 if FEMALE else .150, .006), (1.06, .205 * k + .008, .152, .006), (0.95, .222 * k + .014, .164, .005), (0.80, .232 * k + .012, .172, .004),
            (0.62, .240 * k + .012, .180, .006), (0.45, .248 * k + .012, .188, .010), (0.30, .256 * k + .012, .196, .014), (0.17, .264 * k + .012, .204, .016), (0.145, .262 * k + .012, .202, .016)]
    def robe_allow(b, p):
        if b in ("Spine", "Hips"): return p.z > 0.80
        if b.endswith("UpLeg"): return p.z < 1.0
        return p.z < 0.60
    loft("Robe", [((0, r[3], r[0]), r[1], r[2]) for r in ROBE], ["Hoodie"] * 7 + ["Rib"], ["Spine", "Hips", "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg"],
         ref_up=(0, 1, 0), segs=32, cap0=False, cap1=False, power=4.5, allow=robe_allow)
    if DRESS == "djellaba":     # braided trim down the front
        for i in range(9):
            z0 = 1.45 - i * .062
            box(f"Trim{i}", (0, torso_surface_y(0, z0, -1) - .003 if z0 > 1.15 else -.150, z0), (.016, .008, .060), "Drawstring", TORSO_BONES, bevel=.003, allow=torso_allow, power=5.0)
def face_rim(name, c0, sc, ax, az, cz, mat, zmin=-9):
    """Rolled edge along an elliptic face opening on an ellipsoid (hides the cut)."""
    pts = []
    for i in range(41):
        a = math.radians(-90 + i * 9); x, z = ax * math.cos(a), cz + az * math.sin(a)
        if z < zmin: continue
        y = -math.sqrt(max(0.02, 1 - x * x - z * z)); pts.append(((x * sc[0], c0[1] + y * sc[1], c0[2] + z * sc[2]), .0085, .0085))
    loft(name, pts, [mat] * (len(pts) - 1), ["Head"], ref_up=(0, 1, 0.01), segs=8, subdiv=0)
if VARIANT.get("scarf"):        # hijab: hood around the face + drape over neck and shoulders
    remove_parts(HAIR_PARTS + ["Ear", "EarInner"])
    def face_open(c): return not (c.y < -0.28 and (c.x / .74) ** 2 + ((c.z + .10) / .78) ** 2 < 1.0)
    ellipsoid("ScarfHead", (0, 0.010, 1.672), (0.100, 0.117, 0.133), "HairFade", ["Head"], seg=64, rings=44, keep=face_open)
    face_rim("ScarfRim", (0, 0.010, 1.672), (0.100, 0.117, 0.133), .74, .78, -.10, "HairFade")
    loft("ScarfNeck", [((0, 0.000, 1.612), .082, .088), ((0, 0.002, 1.565), .080, .084), ((0, 0.004, 1.520), .098, .094), ((0, 0.004, 1.475), .140, .118), ((0, 0.002, 1.425), .170, .140), ((0, 0.000, 1.385), .168, .143)],
         ["HairFade"] * 5, ["Head", "Neck", "Chest", "LeftShoulder", "RightShoulder"], ref_up=(0, 1, 0), segs=28, cap0=False, cap1=False, power=4.0)
if VARIANT.get("long_hair"):
    remove_parts(["HairFade", "Curls", "Ear", "EarInner"])
    def hair_open(c): return not (c.y < -0.10 and (c.x / .80) ** 2 + ((c.z + .16) / .74) ** 2 < 1.0) and c.z > -.86
    ellipsoid("LongHairTop", (0, 0.012, 1.676), (0.097, 0.114, 0.130), "Hair", ["Head"], seg=64, rings=44, keep=hair_open)
    face_rim("HairRim", (0, 0.012, 1.676), (0.097, 0.114, 0.130), .80, .74, -.16, "Hair", -.70)
    loft("LongHairBack", [((0, 0.050, 1.690), .090, .064), ((0, 0.062, 1.600), .094, .052), ((0, 0.082, 1.510), .098, .040), ((0, 0.098, 1.430), .092, .030), ((0, 0.102, 1.350), .062, .018)],
         ["Hair"] * 4, ["Head", "Neck", "Chest"], ref_up=(0, 1, 0), segs=20, power=4.0)
if VARIANT.get("cap"):          # knitted taqiyah
    remove_parts(["Curls"])
    loft("Taqiyah", [((0, 0.010, 1.722), .0955, .112), ((0, 0.010, 1.765), .094, .110), ((0, 0.010, 1.797), .084, .098), ((0, 0.010, 1.812), .050, .060)],
         ["TShirt"] * 3, ["Head"], ref_up=(0, 1, 0), segs=28, cap0=False)

# ------------------------------------------------------------------ join + armature
bpy.ops.object.select_all(action="DESELECT")
for p in parts: p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
body = bpy.context.active_object
if VARIANT.get("decimate", 1.0) < 1.0:
    _dec = body.modifiers.new("dec", "DECIMATE"); _dec.ratio = VARIANT["decimate"]
    bpy.ops.object.modifier_apply(modifier=_dec.name)
body.name = "Protagonist_Body"
# drop unused material slots
used = {p.material_index for p in body.data.polygons}
body.parent = rig
mod = body.modifiers.new("Armature", "ARMATURE"); mod.object = rig

# ------------------------------------------------------------------ animation helpers
REST = {b.name: b.matrix_local.to_quaternion() for b in arm_data.bones}
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
def q(axis, deg): return Quaternion(axis, math.radians(deg))

def set_rot(bone, world_q):
    r = REST[bone]; pb = rig.pose.bones[bone]
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = r.inverted() @ world_q @ r

def arms(lower, swing_l, swing_r, elbow_l, elbow_r, twist=0.0):
    set_rot("LeftArm", q(X, swing_l) @ q(Y, lower) @ q(X, -twist))
    set_rot("RightArm", q(X, swing_r) @ q(Y, -lower) @ q(X, -twist))
    set_rot("LeftForeArm", q(Z, -elbow_l))
    set_rot("RightForeArm", q(Z, elbow_r))

def legs(thigh_l, knee_l, foot_l, thigh_r, knee_r, foot_r, toe_l=0.0, toe_r=0.0):
    set_rot("LeftUpLeg", q(X, thigh_l)); set_rot("LeftLeg", q(X, knee_l)); set_rot("LeftFoot", q(X, foot_l)); set_rot("LeftToeBase", q(X, toe_l))
    set_rot("RightUpLeg", q(X, thigh_r)); set_rot("RightLeg", q(X, knee_r)); set_rot("RightFoot", q(X, foot_r)); set_rot("RightToeBase", q(X, toe_r))

def hands(curl_l, curl_r, thumb_l=None, thumb_r=None):
    """curl: (proximal, middle, distal) degrees; positive = toward the palm."""
    for side, s, curl, th in (("Left", 1, curl_l, thumb_l), ("Right", -1, curl_r, thumb_r)):
        for k, fname in enumerate(FINGERS):
            spread = (k - 1.5) * 2.5   # pinky curls a bit more
            for i in range(3):
                set_rot(f"{side}Hand{fname}{i + 1}", q(Y, s * (curl[i] + (spread if i == 0 else 0))))
        th = th if th is not None else (8 + curl[0] * 0.4, 10 + curl[1] * 0.5, 8 + curl[2] * 0.5)
        td = V((THUMB_DIR.x * s, THUMB_DIR.y, THUMB_DIR.z))
        axis = td.cross(V((0, 0, -1))).normalized()
        for i in range(3):
            set_rot(f"{side}HandThumb{i + 1}", Quaternion(axis, math.radians(th[i])))

def reset():
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)

def key_all(frame):
    for pb in rig.pose.bones: pb.keyframe_insert("rotation_quaternion", frame=frame)
    rig.pose.bones["Hips"].keyframe_insert("location", frame=frame)

def make_action(name, frames, pose_fn):
    rig.animation_data_create()
    act = bpy.data.actions.new(name); act.use_fake_user = True
    rig.animation_data.action = act
    for f in range(frames + 1):
        reset(); pose_fn(2 * math.pi * f / frames, f); key_all(f)
    act.frame_range = (0, frames)
    return act

RELAXED = (18, 24, 14)
FIST = (75, 90, 60)

def idle(p, f):
    arms(83 + 1.0 * math.sin(p), 3, 3, 14, 14, twist=8)
    set_rot("Chest", q(X, 1.2 * math.sin(p)))
    set_rot("Head", q(Z, 4 * math.sin(p * 0.5 + 0.3)) @ q(X, -1.0))
    set_rot("Spine", q(Y, 1.0 * math.sin(p)))
    legs(-2, 3, 0, 2, 2, 0)
    hands(RELAXED, RELAXED, (22, 25, 15), (22, 25, 15))
    rig.pose.bones["Hips"].location = (0, -0.004 * (1 - math.cos(p)), 0)

def walk(p, f):
    s = math.sin(p)
    tl, tr = -26 * s, 26 * s
    kl = 4 + 45 * max(0.0, math.cos(p + 0.45)) ** 1.3
    kr = 4 + 45 * max(0.0, -math.cos(p + 0.45)) ** 1.3
    # heel strike (toes up) when the leg is forward, toe push when behind
    fl = -0.35 * (tl + kl) + 6 - 10 * max(0, s) + 8 * max(0, -s)
    fr = -0.35 * (tr + kr) + 6 - 10 * max(0, -s) + 8 * max(0, s)
    legs(tl, kl, fl, tr, kr, fr, toe_l=-12 * max(0, -s), toe_r=-12 * max(0, s))
    arms(81, 22 * s, -22 * s, 14 + 12 * max(0, -s), 14 + 12 * max(0, s), twist=8)
    set_rot("Hips", q(Z, 6 * s))
    set_rot("Spine", q(Z, -4 * s) @ q(X, 3))
    set_rot("Chest", q(Z, -4 * s))
    set_rot("Head", q(Z, 2 * s))
    hands(RELAXED, RELAXED)
    rig.pose.bones["Hips"].location = (0, -0.03 * s * s + 0.01, 0)

def run(p, f):
    s = math.sin(p)
    tl, tr = -44 * s, 44 * s
    kl = 14 + 92 * max(0.0, math.cos(p + 0.8)) ** 1.1
    kr = 14 + 92 * max(0.0, -math.cos(p + 0.8)) ** 1.1
    legs(tl, kl, -0.3 * (tl + kl) + 10, tr, kr, -0.3 * (tr + kr) + 10, toe_l=-15 * max(0, -s), toe_r=-15 * max(0, s))
    arms(70, 40 * s, -40 * s, 88, 88, twist=12)
    set_rot("Hips", q(Z, 9 * s))
    set_rot("Spine", q(Z, -6 * s) @ q(X, 10))
    set_rot("Chest", q(Z, -6 * s) @ q(X, 4))
    set_rot("Head", q(X, -10))
    hands(FIST, FIST, (35, 45, 30), (35, 45, 30))
    rig.pose.bones["Hips"].location = (0, 0.035 * abs(math.cos(p)) - 0.045, 0)

def jump(p, f):
    legs(-40, 70, -10, -10, 45, -8)
    arms(35, -25, -15, 45, 35)
    set_rot("Spine", q(X, 6))
    hands((35, 40, 25), (35, 40, 25))
    rig.pose.bones["Hips"].location = (0, -0.02, 0)

def fall(p, f):
    legs(-20 + 4 * math.sin(p), 35, 15, -5 - 4 * math.sin(p), 25, 15)
    arms(20 + 5 * math.sin(p), -10, -10, 25, 25)
    set_rot("Spine", q(X, -4))
    hands((10, 12, 8), (10, 12, 8))

actions = [make_action("Idle", 60, idle), make_action("Walk", 32, walk), make_action("Run", 20, run),
           make_action("Jump", 10, jump), make_action("Fall", 30, fall)]
rig.animation_data.action = actions[0]
scene.frame_start, scene.frame_end = 0, 60

# ------------------------------------------------------------------ previews (workbench)
def look(cam, loc, target):
    cam.location = loc
    cam.rotation_euler = (V(target) - V(loc)).to_track_quat("-Z", "Y").to_euler()

def preview(prefix):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 900, 900
    scene.world = bpy.data.worlds.new("w"); scene.world.color = (0.55, 0.6, 0.65)
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("PreviewCam", cd)
    scene.collection.objects.link(cam); scene.camera = cam
    shots = [  # action, frame, ortho?, scale/lens, loc (or bone name), target (or camera offset), tag
        ("Idle", 0, True, 2.0, (0, -4, 0.92), (0, 0, 0.92), "front"),
        ("Idle", 0, True, 2.0, (4, 0, 0.92), (0, 0, 0.92), "side"),
        ("Idle", 0, True, 2.0, (0, 4, 0.92), (0, 0, 0.92), "back"),
        ("Idle", 0, False, 85, (0.30, -0.70, 1.67), (0, -0.01, 1.68), "face"),
        ("Idle", 0, False, 70, "LeftFoot", (0.45, -0.55, 0.12), "shoes"),
        ("Walk", 8, True, 2.0, (4, 0, 0.92), (0, 0, 0.92), "walk_side"),
        ("Run", 5, True, 2.0, (4, 0, 0.92), (0, 0, 0.92), "run_side"),
    ]
    for act, frame, ortho, val, loc, tgt, tag in shots:
        rig.animation_data.action = bpy.data.actions[act]
        scene.frame_set(frame)
        if isinstance(loc, str):  # orbit a posed bone: loc = bone name, tgt = camera offset
            bone_pos = rig.matrix_world @ rig.pose.bones[loc].tail; tgt_off = V(tgt)
            loc, tgt = tuple(bone_pos + tgt_off), tuple(bone_pos)
        cd.type = "ORTHO" if ortho else "PERSP"
        if ortho: cd.ortho_scale = val
        else: cd.lens = val
        look(cam, loc, tgt)
        scene.render.filepath = f"{prefix}_{tag}.png"
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    rig.animation_data.action = bpy.data.actions["Idle"]

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    preview(os.path.join(PREVIEW, "protagonist_v3"))

# ------------------------------------------------------------------ export
os.makedirs(os.path.dirname(os.path.abspath(OUT_BLEND)), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(OUT_BLEND))
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
bpy.ops.object.select_all(action="DESELECT")
bpy.ops.export_scene.fbx(
    filepath=os.path.abspath(OUT_FBX), use_selection=False, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type="FACE", use_armature_deform_only=True)
tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
maxinf = max(len([g for g in v.groups if g.weight > 0]) for v in body.data.vertices)
print(f"PROTAGONIST_DONE tris={tris} verts={len(body.data.vertices)} bones={len(arm_data.bones)} max_influences={maxinf} materials={len(used)} actions={[a.name for a in actions]}")
