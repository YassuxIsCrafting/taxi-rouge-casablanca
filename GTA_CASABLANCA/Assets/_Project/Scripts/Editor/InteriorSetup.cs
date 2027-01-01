using System.Collections.Generic;
using System.IO;
using GTA.City;
using GTA.Core;
using GTA.Missions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.Editor
{
    /// <summary>GTA/Setup/Home Interiors: the six homes' insides, from the three plans of Tools/Blender/build_interiors.py and a colour scheme each.</summary>
    public static class InteriorSetup
    {
        const string Dir = ProjectSetup.Root + "/Art/Props/Interiors", MatDir = Dir + "/Materials", PrefabDir = ProjectSetup.Root + "/Prefabs/Interiors";

        // home, plan, walls, main cloth, second cloth, painted wood and ceramics, floor tint
        static readonly (string id, string plan, string wall, string cloth, string cloth2, string accent, string floor)[] Homes =
        {
            ("studio", "Studio", "E9DFCB", "B4552D", "D9A441", "5F7F6B", "FFFFFF"),
            ("appart", "Flat", "E6DCC8", "2F6B6F", "C9772F", "3E6E78", "FFFFFF"),
            ("grand-appart", "Flat", "E9E0D2", "7A2A2E", "C9A35A", "6B2F33", "F2E4CC"),
            ("penthouse", "House", "DCDDDC", "3A4657", "A9793F", "2C3A4C", "D9DEE4"),
            ("villa", "House", "EFE6D5", "1F5F63", "D08A3A", "24636B", "FFFFFF"),
            ("grande-villa", "House", "F0E4D0", "8A2B34", "C99A3F", "2E4F86", "F6E7D0"),
        };

        [MenuItem("GTA/Setup/Home Interiors")]
        public static string Build()
        {
            Directory.CreateDirectory(MatDir); Directory.CreateDirectory(PrefabDir);
            foreach (var f in Directory.GetFiles(Dir + "/Textures", "*.png")) ImportTexture(f.Replace('\\', '/'));
            foreach (var plan in new[] { "Studio", "Flat", "House" })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath($"{Dir}/{plan}.fbx");
                mi.bakeAxisConversion = true; mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.isReadable = false;
                mi.importTangents = ModelImporterTangents.CalculateMikk; mi.SaveAndReimport();
            }
            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(GTA.Editor.City.CitySetup.ConfigPath);
            cfg.interiors = System.Array.ConvertAll(Homes, h => Prefab(h));
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            return $"Interiors built: {cfg.interiors.Length}";
        }

        static GameObject Prefab((string id, string plan, string wall, string cloth, string cloth2, string accent, string floor) h)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{h.plan}.fbx"));
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Home_" + h.id;
            var home = go.AddComponent<HomeInterior>(); home.id = h.id;
            var lamps = new List<Light>(); var windows = new List<Light>(); var curtains = new List<Renderer>(); var shades = new List<Renderer>();
            int solid = LayerMask.NameToLayer(GameLayers.Building);
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t == go.transform) continue;
                if (t.name.StartsWith("CO"))                                        // COW: walls, also stop the camera; COL: furniture
                {
                    var box = t.gameObject.AddComponent<BoxCollider>();             // fits itself to the mesh
                    if (t.name.StartsWith("COW")) t.gameObject.layer = solid;
                    Object.DestroyImmediate(t.GetComponent<MeshRenderer>()); Object.DestroyImmediate(t.GetComponent<MeshFilter>());
                }
                else if (t.name.StartsWith("MK_"))
                {
                    if (t.name.StartsWith("MK_Door")) home.door = t;
                    else if (t.name.StartsWith("MK_Bed")) home.bed = t;
                    else if (t.name.StartsWith("MK_L_lantern")) lamps.Add(Lamp(t, new Color(1f, 0.74f, 0.46f), h.plan == "House" ? 9f : 6f, h.plan == "House" ? 9f : 6.5f));
                    else if (t.name.StartsWith("MK_L_lamp")) lamps.Add(Lamp(t, new Color(1f, 0.66f, 0.36f), 1.2f, 3f));
                    else windows.Add(Lamp(t, new Color(1f, 0.94f, 0.84f), h.plan == "House" ? 4.5f : 6f, h.plan == "House" ? 9f : 7f));
                }
                else if (t.TryGetComponent(out MeshRenderer r))
                {
                    r.gameObject.layer = 0; r.lightProbeUsage = LightProbeUsage.Off; r.shadowCastingMode = ShadowCastingMode.Off;
                    r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, m => Mat(m.name, h));
                    if (t.name.StartsWith("Window")) curtains.Add(r);
                    if (t.name.StartsWith("Nightstand")) shades.Add(r);
                }
            }
            home.lamps = lamps.ToArray(); home.windows = windows.ToArray(); home.curtains = curtains.ToArray(); home.shades = shades.ToArray();
            if (home.door == null || home.bed == null) throw new System.Exception(h.plan + ".fbx: no door or bed marker");
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Home_{h.id}.prefab"); Object.DestroyImmediate(go);
            return prefab;
        }

        static Light Lamp(Transform t, Color c, float power, float range)
        {
            var l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = power; l.range = range; l.shadows = LightShadows.None;
            return l;
        }

        static void ImportTexture(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
            bool normal = path.EndsWith("_N.png");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !normal;
            ti.maxTextureSize = 1024; ti.anisoLevel = 4; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
        }

        static Color Hex(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c; }

        /// <summary>Base colour, texture, metres per repeat, smoothness, metallic, emission. What depends on the home gets its own copy.</summary>
        static Material Mat(string name, (string id, string plan, string wall, string cloth, string cloth2, string accent, string floor) h)
        {
            (Color c, string tex, float metres, float smooth, float metal, bool own) = name switch
            {
                "IN_Wall" => (Hex(h.wall), "IN_Linen", 1.5f, .12f, 0f, true),
                "IN_Textile" => (Hex(h.cloth), "IN_Weave", .8f, .08f, 0f, true),
                "IN_Textile2" => (Hex(h.cloth2), "IN_Weave", .6f, .08f, 0f, true),
                "IN_Accent" => (Hex(h.accent), "IN_Linen", 1f, .45f, 0f, true),
                "IN_FloorTile" => (Hex(h.floor), "IN_Tiles", 1.2f, .74f, 0f, true),
                "IN_FloorWood" => (Hex(h.floor), "IN_Planks", 2f, .48f, 0f, true),
                "IN_Zellige" => (Color.white, "IN_Zellige", .6f, .78f, 0f, false),
                "IN_Wood" => (Hex("8A5A38"), "IN_Grain", 1f, .46f, 0f, false),
                "IN_Trim" => (Hex("EFEAE0"), "IN_Linen", 2f, .42f, 0f, false),
                "IN_Ceiling" => (Hex("F1ECE3"), "IN_Linen", 2f, .08f, 0f, false),
                "IN_Marble" => (Color.white, "IN_Marble", 1.2f, .80f, 0f, false),
                "IN_Linen" => (Hex("EDE6D8"), "IN_Linen", .8f, .08f, 0f, false),
                "IN_Curtain" => (Hex("F2EBDD"), "IN_Linen", 1f, .05f, 0f, false),
                "IN_Shade" => (Hex("EAD9B8"), "IN_Linen", .5f, .05f, 0f, false),
                "IN_Glow" => (Hex("FFE2B0"), null, 1f, .2f, 0f, false),
                "IN_Brass" => (Hex("C79A4B"), null, 1f, .74f, 1f, false),
                "IN_Steel" => (Hex("B9BDC0"), null, 1f, .70f, .9f, false),
                "IN_Black" => (Hex("191919"), null, 1f, .55f, 0f, false),
                "IN_Screen" => (Hex("08090B"), null, 1f, .93f, 0f, false),
                "IN_Terracotta" => (Hex("B5623C"), "IN_Linen", .5f, .22f, 0f, false),
                "IN_Orange" => (Hex("E07B1E"), null, 1f, .4f, 0f, false),
                "IN_Leaf" => (Hex("3F6B34"), "IN_Linen", .3f, .42f, 0f, false),
                "IN_Rug" => (Color.white, "IN_Rug", 1f, .05f, 0f, false),
                "IN_Art" => (Color.white, "IN_Art", 1f, .25f, 0f, false),
                _ => throw new System.Exception("Interior: unknown material " + name),
            };
            var path = $"{MatDir}/{name}{(own ? "_" + h.id : "")}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{tex}.png"));
            m.SetTextureScale("_BaseMap", Vector2.one / metres);
            var bump = tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{tex}_N.png");
            m.SetTexture("_BumpMap", bump); if (bump != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            if (name is "IN_Curtain" or "IN_Shade" or "IN_Glow")
            {
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", new Color(1f, .70f, .38f) * 2.5f);
            }
            if (name == "IN_Leaf") m.SetFloat("_Cull", 0f);
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }
    }
}
