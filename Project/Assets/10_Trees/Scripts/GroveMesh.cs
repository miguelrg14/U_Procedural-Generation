// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.Trees
{
    /// <summary> Lists of vertices, filled away from the main thread and turned into a mesh on it </summary>
    public sealed class GroveMesh
    {
        readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> how = new List<Vector4>(), from = new List<Vector4>();
        readonly List<int> triangles = new List<int>();

        public int Vertices => positions.Count;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetUVs(0, how); mesh.SetUVs(1, from);
            mesh.SetTriangles(triangles, 0);
            // The shader moves vertices, so the box is given and not worked out
            mesh.bounds = new Bounds(Vector3.up * 8, new Vector3(80, 40, 80));
            return mesh;
        }

        void Vertex(Vector3 position, Vector3 normal, Color color, Vector4 h, Vector4 f)
        {
            positions.Add(position); normals.Add(normal); colors.Add(color); how.Add(h); from.Add(f);
        }

        static float When(Grove grove, int node) => grove.Born[node] / (float)Mathf.Max(1, grove.Rounds) * 0.95f;

        /// <summary> Thin branches move more, and those high up more than those near the ground </summary>
        static float Sway(Vector3 p) => 0.0016f * p.y * p.y + 0.004f * new Vector2(p.x, p.z).magnitude * Mathf.Min(1, p.y * 0.3f);

        /// <summary> A tube along each branch, that starts inside the one it grows from </summary>
        public static GroveMesh Bark(Grove grove)
        {
            var m = new GroveMesh();
            var chain = new List<int>();
            for (int start = 0; start < grove.Nodes.Count; start++)
            {
                int parent = grove.Parents[start];
                if (parent >= 0 && grove.Main[parent] == start) continue; // it belongs to a longer branch
                chain.Clear();
                if (parent >= 0) chain.Add(parent);
                for (int i = start; i >= 0; i = grove.Main[i]) chain.Add(i);
                if (chain.Count > 1) m.Tube(grove, chain, parent >= 0);
            }
            return m;
        }

        void Tube(Grove grove, List<int> chain, bool branch)
        {
            float thick = grove.Radii[chain[branch ? 1 : 0]];
            int sides = thick > 0.12f ? 12 : thick > 0.06f ? 8 : thick > 0.03f ? 5 : 3;
            Vector3 up = (grove.Nodes[chain[1]] - grove.Nodes[chain[0]]).normalized;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.x) < 0.8f ? Vector3.right : Vector3.forward).normalized;
            float along = 0;
            int before = -1, tree = grove.Tree[chain[0]];
            var color = new Color(0.33f, 0.225f, 0.145f, (tree + 0.5f) / 16);
            float own = tree * 0.137f;
            for (int k = 0; k < chain.Count; k++)
            {
                int node = chain[k];
                Vector3 p = grove.Nodes[node];
                if (k > 0) along += Vector3.Distance(p, grove.Nodes[chain[k - 1]]);
                Vector3 way = (grove.Nodes[chain[Mathf.Min(k + 1, chain.Count - 1)]] - grove.Nodes[chain[Mathf.Max(k - 1, branch ? 0 : 0)]]).normalized;
                if (way.sqrMagnitude > 0.5f) { side = (side - way * Vector3.Dot(side, way)).normalized; up = way; }
                Vector3 other = Vector3.Cross(up, side);
                float radius = branch && k == 0 ? Mathf.Min(grove.Radii[node] * 0.9f, grove.Radii[chain[1]] * 1.25f) : grove.Radii[node];
                if (k == chain.Count - 1) radius *= 0.3f;
                // The foot of the trunk opens out into roots
                float foot = branch ? 0 : Mathf.Exp(-p.y * 2.6f);
                int ring = positions.Count;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2 / sides;
                    Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    float r = radius * (1 + foot * (0.55f + 0.45f * Mathf.Sin(a * 5 + tree)));
                    Vertex(p + n * r, n, color, new Vector4(along, s / (float)sides * Mathf.Max(0.12f, thick * 3), Sway(p), own), new Vector4(p.x, p.y, p.z, When(grove, node)));
                }
                if (before >= 0)
                    for (int s = 0; s < sides; s++)
                    {
                        triangles.Add(before + s); triangles.Add(before + s + 1); triangles.Add(ring + s);
                        triangles.Add(before + s + 1); triangles.Add(ring + s + 1); triangles.Add(ring + s);
                    }
                before = ring;
            }
        }

        /// <summary> Leaves are kites of four vertices on the thin twigs. Their normals point out of the crown, for a soft shade </summary>
        public static GroveMesh Leaves(Grove grove, float density, float size)
        {
            var m = new GroveMesh();
            var random = new System.Random(grove.Settings.Seed + 11);
            float R() => (float)random.NextDouble();
            Vector3 Any() => new Vector3(R() * 2 - 1, R() * 2 - 1, R() * 2 - 1);
            var middle = new Vector3[grove.Feet.Length];
            for (int t = 0; t < middle.Length; t++) middle[t] = new Vector3(grove.Feet[t].x, grove.Settings.Height * 0.5f, grove.Feet[t].y);
            for (int i = 0; i < grove.Nodes.Count; i++)
            {
                if (grove.Radii[i] > 0.045f || grove.Parents[i] < 0) continue;
                float wanted = density * (grove.Main[i] < 0 ? 3.2f : 1.5f);
                int many = (int)wanted + (R() < wanted - (int)wanted ? 1 : 0), tree = grove.Tree[i];
                Vector3 p = grove.Nodes[i], twig = (p - grove.Nodes[grove.Parents[i]]).normalized, outside = (p - middle[tree]).normalized;
                for (int k = 0; k < many; k++)
                {
                    Vector3 way = (twig * 0.5f + Any() * 0.9f + Vector3.down * 0.25f + outside * 0.3f).normalized;
                    Vector3 across = Vector3.Cross(way, Any()).normalized, n = (outside * 1.1f + Vector3.up * 0.5f + Any() * 0.55f).normalized;
                    float s = size * (0.7f + 0.6f * R()), own = R();
                    Vector3 root = p + Any() * 0.05f;
                    float light = 0.8f + 0.4f * R();
                    var color = new Color(light, light, light, (tree + 0.5f) / 16);
                    var f = new Vector4(root.x, root.y, root.z, When(grove, i));
                    var h = new Vector4(0, 0, Sway(p), own);
                    int first = m.positions.Count;
                    m.Vertex(root, n, color * 0.8f + new Color(0, 0, 0, color.a * 0.2f), h, f);
                    m.Vertex(root + way * s * 0.45f + across * s * 0.3f, n, color, h, f);
                    m.Vertex(root + way * s, n, color, h, f);
                    m.Vertex(root + way * s * 0.45f - across * s * 0.3f, n, color, h, f);
                    m.triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
            }
            return m;
        }

        /// <summary> One small square for each point of light, that the shader turns to the camera and puts out when it is used </summary>
        public static GroveMesh Points(Grove grove)
        {
            var m = new GroveMesh();
            for (int i = 0; i < grove.Light.Length; i++)
            {
                Vector3 p = grove.Light[i];
                float until = grove.Used[i] == int.MaxValue ? 2 : grove.Used[i] / (float)Mathf.Max(1, grove.Rounds) * 0.95f;
                int first = m.positions.Count;
                for (int k = 0; k < 4; k++) m.Vertex(p, Vector3.up, Color.white, new Vector4(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1, 0, 0), new Vector4(p.x, p.y, p.z, until));
                m.triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
            return m;
        }

        public static GroveMesh Ground()
        {
            var m = new GroveMesh();
            const int sides = 48;
            m.Vertex(Vector3.zero, Vector3.up, Color.white, Vector4.zero, Vector4.zero);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                m.Vertex(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 60, Vector3.up, Color.white, Vector4.zero, Vector4.zero);
                if (i > 0) m.triangles.AddRange(new[] { 0, i + 1, i });
            }
            return m;
        }

        public static GroveMesh Grass(int blades)
        {
            var m = new GroveMesh();
            var random = new System.Random(3);
            float R() => (float)random.NextDouble();
            for (int i = 0; i < blades; i++)
            {
                float a = R() * Mathf.PI * 2, r = Mathf.Sqrt(R()) * 19, turn = R() * Mathf.PI, high = 0.1f + 0.16f * R();
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                var side = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * 0.018f;
                var lean = new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.14f;
                float light = 0.8f + R() * 0.4f;
                var color = new Color(light, light, light, 1);
                int first = m.positions.Count;
                var f = new Vector4(p.x, 0, p.z, 0);
                m.Vertex(p - side, Vector3.up, color, new Vector4(0, 0, 0, R()), f);
                m.Vertex(p + side, Vector3.up, color, new Vector4(0, 0, 0, R()), f);
                m.Vertex(p + Vector3.up * high + lean, Vector3.up, color, new Vector4(1, 0, 0.06f, R()), f);
                m.triangles.AddRange(new[] { first, first + 1, first + 2 });
            }
            return m;
        }
    }
}
