using System;
using UnityEngine;

namespace GTA.City
{
    /// <summary>Everything the runtime city builder needs: seed, sector size, materials, prop meshes. Built by GTA/City/Build City.</summary>
    [CreateAssetMenu(menuName = "GTA/City/City Config", fileName = "CityConfig")]
    public sealed class CityConfig : ScriptableObject
    {
        public int seed = CityLayoutGenerator.DefaultSeed;
        public float sectorSize = 500f;

        [Header("Ground")]
        public Material asphalt, sidewalk, concrete, kerb, grass, cobbles, sand, plaza, docks, marking, roof, wall, water, skyline, distantGround, distantRoad;

        [Header("Facades (one material per tint, per style)")]
        public StyleMaterials[] facades = new StyleMaterials[4];

        [Header("Vehicles")]
        [Tooltip("Drivable taxi spawned for every parked-taxi spot (falls back to the static prop when empty).")]
        public GameObject taxiPrefab;
        [Tooltip("Models of the traffic and of the parked cars (empty: taxis only). Built by GTA/Vehicles/Build Civilian Cars.")]
        public CarModel[] cars = new CarModel[0];

        [Header("Homes")]
        [Tooltip("Insides of the homes for sale (Home_<id>). Built by GTA/Setup/Home Interiors.")] public GameObject[] interiors = new GameObject[0];

        [Header("Props (index = PropKind)")]
        [Tooltip("Open sky seen from the street, drawn by CityOcclusionBaker for this seed.")]
        public Texture2D skyMap;
        public PropAsset[] props = new PropAsset[8];

        [Serializable] public sealed class StyleMaterials { public FacadeStyle style; public Material[] tints; }

        [Serializable]
        public sealed class CarModel
        {
            public GameObject prefab;
            public float weight = 1f;
            public bool parks = true;
            [Tooltip("Driven by the traffic (race cars only park).")] public bool traffic = true;
            [Tooltip("Narrowest road (half width, m) this model drives on.")] public float minRoadHalf;
            [Tooltip("Colours, put in material slot 0. Empty = keep the prefab's materials.")] public Material[] paints;
        }

        /// <summary>Weighted random model; null when nothing fits (road too narrow) or the list is empty.</summary>
        public CarModel PickCar(System.Random rng, bool parked, float roadHalf = float.MaxValue)
        {
            float total = 0f;
            foreach (var c in cars) if (Fits(c)) total += c.weight;
            float t = (float)rng.NextDouble() * total;
            CarModel last = null;
            foreach (var c in cars)
            {
                if (!Fits(c)) continue;
                last = c; t -= c.weight;
                if (t <= 0f) break;
            }
            return last;
            bool Fits(CarModel c) => c.prefab != null && (parked ? c.parks : c.traffic) && c.minRoadHalf <= roadHalf;
        }

        /// <summary>Instantiates the model in one of its colours (taxi when model is null).</summary>
        public GameObject SpawnCar(CarModel model, System.Random rng, Vector3 pos, Quaternion rot, Transform parent)
        {
            var go = UnityEngine.Object.Instantiate(model != null ? model.prefab : taxiPrefab, pos, rot, parent);
            if (model == null || model.paints == null || model.paints.Length == 0) return go;
            var mr = go.GetComponentInChildren<MeshRenderer>();
            var mats = mr.sharedMaterials;
            mats[0] = model.paints[rng.Next(model.paints.Length)];
            mr.sharedMaterials = mats;
            return go;
        }

        [Serializable]
        public sealed class PropAsset
        {
            public PropKind kind;
            public Mesh mesh;
            public Material[] materials;
            [Tooltip("Collision boxes in prop space (centre, size). Empty = no collision.")] public Bounds[] colliders;
        }

        public Material Facade(FacadeStyle s, int tint)
        {
            var set = facades[(int)s];
            return set.tints[Mathf.Abs(tint) % set.tints.Length];
        }

        public Material Ground(GroundKind k) => k switch
        {
            GroundKind.Sidewalk => sidewalk,
            GroundKind.Grass => grass,
            GroundKind.Cobbles => cobbles,
            GroundKind.Sand => sand,
            GroundKind.Plaza => plaza,
            GroundKind.Docks => docks,
            _ => concrete,
        };
    }
}
