// Miguel Rodríguez Gallego
using NUnit.Framework;

namespace ProcGen.MapGenerators.Tests
{
    /// <summary> The three generators: determinism, their rules and what each one is known for </summary>
    public class GenerationTests
    {
        const int Width = 48, Height = 30;

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(42)]
        public void WaveFunctionCollapse_FinishesWithEveryRoadConnected(int seed)
        {
            var wfc = new WaveFunctionCollapse(Width, Height, seed);
            Assert.AreEqual(WfcStatus.Done, wfc.Run());
            Assert.AreEqual(Width * Height, wfc.Decided);
            Assert.IsTrue(WaveFunctionCollapse.IsConsistent(wfc.Result()), "every road continues into its neighbour");
        }

        [Test]
        public void WaveFunctionCollapse_StartsWithEveryTileEverywhere()
        {
            var wfc = new WaveFunctionCollapse(Width, Height, 3);
            Assert.AreEqual(WaveFunctionCollapse.TileCount, wfc.OptionCount(0, 0));
            Assert.AreEqual(WaveFunctionCollapse.TileCount, wfc.OptionCount(Width / 2, Height / 2));
            Assert.AreEqual(0, wfc.Decided);
        }

        [Test]
        public void WaveFunctionCollapse_PropagatesAnObservationToTheNeighbours()
        {
            var wfc = new WaveFunctionCollapse(Width, Height, 3);
            wfc.Step();
            var (x, y) = wfc.LastObserved;
            int tile = wfc.TileAt(x, y);
            Assert.GreaterOrEqual(tile, 0);
            int nx = x + 1 < Width ? x + 1 : x - 1;
            int side = nx > x ? WaveFunctionCollapse.East : WaveFunctionCollapse.West;
            int neighbour = wfc.Options(nx, y);
            for (int t = 0; t < WaveFunctionCollapse.TileCount; t++)
                if ((neighbour & (1 << t)) != 0)
                    Assert.IsTrue(WaveFunctionCollapse.Fit(tile, side, t), "the neighbour keeps only the tiles that fit");
            Assert.Greater(wfc.Eliminations, 0);
        }

        [Test]
        public void WaveFunctionCollapse_TilesFitOnlyWhenTheSharedSideMatches()
        {
            int straight = WaveFunctionCollapse.East | WaveFunctionCollapse.West;
            Assert.IsTrue(WaveFunctionCollapse.Fit(straight, WaveFunctionCollapse.East, straight));
            Assert.IsFalse(WaveFunctionCollapse.Fit(straight, WaveFunctionCollapse.East, 0), "a road can't end against empty ground");
            Assert.IsTrue(WaveFunctionCollapse.Fit(straight, WaveFunctionCollapse.North, 0));
        }

        [Test]
        public void WaveFunctionCollapse_EntropyIsZeroOnlyForDecidedCells()
        {
            var wfc = new WaveFunctionCollapse(Width, Height, 5);
            Assert.Greater(wfc.Entropy(Width / 2, Height / 2), 0f);
            wfc.Run();
            Assert.AreEqual(0f, wfc.Entropy(Width / 2, Height / 2), 1e-5f);
        }

        [Test]
        public void WaveFunctionCollapse_SameSeedSameMap()
        {
            var a = new WaveFunctionCollapse(Width, Height, 11);
            var b = new WaveFunctionCollapse(Width, Height, 11);
            a.Run();
            b.Run();
            CollectionAssert.AreEqual(a.Result(), b.Result());
        }

        [Test]
        public void Noise_IsDeterministic()
        {
            var a = new NoiseTerrain(Width, Height, 9).Generate();
            var b = new NoiseTerrain(Width, Height, 9).Generate();
            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void Noise_HasEveryBiome()
        {
            var shares = Biomes.Composition(new NoiseTerrain(64, 40, 3).Generate());
            foreach (float share in shares) Assert.Greater(share, 0f);
        }

        [Test]
        public void Noise_IslandHasWaterAtTheBorder()
        {
            var map = new NoiseTerrain(Width, Height, 4) { Island = true }.Generate();
            Assert.AreEqual(Biome.Water, map[0, 0]);
            Assert.AreEqual(Biome.Water, map[Width - 1, Height - 1]);
        }

        [Test]
        public void Noise_StaysInRange()
        {
            var noise = new NoiseTerrain(Width, Height, 2);
            for (float x = 0; x < 20; x += 0.37f)
            for (float y = 0; y < 20; y += 0.41f)
                Assert.That(noise.Perlin(x, y), Is.InRange(-1.01f, 1.01f));
        }

        [Test]
        public void Caves_SmoothingRemovesIsolatedCells()
        {
            var caves = new CaveAutomaton(Width, Height, 8);
            int Isolated()
            {
                int count = 0;
                for (int x = 1; x < Width - 1; x++)
                for (int y = 1; y < Height - 1; y++)
                    if (!caves.IsRock(x, y) && caves.RockNeighbours(x, y) == 8) count++;
                return count;
            }
            int before = Isolated();
            for (int i = 0; i < 5; i++) caves.Step();
            Assert.Greater(before, 0);
            Assert.AreEqual(0, Isolated());
            Assert.AreEqual(5, caves.Iteration);
        }

        [Test]
        public void Caves_StartWithTheRequestedFill()
        {
            var caves = new CaveAutomaton(200, 200, 1) { Fill = 0.3f };
            caves.Randomize();
            Assert.That(caves.RockShare(), Is.InRange(0.27f, 0.33f));
        }

        [Test]
        public void Composition_AddsUpToOne()
        {
            var shares = Biomes.Composition(new NoiseTerrain(Width, Height, 1).Generate());
            float sum = 0f;
            foreach (float s in shares) sum += s;
            Assert.AreEqual(1f, sum, 1e-4f);
        }
    }
}
