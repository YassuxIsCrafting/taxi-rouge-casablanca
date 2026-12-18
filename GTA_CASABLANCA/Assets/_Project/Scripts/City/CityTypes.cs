using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTA.City
{
    public enum RoadKind { Street, Boulevard, Highway, Corniche }
    public enum FacadeStyle { ArtDeco = 0, Medina = 1, Modern = 2, Residential = 3 }
    public enum Zone { Centre, Medina, Business, Villas, Maarif, Populaire, Industrial, Port, Park, Place, Waterfront }
    public enum GroundKind { Concrete, Sidewalk, Grass, Cobbles, Sand, Plaza, Docks }
    public enum BuildingKind { Block, Tower, Villa, Warehouse, MedinaHouse }
    public enum PropKind { Palm = 0, Lamp = 1, Ficus = 2, Fountain = 3, Container = 4, Bench = 5, Mosque = 6, Taxi = 7 }

    /// <summary>Axis-aligned rectangle on the ground plane (x = east, z = north), metres.</summary>
    [Serializable]
    public struct RectF
    {
        public float x0, z0, x1, z1;
        public RectF(float ax, float az, float bx, float bz)
        {
            x0 = Mathf.Min(ax, bx); x1 = Mathf.Max(ax, bx); z0 = Mathf.Min(az, bz); z1 = Mathf.Max(az, bz);
        }
        public float W => x1 - x0;
        public float D => z1 - z0;
        public float Area => W * D;
        public Vector2 Center => new((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
        public bool Valid => x1 - x0 > 0.01f && z1 - z0 > 0.01f;
        public bool Contains(float x, float z) => x >= x0 && x <= x1 && z >= z0 && z <= z1;
        public RectF Inset(float d) => new(x0 + d, z0 + d, x1 - d, z1 - d);
        public bool Overlaps(RectF o, float eps = 0.01f) => x0 < o.x1 - eps && x1 > o.x0 + eps && z0 < o.z1 - eps && z1 > o.z0 + eps;
        public RectF Intersect(RectF o) => new() { x0 = Mathf.Max(x0, o.x0), z0 = Mathf.Max(z0, o.z0), x1 = Mathf.Min(x1, o.x1), z1 = Mathf.Min(z1, o.z1) };
        public override string ToString() => $"[{x0:F1},{z0:F1} → {x1:F1},{z1:F1}]";
    }

    /// <summary>Straight road: horizontal roads run along X at z = c; vertical roads run along Z at x = c.</summary>
    public sealed class Road
    {
        public bool horizontal;
        public float c, a0, a1, width;
        public RoadKind kind;
        /// <summary>Intervals along the road removed because another road surface owns them.</summary>
        public readonly List<Vector2> cuts = new();
        /// <summary>Crossing roads: (position along this road, half width of the crossing road).</summary>
        public readonly List<Vector2> crossings = new();

        public float Half => width * 0.5f;
        public bool HasMedian => width >= 24f && kind != RoadKind.Highway;
        public RectF Rect => horizontal ? new RectF(a0, c - Half, a1, c + Half) : new RectF(c - Half, a0, c + Half, a1);

        /// <summary>Surface pieces after removing the cuts.</summary>
        public List<Vector2> Pieces()
        {
            var result = new List<Vector2> { new(a0, a1) };
            foreach (var cut in cuts)
            {
                var next = new List<Vector2>();
                foreach (var p in result)
                {
                    if (cut.y <= p.x || cut.x >= p.y) { next.Add(p); continue; }
                    if (cut.x > p.x + 0.05f) next.Add(new Vector2(p.x, cut.x));
                    if (cut.y < p.y - 0.05f) next.Add(new Vector2(cut.y, p.y));
                }
                result = next;
            }
            return result;
        }

        public RectF PieceRect(Vector2 p) => horizontal ? new RectF(p.x, c - Half, p.y, c + Half) : new RectF(c - Half, p.x, c + Half, p.y);
        public Vector3 At(float along, float across, float y) => horizontal ? new Vector3(along, y, c + across) : new Vector3(c + across, y, along);
    }

    public sealed class Block
    {
        public RectF rect;
        public Zone zone;
        public float sidewalk = 4f;
        public GroundKind inner = GroundKind.Concrete;
    }

    public sealed class Building
    {
        public RectF rect;
        public int floors;
        public FacadeStyle style;
        public BuildingKind kind;
        public int tint;
        /// <summary>Sides facing a street: 1 = south (-z), 2 = east (+x), 4 = north (+z), 8 = west (-x).</summary>
        public int streetSides;
        public int seed;
        public float baseY = 0.15f;

        public const float GroundFloor = 4.2f, Floor = 3.2f;
        public float Height => kind == BuildingKind.Warehouse ? 9f : GroundFloor + (floors - 1) * Floor;
    }

    public struct PropSpot
    {
        public PropKind kind;
        public Vector3 pos;
        public float yaw, scale;
        public PropSpot(PropKind k, Vector3 p, float yaw = 0f, float scale = 1f) { kind = k; pos = p; this.yaw = yaw; this.scale = scale; }
    }

    public sealed class GroundPatch
    {
        public RectF rect;
        public GroundKind kind;
        public float y;
        public float depthBelow; // >0: vertical sides down to y - depthBelow (docks, platforms)
    }

    public sealed class Wall
    {
        public RectF rect;
        public float height;
    }

    /// <summary>The whole fictional Casablanca, generated deterministically from a seed (see CityLayoutGenerator).</summary>
    public sealed class CityLayout
    {
        public int seed;
        public RectF bounds = new(-1500, -1500, 1500, 1500);
        public float coastZ = 1150f;
        public RectF medina, beach, mosquePlatform, port;
        public readonly List<Road> roads = new();
        public readonly List<Block> blocks = new();
        public readonly List<Building> buildings = new();
        public readonly List<PropSpot> props = new();
        public readonly List<GroundPatch> grounds = new();
        public readonly List<Wall> walls = new();
        public Vector3 spawn;
        public Vector3 placeCenter;

        public bool IsLand(float x, float z)
        {
            if (z < coastZ) return true;
            if (mosquePlatform.Contains(x, z)) return true;
            foreach (var g in grounds) if (g.kind == GroundKind.Docks && g.rect.Contains(x, z)) return true;
            return false;
        }
    }
}
