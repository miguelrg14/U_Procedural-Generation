// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.City.Tests
{
    public class CityTests
    {
        static CityPlan Make(CityStyle style, int seed, bool river = true)
        {
            var s = CitySettings.Default;
            s.Style = style;
            s.Seed = seed;
            s.River = river;
            s.Radius = 400;
            return new CityPlan(s);
        }

        [Test]
        public void Field_AddsUpDirections_NotArrows()
        {
            // Two grids a quarter turn apart are the same grid: they must add up, not cancel out
            var field = new StreetField(0, 1);
            field.AddGrid(Vector2.zero, 0.1f, 1000);
            field.AddGrid(Vector2.zero, 0.1f + Mathf.PI, 1000);
            var d = field.Direction(new Vector2(30, 40));
            Assert.AreEqual(1, Mathf.Abs(Vector2.Dot(d, new Vector2(Mathf.Cos(0.1f), Mathf.Sin(0.1f)))), 1e-4f);
        }

        [Test]
        public void Field_AroundACentre_GoesInRings()
        {
            var field = new StreetField(0, 1);
            field.AddRadial(Vector2.zero, 500);
            foreach (var p in new[] { new Vector2(100, 0), new Vector2(-70, 90), new Vector2(0, -200) })
                Assert.AreEqual(0, Vector2.Dot(field.Direction(p), p.normalized), 1e-3f);
        }

        [Test]
        public void RiverBanks_AreHalfItsWidthFromTheMiddle()
        {
            var river = new River(0.7f, 50, 60, 180, 1, 60);
            for (float u = -300; u < 300; u += 37)
                foreach (int side in new[] { -1, 1 })
                    Assert.AreEqual(30, Mathf.Abs(river.Distance(river.Bank(u, side))), 1.5f);
        }

        [TestCase(CityStyle.Patchwork, 1)]
        [TestCase(CityStyle.Patchwork, 2)]
        [TestCase(CityStyle.Radial, 1)]
        [TestCase(CityStyle.Radial, 3)]
        public void Streets_MeetOnlyAtCorners(CityStyle style, int seed)
        {
            // Euler: in a plan with no street over another, corners - stretches + regions = 1 + separate parts
            var streets = Make(style, seed).Streets;
            streets.Blocks();
            int corners = streets.Links.Count(l => l.Count > 0), stretches = streets.Links.Sum(l => l.Count) / 2;
            Assert.AreEqual(1 + Parts(streets), corners - stretches + streets.Faces);
        }

        static int Parts(StreetGraph g)
        {
            var seen = new bool[g.Nodes.Count];
            int parts = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                if (seen[i] || g.Links[i].Count == 0) continue;
                parts++;
                var open = new Stack<int>();
                open.Push(i);
                seen[i] = true;
                while (open.Count > 0)
                    foreach (var (n, _) in g.Links[open.Pop()])
                        if (!seen[n])
                        {
                            seen[n] = true;
                            open.Push(n);
                        }
            }
            return parts;
        }

        [Test]
        public void Streets_HaveNoDeadEnds_AndLinksGoBothWays()
        {
            var g = Make(CityStyle.Patchwork, 3).Streets;
            for (int i = 0; i < g.Nodes.Count; i++)
            {
                Assert.AreNotEqual(1, g.Links[i].Count);
                foreach (var (n, road) in g.Links[i]) Assert.IsTrue(g.Links[n].Contains((i, road)));
            }
        }

        [TestCase(CityStyle.Patchwork)]
        [TestCase(CityStyle.Radial)]
        [TestCase(CityStyle.Grid)]
        public void Blocks_CoverTheCity(CityStyle style)
        {
            var plan = Make(style, 1);
            float area = plan.Streets.Blocks().Sum(b => b.Area);
            Assert.AreEqual(Mathf.PI * 396 * 396, area, Mathf.PI * 396 * 396 * 0.02f);
        }

        [Test]
        public void OnlyAvenues_CrossTheRiver()
        {
            var plan = Make(CityStyle.Patchwork, 1);
            int bridges = 0;
            for (int a = 0; a < plan.Streets.Nodes.Count; a++)
                foreach (var (b, road) in plan.Streets.Links[a])
                {
                    var middle = (plan.Streets.Nodes[a] + plan.Streets.Nodes[b]) / 2;
                    if (Mathf.Abs(plan.Field.River.Distance(middle)) > plan.Field.River.Width * 0.35f) continue;
                    if (middle.magnitude > 385) continue; // the ring road goes over it too
                    Assert.AreEqual(Road.Avenue, road);
                    bridges++;
                }
            Assert.Greater(bridges, 0);
        }

        [Test]
        public void SplittingDents_LeavesConvexPieces_AndLosesNoLand()
        {
            var plot = new Plot();
            foreach (var p in new[] { new Vector2(0, 0), new Vector2(40, 0), new Vector2(40, 30), new Vector2(22, 12), new Vector2(15, 30), new Vector2(0, 30) })
            {
                plot.Points.Add(p);
                plot.Sides.Add(0);
            }
            var pieces = new List<Plot>();
            plot.SplitDents(pieces);
            Assert.Greater(pieces.Count, 1);
            Assert.AreEqual(plot.Area, pieces.Sum(p => p.Area), 0.01f);
            foreach (var piece in pieces) Assert.IsTrue(CityPlan.Holds(piece, piece.Center, 0.01f));
            foreach (var piece in pieces) AssertConvex(piece);
        }

        static void AssertConvex(Plot plot)
        {
            int n = plot.Points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = plot.Points[(i + 1) % n] - plot.Points[i], b = plot.Points[(i + 2) % n] - plot.Points[(i + 1) % n];
                Assert.Greater(a.x * b.y - a.y * b.x, -0.03f * a.magnitude * b.magnitude - 1e-3f);
            }
        }

        [Test]
        public void Inset_MovesEachSideByItsOwnAmount()
        {
            var plot = new Plot();
            plot.Points.AddRange(new[] { new Vector2(0, 0), new Vector2(20, 0), new Vector2(20, 10), new Vector2(0, 10) });
            plot.Sides.AddRange(new[] { 1, -1, -1, -1 });
            Assert.AreEqual((20 - 2) * (10 - 4 - 1), plot.Inset(side => side == 1 ? 4 : 1).Area, 0.01f);
            Assert.IsNull(plot.Inset(_ => 6));
        }

        [Test]
        public void Dividing_KeepsTheLand_AndPlotsAboutTheSizeAsked()
        {
            var plot = new Plot();
            plot.Points.AddRange(new[] { new Vector2(0, 0), new Vector2(90, 5), new Vector2(80, 60), new Vector2(-5, 50) });
            plot.Sides.AddRange(new[] { 0, 0, 0, 0 });
            var plots = new List<Plot>();
            plot.Divide(500, new System.Random(1), plots);
            Assert.AreEqual(plot.Area, plots.Sum(p => p.Area), 0.5f);
            foreach (var p in plots) Assert.LessOrEqual(p.Area, 750.5f);
            Assert.Greater(plots.Count(p => p.HasRoad), plots.Count * 0.7f);
        }

        [Test]
        public void Buildings_StayOffTheStreets_AndOutOfTheWater()
        {
            var plan = Make(CityStyle.Patchwork, 2);
            Assert.Greater(plan.Buildings.Count, 200);
            foreach (var b in plan.Buildings)
            {
                var c = b.Base.Center;
                Assert.IsFalse(plan.Field.River.Contains(c));
                foreach (var p in b.Base.Points)
                    for (int i = 0; i < plan.Streets.Nodes.Count; i++)
                        if (plan.Streets.Links[i].Count > 0) Assert.Greater((plan.Streets.Nodes[i] - p).magnitude, 2.5f);
            }
        }

        [Test]
        public void SameSeed_SameCity()
        {
            CityPlan a = Make(CityStyle.Radial, 7), b = Make(CityStyle.Radial, 7), c = Make(CityStyle.Radial, 8);
            Assert.AreEqual(a.Buildings.Count, b.Buildings.Count);
            Assert.AreEqual(a.Streets.Length, b.Streets.Length);
            Assert.AreNotEqual(a.Streets.Length, c.Streets.Length);
        }

        [Test]
        public void Detour_OfAGrid_IsNearFourOverPi()
        {
            // The average over all directions for streets in a grid. Rings and avenues cut a few corners.
            Assert.That(Make(CityStyle.Grid, 1, false).Streets.Detour(12, 1), Is.InRange(1.17f, 1.31f));
        }

        [Test]
        public void Cars_StayOnTheirStreet_AndKeepMoving()
        {
            var plan = Make(CityStyle.Patchwork, 1);
            var traffic = new Traffic(plan.Streets, 100, 1);
            var start = traffic.Cars.Select(c => c.Position).ToArray();
            for (int i = 0; i < 1200; i++) traffic.Step(1 / 60f);
            int moved = 0;
            for (int i = 0; i < 100; i++)
            {
                var car = traffic.Cars[i];
                Vector2 a = plan.Streets.Nodes[car.From], b = plan.Streets.Nodes[car.To], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(car.Position - a, ab) / ab.sqrMagnitude);
                Assert.Less((car.Position - a - ab * t).magnitude, 9f);
                if ((car.Position - start[i]).magnitude > 15) moved++;
            }
            Assert.Greater(moved, 80);
        }
    }
}
