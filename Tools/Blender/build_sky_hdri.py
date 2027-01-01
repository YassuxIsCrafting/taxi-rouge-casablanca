"""Day-night HDRI series: blender -b --factory-startup -P build_sky_hdri.py -- <output folder>

Renders Blender's physical sky (Rayleigh, Mie, ozone, multiple scattering) as 360 degree HDR panoramas, one per height of the sun.
Under the horizon a full moon faces the sun: moonlight goes through the same air, so its sky is the same model, dimmed and cooler.
Writes SkyCycle.exr (panoramas stacked, first key at the top; the sun's azimuth is the middle column) and SkyCycle.json: for each
key the direct light of the sun and the moon measured on their rendered discs, and a small copy of the panorama from which the game
computes the ambient light. Unit: what a white wall facing the light shows (irradiance / pi), exposure included.
"""
import bpy, json, math, os, sys
import numpy as np

OUT = sys.argv[sys.argv.index("--") + 1]
W, H, LW, LH = 512, 256, 32, 16
#        sun height, daylight, moonlight (light on the ground and, for a third, on a wall facing it, after the eye has adapted)
KEYS = [(-62, 0, .24), (-30, 0, .24), (-14, .012, .225), (-9, .05, .15), (-6, .11, .08), (-4, .17, .025), (-2, .25, 0), (0, .45, 0),
        (2, .85, 0), (5, 1.45, 0), (10, 2.15, 0), (20, 2.6, 0), (35, 2.75, 0), (62, 2.8, 0)]
MOON_TINT = np.array([0.62, 0.80, 1.25])
GROUND = np.array([0.34, 0.30, 0.25])       # what the streets send back up

sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.use_denoising = False; sc.cycles.device = 'CPU'
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
world = bpy.data.worlds.new("Sky"); sc.world = world; world.use_nodes = True
nt = world.node_tree; nt.nodes.clear()
sky = nt.nodes.new("ShaderNodeTexSky"); bg = nt.nodes.new("ShaderNodeBackground"); out = nt.nodes.new("ShaderNodeOutputWorld")
nt.links.new(sky.outputs[0], bg.inputs[0]); nt.links.new(bg.outputs[0], out.inputs[0])
sky.sky_type = 'MULTIPLE_SCATTERING'; sky.altitude = 20; sky.air_density = 1.0; sky.aerosol_density = 1.6; sky.ozone_density = 1.4
cam = bpy.data.cameras.new("C"); co = bpy.data.objects.new("C", cam); sc.collection.objects.link(co); sc.camera = co
sc.render.image_settings.file_format = 'OPEN_EXR'; sc.render.image_settings.color_depth = '32'
sc.view_settings.view_transform = 'Raw'
TMP = os.path.join(OUT, "_tmp.exr")


def shoot(w, h):
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    sc.render.filepath = TMP; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(TMP); im.colorspace_settings.name = 'Non-Color'
    a = np.array(im.pixels[:], dtype=np.float64).reshape(h, w, 4)[:, :, :3]; bpy.data.images.remove(im); os.remove(TMP)
    return a                                 # rows from the bottom up


v = (np.arange(H) + .5) / H; LAT = (v - .5) * math.pi
SOLID = np.repeat((np.cos(LAT) * (math.pi / H) * (2 * math.pi / W))[:, None], W, 1)
UP = np.repeat(np.maximum(np.sin(LAT), 0)[:, None], W, 1)


def panorama(elev):
    """Sky alone, light source in the middle column."""
    cam.type = 'PANO'; cam.panorama_type = 'EQUIRECTANGULAR'; co.rotation_euler = (math.pi / 2, 0, 0)
    sky.sun_disc = False; sky.sun_elevation = math.radians(elev); sky.sun_rotation = 0.0     # rotation 0 = +Y, where the camera looks
    p = shoot(W, H)
    p[:H // 2] = 0
    p = (p + p[:, ::-1]) / 2                 # the sky is symmetric: halves the noise, no seam
    return p


def disc(elev):
    """Direct light: the rendered disc's radiance times its solid angle, / pi."""
    if elev < -.8: return np.zeros(3)
    cam.type = 'PERSP'; cam.angle = math.radians(1.2); co.rotation_euler = (math.pi / 2 + math.radians(elev), 0, 0)
    n = 64
    sky.sun_disc = True; sky.sun_intensity = 1.0; a = shoot(n, n); sky.sun_disc = False; b = shoot(n, n)
    return np.maximum(a - b, 0).sum((0, 1)) * (math.radians(1.2) / n) ** 2 / math.pi


def light(elev, target, tint=1.0):
    if target <= 0: return np.zeros((H, W, 3)), np.zeros(3)
    p, d = panorama(elev) * tint, disc(elev) * tint
    ground = (p * (SOLID * UP)[:, :, None]).sum((0, 1)) / math.pi + d * (max(math.sin(math.radians(elev)), 0) + .35 * math.cos(math.radians(elev)))
    k = target / ground.dot([.2126, .7152, .0722])
    p = p * k
    if elev < 0 or np.ndim(tint):                  # in the dark the eye sees less colour
        g = p.dot([.2126, .7152, .0722])[:, :, None]; s = .5 if np.ndim(tint) else 1 - .5 * min(-elev / 4, 1); p = g + (p - g) * s
    p = p / (1 + p.max(2, keepdims=True) / 14)      # the glow round a low sun: bright, short of whiting out the screen
    return p, d * k


stack, meta = [], []
for elev, day, night in KEYS:
    p, sun = light(elev, day)
    m, moon = light(-elev, night, MOON_TINT) if night > 0 else (np.zeros((H, W, 3)), np.zeros(3))
    p = p + np.roll(m, W // 2, 1)
    horizon = p[H // 2 + 2]                   # just above the horizon
    on = (p * (SOLID * UP)[:, :, None]).sum((0, 1)) / math.pi + sun * max(math.sin(math.radians(elev)), 0) + moon * max(math.sin(math.radians(-elev)), 0)
    for y in range(H // 2 + 2):               # below the horizon: haze, then the lit ground
        t = min(max(-LAT[y] / math.radians(14), 0), 1); t = t * t * (3 - 2 * t)
        p[y] = horizon * (1 - t) + on * GROUND * t
    stack.append(p)
    low = (p * SOLID[:, :, None]).reshape(LH, H // LH, W // LW * 0 + LW, W // LW, 3).sum((1, 3)) / SOLID.reshape(LH, H // LH, LW, W // LW).sum((1, 3))[:, :, None]
    fog = p[H // 2 + 2:H // 2 + 12].mean((0, 1))
    meta.append(dict(elevation=elev, sun=[round(x, 5) for x in sun], moon=[round(x, 5) for x in moon], horizon=[round(x, 5) for x in fog], sky=[float(f"{x:.4g}") for x in low.reshape(-1)]))
    print(f"KEY {elev:4d} sun {np.round(sun, 3)} moon {np.round(moon, 3)} zenith {np.round(p[-1, 0], 4)} horizon {np.round(fog, 4)} sunward {np.round(p[H // 2 + 6, W // 2], 3)} max {p.max():.2f}")

full = np.concatenate(stack[::-1], 0)         # image rows go bottom up: first key ends at the top
img = bpy.data.images.new("SkyCycle", W, H * len(KEYS), alpha=False, float_buffer=True); img.colorspace_settings.name = 'Non-Color'
img.pixels.foreach_set(np.dstack([full, np.ones(full.shape[:2])]).astype(np.float32).ravel())
img.filepath_raw = os.path.join(OUT, "SkyCycle.exr"); img.file_format = 'OPEN_EXR'
sc.render.image_settings.color_depth = '16'; sc.render.image_settings.exr_codec = 'ZIP'; sc.render.image_settings.color_mode = 'RGB'
img.save_render(img.filepath_raw, scene=sc)
json.dump(dict(width=LW, height=LH, keys=meta), open(os.path.join(OUT, "SkyCycle.json"), "w"), separators=(",", ":"))
g = np.clip(full, 0, None); g = (g * 1.3 / (1 + g * 1.3)) ** (1 / 2.2)
pv = bpy.data.images.new("pv", W, H * len(KEYS)); pv.colorspace_settings.name = 'Non-Color'; pv.pixels.foreach_set(np.dstack([g, np.ones(g.shape[:2])]).astype(np.float32).ravel())
if "--preview" in sys.argv: pv.filepath_raw = sys.argv[sys.argv.index("--preview") + 1]; pv.file_format = 'PNG'; pv.save()
print("SKY DONE")
