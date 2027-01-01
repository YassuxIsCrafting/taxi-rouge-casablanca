using System.Collections.Generic;
using GTA.City;
using UnityEngine;

namespace GTA.Missions
{
    /// <summary>A home for sale: a real building of the city, its door on the sidewalk and a parking spot at the kerb.</summary>
    public sealed class Home
    {
        public string id, name, district;
        public long price;
        public Building building;
        public Vector3 door, kerb;
        /// <summary>Direction of the kerb, right-hand traffic.</summary>
        public Vector3 along;
        /// <summary>From the door to the building.</summary>
        public Vector3 inward;
    }

    /// <summary>Picks the homes from the city plan: the same city always sells the same buildings.</summary>
    public static class HomeListings
    {
        static readonly (string id, string name, Zone zone, BuildingKind kind, int floors, long price)[] Offers =
        {
            ("studio", "Studio", Zone.Populaire, BuildingKind.Block, 1, 600),
            ("appart", "Appartement", Zone.Maarif, BuildingKind.Block, 1, 1500),
            ("grand-appart", "Grand appartement", Zone.Centre, BuildingKind.Block, 4, 2500),
            ("penthouse", "Penthouse", Zone.Business, BuildingKind.Tower, 10, 5000),
            ("villa", "Villa", Zone.Villas, BuildingKind.Villa, 1, 8000),
            ("grande-villa", "Grande villa", Zone.Villas, BuildingKind.Villa, 2, 12000),
        };

        public static List<Home> For(CityLayout l)
        {
            var homes = new List<Home>();
            foreach (var o in Offers)
            {
                Home best = null; float bestScore = float.MaxValue;
                foreach (var b in l.buildings)
                {
                    if (b.kind != o.kind || b.floors < o.floors || homes.Exists(h => h.building == b)) continue;
                    var c = b.rect.Center;
                    var block = l.blocks.Find(k => k.rect.Contains(c.x, c.y));
                    if (block == null || block.zone != o.zone) continue;
                    // the nearest to the start; the big villa is simply the biggest
                    float score = o.id == "grande-villa" ? -b.rect.Area * b.floors : (c - new Vector2(l.spawn.x, l.spawn.z)).magnitude;
                    if (score >= bestScore || !Front(l, block, c, b.rect, out var home)) continue;
                    best = home; bestScore = score;
                    best.id = o.id; best.name = o.name; best.price = o.price; best.building = b; best.district = CityZones.Name(o.zone);
                }
                if (best != null) homes.Add(best);
            }
            return homes;
        }

        /// <summary>The block's side nearest to the building that has a road: door in the middle of the sidewalk, kerb behind it.</summary>
        static bool Front(CityLayout l, Block block, Vector2 c, RectF b, out Home home)
        {
            home = null; float best = float.MaxValue; var r = block.rect;
            for (int side = 0; side < 4; side++)
            {
                float gap = side switch { 0 => b.z0 - r.z0, 1 => r.x1 - b.x1, 2 => r.z1 - b.z1, _ => b.x0 - r.x0 };
                if (gap >= best) continue;
                var h = At(block, side, side % 2 == 0 ? c.x : c.y);
                if (h == null || !OnRoad(l, h.kerb)) continue;
                best = gap; home = h;
            }
            return home != null;
        }

        /// <summary>Spot on a side of the block (0 south, 1 east, 2 north, 3 west), at least 14 m from its corners.</summary>
        public static Home At(Block block, int side, float a)
        {
            var r = block.rect; bool ew = side % 2 == 0;
            float lo = (ew ? r.x0 : r.z0) + 14f, hi = (ew ? r.x1 : r.z1) - 14f;
            if (hi < lo) return null;
            a = Mathf.Clamp(a, lo, hi);
            Vector3 inward = side switch { 0 => Vector3.forward, 1 => Vector3.left, 2 => Vector3.back, _ => Vector3.right };
            Vector3 edge = side switch { 0 => new(a, 0f, r.z0), 1 => new(r.x1, 0f, a), 2 => new(a, 0f, r.z1), _ => new(r.x0, 0f, a) };
            return new Home { inward = inward, along = Vector3.Cross(Vector3.up, inward), door = edge + inward * (block.sidewalk * 0.5f) + Vector3.up * 0.15f, kerb = edge - inward * 1.3f + Vector3.up * 0.02f };
        }

        public static bool OnRoad(CityLayout l, Vector3 p) => l.roads.Exists(r => r.Rect.Contains(p.x, p.z));
    }
}
