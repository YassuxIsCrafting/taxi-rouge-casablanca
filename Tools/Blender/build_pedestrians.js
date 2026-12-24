// Builds the pedestrian variants with build_protagonist.py (same rig, same clips), lighter and without the palm logo.
//   node Tools/Blender/build_pedestrians.js [preview_dir] [index ...]
const { execFileSync } = require("child_process");
const path = require("path");
const BLENDER = process.env.BLENDER || "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe";
const root = path.resolve(__dirname, "../..");
const out = path.join(root, "GTA_CASABLANCA/Assets/_Project/Art/Characters/Pedestrians");
const tmp = path.join(require("os").tmpdir(), "gta_peds");
const preview = process.argv[2] || "";
const dk = (c, k = 0.7) => c.map(x => +(x * k).toFixed(3));
const skin = { light: [0.68, 0.48, 0.36], medium: [0.56, 0.37, 0.27], brown: [0.42, 0.27, 0.18], dark: [0.26, 0.16, 0.11] };
const V = [
  { top: [0.05, 0.09, 0.20], pants: [0.12, 0.17, 0.30], skin: skin.medium, hair: [0.03, 0.025, 0.02], curls: 0 },
  { top: [0.55, 0.47, 0.36], pants: [0.18, 0.20, 0.12], skin: skin.brown, hair: [0.04, 0.03, 0.02], curls: 120 },
  { top: [0.30, 0.31, 0.33], pants: [0.04, 0.04, 0.045], skin: skin.light, hair: [0.05, 0.035, 0.025], curls: 0 },
  { top: [0.32, 0.05, 0.07], pants: [0.12, 0.17, 0.30], skin: skin.dark, hair: [0.02, 0.02, 0.02], curls: 0 },
  { top: [0.80, 0.80, 0.78], pants: [0.55, 0.47, 0.34], skin: skin.medium, hair: [0.12, 0.07, 0.04], curls: 0 },
  { top: [0.10, 0.25, 0.16], pants: [0.25, 0.25, 0.26], skin: skin.brown, hair: [0.03, 0.025, 0.02], curls: 200 },
  // women
  { female: true, dress: "abaya", scarf: true, top: [0.045, 0.045, 0.055], pants: [0.05, 0.05, 0.06], skin: skin.medium, hair: [0.04, 0.03, 0.025], cloth: [0.42, 0.30, 0.24], lips: [0.48, 0.20, 0.18] },
  { female: true, dress: "djellaba", scarf: true, top: [0.36, 0.09, 0.22], pants: [0.10, 0.08, 0.10], skin: skin.light, hair: [0.04, 0.03, 0.025], cloth: [0.70, 0.62, 0.52], lips: [0.50, 0.20, 0.20], trim: [0.78, 0.62, 0.28] },
  { female: true, scarf: true, top: [0.16, 0.34, 0.40], pants: [0.12, 0.17, 0.30], skin: skin.brown, hair: [0.04, 0.03, 0.025], cloth: [0.75, 0.72, 0.68], lips: [0.40, 0.18, 0.16] },
  { female: true, long_hair: true, sleeves: "short", top: [0.78, 0.36, 0.20], pants: [0.16, 0.22, 0.38], skin: skin.light, hair: [0.07, 0.035, 0.02], lips: [0.52, 0.18, 0.18] },
  { female: true, long_hair: true, top: [0.80, 0.78, 0.72], pants: [0.05, 0.05, 0.06], skin: skin.medium, hair: [0.02, 0.017, 0.015], lips: [0.48, 0.18, 0.17] },
  // men: djellabas (one elderly), T-shirt
  { dress: "djellaba", cap: true, beard: [0.62, 0.61, 0.58], top: [0.58, 0.50, 0.38], pants: [0.30, 0.28, 0.24], skin: skin.medium, hair: [0.60, 0.59, 0.56], trim: [0.30, 0.22, 0.14] },
  { dress: "djellaba", top: [0.13, 0.17, 0.24], pants: [0.08, 0.08, 0.09], skin: skin.brown, hair: [0.03, 0.025, 0.02], trim: [0.60, 0.58, 0.52] },
  { sleeves: "short", hood: false, plain: true, top: [0.06, 0.28, 0.46], pants: [0.46, 0.40, 0.30], skin: skin.brown, hair: [0.03, 0.025, 0.02], curls: 160 },
];
const only = process.argv.slice(3).map(Number);
V.forEach((v, i) => {
  if (only.length && !only.includes(i)) return;
  const robe = !!v.dress;
  const variant = {
    palm: false, curls: v.curls || 0, decimate: 0.35, female: v.female, dress: v.dress, scarf: v.scarf, long_hair: v.long_hair, cap: v.cap,
    sleeves: v.sleeves || "long", beard: !!v.beard, stubble: !v.female, plain: !!(v.plain || v.female || robe),
    hood: v.hood !== undefined ? v.hood : !v.female,
    colors: {
      Hoodie: v.top, HoodieDk: dk(v.top, 0.85), Rib: dk(v.top, 0.7), Drawstring: v.trim || dk(v.top, 0.5), TShirt: v.female ? v.top : [0.88, 0.88, 0.86],
      Pants: v.pants, PantsDk: dk(v.pants, 0.75), Skin: v.skin, Stubble: v.beard || dk(v.skin, 0.55), Lips: v.lips || dk(v.skin, 0.75),
      Hair: v.hair, HairCurl: dk(v.hair, 1.6), HairFade: v.cloth || dk(v.skin, 0.45),
    },
  };
  const args = ["--background", "--factory-startup", "--python", path.join(__dirname, "build_protagonist.py"), "--",
    path.join(out, `Ped_${i}.fbx`), path.join(tmp, `Ped_${i}.blend`)];
  if (preview) args.push(path.join(preview, `ped_${i}`));
  const log = execFileSync(BLENDER, args, { env: { ...process.env, GTA_VARIANT: JSON.stringify(variant) }, encoding: "utf8", maxBuffer: 1 << 26 });
  const done = log.split("\n").find(l => l.startsWith("PROTAGONIST_DONE"));
  console.log(`Ped_${i}: ${done || "FAILED\n" + log.slice(-1500)}`);
});
