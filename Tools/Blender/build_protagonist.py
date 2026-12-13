"""
GTA CASABLANCA - protagonist builder (Blender 5.x, run headless):
  blender --background --factory-startup --python build_protagonist.py -- <out_fbx> <out_blend> [preview_dir]

Builds an ORIGINAL stylised character from scratch (no external assets):
  - mesh made of shaped parts (skin, olive jacket, white t-shirt, jeans, sneakers, hair)
  - humanoid armature (Mixamo-like bone names, mapped explicitly in Unity)
  - rigid per-part skinning (joint spheres hide seams)
  - in-place actions: Idle, Walk, Run, Jump, Fall
Convention: character faces -Y (Blender front), so it faces +Z in Unity after FBX export.
"""
import bpy, math, sys, os
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = argv[0] if len(argv) > 0 else "protagonist.fbx"
OUT_BLEND = argv[1] if len(argv) > 1 else "protagonist.blend"
PREVIEW = argv[2] if len(argv) > 2 else ""

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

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

M = {
    "Skin":    material("PRO_Skin",    (0.50, 0.32, 0.22), 0.55),
    "Hair":    material("PRO_Hair",    (0.035, 0.028, 0.024), 0.7),
    "Jacket":  material("PRO_Jacket",  (0.16, 0.20, 0.12), 0.8),
    "TShirt":  material("PRO_TShirt",  (0.86, 0.86, 0.83), 0.9),
    "Jeans":   material("PRO_Jeans",   (0.10, 0.14, 0.24), 0.85),
    "Belt":    material("PRO_Belt",    (0.10, 0.06, 0.04), 0.5),
    "Shoe":    material("PRO_Shoe",    (0.88, 0.88, 0.86), 0.6),
    "Sole":    material("PRO_Sole",    (0.18, 0.18, 0.19), 0.8),
    "EyeWhite":material("PRO_EyeWhite",(0.85, 0.83, 0.80), 0.3),
    "Iris":    material("PRO_Iris",    (0.06, 0.035, 0.02), 0.2),
}

# ------------------------------------------------------------------ geometry helpers
parts = []  # (object, bone)

def _finish(obj, mat, bone, smooth=True, bevel=0.0, subdiv=0):
    obj.data.materials.append(M[mat])
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = 3
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if subdiv > 0:
        mod = obj.modifiers.new("sub", "SUBSURF"); mod.levels = subdiv
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if smooth:
        bpy.ops.object.shade_smooth()
    obj.select_set(False)
    vg = obj.vertex_groups.new(name=bone)
    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    parts.append(obj)
    return obj

def sphere(name, loc, scale, mat, bone, seg=20, rings=12, **kw):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=1, location=loc)
    o = bpy.context.active_object; o.name = name; o.scale = scale
    return _finish(o, mat, bone, **kw)

def box(name, loc, size, mat, bone, rot=(0, 0, 0), **kw):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name; o.scale = size
    return _finish(o, mat, bone, **kw)

def limb(name, a, b, r1, r2, mat, bone, verts=16, **kw):
    a, b = Vector(a), Vector(b)
    d = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.active_object; o.name = name
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return _finish(o, mat, bone, **kw)

# ------------------------------------------------------------------ skeleton (T-pose, metres, Z up, faces -Y)
J = {
    "Hips": (0, 0, 0.96), "Spine": (0, 0, 1.06), "Chest": (0, 0, 1.22), "Neck": (0, 0, 1.50), "Head": (0, 0, 1.58), "HeadTop": (0, 0, 1.79),
}
BONES = [  # name, head, tail, parent
    ("Hips", J["Hips"], J["Spine"], None),
    ("Spine", J["Spine"], J["Chest"], "Hips"),
    ("Chest", J["Chest"], J["Neck"], "Spine"),
    ("Neck", J["Neck"], J["Head"], "Chest"),
    ("Head", J["Head"], J["HeadTop"], "Neck"),
]
for side, s in (("Left", 1), ("Right", -1)):
    BONES += [
        (f"{side}Shoulder", (0.03 * s, 0, 1.44), (0.18 * s, 0, 1.45), "Chest"),
        (f"{side}Arm", (0.18 * s, 0, 1.45), (0.47 * s, 0, 1.45), f"{side}Shoulder"),
        (f"{side}ForeArm", (0.47 * s, 0, 1.45), (0.73 * s, 0, 1.45), f"{side}Arm"),
        (f"{side}Hand", (0.73 * s, 0, 1.45), (0.90 * s, 0, 1.45), f"{side}ForeArm"),
        (f"{side}UpLeg", (0.095 * s, 0, 0.93), (0.095 * s, 0.0, 0.51), "Hips"),
        (f"{side}Leg", (0.095 * s, 0.0, 0.51), (0.095 * s, 0.02, 0.09), f"{side}UpLeg"),
        (f"{side}Foot", (0.095 * s, 0.02, 0.09), (0.095 * s, -0.11, 0.03), f"{side}Leg"),
        (f"{side}ToeBase", (0.095 * s, -0.11, 0.03), (0.095 * s, -0.18, 0.03), f"{side}Foot"),
    ]

arm_data = bpy.data.armatures.new("Protagonist_Rig")
rig = bpy.data.objects.new("Protagonist", arm_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, h, t, parent in BONES:
    eb = arm_data.edit_bones.new(name)
    eb.head, eb.tail = h, t
    eb.roll = 0
    if parent:
        eb.parent = arm_data.edit_bones[parent]
        eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")

# ------------------------------------------------------------------ body parts
# torso / clothing
box("Pelvis", (0, 0.005, 1.00), (0.33, 0.21, 0.16), "Jeans", "Hips", bevel=0.05, subdiv=1)
box("Belt", (0, 0.005, 1.075), (0.335, 0.215, 0.035), "Belt", "Hips", bevel=0.012)
box("Abdomen", (0, 0.005, 1.16), (0.31, 0.20, 0.16), "TShirt", "Spine", bevel=0.05, subdiv=1)
box("JacketLower", (0, 0.012, 1.20), (0.345, 0.225, 0.19), "Jacket", "Spine", bevel=0.05, subdiv=1)
box("Chest", (0, 0.01, 1.35), (0.39, 0.235, 0.24), "Jacket", "Chest", bevel=0.07, subdiv=1)
box("ShirtFront", (0, -0.108, 1.30), (0.085, 0.03, 0.30), "TShirt", "Chest", bevel=0.01)
box("CollarL", (0.065, -0.07, 1.47), (0.06, 0.12, 0.045), "Jacket", "Chest", rot=(0.4, 0, -0.35), bevel=0.012)
box("CollarR", (-0.065, -0.07, 1.47), (0.06, 0.12, 0.045), "Jacket", "Chest", rot=(0.4, 0, 0.35), bevel=0.012)
limb("Neck", (0, 0, 1.45), (0, 0, 1.60), 0.052, 0.048, "Skin", "Neck")

# head (faces -Y)
sphere("Skull", (0, 0.005, 1.675), (0.094, 0.108, 0.118), "Skin", "Head", seg=28, rings=16)
sphere("Jaw", (0, -0.03, 1.60), (0.074, 0.075, 0.055), "Skin", "Head")
sphere("Stubble", (0, -0.033, 1.594), (0.076, 0.073, 0.052), "Hair", "Head")  # short beard shadow
sphere("Hair", (0, 0.018, 1.715), (0.099, 0.112, 0.092), "Hair", "Head", seg=28, rings=16)
sphere("HairBack", (0, 0.05, 1.66), (0.092, 0.075, 0.08), "Hair", "Head")
sphere("Nose", (0, -0.106, 1.652), (0.016, 0.022, 0.026), "Skin", "Head", seg=12, rings=8)
sphere("NoseTip", (0, -0.119, 1.642), (0.013, 0.011, 0.012), "Skin", "Head", seg=12, rings=8)
for s in (1, -1):
    sphere(f"Ear{s}", (0.093 * s, 0.01, 1.665), (0.014, 0.026, 0.034), "Skin", "Head")
    sphere(f"Eye{s}", (0.036 * s, -0.088, 1.688), (0.017, 0.012, 0.012), "EyeWhite", "Head")
    sphere(f"Iris{s}", (0.036 * s, -0.0985, 1.688), (0.008, 0.004, 0.008), "Iris", "Head", seg=12, rings=6)
    box(f"Brow{s}", (0.037 * s, -0.098, 1.712), (0.038, 0.012, 0.009), "Hair", "Head", rot=(0, 0.12 * s, 0), bevel=0.003)

for side, s in (("Left", 1), ("Right", -1)):
    # arms (jacket sleeves) + hands
    sphere(f"{side}ShoulderBall", (0.19 * s, 0.005, 1.43), (0.075, 0.075, 0.075), "Jacket", f"{side}Arm")
    limb(f"{side}Sleeve", (0.18 * s, 0, 1.44), (0.48 * s, 0, 1.45), 0.068, 0.052, "Jacket", f"{side}Arm")
    sphere(f"{side}Elbow", (0.47 * s, 0, 1.45), (0.052, 0.052, 0.052), "Jacket", f"{side}ForeArm")
    limb(f"{side}Forearm", (0.47 * s, 0, 1.45), (0.70 * s, 0, 1.45), 0.051, 0.044, "Jacket", f"{side}ForeArm")
    limb(f"{side}Cuff", (0.69 * s, 0, 1.45), (0.725 * s, 0, 1.45), 0.047, 0.047, "Jacket", f"{side}ForeArm")
    limb(f"{side}Wrist", (0.70 * s, 0, 1.45), (0.75 * s, 0, 1.45), 0.032, 0.034, "Skin", f"{side}Hand")
    box(f"{side}Palm", (0.79 * s, -0.003, 1.448), (0.09, 0.035, 0.085), "Skin", f"{side}Hand", bevel=0.014, subdiv=1)
    box(f"{side}Fingers", (0.865 * s, -0.003, 1.445), (0.075, 0.028, 0.078), "Skin", f"{side}Hand", bevel=0.012, subdiv=1)
    limb(f"{side}Thumb", (0.76 * s, -0.03, 1.445), (0.82 * s, -0.055, 1.44), 0.014, 0.011, "Skin", f"{side}Hand", verts=8)
    # legs (jeans) + sneakers
    sphere(f"{side}HipBall", (0.095 * s, 0.005, 0.92), (0.095, 0.1, 0.09), "Jeans", f"{side}UpLeg")
    limb(f"{side}Thigh", (0.095 * s, 0, 0.93), (0.095 * s, 0.0, 0.50), 0.088, 0.066, "Jeans", f"{side}UpLeg")
    sphere(f"{side}Knee", (0.095 * s, 0.0, 0.51), (0.066, 0.066, 0.066), "Jeans", f"{side}Leg")
    limb(f"{side}Shin", (0.095 * s, 0.0, 0.51), (0.095 * s, 0.02, 0.12), 0.064, 0.056, "Jeans", f"{side}Leg")
    box(f"{side}Shoe", (0.095 * s, -0.035, 0.065), (0.11, 0.25, 0.085), "Shoe", f"{side}Foot", bevel=0.03, subdiv=1)
    box(f"{side}Sole", (0.095 * s, -0.035, 0.016), (0.115, 0.26, 0.03), "Sole", f"{side}Foot", bevel=0.01)
    box(f"{side}ToeCap", (0.095 * s, -0.15, 0.05), (0.105, 0.07, 0.07), "Shoe", f"{side}ToeBase", bevel=0.03, subdiv=1)

# join into one skinned mesh
bpy.ops.object.select_all(action="DESELECT")
for p in parts: p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
body = bpy.context.active_object
body.name = "Protagonist_Body"
body.parent = rig
mod = body.modifiers.new("Armature", "ARMATURE"); mod.object = rig

# ------------------------------------------------------------------ animation
REST = {b.name: b.matrix_local.to_quaternion() for b in arm_data.bones}
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

def q(axis, deg):
    return Quaternion(axis, math.radians(deg))

def set_rot(bone, world_q):
    """world_q: rotation expressed in rest armature space; converted to the bone's local frame."""
    r = REST[bone]
    pb = rig.pose.bones[bone]
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = r.inverted() @ world_q @ r

def arms(lower, swing_l, swing_r, elbow_l, elbow_r):
    # lower: arms down from T-pose; swing: + = backward; elbow: + = bend forward
    set_rot("LeftArm", q(X, swing_l) @ q(Y, lower))
    set_rot("RightArm", q(X, swing_r) @ q(Y, -lower))
    set_rot("LeftForeArm", q(Z, -elbow_l))
    set_rot("RightForeArm", q(Z, elbow_r))

def legs(thigh_l, knee_l, foot_l, thigh_r, knee_r, foot_r):
    # thigh: - = forward ; knee: + = bend ; foot: + = toes down
    set_rot("LeftUpLeg", q(X, thigh_l)); set_rot("LeftLeg", q(X, knee_l)); set_rot("LeftFoot", q(X, foot_l))
    set_rot("RightUpLeg", q(X, thigh_r)); set_rot("RightLeg", q(X, knee_r)); set_rot("RightFoot", q(X, foot_r))

def reset():
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = (0, 0, 0)

def key_all(frame):
    for pb in rig.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=frame)
    rig.pose.bones["Hips"].keyframe_insert("location", frame=frame)

def make_action(name, frames, pose_fn, cyclic=True):
    rig.animation_data_create()
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    for f in range(frames + 1):
        reset()
        pose_fn(2 * math.pi * f / frames, f)
        key_all(f)
    act.frame_range = (0, frames)
    return act

def idle(p, f):
    arms(83 + 1.0 * math.sin(p), 3, 3, 12, 12)
    set_rot("Chest", q(X, 1.2 * math.sin(p)))
    set_rot("Head", q(Z, 4 * math.sin(p * 0.5 + 0.3)) @ q(X, -1.0))
    set_rot("Spine", q(Y, 1.0 * math.sin(p)))
    legs(-2, 3, 0, 2, 2, 0)
    rig.pose.bones["Hips"].location = (0, -0.004 * (1 - math.cos(p)), 0)

def walk(p, f):
    s = math.sin(p)
    tl, tr = -26 * s, 26 * s
    kl = 4 + 45 * max(0.0, math.cos(p + 0.45)) ** 1.3
    kr = 4 + 45 * max(0.0, -math.cos(p + 0.45)) ** 1.3
    legs(tl, kl, -0.35 * (tl + kl) + 6, tr, kr, -0.35 * (tr + kr) + 6)
    arms(81, 22 * s, -22 * s, 14 + 10 * max(0, -s), 14 + 10 * max(0, s))
    set_rot("Hips", q(Z, 6 * s))
    set_rot("Spine", q(Z, -4 * s) @ q(X, 3))
    set_rot("Chest", q(Z, -4 * s))
    rig.pose.bones["Hips"].location = (0, -0.03 * s * s + 0.01, 0)

def run(p, f):
    s = math.sin(p)
    tl, tr = -44 * s, 44 * s
    kl = 14 + 92 * max(0.0, math.cos(p + 0.8)) ** 1.1
    kr = 14 + 92 * max(0.0, -math.cos(p + 0.8)) ** 1.1
    legs(tl, kl, -0.3 * (tl + kl) + 10, tr, kr, -0.3 * (tr + kr) + 10)
    arms(68, 40 * s, -40 * s, 88, 88)
    set_rot("Hips", q(Z, 9 * s))
    set_rot("Spine", q(Z, -6 * s) @ q(X, 10))
    set_rot("Chest", q(Z, -6 * s) @ q(X, 4))
    set_rot("Head", q(X, -10))
    rig.pose.bones["Hips"].location = (0, 0.035 * abs(math.cos(p)) - 0.045, 0)

def jump(p, f):
    legs(-40, 70, -10, -10, 45, -8)
    arms(35, -25, -15, 45, 35)
    set_rot("Spine", q(X, 6))
    rig.pose.bones["Hips"].location = (0, -0.02, 0)

def fall(p, f):
    legs(-20 + 4 * math.sin(p), 35, 15, -5 - 4 * math.sin(p), 25, 15)
    arms(20 + 5 * math.sin(p), -10, -10, 25, 25)
    set_rot("Spine", q(X, -4))

actions = [
    make_action("Idle", 60, idle),
    make_action("Walk", 32, walk),
    make_action("Run", 20, run),
    make_action("Jump", 10, jump),
    make_action("Fall", 30, fall),
]
rig.animation_data.action = actions[0]
scene.frame_start, scene.frame_end = 0, 60

# ------------------------------------------------------------------ previews (workbench, ortho)
def preview(path_prefix):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x, scene.render.resolution_y = 900, 900
    scene.world = bpy.data.worlds.new("w"); scene.world.color = (0.55, 0.6, 0.65)
    cam_data = bpy.data.cameras.new("cam"); cam_data.type = "ORTHO"; cam_data.ortho_scale = 2.1
    cam = bpy.data.objects.new("PreviewCam", cam_data); scene.collection.objects.link(cam); scene.camera = cam
    views = {"front": ((0, -4, 0.9), (math.radians(90), 0, 0)), "side": ((4, 0, 0.9), (math.radians(90), 0, math.radians(90))),
             "threequarter": ((2.8, -2.8, 1.05), (math.radians(80), 0, math.radians(45)))}
    shots = [("Idle", 0, "front"), ("Idle", 0, "threequarter"), ("Walk", 8, "side"), ("Run", 5, "side"), ("Run", 5, "front"), ("Jump", 0, "side")]
    for act_name, frame, view in shots:
        rig.animation_data.action = bpy.data.actions[act_name]
        scene.frame_set(frame)
        cam.location, cam.rotation_euler = views[view]
        scene.render.filepath = f"{path_prefix}_{act_name}_{frame}_{view}.png"
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    rig.animation_data.action = bpy.data.actions["Idle"]

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    preview(os.path.join(PREVIEW, "protagonist"))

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
print(f"PROTAGONIST_DONE tris={tris} verts={len(body.data.vertices)} bones={len(arm_data.bones)} actions={[a.name for a in actions]}")
