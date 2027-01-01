"""
Homes' interiors (Blender 5.x, headless), original models and textures, no brand:
  blender --background --factory-startup --python build_interiors.py -- <model dir> <texture dir>
Studio.fbx, Flat.fbx, House.fbx. Metres; the front door is at the origin in the south wall (y = 0), the home extends to +Y.
COW_* and COL_* are collision boxes (walls, furniture); MK_* markers: Door, Bed, L_* lamps, W_* windows.
"""
import bpy, bmesh, sys, math, random, os
import numpy as np
from mathutils import Matrix, Vector as V

OUT, TEX = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(OUT, exist_ok=True); os.makedirs(TEX, exist_ok=True)
T = Matrix.Identity(4); parts = []; objects = []; counter = 0
OWN_UV = {"IN_Rug", "IN_Art"}

def mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)

# ------------------------------------------------------------ primitives
def emit(bm, m, smooth=True):
    me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free()
    me.transform(T); me.materials.append(mat(m))
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(o); parts.append(o); return o

def box(c, s, m, bevel=.008, segs=2, rot=None, puff=0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = V((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if puff:                                                    # stuffed: the faces swell, the seams stay
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=5, use_grid_fill=True)
        h = [max(a / 2, 1e-4) for a in s]
        for v in bm.verts:
            u = [v.co[i] / h[i] for i in range(3)]
            for i in range(3):
                a, b = u[(i + 1) % 3], u[(i + 2) % 3]
                if abs(abs(u[i]) - 1) < 1e-4: v.co[i] += math.copysign(puff * (1 - a * a) * (1 - b * b), u[i])
            r = .82 + .18 * min(1, 3 - sum(abs(x) for x in u) + .35)   # rounder corners
            v.co = V((v.co.x * r, v.co.y * r, v.co.z * (.5 + .5 * r)))
    elif bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, min(s) * .45), segments=segs, profile=.5, affect="EDGES")
    R = Matrix.Translation(V(c)) @ (rot if rot else Matrix.Identity(4)); bm.transform(R)
    return emit(bm, m, puff > 0)

def lathe(c, prof, m, n=24):
    """prof: [(radius, height)...] from bottom to top."""
    bm = bmesh.new(); rings = []
    for r, z in prof: rings.append([bm.verts.new((c[0] + r * math.cos(a * 2 * math.pi / n), c[1] + r * math.sin(a * 2 * math.pi / n), c[2] + z)) for a in range(n)])
    for a, b in zip(rings, rings[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if prof[0][0] > 1e-3: bm.faces.new(rings[0][::-1])
    if prof[-1][0] > 1e-3: bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    o = emit(bm, m); split(o); return o

def split(o, deg=35):
    bm = bmesh.new(); bm.from_mesh(o.data)
    sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(deg)]
    bmesh.ops.split_edges(bm, edges=sharp); bm.to_mesh(o.data); bm.free()

def rod(a, b, r, m, n=10):
    a, b = V(a), V(b); d = b - a; bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r, depth=d.length)
    bm.transform(Matrix.Translation((a + b) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()); o = emit(bm, m); split(o)

def sheet(fn, nu, nv, m, both=True):
    bm = bmesh.new(); g = [[bm.verts.new(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    bm.normal_update()
    if both: bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.006)
    return emit(bm, m)

def rect_uv(c, w, h, m, up):
    """A picture: one quad with 0-1 UVs, lying (up = z) or standing and facing +Y."""
    me = bpy.data.meshes.new("p"); x, y, z = c
    if up: vs = [(x - w/2, y - h/2, z), (x + w/2, y - h/2, z), (x + w/2, y + h/2, z), (x - w/2, y + h/2, z)]
    else: vs = [(x + w/2, y, z - h/2), (x - w/2, y, z - h/2), (x - w/2, y, z + h/2), (x + w/2, y, z + h/2)]
    me.from_pydata(vs, [], [(0, 1, 2, 3)]); uv = me.uv_layers.new(name="UVMap")
    for i, q in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]): uv.data[i].uv = q
    me.transform(T); me.materials.append(mat(m)); o = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(o); parts.append(o)

# ------------------------------------------------------------ grouping
def done(name, collide=None):
    """Joins the parts since the last call into one object; collide = (centre, size) in local space."""
    global parts, counter
    counter += 1
    for o in parts:
        me = o.data
        if me.materials[0].name in OWN_UV: continue
        uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
        for p in me.polygons:
            n = p.normal; a = max(range(3), key=lambda i: abs(n[i]))
            for li in p.loop_indices:
                c = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[a]
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join()
    o = bpy.context.object; o.name = o.data.name = f"{name}_{counter}"; objects.append(o); parts = []
    if collide: col("COL", *collide)

def col(kind, c, s):
    global counter
    counter += 1; bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = V(c) + V((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    me = bpy.data.meshes.new("c"); bm.to_mesh(me); bm.free(); me.transform(T)
    o = bpy.data.objects.new(f"{kind}_{counter}", me); bpy.context.collection.objects.link(o); objects.append(o)

def mark(name, c):
    global counter
    counter += 1; o = bpy.data.objects.new(f"MK_{name}_{counter}", None); o.location = T @ V(c); bpy.context.collection.objects.link(o); objects.append(o)

class at:
    """Local space: back against a wall at y = 0, front towards +Y."""
    def __init__(s, x, y, deg=0): s.m = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(deg), 4, "Z")
    def __enter__(s): global T; s.old = T; T = T @ s.m
    def __exit__(s, *a): global T; T = s.old
S, E_, N, W_ = 0, 90, 180, -90                                  # which wall the back is against

# ------------------------------------------------------------ shell
def wall(a, b, h, holes=(), th=.2, m="IN_Wall", skirt=True, dado=0):
    """Straight wall from a to b (axis aligned); holes: (centre along, width, bottom, top)."""
    a, b = V((*a, 0)), V((*b, 0)); L = (b - a).length; d = (b - a) / L
    global T; old = T; T = T @ Matrix.Translation(a) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, "Z")
    cuts = sorted(holes); x = 0; segs = []
    for c, w, z0, z1 in cuts:
        segs.append((x, c - w/2, 0, h)); segs.append((c - w/2, c + w/2, z1, h))
        if z0 > 0: segs.append((c - w/2, c + w/2, 0, z0))
        x = c + w/2
    segs.append((x, L, 0, h)); solid = []
    for x0, x1, z0, z1 in segs:
        if x1 - x0 < .01 or z1 - z0 < .01: continue
        box(((x0+x1)/2, 0, (z0+z1)/2), (x1-x0, th, z1-z0), m, 0); solid.append((((x0+x1)/2, 0, (z0+z1)/2), (x1-x0, th, z1-z0)))
        for sd in (-1, 1):
            if skirt and z0 == 0: box(((x0+x1)/2, sd*(th/2+.008), .05), (x1-x0, .016, .10), "IN_Trim", .004, 1)
            if dado and z0 == 0:
                top = min(dado, z1)
                box(((x0+x1)/2, sd*(th/2+.006), .1+(top-.1)/2), (x1-x0, .012, top-.1), "IN_Zellige", 0)
                if top == dado: box(((x0+x1)/2, sd*(th/2+.012), top+.02), (x1-x0, .03, .04), "IN_Wood", .006, 1)
    done("Wall")
    for c, s in solid: col("COW", c, s)
    T = old

def shell(W, D, H, floor, holes_s=(), holes_n=(), holes_e=(), holes_w=(), dado=0):
    box((0, D/2, -.05), (W + .4, D + .4, .1), floor, 0); done("Floor"); col("COW", (0, D/2, -.25), (W + .4, D + .4, .5))
    box((0, D/2, H + .1), (W + .4, D + .4, .2), "IN_Ceiling", 0)
    for s in (-1, 1):
        box((s*(W/2 - .05), D/2, H - .05), (.1, D, .1), "IN_Ceiling", .03, 3); box((0, D/2 + s*(D/2 - .05), H - .05), (W, .1, .1), "IN_Ceiling", .03, 3)
    done("Ceiling"); col("COW", (0, D/2, H + .1), (W + .4, D + .4, .2))
    wall((-W/2 - .1, -.1), (W/2 + .1, -.1), H, [(c + W/2 + .1, *r) for c, *r in holes_s], dado=dado)
    wall((-W/2 - .1, D + .1), (W/2 + .1, D + .1), H, [(c + W/2 + .1, *r) for c, *r in holes_n], dado=dado)
    wall((W/2 + .1, 0), (W/2 + .1, D), H, holes_e, dado=dado); wall((-W/2 - .1, 0), (-W/2 - .1, D), H, holes_w, dado=dado)

def door(front=True):
    w, h = .95, 2.1
    for s in (-1, 1): box((s*(w/2 + .04), .02, h/2), (.08, .10, h), "IN_Trim", .01)
    box((0, .02, h + .04), (w + .16, .10, .08), "IN_Trim", .01)
    box((0, -.02, h/2), (w, .05, h), "IN_Wood", .004, 1)
    for s in (-1, 1):
        for z, ph in ((.48, .62), (1.38, .98)):
            box((s*.215, .008, z), (.33, .02, ph), "IN_Wood", .008, 2); box((s*.215, .018, z), (.25, .018, ph - .09), "IN_Wood", .007, 2)
    rod((.37, .01, 1.02), (.37, .07, 1.02), .012, "IN_Brass"); rod((.37, .065, 1.02), (.25, .065, 1.02), .011, "IN_Brass")
    done("Door"); col("COW", (0, -.06, h/2), (w, .12, h))
    if front: mark("Door", (0, .75, 0))

def window(w, z0, z1):
    h = z1 - z0; c = (z0 + z1)/2
    for s in (-1, 1): box((s*(w/2 + .03), 0, c), (.06, .12, h + .12), "IN_Trim", .008)
    for z in (z0 - .03, z1 + .03): box((0, .01, z), (w + .12, .14, .06), "IN_Trim", .008)
    box((0, -.06, c), (.05, .05, h), "IN_Trim", .006)
    sheet(lambda u, v: V(((.5 - u)*w, .035 + .012*math.sin(u*w*46), z0 + v*h)), int(w*60), 1, "IN_Curtain", False)
    top = z1 + .16; rod((-w/2 - .42, .14, top), (w/2 + .42, .14, top), .014, "IN_Brass")
    for s in (-1, 1):
        lathe((s*(w/2 + .44), .14, top - .03), [(.001, 0), (.03, .015), (.03, .045), (.001, .06)], "IN_Brass", 12)
        sheet(lambda u, v: V((s*(w/2 + .02 + u*.36*(1 - .25*math.exp(-((v - .38)/.16)**2))), .14 + .035*math.sin(u*26 + s) * (.7 + .3*(1-v)), .04 + v*(top - .05))), 40, 14, "IN_Textile2")
    done("Window"); mark("W", (0, .5, c))

def arches(x0, x1, y, h, n):
    """Arcade: columns carrying horseshoe arches."""
    span = (x1 - x0)/n; r = span/2 - .22; zc = h - .55 - r
    for i in range(n):
        cx = x0 + span*(i + .5); k = 28; pts = []
        for j in range(k + 1):
            a = math.pi*(1.10 - 1.20*j/k); pts.append((cx + r*1.02*math.cos(a), zc + r*math.sin(a) * (1.06 if math.sin(a) > 0 else 1)))
        bm = bmesh.new(); fr = []; 
        for sd in (-.14, .14):
            low = [bm.verts.new((p[0], y + sd, p[1])) for p in pts]
            up = [bm.verts.new((cx - span/2 + span*j/k, y + sd, h)) for j in range(k + 1)]; fr.append((low, up))
        for j in range(k):
            (l0, u0), (l1, u1) = fr
            bm.faces.new((l0[j], l0[j+1], u0[j+1], u0[j])); bm.faces.new((l1[j+1], l1[j], u1[j], u1[j+1])); bm.faces.new((l0[j+1], l0[j], l1[j], l1[j+1]))
        # spandrels down to the capitals
        for sgn, j in ((-1, 0), (1, k)):
            e = cx + sgn*span/2; z = pts[j][1]
            a0, a1 = fr[0][0][j], fr[1][0][j]; b0, b1 = bm.verts.new((e, y - .14, z)), bm.verts.new((e, y + .14, z)); c0, c1 = fr[0][1][j], fr[1][1][j]
            f = [(a0, c0, b0), (a1, b1, c1), (a0, b0, b1, a1)]
            for q in f: bm.faces.new(q if sgn < 0 else q[::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        o = emit(bm, "IN_Wall"); split(o, 40)
        # raised band round the opening
        for sd in (-.15, .15):
            for j in range(k): rod((pts[j][0], y + sd, pts[j][1]), (pts[j+1][0], y + sd, pts[j+1][1]), .022, "IN_Accent", 6)
    zcap = zc + r*math.sin(math.pi*1.10)
    for i in range(n + 1):
        x = x0 + span*i
        lathe((x, y, 0), [(.22, 0), (.22, .10), (.19, .13), (.20, .18), (.15, .22), (.14, .30), (.13, zcap - .36), (.15, zcap - .34), (.15, zcap - .30), (.13, zcap - .28), (.17, zcap - .16), (.23, zcap - .06), (.25, zcap - .05), (.25, zcap)], "IN_Marble", 28)
        col("COW", (x, y, zcap/2), (.34, .34, zcap))
    done("Arcade"); col("COW", ((x0 + x1)/2, y, h - .25), (x1 - x0, .28, .5))

# ------------------------------------------------------------ furniture
def cushion(x, y, z, w, d, h, m, tilt=0, turn=0):
    box((x, y, z), (w, d, h), m, puff=min(w, d, h)*.28, rot=Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "X"))

def banquette(L):
    box((0, .40, .13), (L, .74, .22), "IN_Wood", .012); box((0, .785, .13), (L - .08, .02, .12), "IN_Brass", .006)
    k = max(1, round(L/1.1))
    for i in range(k): cushion(-L/2 + L*(i + .5)/k, .41, .345, L/k*1.03, .82, .24, "IN_Textile")
    k = max(2, round(L/.62)); random.seed(int(L*100))
    for i in range(k): cushion(-L/2 + L*(i + .5)/k, .15, .66, L/k*1.04, .22, .48, "IN_Textile", tilt=10)
    for i in range(max(1, k//2)):
        cushion(-L/2 + L*(i*2 + .9 + random.uniform(-.2, .2))/k, .36, .62, .42, .15, .40, ("IN_Textile2", "IN_Linen")[i % 2], tilt=20, turn=random.uniform(-12, 12))
    done("Banquette", ((0, .42, .25), (L, .84, .5)))

def tea_table(r=.45, h=.42):
    for a in range(4):
        q = a*math.pi/2 + .78; c, s = math.cos(q), math.sin(q); rod((c*r*.72, s*r*.72, 0), (c*r*.5, s*r*.5, h - .02), .022, "IN_Wood")
    lathe((0, 0, h - .03), [(r*.62, 0), (r*.62, .03)], "IN_Wood", 32)
    lathe((0, 0, h), [(r*.3, 0), (r*.94, .004), (r, .03), (r*1.01, .034), (r*.95, .012), (.001, .008)], "IN_Brass", 48)
    z = h + .01; lathe((.02, .05, z), [(.045, 0), (.075, .03), (.085, .07), (.065, .12), (.035, .15), (.042, .155), (.03, .175), (.008, .20), (.014, .215), (.001, .225)], "IN_Steel", 24)
    rod((.095, .05, z + .06), (.17, .05, z + .14), .011, "IN_Steel"); rod((-.065, .05, z + .05), (-.12, .05, z + .08), .008, "IN_Steel"); rod((-.12, .05, z + .08), (-.055, .05, z + .13), .008, "IN_Steel")
    for i, (x, y) in enumerate(((.2, -.1), (.08, -.2), (-.1, -.19), (-.22, -.06))): lathe((x, y, z), [(.022, 0), (.026, .03), (.031, .075), (.028, .075), (.022, .02), (.001, .018)], ("IN_Accent", "IN_Brass")[i % 2], 16)
    done("TeaTable", ((0, 0, h/2), (r*1.7, r*1.7, h)))

def rug(w, l):
    box((0, 0, .006), (w, l, .012), "IN_Linen", .004, 1); rect_uv((0, 0, .0135), w - .02, l - .02, "IN_Rug", True)
    for s in (-1, 1):
        for i in range(int(w*22)): x = -w/2 + (i + .5)*w/int(w*22); rod((x, s*l/2, .006), (x + .006, s*(l/2 + .07), .004), .004, "IN_Linen", 5)
    done("Rug")

def bed(w=1.6):
    box((0, 1.05, .17), (w + .10, 2.10, .22), "IN_Wood", .015)
    box((0, 1.05, .04), (w - .10, 1.95, .08), "IN_Black", 0)
    k = int(w/.2)
    for i in range(k): cushion(-w/2 - .02 + (w + .04)*(i + .5)/k, .05, .72, (w + .04)/k, .12, .95, "IN_Textile2")
    cushion(0, 1.08, .39, w, 2.02, .26, "IN_Linen")
    box((0, 1.38, .535), (w + .13, 1.42, .13), "IN_Textile", puff=.035)
    for s in (-1, 1): sheet(lambda u, v: V((s*(w/2 + .035 + .012*math.sin(u*24)*(1-v)), .74 + u*1.3, .24 + v*.27)), 30, 4, "IN_Textile")
    cushion(0, .83, .60, w + .10, .30, .09, "IN_Linen")
    for s in (-1, 1): cushion(s*w*.245, .36, .60, w*.44, .42, .18, "IN_Linen", tilt=24); cushion(s*w*.2, .58, .64, w*.30, .34, .14, "IN_Textile2", tilt=34)
    done("Bed", ((0, 1.05, .3), (w + .1, 2.1, .6))); mark("Bed", (w/2 + .6, 1.5, 0))

def nightstand():
    box((0, .20, .28), (.46, .38, .44), "IN_Wood", .012)
    for z in (.18, .38): box((0, .395, z), (.41, .018, .18), "IN_Wood", .006); lathe((0, .41, z - .01), [(.001, 0), (.014, .004), (.014, .016), (.001, .02)], "IN_Brass", 10)
    lathe((0, .2, .5), [(.07, 0), (.07, .012), (.02, .03), (.05, .09), (.06, .14), (.03, .20), (.012, .23), (.012, .30)], "IN_Accent", 24)
    lathe((0, .2, .76), [(.15, 0), (.11, .21)], "IN_Shade", 28); mark("L_lamp", (0, .2, .95))
    done("Nightstand", ((0, .2, .25), (.46, .4, .5)))

def kitchen(L, fridge=True):
    x0 = -L/2; 
    if fridge:
        box((x0 + .33, .33, .95), (.64, .64, 1.86), "IN_Steel", .012); box((x0 + .33, .655, 1.35), (.62, .02, 1.02), "IN_Steel", .006); box((x0 + .33, .655, .44), (.62, .02, .76), "IN_Steel", .006)
        for z, l in ((1.25, .5), (.62, .3)): rod((x0 + .10, .69, z), (x0 + .10, .69, z + l), .010, "IN_Black")
        x0 += .70
    l = L/2 - x0; c = (x0 + L/2)/2; n = max(2, round(l/.55)); u = l/n
    box((c, .30, .05), (l, .50, .10), "IN_Black", 0); box((c, .30, .48), (l, .56, .76), "IN_Trim", .004, 1)
    for i in range(n):
        x = x0 + u*(i + .5); box((x, .59, .48), (u - .012, .02, .73), "IN_Accent", .005, 1); box((x, .602, .48), (u - .12, .012, .60), "IN_Accent", .005, 1); rod((x - u*.18, .625, .78), (x + u*.18, .625, .78), .006, "IN_Brass")
        box((x, .17, 1.86), (u - .008, .34, .66), "IN_Trim", .004, 1); box((x, .345, 1.86), (u - .012, .018, .64), "IN_Accent", .005, 1); box((x, .357, 1.86), (u - .12, .010, .52), "IN_Accent", .005, 1)
        rod((x - u*.18, .378, 1.58), (x + u*.18, .378, 1.58), .006, "IN_Brass")
    box((c, .31, .885), (l, .64, .04), "IN_Marble", .006); box((c, .006, 1.215), (l, .012, .62), "IN_Zellige", 0)
    sx = x0 + l*.28; box((sx, .32, .907), (.50, .38, .008), "IN_Steel", .003, 1); box((sx, .32, .909), (.44, .32, .008), "IN_Black", .003, 1)
    rod((sx, .09, .9), (sx, .09, 1.16), .012, "IN_Brass"); rod((sx, .09, 1.16), (sx, .27, 1.16), .012, "IN_Brass"); rod((sx, .27, 1.16), (sx, .27, 1.10), .012, "IN_Brass")
    hx = x0 + l*.72; box((hx, .32, .909), (.56, .46, .012), "IN_Black", .004, 1)
    for a in (-.13, .13):
        for b in (-.1, .1): lathe((hx + a, .32 + b, .914), [(.07, 0), (.07, .006), (.05, .006), (.05, .001), (.001, .001)], "IN_Steel", 20)
    lathe((hx - .13, .22, .922), [(.10, 0), (.12, .02), (.125, .05), (.115, .06), (.09, .10), (.045, .17), (.02, .20), (.026, .215), (.001, .235)], "IN_Terracotta", 28)     # tagine
    lathe((x0 + l*.5, .2, .905), [(.08, 0), (.13, .05), (.14, .07), (.13, .068), (.07, .012), (.001, .010)], "IN_Terracotta", 24)
    random.seed(4)
    for i in range(6): a = i*1.05; bm_c = (x0 + l*.5 + .05*math.cos(a)*(i > 0), .2 + .05*math.sin(a)*(i > 0), .96 + .02*(i == 0)); lathe((bm_c[0], bm_c[1], bm_c[2] - .03), [(.001, 0), (.024, .008), (.034, .03), (.024, .054), (.001, .062)], "IN_Orange", 14)
    done("Kitchen", ((c - (.35 if fridge else 0), .32, .5), (L, .66, 1.0))); col("COL", (c, .18, 1.86), (l, .36, .66))

def chair():
    for x in (-.19, .19):
        for y in (-.18, .18): rod((x*1.05, y*1.08, 0), (x*.9, y*.9, .45), .016, "IN_Wood")
        rod((x*.9, -.17, .44), (x*.95, -.235, .92), .015, "IN_Wood")
    cushion(0, 0, .47, .44, .43, .08, "IN_Textile2"); box((0, -.225, .80), (.38, .03, .20), "IN_Wood", .012, 2, Matrix.Rotation(math.radians(8), 4, "X"))

def dining(L, n):
    box((0, 0, .74), (L, .92, .04), "IN_Wood", .012)
    for x in (-1, 1):
        for y in (-1, 1): rod((x*(L/2 - .14), y*.36, 0), (x*(L/2 - .18), y*.33, .73), .03, "IN_Wood")
    lathe((0, 0, .76), [(.07, 0), (.14, .04), (.17, .075), (.16, .075), (.07, .012), (.001, .01)], "IN_Accent", 28)
    for i in range(5): a = i*1.26; lathe((.07*math.cos(a), .07*math.sin(a), .80), [(.001, 0), (.024, .008), (.034, .03), (.024, .054), (.001, .062)], "IN_Orange", 14)
    for i in range(n):
        for s in (-1, 1):
            x = -L/2 + L*(i + .5)/n
            lathe((x, s*.29, .76), [(.07, 0), (.12, .012), (.125, .016), (.07, .006), (.001, .006)], "IN_Linen", 24)
    done("Dining", ((0, 0, .38), (L, .92, .76)))
    for i in range(n):
        for s in (-1, 1):
            with at(-L/2 + L*(i + .5)/n, s*.68, 0 if s < 0 else 180): chair(); done("Chair", ((0, 0, .3), (.42, .42, .6)))

def lantern(z, r=.2, H=3):
    """Pierced brass pendant."""
    rod((0, 0, z + r*2.6), (0, 0, H), .006, "IN_Brass", 6); lathe((0, 0, H - .03), [(.05, 0), (.05, .03)], "IN_Brass", 16)
    lathe((0, 0, z), [(.001, -.05), (r*.15, 0), (r*.7, r*.35), (r*.72, r*.40)], "IN_Brass", 16); lathe((0, 0, z + r*1.7), [(r*.72, 0), (r*.7, r*.06), (r*.35, r*.5), (r*.10, r*.8), (.01, r*.95)], "IN_Brass", 16)
    for i in range(16):
        a, b = i*math.pi/8, (i + 1)*math.pi/8; p = lambda q, h, k: (r*k*math.cos(q), r*k*math.sin(q), z + h)
        for s, e in (((a, r*.4, .72), (b, r*1.05, 1)), ((b, r*.4, .72), (a, r*1.05, 1)), ((a, r*1.05, 1), (b, r*1.7, .72)), ((b, r*1.05, 1), (a, r*1.7, .72)), ((a, r*1.05, 1), (b, r*1.05, 1))): rod(p(*s), p(*e), .004, "IN_Brass", 5)
    lathe((0, 0, z + r*.55), [(.001, 0), (r*.3, r*.15), (r*.4, r*.5), (r*.3, r*.85), (.001, r)], "IN_Glow", 16)
    done("Lantern"); mark("L_lantern", (0, 0, z - .12))

def plant(h=1.5, n=16):
    lathe((0, 0, 0), [(.13, 0), (.19, .05), (.22, .24), (.21, .34), (.235, .35), (.235, .39), (.20, .39), (.19, .36), (.001, .36)], "IN_Terracotta", 28)
    random.seed(int(h*50) + n)
    for i in range(n):
        a = i*2.4; l = h*random.uniform(.55, .85); lean = random.uniform(.25, .75); w = random.uniform(.05, .08)
        def f(u, v, a=a, l=l, lean=lean, w=w):
            s = (u - .5)*2*w*math.sin(math.pi*min(1, .12 + v*.9))**.7; r = .05 + lean*l*v**1.7; z = .36 + l*(v - .45*lean*v**2.6)
            return V((r*math.cos(a) - s*math.sin(a), r*math.sin(a) + s*math.cos(a), z + abs(u - .5)*.05))
        sheet(f, 2, 9, "IN_Leaf")
    done("Plant", ((0, 0, .4), (.4, .4, .8)))

def wardrobe(w=1.8, h=2.2):
    box((0, .31, h/2), (w, .60, h), "IN_Wood", .008); n = round(w/.6)
    for i in range(n):
        x = -w/2 + w*(i + .5)/n; box((x, .62, h/2), (w/n - .012, .022, h - .12), "IN_Wood", .006)
        for z, ph in ((h*.28, h*.40), (h*.73, h*.38)): box((x, .636, z), (w/n - .14, .014, ph), "IN_Wood", .006)
        rod((x + w/n*.38, .66, h*.45), (x + w/n*.38, .66, h*.55), .007, "IN_Brass")
    box((0, .32, h + .03), (w + .06, .66, .06), "IN_Wood", .015); done("Wardrobe", ((0, .32, h/2), (w, .64, h)))

def sideboard(w=1.6, tv=True):
    box((0, .22, .36), (w, .40, .46), "IN_Wood", .01); n = round(w/.5)
    for i in range(n): x = -w/2 + w*(i + .5)/n; box((x, .428, .36), (w/n - .014, .018, .42), "IN_Wood", .006); lathe((x, .445, .35), [(.001, 0), (.012, .004), (.012, .014), (.001, .018)], "IN_Brass", 10)
    for x in (-1, 1): rod((x*(w/2 - .12), .12, 0), (x*(w/2 - .12), .12, .14), .016, "IN_Brass"); rod((x*(w/2 - .12), .34, 0), (x*(w/2 - .12), .34, .14), .016, "IN_Brass")
    if tv: box((0, .17, .62), (.34, .18, .02), "IN_Black", .004); box((0, .17, .66), (.05, .04, .08), "IN_Black", .004); box((0, .17, 1.03), (1.18, .035, .68), "IN_Black", .006); box((0, .189, 1.035), (1.15, .004, .64), "IN_Screen", 0)
    else:
        lathe((-w*.3, .2, .59), [(.06, 0), (.11, .08), (.12, .17), (.06, .28), (.045, .33), (.06, .35), (.05, .35), (.03, .30), (.001, .29)], "IN_Accent", 28); lathe((w*.3, .2, .59), [(.05, 0), (.08, .05), (.06, .14), (.03, .18), (.04, .2), (.001, .2)], "IN_Terracotta", 24)
    done("Sideboard", ((0, .22, .3), (w, .44, .6)))

def shelf(w=1.2, h=2.1):
    for s in (-1, 1): box((s*(w/2 - .015), .16, h/2), (.03, .32, h), "IN_Wood", .004, 1)
    box((0, .01, h/2), (w, .02, h), "IN_Wood", 0); random.seed(9)
    for k in range(6):
        z = .08 + k*(h - .1)/5; box((0, .16, z), (w - .04, .31, .028), "IN_Wood", .003, 1)
        if k == 5: break
        x = -w/2 + .05
        while x < w/2 - .12:
            if random.random() < .10: x += .16; continue
            t, bh = random.uniform(.02, .045), random.uniform(.19, .29); box((x + t/2, .17, z + .014 + bh/2), (t, .2, bh), random.choice(("IN_Textile", "IN_Textile2", "IN_Accent", "IN_Linen", "IN_Terracotta", "IN_Black")), .003, 1); x += t + .002
    done("Shelf", ((0, .17, h/2), (w, .34, h)))

def picture(w, h, z):
    for s in (-1, 1): box((s*w/2, .015, z), (.03, .03, h + .03), "IN_Brass", .004); box((0, .015, z + s*h/2), (w, .03, .03), "IN_Brass", .004)
    rect_uv((0, .012, z), w, h, "IN_Art", False); done("Picture")

# ------------------------------------------------------------ homes
def studio():
    W, D, H = 5.2, 7.2, 2.8; shell(W, D, H, "IN_FloorWood", [(-1.5, .95, 0, 2.1)], [(1.1, 1.5, .95, 2.25)])
    with at(-1.5, 0): door()
    with at(1.1, D, N): window(1.5, .95, 2.25)
    with at(1.15, 0): kitchen(2.7)
    with at(-1.5, D, N): bed(1.4)
    with at(-.42, D, N): nightstand()
    with at(W/2, 4.9, E_): banquette(2.3)
    with at(.95, 4.9): rug(1.7, 2.5); 
    with at(1.05, 4.9): tea_table(.38, .40)
    with at(-W/2, 3.3, W_): sideboard(1.5)
    with at(-W/2, 1.5, W_): picture(.7, .9, 1.55)
    with at(2.2, 6.75): plant(1.3, 14)
    with at(.3, 3.7): lantern(2.05, .16, H)

def flat():
    W, D, H = 10, 9, 2.9
    shell(W, D, H, "IN_FloorTile", [(1.2, .95, 0, 2.1)], [(2.6, 2.2, 1.15, 2.4)], [(6.3, 1.5, 1.15, 2.4)], [(7.5, 1.5, 1.0, 2.35)], 0)
    wall((-5, 5.5), (0, 5.5), H, [(4.1, .95, 0, 2.15)], .14); wall((0, 5.43), (0, 9), H, (), .14, "IN_Accent")
    with at(1.2, 0): door()
    with at(2.6, D, N): window(2.2, 1.15, 2.4)
    with at(5, 6.3, E_): window(1.5, 1.15, 2.4)
    with at(-5, 7.5, W_): window(1.5, 1.0, 2.35)
    with at(2.1, D, N): banquette(3.9)
    with at(5, 6.3, E_): banquette(3.6)
    with at(2.2, 6.6): rug(2.6, 3.4)
    with at(2.4, 6.7): tea_table(.5, .42)
    with at(2.3, 6.6): lantern(1.95, .22, H)
    with at(5, 2.4, E_): sideboard(1.9)
    with at(3.3, 0): shelf(1.3)
    with at(4.6, .5): plant(1.6)
    with at(-5, 2.7, W_): kitchen(4.4)
    with at(-2.2, 2.7, 90): dining(1.7, 2)
    with at(-2.2, 2.7): lantern(1.95, .16, H)
    with at(-2.0, 0): picture(1.3, .85, 1.6)
    with at(-2.9, D, N): bed(1.6)
    with at(-1.75, D, N): nightstand()
    with at(-4.05, D, N): nightstand()
    with at(-3.4, 5.57): wardrobe(2.4)
    with at(-2.7, 7.0): rug(2.4, 1.4)
    with at(-.07, 7.2, E_): picture(.9, 1.1, 1.6)
    with at(-2.4, 6.9): lantern(2.2, .13, H)

def house():
    W, D, H = 16, 13, 3.6
    shell(W, D, H, "IN_FloorTile", [(4.2, .95, 0, 2.1)], [(-6, 1.9, .9, 2.9), (-2.5, 1.9, .9, 2.9), (1, 1.9, .9, 2.9)], [(3.0, 1.8, .9, 2.8), (10.6, 1.8, .9, 2.8)], [(9.2, 2.4, 1.1, 2.9)], 1.0)
    wall((3, 7), (3, 13), H, (), .16); wall((3, 7), (8, 7), H, [(1.1, 1.0, 0, 2.2)], .16)
    arches(-7.75, 2.75, 5.2, H, 3)
    with at(4.2, 0): door()
    for x in (-6, -2.5, 1):
        with at(x, D, N): window(1.9, .9, 2.9)
    with at(8, 3, E_): window(1.8, .9, 2.8)
    with at(8, 10.6, E_): window(1.8, .9, 2.8)
    with at(-8, 9.2, W_): window(2.4, 1.1, 2.9)
    with at(-3.3, D, N): banquette(7.0)
    with at(-8, 9.3, W_): banquette(5.2)
    with at(-3.6, 9.6): rug(4.4, 3.2)
    with at(-4.4, 9.8): tea_table(.58, .42)
    with at(-2.4, 9.5): tea_table(.45, .42)
    with at(-3.4, 9.4): lantern(2.25, .34, H)
    with at(2.92, 9.6, E_): sideboard(2.2)
    with at(2.3, 12.4): plant(1.9, 20)
    with at(-7.4, 6.2): plant(1.7, 18)
    with at(-8, 2.5, W_): kitchen(4.6)
    with at(-3.4, 2.5): dining(2.6, 3)
    with at(-3.4, 2.5): lantern(2.1, .24, H)
    with at(-3.2, 0): picture(1.9, 1.1, 1.9)
    with at(1.2, 0): sideboard(1.8, False)
    with at(1.2, 0): picture(1.2, .9, 1.75)
    with at(6.6, 0): shelf(1.9, 2.3)
    with at(7.4, 6.3): plant(1.8, 18)
    with at(5.9, 3.6): rug(2.2, 3.0)
    with at(5.0, 3.4): lantern(2.3, .24, H)
    with at(6.92, 6.92, N): picture(1.1, .9, 1.8)
    with at(5.6, D, N): bed(1.9)
    with at(4.3, D, N): nightstand()
    with at(6.9, D, N): nightstand()
    with at(6.4, 7.08): wardrobe(2.6, 2.4)
    with at(5.5, 10.6): rug(3.2, 1.9)
    with at(5.5, 9.6): lantern(2.4, .2, H)

# ------------------------------------------------------------ textures
def save(name, rgb, linear=False):
    h, w = rgb.shape[:2]; im = bpy.data.images.new(name, w, h); a = np.ones((h, w, 4), np.float32); a[..., :3] = np.clip(rgb, 0, 1)
    if linear: im.colorspace_settings.name = "Non-Color"
    im.pixels.foreach_set(a.ravel()); im.filepath_raw = f"{TEX}/{name}.png"; im.file_format = "PNG"; im.save()

def normal(height, k):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1))*k; dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0))*k
    l = np.sqrt(dx*dx + dy*dy + 1); return np.stack((-dx/l*.5 + .5, -dy/l*.5 + .5, 1/l*.5 + .5), -1)

def noise(n, cells, seed):
    r = np.random.default_rng(seed); out = np.zeros((n, n))
    for o in range(4):
        c = cells*2**o; g = r.random((c, c)); t = np.arange(n)*c/n; i = t.astype(int); f = t - i; f = f*f*(3 - 2*f); j = (i + 1) % c
        a = g[np.ix_(i, i)]*(1 - f)[None, :] + g[np.ix_(i, j)]*f[None, :]; b = g[np.ix_(j, i)]*(1 - f)[None, :] + g[np.ix_(j, j)]*f[None, :]
        out += (a*(1 - f)[:, None] + b*f[:, None])*.5**o
    return (out - out.mean())/out.std()

def textures():
    n = 1024; y, x = np.mgrid[0:n, 0:n]/n
    hexc = lambda s: np.array([(int(s[i:i+2], 16)/255) for i in (0, 2, 4)])
    # zellige: eight-pointed stars and crosses, 4 x 4, white tiles coloured in Unity by nothing: real colours here
    k = 4; u, v = (x*k) % 1 - .5, (y*k) % 1 - .5; a, b = abs(u), abs(v)
    sq = np.maximum(a, b) - .30; di = (a + b)/math.sqrt(2) - .30; star = np.minimum(sq, di)
    inner = np.minimum(np.maximum(a, b) - .13, (a + b)/math.sqrt(2) - .13)
    cu, cv = .5 - a, .5 - b; cross = np.maximum(cu, cv) - .10
    r = np.random.default_rng(3); tid = (np.floor(x*k) + k*np.floor(y*k)).astype(int); shade = 1 + (r.random(k*k)[tid] - .5)*.16
    col_ = np.where((star < 0)[..., None], hexc("1f6f78"), hexc("efe9da")); col_ = np.where((inner < 0)[..., None], hexc("d9a441"), col_)
    col_ = np.where(((cross < 0) & (star > 0))[..., None], hexc("7b2f2a"), col_)
    edge = np.minimum(np.minimum(abs(star), abs(inner)), np.where(star > 0, abs(cross), 1)); edge = np.minimum(edge, np.minimum(cu, cv) + .02 * (cross > 0))
    g = np.clip(edge/.012, 0, 1); var = (1 + noise(n, 8, 5)*.035)*shade
    save("IN_Zellige", (col_*var[..., None])*g[..., None] + hexc("cfc8b8")*(1 - g[..., None])); save("IN_Zellige_N", normal(g*.5 + noise(n, 24, 6)*.02, 3), True)
    # planks: 8 across, 2 m x 2 m
    p = 8; row = np.floor(y*p).astype(int); off = r.random(p)[row]; sx = (x + off) % 1; seg = np.floor(sx*2).astype(int); pid = row*2 + seg
    tone = .86 + .28*r.random(p*2)[pid]; grain = noise(n, 4, 7); gx = grain
    fib = np.sin((y*p*9 + gx*.9 + pid*1.7)*6.28)*.045 + np.random.default_rng(1).normal(0, 1, (n, 1))*.02
    gap = np.minimum(np.minimum((y*p) % 1, 1 - (y*p) % 1)/p, np.minimum((sx*2) % 1, 1 - (sx*2) % 1)/2); g = np.clip(gap/.0022, 0, 1)
    save("IN_Planks", hexc("9a6a42")*(tone*(1 + fib + gx*.03))[..., None]*(.35 + .65*g)[..., None]); save("IN_Planks_N", normal(g*.6 + fib*.8, 2), True)
    # grain for the furniture
    w0 = noise(n, 3, 9); streak = np.random.default_rng(2).normal(0, 1, (n, 1)); streak = (streak + np.roll(streak, 1, 0))*.02
    f2 = np.sin((y*9 + w0*.5)*6.28)*.045 + np.take(streak[:, 0], (np.arange(n)[:, None] + (w0*9).astype(int)) % n) + noise(n, 32, 10)*.012; save("IN_Grain", np.repeat((.87 + f2)[..., None], 3, 2))
    # marble-like floor tiles, 60 cm, 2 x 2
    q = 2; tu, tv = (x*q) % 1, (y*q) % 1; m = noise(n, 3, 11); vein = np.exp(-(abs(np.sin((x*2 + y*2 + m*.35)*3.14159*1))/.05))*.16
    d = np.minimum(np.minimum(tu, 1 - tu), np.minimum(tv, 1 - tv)); g = np.clip(d/.006, 0, 1); corner = (np.minimum(tu, 1 - tu) + np.minimum(tv, 1 - tv)) < .15
    c0 = hexc("e6ddcc")*(1 + m*.02 - vein)[..., None]; c0 = np.where(corner[..., None], hexc("4a3a34")*(1 + m*.05)[..., None], c0)
    save("IN_Tiles", c0*(.55 + .45*g)[..., None]); save("IN_Tiles_N", normal(g, 1.5), True)
    save("IN_Marble", hexc("ece7df")*(1 + m*.02 - vein*1.6)[..., None])
    # weave, for every cloth (grey, tinted by the material) with a woven stripe
    w1 = (np.sin(x*6.28*128) * np.sin(y*6.28*128))*.06; st = ((np.floor(x*16) % 8 == 0) | (np.floor(x*16) % 8 == 2))*.16
    save("IN_Weave", np.repeat((.86 + w1 + noise(n, 64, 12)*.03 - st)[..., None], 3, 2)); save("IN_Weave_N", normal(w1*6, 1.2), True)
    save("IN_Linen", np.repeat((.90 + w1 + noise(n, 6, 13)*.02)[..., None], 3, 2))
    # kilim
    h = 1024; yy, xx = np.mgrid[0:h, 0:h]/h; xx = abs(xx - .5)*2; yy = abs(yy - .5)*2
    red, cream, navy, gold, rust = (hexc(c) for c in ("8e2a22", "e8dcc0", "22324a", "c98f35", "b5542c"))
    step = lambda t, s: np.floor(t*s)/s
    c = np.broadcast_to(red, (h, h, 3)).copy(); dm = step(xx, 24) + step(yy, 32)*1.0
    for lim, cc in ((.92, navy), (.80, gold), (.74, red), (.52, cream), (.44, rust), (.30, navy), (.16, gold)): c = np.where((dm < lim)[..., None], cc, c)
    zz = abs(((yy*12) % 1) - .5)*.16; b0 = xx > .80; c = np.where(b0[..., None], navy, c); c = np.where((b0 & (abs(xx - .9 - zz + .04) < .022))[..., None], cream, c)
    zz = abs(((xx*9) % 1) - .5)*.16; b1 = yy > .86; c = np.where(b1[..., None], navy, c); c = np.where((b1 & (abs(yy - .93 - zz + .04) < .018))[..., None], gold, c)
    for e in (.80, .97): c = np.where((abs(xx - e) < .008)[..., None], gold, c)
    for e in (.86, .975): c = np.where((abs(yy - e) < .006)[..., None], cream, c)
    th = 1 + np.sin(np.mgrid[0:h, 0:h][0]*3.14159/2.5)*.07 + noise(h, 48, 14)*.035; save("IN_Rug", c*th[..., None])
    # painting: a white town under a low sun, above the sea
    s = .5; yy, xx = np.mgrid[0:768, 0:1024]; yy = yy/768; xx = xx/1024; im = hexc("f0b678")*(1 - yy)[..., None] + hexc("4f7ea3")*yy[..., None]
    im = np.where((np.hypot((xx - .68)*1.33, yy - .62) < .085)[..., None], hexc("fff0c4"), im); im = np.where((yy < .46)[..., None], hexc("2c6f8c") + (np.sin(yy*260 + np.sin(xx*30)*2)*.03)[..., None], im)
    rr = np.random.default_rng(8)
    for i in range(70):
        x0, bw = rr.random()*1.05 - .05, .05 + rr.random()*.07; top = .47 - i*.0055 + rr.random()*.07; lit = .80 + rr.random()*.2
        q = (xx > x0) & (xx < x0 + bw) & (yy < top); im = np.where(q[..., None], hexc("f6ead6")*lit*(1 - .25*(xx > x0 + bw*.7))[..., None], im)
        for wx in (.25, .5): d = (abs(xx - x0 - bw*wx) < .006) & (abs(yy - top + .04) < .012); im = np.where(d[..., None], hexc("2f5a73"), im)
    nn = noise(1024, 40, 15)[:768]; save("IN_Art", im*(1 + nn*.04)[..., None])

textures()
for name, fn in (("Studio", studio), ("Flat", flat), ("House", house)):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    objects = []; parts = []; counter = 0; T = Matrix.Identity(4); fn()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{name}.fbx", use_selection=True, object_types={"MESH", "EMPTY"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False)
    tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in objects if o.type == "MESH")
    print("INTERIOR", name, "objects", len(objects), "tris", tris, "mats", len({m.name for o in objects if o.type == "MESH" for m in o.data.materials}))
