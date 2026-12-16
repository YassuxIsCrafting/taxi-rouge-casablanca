using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTA.World
{
    /// <summary>Static description of one 2 km map sector (generated from gen-map's scene_manifest.json).</summary>
    [Serializable]
    public class SectorInfo
    {
        public int col;
        public int row;
        [Tooltip("Min corner (x = east, y = north) in metres.")] public Vector2 boundsMin;
        [Tooltip("Max corner (x = east, y = north) in metres.")] public Vector2 boundsMax;
        [Tooltip("True once the tile has been imported into Unity and has a sector scene.")] public bool imported;
        [Tooltip("Addressables key of the sector scene.")] public string sceneAddress;
        [Tooltip("Asset path of the sector scene (Editor reference).")] public string scenePath;
        public int buildings;
        public int roads;
        public int trees;
        [Tooltip("Scene name override (empty = Sector_Xc_Yr).")] public string sceneName;

        public string Id => $"X{col}_Y{row}";
        public string SceneName => string.IsNullOrEmpty(sceneName) ? $"Sector_{Id}" : sceneName;
        public Vector2 Center => (boundsMin + boundsMax) * 0.5f;

        /// <summary>Planar distance from a world position to this sector's rectangle (0 when inside).</summary>
        public float DistanceTo(Vector3 worldPosition)
        {
            float dx = Mathf.Max(boundsMin.x - worldPosition.x, 0f, worldPosition.x - boundsMax.x);
            float dz = Mathf.Max(boundsMin.y - worldPosition.z, 0f, worldPosition.z - boundsMax.y);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>The whole map as a grid of sectors. One asset per city (Casablanca_World.asset).</summary>
    [CreateAssetMenu(menuName = "GTA/World/Sector Grid", fileName = "WorldSectorGrid")]
    public class WorldSectorGrid : ScriptableObject
    {
        public string cityName = "Casablanca";
        public GeoReference geoReference = GeoReference.Casablanca;
        public float sectorSize = 2000f;
        public Vector2 areaMin = new Vector2(-8000f, -8000f);
        public int columns = 8;
        public int rows = 8;
        [Tooltip("Source data credit, shown in the credits screen.")]
        [TextArea] public string attribution = "Map data © OpenStreetMap contributors (ODbL 1.0). Elevation: Copernicus DEM GLO-30.";
        public List<SectorInfo> sectors = new();

        /// <summary>Column/row of the sector containing a world position (x = east, z = north). May be out of range.</summary>
        public Vector2Int WorldToCoord(Vector3 worldPosition) => new Vector2Int(
            Mathf.FloorToInt((worldPosition.x - areaMin.x) / sectorSize),
            Mathf.FloorToInt((worldPosition.z - areaMin.y) / sectorSize));

        public SectorInfo Find(int col, int row)
        {
            foreach (var s in sectors) if (s.col == col && s.row == row) return s;
            return null;
        }

        public SectorInfo FindAt(Vector3 worldPosition)
        {
            var c = WorldToCoord(worldPosition);
            return Find(c.x, c.y);
        }
    }
}
