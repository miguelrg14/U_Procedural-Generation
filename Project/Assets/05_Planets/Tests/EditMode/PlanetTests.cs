// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace ProcGen.Planets.Tests
{
    public class PlanetTests
    {
        [Test]
        public void FaceFramesAreRightHanded()
        {
            for (int f = 0; f < 6; f++)
            {
                var cross = Vector3.Cross(CubeSphere.AxisA[f], CubeSphere.AxisB[f]);
                Assert.Less(Vector3.Distance(cross, CubeSphere.Normal[f]), 1e-6f, $"face {f}");
            }
        }

        [Test]
        public void SpherifyKeepsCellsFarMoreEven()
        {
            // Measured: 5.03 for normalize and 1.29 for spherify on a 64² grid
            Assert.Greater(CubeSphere.AreaRatio(64, CubeMapping.Normalize), 4.5f);
            Assert.Less(CubeSphere.AreaRatio(64, CubeMapping.Spherify), 1.35f);
        }

        [Test]
        public void FacesMeetWithoutSeams()
        {
            foreach (var mapping in new[] { CubeMapping.Normalize, CubeMapping.Spherify })
            for (int f = 0; f < 6; f++)
            for (int k = 0; k <= 8; k++)
            {
                // A point on this face's edge u = 1 must also be a point on another face's border
                var p = CubeSphere.Direction(f, 1f, k / 8f, mapping);
                Assert.AreEqual(1f, p.Length(), 1e-5f);
                float best = float.MaxValue;
                for (int g = 0; g < 6; g++)
                {
                    if (g == f) continue;
                    for (int q = 0; q <= 8; q++)
                    {
                        float t = q / 8f;
                        best = MathF.Min(best, Vector3.Distance(p, CubeSphere.Direction(g, 0f, t, mapping)));
                        best = MathF.Min(best, Vector3.Distance(p, CubeSphere.Direction(g, 1f, t, mapping)));
                        best = MathF.Min(best, Vector3.Distance(p, CubeSphere.Direction(g, t, 0f, mapping)));
                        best = MathF.Min(best, Vector3.Distance(p, CubeSphere.Direction(g, t, 1f, mapping)));
                    }
                }
                Assert.Less(best, 1e-6f);
            }
        }

        [Test]
        public void LodLeavesTileTheCubeAndDeepenNearTheCamera()
        {
            var leaves = new List<QuadKey>();
            PlanetLod.Leaves(new Vector3(0, 0, -1.05f), 1f, CubeMapping.Spherify, 2f, 8, leaves);
            float area = 0;
            // Depth of the leaf under the camera and of the leaf on the opposite side
            int nearDepth = 0, farDepth = 0;
            float nearest = float.MaxValue, farthest = float.MinValue;
            foreach (var key in leaves)
            {
                area += key.Size * key.Size;
                Assert.LessOrEqual(key.Depth, 8);
                var center = CubeSphere.Direction(key.Face, key.U + key.Size / 2, key.V + key.Size / 2, CubeMapping.Spherify);
                if (center.Z < nearest) { nearest = center.Z; nearDepth = key.Depth; }
                if (center.Z > farthest) { farthest = center.Z; farDepth = key.Depth; }
            }
            Assert.AreEqual(6f, area, 1e-4f, "the leaves cover all six faces exactly once");
            Assert.Greater(nearDepth, farDepth + 3);

            PlanetLod.Leaves(new Vector3(0, 0, -50f), 1f, CubeMapping.Spherify, 2f, 8, leaves);
            Assert.AreEqual(6, leaves.Count, "from far away each face is one patch");
        }

        static PlanetShape Moon() => new PlanetShape(new PlanetSettings
        {
            Seed = 5, HasOcean = false, ContinentHeight = 0.01f, RidgeHeight = 0.003f,
            CraterCount = 400, CraterMinRadius = 0.012f, CraterMaxRadius = 0.3f,
        });

        [Test]
        public void PatchesFaceOutwardAndSitOnTheSurface()
        {
            var shape = Moon();
            var patch = PlanetPatch.Build(new QuadKey(2, 3, 5, 1), 16, shape, 1f, CubeMapping.Spherify);
            int grid = 17 * 17;
            for (int t = 0; t < 16 * 16 * 6; t += 3)
            {
                Vector3 a = patch.Vertices[patch.Triangles[t]], b = patch.Vertices[patch.Triangles[t + 1]], c = patch.Vertices[patch.Triangles[t + 2]];
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c), 0f);
            }
            for (int v = 0; v < grid; v++)
            {
                var p = patch.Vertices[v];
                Assert.AreEqual(1f + shape.Height(Vector3.Normalize(p)), p.Length(), 1e-4f);
                Assert.Greater(Vector3.Dot(patch.Normals[v], Vector3.Normalize(p)), 0.5f);
            }
        }

        [Test]
        public void NeighbouringPatchesShareTheirEdge()
        {
            // Two squares side by side on one face: the right edge of one is the left edge of the other
            var shape = Moon();
            var left = PlanetPatch.Build(new QuadKey(4, 2, 1, 2), 8, shape, 1f, CubeMapping.Spherify);
            var right = PlanetPatch.Build(new QuadKey(4, 2, 2, 2), 8, shape, 1f, CubeMapping.Spherify);
            for (int j = 0; j <= 8; j++)
            {
                int l = j * 9 + 8, r = j * 9;
                Assert.Less(Vector3.Distance(left.Vertices[l], right.Vertices[r]), 1e-5f);
                // Normals come from a padded ring of samples, so they agree on the shared edge
                Assert.Greater(Vector3.Dot(left.Normals[l], right.Normals[r]), 0.9999f);
            }
        }

        [Test]
        public void AnOceanIsFlatAtSeaLevel()
        {
            var earth = new PlanetShape(new PlanetSettings { Seed = 3 });
            int under = 0;
            for (int f = 0; f < 6; f++)
            {
                var patch = PlanetPatch.Build(new QuadKey(f, 0, 0, 0), 16, earth, 1f, CubeMapping.Spherify, 0f);
                for (int v = 0; v < 17 * 17; v++)
                {
                    Assert.GreaterOrEqual(patch.Vertices[v].Length(), 1f - 1e-5f);
                    if (patch.Heights[v] < 0) under++;
                }
            }
            Assert.Greater(under, 200, "there is sea");
        }

        [Test]
        public void CratersHaveAFlatFloorAndARaisedRim()
        {
            var shape = Moon();
            // Flat within 2 % of the depth: the rim's Gaussian tail still reaches the floor a little
            Assert.AreEqual(shape.CraterProfile(0f), shape.CraterProfile(0.3f), 0.005f, "flat floor");
            Assert.Less(shape.CraterProfile(0f), 0f);
            float rim = shape.CraterProfile(1f);
            Assert.Greater(rim, shape.CraterProfile(0.8f));
            Assert.Greater(rim, shape.CraterProfile(1.3f));
            Assert.Greater(rim, 0f);
            Assert.AreEqual(0f, shape.CraterProfile(2.5f), 1e-4f, "no effect far outside");
        }

        [Test]
        public void CraterSizesFollowAPowerLaw()
        {
            var shape = Moon();
            int small = 0, large = 0;
            foreach (var c in shape.Craters)
            {
                Assert.GreaterOrEqual(c.Radius, 0.012f - 1e-6f);
                Assert.LessOrEqual(c.Radius, 0.3f + 1e-6f);
                Assert.AreEqual(1f, c.Center.Length(), 1e-5f);
                if (c.Radius < 0.024f) small++;
                if (c.Radius > 0.048f) large++;
            }
            // N(> r) ∝ r^−2.2: doubling the radius leaves about a fifth
            Assert.Greater(small, 3 * large);
            Assert.Greater(large, 0);
        }

        [Test]
        public void TheSameSeedGivesTheSamePlanet()
        {
            var a = Moon();
            var b = Moon();
            var p = Vector3.Normalize(new Vector3(0.3f, -0.5f, 0.8f));
            Assert.AreEqual(a.Height(p), b.Height(p));
        }
    }
}
