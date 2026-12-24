"""
TAXI ROUGE : CASABLANCA - rig a Meshy-generated character standing in A-pose (Blender 5.x, headless):
  blender --background --factory-startup --python rig_meshy_character.py -- <in_glb> <out_fbx> <out_blend> key=value ...
    name=Ped_M1      object, rig and texture prefix
    tris=12000       triangle budget (collapse decimation, UVs kept)
    tex=1024         texture size
    hem=0            height (m) of the hem of a robe or long coat, 0 = trousers: the cloth follows both legs smoothly
    preview=<dir>    workbench renders of the rest pose and the clips

Same idea as rig_meshy_protagonist.py (arms hanging), for the meshes generated in A-pose (Tools/Meshy/, CC BY 4.0,
see ASSET_SOURCES.md): the skeleton and the Idle / Walk / Run / Jump / Fall clips of build_protagonist.py are reused.
  1. decimate, normalise: 1.78 m tall, feet on z = 0, facing -Y;
  2. generator skeleton, then arm and leg chains laid on the mesh's own limbs: that is the rest pose;
  3. skin: distance to each bone's capsule, region filters, then a light smoothing;
  4. the clips, conjugated for the chains whose rest differs from the generator's T-pose;
  5. FBX + textures (Textures/ next to it) in URP Lit layout.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
IN_GLB, OUT_FBX, OUT_BLEND = argv[:3]
OPT = dict(a.split("=", 1) for a in argv[3:])
NAME = OPT.get("name", "Character"); TRIS = int(OPT.get("tris", 12000)); TEX = int(OPT.get("tex", 1024))
HEM = float(OPT.get("hem", 0)); PREVIEW = OPT.get("preview", "")
HERE = os.path.dirname(os.path.abspath(__file__))
GEN = open(os.path.join(HERE, "build_protagonist.py"), encoding="utf-8").read()

def section(start, end):
    rule = "# ------------------------------------------------------------------ "
    return GEN[GEN.index(rule + start):GEN.index(rule + end)]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
V = Vector
SIDES = (("Left", 1), ("Right", -1))

# ------------------------------------------------------------------ 1. import, decimate, normalise
bpy.ops.import_scene.gltf(filepath=IN_GLB)
body = [o for o in bpy.data.objects if o.type == "MESH"][0]
for o in list(bpy.data.objects):
    if o is not body: bpy.data.objects.remove(o)
body.parent = None
bpy.context.view_layer.objects.active = body; body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = body.data
TRIS_IN = sum(len(p.vertices) - 2 for p in me.polygons)
# glTF splits vertices along UV seams: weld them, or decimation and skinning would open cracks
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.remove_doubles(threshold=1e-5)
bpy.ops.object.mode_set(mode="OBJECT")
if HEM > 0:
    # hidden cloth (lining, legs inside the robe) would poke through once the cloth bends: drop the faces that no ray
    # leaves towards a viewer standing around the character
    from mathutils.bvhtree import BVHTree
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); bvh = BVHTree.FromBMesh(bm)
    zs = [v.co.z for v in bm.verts]; z0, hh = min(zs), max(zs) - min(zs)
    dirs = [V((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
            for e in (math.radians(4), math.radians(30)) for a in np.linspace(0, 2 * math.pi, 16, endpoint=False)]
    hidden = []
    for fc in bm.faces:
        c = fc.calc_center_median(); hz = (c.z - z0) / hh * 1.78
        if not HEM - 0.02 < hz < 1.05: continue
        if not any(d_.dot(fc.normal) > 0.05 and bvh.ray_cast(c + d_ * 0.002 * hh, d_)[0] is None for d_ in dirs): hidden.append(fc)
    print("hidden faces removed:", len(hidden))
    bmesh.ops.delete(bm, geom=hidden, context="FACES"); bm.to_mesh(me); bm.free()
TRIS_NOW = sum(len(p.vertices) - 2 for p in me.polygons)
if TRIS_NOW > TRIS:
    d = body.modifiers.new("Decimate", "DECIMATE"); d.ratio = TRIS / TRIS_NOW
    bpy.ops.object.modifier_apply(modifier=d.name)
try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
except RuntimeError: pass
for p in me.polygons: p.use_smooth = True

co = np.empty(len(me.vertices) * 3, np.float64); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
k = 1.78 / (co[:, 2].max() - co[:, 2].min())
co[:, 2] -= co[:, 2].min(); co *= k
torso = (co[:, 2] > 0.95) & (co[:, 2] < 1.25)
span = co[torso]
co[:, 0] -= (span[:, 0].max() + span[:, 0].min()) / 2 if not HEM else np.median(span[:, 0])
feet_y = co[co[:, 2] < 0.12]
co[:, 1] -= (span[:, 1].max() + span[:, 1].min()) / 2
me.vertices.foreach_set("co", co.ravel()); me.update()
body.name = me.name = NAME + "_Body"

# ------------------------------------------------------------------ 2. skeleton laid on the mesh
def arm_line(s):
    """Centre line of an arm: slices along x between the armpit and the wrist. Returns shoulder joint and finger tip."""
    tip_x = (co[:, 0] * s).max()
    cs = []
    for x in np.linspace(0.36, tip_x - 0.06, 14):
        m = np.abs(co[:, 0] * s - x) < 0.015
        m &= co[:, 2] > 0.9
        if m.sum() >= 4:
            q_ = co[m]; cs.append([(q_[:, i].min() + q_[:, i].max()) / 2 for i in range(3)])
    cs = np.array(cs)
    hand = co[(co[:, 0] * s) > tip_x - 0.10]
    tip = hand.mean(axis=0); tip[0] = s * (tip_x - 0.01)
    # slope from the outer slices (sleeves are baggy near the body), passing through the hand
    a = np.polyfit(np.abs(cs[:, 0]), cs[:, 2], 1); b = np.polyfit(np.abs(cs[:, 0]), cs[:, 1], 1)
    sx = 0.165
    sh = V((s * sx, 0.5 * np.polyval(b, sx), min(1.47, max(1.36, np.polyval(a, sx)))))
    return sh, V(tip)

def ankle(s):
    f = co[(co[:, 2] > 0.02) & (co[:, 2] < 0.10) & (co[:, 0] * s > 0.0)]
    heel = f[f[:, 1] > np.percentile(f[:, 1], 70)]
    return V(((f[:, 0].min() + f[:, 0].max()) / 2, heel[:, 1].max() - 0.055, 0.09))

exec(section("skeleton (T-pose)", "mesh building"), globals())
arm_data.name = NAME + "_Rig"; rig.name = NAME
ARM_CHAIN = {sd: [n for n, *_ in BONES if n.startswith(sd) and (n.endswith("Arm") or "Hand" in n)] for sd, _ in SIDES}
AQ, LQ, INFO = {}, {}, {}
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm_data.edit_bones
for sd, s in SIDES:
    sh, tip = arm_line(s)
    old = eb[f"{sd}Arm"].head.copy()
    reach = (eb[f"{sd}HandMiddle3"].tail - old).length
    A = (eb[f"{sd}Hand"].tail - old).normalized().rotation_difference((tip - sh).normalized())
    f = (tip - sh).length / reach
    M = Matrix.Translation(sh) @ A.to_matrix().to_4x4() @ Matrix.Scale(f, 4) @ Matrix.Translation(-old)
    for n in ARM_CHAIN[sd]: eb[n].transform(M)
    eb[f"{sd}Shoulder"].tail = sh
    AQ[sd] = A
    an = ankle(s); hip = eb[f"{sd}UpLeg"].head.copy(); knee = hip.lerp(an, 0.5); knee.y -= 0.01
    eb[f"{sd}UpLeg"].tail = knee; eb[f"{sd}Leg"].head = knee; eb[f"{sd}Leg"].tail = an
    toe_y = co[(co[:, 2] < 0.08) & (co[:, 0] * s > 0)][:, 1].min()
    ball = V((an.x, toe_y + 0.08, 0.03))
    eb[f"{sd}Foot"].head = an; eb[f"{sd}Foot"].tail = ball
    eb[f"{sd}ToeBase"].head = ball; eb[f"{sd}ToeBase"].tail = V((an.x, toe_y, 0.03))
    LQ[sd] = V((0, 0.02, -0.84)).normalized().rotation_difference((an - hip).normalized())
    INFO[sd] = (tuple(round(c, 3) for c in sh), tuple(round(c, 3) for c in tip), tuple(round(c, 3) for c in an), round(f, 3))
bpy.ops.object.mode_set(mode="OBJECT")

# ------------------------------------------------------------------ 3. skin
RADIUS = {"Hips": 0.13, "Spine": 0.14, "Chest": 0.14, "Neck": 0.055, "Head": 0.085, "Shoulder": 0.05, "ForeArm": 0.045, "Arm": 0.055,
          "Hand": 0.035, "UpLeg": 0.085, "Leg": 0.06, "Foot": 0.045, "ToeBase": 0.04}
names = [b.name for b in arm_data.bones if not any(x in b.name for x in ("Thumb", "Index", "Middle", "Ring", "Pinky"))]
def radius(n): return next(r for key, r in RADIUS.items() if n.endswith(key))
x, y, z = co.T
W = np.zeros((len(co), len(names)))
for j, n in enumerate(names):
    b = arm_data.bones[n]; a_, t_ = np.array(b.head_local), np.array(b.tail_local)
    if n.endswith("Hand"): t_ = a_ + (t_ - a_) * 2.0          # the hand bone carries the fingers too
    ab = t_ - a_
    t = np.clip(((co - a_) @ ab) / (ab @ ab), 0, 1)
    d = np.maximum(np.linalg.norm(co - (a_ + t[:, None] * ab), axis=1) - radius(n), 0.004)
    w = d ** -4.0
    s = 1 if n.startswith("Left") else -1 if n.startswith("Right") else 0
    if s: w[x * s < -0.005] = 0                                 # nothing crosses the body's middle
    if n.endswith(("Arm", "Hand")):                            # arms: only beyond the armpit, above the hips
        w *= np.clip((x * s - 0.13) / 0.07, 0, 1) * (z > 0.80)
    if n.endswith("Shoulder"): w *= np.clip((z - 1.25) / 0.10, 0, 1)
    if n.endswith(("UpLeg", "Leg", "Foot", "ToeBase")): w *= np.clip((1.02 - z) / 0.14, 0, 1)
    if n.endswith(("Foot", "ToeBase")): w *= z < 0.16
    if n == "Head": w *= np.clip((z - 1.48) / 0.06, 0, 1) * (np.abs(x) < 0.17)
    if n == "Neck": w *= np.clip((z - 1.42) / 0.05, 0, 1) * (np.abs(x) < 0.17)
    if n == "Hips": w *= z < 1.16
    if n in ("Spine", "Chest"): w *= z > 0.98
    W[:, j] = w
W /= np.maximum(W.sum(1, keepdims=True), 1e-12)
if HEM > 0:
    # robe: below the waist the cloth hangs from the hips and follows both legs, blended across the middle so it
    # neither splits nor folds like trousers; the knee bends it by half
    ix = {n: names.index(n) for n in names}
    in_cloth = (z > HEM) & (z < 1.0) & (np.abs(x) < 0.42) & (W[:, [ix[f"{sd}{p}"] for sd, _ in SIDES for p in ("Arm", "ForeArm", "Hand")]].sum(1) < 0.3)
    left = np.clip(0.5 + x / 0.30, 0, 1); left = left * left * (3 - 2 * left)
    hips = np.clip((z - 0.45) / 0.50, 0, 1) ** 1.2
    shin = 0.45 * np.clip((0.56 - z) / 0.25, 0, 1)
    R = np.zeros_like(W)
    R[:, ix["Hips"]] = hips
    for sd, share in (("Left", left), ("Right", 1 - left)):
        R[:, ix[sd + "UpLeg"]] = (1 - hips) * share * (1 - shin); R[:, ix[sd + "Leg"]] = (1 - hips) * share * shin
    blend = (in_cloth * np.clip((1.0 - z) / 0.08, 0, 1))[:, None]
    W = W * (1 - blend) + R * blend
# Laplacian smoothing over the mesh edges: soft joints, no hard filter borders
ed = np.empty(len(me.edges) * 2, np.int64); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
deg = np.bincount(ed.ravel(), minlength=len(co)).astype(float); deg[deg == 0] = 1
for _ in range(4 if TRIS <= 20000 else 8):
    S = np.zeros_like(W); np.add.at(S, ed[:, 0], W[ed[:, 1]]); np.add.at(S, ed[:, 1], W[ed[:, 0]])
    W = 0.5 * W + 0.5 * S / deg[:, None]
top = np.argsort(-W, axis=1)[:, :4]
groups = [body.vertex_groups.new(name=n) for n in names]
for i in range(len(co)):
    ws = [(W[i, j], j) for j in top[i] if W[i, j] > 0.015] or [(1.0, top[i][0])]
    tot = sum(w for w, _ in ws)
    for w, j in ws: groups[j].add([i], float(w / tot), "REPLACE")
body.parent = rig
mod = body.modifiers.new("Armature", "ARMATURE"); mod.object = rig

# ------------------------------------------------------------------ 4. animations (generator's clips, conjugated limbs)
def set_rot(bone, world_q):
    """The clips are authored from a T-pose with vertical legs; a chain resting rotated by A gets q A^-1 at its root and
    A q A^-1 below, so posed bones end where the generator's would. Feet rest flat: they only undo the leg's A."""
    for sd, _ in SIDES:
        if bone in ARM_CHAIN[sd]:
            A = AQ[sd]; world_q = world_q @ A.inverted() if bone == f"{sd}Arm" else A @ world_q @ A.inverted()
        elif bone == f"{sd}UpLeg": world_q = world_q @ LQ[sd].inverted()
        elif bone == f"{sd}Leg": world_q = LQ[sd] @ world_q @ LQ[sd].inverted()
        elif bone == f"{sd}Foot": world_q = LQ[sd] @ world_q
    _set_rot_T(bone, world_q)
exec(section("animation helpers", "previews (workbench)").replace("def set_rot(bone, world_q):", "def _set_rot_T(bone, world_q):"), globals())

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x, scene.render.resolution_y = 520, 700
    scene.world = bpy.data.worlds.new("w"); scene.world.color = (0.55, 0.6, 0.65)
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cd); scene.collection.objects.link(cam); scene.camera = cam
    cd.type = "ORTHO"; cd.ortho_scale = 2.0
    for tag, act, frame, loc in (("0rest", None, 0, (0, -4, 0.9)), ("1idle", "Idle", 0, (0, -4, 0.9)), ("2idleback", "Idle", 0, (-2.5, 3.2, 0.9)),
                                 ("3walk", "Walk", 8, (4, 0, 0.9)), ("4walkfront", "Walk", 8, (1.6, -3.6, 0.9)), ("5run", "Run", 5, (4, 0, 0.9)),
                                 ("6runfront", "Run", 5, (0, -4, 0.9))):
        rig.animation_data.action = bpy.data.actions[act] if act else None
        if not act: reset()
        scene.frame_set(frame)
        cam.location = loc; cam.rotation_euler = (V((0, 0, 0.9)) - V(loc)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, f"{NAME}_{tag}.png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    rig.animation_data.action = bpy.data.actions["Idle"]

# ------------------------------------------------------------------ 5. export
TEX_DIR = os.path.join(os.path.dirname(os.path.abspath(OUT_FBX)), "Textures"); os.makedirs(TEX_DIR, exist_ok=True)
mat = me.materials[0]; mat.name = NAME
roles = {}
for node in mat.node_tree.nodes:
    if node.type != "TEX_IMAGE": continue
    for l in node.outputs["Color"].links:
        if l.to_socket.name == "Base Color": roles["BaseColor"] = node.image
        elif l.to_node.type == "NORMAL_MAP": roles["Normal"] = node.image
        elif l.to_node.type in ("SEPARATE_COLOR", "SEPRGB"): roles["MR"] = node.image
def pixels(img):
    if max(img.size) > TEX: img.scale(TEX, TEX)
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(-1, 4)
def save(img, role, px):
    out = bpy.data.images.new(f"{NAME}_{role}", *img.size, alpha=True)
    out.colorspace_settings.name = img.colorspace_settings.name
    out.pixels.foreach_set(px.ravel())
    out.filepath_raw = os.path.join(TEX_DIR, f"{NAME}_{role}.png"); out.file_format = "PNG"; out.save()
base = pixels(roles["BaseColor"])
save(roles["BaseColor"], "BaseColor", base)
# other outfits: recolour the garments of the same character. (z range, hue range in degrees or None, max/min saturation, value range, {look: sRGB})
LOOKS = {
    "Ped_M1": [((0.10, 1.47), None, (0.0, 0.22), (0.0, 1.0), {"B": (0.42, 0.29, 0.18), "C": (0.17, 0.22, 0.33), "D": (0.80, 0.76, 0.66)})],
    "Ped_M2": [((0.30, 1.46), (10, 60), (0.0, 0.45), (0.45, 1.0), {"B": (0.20, 0.27, 0.24), "C": (0.36, 0.18, 0.22), "D": (0.42, 0.42, 0.45)}),
               ((1.34, 1.80), (-28, 9), (0.18, 1.0), (0.2, 1.0), {"B": (0.80, 0.74, 0.62), "C": (0.16, 0.16, 0.19), "D": (0.25, 0.36, 0.50)})],
    "Ped_M3": [((0.80, 1.50), (185, 240), (0.10, 1.0), (0.2, 1.0), {"B": (0.55, 0.20, 0.17), "C": (0.24, 0.26, 0.22), "D": (0.78, 0.66, 0.42)})],
}
if NAME in LOOKS:
    n = roles["BaseColor"].size[0]; rgb = base[:, :3]; mx, mn = rgb.max(1), rgb.min(1); c_ = np.maximum(mx - mn, 1e-5)
    hue = np.where(mx == rgb[:, 0], ((rgb[:, 1] - rgb[:, 2]) / c_) % 6, np.where(mx == rgb[:, 1], (rgb[:, 2] - rgb[:, 0]) / c_ + 2, (rgb[:, 0] - rgb[:, 1]) / c_ + 4)) * 60
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    # height of every texel: rasterise the UV triangles
    H = np.full((n, n), -1.0, np.float32); uvl = me.uv_layers.active.data; me.calc_loop_triangles()
    for tr in me.loop_triangles:
        p = np.array([uvl[l].uv[:] for l in tr.loops]) * n; h = sum(me.vertices[v].co.z for v in tr.vertices) / 3
        lo = np.maximum(np.floor(p.min(0)).astype(int) - 5, 0); hi = np.minimum(np.ceil(p.max(0)).astype(int) + 6, n)
        if (hi <= lo).any(): continue
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0]) + 0.5, np.arange(lo[1], hi[1]) + 0.5)
        ar = (p[1][0] - p[0][0]) * (p[2][1] - p[0][1]) - (p[2][0] - p[0][0]) * (p[1][1] - p[0][1])
        if abs(ar) < 1e-6: continue
        edge = np.full_like(gx, 1e9)
        for i in range(3):
            q0, q1 = p[i], p[(i + 1) % 3]; L = max(math.hypot(*(q1 - q0)), 1e-6)
            edge = np.minimum(edge, ((q1[0] - q0[0]) * (gy - q0[1]) - (q1[1] - q0[1]) * (gx - q0[0])) * np.sign(ar) / L)
        win = H[lo[1]:hi[1], lo[0]:hi[0]]          # 5 px margin around the UV islands, for the mipmaps
        win[(edge > -0.7) | ((edge > -5) & (win < 0))] = h
    H = H.ravel(); lum = rgb @ np.array([0.3, 0.59, 0.11], np.float32)
    for look in sorted({k_ for r_ in LOOKS[NAME] for k_ in r_[4]}):
        px = base.copy()
        for (z0_, z1_), hr, sr, vr, tints in LOOKS[NAME]:
            m = (H > z0_) & (H < z1_) & (sat >= sr[0]) & (sat <= sr[1]) & (mx >= vr[0]) & (mx <= vr[1])
            if hr: hh_ = (hue - hr[0]) % 360; m &= (hh_ <= hr[1] - hr[0]) | ((sat < 0.06) & (NAME == "Ped_M2"))
            shade = lum[m] / max(float(np.median(lum[m])), 1e-3) if m.any() else lum[m]
            px[m, :3] = np.clip(np.array(tints[look], np.float32) * shade[:, None], 0, 1)
            print("look", look, "recoloured", round(float(m.mean()), 3))
        save(roles["BaseColor"], "BaseColor" + look, px)
save(roles["Normal"], "Normal", pixels(roles["Normal"]))
mr = pixels(roles["MR"]); ms = np.repeat(mr[:, 2:3], 4, axis=1); ms[:, 3] = (1 - mr[:, 1]) * 0.45      # cloth is matte; Meshy makes dark fabric glossy
save(roles["MR"], "MetallicSmoothness", ms)
for p_ in (OUT_BLEND, OUT_FBX): os.makedirs(os.path.dirname(os.path.abspath(p_)), exist_ok=True)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(OUT_BLEND))
bpy.ops.export_scene.fbx(
    filepath=os.path.abspath(OUT_FBX), use_selection=False, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type="FACE", use_armature_deform_only=True, path_mode="STRIP", embed_textures=False)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
print(f"CHARACTER_DONE {NAME} tris={TRIS_IN}->{tris} verts={len(me.vertices)} bones={len(arm_data.bones)} tex={sorted(roles)} "
      f"unweighted={sum(1 for v in me.vertices if not v.groups)} limbs={INFO} "
      f"arm_drop={ {s: round(math.degrees(a.angle), 1) for s, a in AQ.items()} } leg_splay={ {s: round(math.degrees(a.angle), 1) for s, a in LQ.items()} }")
