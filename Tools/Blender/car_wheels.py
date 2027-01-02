"""
GTA CASABLANCA - the wheels of every car, kept apart from the body so that they roll and steer in the game
(build_vehicles.py, supercar_kit.py, import_meshy_taxi.py).

A wheel is one object, its origin on the hub, child of the body: Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR (sides named from the front towards -Y).
Brake calipers, Caliper_*, sit on the same hubs: they steer with the wheel but do not turn.
Modelled wheels have a single material, VEH_Wheel: each face points at one swatch of a small palette (PALETTE, written by the game's
CivilianVehicleSetup in the same order), so a wheel costs one draw instead of four.
"""
import bpy, bmesh, math
from mathutils import Matrix, Vector

PALETTE = ["Tyre", "Chrome", "Black", "Gloss", "Silver", "Accent"]

def swatch(name): return ((PALETTE.index(name) + .5) / len(PALETTE), .5)

def name_of(hub, what="Wheel_"): return what + ("F" if hub[1] < 0 else "R") + ("L" if hub[0] > 0 else "R")

def assemble(parts, hub, scene, crease=34, what="Wheel_"):
    """parts: mesh objects of one wheel, in car space, material slots named VEH_<part>"""
    mat = bpy.data.materials.get("VEH_Wheel") or bpy.data.materials.new("VEH_Wheel"); mat.diffuse_color = (.2, .2, .2, 1)
    bm = bmesh.new()
    for o in parts:
        start = len(bm.faces); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        uv = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap"); names = [m.name[4:].split(".")[0] for m in o.data.materials]
        for f in bm.faces[start:]:
            at = swatch(names[f.material_index])
            for l in f.loops: l[uv].uv = at
            f.material_index = 0
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(-Vector(hub)), verts=bm.verts)
    for e in bm.edges: e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(crease))
    for f in bm.faces: f.smooth = True
    me = bpy.data.meshes.new(name_of(hub, what)); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    for o in parts: bpy.data.objects.remove(o)
    w = bpy.data.objects.new(me.name, me); scene.collection.objects.link(w); w.location = hub
    return w

def attach(body, wheels):
    for w in wheels: w.parent = body; w.matrix_parent_inverse = Matrix.Identity(4)

def check(body, wheels):
    """a line for the log: hubs, radii, triangles"""
    out = []
    for w in wheels:
        r = max(math.hypot(v.co.y, v.co.z) for v in w.data.vertices); out.append(f"{w.name[6:]}({w.location.x:.3f},{w.location.y:.3f},{w.location.z:.3f}) r={r:.3f} tris={len(w.data.polygons)}")
    return "WHEELS " + body.name + " " + " ".join(out)
