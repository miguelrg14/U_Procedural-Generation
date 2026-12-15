// Miguel Rodríguez Gallego
using System;

namespace ProcGen.Heightmaps
{
    public enum NoiseType { Value, Perlin, Simplex }

    /// <summary>
    ///     Three 2D noises written from their definitions, all deterministic for a seed and scaled to about [−1, 1]:
    ///     value noise (random heights at lattice points, smoothly blended), Perlin gradient noise (random slopes at
    ///     lattice points, zero on them) and simplex noise (gradients on a triangular lattice, fewer axis artefacts).
    /// </summary>
    public sealed class Noise2D
    {
        readonly int[] perm = new int[512];

        public Noise2D(int seed)
        {
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            var random = new Random(seed);
            for (int i = 255; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            for (int i = 0; i < 512; i++) perm[i] = p[i & 255];
        }

        int Hash(int x, int y) => perm[perm[x & 255] + (y & 255)];

        public float Sample(NoiseType type, float x, float y) => type switch
        {
            NoiseType.Value => Value(x, y),
            NoiseType.Perlin => Perlin(x, y),
            // The simplex lattice is finer: at the same frequency its slopes are 2.1× steeper. Half the frequency
            // makes the three noises comparable side by side
            _ => Simplex(x * 0.5f, y * 0.5f),
        };

        /// <summary> Quintic fade 6t⁵ − 15t⁴ + 10t³: zero first and second derivative at 0 and 1, so no creases </summary>
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // ------------------------------------------------------------------ value noise

        float LatticeValue(int x, int y) => Hash(x, y) / 127.5f - 1f;

        public float Value(float x, float y)
        {
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            float tx = Fade(x - xi), ty = Fade(y - yi);
            float a = Lerp(LatticeValue(xi, yi), LatticeValue(xi + 1, yi), tx);
            float b = Lerp(LatticeValue(xi, yi + 1), LatticeValue(xi + 1, yi + 1), tx);
            return Lerp(a, b, ty);
        }

        // ------------------------------------------------------------------ Perlin

        // Eight unit gradients: the four axes and the four diagonals
        static readonly float[] GradientX = { 1f, -1f, 0f, 0f, 0.70710678f, -0.70710678f, 0.70710678f, -0.70710678f };
        static readonly float[] GradientY = { 0f, 0f, 1f, -1f, 0.70710678f, 0.70710678f, -0.70710678f, -0.70710678f };

        float Dot(int hash, float dx, float dy)
        {
            int g = hash & 7;
            return GradientX[g] * dx + GradientY[g] * dy;
        }

        public float Perlin(float x, float y)
        {
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            float fx = x - xi, fy = y - yi;
            float n00 = Dot(Hash(xi, yi), fx, fy);
            float n10 = Dot(Hash(xi + 1, yi), fx - 1f, fy);
            float n01 = Dot(Hash(xi, yi + 1), fx, fy - 1f);
            float n11 = Dot(Hash(xi + 1, yi + 1), fx - 1f, fy - 1f);
            float tx = Fade(fx), ty = Fade(fy);
            // With unit gradients the extremes are ±√2 / 2: scale them to ±1
            return Lerp(Lerp(n00, n10, tx), Lerp(n01, n11, tx), ty) * 1.41421356f;
        }

        // ------------------------------------------------------------------ simplex

        static readonly float Skew = 0.5f * (MathF.Sqrt(3f) - 1f);
        static readonly float Unskew = (3f - MathF.Sqrt(3f)) / 6f;

        public float Simplex(float x, float y)
        {
            // Skew the plane so the triangular lattice becomes squares, find the cell, then go back
            float s = (x + y) * Skew;
            int i = (int)MathF.Floor(x + s), j = (int)MathF.Floor(y + s);
            float t = (i + j) * Unskew;
            float x0 = x - (i - t), y0 = y - (j - t);
            // Which of the two triangles of the square: the lower one when x0 > y0
            int i1 = x0 > y0 ? 1 : 0, j1 = 1 - i1;
            float x1 = x0 - i1 + Unskew, y1 = y0 - j1 + Unskew;
            float x2 = x0 - 1f + 2f * Unskew, y2 = y0 - 1f + 2f * Unskew;

            float n = Corner(Hash(i, j), x0, y0) + Corner(Hash(i + i1, j + j1), x1, y1) + Corner(Hash(i + 1, j + 1), x2, y2);
            // Each corner contributes (0.5 − r²)⁴ (g · d). Measured over 400,000 points the raw sum peaks at ±0.0101,
            // so 99 brings it to ±1 (Gustavson uses 70 for gradients of length √2; these are unit length)
            return MathF.Max(-1f, MathF.Min(1f, 99f * n));
        }

        float Corner(int hash, float dx, float dy)
        {
            float t = 0.5f - dx * dx - dy * dy;
            if (t <= 0f) return 0f;
            t *= t;
            return t * t * Dot(hash, dx, dy);
        }
    }
}
