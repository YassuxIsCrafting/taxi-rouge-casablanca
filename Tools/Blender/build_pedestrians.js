// Builds the pedestrian variants with build_protagonist.py (same rig, same clips), lighter and without the palm logo.
//   node Tools/Blender/build_pedestrians.js [preview_dir]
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
];
V.forEach((v, i) => {
  const variant = {
    palm: false, curls: v.curls, decimate: 0.35,
    colors: {
      Hoodie: v.top, HoodieDk: dk(v.top, 0.85), Rib: dk(v.top, 0.7), Drawstring: dk(v.top, 0.5),
      Pants: v.pants, PantsDk: dk(v.pants, 0.75), Skin: v.skin, Stubble: dk(v.skin, 0.55),
      Hair: v.hair, HairCurl: dk(v.hair, 1.6), HairFade: dk(v.skin, 0.45),
    },
  };
  const args = ["--background", "--factory-startup", "--python", path.join(__dirname, "build_protagonist.py"), "--",
    path.join(out, `Ped_${i}.fbx`), path.join(tmp, `Ped_${i}.blend`)];
  if (preview && i < 6) args.push(path.join(preview, `ped_${i}`));
  const log = execFileSync(BLENDER, args, { env: { ...process.env, GTA_VARIANT: JSON.stringify(variant) }, encoding: "utf8", maxBuffer: 1 << 26 });
  const done = log.split("\n").find(l => l.startsWith("PROTAGONIST_DONE"));
  console.log(`Ped_${i}: ${done || "FAILED\n" + log.slice(-1500)}`);
});
