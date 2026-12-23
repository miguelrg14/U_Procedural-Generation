// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.Patterns
{
    /// <summary> A pot thrown on the wheel: the radius at each height, and the way to go from a place on it to a place in the pattern </summary>
    public sealed class Pot
    {
        public const int Levels = 65; public readonly float[] Radius = new float[Levels]; public readonly float[] Along = new float[Levels]; public float Height = 2.2f; public float Middle { get; private set; }

        public Pot(int seed)
        {
            var r = new Random(seed); float F(float a, float b) => a + (b - a) * (float)r.NextDouble(); float[] k; // radius at seven heights
            switch (((seed % 5) + 5) % 5)
            {
                case 0: Height = F(2f, 2.3f); k = new[] { 0.5f, 0.86f, F(1f, 1.12f), F(0.95f, 1.05f), 0.62f, F(0.34f, 0.44f), F(0.5f, 0.62f) }; break;            // vase
                case 1: Height = F(1.35f, 1.6f); k = new[] { 0.48f, 0.8f, F(1.05f, 1.15f), F(1.2f, 1.32f), F(1.24f, 1.36f), F(1.2f, 1.3f), F(1.2f, 1.36f) }; break;  // bowl
                case 2: Height = F(2.3f, 2.6f); k = new[] { 0.62f, F(0.84f, 0.95f), F(0.86f, 0.98f), 0.72f, F(0.3f, 0.36f), F(0.2f, 0.26f), F(0.28f, 0.36f) }; break;  // bottle
                case 3: Height = F(1.7f, 2f); k = new[] { 0.62f, F(0.95f, 1.05f), F(1.15f, 1.28f), F(1.15f, 1.28f), F(0.98f, 1.1f), 0.74f, F(0.74f, 0.8f) }; break;     // jar
                default: Height = F(2.2f, 2.5f); k = new[] { 0.36f, 0.5f, F(0.72f, 0.85f), F(0.95f, 1.1f), F(0.98f, 1.12f), 0.7f, F(0.56f, 0.66f) }; break;            // amphora
            }
            for (int i = 0; i < Levels; i++) { float t = i / (Levels - 1f) * 6f; int j = Math.Min(5, (int)t); float P(int q) => k[Math.Max(0, Math.Min(6, q))]; Radius[i] = Curve(P(j - 1), P(j), P(j + 1), P(j + 2), t - j); }
            Measure();
        }

        static float Curve(float a, float b, float c, float d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

        void Measure()
        {
            // The pattern is a square that goes once around the pot at its mean width, and is laid along the wall without stretching
            float sum = 0f; foreach (float r in Radius) sum += r; Middle = sum / Levels; float h = Height / (Levels - 1), round = 6.2832f * Middle; Along[0] = 0f; for (int i = 1; i < Levels; i++) { float d = Radius[i] - Radius[i - 1]; Along[i] = Along[i - 1] + (float)Math.Sqrt(h * h + d * d) / round; }
        }

        public float At(float y, float[] of) { float t = Math.Max(0f, Math.Min(Levels - 1.0001f, y / Height * (Levels - 1))); int i = (int)t; return of[i] + (of[i + 1] - of[i]) * (t - i); }
        public float RadiusAt(float y) => At(y, Radius);

        /// <summary> Pushes the wet clay in or out around a height </summary>
        public void Push(float y, float by) { for (int i = 0; i < Levels; i++) { float d = (i / (Levels - 1f) * Height - y) / 0.22f; Radius[i] = Math.Max(0.16f, Math.Min(1.5f, Radius[i] + by * (float)Math.Exp(-d * d))); } Measure(); }

        /// <summary> Where a ray meets the outside, as height and angle. The pot stands at the origin </summary>
        public bool Hit(float ox, float oy, float oz, float dx, float dy, float dz, out float y, out float angle)
        {
            y = angle = 0f; float a = dx * dx + dz * dz, b = ox * dx + oz * dz, near = a < 1e-9f ? 0f : Math.Max(0f, -b / a - 2f); bool Inside(float t) { float py = oy + dy * t; if (py < 0f || py > Height) return false; float px = ox + dx * t, pz = oz + dz * t, r = RadiusAt(py); return px * px + pz * pz < r * r; }
            for (float t = near; t < near + 4f; t += 0.02f) { if (!Inside(t)) continue; float lo = t - 0.02f, hi = t; for (int k = 0; k < 12; k++) { float m = (lo + hi) * 0.5f; if (Inside(m)) hi = m; else lo = m; } y = oy + dy * hi; if (y > Height - 0.01f && dy < 0f) return false; angle = (float)Math.Atan2(oz + dz * hi, ox + dx * hi); return true; } return false;
        }

        /// <summary> Outside, lip and inside in one skin. In uv, the place in the pattern; in extra, 0 for the outside to 1 for the inside, and the height </summary>
        public void Build(List<(float x, float y, float z)> points, List<(float u, float v)> uv, List<(float inside, float height)> extra, List<int> triangles, int around = 96)
        {
            points.Clear(); uv.Clear(); extra.Clear(); triangles.Clear(); const float thick = 0.06f; var rows = new List<(float r, float y, float v, float inside)>(); rows.Add((0f, 0f, 0f, 0f)); rows.Add((Radius[0] * 0.92f, 0f, 0f, 0f));
            for (int i = 0; i < Levels; i++) rows.Add((Radius[i], Math.Max(0.02f, i / (Levels - 1f) * Height), Along[i], 0f)); float top = Along[Levels - 1], R = Radius[Levels - 1];
            for (int i = 1; i < 6; i++) { float a = i / 6f * 3.1416f; rows.Add((R - thick * 0.5f * (1f - (float)Math.Cos(a)), Height + thick * 0.5f * (float)Math.Sin(a), top, i / 6f)); }
            for (int i = Levels - 1; i >= 2; i -= 2) rows.Add((Math.Max(0.02f, Radius[i] - thick), i / (Levels - 1f) * Height, Along[i], 1f)); rows.Add((0f, 0.07f, 0f, 1f));
            int n = around + 1; foreach (var (r, y, v, inside) in rows) for (int k = 0; k < n; k++) { float a = k / (float)around * 6.2832f; points.Add((r * (float)Math.Cos(a), y, r * (float)Math.Sin(a))); uv.Add((k / (float)around, v)); extra.Add((inside, y)); }
            for (int j = 0; j + 1 < rows.Count; j++) for (int k = 0; k < around; k++) { int p = j * n + k; triangles.Add(p); triangles.Add(p + n); triangles.Add(p + 1); triangles.Add(p + 1); triangles.Add(p + n); triangles.Add(p + n + 1); }
        }
    }
}
