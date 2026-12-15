// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;
using ProcGen.Heightmaps;

namespace ProcGen.Erosion.Tests
{
    public class ErosionTests
    {
        static HydraulicErosion NoiseTerrain(int size, int seed = 3)
        {
            var heights = new float[size * size];
            Heightmap.Generate(new HeightmapSettings { Frequency = 2.5f, Octaves = 6, Seed = seed }, heights, size, size);
            for (int k = 0; k < heights.Length; k++) heights[k] = heights[k] * 0.5f + 0.5f;
            return new HydraulicErosion(heights, size, size, seed);
        }

        /// <summary> A plane tilted down toward +x </summary>
        static HydraulicErosion Slope(int size, float drop)
        {
            var heights = new float[size * size];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
                heights[j * size + i] = 1f - drop * i;
            return new HydraulicErosion(heights, size, size);
        }

        [Test]
        public void EveryGramIsAccountedFor()
        {
            var erosion = NoiseTerrain(128);
            double before = erosion.TotalHeight();
            erosion.Run(20000);
            double after = erosion.TotalHeight();
            Assert.Greater(erosion.Eroded, 100.0, "something happened");
            // Ground lost = sediment that left the map; erosion minus deposition is the same amount
            Assert.AreEqual(before - after, erosion.LostOffMap, 1e-5 * erosion.Eroded);
            Assert.AreEqual(erosion.Eroded - erosion.Deposited, erosion.LostOffMap, 1e-5 * erosion.Eroded);
        }

        [Test]
        public void TheGradientIsTheSlopeOfTheBilinearSurface()
        {
            var erosion = Slope(16, 0.05f);
            var (h, gx, gy) = erosion.HeightAndGradient(3.25f, 7.5f);
            Assert.AreEqual(1f - 0.05f * 3.25f, h, 1e-5f);
            Assert.AreEqual(-0.05f, gx, 1e-5f);
            Assert.AreEqual(0f, gy, 1e-6f);
        }

        [Test]
        public void ADropletRollsDownhillAndCutsTheSlope()
        {
            var erosion = Slope(64, 0.01f);
            erosion.Settings.MaxSteps = 20;
            var original = (float[])erosion.Heights.Clone();
            erosion.Droplet(10.3f, 32.2f);
            Assert.Greater(erosion.Eroded, 0.0);
            // The changed cells lie downhill of the start, along the droplet's row
            for (int j = 0; j < 64; j++)
            for (int i = 0; i < 64; i++)
            {
                if (erosion.Heights[j * 64 + i] == original[j * 64 + i]) continue;
                Assert.GreaterOrEqual(i, 10 - erosion.Settings.Radius);
                Assert.LessOrEqual(Math.Abs(j - 32), erosion.Settings.Radius + 1);
            }
        }

        [Test]
        public void OnFlatGroundNothingHappens()
        {
            var heights = new float[32 * 32];
            for (int k = 0; k < heights.Length; k++) heights[k] = 0.5f;
            var erosion = new HydraulicErosion(heights, 32, 32);
            erosion.Run(500);
            Assert.AreEqual(0.0, erosion.Eroded);
            foreach (float h in heights) Assert.AreEqual(0.5f, h);
        }

        [Test]
        public void TheBrushAvoidsOneCellPits()
        {
            // The same rain with and without the brush: digging a single cell makes a far deeper hole
            float DeepestCut(int radius)
            {
                var erosion = NoiseTerrain(96, 5);
                erosion.Settings.Radius = radius;
                var original = (float[])erosion.Heights.Clone();
                erosion.Run(15000);
                float deepest = 0;
                for (int k = 0; k < original.Length; k++) deepest = MathF.Max(deepest, original[k] - erosion.Heights[k]);
                return deepest;
            }
            Assert.Greater(DeepestCut(0), 1.5f * DeepestCut(3));
        }

        [Test]
        public void NothingIsCutBelowTheBaseLevel()
        {
            // The map border drains water and sediment; without a floor the cells next to it deepen without bound
            var erosion = NoiseTerrain(96, 7);
            erosion.Run(30000);
            foreach (float h in erosion.Heights)
            {
                Assert.IsFalse(float.IsNaN(h));
                Assert.GreaterOrEqual(h, erosion.Settings.BaseLevel - 1e-6f);
            }
        }

        [Test]
        public void TheSameSeedErodesTheSameWay()
        {
            var a = NoiseTerrain(64, 2);
            var b = NoiseTerrain(64, 2);
            a.Run(3000);
            b.Run(3000);
            for (int k = 0; k < a.Heights.Length; k++) Assert.AreEqual(a.Heights[k], b.Heights[k]);
        }
    }
}
