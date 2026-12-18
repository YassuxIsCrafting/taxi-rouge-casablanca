"""
GTA CASABLANCA - rig the Meshy-generated protagonist (Blender 5.x, headless):
  blender --background --factory-startup --python rig_meshy_protagonist.py -- <in_glb> <out_fbx> <out_blend> [preview_dir]

The mesh comes from Meshy (Tools/Meshy/protagonist.glb, CC BY 4.0, see ASSET_SOURCES.md): arms hanging, no skeleton.
This script reuses the skeleton and the animations of build_protagonist.py, so the game keeps the same 51-bone
humanoid rig and the same Idle / Walk / Run / Jump / Fall clips:
  1. normalise the mesh: 1.78 m tall, feet on z = 0, facing -Y (the mesh itself is never deformed);
  2. build the skeleton of the generator (T-pose), legs fitted to the mesh, then rotate each arm chain
     (arm, forearm, hand, fingers) about the shoulder onto the mesh's hanging arm: that is the rest pose;
  3. skin: weights from the distance to each bone's capsule (top 3 influences, region filters); the finger bones
     stay in the rig (Unity Humanoid) but get no weights, because Meshy's fingers are fused into one mitten;
  4. run the animation section of the generator with set_rot conjugated for the arm chains, so every clip
     authored for a T-pose rest gives exactly the same poses on this arms-down rest;
  5. export the FBX and the textures (Textures/ next to it) in URP Lit layout.
"""
import bpy, math, os, sys
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
IN_GLB, OUT_FBX, OUT_BLEND = argv[0], argv[1], argv[2]
PREVIEW = argv[3] if len(argv) > 3 else ""
HERE = os.path.dirname(os.path.abspath(__file__))
GEN = open(os.path.join(HERE, "build_protagonist.py"), encoding="utf-8").read()

def section(start, end):
    a = GEN.index("# ------------------------------------------------------------------ " + start)
    b = GEN.index("# ------------------------------------------------------------------ " + end)
    return GEN[a:b]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
V = Vector

# ------------------------------------------------------------------ 1. import + normalise
bpy.ops.import_scene.gltf(filepath=IN_GLB)
body = [o for o in bpy.data.objects if o.type == "MESH"][0]
for o in list(bpy.data.objects):
    if o is not body: bpy.data.objects.remove(o)
body.parent = None
bpy.context.view_layer.objects.active = body; body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = body.data
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
k = 1.78 / (max(zs) - min(zs))
cx, cy, z0 = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, min(zs)
for v in me.vertices:
    v.co = V(((v.co.x - cx) * k, (v.co.y - cy) * k, (v.co.z - z0) * k))
me.update()
body.name = "Protagonist_Body"; me.name = "Protagonist_Body"
P = [v.co.copy() for v in me.vertices]

def measure_side(s):
    """Hand centre: vertices outside the hips at hand height. Leg: centre of one leg's vertices at knee height."""
    hand = [p for p in P if p.x * s > 0.215 and 0.78 < p.z < 0.95]
    hc = V((sum(p.x for p in hand) / len(hand), sum(p.y for p in hand) / len(hand), sum(p.z for p in hand) / len(hand)))
    leg = [p for p in P if p.x * s > 0.01 and abs(p.z - 0.50) < 0.03]
    return hc, sum(p.x for p in leg) / len(leg), len(hand)

# ------------------------------------------------------------------ 2. skeleton: generator's T-pose, then arms down
exec(section("skeleton (T-pose)", "mesh building"), globals())
HANDC, LEGX, AQ = {}, {}, {}
for side, s in (("Left", 1), ("Right", -1)):
    HANDC[side], LEGX[side], _n = measure_side(s)
ARM_CHAIN = {side: [n for n, *_ in BONES if n.startswith(side) and
                    (n.endswith("Arm") or "Hand" in n) and not n.endswith("Shoulder")] for side in ("Left", "Right")}
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones
for side, s in (("Left", 1), ("Right", -1)):
    for n in ("UpLeg", "Leg", "Foot", "ToeBase"):
        b = eb[f"{side}{n}"]; b.head.x = LEGX[side]; b.tail.x = LEGX[side]
    shoulder = eb[f"{side}Arm"].head.copy()
    hand_mid = (eb[f"{side}Hand"].head + eb[f"{side}Hand"].tail) / 2     # T-pose hand centre
    A = (hand_mid - shoulder).normalized().rotation_difference((HANDC[side] - shoulder).normalized())
    AQ[side] = A
    M = Matrix.Translation(shoulder) @ A.to_matrix().to_4x4() @ Matrix.Translation(-shoulder)
    for n in ARM_CHAIN[side]:
        eb[n].transform(M)
bpy.ops.object.mode_set(mode="OBJECT")

# ------------------------------------------------------------------ 3. skin (rest = the mesh as it is)
RADIUS = {"Hips": 0.14, "Spine": 0.15, "Chest": 0.16, "Neck": 0.055, "Head": 0.085, "Shoulder": 0.06, "Arm": 0.055,
          "ForeArm": 0.045, "Hand": 0.03, "UpLeg": 0.09, "Leg": 0.065, "Foot": 0.05, "ToeBase": 0.04}
def radius(n):
    if any(f in n for f in ("Thumb", "Index", "Middle", "Ring", "Pinky")): return 0.008
    for key, r in RADIUS.items():
        if n.endswith(key): return r
    return 0.05
SEGS = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm_data.bones}
def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (p - (a + ab * t)).length
def allow(n, p):
    if any(f in n for f in ("Thumb", "Index", "Middle", "Ring", "Pinky")): return False  # fused fingers: the hand bone carries them
    # hands hang against the thighs, so geometry cannot split them: the texture does (skin = hand, dark cloth = leg)
    if 0.60 < p.z < 1.00 and abs(p.x) > 0.15:
        in_arm = n.endswith(("Arm", "ForeArm", "Hand")) and not n.endswith("Shoulder")
        if SKIN[CUR[0]] and not in_arm: return False
        if not SKIN[CUR[0]] and abs(p.x) < 0.235 and in_arm and p.z < 0.93: return False
    if n.endswith("UpLeg"): return p.z < 0.98
    if n.endswith("Shoulder"): return p.z > 1.28
    if n in ("Neck", "Head"): return p.z > 1.43
    if n == "Hips": return p.z < 1.14
    return True
names = [b.name for b in arm_data.bones]
# per-vertex skin mask from the base colour texture (first UV loop of each vertex)
import numpy as np
img = next(i for i in bpy.data.images if i.size[0] > 0)
px = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
uvl = me.uv_layers.active.data
vuv = {}
for loop in me.loops:
    vuv.setdefault(loop.vertex_index, uvl[loop.index].uv)
SKIN = []
for i in range(len(me.vertices)):
    u, v = vuv.get(i, (0, 0))
    r, g, b_, _a = px[min(img.size[1] - 1, max(0, int(v * img.size[1]))), min(img.size[0] - 1, max(0, int(u * img.size[0])))]
    lum = 0.3 * r + 0.59 * g + 0.11 * b_
    SKIN.append(bool(lum > 0.10 and r > g > b_ and r - b_ > 0.06))
CUR = [0]
groups = {n: body.vertex_groups.new(name=n) for n in names}
for i, p in enumerate(P):
    CUR[0] = i
    cand = []
    for n in names:
        if allow(n, p):
            d = max(seg_dist(p, *SEGS[n]) - radius(n), 0.002)
            cand.append((1.0 / d ** 6, n))
    cand.sort(reverse=True); cand = cand[:3]
    tot = sum(w for w, _ in cand)
    ws = [(w / tot, n) for w, n in cand if w / tot > 0.01]
    t2 = sum(w for w, _ in ws)
    for w, n in ws: groups[n].add([i], w / t2, "REPLACE")
# Meshy welded the hands to the thighs with a few faces: they would stretch as soon as an arm moves. Cut them:
# in the hand zone, a face whose vertices belong partly to an arm chain and partly to the body is removed.
import bmesh
gname = {g.index: g.name for g in body.vertex_groups}
def is_arm(v):
    top = max(v.groups, key=lambda g: g.weight)
    n = gname[top.group]
    return n.endswith(("Arm", "ForeArm", "Hand")) and not n.endswith("Shoulder")
ARMV = [is_arm(v) for v in me.vertices]
bm = bmesh.new(); bm.from_mesh(me)
cut = [f for f in bm.faces if 0.55 < f.calc_center_median().z < 1.0 and abs(f.calc_center_median().x) > 0.15
       and len({ARMV[v.index] for v in f.verts}) == 2]
CUT_FACES = len(cut)
bmesh.ops.delete(bm, geom=cut, context="FACES_ONLY")
bm.to_mesh(me); bm.free(); me.update()
body.parent = rig
mod = body.modifiers.new("Armature", "ARMATURE"); mod.object = rig
used = {p.material_index for p in me.polygons}

# ------------------------------------------------------------------ 4. animations (generator's clips, conjugated arms)
def set_rot(bone, world_q):
    """Clips are authored as world rotations from a T-pose rest. The arm chains rest rotated by A about the shoulder,
    so the arm itself gets q A^-1 and every bone below it A q A^-1: the posed bones end exactly where the T-pose rig's would."""
    for side in ("Left", "Right"):
        if bone in ARM_CHAIN[side]:
            A = AQ[side]
            world_q = world_q @ A.inverted() if bone == f"{side}Arm" else A @ world_q @ A.inverted()
    _set_rot_T(bone, world_q)
anim = section("animation helpers", "previews (workbench)").replace("def set_rot(bone, world_q):", "def _set_rot_T(bone, world_q):")
exec(anim, globals())

def look(cam, loc, target):
    cam.location = loc
    cam.rotation_euler = (V(target) - V(loc)).to_track_quat("-Z", "Y").to_euler()

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = scene.render.resolution_y = 800
    scene.world = bpy.data.worlds.new("w"); scene.world.color = (0.55, 0.6, 0.65)
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cd); scene.collection.objects.link(cam); scene.camera = cam
    cd.type = "ORTHO"; cd.ortho_scale = 2.0
    for tag, act, frame, loc in (("rest", None, 0, (0, -4, 0.92)), ("idle", "Idle", 0, (0, -4, 0.92)),
                                 ("walk_side", "Walk", 8, (4, 0, 0.92)), ("run_side", "Run", 5, (4, 0, 0.92)),
                                 ("run_front", "Run", 5, (0, -4, 0.92)), ("jump_side", "Jump", 5, (4, 0, 0.92))):
        rig.animation_data.action = bpy.data.actions[act] if act else None
        for pb in rig.pose.bones:
            if not act: pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)
        scene.frame_set(frame)
        look(cam, loc, (0, 0, 0.92))
        scene.render.filepath = os.path.join(PREVIEW, f"meshy_{tag}.png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    rig.animation_data.action = bpy.data.actions["Idle"]

# ------------------------------------------------------------------ 5. export
# textures for Unity URP Lit: base colour, normal (OpenGL, as glTF), and metallic (R) + smoothness (A) from glTF's
# metallic (B) / roughness (G). Smoothness is scaled by 0.85: fabric and skin read better slightly matte.
import numpy as np
TEX_DIR = os.path.join(os.path.dirname(os.path.abspath(OUT_FBX)), "Textures")
os.makedirs(TEX_DIR, exist_ok=True)
mat = me.materials[0]
roles = {}
for node in mat.node_tree.nodes:
    if node.type != "TEX_IMAGE": continue
    for l in node.outputs["Color"].links:
        if l.to_socket.name == "Base Color": roles["BaseColor"] = node.image
        elif l.to_node.type == "NORMAL_MAP": roles["Normal"] = node.image
        elif l.to_node.type in ("SEPARATE_COLOR", "SEPRGB"): roles["MR"] = node.image
def save(img, name, pixels=None):
    w, h = img.size
    out = bpy.data.images.new(name, w, h, alpha=True)
    out.colorspace_settings.name = img.colorspace_settings.name
    out.pixels.foreach_set(pixels if pixels is not None else np.array(img.pixels[:], dtype=np.float32))
    out.filepath_raw = os.path.join(TEX_DIR, name + ".png"); out.file_format = "PNG"; out.save()
save(roles["BaseColor"], "Protagonist_BaseColor")
save(roles["Normal"], "Protagonist_Normal")
mr = np.array(roles["MR"].pixels[:], dtype=np.float32).reshape(-1, 4)
ms = np.zeros_like(mr); ms[:, 0] = mr[:, 2]; ms[:, 1] = mr[:, 2]; ms[:, 2] = mr[:, 2]; ms[:, 3] = (1.0 - mr[:, 1]) * 0.85
save(roles["MR"], "Protagonist_MetallicSmoothness", ms.ravel())
print(f"TEXTURES {sorted(roles)} -> {TEX_DIR}")
os.makedirs(os.path.dirname(os.path.abspath(OUT_BLEND)), exist_ok=True)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(OUT_BLEND))
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
bpy.ops.object.select_all(action="DESELECT")
bpy.ops.export_scene.fbx(
    filepath=os.path.abspath(OUT_FBX), use_selection=False, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type="FACE", use_armature_deform_only=True, path_mode="STRIP", embed_textures=False)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
maxinf = max(len([g for g in v.groups if g.weight > 0]) for v in me.vertices)
unweighted = sum(1 for v in me.vertices if not v.groups)
print(f"CUT_FACES {CUT_FACES}")
print(f"SKIN_VERTS {sum(SKIN)} image {img.name} {img.size[:]}")
print(f"MESHY_RIG_DONE tris={tris} verts={len(me.vertices)} bones={len(arm_data.bones)} max_influences={maxinf} "
      f"unweighted={unweighted} scale={k:.4f} hands={ {s: tuple(round(c, 3) for c in h) for s, h in HANDC.items()} } "
      f"arm_drop_deg={ {s: round(math.degrees(a.angle), 1) for s, a in AQ.items()} } legs={ {s: round(x, 3) for s, x in LEGX.items()} } "
      f"actions={[a.name for a in actions]}")
