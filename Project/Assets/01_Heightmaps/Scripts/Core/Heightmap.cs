// Miguel Rodríguez Gallego
using System;
using System.Threading.Tasks;

namespace ProcGen.Heightmaps
{
    public sealed class HeightmapSettings
    {
        public NoiseType Noise = NoiseType.Simplex;
        public int Seed = 1;
        /// <summary> Lattice cells across the map for the first octave </summary>
        public float Frequency = 3f;
        public int Octaves = 6;
        /// <summary> Amplitude kept from one octave to the next </summary>
        public float Persistence = 0.5f;
        /// <summary> Frequency gained from one octave to the next </summary>
        public float Lacunarity = 2f;
        /// <summary> Fold each octave into ridges: 1 − |n| </summary>
        public bool Ridged;
        /// <summary> How far, in map widths, the warp moves the sample point (Quilez's f(p + g(p))) </summary>
        public float Warp;
        /// <summary> Push the edges down so the land becomes an island </summary>
        public bool Island;
        public float IslandSize = 0.75f;
        public float OffsetX, OffsetY;
    }

    /// <summary> Fractal noise (fBm) on a grid, with ridges, domain warping and an island falloff </summary>
    public static class Heightmap
    {
        /// <summary>
        ///     Sum of octaves: each one finer (× lacunarity) and weaker (× persistence), divided by the sum of the
        ///     amplitudes so the result stays in [−1, 1] whatever the number of octaves
        /// </summary>
        public static float Fbm(Noise2D noise, HeightmapSettings s, float x, float y)
        {
            float sum = 0, amplitude = 1, frequency = 1, norm = 0;
            for (int o = 0; o < Math.Max(1, s.Octaves); o++)
            {
                // A different offset per octave keeps the lattices of the octaves from lining up at the origin
                float n = noise.Sample(s.Noise, x * frequency + o * 17.13f, y * frequency + o * 31.71f);
                if (s.Ridged) n = 1f - 2f * MathF.Abs(n);
                sum += n * amplitude;
                norm += amplitude;
                amplitude *= s.Persistence;
                frequency *= s.Lacunarity;
            }
            return sum / norm;
        }

        /// <summary> Height at map coordinates u, v in [0, 1] </summary>
        public static float Sample(Noise2D noise, HeightmapSettings s, float u, float v)
        {
            float x = (u + s.OffsetX) * s.Frequency, y = (v + s.OffsetY) * s.Frequency;
            if (s.Warp > 0)
            {
                // Domain warping: displace the point by two other fBm fields before sampling
                float wx = Fbm(noise, s, x + 5.2f, y + 1.3f);
                float wy = Fbm(noise, s, x + 9.7f, y + 2.8f);
                x += s.Warp * s.Frequency * wx;
                y += s.Warp * s.Frequency * wy;
            }
            float h = Fbm(noise, s, x, y);
            // Island: scale the height above the deepest value (−1) down to it at the edges
            if (s.Island) h = (h + 1f) * (1f - Falloff(u, v, s.IslandSize)) - 1f;
            return h;
        }

        /// <summary>
        ///     0 in the middle of the map, rising smoothly to 1 at the edges; size moves where the rise starts.
        ///     Uses the distance to the nearer edge (max of |x|, |y|), so the island fills the square
        /// </summary>
        public static float Falloff(float u, float v, float size)
        {
            float d = MathF.Max(MathF.Abs(u * 2f - 1f), MathF.Abs(v * 2f - 1f));
            float start = Math.Clamp(size, 0.05f, 0.99f);
            if (d <= start) return 0f;
            float t = (d - start) / (1f - start);
            return t * t * (3f - 2f * t);
        }

        /// <summary> Fills a width × height grid, rows from the bottom; returns min and max </summary>
        public static (float min, float max) Generate(HeightmapSettings s, float[] heights, int width, int height)
        {
            var noise = new Noise2D(s.Seed);
            Parallel.For(0, height, j =>
            {
                for (int i = 0; i < width; i++)
                    heights[j * width + i] = Sample(noise, s, (i + 0.5f) / width, (j + 0.5f) / height);
            });
            float min = float.MaxValue, max = float.MinValue;
            foreach (float h in heights)
            {
                min = MathF.Min(min, h);
                max = MathF.Max(max, h);
            }
            return (min, max);
        }
    }
}
