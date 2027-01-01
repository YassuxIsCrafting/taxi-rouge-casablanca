"""
GTA CASABLANCA - Hyper: a two-tone mid-engined hypercar, original and unbranded (no badge, no maker's name).
Run inside an open Blender (through its MCP):  OUT = "<folder>"; PREVIEW = "<folder>"; __file__ = "<this file>"; exec(open(__file__).read())
or headless:  blender --background --factory-startup --python build_hyper.py -- <out_dir> [preview_dir]
Works in a scene of its own, and leaves the rest of the open file alone. Front towards -Y, origin on the ground, slot 0 = VEH_Paint.

The body is one smooth surface (sections joined by splines). Everything drawn on it (glass, the big chrome arc of the side, the two colours, grille,
lamps, wheel arches) is a shape given by a distance function: the surface is cut exactly along its outline, then the faces inside take its material.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import importlib, supercar_kit; importlib.reload(supercar_kit)
from supercar_kit import IDX, kit, pchip, smooth, spline, segdist, line, area

if "--" in sys.argv: _a = sys.argv[sys.argv.index("--") + 1:]; OUT, PREVIEW = _a[0], (_a[1] if len(_a) > 1 else "")
WHEELS = [(-1.37, .345, .28, .855), (1.34, .36, .33, .85)]      # y, radius, width, track

# y, floor | half section, from the sill to the middle of the roof: x,z pairs, last one = height at the centre
ST = [
    (-2.20, .13, .84,.17, .90,.40, .80,.585, .55,.630, .30,.650, .658), (-1.85, .11, .93,.15, .98,.42, .88,.715, .62,.720, .33,.742, .755),
    (-1.37, .11, .96,.15, 1.01,.50, .90,.840, .66,.808, .35,.832, .848), (-0.95, .11, .95,.15, .99,.50, .90,.860, .70,.862, .38,.890, .900),
    (-0.72, .11, .94,.15, .97,.50, .89,.868, .73,.893, .42,.920, .930), (-0.35, .11, .93,.15, .95,.50, .88,.875, .76,.925, .58,1.050, 1.090),
    (0.00, .11, .92,.15, .94,.50, .875,.880, .77,.935, .61,1.130, 1.180), (0.35, .11, .92,.15, .94,.50, .88,.888, .775,.942, .60,1.155, 1.210),
    (0.75, .11, .94,.15, .97,.50, .91,.902, .78,.952, .57,1.140, 1.198), (1.05, .11, .97,.15, 1.00,.52, .94,.920, .77,.958, .52,1.100, 1.165),
    (1.34, .12, .98,.17, 1.02,.55, .95,.932, .75,.958, .46,1.050, 1.110), (1.75, .15, .97,.22, 1.01,.58, .93,.925, .70,.940, .42,.980, 1.010),
    (2.12, .22, .93,.30, .97,.60, .88,.880, .66,.895, .40,.912, .920)]
FRONT = [(-2.245, .965), (-2.272, .86), (-2.285, .62), (-2.290, .32), (-2.291, .03)]      # the nose closes: y, size of the section around its middle
REAR = [(2.190, .96), (2.225, .86), (2.240, .60), (2.245, .30), (2.246, .03)]

YS = [s[0] for s in ST]; COLS = [[s[k] for s in ST] for k in range(1, 13)]
SPAN = [3, 3, 8, 8, 5, 8, 4, 5]
def section(y):
    c = [pchip(YS, col, y) for col in COLS]
    p = [(0, c[0]), (c[1] * .84, c[0]), (c[1], c[2]), (c[3], c[4]), (c[5], c[6]), (c[7], c[8]), (c[9], c[10]), (c[9] * .5, c[11] - (c[11] - c[10]) * .25), (0, c[11])]
    out = [p[0]]; q = [(-p[1][0], p[1][1])] + p + [(-p[-2][0], p[-2][1])]
    for i in range(1, len(p)):
        a, b, e, f = q[i - 1], q[i], q[i + 1], q[i + 2]; n = SPAN[i - 1]
        ta = [(e[k] - a[k]) * .5 for k in (0, 1)]; tb = [(f[k] - b[k]) * .5 for k in (0, 1)]
        L = math.dist(b, e); sa, sb = (min(1, L / max(math.hypot(*t), 1e-6)) for t in (ta, tb))      # no overshoot on short spans
        if i <= 2: sa = sb = 0; ta = tb = (0, 0)
        for s in range(1, n + 1):
            t = s / n; h1, h2, h3, h4 = 2*t**3 - 3*t*t + 1, t**3 - 2*t*t + t, 3*t*t - 2*t**3, t**3 - t*t
            if i <= 2: out.append(tuple(b[k] + (e[k] - b[k]) * t for k in (0, 1)))
            else: out.append(tuple(h1 * b[k] + h2 * ta[k] * sa + h3 * e[k] + h4 * tb[k] * sb for k in (0, 1)))
    return [(max(x, 0), z) for x, z in out]
def bend(x, y): return y + .40 * x * x * (1 - smooth(-2.25, -1.25, y)) - .13 * x * x * smooth(1.6, 2.2, y)       # nose and tail rounded, seen from above

# ---- shapes (positive inside); p is a point of the right half
ARC = spline([(-.97, .185), (-.45, .195), (0, .235), (.42, .33), (.78, .50), (.965, .70), (.99, .86), (.90, 1.00), (.66, 1.100), (.30, 1.140), (-.06, 1.105), (-.34, 1.018), (-.56, .922)])
BLUE = ARC + [(-.74, 1.6), (-3, 1.6), (-3, .205), (-.97, .185)]
SIDEGLASS = spline([(-.50, .935), (.10, .948), (.62, .962), (.80, .985), (.72, 1.035), (.52, 1.080), (.28, 1.104), (.0, 1.082), (-.25, 1.020), (-.50, .935)])
SCOOP = spline([(.50, .405), (.72, .52), (.895, .69), (.935, .84), (.885, .935), (.79, .925), (.765, .80), (.70, .64), (.50, .405)])
GRILLE = spline([(.0, .155), (.10, .158), (.150, .19), (.185, .30), (.198, .41), (.175, .52), (.115, .595), (.0, .625)])
GRILLE = GRILLE + [(-x, z) for x, z in GRILLE[::-1]]
INTAKE = spline([(.265, .27), (.30, .228), (.52, .228), (.74, .238), (.79, .285), (.75, .345), (.52, .352), (.32, .352), (.265, .27)], 4)
LAMP = spline([(.47, .515), (.49, .482), (.64, .480), (.82, .498), (.90, .545), (.885, .592), (.74, .588), (.58, .570), (.49, .552), (.47, .515)], 4)
DOOR = spline([(-.60, .885), (-.66, .72), (-.64, .50), (-.52, .30), (-.44, .225)])
DOORPANEL = DOOR + [(1.5, .225), (1.5, .885)]
front = lambda p: -1.45 - p.y
S = {
    "blue": lambda p: area((p.y, p.z), BLUE),
    "arc": lambda p: min(.0135 - line((p.y, p.z), ARC), p.x - .50),
    "sideglass": lambda p: min(area((p.y, p.z), SIDEGLASS), p.x - .52),
    "pillar": lambda p: min(.022 - abs(p.y - .50), p.x - .52),
    "scoop": lambda p: min(area((p.y, p.z), SCOOP), p.x - .6),
    "screen": lambda p: min(p.y + .735 - .34 * p.x ** 2, -.12 + .22 * p.x ** 2 - p.y, .705 - .30 * (p.y + .72) - p.x, p.z - .85),
    "engine": lambda p: min(p.y - .80, 1.62 - p.y, .30 - .07 * (p.y - .8) - p.x, p.z - .9),
    "door": lambda p: min(.0042 - line((p.y, p.z), DOOR), p.x - .6),
    "grille": lambda p: min(area((p.x, p.z), GRILLE), front(p)),
    "ring": lambda p: min(.0125 - abs(area((p.x, p.z), GRILLE) + .012), front(p)),
    "intake": lambda p: min(area((p.x, p.z), INTAKE), front(p)),
    "lamp": lambda p: min(area((p.x, p.z), LAMP), front(p)),
    "lip": lambda p: min(.008 - abs(p.z - .207), front(p), p.x - .22),
    "redbar": lambda p: min(.013 - abs(p.z - .775), p.y - 1.9),
    "rearpanel": lambda p: min(.155 - abs(p.z - .59), .80 - p.x, p.y - 1.9),
}
EDGES = {      # a thin band has no point of the surface inside it: its two edges are cut one after the other
    "arc": [lambda p: area((p.y, p.z), BLUE) - .013, lambda p: area((p.y, p.z), BLUE) + .013],
    "door": [lambda p: area((p.y, p.z), DOORPANEL) - .004, lambda p: area((p.y, p.z), DOORPANEL) + .004],
    "ring": [lambda p: min(area((p.x, p.z), GRILLE), front(p)), lambda p: min(area((p.x, p.z), GRILLE) + .024, front(p))],
    "lip": [lambda p: min(p.z - .200, front(p)), lambda p: min(p.z - .214, front(p))],
    "redbar": [lambda p: min(p.z - .762, p.y - 1.9), lambda p: min(p.z - .788, p.y - 1.9)],
    "pillar": [lambda p: min(p.y - .478, p.x - .52), lambda p: min(p.y - .522, p.x - .52)],
}

def run():
    c = kit("Hyper", (.02, .27, .80))
    rows, y = [], -2.20
    def ring(y, k=1.0, zc=.38):
        return [V((x * k, bend(x * k, y), zc + (z - zc) * k)) for x, z in section(min(max(y, -2.20), 2.12))]
    for y0, k in FRONT[::-1]: rows.append(ring(y0, k))
    while y < 2.12 - 1e-6: rows.append(ring(y)); y += .0665
    rows.append(ring(2.12))
    for y0, k in REAR: rows.append(ring(y0, k, .58))
    c.surface(rows)
    for (ay, R, w, tr), grow, x in zip(WHEELS, (1.14, 1.13), (.48, .46)): c.arch(ay, R, grow, x)
    c.cut(S["blue"])
    for g in c.bm.faces:
        if g.material_index == IDX["Black"]: continue
        p = g.calc_center_median(); g.material_index = IDX["Black"] if p.z < .135 else IDX["Paint"] if S["blue"](p) > 0 else IDX["Gloss"]
    def paint(name, mat, sink=0.0, rim=.006, only=None): c.paint(S[name], mat, sink, rim, only, EDGES.get(name))
    paint("screen", "Glass", .006); paint("sideglass", "Glass", .008); paint("pillar", "Gloss", only=["Glass"]); paint("engine", "Black", .012)
    paint("scoop", "Black", .05, .012); paint("arc", "Silver"); paint("door", "Black", only=["Paint"])
    paint("intake", "Black", .05, .010); paint("lamp", "Black", .022, .006); paint("lip", "Silver"); paint("grille", "Black", .035, .004); paint("ring", "Silver")
    paint("rearpanel", "Black", .03, .01); paint("redbar", "RedLamp"); c.close()
    for w in WHEELS: c.wheel(*w)
    for k in range(4):
        x, z = .535 + k * .088, .522 + k * .009; c.box((x, c.hit(x, z) - .002, z), (.066, .022, .040), "Lamp", .010, (0, 0, .35 + k * .05), True)
    for k in range(-4, 5):               # grille: fine upright bars
        x = k * .036; top = .60 - abs(k) * .016; c.box((x, c.hit(x + .004, .40) - .003, (top + .185) / 2), (.005, .008, top - .185), "Gloss", 0)
    for z in (.30, .40, .50): c.box((0, c.hit(.05, z) - .003, z), (.30, .007, .005), "Gloss", 0)
    for z in (.265, .295, .325):
        for x in (.36, .46, .56, .66): c.box((x, c.hit(x, z) - .002, z), (.104, .007, .005), "Gloss", 0, (0, 0, .36 * x / .5), True)
    rows = []                            # splitter: one blade following the nose
    for i in range(25): x = -.90 + i * .075; y = bend(abs(x), -2.20) - .11; rows.append(((x, y, .100), (x, y, .118), (x, y + .30, .128), (x, y + .30, .100)))
    c.blade(rows, "Gloss")
    c.box((.955, -.02, .135), (.07, 1.75, .035), "Gloss", .012, (0, 0, -.012), True); c.box((.985, .70, .16), (.035, .42, .07), "Gloss", .012, (.16, 0, 0), True)
    c.box((.775, -.40, .955), (.17, .035, .022), "Gloss", .008, (0, .25, 0), True)
    for s in (1, -1):                    # mirrors
        for mat, sc, dz in (("Gloss", (.100, .062, .052), 0), ("Silver", (.097, .060, .012), -.036)):
            b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=16, v_segments=8, radius=1); c.solid(b, mat, Matrix.Translation((s * .925, -.42, .995 + dz)) @ Matrix.Rotation(-.15 * s, 4, "Z") @ Matrix.Diagonal((*sc, 1)))
        c.box((s * .925, -.372, .995), (.14, .012, .065), "Glass", .005, (0, 0, -.15 * s))
    c.box((.955, .50, .775), (.022, .12, .022), "Paint", .008, mirror=True)
    for i in range(7): c.box((0, 1.0 + i * .09, pchip(YS, COLS[11], 1.0 + i * .09) + .004), (.46 - i * .02, .020, .016), "Gloss", .004, (.35, 0, 0))       # louvres
    wz = 1.075                           # wing, low over the tail
    c.box((0, 2.02, wz), (1.62, .27, .026), "Gloss", .011, (.10, 0, 0)); c.box((.80, 2.02, wz - .012), (.022, .29, .065), "Gloss", .008, (.10, 0, 0), True); c.box((.42, 2.00, .99), (.024, .13, .17), "Black", .006, (.15, 0, 0), True)
    y1 = 2.246
    for x in (-.10, .10): c.lathe([(.062, -.05), (.070, .03), (.060, .032), (.052, -.03)], "Silver", Matrix.Translation((x, y1 + .0, .37)) @ Matrix.Rotation(math.pi / 2, 4, "Z"), 20); c.lathe([(.056, -.02), (.056, -.04)], "Black", Matrix.Translation((x, y1, .37)) @ Matrix.Rotation(math.pi / 2, 4, "Z"), 20, True)
    c.box((0, y1 - .03, .60), (.46, .022, .10), "Plate", .003); c.box((0, y1 - .12, .225), (1.20, .30, .03), "Gloss", .01, (.25, 0, 0))
    for k in range(-3, 4): c.box((k * .17, y1 - .10, .225), (.014, .26, .12), "Black", .003)

    return c.finish(OUT, PREVIEW)
INFO = run()
