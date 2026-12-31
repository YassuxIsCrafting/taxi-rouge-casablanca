using System.Collections.Generic;
using GTA.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>Facade atlas layout: 4 columns x 2 rows of 256 px tiles (row 0 = ground floor, row 1 = upper floors).</summary>
    public static class FacadeAtlas
    {
        public const int Cols = 4, Rows = 2, TilePx = 256, Width = Cols * TilePx, Height = Rows * TilePx;
        const float InsetPx = 4f;

        public static Rect Tile(int col, int row, float v0 = 0f, float v1 = 1f)
        {
            float u0 = (col * TilePx + InsetPx) / Width, u1 = ((col + 1) * TilePx - InsetPx) / Width;
            float tv0 = (row * TilePx + InsetPx) / Height, tv1 = ((row + 1) * TilePx - InsetPx) / Height;
            return new Rect(u0, Mathf.Lerp(tv0, tv1, v0), u1 - u0, (tv1 - tv0) * (v1 - v0));
        }

        /// <summary>Largest set-back: the distant city's plain boxes stand 0.45 m inside the walls.</summary>
        public const float MaxDepth = 0.32f;

        /// <summary>The window, door or shop front of a tile, as painted by FacadeTextureGenerator, in fractions of the wall panel; depth 0 = none.</summary>
        public static Rect Opening(FacadeStyle style, int col, int row, out float depth)
        {
            (float u0, float v0, float u1, float v1, float d) o = (style, row, col) switch
            {
                (FacadeStyle.ArtDeco, 1, 0) => (.30f, .16f, .70f, .84f, .24f),
                (FacadeStyle.ArtDeco, 1, 1) => (.30f, .03f, .70f, .86f, .24f),
                (FacadeStyle.ArtDeco, 1, 2) => (.30f, .16f, .70f, .80f, .24f),
                (FacadeStyle.ArtDeco, 0, 0) => (.08f, .10f, .92f, .62f, .32f),
                (FacadeStyle.ArtDeco, 0, 1) => (.08f, .10f, .92f, .78f, .16f),
                (FacadeStyle.ArtDeco, 0, 2) => (.28f, .08f, .72f, .88f, .30f),
                (FacadeStyle.Medina, 1, 0) => (.40f, .40f, .60f, .62f, .20f),
                (FacadeStyle.Medina, 0, 0) => (.31f, .04f, .69f, .82f, .22f),
                (FacadeStyle.Medina, 0, 1) => (.10f, .06f, .90f, .70f, .32f),
                (FacadeStyle.Medina, 0, 2) => (.39f, .06f, .61f, .69f, .20f),
                (FacadeStyle.Modern, 1, 0) => (.02f, .03f, .98f, .97f, .12f),
                (FacadeStyle.Modern, 1, 1) => (.02f, .27f, .98f, .97f, .12f),
                (FacadeStyle.Modern, 1, 2) => (.02f, .36f, .98f, .74f, .20f),
                (FacadeStyle.Modern, 0, 0) => (.04f, .02f, .96f, .84f, .20f),
                (FacadeStyle.Modern, 0, 1) => (.05f, .02f, .95f, .80f, .28f),
                (FacadeStyle.Modern, 0, 2) => (.08f, .02f, .92f, .80f, .16f),
                (FacadeStyle.Residential, 1, 0) => (.30f, .22f, .70f, .80f, .22f),
                (FacadeStyle.Residential, 1, 1) => (.30f, .05f, .70f, .82f, .22f),
                (FacadeStyle.Residential, 1, 2) => (.30f, .22f, .70f, .80f, .14f),
                (FacadeStyle.Residential, 1, 3) => (.44f, .60f, .56f, .72f, .18f),
                (FacadeStyle.Residential, 0, 0) => (.08f, .10f, .92f, .78f, .28f),
                (FacadeStyle.Residential, 0, 1) => (.08f, .10f, .92f, .64f, .32f),
                (FacadeStyle.Residential, 0, 2) => (.34f, .08f, .66f, .72f, .24f),
                _ => default,
            };
            depth = o.d;
            static float P(float t) => (t * TilePx - InsetPx) / (TilePx - 2f * InsetPx);
            return Rect.MinMaxRect(P(o.u0), P(o.v0), P(o.u1), P(o.v1));
        }
    }

    /// <summary>Builds the geometry and colliders of one city sector from the shared layout.</summary>
    public static class CitySectorBuilder
    {
        const float RoadY = 0.02f, MarkY = 0.035f, SlabY = 0.15f;

        public sealed class Stats { public int buildings, roads, blocks, props, vertices; }

        /// <summary>A box collider to create later on the main thread.</summary>
        public struct ColBox { public Vector3 center, size; }

        /// <summary>Everything computed for a sector without touching the Unity API (safe on a worker thread).</summary>
        public sealed class SectorData
        {
            public readonly MeshSink ground = new(), builds = new();
            public readonly List<ColBox> colGround = new(), colBuild = new();
            public readonly List<PropSpot> props = new();
            public readonly Stats stats = new();
        }

        /// <summary>Synchronous build (Editor preview, tools).</summary>
        public static Stats Build(CityLayout L, CityConfig cfg, RectF sector, Transform root, bool editorPreview)
        {
            var data = Generate(L, cfg, sector);
            ApplyGeometry(data, root, editorPreview);
            ApplyColliders(data, root, editorPreview);
            ApplyProps(data, cfg, root, editorPreview);
            return data.stats;
        }

        /// <summary>Pure computation: geometry, colliders and props of one sector. Thread-safe (reads the layout and config).</summary>
        /// <param name="detail">false = colliders of the buildings but not their geometry, which CityDetailStreamer loads by cell.</param>
        public static SectorData Generate(CityLayout L, CityConfig cfg, RectF sector, bool detail = true)
        {
            var d = new SectorData();
            BuildLand(L, cfg, sector, d.ground, d.colGround);
            foreach (var r in L.roads) if (BuildRoad(r, cfg, sector, d.ground, d.colGround)) d.stats.roads++;
            foreach (var b in L.blocks)
                if (sector.Contains(b.rect.Center.x, b.rect.Center.y)) { BuildBlock(b, cfg, d.ground, d.colGround); d.stats.blocks++; }
            foreach (var w in L.walls)
                if (sector.Contains(w.rect.Center.x, w.rect.Center.y))
                {
                    if (detail) d.builds.Box(cfg.wall, w.rect, 0f, w.height, 3f);
                    AddBox(d.colBuild, w.rect, 0f, w.height);
                }
            foreach (var b in L.buildings)
                if (sector.Contains(b.rect.Center.x, b.rect.Center.y)) { if (detail) BuildBuilding(b, cfg, d.builds); AddBox(d.colBuild, b.rect, b.baseY, b.baseY + b.Height + Parapet(b)); d.stats.buildings++; }
            foreach (var p in L.props) if (sector.Contains(p.pos.x, p.pos.z)) d.props.Add(p);
            d.stats.props = d.props.Count;
            d.stats.vertices = d.ground.VertexCount + d.builds.VertexCount;
            return d;
        }

        /// <summary>The buildings and walls of one cell only. Thread-safe.</summary>
        public static MeshSink GenerateCell(CityConfig cfg, List<Building> buildings, List<Wall> walls)
        {
            var sink = new MeshSink();
            foreach (var w in walls) sink.Box(cfg.wall, w.rect, 0f, w.height, 3f);
            foreach (var b in buildings) BuildBuilding(b, cfg, sink);
            return sink;
        }

        static float Parapet(Building b) => b.kind == BuildingKind.Villa ? 0.6f : b.kind == BuildingKind.Tower ? 1.5f : 1.0f;

        public static void ApplyGeometry(SectorData d, Transform root, bool preview)
        {
            foreach (var _ in ApplyGeometrySteps(d, root, preview)) { }
        }

        /// <summary>Creates one mesh per step (spread over frames by CitySector).</summary>
        public static IEnumerable<bool> ApplyGeometrySteps(SectorData d, Transform root, bool preview)
        {
            var geo = new GameObject("Geometry");
            geo.transform.SetParent(root, false);
            if (preview) geo.hideFlags = HideFlags.DontSave;
            foreach (var step in d.ground.EmitSteps(geo.transform, "Ground", LayerMask.NameToLayer(GameLayers.Road), false, preview)) yield return step;
            foreach (var step in d.builds.EmitSteps(geo.transform, "Buildings", LayerMask.NameToLayer(GameLayers.Building), true, preview)) yield return step;
        }

        public static void ApplyColliders(SectorData d, Transform root, bool preview)
        {
            var g = NewColliderHost(root, "Colliders_Ground", GameLayers.Road, preview);
            foreach (var c in d.colGround) { var bc = g.AddComponent<BoxCollider>(); bc.center = c.center; bc.size = c.size; }
            var b = NewColliderHost(root, "Colliders_Buildings", GameLayers.Building, preview);
            foreach (var c in d.colBuild) { var bc = b.AddComponent<BoxCollider>(); bc.center = c.center; bc.size = c.size; }
        }

        static GameObject NewColliderHost(Transform root, string name, string layer, bool preview)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer(layer) };
            go.transform.SetParent(root, false);
            if (preview) go.hideFlags = HideFlags.DontSave;
            return go;
        }

        static void AddBox(List<ColBox> list, RectF r, float y0, float y1)
        {
            list.Add(new ColBox { center = new Vector3(r.Center.x, (y0 + y1) * 0.5f, r.Center.y), size = new Vector3(r.W, Mathf.Max(0.02f, y1 - y0), r.D) });
        }

        // ================================================================ land, coast, patches
        static void BuildLand(CityLayout L, CityConfig cfg, RectF s, MeshSink g, List<ColBox> col)
        {
            var land = s.Intersect(new RectF(L.bounds.x0, L.bounds.z0, L.bounds.x1, L.coastZ));
            if (land.Valid)
            {
                g.Floor(cfg.concrete, land, 0f, 6f);
                AddBox(col, land, -1f, RoadY);
                // Sea wall along the coast where there is no beach (beach slopes into the water instead).
                if (s.z0 < L.coastZ && s.z1 >= L.coastZ)
                {
                    foreach (var span in Subtract(new Vector2(land.x0, land.x1), new Vector2(L.beach.x0, L.beach.x1)))
                        g.QuadWorld(cfg.kerb, new Vector3(span.y, -3f, L.coastZ), new Vector3(span.x, -3f, L.coastZ), new Vector3(span.x, 0f, L.coastZ), new Vector3(span.y, 0f, L.coastZ), 3f, true);
                    var bx = new Vector2(Mathf.Max(land.x0, L.beach.x0), Mathf.Min(land.x1, L.beach.x1));
                    if (bx.y > bx.x)
                        g.QuadWorld(cfg.sand, new Vector3(bx.x, 0.02f, L.coastZ), new Vector3(bx.y, 0.02f, L.coastZ), new Vector3(bx.y, -2.5f, L.coastZ + 35f), new Vector3(bx.x, -2.5f, L.coastZ + 35f), 8f);
                }
            }
            foreach (var p in L.grounds)
            {
                var r = p.rect.Intersect(s);
                if (!r.Valid) continue;
                float tile = p.kind == GroundKind.Cobbles || p.kind == GroundKind.Plaza ? 1.4f : p.kind == GroundKind.Sand ? 8f : p.kind == GroundKind.Grass ? 4f : 3f;
                g.Floor(cfg.Ground(p.kind), r, p.y, tile);
                float bottom = p.depthBelow > 0 ? p.y - p.depthBelow : 0f;
                if (p.y - bottom > 0.04f)
                    g.Sides(p.kind == GroundKind.Docks ? cfg.docks : cfg.kerb, r, bottom, p.y, 3f,
                        Mathf.Approximately(r.z0, p.rect.z0), Mathf.Approximately(r.x1, p.rect.x1), Mathf.Approximately(r.z1, p.rect.z1), Mathf.Approximately(r.x0, p.rect.x0));
                if (p.y > RoadY + 0.01f) AddBox(col, r, bottom, p.y);
            }
        }

        static IEnumerable<Vector2> Subtract(Vector2 a, Vector2 cut)
        {
            if (cut.y <= a.x || cut.x >= a.y) { yield return a; yield break; }
            if (cut.x > a.x) yield return new Vector2(a.x, cut.x);
            if (cut.y < a.y) yield return new Vector2(cut.y, a.y);
        }

        // ================================================================ roads
        static bool BuildRoad(Road r, CityConfig cfg, RectF s, MeshSink g, List<ColBox> col)
        {
            bool any = false;
            float sa0 = r.horizontal ? s.x0 : s.z0, sa1 = r.horizontal ? s.x1 : s.z1;
            float sc0 = r.horizontal ? s.z0 : s.x0, sc1 = r.horizontal ? s.z1 : s.x1;
            if (r.c < sc0 || r.c >= sc1) return false; // a road belongs to the sector containing its centre line
            foreach (var piece in r.Pieces())
            {
                float a0 = Mathf.Max(piece.x, sa0), a1 = Mathf.Min(piece.y, sa1);
                if (a1 - a0 < 0.05f) continue;
                any = true;
                for (float a = a0; a < a1 - 0.01f; a += 25f)
                {
                    float b = Mathf.Min(a + 25f, a1);
                    var A = r.At(a, -r.Half, RoadY); var B = r.At(b, -r.Half, RoadY); var C = r.At(b, r.Half, RoadY); var D = r.At(a, r.Half, RoadY);
                    if (r.horizontal) g.QuadWorld(cfg.asphalt, A, B, C, D, 7f); else g.QuadWorld(cfg.asphalt, A, D, C, B, 7f);
                }
                if (r.HasMedian) BuildMedian(r, a0, a1, piece, cfg, g, col);
                BuildMarkings(r, a0, a1, piece, cfg, g);
            }
            return any;
        }

        static void BuildMedian(Road r, float a0, float a1, Vector2 piece, CityConfig cfg, MeshSink g, List<ColBox> col)
        {
            const float half = 1.6f;
            var spans = new List<Vector2> { new(Mathf.Max(a0, piece.x + 3), Mathf.Min(a1, piece.y - 3)) };
            foreach (var c in r.crossings)
            {
                var next = new List<Vector2>();
                foreach (var sp in spans) next.AddRange(Subtract(sp, new Vector2(c.x - c.y - 4, c.x + c.y + 4)));
                spans = next;
            }
            foreach (var sp in spans)
            {
                if (sp.y - sp.x < 2) continue;
                var rect = r.horizontal ? new RectF(sp.x, r.c - half, sp.y, r.c + half) : new RectF(r.c - half, sp.x, r.c + half, sp.y);
                g.Floor(cfg.grass, rect, 0.22f, 3f);
                g.Sides(cfg.kerb, rect, RoadY, 0.22f, 2f);
                AddBox(col, rect, 0f, 0.22f);
            }
        }

        static void BuildMarkings(Road r, float a0, float a1, Vector2 piece, CityConfig cfg, MeshSink g)
        {
            bool Skip(float a)
            {
                if (a < piece.x + 4 || a > piece.y - 4) return true;
                foreach (var c in r.crossings) if (Mathf.Abs(a - c.x) < c.y + 5) return true;
                return false;
            }
            void Dash(float across, float width, float dash, float gap)
            {
                for (float a = Mathf.Ceil(a0 / (dash + gap)) * (dash + gap); a < a1; a += dash + gap)
                {
                    if (Skip(a) || Skip(a + dash)) continue;
                    Strip(r, a, Mathf.Min(a + dash, a1), across, width, cfg.marking, g);
                }
            }
            switch (r.kind)
            {
                case RoadKind.Street: Dash(0f, 0.15f, 3f, 5f); break;
                case RoadKind.Highway: Dash(-r.width / 4, 0.15f, 4f, 8f); Dash(r.width / 4, 0.15f, 4f, 8f); Dash(-0.25f, 0.12f, 6f, 0.5f); Dash(0.25f, 0.12f, 6f, 0.5f); break;
                default: float lane = (r.Half + 1.6f) * 0.5f; Dash(-lane, 0.15f, 3f, 6f); Dash(lane, 0.15f, 3f, 6f); break;
            }
            // Zebra crossings next to each crossing road, and at piece ends that touch another road.
            void Zebra(float at)
            {
                if (at < a0 || at > a1) return;
                float limit = r.Half - 0.6f;
                for (float x = -limit; x < limit; x += 1.0f)
                {
                    if (r.HasMedian && Mathf.Abs(x) < 1.9f) continue;
                    Strip(r, at - 1.5f, at + 1.5f, x + 0.25f, 0.5f, cfg.marking, g);
                }
            }
            foreach (var c in r.crossings) { Zebra(c.x - c.y - 2.5f); Zebra(c.x + c.y + 2.5f); }
            foreach (var cut in r.cuts)
            {
                if (Mathf.Abs(cut.x - piece.y) < 0.1f) Zebra(piece.y - 2.5f);
                if (Mathf.Abs(cut.y - piece.x) < 0.1f) Zebra(piece.x + 2.5f);
            }
        }

        static void Strip(Road r, float a, float b, float across, float width, Material m, MeshSink g)
        {
            if (b - a < 0.05f) return;
            var A = r.At(a, across - width / 2, MarkY); var B = r.At(b, across - width / 2, MarkY);
            var C = r.At(b, across + width / 2, MarkY); var D = r.At(a, across + width / 2, MarkY);
            if (r.horizontal) g.Quad(m, A, B, C, D, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            else g.Quad(m, A, D, C, B, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        // ================================================================ blocks (raised slab: sidewalk ring + inner ground)
        static void BuildBlock(Block b, CityConfig cfg, MeshSink g, List<ColBox> col)
        {
            var r = b.rect; float w = b.sidewalk;
            var inner = r.Inset(w);
            if (b.zone == Zone.Place || b.zone == Zone.Park)
            {
                g.Floor(cfg.Ground(b.inner), r, SlabY, b.inner == GroundKind.Grass ? 4f : 1.4f);
                if (b.zone == Zone.Park)
                {   // paved paths crossing the park
                    var c = r.Center;
                    g.Floor(cfg.plaza, new RectF(r.x0, c.y - 2, r.x1, c.y + 2), SlabY + 0.01f, 1.4f);
                    g.Floor(cfg.plaza, new RectF(c.x - 2, r.z0, c.x + 2, r.z1), SlabY + 0.012f, 1.4f);
                }
            }
            else
            {
                g.Floor(cfg.sidewalk, new RectF(r.x0, r.z0, r.x1, r.z0 + w), SlabY, 2f);
                g.Floor(cfg.sidewalk, new RectF(r.x0, r.z1 - w, r.x1, r.z1), SlabY, 2f);
                g.Floor(cfg.sidewalk, new RectF(r.x0, r.z0 + w, r.x0 + w, r.z1 - w), SlabY, 2f);
                g.Floor(cfg.sidewalk, new RectF(r.x1 - w, r.z0 + w, r.x1, r.z1 - w), SlabY, 2f);
                if (inner.Valid) g.Floor(cfg.Ground(b.inner), inner, SlabY, b.inner == GroundKind.Grass ? 4f : b.inner == GroundKind.Plaza ? 1.4f : 5f);
            }
            g.Sides(cfg.kerb, r, RoadY, SlabY, 1f);
            AddBox(col, r, 0f, SlabY);
        }

        // ================================================================ buildings
        static readonly int[] SideBits = { 1, 2, 4, 8 };

        static void BuildBuilding(Building b, CityConfig cfg, MeshSink sink)
        {
            var rnd = new System.Random(b.seed);
            var mat = cfg.Facade(b.style, b.tint);
            var r = b.rect;
            float y0 = b.baseY, H = b.Height, top = y0 + H;
            float par = Parapet(b);
            float roofY = top + par - 0.3f;
            var corners = new[] { new Vector3(r.x0, 0, r.z0), new Vector3(r.x1, 0, r.z0), new Vector3(r.x1, 0, r.z1), new Vector3(r.x0, 0, r.z1) };
            var outward = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            bool allSides = b.kind == BuildingKind.Tower || b.kind == BuildingKind.MedinaHouse || b.kind == BuildingKind.Villa || b.kind == BuildingKind.Warehouse;

            for (int k = 0; k < 4; k++)
            {
                Vector3 p0 = corners[k], p1 = corners[(k + 1) % 4];
                float len = Vector3.Distance(p0, p1);
                if (len < 0.5f) continue;
                Vector3 dir = (p1 - p0) / len, n = outward[k];
                bool street = allSides || (b.streetSides & SideBits[k]) != 0;
                if (!street)
                {   // courtyard side: one plain plaster face (rarely seen)
                    var t = FacadeAtlas.Tile(3, 1);
                    sink.Quad(mat, P(p0, y0), P(p1, y0), P(p1, top + par), P(p0, top + par),
                        new Vector2(t.xMin, t.yMin), new Vector2(t.xMax, t.yMin), new Vector2(t.xMax, t.yMax), new Vector2(t.xMin, t.yMax));
                    continue;
                }
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / 3.3f));
                float bw = len / bays;
                var columns = new int[bays];
                for (int i = 0; i < bays; i++) columns[i] = PickUpper(b, rnd, i, bays);
                var picks = new int[b.floors, bays];
                for (int f = 0; f < b.floors; f++) for (int i = 0; i < bays; i++)
                    picks[f, i] = f == 0 ? PickGround(b, rnd, street, k) : (rnd.NextDouble() < 0.08 ? PickUpper(b, rnd, i, bays) : columns[i]);
                bool cornice = (b.style == FacadeStyle.ArtDeco || b.style == FacadeStyle.Residential) && b.floors >= 2 && b.kind != BuildingKind.Villa;
                for (int f = 0; f < b.floors; f++)
                {
                    float yb = f == 0 ? y0 : y0 + Building.GroundFloor + (f - 1) * Building.Floor;
                    float yt = f == 0 ? y0 + (b.kind == BuildingKind.Warehouse ? H : Building.GroundFloor) : yb + Building.Floor;
                    for (int i = 0; i < bays; i++)
                    {
                        int colIdx = picks[f, i];
                        bool balconyAbove = b.style == FacadeStyle.ArtDeco && f + 1 < b.floors && picks[f + 1, i] == 1;
                        float shade = balconyAbove ? 0.42f : cornice && f == 0 ? 0.68f : 1f;
                        var t = FacadeAtlas.Tile(colIdx, f == 0 ? 0 : 1);
                        Vector3 a = p0 + dir * (bw * i), c = p0 + dir * (bw * (i + 1));
                        var open = FacadeAtlas.Opening(b.style, colIdx, f == 0 ? 0 : 1, out float depth);
                        if (depth > 0f) sink.Opening(mat, P(a, yb), P(c, yb), P(c, yt), P(a, yt), t, open, depth, FacadeAtlas.Tile(3, 1, 0.4f, 0.5f), shade);
                        else sink.Quad(mat, P(a, yb), P(c, yb), P(c, yt), P(a, yt),
                            new Vector2(t.xMin, t.yMin), new Vector2(t.xMax, t.yMin), new Vector2(t.xMax, t.yMax), new Vector2(t.xMin, t.yMax), new Vector4(1f, 1f, shade, shade));
                        if (f > 0 && b.style == FacadeStyle.ArtDeco && colIdx == 1) Balcony(sink, mat, a, c, n, yb);
                    }
                }
                // parapet band
                var pt = FacadeAtlas.Tile(3, 1, 0f, 0.3f);
                sink.Quad(mat, P(p0, top), P(p1, top), P(p1, top + par), P(p0, top + par),
                    new Vector2(pt.xMin, pt.yMin), new Vector2(pt.xMax, pt.yMin), new Vector2(pt.xMax, pt.yMax), new Vector2(pt.xMin, pt.yMax));
                // cornice above the ground floor (art deco / residential)
                if (cornice)
                {
                    float cy = y0 + Building.GroundFloor;
                    Trim(sink, mat, p0, p1, n, cy - 0.05f, cy + 0.3f, 0.25f);
                    if (b.style == FacadeStyle.ArtDeco) Trim(sink, mat, p0, p1, n, top - 0.1f, top + 0.25f, 0.35f);
                }
            }
            // roof + inner parapet faces
            sink.Floor(cfg.roof, r, roofY, 4f);
            var ir = r.Inset(0.25f);
            if (ir.Valid)
            {
                // inward-facing parapet (reverse sides of the inset rectangle)
                sink.QuadWorld(cfg.roof, new Vector3(ir.x1, roofY, ir.z0), new Vector3(ir.x0, roofY, ir.z0), new Vector3(ir.x0, top + par, ir.z0), new Vector3(ir.x1, top + par, ir.z0), 3f, true);
                sink.QuadWorld(cfg.roof, new Vector3(ir.x1, roofY, ir.z1), new Vector3(ir.x1, roofY, ir.z0), new Vector3(ir.x1, top + par, ir.z0), new Vector3(ir.x1, top + par, ir.z1), 3f, true);
                sink.QuadWorld(cfg.roof, new Vector3(ir.x0, roofY, ir.z1), new Vector3(ir.x1, roofY, ir.z1), new Vector3(ir.x1, top + par, ir.z1), new Vector3(ir.x0, top + par, ir.z1), 3f, true);
                sink.QuadWorld(cfg.roof, new Vector3(ir.x0, roofY, ir.z0), new Vector3(ir.x0, roofY, ir.z1), new Vector3(ir.x0, top + par, ir.z1), new Vector3(ir.x0, top + par, ir.z0), 3f, true);
                sink.Floor(cfg.roof, new RectF(r.x0, r.z0, r.x1, r.z0 + 0.25f), top + par, 2f);
                sink.Floor(cfg.roof, new RectF(r.x0, r.z1 - 0.25f, r.x1, r.z1), top + par, 2f);
                sink.Floor(cfg.roof, new RectF(r.x0, r.z0 + 0.25f, r.x0 + 0.25f, r.z1 - 0.25f), top + par, 2f);
                sink.Floor(cfg.roof, new RectF(r.x1 - 0.25f, r.z0 + 0.25f, r.x1, r.z1 - 0.25f), top + par, 2f);
            }
            // rooftop clutter: water tanks and AC units (very Casablanca)
            int clutter = b.kind == BuildingKind.Tower ? 3 : rnd.Next(0, 4);
            for (int i = 0; i < clutter && r.W > 6 && r.D > 6; i++)
            {
                float cx = Mathf.Lerp(r.x0 + 2, r.x1 - 2, (float)rnd.NextDouble()), cz = Mathf.Lerp(r.z0 + 2, r.z1 - 2, (float)rnd.NextDouble());
                bool tank = rnd.NextDouble() < 0.5;
                float s = tank ? 0.8f : 0.6f, h = tank ? 1.4f : 0.8f;
                sink.Box(cfg.roof, new RectF(cx - s, cz - s, cx + s, cz + s), roofY, roofY + h, 2f);
            }
            if (b.kind == BuildingKind.Tower)
            {   // crown: technical floor set back
                var crown = r.Inset(Mathf.Min(r.W, r.D) * 0.2f);
                sink.Box(cfg.roof, crown, roofY, roofY + 4f, 3f);
            }
        }

        static Vector3 P(Vector3 xz, float y) => new(xz.x, y, xz.z);

        static int PickUpper(Building b, System.Random rnd, int i, int bays)
        {
            double x = rnd.NextDouble();
            switch (b.style)
            {
                case FacadeStyle.ArtDeco: return x < 0.42 ? 0 : x < 0.72 ? 1 : x < 0.9 ? 2 : 3;
                case FacadeStyle.Medina: return x < 0.25 ? 0 : x < 0.4 ? 1 : x < 0.55 ? 2 : 3;
                case FacadeStyle.Modern: return b.kind == BuildingKind.Warehouse ? 3 : x < 0.7 ? 0 : x < 0.9 ? 1 : 2;
                default: return x < 0.45 ? 0 : x < 0.7 ? 1 : x < 0.9 ? 2 : 3;
            }
        }

        static int PickGround(Building b, System.Random rnd, bool street, int side)
        {
            double x = rnd.NextDouble();
            if (b.kind == BuildingKind.Warehouse) return x < 0.5 ? 2 : 3;
            if (b.kind == BuildingKind.Villa) return x < 0.2 ? 2 : 3;
            if (b.style == FacadeStyle.Medina) return x < 0.18 ? 0 : x < 0.32 ? 1 : x < 0.42 ? 2 : 3;
            if (b.kind == BuildingKind.Tower) return x < 0.7 ? 0 : 1;
            return x < 0.35 ? 0 : x < 0.6 ? 1 : x < 0.75 ? 2 : 3;
        }

        static void Trim(MeshSink sink, Material m, Vector3 p0, Vector3 p1, Vector3 n, float y0, float y1, float depth)
        {
            var t = FacadeAtlas.Tile(3, 1, 0.4f, 0.5f);
            Vector3 dir = (p1 - p0).normalized;
            Box(sink, m, P(p0, y0) - dir * depth, P(p1, y1) + dir * depth + n * depth, t);
        }

        static void Balcony(MeshSink sink, Material m, Vector3 a, Vector3 c, Vector3 n, float yb)
        {
            var t = FacadeAtlas.Tile(3, 1, 0.4f, 0.5f);
            Vector3 dir = (c - a).normalized;
            Vector3 s0 = a + dir * 0.35f, s1 = c - dir * 0.35f;
            const float depth = 0.85f;
            // slab
            Box(sink, m, P(s0, yb - 0.12f), P(s1, yb + 0.02f) + n * depth, t);
            // solid art-deco parapet
            Box(sink, m, P(s0, yb + 0.02f) + n * (depth - 0.1f), P(s1, yb + 1.0f) + n * depth, t);
            Box(sink, m, P(s0, yb + 0.02f), P(s0, yb + 1.0f) + n * depth + dir * 0.1f, t);
            Box(sink, m, P(s1, yb + 0.02f) - dir * 0.1f, P(s1, yb + 1.0f) + n * depth, t);
        }

        static void Box(MeshSink sink, Material m, Vector3 p, Vector3 q, Rect uv) => sink.BoxTile(m, Vector3.Min(p, q), Vector3.Max(p, q), uv);

        // ================================================================ props
        public static int ApplyProps(SectorData d, CityConfig cfg, Transform root, bool preview)
        {
            foreach (var _ in ApplyPropsSteps(d, cfg, root, preview, int.MaxValue)) { }
            return d.props.Count;
        }

        /// <summary>Creates the prop objects, yielding every batch objects.</summary>
        public static IEnumerable<bool> ApplyPropsSteps(SectorData d, CityConfig cfg, Transform root, bool preview, int batch)
        {
            var host = new GameObject("Props");
            host.transform.SetParent(root, false);
            if (preview) host.hideFlags = HideFlags.DontSave;
            int count = 0;
            foreach (var p in d.props)
            {
                if (p.kind == PropKind.Taxi && cfg.taxiPrefab != null)
                {   // a real, drivable car (sleeps as a kinematic body until someone gets in)
                    if (CityRuntime.IsSpotTaken(p.pos)) continue;
                    // the same spot always gets the same car, however often its sector streams in
                    var rng = new System.Random(unchecked(Mathf.RoundToInt(p.pos.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.pos.z * 10f) * 19349663 ^ cfg.seed));
                    var car = cfg.SpawnCar(cfg.PickCar(rng, true), rng, p.pos, Quaternion.Euler(0, p.yaw, 0), host.transform);
                    if (preview) foreach (var t in car.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
                    var spot = p.pos;
                    var vc = car.GetComponent<GTA.Vehicles.VehicleController>();
                    if (vc != null) vc.FirstDriven += _ => CityRuntime.TakeSpot(spot);
                    count++;
                    if (count % batch == 0) yield return true;
                    continue;
                }
                var asset = cfg.props[(int)p.kind];
                if (asset == null || asset.mesh == null || asset.materials == null) continue;
                var go = new GameObject(p.kind.ToString()) { layer = LayerMask.NameToLayer(GameLayers.Prop) };
                go.transform.SetParent(host.transform, false);
                go.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0, p.yaw, 0));
                go.transform.localScale = Vector3.one * p.scale;
                go.AddComponent<MeshFilter>().sharedMesh = asset.mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = asset.materials;
                mr.shadowCastingMode = p.kind == PropKind.Bench ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (preview) go.hideFlags = HideFlags.DontSave;
                if (asset.colliders != null)
                    foreach (var bnd in asset.colliders)
                    {
                        var bc = go.AddComponent<BoxCollider>();
                        bc.center = bnd.center; bc.size = bnd.size;
                    }
                count++;
                if (count % batch == 0) yield return true;
            }
        }
    }
}
