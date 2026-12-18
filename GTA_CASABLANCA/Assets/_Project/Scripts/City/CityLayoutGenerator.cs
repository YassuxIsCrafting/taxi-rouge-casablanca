using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTA.City
{
    /// <summary>
    /// Generates the fictional Casablanca (3 x 3 km, x = east, z = north, sea to the north) from a seed.
    /// Pure data, deterministic: the same seed always gives the same city, so nothing generated needs to be stored.
    ///
    /// District plan (inspired by the real city, not a copy):
    ///   north coast  : Corniche boulevard, beach, mosque peninsula (west), port with piers (east)
    ///   Medina       : walled old town of alleys, just south of the Corniche
    ///   Centre       : art-deco grid with two palm boulevards crossing at the central square ("Place")
    ///   Business     : glass towers (west), incl. two twin towers
    ///   Villas       : garden villas on the north-west coast
    ///   Maarif       : residential apartment blocks (south-west), with a park
    ///   Populaire    : dense low-rise neighbourhood (south-east), with a park
    ///   Industrial   : warehouses between the centre and the port
    ///   Highways     : south and east ring
    /// </summary>
    public static class CityLayoutGenerator
    {
        public const int DefaultSeed = 1907; // year the modern city plan began; any int works

        sealed class District
        {
            public Zone zone; public RectF r; public float sx, sz, street;
            public int fmin, fmax; public FacadeStyle style;
            public float dmin, dmax, fmn, fmx; public float sidewalk = 4f;
        }

        public static CityLayout Generate(int seed = DefaultSeed)
        {
            var L = new CityLayout { seed = seed };
            var rng = new System.Random(seed);

            // ---------------------------------------------------------------- boundary roads (shared by districts)
            H(L, -1430, -1500, 1500, 30, RoadKind.Highway);
            H(L, -350, -1500, 1430, 30, RoadKind.Boulevard);
            H(L, 450, -1500, -520, 24, RoadKind.Boulevard);
            H(L, 560, -520, 700, 18, RoadKind.Street);
            H(L, 500, 700, 1430, 20, RoadKind.Street);
            H(L, 1030, -1500, 700, 26, RoadKind.Corniche);
            V(L, -1500, -1430, 1030, 16, RoadKind.Street);
            V(L, -520, -1430, 1030, 30, RoadKind.Boulevard);
            V(L, -150, -1430, -350, 20, RoadKind.Street);
            V(L, 80, 560, 1030, 16, RoadKind.Street);
            V(L, 700, -350, 1030, 26, RoadKind.Boulevard);
            V(L, 1430, -1430, 1150, 30, RoadKind.Highway);

            var districts = new List<District>
            {
                new() { zone = Zone.Centre, r = new RectF(-520, -350, 700, 560), sx = 110, sz = 95, street = 16, fmin = 4, fmax = 7, style = FacadeStyle.ArtDeco, dmin = 14, dmax = 20, fmn = 12, fmx = 24 },
                new() { zone = Zone.Centre, r = new RectF(80, 560, 700, 1030), sx = 105, sz = 95, street = 16, fmin = 4, fmax = 8, style = FacadeStyle.ArtDeco, dmin = 14, dmax = 20, fmn = 12, fmx = 24 },
                new() { zone = Zone.Business, r = new RectF(-1500, -350, -520, 450), sx = 150, sz = 130, street = 20, fmin = 10, fmax = 30, style = FacadeStyle.Modern },
                new() { zone = Zone.Villas, r = new RectF(-1500, 450, -520, 1030), sx = 165, sz = 140, street = 14, fmin = 1, fmax = 2, style = FacadeStyle.Residential, sidewalk = 3 },
                new() { zone = Zone.Maarif, r = new RectF(-1500, -1430, -150, -350), sx = 115, sz = 100, street = 16, fmin = 4, fmax = 8, style = FacadeStyle.Residential, dmin = 13, dmax = 18, fmn = 12, fmx = 22 },
                new() { zone = Zone.Populaire, r = new RectF(-150, -1430, 1430, -350), sx = 85, sz = 75, street = 12, fmin = 2, fmax = 5, style = FacadeStyle.Residential, dmin = 10, dmax = 14, fmn = 7, fmx = 13, sidewalk = 3 },
                new() { zone = Zone.Industrial, r = new RectF(700, -350, 1430, 500), sx = 190, sz = 160, street = 18, fmin = 1, fmax = 1, style = FacadeStyle.Modern },
            };

            // ---------------------------------------------------------------- internal grid lines per district
            var grids = new List<(District d, List<float> xs, List<float> zs)>();
            foreach (var d in districts)
            {
                // Boundary roads crossing the district become fixed grid lines (no block may straddle them).
                var fixedX = new List<float>(); var fixedZ = new List<float>();
                foreach (var r in L.roads)
                {
                    if (!r.horizontal && r.c > d.r.x0 + 1 && r.c < d.r.x1 - 1 && r.a0 <= d.r.z0 + 1 && r.a1 >= d.r.z1 - 1) fixedX.Add(r.c);
                    if (r.horizontal && r.c > d.r.z0 + 1 && r.c < d.r.z1 - 1 && r.a0 <= d.r.x0 + 1 && r.a1 >= d.r.x1 - 1) fixedZ.Add(r.c);
                }
                var xs = LinesWithFixed(d.r.x0, d.r.x1, d.sx, fixedX, rng);
                var zs = LinesWithFixed(d.r.z0, d.r.z1, d.sz, fixedZ, rng);
                for (int i = 1; i < xs.Count - 1; i++) if (!fixedX.Contains(xs[i])) V(L, xs[i], d.r.z0, d.r.z1, d.street, RoadKind.Street);
                for (int i = 1; i < zs.Count - 1; i++) if (!fixedZ.Contains(zs[i])) H(L, zs[i], d.r.x0, d.r.x1, d.street, RoadKind.Street);
                grids.Add((d, xs, zs));
            }

            // Centre: the internal lines closest to the city centre become 30 m palm boulevards.
            var centre = grids[0];
            float bx = Closest(centre.xs, 60f), bz = Closest(centre.zs, 120f);
            foreach (var r in L.roads)
            {
                if (!r.horizontal && Mathf.Approximately(r.c, bx) && r.a0 >= centre.d.r.z0 - 1 && r.a1 <= centre.d.r.z1 + 1) { r.width = 30; r.kind = RoadKind.Boulevard; }
                if (r.horizontal && Mathf.Approximately(r.c, bz) && r.a0 >= centre.d.r.x0 - 1 && r.a1 <= centre.d.r.x1 + 1) { r.width = 30; r.kind = RoadKind.Boulevard; }
            }

            ResolveIntersections(L);

            // ---------------------------------------------------------------- blocks + buildings
            foreach (var (d, xs, zs) in grids)
            {
                for (int i = 0; i < xs.Count - 1; i++)
                for (int j = 0; j < zs.Count - 1; j++)
                {
                    float mx = (xs[i] + xs[i + 1]) * 0.5f, mz = (zs[j] + zs[j + 1]) * 0.5f;
                    var rect = new RectF(
                        xs[i] + HalfWidthAt(L, false, xs[i], mz),
                        zs[j] + HalfWidthAt(L, true, zs[j], mx),
                        xs[i + 1] - HalfWidthAt(L, false, xs[i + 1], mz),
                        zs[j + 1] - HalfWidthAt(L, true, zs[j + 1], mx));
                    if (!rect.Valid || rect.W < 20 || rect.D < 20) continue;
                    var block = new Block { rect = rect, zone = d.zone, sidewalk = d.sidewalk };
                    L.blocks.Add(block);
                }
            }

            // Special blocks: the central square next to the boulevard crossing, and two parks.
            Block place = ClosestBlock(L, bx + 60, bz + 50, Zone.Centre);
            if (place != null) { place.zone = Zone.Place; place.inner = GroundKind.Plaza; }
            foreach (var p in new[] { new Vector2(-850, -900), new Vector2(650, -950) })
            {
                var park = ClosestBlock(L, p.x, p.y, null);
                if (park != null) { park.zone = Zone.Park; park.inner = GroundKind.Grass; }
            }

            var dByZone = new Dictionary<Zone, District>();
            foreach (var d in districts) if (!dByZone.ContainsKey(d.zone)) dByZone[d.zone] = d;
            bool twinsPlaced = false;
            foreach (var b in L.blocks)
            {
                switch (b.zone)
                {
                    case Zone.Place: FillPlace(L, b, rng); break;
                    case Zone.Park: FillPark(L, b, rng); break;
                    case Zone.Business:
                        if (!twinsPlaced && b.rect.Contains(-1000, 50)) { FillTwinTowers(L, b); twinsPlaced = true; }
                        else FillTowers(L, b, dByZone[Zone.Business], rng);
                        break;
                    case Zone.Villas: FillVillas(L, b, rng); break;
                    case Zone.Industrial: FillWarehouses(L, b, rng); break;
                    default: FillPerimeter(L, b, dByZone[b.zone], rng); break;
                }
            }
            if (!twinsPlaced)
            {
                var tb = ClosestBlock(L, -1000, 50, Zone.Business);
                if (tb != null) { L.buildings.RemoveAll(x => tb.rect.Contains(x.rect.Center.x, x.rect.Center.y)); FillTwinTowers(L, tb); }
            }

            BuildMedina(L, new RectF(-520, 560, 80, 1030), rng);
            BuildWaterfront(L, rng);
            BuildPort(L, rng);
            StreetFurniture(L, rng);

            L.placeCenter = place != null ? new Vector3(place.rect.Center.x, 0.15f, place.rect.Center.y) : Vector3.zero;
            L.spawn = place != null ? new Vector3(place.rect.Center.x, 0.2f, place.rect.z0 + 1.5f) : new Vector3(0, 0.2f, 0);
            return L;
        }

        // ================================================================ roads
        static Road H(CityLayout L, float z, float x0, float x1, float w, RoadKind k)
        {
            var r = new Road { horizontal = true, c = z, a0 = x0, a1 = x1, width = w, kind = k }; L.roads.Add(r); return r;
        }

        static Road V(CityLayout L, float x, float z0, float z1, float w, RoadKind k)
        {
            var r = new Road { horizontal = false, c = x, a0 = z0, a1 = z1, width = w, kind = k }; L.roads.Add(r); return r;
        }

        static List<float> Lines(float a, float b, float spacing, System.Random rng)
        {
            var list = new List<float> { a };
            float x = a + spacing * Range(rng, 0.85f, 1.15f);
            while (x < b - spacing * 0.6f)
            {
                list.Add(Mathf.Round(x));
                x += spacing * Range(rng, 0.85f, 1.15f);
            }
            list.Add(b);
            return list;
        }

        static List<float> LinesWithFixed(float a, float b, float spacing, List<float> fixedLines, System.Random rng)
        {
            var stops = new List<float> { a };
            stops.AddRange(fixedLines);
            stops.Add(b);
            stops.Sort();
            var all = new List<float>();
            for (int i = 0; i < stops.Count - 1; i++)
            {
                var seg = Lines(stops[i], stops[i + 1], spacing, rng);
                if (i > 0) seg.RemoveAt(0);
                all.AddRange(seg);
            }
            return all;
        }

        static float Closest(List<float> lines, float v)
        {
            float best = lines[1]; for (int i = 1; i < lines.Count - 1; i++) if (Mathf.Abs(lines[i] - v) < Mathf.Abs(best - v)) best = lines[i];
            return best;
        }

        /// <summary>
        /// Makes road surfaces non-overlapping: at a full crossing the horizontal road owns the square and the vertical road
        /// is cut; at a T-junction the through road owns it and the ending road is trimmed; at a corner the horizontal road
        /// is extended over the square.
        /// </summary>
        public static void ResolveIntersections(CityLayout L)
        {
            const float eps = 0.5f;
            foreach (var h in L.roads)
            {
                if (!h.horizontal) continue;
                foreach (var v in L.roads)
                {
                    if (v.horizontal) continue;
                    if (v.c < h.a0 - v.Half - eps || v.c > h.a1 + v.Half + eps) continue;
                    if (h.c < v.a0 - h.Half - eps || h.c > v.a1 + h.Half + eps) continue;
                    bool hThrough = h.a0 < v.c - v.Half - eps && h.a1 > v.c + v.Half + eps;
                    bool vThrough = v.a0 < h.c - h.Half - eps && v.a1 > h.c + h.Half + eps;
                    if (hThrough)
                    {
                        v.cuts.Add(new Vector2(h.c - h.Half, h.c + h.Half));
                        h.crossings.Add(new Vector2(v.c, v.Half));
                        if (vThrough) v.crossings.Add(new Vector2(h.c, h.Half));
                    }
                    else if (vThrough)
                    {
                        if (Mathf.Abs(h.a0 - v.c) <= v.Half + eps) h.a0 = v.c + v.Half; else h.a1 = v.c - v.Half;
                        v.crossings.Add(new Vector2(h.c, h.Half));
                    }
                    else
                    {
                        if (Mathf.Abs(h.a0 - v.c) <= v.Half + eps) h.a0 = v.c - v.Half; else h.a1 = v.c + v.Half;
                        v.cuts.Add(new Vector2(h.c - h.Half, h.c + h.Half));
                    }
                }
            }
        }

        static float HalfWidthAt(CityLayout L, bool horizontal, float c, float along)
        {
            foreach (var r in L.roads)
                if (r.horizontal == horizontal && Mathf.Abs(r.c - c) < 0.5f && along >= r.a0 - r.Half - 1 && along <= r.a1 + r.Half + 1)
                    return r.Half;
            return 0f; // district edge without a road (e.g. coast)
        }

        static Block ClosestBlock(CityLayout L, float x, float z, Zone? zone)
        {
            Block best = null; float bd = float.MaxValue;
            foreach (var b in L.blocks)
            {
                if (zone.HasValue && b.zone != zone.Value) continue;
                if (!zone.HasValue && (b.zone == Zone.Place)) continue;
                float d = (b.rect.Center - new Vector2(x, z)).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        // ================================================================ block contents
        static void FillPerimeter(CityLayout L, Block b, District d, System.Random rng)
        {
            var inner = b.rect.Inset(b.sidewalk);
            if (!inner.Valid || inner.W < 10 || inner.D < 10) return;
            float depth = Range(rng, d.dmin, d.dmax);
            if (inner.W < 2 * depth + 8 || inner.D < 2 * depth + 8)
            {
                AddBuilding(L, inner, d, rng, 15, BuildingKind.Block);
                return;
            }
            float x0 = inner.x0, x1 = inner.x1, z0 = inner.z0, z1 = inner.z1;
            AddBuilding(L, new RectF(x0, z0, x0 + depth, z0 + depth), d, rng, 1 | 8, BuildingKind.Block);
            AddBuilding(L, new RectF(x1 - depth, z0, x1, z0 + depth), d, rng, 1 | 2, BuildingKind.Block);
            AddBuilding(L, new RectF(x0, z1 - depth, x0 + depth, z1), d, rng, 4 | 8, BuildingKind.Block);
            AddBuilding(L, new RectF(x1 - depth, z1 - depth, x1, z1), d, rng, 4 | 2, BuildingKind.Block);
            foreach (var (a, bb) in Split(x0 + depth, x1 - depth, d.fmn, d.fmx, rng))
            {
                AddBuilding(L, new RectF(a, z0, bb, z0 + depth), d, rng, 1, BuildingKind.Block);
                AddBuilding(L, new RectF(a, z1 - depth, bb, z1), d, rng, 4, BuildingKind.Block);
            }
            foreach (var (a, bb) in Split(z0 + depth, z1 - depth, d.fmn, d.fmx, rng))
            {
                AddBuilding(L, new RectF(x0, a, x0 + depth, bb), d, rng, 8, BuildingKind.Block);
                AddBuilding(L, new RectF(x1 - depth, a, x1, bb), d, rng, 2, BuildingKind.Block);
            }
        }

        static IEnumerable<(float, float)> Split(float a, float b, float fmin, float fmax, System.Random rng)
        {
            float x = a;
            while (b - x > 0.5f)
            {
                float f = Range(rng, fmin, fmax);
                if (b - x - f < fmin) f = b - x;
                yield return (x, x + f);
                x += f;
            }
        }

        static void AddBuilding(CityLayout L, RectF r, District d, System.Random rng, int sides, BuildingKind kind)
        {
            if (!r.Valid || r.W < 4 || r.D < 4) return;
            L.buildings.Add(new Building
            {
                rect = r, floors = rng.Next(d.fmin, d.fmax + 1), style = d.style, kind = kind,
                tint = rng.Next(0, 5), streetSides = sides, seed = rng.Next()
            });
        }

        static void FillTowers(CityLayout L, Block b, District d, System.Random rng)
        {
            var inner = b.rect.Inset(b.sidewalk);
            b.inner = GroundKind.Plaza;
            int n = inner.W > 90 || inner.D > 90 ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                float s = Range(rng, 26, 40), t = Range(rng, 24, 36);
                float cx = n == 1 ? inner.Center.x : (i == 0 ? inner.x0 + inner.W * 0.28f : inner.x0 + inner.W * 0.72f);
                float cz = inner.Center.y + Range(rng, -8, 8);
                var r = new RectF(cx - s / 2, cz - t / 2, cx + s / 2, cz + t / 2).Intersect(inner.Inset(3));
                L.buildings.Add(new Building { rect = r, floors = rng.Next(d.fmin, d.fmax + 1), style = FacadeStyle.Modern, kind = BuildingKind.Tower, tint = rng.Next(0, 5), streetSides = 15, seed = rng.Next() });
            }
            for (int i = 0; i < 6; i++) L.props.Add(new PropSpot(PropKind.Palm, new Vector3(Range(rng, inner.x0 + 2, inner.x1 - 2), 0.15f, inner.z0 + 2.5f), Range(rng, 0, 360), Range(rng, 0.8f, 1.1f)));
        }

        static void FillTwinTowers(CityLayout L, Block b)
        {
            var inner = b.rect.Inset(b.sidewalk);
            b.inner = GroundKind.Plaza;
            float c = inner.Center.y;
            float w = Mathf.Min(32, inner.W * 0.3f);
            foreach (float cx in new[] { inner.x0 + inner.W * 0.3f, inner.x0 + inner.W * 0.7f })
                L.buildings.Add(new Building { rect = new RectF(cx - w / 2, c - w / 2, cx + w / 2, c + w / 2), floors = 30, style = FacadeStyle.Modern, kind = BuildingKind.Tower, tint = 2, streetSides = 15, seed = 77 });
            L.buildings.Add(new Building { rect = new RectF(inner.x0 + inner.W * 0.3f + w / 2, c - 10, inner.x0 + inner.W * 0.7f - w / 2, c + 10), floors = 3, style = FacadeStyle.Modern, kind = BuildingKind.Block, tint = 2, streetSides = 15, seed = 78 });
        }

        static void FillVillas(CityLayout L, Block b, System.Random rng)
        {
            var inner = b.rect.Inset(b.sidewalk);
            b.inner = GroundKind.Grass;
            int nx = inner.W > 90 ? 2 : 1, nz = inner.D > 90 ? 2 : 1;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var lot = new RectF(inner.x0 + inner.W * i / nx, inner.z0 + inner.D * j / nz, inner.x0 + inner.W * (i + 1) / nx, inner.z0 + inner.D * (j + 1) / nz);
                float s = Mathf.Min(Range(rng, 14, 22), lot.W - 10), t = Mathf.Min(Range(rng, 12, 20), lot.D - 10);
                var c = lot.Center;
                L.buildings.Add(new Building { rect = new RectF(c.x - s / 2, c.y - t / 2, c.x + s / 2, c.y + t / 2), floors = rng.Next(1, 3), style = FacadeStyle.Residential, kind = BuildingKind.Villa, tint = 0, streetSides = 15, seed = rng.Next() });
                L.walls.Add(new Wall { rect = new RectF(lot.x0 + 1, lot.z0 + 1, lot.x1 - 1, lot.z0 + 1.4f), height = 2.2f });
                L.walls.Add(new Wall { rect = new RectF(lot.x0 + 1, lot.z1 - 1.4f, lot.x1 - 1, lot.z1 - 1), height = 2.2f });
                for (int k = 0; k < 3; k++)
                    L.props.Add(new PropSpot(PropKind.Palm, new Vector3(Range(rng, lot.x0 + 3, lot.x1 - 3), 0.15f, Range(rng, lot.z0 + 3, c.y - t / 2 - 2)), Range(rng, 0, 360), Range(rng, 0.7f, 1.0f)));
            }
        }

        static void FillWarehouses(CityLayout L, Block b, System.Random rng)
        {
            var inner = b.rect.Inset(b.sidewalk);
            int n = rng.Next(1, 3);
            for (int i = 0; i < n; i++)
            {
                float x0 = inner.x0 + inner.W * i / n + 4, x1 = inner.x0 + inner.W * (i + 1) / n - 4;
                float depth = Mathf.Min(inner.D - 12, Range(rng, 30, 60));
                var r = new RectF(x0, inner.z0 + 6, x1, inner.z0 + 6 + depth);
                if (r.Valid && r.W > 10) L.buildings.Add(new Building { rect = r, floors = 1, style = FacadeStyle.Modern, kind = BuildingKind.Warehouse, tint = 4, streetSides = 1, seed = rng.Next() });
            }
        }

        static void FillPlace(CityLayout L, Block b, System.Random rng)
        {
            var c = b.rect.Center;
            L.props.Add(new PropSpot(PropKind.Fountain, new Vector3(c.x, 0.15f, c.y), 0, 1.4f));
            float rx = b.rect.W * 0.5f - 7, rz = b.rect.D * 0.5f - 7;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2 / 16;
                L.props.Add(new PropSpot(PropKind.Palm, new Vector3(c.x + Mathf.Cos(a) * rx, 0.15f, c.y + Mathf.Sin(a) * rz), Range(rng, 0, 360), Range(rng, 0.85f, 1.1f)));
                L.props.Add(new PropSpot(PropKind.Bench, new Vector3(c.x + Mathf.Cos(a + 0.2f) * rx * 0.6f, 0.15f, c.y + Mathf.Sin(a + 0.2f) * rz * 0.6f), -a * Mathf.Rad2Deg + 90));
            }
        }

        static void FillPark(CityLayout L, Block b, System.Random rng)
        {
            var inner = b.rect.Inset(b.sidewalk + 3);
            int n = Mathf.RoundToInt(inner.Area / 260f);
            for (int i = 0; i < n; i++)
                L.props.Add(new PropSpot(rng.NextDouble() < 0.7 ? PropKind.Ficus : PropKind.Palm,
                    new Vector3(Range(rng, inner.x0, inner.x1), 0.15f, Range(rng, inner.z0, inner.z1)), Range(rng, 0, 360), Range(rng, 0.8f, 1.2f)));
            for (int i = 0; i < 8; i++)
                L.props.Add(new PropSpot(PropKind.Bench, new Vector3(Range(rng, inner.x0, inner.x1), 0.15f, Range(rng, inner.z0, inner.z1)), Range(rng, 0, 360)));
        }

        // ================================================================ medina
        static void BuildMedina(CityLayout L, RectF area, System.Random rng)
        {
            float hl = HalfWidthAt(L, false, area.x0, area.Center.y), hr = HalfWidthAt(L, false, area.x1, area.Center.y);
            float hb = HalfWidthAt(L, true, area.z0, area.Center.x), ht = HalfWidthAt(L, true, area.z1, area.Center.x);
            var m = new RectF(area.x0 + hl + 3, area.z0 + hb + 3, area.x1 - hr - 3, area.z1 - ht - 3);
            L.medina = m;
            L.grounds.Add(new GroundPatch { rect = m, kind = GroundKind.Cobbles, y = 0.03f });

            // Rampart with four gates aligned with the two main alleys.
            const float wallT = 3.5f, gate = 9f, wallH = 9f;
            float gx = m.Center.x, gz = m.Center.y;
            void WallH(float z, float a, float b) { if (b - a > 1) L.walls.Add(new Wall { rect = new RectF(a, z, b, z + wallT), height = wallH }); }
            void WallV(float x, float a, float b) { if (b - a > 1) L.walls.Add(new Wall { rect = new RectF(x, a, x + wallT, b), height = wallH }); }
            WallH(m.z0, m.x0, gx - gate / 2); WallH(m.z0, gx + gate / 2, m.x1);
            WallH(m.z1 - wallT, m.x0, gx - gate / 2); WallH(m.z1 - wallT, gx + gate / 2, m.x1);
            WallV(m.x0, m.z0 + wallT, gz - gate / 2); WallV(m.x0, gz + gate / 2, m.z1 - wallT);
            WallV(m.x1 - wallT, m.z0 + wallT, gz - gate / 2); WallV(m.x1 - wallT, gz + gate / 2, m.z1 - wallT);

            var inside = m.Inset(wallT + 3f);
            // Main cross alleys (7 m) reach the gates; then recursive subdivision with 3-4 m alleys.
            float main = 7f;
            var quads = new[]
            {
                new RectF(inside.x0, inside.z0, gx - main / 2, gz - main / 2), new RectF(gx + main / 2, inside.z0, inside.x1, gz - main / 2),
                new RectF(inside.x0, gz + main / 2, gx - main / 2, inside.z1), new RectF(gx + main / 2, gz + main / 2, inside.x1, inside.z1),
            };
            foreach (var q in quads) Subdivide(L, q, 0, rng);
            // A small mosque square near the centre and a few fountains.
            L.props.Add(new PropSpot(PropKind.Fountain, new Vector3(gx, 0.03f, gz), 0, 0.7f));
        }

        static void Subdivide(CityLayout L, RectF r, int depth, System.Random rng)
        {
            if (!r.Valid) return;
            if (r.Area < Range(rng, 120, 260) || r.W < 9 || r.D < 9 || depth > 9)
            {
                if (r.W < 4 || r.D < 4) return;
                if (rng.NextDouble() < 0.04) return; // small open square
                L.buildings.Add(new Building
                {
                    rect = r, floors = rng.Next(2, 5), style = FacadeStyle.Medina, kind = BuildingKind.MedinaHouse,
                    tint = rng.Next(0, 5), streetSides = 15, seed = rng.Next(), baseY = 0.03f
                });
                return;
            }
            float alley = depth < 2 ? 4f : Range(rng, 2.8f, 3.6f);
            bool alongX = r.W > r.D ? rng.NextDouble() < 0.8 : rng.NextDouble() < 0.2;
            float t = Range(rng, 0.35f, 0.65f);
            // Occasionally no alley: houses wall to wall (typical dense medina).
            if (depth > 2 && rng.NextDouble() < 0.45) alley = 0f;
            if (alongX)
            {
                float x = r.x0 + r.W * t;
                Subdivide(L, new RectF(r.x0, r.z0, x - alley / 2, r.z1), depth + 1, rng);
                Subdivide(L, new RectF(x + alley / 2, r.z0, r.x1, r.z1), depth + 1, rng);
            }
            else
            {
                float z = r.z0 + r.D * t;
                Subdivide(L, new RectF(r.x0, r.z0, r.x1, z - alley / 2), depth + 1, rng);
                Subdivide(L, new RectF(r.x0, z + alley / 2, r.x1, r.z1), depth + 1, rng);
            }
        }

        // ================================================================ coast
        static void BuildWaterfront(CityLayout L, System.Random rng)
        {
            float corniche = 1030, half = 13;
            float north = corniche + half;
            // Promenade along the whole Corniche, beach in the middle, mosque peninsula to the west.
            L.grounds.Add(new GroundPatch { rect = new RectF(-1500, north, 700, north + 14), kind = GroundKind.Sidewalk, y = 0.15f });
            L.beach = new RectF(-800, north + 14, 650, L.coastZ);
            L.grounds.Add(new GroundPatch { rect = L.beach, kind = GroundKind.Sand, y = 0.02f });
            L.grounds.Add(new GroundPatch { rect = new RectF(-1500, north + 14, -800, L.coastZ), kind = GroundKind.Plaza, y = 0.15f });
            L.mosquePlatform = new RectF(-1380, north + 14, -980, 1400);
            L.grounds.Add(new GroundPatch { rect = L.mosquePlatform, kind = GroundKind.Plaza, y = 1.2f, depthBelow = 4f });
            L.props.Add(new PropSpot(PropKind.Mosque, new Vector3(-1180, 1.2f, 1250), 180f));
            for (float x = -1370; x < -990; x += 14)
                L.props.Add(new PropSpot(PropKind.Palm, new Vector3(x, 1.2f, north + 22), Range(rng, 0, 360), Range(rng, 0.85f, 1.1f)));
            // Corniche palms (promenade side) and beach umbrellas spots left for later.
            for (float x = -1490; x < 690; x += 12)
                if (x < -1385 || x > -975) L.props.Add(new PropSpot(PropKind.Palm, new Vector3(x, 0.15f, north + 5), Range(rng, 0, 360), Range(rng, 0.85f, 1.1f)));
            for (float x = -1480; x < 690; x += 34)
                L.props.Add(new PropSpot(PropKind.Lamp, new Vector3(x, 0.15f, north + 1.2f), 0));
        }

        static void BuildPort(CityLayout L, System.Random rng)
        {
            float x0 = 700 + 13, x1 = 1430 - 15, z0 = 500 + 10;
            L.port = new RectF(x0, z0, x1, L.coastZ);
            L.grounds.Add(new GroundPatch { rect = L.port, kind = GroundKind.Docks, y = 0.15f, depthBelow = 3f });
            foreach (float px in new[] { 820f, 1030f, 1240f })
                L.grounds.Add(new GroundPatch { rect = new RectF(px - 30, L.coastZ - 1, px + 30, 1430), kind = GroundKind.Docks, y = 0.15f, depthBelow = 3f });
            // Container yards
            for (int yard = 0; yard < 3; yard++)
            {
                float yx = x0 + 40 + yard * 220, yz = z0 + 60;
                for (int i = 0; i < 6; i++)
                for (int j = 0; j < 4; j++)
                {
                    int stack = rng.Next(1, 4);
                    for (int s = 0; s < stack; s++)
                        L.props.Add(new PropSpot(PropKind.Container, new Vector3(yx + i * 3.2f, 0.15f + s * 2.6f, yz + j * 15f), 0, 1));
                }
            }
            for (int i = 0; i < 4; i++)
                L.buildings.Add(new Building { rect = new RectF(x0 + 30 + i * 160, z0 + 200, x0 + 130 + i * 160, z0 + 250), floors = 1, style = FacadeStyle.Modern, kind = BuildingKind.Warehouse, tint = 3, streetSides = 15, seed = rng.Next() });
        }

        // ================================================================ street furniture
        static void StreetFurniture(CityLayout L, System.Random rng)
        {
            // Palms on boulevard medians
            foreach (var r in L.roads)
            {
                if (!r.HasMedian) continue;
                foreach (var p in r.Pieces())
                    for (float a = p.x + 8; a < p.y - 8; a += 14)
                    {
                        bool nearCrossing = false;
                        foreach (var c in r.crossings) if (Mathf.Abs(a - c.x) < c.y + 8) nearCrossing = true;
                        if (!nearCrossing) L.props.Add(new PropSpot(PropKind.Palm, r.At(a, 0, 0.2f), Range(rng, 0, 360), Range(rng, 0.85f, 1.1f)));
                    }
            }
            // Lamps and trees on sidewalks of ordinary blocks
            foreach (var b in L.blocks)
            {
                if (b.zone == Zone.Park || b.zone == Zone.Place) continue;
                var r = b.rect; float off = 0.9f;
                bool trees = b.zone == Zone.Centre || b.zone == Zone.Maarif;
                void Side(Vector3 from, Vector3 to, float yaw)
                {
                    float len = Vector3.Distance(from, to);
                    for (float t = 6; t < len - 6; t += 30)
                    {
                        L.props.Add(new PropSpot(PropKind.Lamp, Vector3.Lerp(from, to, t / len), yaw));
                        if (trees && t + 15 < len - 6) L.props.Add(new PropSpot(PropKind.Ficus, Vector3.Lerp(from, to, (t + 15) / len), Range(rng, 0, 360), Range(rng, 0.8f, 1.1f)));
                    }
                }
                float y = 0.15f;
                // parked taxis along the kerb, on the road side of the sidewalk (centre, Maarif, populaire)
                if (b.zone == Zone.Centre || b.zone == Zone.Maarif || b.zone == Zone.Populaire)
                {
                    void Park(Vector3 from, Vector3 to, float yaw)
                    {
                        float len = Vector3.Distance(from, to);
                        for (float t = 14; t < len - 14; t += 9)
                            if (rng.NextDouble() < 0.04) { L.props.Add(new PropSpot(PropKind.Taxi, Vector3.Lerp(from, to, t / len), yaw)); t += 6; }
                    }
                    const float lane = 1.3f, yr = 0.02f;
                    Park(new Vector3(r.x0, yr, r.z0 - lane), new Vector3(r.x1, yr, r.z0 - lane), 90);
                    Park(new Vector3(r.x0, yr, r.z1 + lane), new Vector3(r.x1, yr, r.z1 + lane), -90);
                    Park(new Vector3(r.x0 - lane, yr, r.z0), new Vector3(r.x0 - lane, yr, r.z1), 0);
                    Park(new Vector3(r.x1 + lane, yr, r.z0), new Vector3(r.x1 + lane, yr, r.z1), 180);
                }
                Side(new Vector3(r.x0, y, r.z0 + off), new Vector3(r.x1, y, r.z0 + off), 0);
                Side(new Vector3(r.x0, y, r.z1 - off), new Vector3(r.x1, y, r.z1 - off), 180);
                Side(new Vector3(r.x0 + off, y, r.z0), new Vector3(r.x0 + off, y, r.z1), 90);
                Side(new Vector3(r.x1 - off, y, r.z0), new Vector3(r.x1 - off, y, r.z1), -90);
            }
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
