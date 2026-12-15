// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace ProcGen.Isosurfaces.Tests
{
    public class IsosurfaceTests
    {
        static ScalarField3 Grid(int cells, Func<Vector3, float> f)
        {
            var field = new ScalarField3(cells + 1, cells + 1, cells + 1) { Origin = new Vector3(-1f), Spacing = 2f / cells };
            field.Fill(f);
            return field;
        }

        static IsoMesh March(ScalarField3 field, bool interpolate = true)
        {
            var mesh = new IsoMesh();
            MarchingCubes.Polygonise(field, 0f, interpolate, mesh);
            return mesh;
        }

        // ------------------------------------------------------------------ table

        [Test]
        public void TheGeneratedTableHasTheKnownShapes()
        {
            Assert.AreEqual(0, MarchingCubesTable.Triangles[0].Length);
            Assert.AreEqual(0, MarchingCubesTable.Triangles[255].Length);
            Assert.AreEqual(1, MarchingCubesTable.Triangles[1].Length / 3, "one corner: a triangle");
            Assert.AreEqual(2, MarchingCubesTable.Triangles[3].Length / 3, "one edge: a quad");
            Assert.AreEqual(2, MarchingCubesTable.Triangles[15].Length / 3, "one face: a quad across the cube");
            int most = 0;
            foreach (var t in MarchingCubesTable.Triangles) most = Math.Max(most, t.Length / 3);
            Assert.LessOrEqual(most, 5, "no case needs more than five triangles");
        }

        [Test]
        public void EveryTriangleUsesOnlyCrossedEdges()
        {
            for (int mask = 0; mask < 256; mask++)
                foreach (int e in MarchingCubesTable.Triangles[mask])
                {
                    bool a = (mask >> MarchingCubesTable.EdgeCorners[e, 0] & 1) != 0;
                    bool b = (mask >> MarchingCubesTable.EdgeCorners[e, 1] & 1) != 0;
                    Assert.AreNotEqual(a, b, $"case {mask} uses edge {e}");
                }
        }

        // ------------------------------------------------------------------ meshes

        [Test]
        public void RandomFieldsGiveClosedConsistentlyWoundMeshes()
        {
            // Noise at every sample hits every ambiguous case; a sealed border means the surface has nowhere to end
            var random = new Random(1);
            var mesh = new IsoMesh();
            for (int trial = 0; trial < 200; trial++)
            {
                var field = new ScalarField3(7, 7, 7);
                for (int k = 0; k < field.Values.Length; k++) field.Values[k] = (float)random.NextDouble() * 2f - 1f;
                field.SealBorder(-1f);
                MarchingCubes.Polygonise(field, 0f, true, mesh);
                var topology = new MeshTopology(mesh);
                Assert.AreEqual(0, topology.BoundaryEdges, $"trial {trial}");
                Assert.AreEqual(0, topology.FlippedEdges, $"trial {trial}");
            }
        }

        [Test]
        public void ASphereIsOneClosedBlobWithTheRightSize()
        {
            var mesh = March(Grid(40, p => Fields.Sphere(p, Vector3.Zero, 0.7f)));
            var topology = new MeshTopology(mesh);
            Assert.IsTrue(topology.Closed);
            Assert.AreEqual(2, topology.Euler);
            var (area, volume) = MarchingCubes.Measure(mesh);
            Assert.AreEqual(4 * Math.PI * 0.49, area, 0.01 * 4 * Math.PI * 0.49);
            Assert.AreEqual(4 / 3.0 * Math.PI * 0.343, volume, 0.01 * 4 / 3.0 * Math.PI * 0.343);
            foreach (var p in mesh.Vertices) Assert.AreEqual(0.7f, p.Length(), 0.002f);
        }

        [Test]
        public void NormalsAndWindingPointOutward()
        {
            var field = Grid(40, p => Fields.Sphere(p, Vector3.Zero, 0.7f));
            var mesh = March(field);
            for (int k = 0; k < mesh.Vertices.Count; k++)
                Assert.Greater(Vector3.Dot(mesh.Normals[k], Vector3.Normalize(mesh.Vertices[k])), 0.99f);

            // Interpolation can fold a sliver; any triangle facing in must be tiny. Without it, none does
            foreach (bool interpolate in new[] { true, false })
            {
                mesh = March(field, interpolate);
                double total = 0;
                var crosses = new List<Vector3>();
                for (int n = 0; n < mesh.Triangles.Count; n += 3)
                {
                    Vector3 a = mesh.Vertices[mesh.Triangles[n]], b = mesh.Vertices[mesh.Triangles[n + 1]], c = mesh.Vertices[mesh.Triangles[n + 2]];
                    var cross = Vector3.Cross(b - a, c - a);
                    total += cross.Length();
                    if (Vector3.Dot(cross, a + b + c) <= 0) crosses.Add(cross);
                }
                double mean = total / mesh.TriangleCount;
                if (!interpolate) Assert.AreEqual(0, crosses.Count);
                foreach (var cross in crosses) Assert.Less(cross.Length(), 0.05 * mean);
            }
        }

        [Test]
        public void EulerCountsBlobsAndTunnels()
        {
            var two = March(Grid(32, p => MathF.Max(Fields.Sphere(p, new Vector3(-0.45f, 0, 0), 0.35f),
                                                     Fields.Sphere(p, new Vector3(0.45f, 0, 0), 0.35f))));
            Assert.AreEqual(4, new MeshTopology(two).Euler, "two spheres");

            var field = Grid(64, p => Fields.Gyroid(p, 6f, 0.35f));
            field.SealBorder(-1f);
            var gyroid = new MeshTopology(March(field));
            Assert.IsTrue(gyroid.Closed);
            Assert.Less(gyroid.Euler, -20, "a gyroid sheet is full of tunnels");
        }

        [Test]
        public void TopologySpotsAHole()
        {
            var mesh = March(Grid(16, p => Fields.Sphere(p, Vector3.Zero, 0.6f)));
            mesh.Triangles.RemoveRange(0, 3);
            var topology = new MeshTopology(mesh);
            Assert.AreEqual(3, topology.BoundaryEdges);
            Assert.IsFalse(topology.Closed);
        }

        [Test]
        public void AnOpenFieldLeavesTheWallsOpenUnlessSealed()
        {
            var field = Grid(24, p => Fields.Caves(new Noise3D(3), p, 1.6f, 0.8f));
            Assert.Greater(new MeshTopology(March(field)).BoundaryEdges, 0);
            field.SealBorder(-1f);
            Assert.IsTrue(new MeshTopology(March(field)).Closed);
        }

        // ------------------------------------------------------------------ marching squares

        static float[] Circle(int n, float cx, float cy, float r)
        {
            var values = new float[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                values[j * n + i] = r - MathF.Sqrt((i - cx) * (i - cx) + (j - cy) * (j - cy));
            return values;
        }

        [Test]
        public void ACircleHasTheRightLengthAndArea()
        {
            var segments = new List<(Vector2 a, Vector2 b)>();
            var fills = new List<Vector2[]>();
            MarchingSquares.Contour(Circle(65, 32.3f, 31.7f, 20f), 65, 65, 0f, true, SaddleRule.Average, segments, fills);
            double length = 0, area = 0;
            foreach (var (a, b) in segments) length += (b - a).Length();
            foreach (var f in fills) area += MarchingSquares.Area(f);
            Assert.AreEqual(2 * Math.PI * 20, length, 0.002 * 2 * Math.PI * 20);
            Assert.AreEqual(Math.PI * 400, area, 0.002 * Math.PI * 400);
        }

        [Test]
        public void SegmentsChainIntoClosedLoopsWithTheInsideOnTheLeft()
        {
            var segments = new List<(Vector2 a, Vector2 b)>();
            MarchingSquares.Contour(Circle(33, 15.6f, 16.2f, 9f), 33, 33, 0f, true, SaddleRule.Separate, segments);
            foreach (var (a, b) in segments)
            {
                // Neighbouring cells compute a shared crossing from opposite ends of the edge, so it matches to rounding.
                // (Two crossings can also sit within 1e-5 of each other beside a sample close to the iso level.)
                float nearest = float.MaxValue;
                foreach (var (c, _) in segments) nearest = MathF.Min(nearest, Vector2.Distance(b, c));
                Assert.Less(nearest, 1e-4f, "every segment end is the start of another");
                // Inside on the left: the centre is to the left of each segment (a sliver beside a sample on the
                // iso level can have no length, and no direction to check)
                var d = b - a;
                if (d.Length() < 1e-4f) continue;
                var toCentre = new Vector2(15.6f, 16.2f) - a;
                Assert.Greater(d.X * toCentre.Y - d.Y * toCentre.X, 0f);
            }
        }

        [Test]
        public void TheSaddleRuleDecidesTheTopology()
        {
            var saddle = new[] { 1f, -1f, -1f, 1f }; // corners (0,0) and (1,1) inside
            var segments = new List<(Vector2 a, Vector2 b)>();
            var fills = new List<Vector2[]>();

            MarchingSquares.Contour(saddle, 2, 2, 0f, true, SaddleRule.Separate, segments, fills);
            Assert.AreEqual(2, fills.Count);
            Assert.AreEqual(0.25f, MarchingSquares.Area(fills[0]) + MarchingSquares.Area(fills[1]), 1e-5f);

            segments.Clear();
            fills.Clear();
            MarchingSquares.Contour(saddle, 2, 2, 0f, true, SaddleRule.Join, segments, fills);
            Assert.AreEqual(1, fills.Count);
            Assert.AreEqual(0.75f, MarchingSquares.Area(fills[0]), 1e-5f);

            // The mean (0) is not above the iso level, so Average keeps them apart
            fills.Clear();
            MarchingSquares.Contour(saddle, 2, 2, 0f, true, SaddleRule.Average, segments, fills);
            Assert.AreEqual(2, fills.Count);
        }

        [Test]
        public void WithoutInterpolationCrossingsSitAtEdgeMiddles()
        {
            var segments = new List<(Vector2 a, Vector2 b)>();
            MarchingSquares.Contour(new[] { 0.9f, -0.1f, -0.1f, -0.1f }, 2, 2, 0f, false, SaddleRule.Separate, segments);
            Assert.AreEqual(new Vector2(0.5f, 0f), segments[0].a);
            Assert.AreEqual(new Vector2(0f, 0.5f), segments[0].b);
        }
    }
}
