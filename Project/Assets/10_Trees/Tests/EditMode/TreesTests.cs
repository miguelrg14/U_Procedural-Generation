// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Trees.Tests
{
    public class TreesTests
    {
        static GroveSettings With(Crown crown, int trees = 1, int seed = 4)
        {
            var s = GroveSettings.Default;
            s.Crown = crown; s.Trees = trees; s.Seed = seed;
            return s;
        }

        [Test] public void EveryCrownFillsAndUsesNearlyAllItsLight([Values] Crown crown)
        {
            var grove = new Grove(With(crown));
            Assert.AreEqual(grove.Settings.Points, grove.Light.Length);
            Assert.Greater(grove.ShareUsed(), 0.95f);
            Assert.Greater(grove.Nodes.Count, 800);
        }

        [Test] public void EachPieceGrowsFromAnEarlierOneAndNearIt()
        {
            var grove = new Grove(With(Crown.Round, 3));
            int feet = 0;
            for (int i = 0; i < grove.Nodes.Count; i++)
            {
                int p = grove.Parents[i];
                if (p < 0) { feet++; Assert.AreEqual(0, grove.Nodes[i].y, 1e-4f); continue; }
                Assert.Less(p, i);
                Assert.LessOrEqual(grove.Born[p], grove.Born[i]);
                Assert.AreEqual(grove.Tree[p], grove.Tree[i], "a branch cannot change trees");
                Assert.Less(Vector3.Distance(grove.Nodes[i], grove.Nodes[p]), GroveSettings.Step * 1.5f);
            }
            Assert.AreEqual(3, feet);
        }

        [Test] public void PointsWithinReachAreUsedAndTheRestAreNot()
        {
            var s = With(Crown.Round);
            s.Points = 800;
            var grove = new Grove(s);
            // Branches are smoothed after growing, which moves them a little
            for (int i = 0; i < grove.Light.Length; i++)
            {
                float near = float.MaxValue;
                foreach (var n in grove.Nodes) near = Mathf.Min(near, Vector3.Distance(n, grove.Light[i]));
                if (grove.Used[i] == int.MaxValue) Assert.Greater(near, s.Reach - 0.12f);
                else Assert.Less(near, s.Reach + 0.12f);
            }
        }

        [Test] public void ABranchCarriesTheWaterOfAllItsChildren()
        {
            var grove = new Grove(With(Crown.Round));
            var sum = new double[grove.Nodes.Count];
            for (int i = 1; i < sum.Length; i++) sum[grove.Parents[i]] += Math.Pow(grove.Radii[i], 2.35);
            for (int i = 0; i < sum.Length; i++)
            {
                if (sum[i] == 0) continue;
                Assert.AreEqual(1, sum[i] / Math.Pow(grove.Radii[i], 2.35), 0.01);
                Assert.GreaterOrEqual(grove.Radii[i], grove.Radii[grove.Main[i]] - 1e-6f);
            }
        }

        [Test] public void BranchingLooksLikeThatOfRealTrees([Values] Crown crown)
        {
            float sum = 0;
            for (int seed = 1; seed <= 4; seed++) sum += new Grove(With(crown, 1, seed)).Bifurcation();
            Assert.That(sum / 4, Is.InRange(2.5f, 6f));
        }

        [Test] public void TreesTogetherUseTheLightOfTheirNeighbours()
        {
            var grove = new Grove(With(Crown.Round, 6));
            int perTree = grove.Settings.Points, taken = 0, used = 0;
            for (int i = 0; i < grove.Light.Length; i++)
            {
                if (grove.Used[i] == int.MaxValue) continue;
                used++;
                float near = float.MaxValue; int tree = -1;
                for (int n = 0; n < grove.Nodes.Count; n += 2) { float d = (grove.Nodes[n] - grove.Light[i]).sqrMagnitude; if (d < near) { near = d; tree = grove.Tree[n]; } }
                if (tree != i / perTree) taken++;
            }
            Assert.That(taken / (float)used, Is.InRange(0.03f, 0.4f));
        }

        [Test] public void TheSameSeedGrowsTheSameTree()
        {
            CollectionAssert.AreEqual(new Grove(With(Crown.Cone)).Nodes, new Grove(With(Crown.Cone)).Nodes);
            CollectionAssert.AreNotEqual(new Grove(With(Crown.Cone)).Nodes, new Grove(With(Crown.Cone, 1, 5)).Nodes);
        }

        [Test] public void MeshesAreFiniteAndAsLongAsTheyShould()
        {
            var grove = new Grove(With(Crown.Weeping, 2));
            var bark = GroveMesh.Bark(grove);
            var leaves = GroveMesh.Leaves(grove, 1.5f, 0.17f);
            Assert.AreEqual(grove.Light.Length * 4, GroveMesh.Points(grove).Vertices);
            Assert.AreEqual(0, leaves.Vertices % 4);
            foreach (var m in new[] { bark, leaves })
            {
                var mesh = m.ToMesh("test");
                foreach (var v in mesh.vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z));
                foreach (var n in mesh.normals) Assert.AreEqual(1, n.magnitude, 1e-2f);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}
