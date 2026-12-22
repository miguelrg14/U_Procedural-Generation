// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.City
{
    /// <summary> What the shader does with a surface, kept in the alpha of its colour </summary>
    public enum Surface { Wall, Shop, Roof, Ground, Road, Water, Tree, Light }

    /// <summary>
    ///     Turns a plan into triangles, all in one mesh. The first texture coordinate is metres along and up a wall, for
    ///     the shader to lay the windows; the second, a number of its own for each building and how late it rises.
    /// </summary>
    public sealed class CityMesh
    {
        readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> along = new List<Vector2>(), own = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        Vector2 mark;

        static readonly Color[] Plaster =
        {
            new Color(0.80f, 0.74f, 0.64f), new Color(0.72f, 0.60f, 0.48f), new Color(0.63f, 0.42f, 0.33f), new Color(0.78f, 0.78f, 0.75f), new Color(0.58f, 0.60f, 0.60f), new Color(0.82f, 0.70f, 0.52f),
        };
        static readonly Color[] Glass = { new Color(0.34f, 0.42f, 0.5f), new Color(0.44f, 0.5f, 0.54f), new Color(0.27f, 0.32f, 0.38f), new Color(0.6f, 0.62f, 0.63f) };
        static readonly Color[] Tiles = { new Color(0.55f, 0.27f, 0.18f), new Color(0.46f, 0.25f, 0.19f), new Color(0.34f, 0.33f, 0.35f) };

        const float FloorHeight = 3.3f, Kerb = 0.16f;

        public static Mesh Build(CityPlan plan)
        {
            var m = new CityMesh();
            float r = plan.Settings.Radius;
            m.Flat(Disc(r + 9), 0, new Color(0.17f, 0.175f, 0.185f), Surface.Road);
            foreach (var water in plan.OpenWater) m.Flat(water.Points, 0.05f, new Color(0.08f, 0.2f, 0.26f), Surface.Water);
            foreach (var (plot, green) in plan.Ground)
            {
                m.Flat(plot.Points, Kerb, new Color(0.47f, 0.46f, 0.44f), Surface.Ground, 0);
                if (!green) continue;
                var lawn = plot.Inset(side => side < 0 ? 0 : CityPlan.Pavement);
                if (lawn != null) m.Flat(lawn.Points, Kerb + 0.05f, new Color(0.26f, 0.36f, 0.17f), Surface.Ground);
            }
            m.Lines(plan.Streets);
            foreach (var building in plan.Buildings) m.Add(building, r);
            var random = new System.Random(plan.Settings.Seed);
            foreach (var tree in plan.Trees) m.Tree(tree, random, r);
            return m.Finish();
        }

        Mesh Finish()
        {
            var mesh = new Mesh { name = "City", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, along);
            mesh.SetUVs(1, own);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<Vector2> Disc(float radius)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < 128; i++) points.Add(new Vector2(Mathf.Cos(i * Mathf.PI / 64), Mathf.Sin(i * Mathf.PI / 64)) * radius);
            return points;
        }

        int Vertex(Vector3 p, Vector3 n, Color color, Surface surface, Vector2 uv)
        {
            positions.Add(p);
            normals.Add(n);
            color.a = ((int)surface + 0.5f) / 8f;
            colors.Add(color);
            along.Add(uv);
            own.Add(mark);
            return positions.Count - 1;
        }

        void Flat(List<Vector2> points, float height, Color color, Surface surface, float edge = -1)
        {
            int first = positions.Count;
            foreach (var p in points) Vertex(new Vector3(p.x, height, p.y), Vector3.up, color, surface, p);
            // Seen from above, counter-clockwise on the plan is clockwise for Unity, whose z goes away from the viewer
            for (int i = 1; i + 1 < points.Count; i++)
            {
                triangles.Add(first);
                triangles.Add(first + i + 1);
                triangles.Add(first + i);
            }
            if (edge < 0) return;
            Walls(points, edge, height, color * 0.8f, surface);
        }

        void Walls(List<Vector2> points, float from, float to, Color color, Surface surface)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Count], way = b - a;
                float length = way.magnitude;
                if (length < 0.05f) continue;
                var normal = new Vector3(way.y, 0, -way.x) / length;
                int v = Vertex(new Vector3(a.x, from, a.y), normal, color, surface, new Vector2(0, from));
                Vertex(new Vector3(b.x, from, b.y), normal, color, surface, new Vector2(length, from));
                Vertex(new Vector3(b.x, to, b.y), normal, color, surface, new Vector2(length, to));
                Vertex(new Vector3(a.x, to, a.y), normal, color, surface, new Vector2(0, to));
                triangles.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
            }
        }

        void Lines(StreetGraph streets)
        {
            var white = new Color(0.62f, 0.62f, 0.58f);
            for (int a = 0; a < streets.Nodes.Count; a++)
                foreach (var (b, road) in streets.Links[a])
                {
                    if (b < a || road == Road.Street) continue;
                    Vector2 p = streets.Nodes[a], q = streets.Nodes[b], way = (q - p).normalized;
                    // No paint across a junction
                    if (streets.Links[a].Count > 2) p += way * 9;
                    if (streets.Links[b].Count > 2) q -= way * 9;
                    if (Vector2.Dot(q - p, way) < 1) continue;
                    var side = new Vector2(-way.y, way.x) * 0.14f;
                    Flat(new List<Vector2> { p - side, q - side, q + side, p + side }, 0.03f, white, Surface.Ground);
                }
        }

        void Add(Building b, float radius)
        {
            var random = new System.Random(b.Seed);
            float Next(float a, float c) => a + (float)random.NextDouble() * (c - a);
            var center = b.Base.Center;
            mark = new Vector2(b.Seed % 1000 / 1000f, center.magnitude / radius);
            float top = b.Floors * FloorHeight + 0.6f;
            switch (b.Kind)
            {
                case BuildingKind.House:
                {
                    var wall = Plaster[random.Next(Plaster.Length)];
                    Walls(b.Base.Points, Kerb, top, wall, Surface.Wall);
                    Hip(b.Base, top, Tiles[random.Next(Tiles.Length)], center);
                    break;
                }
                case BuildingKind.Block:
                {
                    var wall = Plaster[random.Next(Plaster.Length)] * Next(0.85f, 1.05f);
                    float street = Kerb + 4.2f;
                    Walls(b.Base.Points, Kerb, street, wall * 0.8f, Surface.Shop);
                    Walls(b.Base.Points, street, top + 1, wall, Surface.Wall);
                    Top(b.Base, top + 1, new Color(0.42f, 0.4f, 0.38f) * Next(0.8f, 1.2f), random);
                    break;
                }
                default:
                {
                    // A tower steps back as it goes up
                    var wall = Glass[random.Next(Glass.Length)];
                    var tier = b.Base;
                    float at = Kerb, base_ = Mathf.Min(top * 0.3f, Next(9, 20));
                    Walls(tier.Points, at, at + 5, wall * 0.7f, Surface.Shop);
                    Walls(tier.Points, at + 5, base_, wall, Surface.Wall);
                    Top(tier, base_, new Color(0.4f, 0.4f, 0.4f), random, false);
                    int tiers = 1 + random.Next(3);
                    for (int i = 0; i < tiers; i++)
                    {
                        var (_, _, width) = tier.Box();
                        float step = i == 0 ? Next(2, Mathf.Max(2.1f, width * 0.16f)) : Next(1.2f, Mathf.Max(1.3f, width * 0.12f));
                        var inner = tier.Inset(_ => step);
                        if (inner == null || inner.Box().width < 9) break;
                        tier = inner;
                        float to = i == tiers - 1 ? top : Mathf.Lerp(base_, top, Next(0.45f, 0.8f));
                        Walls(tier.Points, base_, to, wall, Surface.Wall);
                        Top(tier, to, new Color(0.38f, 0.38f, 0.4f), random, i == tiers - 1);
                        base_ = to;
                    }
                    if (b.Floors > 30)
                    {
                        // A mast, with the red light that keeps aeroplanes away
                        var c = tier.Center;
                        Box(c, 0.35f, base_, base_ + 14, new Color(0.5f, 0.5f, 0.52f), Surface.Roof);
                        Box(c, 0.55f, base_ + 14, base_ + 15, new Color(1f, 0.12f, 0.08f), Surface.Light);
                    }
                    break;
                }
            }
            mark = Vector2.zero;
        }

        void Box(Vector2 c, float half, float from, float to, Color color, Surface surface)
        {
            var points = new List<Vector2> { c + new Vector2(-half, -half), c + new Vector2(half, -half), c + new Vector2(half, half), c + new Vector2(-half, half) };
            Walls(points, from, to, color, surface);
            Flat(points, to, color, surface);
        }

        /// <summary> A flat roof, and sometimes the machinery on it </summary>
        void Top(Plot plot, float height, Color color, System.Random random, bool machines = true)
        {
            Flat(plot.Points, height, color, Surface.Roof);
            var (way, length, width) = plot.Box();
            if (!machines || width < 9) return;
            var hut = plot.Inset(_ => width * (0.3f + 0.08f * (float)random.NextDouble()));
            if (hut == null || hut.Area < 6) return;
            Walls(hut.Points, height, height + 2.6f, color * 1.15f, Surface.Roof);
            Flat(hut.Points, height + 2.6f, color * 1.1f, Surface.Roof);
        }

        /// <summary> A roof that slopes from every side up to a smaller copy of the outline </summary>
        void Hip(Plot plot, float height, Color color, Vector2 center)
        {
            var (way, length, width) = plot.Box();
            float rise = width * 0.3f;
            var ridge = new List<Vector2>();
            foreach (var p in plot.Points)
            {
                // Drawn in fully across the house, and less along it: that leaves a ridge
                var d = p - center;
                float a = Vector2.Dot(d, way);
                ridge.Add(center + way * (a * Mathf.Clamp01(1 - width / length)));
            }
            for (int i = 0; i < plot.Points.Count; i++)
            {
                int k = (i + 1) % plot.Points.Count;
                Vector3 a = At(plot.Points[i], height), b = At(plot.Points[k], height), c = At(ridge[k], height + rise), d = At(ridge[i], height + rise);
                var normal = Vector3.Cross(c - a, b - a).normalized;
                if (normal.y < 0) normal = -normal;
                int v = Vertex(a, normal, color, Surface.Roof, Vector2.zero);
                Vertex(b, normal, color, Surface.Roof, Vector2.zero);
                Vertex(c, normal, color, Surface.Roof, Vector2.zero);
                Vertex(d, normal, color, Surface.Roof, Vector2.zero);
                triangles.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
            }
        }

        static Vector3 At(Vector2 p, float height) => new Vector3(p.x, height, p.y);

        /// <summary> A trunk nobody will look at and two uneven rings of leaves </summary>
        void Tree(Vector2 at, System.Random random, float cityRadius)
        {
            mark = new Vector2((float)random.NextDouble(), at.magnitude / cityRadius);
            float size = 1.5f + 1.3f * (float)random.NextDouble(), turn = (float)random.NextDouble() * 6;
            var color = Color.Lerp(new Color(0.17f, 0.29f, 0.11f), new Color(0.33f, 0.41f, 0.15f), (float)random.NextDouble());
            const int sides = 6;
            float[] heights = { 1.1f, 2.1f, 3.6f, 4.5f }, widths = { 0.45f, 1.05f, 0.8f, 0.05f };
            int first = positions.Count;
            for (int ring = 0; ring < 4; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = turn + (i + ring * 0.5f) * Mathf.PI * 2 / sides;
                    var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var normal = (way + Vector3.up * (ring - 1.2f) * 0.6f).normalized;
                    Vertex(At(at, Kerb + heights[ring] * size * 0.62f) + way * (widths[ring] * size), normal, color * (0.75f + 0.12f * ring), Surface.Tree, Vector2.zero);
                }
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + ring * sides + i, b = first + ring * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            mark = Vector2.zero;
        }

        /// <summary> A car 4.2 m long facing +z, with its lights </summary>
        public static Mesh Car(Color color)
        {
            var m = new CityMesh();
            void Slab(float x, float z0, float z1, float y0, float y1, Color c, Surface s)
            {
                var points = new List<Vector2> { new Vector2(-x, z0), new Vector2(x, z0), new Vector2(x, z1), new Vector2(-x, z1) };
                m.Walls(points, y0, y1, c, s);
                m.Flat(points, y1, c, s);
            }
            Slab(0.95f, -2.1f, 2.1f, 0.3f, 0.95f, color, Surface.Roof);
            Slab(0.82f, -1.3f, 0.9f, 0.95f, 1.5f, new Color(0.1f, 0.12f, 0.15f), Surface.Roof);
            Slab(0.85f, 2.1f, 2.2f, 0.5f, 0.85f, new Color(1f, 0.93f, 0.75f), Surface.Light);
            Slab(0.85f, -2.2f, -2.1f, 0.5f, 0.85f, new Color(1f, 0.08f, 0.04f), Surface.Light);
            return m.Finish();
        }
    }
}
