"""
GTA CASABLANCA - civilian vehicles, modelled from scratch (Blender 5.x, headless):
  blender --background --factory-startup --python build_vehicles.py -- <out_dir> [preview_dir] [Name ...]

Original, unbranded designs: Hatch, Sedan, GrandTaxi (sedan + roof sign), Suv, Van, Bus, Police (sedan + light bar). A body and its four wheels (car_wheels.py), front towards -Y,
origin on the ground. Slot 0 is always VEH_Paint: the game swaps it for the paint of its choice.
A body is a lofted half section (8 points) along the length, mirrored; windows are inset panels, wheel arches are cut out.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import car_wheels

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, PREVIEW, ONLY = argv[0], (argv[1] if len(argv) > 1 else ""), argv[2:]
MATS = [("Paint", (0.55, 0.57, 0.60), 0.3, 0.2), ("Glass", (0.025, 0.035, 0.045), 0.08, 0.0), ("Black", (0.025, 0.025, 0.027), 0.6, 0.0),
        ("Tyre", (0.018, 0.018, 0.018), 0.9, 0.0), ("Chrome", (0.62, 0.63, 0.65), 0.25, 0.9), ("Lamp", (0.90, 0.90, 0.85), 0.12, 0.0),
        ("RedLamp", (0.50, 0.015, 0.015), 0.2, 0.0), ("Plate", (0.85, 0.85, 0.82), 0.5, 0.0), ("Amber", (0.85, 0.32, 0.03), 0.2, 0.0),
        ("BlueL", (0.02, 0.10, 0.75), 0.15, 0.0), ("BlueR", (0.02, 0.10, 0.75), 0.15, 0.0), ("Stripe", (0.03, 0.09, 0.30), 0.35, 0.0)]
IDX = {m[0]: i for i, m in enumerate(MATS)}

# station: y, sill z, belt z, roof z (None = bonnet/boot), half width, half roof width
# panel kinds between stations i and i+1: side "g" glass / "p" paint; top "g" windscreen / "p" paint
CARS = {
    "Hatch": dict(wheel=0.30, axles=(-1.18, 1.17), track=0.73, st=[
        (-1.84, .30, .62, None, .66, 0), (-1.76, .22, .72, None, .77, 0), (-1.45, .19, .82, None, .82, 0), (-0.98, .18, .93, None, .83, 0),
        (-0.34, .18, .97, 1.42, .83, .58), (-0.20, .18, .97, 1.46, .83, .61), (0.42, .18, .98, 1.49, .83, .62), (0.50, .18, .98, 1.49, .83, .62),
        (1.16, .18, 1.00, 1.45, .83, .60), (1.36, .18, 1.01, 1.42, .82, .58), (1.74, .22, 1.02, None, .79, 0), (1.82, .30, .92, None, .74, 0)],
        side="pppppgpgppp", top="pppgppppp" "gp", doors=(-0.62, .46, 1.16)),
    "Sedan": dict(wheel=0.32, axles=(-1.42, 1.38), track=0.76, st=[
        (-2.28, .34, .70, None, .76, 0), (-2.20, .24, .78, None, .83, 0), (-1.80, .20, .84, None, .86, 0), (-0.98, .19, .92, None, .87, 0),
        (-0.40, .19, .95, 1.38, .87, .62), (-0.26, .19, .95, 1.41, .87, .64), (0.34, .19, .96, 1.44, .87, .65), (0.42, .19, .96, 1.44, .87, .65),
        (1.00, .19, .97, 1.40, .87, .63), (1.16, .19, .97, 1.37, .87, .61), (1.66, .20, .97, None, .86, 0), (2.16, .24, .95, None, .83, 0), (2.26, .34, .86, None, .77, 0)],
        side="pppppgpgpppp", top="pppgpppppgpp", doors=(-0.62, .38, 1.06)),
    "Suv": dict(wheel=0.37, axles=(-1.32, 1.32), track=0.80, st=[
        (-2.16, .42, .86, None, .80, 0), (-2.08, .32, .98, None, .88, 0), (-1.70, .28, 1.04, None, .91, 0), (-0.98, .27, 1.11, None, .92, 0),
        (-0.48, .27, 1.13, 1.62, .92, .69), (-0.34, .27, 1.13, 1.66, .92, .71), (0.28, .27, 1.14, 1.70, .92, .72), (0.36, .27, 1.14, 1.70, .92, .72),
        (1.00, .27, 1.15, 1.69, .92, .72), (1.10, .27, 1.15, 1.69, .92, .72), (1.72, .28, 1.16, 1.65, .92, .70), (1.84, .28, 1.16, 1.63, .91, .69), (2.08, .32, 1.14, None, .88, 0), (2.16, .42, 1.00, None, .82, 0)],
        side="pppppgpgpgppp", top="pppgppppppp" "gp", doors=(-0.66, .32, 1.05)),
    "Van": dict(wheel=0.34, axles=(-1.62, 1.55), track=0.82, st=[
        (-2.46, .40, .84, None, .82, 0), (-2.38, .28, .98, None, .92, 0), (-2.10, .25, 1.10, None, .95, 0), (-1.72, .24, 1.22, None, .96, 0),
        (-1.06, .24, 1.26, 2.02, .96, .78), (-0.94, .24, 1.26, 2.08, .96, .80), (-0.36, .24, 1.26, 2.14, .96, .83), (-0.26, .24, 1.26, 2.15, .96, .84),
        (2.30, .24, 1.26, 2.15, .96, .84), (2.40, .27, 1.26, 2.11, .94, .82), (2.44, .34, 1.26, 2.04, .91, .79)],
        side="pppppgpppp", top="pppgpppppp", doors=(-1.20, -.31, .95)),
    "Bus": dict(wheel=0.48, axles=(-2.75, 2.55), track=1.06, st=[
        (-4.86, .42, 1.10, 2.42, 1.10, .98), (-4.80, .34, 1.12, 2.72, 1.20, 1.08), (-4.60, .32, 1.15, 2.84, 1.24, 1.14), (-3.42, .32, 1.15, 2.88, 1.25, 1.16), (-3.32, .32, 1.15, 2.88, 1.25, 1.16),
        (-1.86, .32, 1.15, 2.88, 1.25, 1.16), (-1.76, .32, 1.15, 2.88, 1.25, 1.16), (-0.30, .32, 1.15, 2.88, 1.25, 1.16), (-0.20, .32, 1.15, 2.88, 1.25, 1.16), (1.26, .32, 1.15, 2.88, 1.25, 1.16), (1.36, .32, 1.15, 2.88, 1.25, 1.16),
        (2.82, .32, 1.15, 2.88, 1.25, 1.16), (2.92, .32, 1.15, 2.88, 1.25, 1.16), (4.30, .32, 1.15, 2.88, 1.25, 1.16), (4.68, .32, 1.15, 2.84, 1.24, 1.14), (4.80, .36, 1.14, 2.70, 1.20, 1.08), (4.84, .44, 1.12, 2.46, 1.12, 1.0)],
        side="ppgpgpgpgpgpgppp", top="p" * 16, doors=()),
}
CARS["GrandTaxi"] = dict(CARS["Sedan"], sign=True)
CARS["Police"] = dict(CARS["Sedan"], police=True)

def section(s):
    y, zb, belt, roof, w, rw = s
    mid = zb + (belt - zb) * 0.58
    if roof is None:
        top = [(w * .93, belt), (w * .80, belt + .030), (w * .45, belt + .055), (0, belt + .062)]
    else:
        top = [(w * .965, belt), (rw, roof - .075), (rw * .84, roof - .012), (0, roof + .022)]
    return [V((x, y, z)) for x, z in [(0, zb), (w * .86, zb), (w * .965, zb + .10), (w, mid)] + top]

def build(name, d):
    st, secs = d["st"], [section(s) for s in d["st"]]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = []
    for n, rgb, rough, metal in MATS:
        m = bpy.data.materials.new("VEH_" + n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
        m.diffuse_color = (*rgb, 1); m.roughness = rough; m.metallic = metal; mats.append(m)
    objs = []
    def add(bm, nm):
        me = bpy.data.meshes.new(nm); bm.to_mesh(me); bm.free()
        for m in mats: me.materials.append(m)
        o = bpy.data.objects.new(nm, me); bpy.context.scene.collection.objects.link(o); objs.append(o); return o
    def apply(o, t, **kw):
        m = o.modifiers.new(t, t)
        for k, v in kw.items(): setattr(m, k, v)
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=m.name)

    # ---- body
    bm = bmesh.new(); rows = []
    for sec in secs:
        r = [bm.verts.new(p) for p in sec]; l = [r[0]] + [bm.verts.new((-p.x, p.y, p.z)) for p in sec[1:7]] + [r[7]]
        rows.append((r, l))
    windows = []
    for i in range(len(secs) - 1):
        for sgn in (0, 1):
            a, b = rows[i][sgn], rows[i + 1][sgn]
            for k in range(7):
                q = (a[k], a[k + 1], b[k + 1], b[k]); f = bm.faces.new(q if sgn else q[::-1])
                if k == 0: f.material_index = IDX["Black"]
                if k == 4 and d["side"][i] == "g": windows.append([f])
                if k in (5, 6) and d["top"][i] == "g": windows.append([f, "screen", i])
    for e in (0, -1):
        r, l = rows[e]; loop = r + l[6:0:-1]
        if name == "Bus":    # upright ends: panel below the belt, full-width screen above it
            f1 = bm.faces.new(r[0:5] + l[4:0:-1]); f2 = bm.faces.new([r[4], r[5], r[6], r[7], l[6], l[5], l[4]]); windows.append([f2])
        elif name == "Van" and e == -1:
            f1 = bm.faces.new(r[0:5] + l[4:0:-1]); bm.faces.new([r[4], r[5], r[6], r[7], l[6], l[5], l[4]])
        else: bm.faces.new(loop)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    screens = {}
    for w in windows:
        if len(w) == 3: screens.setdefault(w[2], []).append(w[0])
    for group in [[w[0]] for w in windows if len(w) == 1] + list(screens.values()):
        ring = bmesh.ops.inset_region(bm, faces=group, thickness=.040 if name != "Bus" else .05, depth=0, use_even_offset=True)["faces"]
        for f in group: f.material_index = IDX["Glass"]
        ring2 = bmesh.ops.inset_region(bm, faces=group, thickness=.018, depth=-.012, use_even_offset=True)["faces"]
        for f in ring2: f.material_index = IDX["Black"]
    body = add(bm, name)
    apply(body, "BEVEL", width=.022, segments=2, limit_method="ANGLE", angle_limit=math.radians(28), harden_normals=False)
    R, hw = d["wheel"], max(s[4] for s in st)
    for ay in d["axles"]:
        for s in (1, -1):
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=True, segments=28, radius1=R * 1.17, radius2=R * 1.17, depth=.5,
                                  matrix=Matrix.Translation((s * (hw - .02), ay, R)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
            for f in bm.faces: f.material_index = IDX["Black"]
            cut = add(bm, "cut"); objs.remove(cut)
            apply(body, "BOOLEAN", object=cut, operation="DIFFERENCE", solver="EXACT"); bpy.data.objects.remove(cut)

    # ---- parts
    def box(c, size, mat, bevel=.012, rot=(0, 0, 0), mirror=False):
        for s in ((1, -1) if mirror else (1,)):
            bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
            M = Matrix.Translation((c[0] * s, c[1], c[2])) @ Matrix.Rotation(rot[2] * s, 4, "Z") @ Matrix.Rotation(rot[0], 4, "X") @ Matrix.Diagonal((*size, 1))
            bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
            if bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, min(size) * .45), segments=2, affect="EDGES", profile=.5)
            for f in bm.faces: f.material_index = IDX[mat]
            add(bm, "part")
    def disc(c, r, depth, mat, seg=24, r2=None, sgn=1):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r2 or r, depth=depth,
                              matrix=Matrix.Translation(c) @ Matrix.Rotation(sgn * math.pi / 2, 4, "Y"))
        for f in bm.faces: f.material_index = IDX[mat]
        return add(bm, "part")
    wt = R * .62; wheels = []
    for ay in d["axles"]:
        for s in (1, -1):
            x = s * d["track"]; first = len(objs)
            t = disc((x, ay, R), R, wt, "Tyre", 28); apply(t, "BEVEL", width=.03, segments=2, limit_method="ANGLE", angle_limit=1.0)
            disc((x + s * (wt / 2 - .004), ay, R), R * .66, .03, "Chrome", 24, R * .60, s)
            disc((x + s * (wt / 2 + .008), ay, R), R * .20, .03, "Black", 12, None, s)
            for k in range(5):     # dark slots between the spokes
                a = k * 2 * math.pi / 5 + .3
                disc((x + s * (wt / 2 + .010), ay + math.cos(a) * R * .41, R + math.sin(a) * R * .41), R * .12, .012, "Black", 8)
            wheels.append((objs[first:], (x, ay, R))); del objs[first:]
    def at(y):
        for i in range(len(st) - 1):
            if st[i][0] <= y <= st[i + 1][0]:
                t = (y - st[i][0]) / (st[i + 1][0] - st[i][0]); return [p.lerp(q, t) for p, q in zip(secs[i], secs[i + 1])]
    for y in d["doors"]:           # door shut lines follow the body side
        a, b = at(y - .005), at(y + .005)
        for s in (1, -1):
            bm = bmesh.new(); prev = None
            for k in (2, 3, 4):
                o = V((.0035, 0, 0)); p, q = a[k] + o, b[k] + o
                cur = [bm.verts.new((p.x * s, p.y, p.z)), bm.verts.new((q.x * s, q.y, q.z))]
                if prev:
                    f = bm.faces.new((prev[0], prev[1], cur[1], cur[0])); f.material_index = IDX["Black"]
                prev = cur
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.normal_update()
            for f in bm.faces:
                if f.normal.x * s < 0: f.normal_flip()
            add(bm, "seam")
    for y in d["doors"][1:]:
        p = at(y - .14); z = p[4].z - .10
        t = (z - p[3].z) / (p[4].z - p[3].z); box((p[3].x + (p[4].x - p[3].x) * t + .008, y - .14, z), (.024, .13, .024), "Black", .006, mirror=True)
    f, r = st[1], st[-2]; w0, w1 = st[1][4], st[-2][4]
    y0, y1 = st[0][0], st[-1][0]
    bz = f[1] + .13
    if name != "Bus":
        box((0, y0 + .02, bz), (w0 * 1.86, .14, .17), "Black", .04); box((0, y1 - .02, r[1] + .13), (w1 * 1.86, .14, .17), "Black", .04)
        lz = st[0][2] - .07; gz = lz
        box((w0 * .70, y0 + .030, lz), (w0 * .40, .09, .125), "Lamp", .03, (0, 0, .16), True)
        box((w0 * .945, y0 + .085, lz), (.05, .10, .10), "Amber", .015, (0, 0, .5), True)
        box((0, y0 + .012, gz), (w0 * .92, .05, .115), "Black", .015)
        for k in range(3): box((0, y0 - .014, gz - .036 + k * .036), (w0 * .86, .012, .008), "Chrome", .002)
        rz = st[-1][2] - .10
        tall = name in ("Van", "Suv")
        box((w1 * (.91 if tall else .70), y1 - .035, rz + (.05 if tall else 0)), (.12 if tall else w1 * .32, .07, .30 if tall else .13), "RedLamp", .025, (0, 0, -.12), True)
        box((0, y0 - .055, bz), (.46, .012, .10), "Plate", .003); box((0, y1 + .008 if not tall else y1 + .055, rz if not tall else r[1] + .14), (.46, .012, .10), "Plate", .003)
        i = d["top"].index("g"); m = at(st[i][0] + .34); box((m[4].x + .085, st[i][0] + .36, m[4].z + .07), (.15, .07, .11), "Paint" if name != "Van" else "Black", .03, (0, 0, -.2), True)
        if name == "Van": box((0, y1 + .012, 1.12), (.012, .010, 1.65), "Black", 0); box((.45, y1 - .012, 1.62), (.62, .03, .46), "Glass", .012, (.06, 0, 0), True)
        if name == "Suv":
            box((.57, .55, 1.705), (.035, 2.1, .05), "Black", .012, mirror=True)
            box((hw - .01, 0, .33), (.06, 1.7, .10), "Black", .02, mirror=True)
    else:
        for e, yy in ((-1, y0), (1, y1)):
            box((0, yy + e * .0, .50), (2.16, .16, .24), "Black", .05)
            box((.86, yy + e * .03, .84), (.34, .07, .18), "Lamp" if e < 0 else "RedLamp", .03, mirror=True)
            box((.62, yy + e * .03, .84), (.11, .06, .14), "Amber", .02, mirror=True); box((0, yy + e * .085, .50), (.50, .012, .11), "Plate", .003)
        box((0, y0 - .012, 2.40), (1.5, .04, .20), "Black", .02); box((0, y0 - .034, 2.40), (1.2, .01, .10), "Amber", .002)
        box((1.30, y0 - .10, 1.95), (.16, .10, .36), "Black", .03, mirror=True)
        box((0, .6, 2.96), (1.5, 2.2, .18), "Paint", .06)
        for yy in (-4.05, .55):     # passenger doors, right-hand kerb side (Blender -X when facing -Y)
            box((-1.236, yy, 1.42), (.05, .98, 2.02), "Black", .015)
            for o in (-.235, .235): box((-1.262, yy + o, 1.46), (.02, .41, 1.80), "Glass", .008)
        box((hw - .004, 0, 1.02), (.02, 8.7, .05), "Chrome", .004, mirror=True)
    if d.get("sign"):
        box((0, .22, 1.515), (.46, .17, .13), "Plate", .03); box((0, .22, 1.455), (.52, .22, .03), "Black", .008)

    if d.get("police"):            # light bar, side stripe, generic lettering (no official crest)
        box((0, .10, 1.475), (1.10, .24, .035), "Black", .01)
        box((.33, .10, 1.535), (.44, .22, .10), "BlueL", .03); box((-.33, .10, 1.535), (.44, .22, .10), "BlueR", .03)
        box((0, .10, 1.525), (.20, .18, .08), "Black", .02)
        for s in (1, -1):
            bm = bmesh.new(); prev = None
            for k in range(19):    # a band wrapped on the doors and wings, between the wheel arches
                q = at(-.98 + k * 1.92 / 18); lo, hi = q[3], q[3].lerp(q[4], .22)
                cur = [bm.verts.new(((p.x + .004) * s, p.y, p.z)) for p in (lo, hi)]
                if prev: bm.faces.new((prev[0], prev[1], cur[1], cur[0])).material_index = IDX["Stripe"]
                prev = cur
            bm.normal_update()
            for f in bm.faces:
                if f.normal.x * s < 0: f.normal_flip()
            add(bm, "stripe")
        def text(size, M):
            cu = bpy.data.curves.new("t", "FONT"); cu.body = "POLICE"; cu.size = size; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.extrude = .003; cu.space_character = 1.1
            o = bpy.data.objects.new("t", cu); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.update()
            me = bpy.data.meshes.new_from_object(o); bm = bmesh.new(); bm.from_mesh(me); bpy.data.objects.remove(o)
            bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
            for f in bm.faces: f.material_index = IDX["Stripe"]
            add(bm, "text")
        for s in (1, -1):          # on the front and rear doors, standing on the side below the stripe
            p, q = at(0)[2], at(0)[3]; tilt = math.atan2(q.x - p.x, q.z - p.z); m = p.lerp(q, .60)
            text(.23, Matrix.Translation(((m.x + .006) * s, -.02, m.z)) @ Matrix.Rotation(s * math.pi / 2, 4, "Z") @ Matrix.Rotation(math.pi / 2 + tilt, 4, "X"))
        a, b = at(-1.75)[7], at(-1.15)[7]
        text(.30, Matrix.Translation((0, -1.45, (a.z + b.z) / 2 + .012)) @ Matrix.Rotation(-math.atan2(b.z - a.z, .60) * -1, 4, "X"))

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
    body.name = body.data.name = name
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32))
    apply(body, "TRIANGULATE")
    wheels = [car_wheels.assemble(parts, hub, bpy.context.scene, 32) for parts, hub in wheels]; car_wheels.attach(body, wheels); print(car_wheels.check(body, wheels))
    co = [v.co for v in body.data.vertices]; dims = [round(max(c[i] for c in co) - min(c[i] for c in co), 2) for i in range(3)]
    print(f"VEHICLE_DONE {name} tris={len(body.data.polygons)} dims={dims} minz={min(c.z for c in co):.3f} slots={sorted({MATS[p.material_index][0] for p in body.data.polygons})}")
    if PREVIEW:
        sc = bpy.context.scene; sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
        sh.color_type = "MATERIAL"; sh.light = "STUDIO"; sh.show_cavity = True; sh.show_specular_highlight = True
        sc.render.resolution_x, sc.render.resolution_y = 800, 520
        cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam; cd.lens = 60
        k = dims[1] / 4.2
        for tag, loc in (("front", (5.5, -7.5, 3.2)), ("rear", (-5.5, 7.5, 2.6))):
            cam.location = V(loc) * k * 1.0; cam.rotation_euler = (V((0, 0, dims[2] * .42)) - cam.location).to_track_quat("-Z", "Y").to_euler()
            sc.render.filepath = os.path.join(PREVIEW, f"{name}_{tag}.png"); bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam)
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT"); body.select_set(True)
    for w in wheels: w.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.abspath(os.path.join(OUT, name + ".fbx")), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP")

for n, d in CARS.items():
    if not ONLY or n in ONLY: build(n, d)
