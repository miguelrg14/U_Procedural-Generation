// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Storybook
{
    /// <summary> What a surface is made of, for the shader </summary>
    public enum Stuff { Plain, Plaster, Leaf, Light, Stone, Wood, Cloth, Mark }

    /// <summary>
    ///     Writes pieces into a mesh. Every piece has a name that does not depend on where it is, and the moment when that name was
    ///     first seen goes in its vertices, so the shader makes only the new ones grow.
    /// </summary>
    public sealed class Mason
    {
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(); readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector4> kinds = new List<Vector4>(), births = new List<Vector4>(); readonly List<int> triangles = new List<int>();
        Dictionary<int, float> before = new Dictionary<int, float>(), after = new Dictionary<int, float>();
        Vector4 birth; Stuff stuff; Color32 color; float now; public int Pieces { get; private set; }

        public void Begin(Dictionary<int, float> known, float time)
        {
            points.Clear(); normals.Clear(); colors.Clear(); kinds.Clear(); births.Clear(); triangles.Clear();
            before = known; after = new Dictionary<int, float>(known.Count); now = time; Pieces = 0;
        }

        /// <summary> What was put this time, to pass to the next </summary>
        public Dictionary<int, float> End(Mesh mesh)
        {
            mesh.Clear(); mesh.indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetUVs(0, kinds); mesh.SetUVs(1, births); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return after;
        }

        public static int Name(int kind, int a = 0, int b = 0, int c = 0) => unchecked(((kind * 131 + a) * 8191 + b) * 8191 + c);

        /// <summary> A new piece: where it grows from, and how much later than what is under it </summary>
        public Mason Piece(int name, Vector3 from, Stuff of, Color paint, float wait = 0f)
        {
            if (!after.TryGetValue(name, out float born)) { born = before.TryGetValue(name, out float old) ? old : now + wait; after[name] = born; }
            birth = new Vector4(from.x, from.y, from.z, born); stuff = of; color = paint; Pieces++;
            return this;
        }

        public Mason As(Stuff of, Color paint) { stuff = of; color = paint; return this; }

        void Point(Vector3 p, Vector3 n, float u, float v, float sway) { points.Add(p); normals.Add(n); colors.Add(color); kinds.Add(new Vector4((float)stuff, u, v, sway)); births.Add(birth); }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float sway = 0f)
        {
            int k = points.Count; Point(a, n, 0f, 0f, sway); Point(b, n, 1f, 0f, sway); Point(c, n, 1f, 1f, sway); Point(d, n, 0f, 1f, sway);
            triangles.Add(k); triangles.Add(k + 1); triangles.Add(k + 2); triangles.Add(k); triangles.Add(k + 2); triangles.Add(k + 3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 n) { int k = points.Count; Point(a, n, 0f, 0f, 0f); Point(b, n, 1f, 0f, 0f); Point(c, n, 0.5f, 1f, 0f); triangles.Add(k); triangles.Add(k + 1); triangles.Add(k + 2); }

        /// <summary> A box by its middle and three half axes </summary>
        public void Box(Vector3 m, Vector3 x, Vector3 y, Vector3 z, bool back = true)
        {
            Face(m + z, x, y, z); if (back) Face(m - z, x, y, -z); Face(m + x, z, y, x); Face(m - x, z, y, -x); Face(m + y, x, z, y); Face(m - y, x, z, -y);
        }
        void Face(Vector3 m, Vector3 u, Vector3 v, Vector3 n) => Quad(m - u - v, m + u - v, m + u + v, m - u + v, n.normalized);

        /// <summary> A dressed stone seen from the side of z, with its edges cut </summary>
        public void Stone(Vector3 m, Vector3 x, Vector3 y, Vector3 z, float cut = 0.035f)
        {
            Vector3 xn = x.normalized, yn = y.normalized, zn = z.normalized, f = m + z, xi = x - xn * cut, yi = y - yn * cut, b = f - zn * cut * 1.2f;
            Quad(f - xi - yi, f + xi - yi, f + xi + yi, f - xi + yi, zn);
            Quad(b + x - y, b + x + y, f + xi + yi, f + xi - yi, (xn + zn).normalized); Quad(b - x - y, b - x + y, f - xi + yi, f - xi - yi, (zn - xn).normalized);
            Quad(b - x + y, b + x + y, f + xi + yi, f - xi + yi, (yn + zn).normalized); Quad(b - x - y, b + x - y, f + xi - yi, f - xi - yi, (zn - yn).normalized);
            Quad(m - z - x + y, m - z + x + y, b + x + y, b - x + y, yn); Quad(m - z + x - y, m - z + x + y, b + x + y, b + x - y, xn); Quad(m - z - x - y, m - z - x + y, b - x + y, b - x - y, -xn);
        }

        public void Beam(Vector3 a, Vector3 b, Vector3 out_, float wide, float deep)
        {
            var along = (b - a).normalized; var side = Vector3.Cross(out_, along).normalized * wide * 0.5f;
            Box((a + b) * 0.5f, side, (b - a) * 0.5f, out_.normalized * deep * 0.5f, false);
        }

        public void Ball(Vector3 m, float x, float y, float z, int across = 8, float sway = 0f)
        {
            int down = Mathf.Max(3, across / 2), k = points.Count;
            for (int i = 0; i <= down; i++) for (int j = 0; j <= across; j++)
            {
                float a = Mathf.PI * i / down, b = 2f * Mathf.PI * j / across; var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                Point(m + new Vector3(n.x * x, n.y * y, n.z * z), n, 0.5f, 0.5f, sway);
            }
            for (int i = 0; i < down; i++) for (int j = 0; j < across; j++) { int q = k + i * (across + 1) + j; triangles.Add(q); triangles.Add(q + 1); triangles.Add(q + across + 2); triangles.Add(q); triangles.Add(q + across + 2); triangles.Add(q + across + 1); }
        }

        /// <summary> A leaf: a square the shader cuts round, lit as if it were part of the whole it covers </summary>
        public void Leaf(Vector3 m, Vector3 facing, Vector3 lit, float size, float spin, float sway)
        {
            var x = Vector3.Cross(facing, Mathf.Abs(facing.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var y = Vector3.Cross(facing, x);
            float c = Mathf.Cos(spin) * size, s = Mathf.Sin(spin) * size; Vector3 u = x * c + y * s, v = y * c - x * s;
            Quad(m - u - v, m + u - v, m + u + v, m - u + v, lit, sway);
        }
    }
}
