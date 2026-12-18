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

        [Header("Props (index = PropKind)")]
        public PropAsset[] props = new PropAsset[8];

        [Serializable] public sealed class StyleMaterials { public FacadeStyle style; public Material[] tints; }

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
