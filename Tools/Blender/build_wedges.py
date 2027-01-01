"""
GTA CASABLANCA - two faceted supercars, original and unbranded (no badge, no maker's name):
  Lynx   red and black, Y-shaped lamps, flat deck wing          Vortex  bare-metal grey, red edging, tall wing, fin on the spine
Inside an open Blender (its MCP):  OUT = "<folder>"; PREVIEW = "<folder>"; __file__ = "<this file>"; exec(open(__file__).read())
or headless:  blender --background --factory-startup --python build_wedges.py -- <out_dir> [preview_dir]
Front towards -Y, origin on the ground, slot 0 = VEH_Paint. The surface and the shapes cut into it come from supercar_kit.py.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import importlib, supercar_kit; importlib.reload(supercar_kit)
from supercar_kit import IDX, kit, pchip, smooth, area, line

if "--" in sys.argv: _a = sys.argv[sys.argv.index("--") + 1:]; OUT, PREVIEW = _a[0], (_a[1] if len(_a) > 1 else "")

# y, floor, then x,z of: sill, side crease, shoulder, foot of the glass, edge of the roof; height at the centre
LYNX = [
    (-2.30, .12, .86,.15, .93,.28, .84,.45, .50,.470, .25,.480, .485), (-2.00, .10, .95,.13, .99,.36, .93,.62, .56,.545, .30,.555, .560),
    (-1.70, .10, .99,.13, 1.02,.46, .97,.745, .62,.610, .34,.620, .628), (-1.36, .10, .99,.13, 1.03,.50, .97,.805, .68,.732, .38,.722, .726),
    (-1.00, .10, .95,.13, .98,.50, .92,.790, .71,.775, .45,.800, .812), (-0.60, .10, .91,.13, .93,.49, .87,.805, .75,.835, .54,.945, .970),
    (-0.20, .10, .91,.13, .91,.47, .86,.830, .76,.875, .58,1.055, 1.085), (0.15, .10, .92,.13, .92,.47, .87,.860, .76,.905, .57,1.090, 1.130),
    (0.50, .10, .95,.13, .96,.49, .91,.890, .77,.930, .53,1.080, 1.125), (0.85, .10, .99,.14, 1.01,.53, .96,.915, .78,.950, .46,1.040, 1.085),
    (1.36, .11, 1.01,.17, 1.04,.57, .99,.930, .76,.950, .38,.985, 1.015), (1.80, .14, 1.00,.24, 1.02,.61, .96,.910, .72,.935, .34,.945, .965), (2.18, .24, .96,.38, .98,.65, .91,.870, .68,.895, .32,.910, .918)]
VORTEX = [
    (-2.30, .11, .88,.14, .95,.26, .86,.42, .46,.440, .20,.470, .480), (-2.00, .09, .97,.12, 1.01,.36, .95,.63, .56,.510, .28,.550, .570),
    (-1.70, .09, 1.00,.12, 1.04,.46, .99,.765, .63,.575, .33,.625, .645), (-1.36, .09, 1.00,.12, 1.045,.50, .98,.825, .68,.732, .38,.722, .738),
    (-1.00, .09, .95,.12, .98,.48, .92,.800, .72,.755, .45,.795, .810), (-0.60, .09, .89,.12, .91,.45, .86,.805, .75,.830, .53,.935, .960),
    (-0.20, .09, .89,.12, .90,.44, .85,.825, .76,.868, .56,1.045, 1.075), (0.15, .09, .91,.12, .91,.44, .86,.855, .75,.898, .55,1.080, 1.125),
    (0.50, .09, .95,.12, .95,.47, .91,.890, .76,.920, .49,1.070, 1.120), (0.85, .09, .99,.13, 1.01,.53, .97,.920, .76,.935, .41,1.025, 1.080),
    (1.36, .10, 1.02,.16, 1.05,.59, 1.00,.945, .72,.925, .32,.960, 1.005), (1.80, .13, 1.01,.24, 1.03,.63, .97,.920, .68,.895, .28,.905, .940), (2.18, .27, .97,.40, .99,.67, .90,.860, .62,.840, .26,.850, .875)]
SPAN = [4, 2, 5, 5, 3, 5, 6]

def skinrows(st, sweep, point):
    ys = [s[0] for s in st]; cols = [[s[k] for s in st] for k in range(1, 13)]
    def section(y):
        c = [pchip(ys, col, y) for col in cols]; p = [(0, c[0]), (c[1] * .86, c[0]), (c[1], c[2]), (c[3], c[4]), (c[5], c[6]), (c[7], c[8]), (c[9], c[10]), (0, c[11])]; out = [p[0]]
        for a, b, n in zip(p, p[1:], SPAN): out += [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(1, n + 1)]      # flat facets
        return out
    bend = lambda x, y: y + (sweep * abs(x) ** point) * (1 - smooth(-2.45, -1.75, y)) - .10 * x * x * smooth(1.6, 2.2, y)
    def ring(y, k=1.0, zc=.33, q=None): q = k if q is None else q; return [V((x * q, bend(x * q, y), zc + (z - zc) * k)) for x, z in section(min(max(y, ys[0]), ys[-1]))]
    rows = [ring(y, k, .33, q) for y, k, q in ((-2.362, .03, .30), (-2.360, .35, .97), (-2.345, .72, .985))]; y = ys[0]
    while y < ys[-1] - 1e-6: rows.append(ring(y)); y += .073
    rows.append(ring(ys[-1])); rows += [ring(y, k, .60, q) for y, k, q in ((2.235, .93, .97), (2.245, .5, .96), (2.247, .03, .30))]
    return rows, bend, (lambda y: pchip(ys, cols[11], y))

side = lambda poly, x=.5: (lambda p: min(area((p.y, p.z), poly), p.x - x))
nose = lambda poly: (lambda p: min(area((p.x, p.z), poly), -1.80 - p.y))
tail = lambda poly: (lambda p: min(area((p.x, p.z), poly), p.y - 1.9))
above = lambda poly, z: (lambda p: min(area((p.x, p.y), poly), p.z - z))

def body(c, rows, wheels, black):
    c.surface(rows)
    for (ay, R, w, tr), grow, x in zip(wheels, (1.08, 1.14), (.72, .47)): c.arch(ay, R, grow, x)      # the front wells stop short of the low bonnet
    c.cut(black)
    for g in c.bm.faces:
        if g.material_index == IDX["Black"]: continue
        p = g.calc_center_median(); g.material_index = IDX["Black"] if p.z < .125 else IDX["Gloss"] if black(p) > 0 else IDX["Paint"]

def mirrors(c, x, y, z, mat):
    sec = lambda x, k: [(x, y - .075 * k, z - .030 * k), (x, y - .045 * k, z + .050 * k), (x, y + .055 * k, z + .052 * k), (x, y + .065 * k, z - .040 * k)]
    c.blade([sec(x - .05, .75), sec(x + .05, 1.0), sec(x + .135, .62)], mat, True); c.box((x + .035, y + .064, z + .004), (.13, .010, .065), "Glass", .003, mirror=True)
    c.prism([(y - .03, z - .11), (y + .05, z - .11), (y + .03, z - .02), (y - .01, z - .02)], x - .07, .02, "Gloss", True, .5)

def lynx():
    c = kit("Lynx", (.62, .03, .01), 17); W = [(-1.36, .345, .26, .875), (1.36, .365, .34, .84)]
    rows, bend, top = skinrows(LYNX, .30, 1.9)
    black = lambda p: max(above([(0, -2.6), (.26, -2.6), (.33, -2.0), (.66, -1.04), (.70, -.95), (.70, -.85), (0, -.85)], .34)(p), min(p.y + 1.0, p.z - .893 - .06 * p.y, 1.30 - p.y, .80 - p.x), min(.44 - p.x, p.y - 1.1, p.z - .6), min(.200 + .05 * p.y - p.z, p.y + 1.1, 1.1 - p.y))
    body(c, rows, W, black); P = lambda s, m, sink=0.0, rim=.006, only=("Paint", "Gloss", "Glass"): c.paint(s, m, sink, rim, only)
    P(lambda p: min(p.y + 1.00 - .30 * p.x ** 2, -.14 + .20 * p.x - p.y, .700 - .26 * (p.y + 1.0) - p.x, p.z - .74), "Glass", .006)
    P(side([(-.72, .850), (.02, .912), (.60, .948), (.70, .975), (.46, 1.040), (.10, 1.055), (-.22, 1.020)], .52), "Glass", .010, .008)
    P(side([(.46, .40), (.62, .70), (.74, .840), (1.00, .850), (.97, .64), (.80, .35)], .6), "Black", .09, .014)            # the big intake behind the door
    P(nose([(.34, .385), (.50, .440), (.70, .515), (.895, .590), (.955, .50), (.90, .37), (.78, .285), (.60, .345)]), "Gloss", .012, .008)
    P(nose([(.40, .150), (.80, .150), (.92, .235), (.74, .262), (.54, .315), (.38, .330)]), "Black", .07, .012); P(nose([(-.1, .165), (.33, .165), (.31, .345), (-.1, .355)]), "Black", .05, .010)
    P(tail([(-.1, .40), (.62, .40), (.86, .56), (.90, .76), (-.1, .80)]), "Black", .045, .012)
    P(above([(-.1, .92), (.30, .92), (.24, 1.75), (-.1, 1.75)], .8), "Black", .014, .01); c.close()
    for w in W: c.wheel(*w, metal="Gloss", spokes=5, fork=.33, caliper="Accent")
    R = c.ribbon
    for pts in ([(.435, .412), (.665, .425)], [(.665, .425), (.880, .545)], [(.665, .425), (.800, .322)]): R(pts, .020, "Lamp", lift=.016)     # the Y of the lamps
    for i in range(3): x = .70 + i * .055; z = .487 + i * .024; c.box((x, c.hit(x, z) - .002, z), (.032, .02, .026), "Lamp", .006, (0, 0, .5), True)
    R([(-.66, .815), (-.72, .55), (-.64, .27), (.30, .235), (.47, .41)], .009, "Black", "side", .002); R([(-.92, .60), (-.30, .47), (.42, .385)], .012, "Gloss", "side", .002)
    R([(-.98, .195), (.96, .255)], .014, "Accent", "side", .004)
    for z, m in ((.245, "Gloss"), (.285, "Gloss")): c.box((0, c.hit(.05, z) - .004, z), (.60, .010, .010), m, .002)
    for x in (.50, .62, .74): c.prism([(c.hit(x, .22) - .01, .155), (c.hit(x, .22) + .05, .155), (c.hit(x, .22) + .05, .29), (c.hit(x, .22) + .01, .29)], x, .014, "Gloss", True)
    rows = []                            # splitter with raised corners
    for i in range(27): x = -.94 + i * .9400 / 13; y = bend(abs(x), -2.30) - .12; up = .075 * max(0, abs(x) - .80) / .14; rows.append(((x, y, .095 + up), (x, y, .118 + up), (x, y + .30, .125 + up), (x, y + .30, .095 + up)))
    c.blade(rows, "Gloss"); c.prism([(-1.00, .105), (.98, .105), (.98, .20), (.60, .155), (-.90, .135)], .975, .07, "Gloss", True)
    mirrors(c, .90, -.55, .960, "Gloss")
    for i in range(6): y = 1.02 + i * .125; c.prism([(y, top(y) - .012), (y + .10, top(y + .1) + .020), (y + .11, top(y + .11) + .008), (y + .02, top(y) - .03)], 0, .50 - i * .018, "Gloss")
    for pts in ([(.50, .71), (.66, .69)], [(.66, .69), (.86, .755)], [(.66, .69), (.80, .585)]): R(pts, .022, "RedLamp", "rear", .035)
    yb = 2.247
    for x in (-.13, .13):                # two six-sided exhausts, set high
        M = Matrix.Translation((x, yb + .01, .665)) @ Matrix.Rotation(math.pi / 2, 4, "Z"); c.lathe([(.080, -.06), (.088, .03), (.072, .032), (.064, -.04)], "Gloss", M, 6); c.lathe([(.07, -.02), (.07, -.04)], "Black", M, 6, True)
    c.box((0, yb - .030, .50), (.46, .02, .10), "Plate", .003); c.blade([((x, yb - .36, .15), (x, yb - .36, .18), (x, yb + .05, .31), (x, yb + .05, .285)) for x in (-.72, .72)], "Gloss")
    for i in range(-3, 4): c.prism([(yb - .32, .10), (yb + .05, .19), (yb + .05, .40), (yb - .32, .19)], i * .19, .014, "Gloss")
    w = []                               # wing: wide in the middle, tips swept forward and up
    for x in (-.93, -.70, -.35, 0, .35, .70, .93): u = .05 * max(0, abs(x) - .6) / .33; f = -.05 * abs(x); w.append(((x, 2.00 + f, 1.125 + u), (x, 2.02 + f, 1.150 + u), (x, 2.29 + f, 1.172 + u), (x, 2.29 + f, 1.158 + u)))
    c.blade(w, "Gloss"); c.prism([(1.98, .88), (2.12, .88), (2.22, 1.15), (2.08, 1.14)], .46, .022, "Gloss", True)
    return c.finish(OUT, PREVIEW)

def vortex():
    c = kit("Vortex", (.30, .31, .33), 17); W = [(-1.36, .345, .26, .885), (1.36, .37, .35, .845)]
    rows, bend, top = skinrows(VORTEX, .36, 1.7)
    black = lambda p: max(min(p.y + .30, .30 + .1 * p.y - p.x, p.z - .8, .9 - p.y), min(p.z - .20, .33 - p.x + .02 * p.y, p.y - .9), min(.215 + .06 * p.y - p.z, p.y + 1.1, 1.1 - p.y))
    body(c, rows, W, black); P = lambda s, m, sink=0.0, rim=.006, only=("Paint", "Gloss", "Glass"): c.paint(s, m, sink, rim, only)
    P(lambda p: min(p.y + 1.00 - .30 * p.x ** 2, -.14 + .20 * p.x - p.y, .700 - .26 * (p.y + 1.0) - p.x, p.z - .74), "Glass", .006)
    P(side([(-.72, .845), (.02, .905), (.50, .935), (.60, .965), (.40, 1.035), (.10, 1.045), (-.22, 1.010)], .52), "Glass", .010, .008)
    P(side([(.40, .33), (.60, .62), (.66, .840), (.96, .860), (.98, .76), (.90, .60), (.84, .26)], .6), "Black", .10, .014)
    P(above([(.36, -1.78), (.50, -1.66), (.63, -1.12), (.53, -1.06)], .5), "Black", .035, .010)                                # slots in the bonnet
    P(side([(-.93, .26), (-.90, .60), (-.78, .66), (-.84, .22)], .6), "Black", .05, .010)                                 # air out of the front wheel
    P(nose([(.725, .285), (.820, .300), (.925, .560), (.900, .640), (.825, .555)]), "Gloss", .012, .008)
    P(nose([(.13, .165), (.66, .165), (.745, .305), (.52, .335), (.40, .400), (.10, .345)]), "Black", .08, .012); P(nose([(.78, .150), (.97, .150), (1.0, .250), (.86, .262)]), "Black", .05, .010)
    P(tail([(-.1, .42), (.70, .42), (.90, .60), (.86, .76), (-.1, .79)]), "Black", .05, .012); c.close()
    for w in W: c.wheel(*w, metal="Gloss", spokes=8, fork=.10, band="Accent", caliper="Accent")
    R = c.ribbon
    R([(.765, .318), (.868, .560)], .018, "Lamp", lift=.016); R([(.868, .560), (.905, .615)], .018, "Lamp", lift=.016)
    for i in range(3): x = .822 + i * .026; z = .375 + i * .065; c.box((x, c.hit(x, z) - .002, z), (.030, .02, .036), "Lamp", .006, (0, 0, .6), True)
    R([(-.66, .815), (-.72, .55), (-.64, .27), (.26, .225), (.43, .38)], .009, "Black", "side", .002); R([(-.76, .52), (-.20, .42), (.40, .31)], .012, "Gloss", "side", .002)
    R([(.06, -2.15), (.16, -1.6), (.34, -1.02)], .010, "Black", "top", .002)
    c.prism([(c.hit(.40, .24) + .005, .17), (c.hit(.40, .24) + .14, .17), (c.hit(.40, .24) + .14, .39), (c.hit(.40, .24) + .03, .39)], .40, .03, "Gloss", True, .25)
    c.box((0, c.hit(.25, .255) + .02, .255), (.80, .02, .016), "Gloss", .003)
    def apron(z0, z1, out, mat, lift=0.0):   # splitter; the same again, thinner, makes the red edge
        r = []
        for i in range(27): x = -.98 + i * .98 / 13; y = bend(abs(x), -2.30) - out; up = .11 * max(0, abs(x) - .78) / .20; r.append(((x, y, z0 + up), (x, y, z1 + up), (x, y + .32, z1 + .010 + up), (x, y + .32, z0 + up)))
        c.blade(r, mat)
    apron(.088, .112, .135, "Gloss"); apron(.080, .088, .140, "Accent")
    c.prism([(-1.00, .095), (.98, .095), (.98, .25), (.66, .165), (-.84, .125)], .985, .08, "Gloss", True); c.prism([(-1.00, .086), (.98, .086), (.98, .095), (-1.00, .095)], .990, .085, "Accent", True)
    c.prism([(-2.12, .17), (-1.86, .15), (-1.82, .36), (-1.93, .32)], .985, .018, "Gloss", True)                             # small fins at the corners
    mirrors(c, .90, -.55, .950, "Paint")
    ys = [.35 + i * .185 for i in range(11)]; c.prism([(y, top(y) - .03) for y in ys] + [(2.20, 1.10), (2.02, 1.13), (1.20, 1.165), (.55, 1.172)], 0, .016, "Gloss")      # fin along the spine
    for i in range(5):
        y = 1.02 + i * .17; z = top(y)
        c.prism([(y, z - .035), (y + .13, z - .005), (y + .14, z - .020), (y + .02, z - .055)], .17, .24, "Gloss", True)
    for pts in ([(.44, .70), (.66, .715), (.84, .655)], [(.66, .715), (.74, .600)]): R(pts, .020, "RedLamp", "rear", .040)
    yb = 2.247
    for x in (-.095, .095):
        for z in (.50, .625): M = Matrix.Translation((x, yb + .005, z)) @ Matrix.Rotation(math.pi / 2, 4, "Z"); c.lathe([(.052, -.06), (.056, .03), (.045, .032), (.042, -.04)], "Gloss", M, 16); c.lathe([(.046, -.02), (.046, -.04)], "Black", M, 16, True)
    c.box((0, yb - .035, .385), (.46, .02, .10), "Plate", .003); c.blade([((x, yb - .40, .14), (x, yb - .40, .17), (x, yb + .10, .30), (x, yb + .10, .275)) for x in (-.80, .80)], "Gloss"); c.blade([((x, yb + .098, .268), (x, yb + .098, .276), (x, yb + .108, .276), (x, yb + .108, .268)) for x in (-.80, .80)], "Accent")
    for i in range(-3, 4): c.prism([(yb - .34, .095), (yb + .10, .17), (yb + .10, .42), (yb - .34, .19)], i * .215, .014, "Gloss")
    w = []
    for x in (-.96, -.50, 0, .50, .96): f = -.06 * abs(x); w.append(((x, 1.98 + f, 1.150), (x, 2.00 + f, 1.178), (x, 2.33 + f, 1.212), (x, 2.33 + f, 1.196)))
    c.blade(w, "Paint"); c.prism([(1.84, 1.06), (2.26, 1.10), (2.32, 1.24), (1.90, 1.20)], .965, .016, "Gloss", True); c.prism([(1.84, 1.052), (2.26, 1.092), (2.26, 1.100), (1.84, 1.060)], .965, .020, "Accent", True)
    c.prism([(1.78, .87), (2.06, .84), (2.22, 1.17), (2.04, 1.16)], .50, .024, "Gloss", True)
    return c.finish(OUT, PREVIEW)

INFO = [lynx(), vortex()]
