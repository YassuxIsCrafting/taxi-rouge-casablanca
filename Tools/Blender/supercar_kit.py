"""
GTA CASABLANCA - what the supercars share (build_hyper.py, build_wedges.py): a smooth or faceted surface, shapes cut exactly into it and painted,
turned wheels, ribbons laid on the skin, preview pictures and the FBX export. Works in a scene of its own; the rest of the open file is left alone.
"""
import bpy, bmesh, math, os
import importlib, car_wheels; importlib.reload(car_wheels)
from types import SimpleNamespace
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree

MATS = [("Paint", (0.02, 0.27, 0.80), .2, .1), ("Glass", (.025, .035, .045), .08, 0), ("Black", (.025, .025, .027), .6, 0), ("Tyre", (.018, .018, .018), .9, 0),
        ("Lamp", (.9, .9, .85), .12, 0), ("RedLamp", (.5, .015, .015), .2, 0), ("Plate", (.85, .85, .82), .5, 0), ("Gloss", (.012, .012, .014), .12, .1), ("Silver", (.74, .75, .77), .22, .3), ("Accent", (.62, .01, .01), .35, 0)]
IDX = {m[0]: i for i, m in enumerate(MATS)}
IDX = {m[0]: i for i, m in enumerate(MATS)}

def smooth(a, b, x): t = min(max((x - a) / (b - a), 0), 1); return t * t * (3 - 2 * t)
def pchip(xs, ys, x):
    n = len(xs); i = min(max(next((k for k in range(n - 1) if x <= xs[k + 1]), n - 2), 0), n - 2)
    h = [xs[k + 1] - xs[k] for k in range(n - 1)]; d = [(ys[k + 1] - ys[k]) / h[k] for k in range(n - 1)]
    def m(k):
        if k == 0: return d[0]
        if k == n - 1: return d[-1]
        return 0 if d[k - 1] * d[k] <= 0 else 3 * (h[k - 1] + h[k]) / ((2 * h[k] + h[k - 1]) / d[k - 1] + (h[k] + 2 * h[k - 1]) / d[k])
    t = (x - xs[i]) / h[i]; a, b = m(i), m(i + 1)
    return (2*t**3 - 3*t*t + 1) * ys[i] + (t**3 - 2*t*t + t) * h[i] * a + (3*t*t - 2*t**3) * ys[i + 1] + (t**3 - t*t) * h[i] * b

def spline(pts, n=8):
    q = [pts[0]] + pts + [pts[-1]]; out = []
    for i in range(1, len(q) - 2):
        for s in range(n):
            t = s / n; out.append(tuple(.5 * (2*q[i][k] + (q[i+1][k] - q[i-1][k]) * t + (2*q[i-1][k] - 5*q[i][k] + 4*q[i+1][k] - q[i+2][k]) * t*t + (3*q[i][k] - q[i-1][k] - 3*q[i+1][k] + q[i+2][k]) * t**3) for k in (0, 1)))
    return out + [pts[-1]]
def segdist(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]; t = min(max(((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / max(dx*dx + dy*dy, 1e-12), 0), 1); return math.hypot(p[0] - a[0] - t*dx, p[1] - a[1] - t*dy)
def line(p, pts): return min(segdist(p, pts[i], pts[i + 1]) for i in range(len(pts) - 1))
def area(p, poly):
    inside = False; n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: inside = not inside
    return line(p, poly + poly[:1]) * (1 if inside else -1)

def kit(name, colour, crease=34):
    """colour: of the paint in the previews; crease: angle (degrees) from which an edge looks sharp"""
    MATS[0] = ("Paint", colour, .2, .1)
    scene = bpy.data.scenes.get(name) or bpy.data.scenes.new(name)
    for o in list(scene.collection.objects): bpy.data.objects.remove(o)
    if bpy.context.window: bpy.context.window.scene = scene
    mats = []
    for n, rgb, rough, metal in MATS:
        m = bpy.data.materials.get("VEH_" + n) or bpy.data.materials.new("VEH_" + n); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
        m.diffuse_color = (*rgb, 1); m.roughness = rough; m.metallic = metal; mats.append(m)
    objs = []; wheels = []; calipers = []
    def add(bm, nm="part"):
        me = bpy.data.meshes.new(nm); bm.to_mesh(me); bm.free()
        for m in mats: me.materials.append(m)
        o = bpy.data.objects.new(nm, me); scene.collection.objects.link(o); objs.append(o); return o

    k = SimpleNamespace(bm=None, body=None, tree=None)
    def surface(rows):                  # right half, from the nose to the tail, each row from the floor to the middle of the roof
        bm = k.bm = bmesh.new(); vr = [[bm.verts.new(p) for p in r] for r in rows]
        for a, b in zip(vr, vr[1:]):
            for i in range(len(a) - 1): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
        bm.faces.new(vr[0]); bm.faces.new(vr[-1][::-1])
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0015); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    def cut(f):
        bm = k.bm
        val = {v: f(v.co) for v in bm.verts}; on = {v for v, d in val.items() if abs(d) < 5e-4}
        for e in list(bm.edges):
            a, b = e.verts
            if a in on or b in on or (val[a] > 0) == (val[b] > 0): continue
            lo, hi, pa, pb = 0., 1., a.co.copy(), b.co.copy(); up = val[a] > 0
            for _ in range(14):
                t = (lo + hi) / 2
                if (f(pa.lerp(pb, t)) > 0) == up: lo = t
                else: hi = t
            on.add(bmesh.utils.edge_split(e, a, min(max(hi, .002), .998))[1])
        for face in list(bm.faces):
            vs = [v for v in face.verts if v in on]
            if len(vs) == 2 and not any(set(e.verts) == set(vs) for e in face.edges): bmesh.utils.face_split(face, vs[0], vs[1])
            elif len(vs) > 2: bmesh.ops.connect_verts(bm, verts=vs)
    def inside(f): return [g for g in k.bm.faces if f(g.calc_center_median()) > 0]
    def paint(shape, mat, sink=0.0, rim=.006, only=None, edges=None):
        for c in edges or [shape]: cut(c)
        fs = [g for g in inside(shape) if only is None or g.material_index in [IDX[o] for o in only]]
        for g in fs: g.material_index = IDX[mat]
        if sink and fs:
            side = bmesh.ops.inset_region(k.bm, faces=fs, thickness=rim, depth=-sink, use_even_offset=False, use_boundary=False)["faces"]
            for g in side: g.material_index = IDX["Black"]
        return fs
    def arch(ay, R, grow, x):           # opened, then closed by a dark well
        bm = k.bm; shape = lambda p: min(R * grow - math.hypot(p.y - ay, p.z - R), p.x - x - .02)
        cut(shape); bmesh.ops.delete(bm, geom=inside(shape), context="FACES")
        rim = [e for e in bm.edges if e.is_boundary and all(v.co.x > x - .08 and math.hypot(v.co.y - ay, v.co.z - R) < R * 1.3 for v in e.verts)]
        for g in bmesh.ops.extrude_edge_only(bm, edges=rim)["geom"]:
            if isinstance(g, bmesh.types.BMVert): g.co.x = x
            if isinstance(g, bmesh.types.BMFace): g.material_index = IDX["Black"]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    def close():                        # the left half is the mirror of the right one
        bm = k.bm
        for g in bm.faces: g.smooth = True
        bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges); k.tree = BVHTree.FromBMesh(bm)
        for v in bm.verts:
            if abs(v.co.x) < .002: v.co.x = 0
        other = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])["geom"]
        for g in other:
            if isinstance(g, bmesh.types.BMVert): g.co.x = -g.co.x
        bmesh.ops.reverse_faces(bm, faces=[g for g in other if isinstance(g, bmesh.types.BMFace)])
        bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.co.x == 0], dist=1e-4); k.body = add(bm, name); k.bm = None

    # ---- parts
    def solid(bm, mat, M, nm="part"):
        bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
        for f in bm.faces: f.material_index = IDX[mat]
        return add(bm, nm)
    def box(c, size, mat, bevel=.008, rot=(0, 0, 0), mirror=False):
        for s in ((1, -1) if mirror else (1,)):
            b = bmesh.new(); bmesh.ops.create_cube(b, size=1); bmesh.ops.transform(b, matrix=Matrix.Diagonal((*size, 1)), verts=b.verts)
            if bevel: bmesh.ops.bevel(b, geom=b.edges[:], offset=min(bevel, min(size) * .45), segments=2, affect="EDGES", profile=.5)
            solid(b, mat, Matrix.Translation((c[0] * s, c[1], c[2])) @ Matrix.Rotation(rot[2] * s, 4, "Z") @ Matrix.Rotation(rot[1] * s, 4, "Y") @ Matrix.Rotation(rot[0], 4, "X"))
    def lathe(prof, mat, M, seg=32, cap=False):        # profile (radius, along) turned around X
        b = bmesh.new(); rs = [[b.verts.new((a, math.cos(k * 2 * math.pi / seg) * r, math.sin(k * 2 * math.pi / seg) * r)) for k in range(seg)] for r, a in prof]
        for p, q in zip(rs, rs[1:]):
            for k in range(seg): b.faces.new((p[k], p[(k + 1) % seg], q[(k + 1) % seg], q[k]))
        if cap: bmesh.ops.holes_fill(b, edges=[e for e in b.edges if e.is_boundary], sides=0)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); return solid(b, mat, M)
    def hit(x, z, rear=False):           # the skin of the nose or the tail
        p = k.tree.ray_cast(V((abs(x), 4 if rear else -4, z)), V((0, -1 if rear else 1, 0)))[0]; return p.y if p else (2.1 if rear else -2.1)
    def skin(a, b, view):                # a point of the skin seen from the front (x, z), the rear (x, z), the side (y, z) or above (x, y), and its normal
        o, d = {"front": ((a, -4, b), (0, 1, 0)), "rear": ((a, 4, b), (0, -1, 0)), "side": ((4, a, b), (-1, 0, 0)), "top": ((a, b, 4), (0, 0, -1))}[view]
        p, n, _, _ = k.tree.ray_cast(V(o), V(d)); return (p, n if n.dot(V(d)) < 0 else -n) if p else (None, None)
    def ribbon(pts, width, mat, view="front", lift=.005, step=.03, both=True):       # a strip laid on the skin along a broken line
        for s in ((1, -1) if both else (1,)):
            b = bmesh.new()
            for p, q in zip(pts, pts[1:]):
                L = math.dist(p, q); n = max(1, math.ceil(L / step)); ox, oz = -(q[1] - p[1]) / L * width / 2, (q[0] - p[0]) / L * width / 2; ex, ez = (q[0] - p[0]) / L * width * .2, (q[1] - p[1]) / L * width * .2; prev = None
                for i in range(n + 1):
                    t = i / n; cx, cz = p[0] + (q[0] - p[0]) * t + ex * (2 * t - 1), p[1] + (q[1] - p[1]) * t + ez * (2 * t - 1); cur = []
                    for g in (1, -1):
                        h, nn = skin(cx + ox * g, cz + oz * g, view)
                        if h is None: break
                        h = h + nn * lift; cur.append(b.verts.new((h.x * s, h.y, h.z)))
                    if len(cur) < 2: prev = None; continue
                    if prev:
                        f = b.faces.new((prev[0], prev[1], cur[1], cur[0])); f.normal_update(); out = V((nn.x * s, nn.y, nn.z))
                        if f.normal.dot(out) < 0: f.normal_flip()
                    prev = cur
            solid(b, mat, Matrix.Identity(4))
    def prism(poly, x, thick, mat, mirror=False, lean=0.0):      # a plate cut out in the side view (y, z); lean: x moves with the height
        for s in ((1, -1) if mirror else (1,)):
            b = bmesh.new(); z0 = min(p[1] for p in poly); l, r = ([b.verts.new(((x + g * thick / 2 + lean * (p[1] - z0)) * s, p[0], p[1])) for p in poly] for g in (-1, 1)); n = len(poly)
            b.faces.new(l); b.faces.new(r[::-1])
            for i in range(n): b.faces.new((l[i], r[i], r[(i + 1) % n], l[(i + 1) % n]))
            bmesh.ops.recalc_face_normals(b, faces=b.faces); solid(b, mat, Matrix.Identity(4))
    def blade(rows, mat, both=False):    # a closed strip through cross sections (lists of points)
        for s in ((1, -1) if both else (1,)):
            b = bmesh.new(); prev = None
            for row in rows:
                cur = [b.verts.new((p[0] * s, p[1], p[2])) for p in row]; n = len(cur)
                if prev:
                    for j in range(n): b.faces.new((prev[j], prev[(j + 1) % n], cur[(j + 1) % n], cur[j]))
                else: b.faces.new(cur)
                prev = cur
            b.faces.new(prev[::-1]); bmesh.ops.recalc_face_normals(b, faces=b.faces); solid(b, mat, Matrix.Identity(4))
    def wheel(ay, R, w, tr, metal="Silver", spokes=5, fork=.30, band=None, caliper="Accent"):
        for s in (1, -1):
            M = Matrix.Translation((s * tr, ay, R)) @ (Matrix.Identity(4) if s > 0 else Matrix.Rotation(math.pi, 4, "Z")); h = w / 2; r = R * .745; first = len(objs)
            lathe([(r, -h), (R * .95, -h), (R, -h + .025), (R, h - .025), (R * .95, h), (r, h - .004), (r, -h)], "Tyre", M, 36)
            lathe([(r + .002, h - .006), (r - .004, h + .003), (r - .018, h - .002), (r - .020, h - .075), (r + .002, h - .075), (r + .002, h - .006)], metal, M, 36)
            if band: lathe([(r + .022, h - .003), (r + .020, h + .003), (r + .004, h + .004), (r + .002, h - .003)], band, M, 36)
            lathe([(r, h - .074), (r, h - .10)], "Black", M, 24, True); lathe([(R * .52, h - .062), (R * .52, h - .08)], "Gloss", M, 24, True); lathe([(.045, h - .05), (.045, h - .012), (.03, h - .006)], band or "Gloss", M, 16, True)
            b = bmesh.new()
            for i in range(spokes):      # each spoke opens into a Y
                a0 = i * 2 * math.pi / spokes + math.pi / 2
                for path in ([(.035, 0), (R * .40, 0)], [(R * .36, 0), (r * .70, fork * .73), (r - .012, fork)], [(R * .36, 0), (r * .70, -fork * .73), (r - .012, -fork)]):
                    prev = None
                    for rad, ang in path:
                        wd = .016 if rad > .05 else .022; side = V((0, -math.sin(a0 + ang), math.cos(a0 + ang))) * wd; deep = h - .012 - .018 * (1 - rad / r)
                        c = V((deep, math.cos(a0 + ang) * rad, math.sin(a0 + ang) * rad)); cur = [b.verts.new(q) for q in (c - side, c + side, c + side * .8 - V((.03, 0, 0)), c - side * .8 - V((.03, 0, 0)))]
                        if prev:
                            for j in range(4): b.faces.new((prev[j], prev[(j + 1) % 4], cur[(j + 1) % 4], cur[j]))
                        prev = cur
            bmesh.ops.recalc_face_normals(b, faces=b.faces); solid(b, metal, M); wheels.append((objs[first:], (s * tr, ay, R))); del objs[first:]
            box((s * (tr + h - .055), ay + .17, R + .02), (.03, .085, .19), caliper, .012); calipers.append((objs[first:], (s * tr, ay, R))); del objs[first:]

    def finish(out, preview):
        body = k.body; NAME = name; OUT, PREVIEW = out, preview
        with bpy.context.temp_override(scene=scene, view_layer=scene.view_layers[0], active_object=body, object=body, selected_objects=objs, selected_editable_objects=objs):
            bpy.ops.object.join()
        me = body.data; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces)
        for e in bm.edges: e.smooth = not (len(e.link_faces) == 2 and (e.calc_face_angle(0) > math.radians(crease)))
        for f in bm.faces: f.smooth = True
        bm.faces.sort(key=lambda f: f.material_index)      # Unity numbers the slots in the order of the faces: the paint first
        bm.to_mesh(me); bm.free()
        turning = [car_wheels.assemble(parts, hub, scene, crease) for parts, hub in wheels] + [car_wheels.assemble(parts, hub, scene, crease, "Caliper_") for parts, hub in calipers]; car_wheels.attach(body, turning); print(car_wheels.check(body, turning))
        co = [v.co for v in me.vertices]; dims = [round(max(c[i] for c in co) - min(c[i] for c in co), 2) for i in range(3)]
        info = f"VEHICLE_DONE {NAME} tris={len(me.polygons)} dims={dims} minz={min(c.z for c in co):.3f} slots={sorted({MATS[p.material_index][0] for p in me.polygons})}"; print(info)
        if PREVIEW:
            scene.render.engine = "BLENDER_EEVEE"; scene.render.resolution_x, scene.render.resolution_y = 960, 560
            w = bpy.data.worlds.get(name) or bpy.data.worlds.new(name); w.use_nodes = True; next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.75, .82, .9, 1); next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = .9; scene.world = w
            L = bpy.data.lights.new("sun", "SUN"); L.energy = 3; sun = bpy.data.objects.new("sun", L); sun.rotation_euler = (.7, .3, -.5); cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); cam.data.lens = 60; scene.camera = cam
            b = bmesh.new(); bmesh.ops.create_grid(b, x_segments=1, y_segments=1, size=30); gm = bpy.data.meshes.new("floor"); b.to_mesh(gm); b.free(); floor = bpy.data.objects.new("floor", gm)
            for o in (sun, cam, floor): scene.collection.objects.link(o)
            for tag, loc in (("front", (-4.3, -6.3, 1.75)), ("side", (-8.5, 0, 1.3)), ("rear", (-4.6, 6.4, 2.2)), ("top", (-3.2, -4.6, 5.6)), ("nose", (-1.5, -6.4, .8)), ("wheel", (-3.6, -2.4, .7))):
                cam.location = loc; cam.rotation_euler = (V((0, 0, .52)) - cam.location).to_track_quat("-Z", "Y").to_euler(); scene.render.filepath = os.path.join(PREVIEW, f"{NAME}_{tag}.png"); bpy.ops.render.render(write_still=True, scene=scene.name)
            for o in (sun, cam, floor): bpy.data.objects.remove(o)
        os.makedirs(OUT, exist_ok=True)
        vl = scene.view_layers[0]
        for o in scene.objects: o.select_set(o is body or o in turning, view_layer=vl)
        vl.objects.active = body
        with bpy.context.temp_override(scene=scene, view_layer=vl, active_object=body, object=body, selected_objects=[body] + turning):
            bpy.ops.export_scene.fbx(filepath=os.path.abspath(os.path.join(OUT, NAME + ".fbx")), use_selection=True, object_types={"MESH"},
                apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP")
        return info

    for n, f in dict(locals()).items():
        if callable(f) and n not in ("k",): setattr(k, n, f)
    return k
