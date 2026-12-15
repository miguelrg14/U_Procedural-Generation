// Miguel Rodríguez Gallego
using System;
using System.Numerics;

namespace ProcGen.Isosurfaces
{
    /// <summary> 3D Perlin gradient noise in about [−1, 1], from a seeded permutation </summary>
    public sealed class Noise3D
    {
        readonly int[] perm = new int[512];

        // The 12 edge midpoints of a cube: gradients with no axis bias
        static readonly Vector3[] Gradients =
        {
            new Vector3(1, 1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(-1, -1, 0),
            new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1),
            new Vector3(0, 1, 1), new Vector3(0, -1, 1), new Vector3(0, 1, -1), new Vector3(0, -1, -1),
        };

        public Noise3D(int seed)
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

        static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);

        float Corner(int x, int y, int z, float dx, float dy, float dz)
        {
            var g = Gradients[perm[perm[perm[x & 255] + (y & 255)] + (z & 255)] % 12];
            return g.X * dx + g.Y * dy + g.Z * dz;
        }

        public float Sample(Vector3 p)
        {
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
            float fx = p.X - x, fy = p.Y - y, fz = p.Z - z;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            float Lerp(float a, float b, float t) => a + (b - a) * t;
            float x00 = Lerp(Corner(x, y, z, fx, fy, fz), Corner(x + 1, y, z, fx - 1, fy, fz), u);
            float x10 = Lerp(Corner(x, y + 1, z, fx, fy - 1, fz), Corner(x + 1, y + 1, z, fx - 1, fy - 1, fz), u);
            float x01 = Lerp(Corner(x, y, z + 1, fx, fy, fz - 1), Corner(x + 1, y, z + 1, fx - 1, fy, fz - 1), u);
            float x11 = Lerp(Corner(x, y + 1, z + 1, fx, fy - 1, fz - 1), Corner(x + 1, y + 1, z + 1, fx - 1, fy - 1, fz - 1), u);
            return Lerp(Lerp(x00, x10, v), Lerp(x01, x11, v), w);
        }

        public float Fbm(Vector3 p, int octaves)
        {
            float sum = 0, amplitude = 1, total = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += Sample(p + new Vector3(o * 17.3f)) * amplitude;
                total += amplitude;
                p *= 2f;
                amplitude *= 0.5f;
            }
            return sum / total;
        }
    }

    /// <summary> Scalar fields to contour. All are inside where positive, so the default iso level is 0 </summary>
    public static class Fields
    {
        /// <summary> Signed distance, positive inside a sphere </summary>
        public static float Sphere(Vector3 p, Vector3 center, float radius) => radius - Vector3.Distance(p, center);

        /// <summary> Metaballs: Σ r² / d² − 1, so a lone ball has its surface at distance r </summary>
        public static float Metaballs(Vector3 p, ReadOnlySpan<Vector4> balls)
        {
            float sum = 0;
            foreach (var b in balls)
            {
                float d2 = Vector3.DistanceSquared(p, new Vector3(b.X, b.Y, b.Z));
                sum += b.W * b.W / (d2 + 1e-6f);
            }
            return sum - 1f;
        }

        /// <summary>
        ///     A thickened gyroid, the triply periodic minimal surface sin x cos y + sin y cos z + sin z cos x = 0:
        ///     one connected sheet riddled with tunnels, so its Euler characteristic is far below 2
        /// </summary>
        public static float Gyroid(Vector3 p, float scale, float thickness)
        {
            var q = p * scale;
            float g = MathF.Sin(q.X) * MathF.Cos(q.Y) + MathF.Sin(q.Y) * MathF.Cos(q.Z) + MathF.Sin(q.Z) * MathF.Cos(q.X);
            return thickness - MathF.Abs(g);
        }

        /// <summary> Ground that falls with height, carved by 3D noise into overhangs and caves </summary>
        public static float Caves(Noise3D noise, Vector3 p, float frequency, float strength)
            => -p.Y + strength * noise.Fbm(p * frequency, 4);
    }
}
