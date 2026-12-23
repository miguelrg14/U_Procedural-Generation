// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Storybook
{
    /// <summary> The meadow: ground, grass and trees that give way to what is built, told by one picture of 12 cm a pixel </summary>
    public sealed class Land
    {
        public const int Size = 512; public const float Side = 64f;
        public readonly Texture2D Map; public readonly Mesh Ground, Grass, Sky; public readonly Mesh[] Trees = new Mesh[4];
        public struct Tree { public Vector2 At; public float Scale, Turn, Grown; public int Kind; public bool Room; }
        public readonly Tree[] Spots;
        readonly Color32[] pixels = new Color32[Size * Size]; // how tall the grass, how much path, how near a wall

        public Land(int blades)
        {
            Map = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Ground = MakeGround(); Grass = MakeGrass(blades); Sky = MakeSky(); for (int i = 0; i < Trees.Length; i++) Trees[i] = MakeTree(i);
            var random = new System.Random(12); var spots = new List<Tree>();
            for (int tries = 0; tries < 6000 && spots.Count < 130; tries++)
            {
                float a = (float)random.NextDouble() * 6.283f, r = 9f + 55f * Mathf.Sqrt((float)random.NextDouble()); var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; if (r < 25f && random.NextDouble() < 0.75) continue;
                bool free = true; foreach (var s in spots) free &= (s.At - p).sqrMagnitude > 9f; if (free) spots.Add(new Tree { At = p, Scale = 0.8f + 0.6f * (float)random.NextDouble(), Turn = a * 700f, Kind = random.Next(4), Room = true, Grown = 1f });
            }
            Spots = spots.ToArray();
        }

        /// <summary> Flat where one builds, hills beyond </summary>
        public static float Height(float x, float z) { float r = Mathf.Sqrt(x * x + z * z), k = Mathf.SmoothStep(0f, 1f, (r - 29f) / 45f); return k <= 0f ? 0f : k * (7f * Mathf.PerlinNoise(x * 0.022f + 40f, z * 0.022f + 40f) + 1.5f * Mathf.PerlinNoise(x * 0.07f + 9f, z * 0.07f) + (r - 29f) * 0.05f); }

        public void Paint(Plan plan, Rect where)
        {
            int x0 = Mathf.Clamp((int)((where.xMin / Side + 0.5f) * Size) - 1, 0, Size), x1 = Mathf.Clamp((int)((where.xMax / Side + 0.5f) * Size) + 2, 0, Size), y0 = Mathf.Clamp((int)((where.yMin / Side + 0.5f) * Size) - 1, 0, Size), y1 = Mathf.Clamp((int)((where.yMax / Side + 0.5f) * Size) + 2, 0, Size);
            if (x1 <= x0 || y1 <= y0) return; const float one = Side / Size;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) pixels[y * Size + x] = new Color32(255, 0, 0, 255);
            void Mark(int i, float grass, float path, float near) { var c = pixels[i]; c.r = (byte)Mathf.Min(c.r, (int)(255f * Mathf.Clamp01(grass))); c.g = (byte)Mathf.Max(c.g, (int)(255f * Mathf.Clamp01(path))); c.b = (byte)Mathf.Max(c.b, (int)(255f * Mathf.Clamp01(near))); pixels[i] = c; }
            foreach (var b in plan.Bodies)
            {
                float r = b.Reach + 1.3f; int bx0 = Mathf.Max(x0, (int)(((b.At.x - r) / Side + 0.5f) * Size)), bx1 = Mathf.Min(x1, (int)(((b.At.x + r) / Side + 0.5f) * Size) + 1), by0 = Mathf.Max(y0, (int)(((b.At.y - r) / Side + 0.5f) * Size)), by1 = Mathf.Min(y1, (int)(((b.At.y + r) / Side + 0.5f) * Size) + 1);
                for (int y = by0; y < by1; y++) for (int x = bx0; x < bx1; x++) { float d = b.Distance(new Vector2((x + 0.5f) * one - Side / 2f, (y + 0.5f) * one - Side / 2f)); Mark(y * Size + x, (d - 0.05f) / 0.35f, 0f, 1f - d / 1.1f); }
            }
            foreach (var l in plan.Lines)
                foreach (var p in l.Smooth)
                {
                    const float r = 1.25f; if (p.x < where.xMin - r || p.x > where.xMax + r || p.y < where.yMin - r || p.y > where.yMax + r) continue;
                    int px = (int)((p.x / Side + 0.5f) * Size), py = (int)((p.y / Side + 0.5f) * Size), n = (int)(r / one) + 1;
                    for (int y = Mathf.Max(y0, py - n); y < Mathf.Min(y1, py + n + 1); y++) for (int x = Mathf.Max(x0, px - n); x < Mathf.Min(x1, px + n + 1); x++)
                    {
                        float d = (new Vector2((x + 0.5f) * one - Side / 2f, (y + 0.5f) * one - Side / 2f) - p).magnitude; if (d > r) continue;
                        if (l.Path) Mark(y * Size + x, (d - Line.PathWide * 0.38f) / 0.5f, 1f - (d - Line.PathWide * 0.25f) / (Line.PathWide * 0.5f), 0f); else Mark(y * Size + x, (d - 0.25f) / 0.3f, 0f, 1f - (d - 0.2f) / 0.8f);
                    }
                }
            Map.SetPixels32(pixels); Map.Apply(false);
        }

        public Color32 At(Vector2 p) { int x = (int)((p.x / Side + 0.5f) * Size), y = (int)((p.y / Side + 0.5f) * Size); return x < 0 || y < 0 || x >= Size || y >= Size ? new Color32(255, 0, 0, 255) : pixels[y * Size + x]; }

        /// <summary> Trees shrink away from what comes too near, and grow again when it goes </summary>
        public void Grow(Plan plan, float dt, bool look)
        {
            for (int i = 0; i < Spots.Length; i++)
            {
                if (look) { bool room = true; foreach (var b in plan.Bodies) room &= b.Distance(Spots[i].At) > 1.5f; foreach (var l in plan.Lines) room &= l.Distance(Spots[i].At) > 1.3f; Spots[i].Room = room; }
                Spots[i].Grown = Mathf.MoveTowards(Spots[i].Grown, Spots[i].Room ? 1f : 0f, dt * (Spots[i].Room ? 0.8f : 3f));
            }
        }

        static Mesh Make(string name, List<Vector3> p, List<Vector3> n, List<int> t, List<Color32> c = null, List<Vector4> k = null, List<Vector4> b = null)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = p.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(p); if (n != null) mesh.SetNormals(n); if (c != null) mesh.SetColors(c); if (k != null) mesh.SetUVs(0, k); if (b != null) mesh.SetUVs(1, b); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); return mesh;
        }

        static Mesh MakeGround()
        {
            var p = new List<Vector3>(); var t = new List<int>(); const int n = 100;
            float W(int i) { float k = (i / (float)n) * 2f - 1f; return Mathf.Sign(k) * (Mathf.Abs(k) * 60f + Mathf.Pow(Mathf.Abs(k), 4f) * 170f); }
            for (int y = 0; y <= n; y++) for (int x = 0; x <= n; x++) p.Add(new Vector3(W(x), Height(W(x), W(y)), W(y)));
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int k = y * (n + 1) + x; t.Add(k); t.Add(k + n + 1); t.Add(k + 1); t.Add(k + 1); t.Add(k + n + 1); t.Add(k + n + 2); }
            var m = Make("Ground", p, null, t); m.RecalculateNormals(); return m;
        }

        static Mesh MakeGrass(int blades)
        {
            var p = new List<Vector3>(blades * 3); var k = new List<Vector4>(blades * 3); var t = new List<int>(blades * 3); var random = new System.Random(5);
            for (int i = 0; i < blades; i++)
            {
                float a = (float)random.NextDouble() * 6.283f, r = 40f * Mathf.Sqrt((float)random.NextDouble()), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, h = 0.16f + 0.2f * (float)random.NextDouble() * (float)random.NextDouble() + 0.08f * Mathf.PerlinNoise(x * 0.3f + 50f, z * 0.3f + 50f), turn = (float)random.NextDouble() * 6.283f; var root = new Vector3(x, Height(x, z), z);
                bool flower = random.NextDouble() < 0.02 * Mathf.PerlinNoise(x * 0.2f + 20f, z * 0.2f); float kind = flower ? 1f + (float)random.NextDouble() : 0f; if (flower) h += 0.06f;
                for (int j = 0; j < 3; j++) { p.Add(root); k.Add(new Vector4(j - 1, h, turn, kind)); t.Add(i * 3 + j); }
            }
            return Make("Grass", p, null, t, null, k);
        }

        static Mesh MakeSky()
        {
            var p = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= 12; i++) for (int j = 0; j <= 24; j++) { float a = Mathf.PI * i / 12f, b = Mathf.PI * 2f * j / 24f; p.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * 420f); }
            for (int i = 0; i < 12; i++) for (int j = 0; j < 24; j++) { int k = i * 25 + j; t.Add(k); t.Add(k + 1); t.Add(k + 26); t.Add(k); t.Add(k + 26); t.Add(k + 25); }
            return Make("Sky", p, null, t);
        }

        static Mesh MakeTree(int kind)
        {
            var m = new Mason(); var mesh = new Mesh { name = "Tree", hideFlags = HideFlags.HideAndDontSave }; m.Begin(new Dictionary<int, float>(), -100f); var random = new System.Random(kind + 3); float R() => (float)random.NextDouble();
            m.Piece(1, Vector3.zero, Stuff.Wood, new Color(0.42f, 0.3f, 0.2f)); float trunk = kind == 3 ? 1f : 1.7f; for (int i = 0; i < 6; i++) { float a = i * 1.047f, b = a + 1.047f; Vector3 A(float q, float r, float y) => new Vector3(Mathf.Cos(q) * r, y, Mathf.Sin(q) * r); m.Quad(A(a, 0.2f, 0f), A(b, 0.2f, 0f), A(b, 0.1f, trunk + 0.6f), A(a, 0.1f, trunk + 0.6f), A((a + b) / 2f, 1f, 0f)); }
            var paint = new[] { new Color(0.42f, 0.62f, 0.26f), new Color(0.56f, 0.66f, 0.26f), new Color(0.86f, 0.62f, 0.66f), new Color(0.24f, 0.46f, 0.3f) }[kind];
            int blobs = kind == 3 ? 5 : 7;
            for (int k = 0; k < blobs; k++)
            {
                Vector3 c; float r; if (kind == 3) { float t = k / (float)blobs; c = new Vector3(0f, trunk + t * 3.2f, 0f); r = 1.15f * (1f - t * 0.8f); } else { float a = k * 2.4f; r = 0.75f + 0.35f * R(); c = k == 0 ? new Vector3(0f, trunk + 1.2f, 0f) : new Vector3(Mathf.Cos(a) * 0.85f, trunk + 0.75f + R() * 1.1f, Mathf.Sin(a) * 0.85f); }
                int n = 105; for (int i = 0; i < n; i++)
                {
                    float a = i * 2.39996f, y = 1f - (i + 0.5f) / n * 2f, q = Mathf.Sqrt(1f - y * y); var o = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); if (kind == 3) o.y *= 0.6f; float h = R();
                    var shade = paint * (0.75f + 0.4f * h) * (0.8f + 0.2f * y); shade.a = 1f; m.As(Stuff.Leaf, shade); m.Leaf(c + o * (r * (0.85f + 0.2f * h)), (o + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 1.2f).normalized, (o + new Vector3(0f, 0.3f, 0f)).normalized, 0.2f + 0.08f * h, h * 30f, 0.06f);
                }
            }
            m.End(mesh); return mesh;
        }
    }
}
