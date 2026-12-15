// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;

namespace ProcGen.Heightmaps.Tests
{
    public class HeightmapTests
    {
        static readonly NoiseType[] AllNoises = { NoiseType.Value, NoiseType.Perlin, NoiseType.Simplex };

        [Test]
        public void EveryNoiseStaysInMinusOneToOne()
        {
            var noise = new Noise2D(3);
            var random = new Random(1);
            foreach (var type in AllNoises)
            {
                float min = 1, max = -1;
                for (int k = 0; k < 100000; k++)
                {
                    float v = noise.Sample(type, (float)random.NextDouble() * 200f - 100f, (float)random.NextDouble() * 200f - 100f);
                    min = MathF.Min(min, v);
                    max = MathF.Max(max, v);
                }
                Assert.GreaterOrEqual(min, -1f, type.ToString());
                Assert.LessOrEqual(max, 1f, type.ToString());
                Assert.Less(min, -0.8f, $"{type} uses most of the range");
                Assert.Greater(max, 0.8f, $"{type} uses most of the range");
            }
        }

        [Test]
        public void PerlinNoiseIsZeroOnTheLattice()
        {
            var noise = new Noise2D(7);
            for (int y = -5; y <= 5; y++)
            for (int x = -5; x <= 5; x++)
                Assert.AreEqual(0f, noise.Perlin(x, y), 1e-6f);
        }

        [Test]
        public void ValueNoiseHitsItsLatticeValuesAndInterpolatesBetween()
        {
            var noise = new Noise2D(7);
            float a = noise.Value(2f, 3f), b = noise.Value(3f, 3f);
            // The quintic fade is ½ halfway, so the midpoint is the average of the two lattice values
            Assert.AreEqual(0.5f * (a + b), noise.Value(2.5f, 3f), 1e-5f);
        }

        [Test]
        public void TheSameSeedGivesTheSameNoiseAndAnotherSeedDoesNot()
        {
            foreach (var type in AllNoises)
            {
                float a = new Noise2D(5).Sample(type, 1.37f, 2.91f);
                float b = new Noise2D(5).Sample(type, 1.37f, 2.91f);
                float c = new Noise2D(6).Sample(type, 1.37f, 2.91f);
                Assert.AreEqual(a, b);
                Assert.AreNotEqual(a, c, type.ToString());
            }
        }

        [Test]
        public void EveryNoiseIsContinuous()
        {
            // A small step never makes a large jump: the slope is bounded
            var noise = new Noise2D(2);
            var random = new Random(4);
            const float e = 1e-3f;
            foreach (var type in AllNoises)
                for (int k = 0; k < 20000; k++)
                {
                    float x = (float)random.NextDouble() * 50f, y = (float)random.NextDouble() * 50f;
                    Assert.Less(MathF.Abs(noise.Sample(type, x + e, y) - noise.Sample(type, x, y)), 10f * e, type.ToString());
                }
        }

        [Test]
        public void FbmStaysInRangeForAnyNumberOfOctaves()
        {
            var noise = new Noise2D(1);
            var random = new Random(2);
            foreach (int octaves in new[] { 1, 4, 10 })
            {
                var s = new HeightmapSettings { Octaves = octaves, Persistence = 0.8f };
                for (int k = 0; k < 5000; k++)
                {
                    float v = Heightmap.Fbm(noise, s, (float)random.NextDouble() * 20f, (float)random.NextDouble() * 20f);
                    Assert.LessOrEqual(MathF.Abs(v), 1f);
                }
            }
        }

        [Test]
        public void MoreOctavesAddFineDetail()
        {
            // Detail: how much the height changes over a short step compared with a long one. fBm divides by the
            // sum of amplitudes, so absolute changes are not comparable between octave counts, but this ratio is
            float Change(int octaves, float step)
            {
                var noise = new Noise2D(1);
                var s = new HeightmapSettings { Octaves = octaves };
                float sum = 0;
                for (int i = 0; i < 4000; i++)
                    sum += MathF.Abs(Heightmap.Fbm(noise, s, i * 0.013f + step, 0.3f) - Heightmap.Fbm(noise, s, i * 0.013f, 0.3f));
                return sum;
            }
            float Detail(int octaves) => Change(octaves, 0.01f) / Change(octaves, 0.5f);
            // Measured: 0.023 with one octave, 0.039 with six
            Assert.Greater(Detail(6), 1.5f * Detail(1));
        }

        [Test]
        public void WithoutWarpOrIslandTheMapIsPlainFbm()
        {
            var noise = new Noise2D(3);
            var s = new HeightmapSettings { Frequency = 4f };
            Assert.AreEqual(Heightmap.Fbm(noise, s, 0.3f * 4f, 0.7f * 4f), Heightmap.Sample(noise, s, 0.3f, 0.7f), 1e-6f);
            s.Warp = 0.3f;
            Assert.AreNotEqual(Heightmap.Fbm(noise, s, 0.3f * 4f, 0.7f * 4f), Heightmap.Sample(noise, s, 0.3f, 0.7f));
        }

        [Test]
        public void TheFalloffIsZeroInsideAndOneAtTheEdges()
        {
            Assert.AreEqual(0f, Heightmap.Falloff(0.5f, 0.5f, 0.6f));
            Assert.AreEqual(0f, Heightmap.Falloff(0.75f, 0.3f, 0.6f));
            Assert.AreEqual(1f, Heightmap.Falloff(0f, 0.5f, 0.6f), 1e-6f);
            Assert.AreEqual(1f, Heightmap.Falloff(0.5f, 1f, 0.6f), 1e-6f);
            float last = 0;
            for (int i = 0; i <= 50; i++)
            {
                float f = Heightmap.Falloff(0.5f + i * 0.01f, 0.5f, 0.6f);
                Assert.GreaterOrEqual(f, last, "rises monotonically toward the edge");
                last = f;
            }
        }

        [Test]
        public void AnIslandSinksToTheDeepestValueAtTheBorder()
        {
            var s = new HeightmapSettings { Island = true, IslandSize = 0.6f };
            var heights = new float[64 * 64];
            Heightmap.Generate(s, heights, 64, 64);
            for (int i = 0; i < 64; i++)
            {
                Assert.Less(heights[i], -0.9f);
                Assert.Less(heights[63 * 64 + i], -0.9f);
            }
        }
    }
}
