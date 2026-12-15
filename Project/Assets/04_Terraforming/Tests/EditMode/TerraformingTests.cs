// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;
using ProcGen.Isosurfaces;
using NVector3 = System.Numerics.Vector3;

namespace ProcGen.Terraforming.Tests
{
    public class TerraformingTests
    {
        static TerrainVolume Planet(int cells, float strength = 0f)
        {
            var volume = new TerrainVolume(cells);
            volume.GeneratePlanet(2, 0.6f, strength, 2.2f);
            return volume;
        }

        // ------------------------------------------------------------------ CPU

        [Test]
        public void TheBrushOnlyTouchesItsBallAndNeverTheWalls()
        {
            var volume = Planet(32);
            var before = (float[])volume.Field.Values.Clone();
            var center = new NVector3(0.95f, 0.1f, 0f); // reaches past the wall at x = 1
            volume.Brush(center, 0.2f, 0.1f);
            var f = volume.Field;
            int changed = 0;
            for (int k = 0; k < f.NZ; k++)
            for (int j = 0; j < f.NY; j++)
            for (int i = 0; i < f.NX; i++)
            {
                int index = f.Index(i, j, k);
                if (before[index] == f.Values[index]) continue;
                changed++;
                Assert.Less(NVector3.Distance(f.Position(i, j, k), center), 0.2f);
                Assert.IsTrue(i > 0 && j > 0 && k > 0 && i < f.NX - 1 && j < f.NY - 1 && k < f.NZ - 1, "wall sample changed");
            }
            Assert.Greater(changed, 0);
        }

        [Test]
        public void DensitiesStayClamped()
        {
            var volume = Planet(24);
            for (int s = 0; s < 50; s++) volume.Brush(NVector3.Zero, 0.5f, 1f);
            foreach (float v in volume.Field.Values) Assert.LessOrEqual(MathF.Abs(v), volume.Clamp + 1e-6f);
        }

        [Test]
        public void ARayFromOutsideHitsTheSphereAtItsRadius()
        {
            var volume = Planet(64);
            Assert.IsTrue(volume.Raycast(new NVector3(0.3f, 0.2f, -5f), new NVector3(0, 0, 1), out var hit));
            Assert.AreEqual(0.6f, hit.Length(), 0.003f);
            Assert.Less(hit.Z, 0f, "the near side");
            var normal = volume.Normal(hit);
            Assert.Greater(NVector3.Dot(normal, NVector3.Normalize(hit)), 0.99f);

            Assert.IsFalse(volume.Raycast(new NVector3(0.9f, 0.9f, -5f), new NVector3(0, 0, 1), out _), "passes the planet by");
            Assert.IsFalse(volume.Raycast(new NVector3(0, 0, -5f), new NVector3(0, 0, -1), out _), "points away");
        }

        [Test]
        public void DiggingMovesTheHitInward()
        {
            var volume = Planet(64);
            var origin = new NVector3(0f, 0f, -5f);
            var forward = new NVector3(0, 0, 1);
            volume.Raycast(origin, forward, out var before);
            for (int s = 0; s < 10; s++) volume.Brush(before, 0.15f, -0.05f);
            Assert.IsTrue(volume.Raycast(origin, forward, out var after));
            Assert.Greater(after.Z - before.Z, 0.05f, "the crater floor is deeper");
        }

        [Test]
        public void ThePlanetMeshIsClosedEvenAfterDiggingThroughTheWall()
        {
            var volume = Planet(32, 0.14f);
            volume.Brush(new NVector3(0.95f, 0f, 0f), 0.4f, 0.5f); // raise ground up against the wall
            var mesh = new IsoMesh();
            MarchingCubes.Polygonise(volume.Field, 0f, true, mesh);
            Assert.IsTrue(new MeshTopology(mesh).Closed);
        }

        // ------------------------------------------------------------------ GPU

        static void RequireGpu()
        {
            if (!GpuTerrain.Supported) Assert.Ignore("No compute shaders on this device (for example under -nographics)");
        }

        [Test]
        public void TheGpuMakesAsManyTrianglesAsTheCpu()
        {
            RequireGpu();
            var volume = Planet(48, 0.14f);
            using var gpu = new GpuTerrain(volume, 1f);
            gpu.March(false);
            var mesh = new IsoMesh();
            MarchingCubes.Polygonise(volume.Field, 0f, true, mesh);
            Assert.Greater(mesh.TriangleCount, 1000);
            Assert.AreEqual(mesh.TriangleCount, gpu.ReadTriangleCount());
        }

        [Test]
        public void TheGpuBrushMatchesTheCpuBrush()
        {
            RequireGpu();
            var volume = Planet(40, 0.1f);
            using var gpu = new GpuTerrain(volume);
            var center = new UnityEngine.Vector3(0.2f, 0.5f, -0.3f);
            gpu.Brush(center, 0.25f, -0.07f);
            gpu.Brush(center * 0.9f, 0.1f, 0.04f);
            volume.Brush(new NVector3(center.x, center.y, center.z), 0.25f, -0.07f);
            var c2 = center * 0.9f;
            volume.Brush(new NVector3(c2.x, c2.y, c2.z), 0.1f, 0.04f);

            var fromGpu = new float[volume.Field.Values.Length];
            gpu.Density.GetData(fromGpu);
            float worst = 0;
            for (int k = 0; k < fromGpu.Length; k++) worst = MathF.Max(worst, MathF.Abs(fromGpu[k] - volume.Field.Values[k]));
            Assert.Less(worst, 1e-5f);
        }
    }
}
