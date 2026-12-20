// Miguel Rodríguez Gallego
using System;

namespace ProcGen.MapGenerators
{
    /// <summary>
    ///     Height map from gradient (Perlin) noise summed over several octaves (fractal Brownian motion), cut into
    ///     biomes by height. Every cell is computed on its own from its coordinates: the shape is global and smooth.
    /// </summary>
    public class NoiseTerrain
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary> Size of the largest features, in cells </summary>
        public float FeatureSize = 22f;
        public int Octaves = 4;
        /// <summary> Each octave has this fraction of the amplitude of the previous one </summary>
        public float Persistence = 0.5f;
        /// <summary> Lowers the edges so the land forms an island </summary>
        public bool Island = true;

        /// <summary> Heights at which each biome starts (water below the first) </summary>
        public static readonly float[] Thresholds = { 0.3f, 0.36f, 0.52f, 0.66f };

        readonly int[] permutation = new int[512];

        public NoiseTerrain(int width, int height, int seed)
        {
            Width = width;
            Height = height;
            var rng = new Random(seed);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            for (int i = 0; i < 512; i++) permutation[i] = p[i & 255];
        }

        /// <summary> Heights normalised to 0..1, using the first <paramref name="octaves"/> octaves </summary>
        public float[,] Heights(int octaves)
        {
            var heights = new float[Width, Height];
            float min = float.MaxValue, max = float.MinValue;
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                float h = Fbm(x / FeatureSize, y / FeatureSize, octaves);
                heights[x, y] = h;
                if (h < min) min = h;
                if (h > max) max = h;
            }

            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                float h = max > min ? (heights[x, y] - min) / (max - min) : 0.5f;
                if (Island)
                {
                    // 0 in the centre, 1 at the corners of the ellipse that fits the map
                    float dx = (x + 0.5f) / Width * 2f - 1f, dy = (y + 0.5f) / Height * 2f - 1f;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy) / 1.2f;
                    h = h * 0.8f + 0.2f - d * d * 0.55f;
                }
                heights[x, y] = Math.Max(0f, Math.Min(1f, h));
            }
            return heights;
        }

        public Biome[,] Generate() => Generate(Octaves);

        public Biome[,] Generate(int octaves)
        {
            var heights = Heights(octaves);
            var map = new Biome[Width, Height];
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                map[x, y] = BiomeAt(heights[x, y]);
            return map;
        }

        public static Biome BiomeAt(float height)
        {
            int biome = 0;
            while (biome < Thresholds.Length && height >= Thresholds[biome]) biome++;
            return (Biome)biome;
        }

        float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amplitude = 1f, frequency = 1f;
            for (int i = 0; i < octaves; i++)
            {
                // Each octave is shifted so they do not all share the same lattice
                sum += amplitude * Perlin(x * frequency + i * 17.31f, y * frequency + i * 9.77f);
                amplitude *= Persistence;
                frequency *= 2f;
            }
            return sum;
        }

        /// <summary> Classic 2D gradient noise, roughly in -1..1 </summary>
        public float Perlin(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255; yi &= 255;
            float u = Fade(xf), v = Fade(yf);

            int aa = permutation[permutation[xi] + yi], ab = permutation[permutation[xi] + yi + 1];
            int ba = permutation[permutation[xi + 1] + yi], bb = permutation[permutation[xi + 1] + yi + 1];

            float x1 = Lerp(Gradient(aa, xf, yf), Gradient(ba, xf - 1, yf), u);
            float x2 = Lerp(Gradient(ab, xf, yf - 1), Gradient(bb, xf - 1, yf - 1), u);
            return Lerp(x1, x2, v);
        }

        static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary> Dot product with one of 8 gradient directions picked by the hash </summary>
        static float Gradient(int hash, float x, float y) => (hash & 7) switch
        {
            0 => x + y,
            1 => -x + y,
            2 => x - y,
            3 => -x - y,
            4 => x,
            5 => -x,
            6 => y,
            _ => -y,
        };
    }
}
