"""
GTA CASABLANCA - protagonist builder v2 (Blender 5.x, run headless):
  blender --background --factory-startup --python build_protagonist.py -- <out_fbx> <out_blend> [preview_dir]

Builds an ORIGINAL stylised character from scratch (no external assets):
  - continuous lofted body (torso, arms, legs are single surfaces; no rigid pieces)
  - smooth skinning: weights from distance to bone segments (blends naturally at elbows/knees/hips)
  - articulated hands: palm + 5 fingers x 3 phalanges (Unity Humanoid finger bones)
  - sculpted head (procedural deformation), eyelids, lips, nose, ears, beard, hairline
  - clothing details: open jacket with zip/pockets/collar, t-shirt, belt + buckle, jeans pockets, sneakers with laces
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
    "Skin":     material("PRO_Skin",     (0.50, 0.32, 0.22), 0.5),
    "Lips":     material("PRO_Lips",     (0.38, 0.20, 0.16), 0.45),
    "Hair":     material("PRO_Hair",     (0.030, 0.024, 0.020), 0.75),
    "Beard":    material("PRO_Beard",    (0.060, 0.045, 0.036), 0.85),
    "Jacket":   material("PRO_Jacket",   (0.16, 0.20, 0.12), 0.8),
    "JacketDk": material("PRO_JacketDark",(0.10, 0.13, 0.08), 0.85),
    "TShirt":   material("PRO_TShirt",   (0.86, 0.86, 0.83), 0.9),
    "Jeans":    material("PRO_Jeans",    (0.10, 0.14, 0.24), 0.85),
    "JeansDk":  material("PRO_JeansSeam",(0.07, 0.10, 0.18), 0.9),
    "Belt":     material("PRO_Belt",     (0.10, 0.06, 0.04), 0.5),
    "Metal":    material("PRO_Metal",    (0.70, 0.68, 0.62), 0.3, 1.0),
    "Shoe":     material("PRO_Shoe",     (0.88, 0.88, 0.86), 0.6),
    "ShoeAcc":  material("PRO_ShoeAccent",(0.62, 0.14, 0.10), 0.6),
    "Sole":     material("PRO_Sole",     (0.18, 0.18, 0.19), 0.8),
    "EyeWhite": material("PRO_EyeWhite", (0.85, 0.83, 0.80), 0.25),
    "Iris":     material("PRO_Iris",     (0.10, 0.055, 0.025), 0.2),
    "Pupil":    material("PRO_Pupil",    (0.01, 0.01, 0.01), 0.1),
}
MAT_ORDER = list(MATS.keys())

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
    for v in bm.verts:
        co = V((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
        if deform: co = deform(co, v.co.copy())
        v.co = co
    if keep:
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep(v.co)], context="VERTS")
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

# ------------------------------------------------------------------ torso (one continuous surface)
TORSO = [  # z, half width, half depth, y offset, material of segment above
    (0.855, 0.085, 0.07, 0.00, "Jeans"),
    (0.88, 0.150, 0.105, 0.00, "Jeans"),
    (0.94, 0.172, 0.115, 0.004, "Jeans"),
    (1.00, 0.170, 0.112, 0.004, "Jeans"),
    (1.055, 0.160, 0.106, 0.004, "Belt"),
    (1.085, 0.158, 0.105, 0.004, "TShirt"),
    (1.095, 0.176, 0.122, 0.006, "Jacket"),
    (1.16, 0.170, 0.118, 0.006, "Jacket"),
    (1.24, 0.172, 0.118, 0.008, "Jacket"),
    (1.32, 0.186, 0.124, 0.010, "Jacket"),
    (1.39, 0.192, 0.120, 0.010, "Jacket"),
    (1.44, 0.180, 0.105, 0.012, "Jacket"),
    (1.475, 0.120, 0.085, 0.012, "Jacket"),
    (1.495, 0.070, 0.066, 0.006, "Skin"),
    (1.52, 0.054, 0.054, 0.000, "Skin"),
    (1.60, 0.050, 0.052, 0.004, "Skin"),
]
TORSO_BONES = ["Hips", "Spine", "Chest", "Neck", "Head", "LeftShoulder", "RightShoulder", "LeftUpLeg", "RightUpLeg"]
def torso_allow(b, p):
    if b.endswith("UpLeg"): return p.z < 0.975           # only the crotch/hip area follows the thighs
    if b.endswith("Shoulder"): return p.z > 1.30          # upper chest follows the clavicles
    if b in ("Neck", "Head"): return p.z > 1.43
    if b == "Hips": return p.z < 1.14
    return True
loft("Torso", [((0, t[3], t[0]), t[1], t[2]) for t in TORSO], [t[4] for t in TORSO[1:]],
     TORSO_BONES, ref_up=(0, 1, 0), segs=28, power=5.0, allow=torso_allow,
     face_mat=lambda c, m: "TShirt" if (m == "Jacket" and c.y < 0 and abs(c.x) < 0.038 and 1.10 < c.z < 1.46) else None)

# jacket details (open front shows the t-shirt; zip edges, pockets, collar)
for s in (1, -1):
    box(f"ZipEdge{s}", (0.041 * s, -0.1095, 1.27), (0.008, 0.008, 0.35), "JacketDk", TORSO_BONES, bevel=0.002, allow=torso_allow, power=5.0)
    box(f"Pocket{s}", (0.11 * s, -0.103, 1.15), (0.07, 0.008, 0.075), "JacketDk", TORSO_BONES, rot=(0, 0, 0.12 * s), bevel=0.004, allow=torso_allow, power=5.0)
    box(f"Collar{s}", (0.07 * s, -0.045, 1.495), (0.05, 0.13, 0.05), "Jacket", TORSO_BONES, rot=(0.5, 0, -0.5 * s), bevel=0.012, subdiv=1, allow=torso_allow, power=5.0)
    box(f"BackPocket{s}", (0.08 * s, 0.108, 0.97), (0.075, 0.008, 0.08), "JeansDk", TORSO_BONES, bevel=0.004, allow=torso_allow, power=5.0)
box("Buckle", (0, -0.104, 1.028), (0.045, 0.012, 0.032), "Metal", TORSO_BONES, bevel=0.004, allow=torso_allow, power=5.0)
box("BackSeam", (0, 0.112, 1.28), (0.006, 0.005, 0.3), "JacketDk", TORSO_BONES, allow=torso_allow, power=5.0)

# ------------------------------------------------------------------ head (sculpted ellipsoid)
def head_shape(co, unit):
    x, y, z = co
    if unit.z < 0:   # jaw narrows, chin comes forward
        k = -unit.z
        x *= 1 - 0.30 * k ** 1.5
        if unit.y < 0: y *= 1 - 0.08 * k
    if unit.y < -0.6:  # flatter face plane
        y = -0.6 * 0.105 + (y + 0.6 * 0.105) * 0.55
    if unit.y > 0: y *= 1.06   # fuller occiput
    if abs(unit.x) > 0.7 and unit.z > -0.2 and unit.z < 0.4: x *= 0.97  # temples
    return V((x, y, z))

HEAD_C = V((0, 0.006, 1.675))
ellipsoid("Head", HEAD_C, (0.090, 0.105, 0.118), "Skin", ["Head"], seg=36, rings=22, deform=head_shape, subdiv=1)
ellipsoid("Jaw", (0, -0.035, 1.603), (0.066, 0.066, 0.045), "Skin", ["Head"], seg=24, rings=12)
ellipsoid("Chin", (0, -0.075, 1.583), (0.030, 0.022, 0.022), "Skin", ["Head"], seg=16, rings=10)
# beard shell: lower face only
ellipsoid("Beard", (0, -0.035, 1.601), (0.0700, 0.0712, 0.0488), "Beard", ["Head"], seg=28, rings=14,
          keep=lambda c: c.z < 0.35 and c.y < 0.55)
ellipsoid("ChinBeard", (0, -0.0775, 1.581), (0.0330, 0.0240, 0.0240), "Beard", ["Head"], seg=16, rings=10,
          keep=lambda c: c.z < 0.5)
ellipsoid("Moustache", (0, -0.098, 1.626), (0.028, 0.010, 0.007), "Beard", ["Head"], seg=16, rings=8)
ellipsoid("UpperLip", (0, -0.101, 1.616), (0.020, 0.008, 0.0055), "Lips", ["Head"], seg=16, rings=8)
ellipsoid("LowerLip", (0, -0.099, 1.606), (0.018, 0.009, 0.0065), "Lips", ["Head"], seg=16, rings=8)
# nose: bridge + tip + wings
loft("NoseBridge", [((0, -0.098, 1.690), 0.007, 0.006), ((0, -0.108, 1.665), 0.010, 0.009), ((0, -0.114, 1.648), 0.0095, 0.0090)],
     ["Skin", "Skin"], ["Head"], ref_up=(0, 1, 0), segs=12, subdiv=1)
ellipsoid("NoseTip", (0, -0.1165, 1.644), (0.0105, 0.0095, 0.0095), "Skin", ["Head"], seg=16, rings=10)
for s in (1, -1):
    ellipsoid(f"NoseWing{s}", (0.0095 * s, -0.1075, 1.642), (0.0068, 0.0072, 0.0060), "Skin", ["Head"], seg=12, rings=8)
    # eyes: ball, iris, pupil, upper lid, brow
    ex = 0.035 * s
    ellipsoid(f"EyeBall{s}", (ex, -0.0755, 1.686), (0.0150, 0.0110, 0.0110), "EyeWhite", ["Head"], seg=16, rings=10)
    ellipsoid(f"Iris{s}", (ex, -0.0855, 1.686), (0.0068, 0.0025, 0.0068), "Iris", ["Head"], seg=16, rings=8)
    ellipsoid(f"Pupil{s}", (ex, -0.0876, 1.686), (0.0030, 0.0010, 0.0030), "Pupil", ["Head"], seg=12, rings=6)
    ellipsoid(f"UpperLid{s}", (ex, -0.0760, 1.688), (0.0162, 0.0122, 0.0115), "Skin", ["Head"], seg=16, rings=10,
              keep=lambda c: c.z > 0.02)
    ellipsoid(f"LowerLid{s}", (ex, -0.0762, 1.6845), (0.0160, 0.0119, 0.0105), "Skin", ["Head"], seg=16, rings=10,
              keep=lambda c: c.z < -0.40)
    ellipsoid(f"Brow{s}", (0.036 * s, -0.0905, 1.707), (0.019, 0.005, 0.0042), "Hair", ["Head"], seg=16, rings=8, rot=(0, 0.13 * s, 0))
    ellipsoid(f"Ear{s}", (0.089 * s, 0.012, 1.668), (0.013, 0.024, 0.033), "Skin", ["Head"], seg=16, rings=10)
    ellipsoid(f"EarInner{s}", (0.096 * s, 0.010, 1.668), (0.006, 0.014, 0.022), "Lips", ["Head"], seg=12, rings=8)

def hair_shape(co, unit):
    # pull the shell inside the skull below a hairline (forehead + sideburns), short fade on the sides
    if unit.y < -0.25 and unit.z < 0.42:
        return co * 0.80
    if abs(unit.x) > 0.75 and unit.z < -0.15 and unit.y < 0.3:
        return co * 0.85
    return co
ellipsoid("Hair", (0, 0.012, 1.698), (0.097, 0.112, 0.103), "Hair", ["Head"], seg=36, rings=22, deform=hair_shape, subdiv=1)

# ------------------------------------------------------------------ limbs and hands
for side, s in (("Left", 1), ("Right", -1)):
    ARM = [  # x, radius depth(y), radius height(z), material of next segment
        (0.11, 0.070, 0.074, "Jacket"), (0.18, 0.068, 0.072, "Jacket"), (0.25, 0.060, 0.062, "Jacket"),
        (0.34, 0.054, 0.056, "Jacket"), (0.42, 0.050, 0.050, "Jacket"), (0.47, 0.048, 0.047, "Jacket"),
        (0.53, 0.048, 0.046, "Jacket"), (0.62, 0.044, 0.042, "Jacket"), (0.688, 0.042, 0.041, "JacketDk"),
        (0.705, 0.043, 0.042, "Skin"), (0.707, 0.032, 0.026, "Skin"), (0.730, 0.031, 0.023, "Skin"),
    ]
    loft(f"{side}ArmSkin", [((a[0] * s, 0.0, 1.45 - 0.003 * (a[0] > 0.6)), a[1], a[2]) for a in ARM], [a[3] for a in ARM[1:]],
         [f"{side}Shoulder", f"{side}Arm", f"{side}ForeArm", f"{side}Hand", "Chest"], ref_up=(0, 0, 1), segs=20)
    LEG = [  # z, radius x, radius y, y offset, material
        (0.985, 0.092, 0.098, 0.004, "Jeans"), (0.92, 0.094, 0.100, 0.004, "Jeans"), (0.82, 0.083, 0.088, 0.0, "Jeans"),
        (0.70, 0.073, 0.077, 0.0, "Jeans"), (0.60, 0.066, 0.068, 0.0, "Jeans"), (0.51, 0.060, 0.062, 0.0, "Jeans"),
        (0.44, 0.058, 0.062, 0.005, "Jeans"), (0.34, 0.057, 0.062, 0.010, "Jeans"), (0.22, 0.052, 0.054, 0.014, "Jeans"),
        (0.135, 0.054, 0.056, 0.018, "JeansDk"), (0.115, 0.056, 0.058, 0.018, "JeansDk"),
    ]
    loft(f"{side}LegSkin", [((0.095 * s, l[3], l[0]), l[1], l[2]) for l in LEG], [l[4] for l in LEG[1:]],
         ["Hips", f"{side}UpLeg", f"{side}Leg", f"{side}Foot"], ref_up=(0, 1, 0), segs=20, power=6.0)
    # sneakers
    fx = 0.095 * s
    box(f"{side}Shoe", (fx, -0.040, 0.062), (0.105, 0.245, 0.080), "Shoe", [f"{side}Foot", f"{side}ToeBase"], bevel=0.032, subdiv=1)
    box(f"{side}ShoeCollar", (fx, 0.035, 0.108), (0.092, 0.09, 0.03), "Shoe", [f"{side}Foot"], bevel=0.012, subdiv=1)
    box(f"{side}Sole", (fx, -0.040, 0.014), (0.112, 0.258, 0.028), "Sole", [f"{side}Foot", f"{side}ToeBase"], bevel=0.012, subdiv=1)
    box(f"{side}Stripe", (fx + 0.052 * s, -0.03, 0.06), (0.006, 0.12, 0.035), "ShoeAcc", [f"{side}Foot"], rot=(0.25, 0, 0), bevel=0.002)
    box(f"{side}Stripe2", (fx - 0.052 * s, -0.03, 0.06), (0.006, 0.12, 0.035), "ShoeAcc", [f"{side}Foot"], rot=(0.25, 0, 0), bevel=0.002)
    box(f"{side}Laces", (fx, -0.055, 0.100), (0.042, 0.085, 0.008), "TShirt", [f"{side}Foot", f"{side}ToeBase"], rot=(-0.12, 0, 0), bevel=0.003)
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

# ------------------------------------------------------------------ join + armature
bpy.ops.object.select_all(action="DESELECT")
for p in parts: p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
body = bpy.context.active_object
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
    shots = [  # action, frame, ortho?, scale/lens, loc, target, tag
        ("Idle", 0, True, 2.0, (0, -4, 0.92), (0, 0, 0.92), "front"),
        ("Idle", 0, False, 50, (2.6, -3.2, 1.35), (0, 0, 0.9), "threequarter"),
        ("Idle", 0, False, 85, (0.25, -0.75, 1.68), (0, -0.02, 1.665), "face"),
        ("Run", 5, False, 70, "LeftHand", (0.35, -0.30, 0.10), "fist"),
        ("Idle", 0, False, 70, "LeftHand", (0.30, -0.35, 0.05), "hand_idle"),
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
    preview(os.path.join(PREVIEW, "protagonist_v2"))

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
