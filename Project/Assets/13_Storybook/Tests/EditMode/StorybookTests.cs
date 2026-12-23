// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Storybook.Tests
{
    public class StorybookTests
    {
        static Plan Hamlet(int seed) { var p = new Plan(); foreach (var step in Dreamer.Hamlet(seed)) step(p); return p; }
        static List<Opening> Of(Plan p, Body b) { var l = new List<Opening>(); Openings.Of(p, b, l); return l; }
        static Line Path(params Vector2[] p) => new Line { Path = true, Points = p.ToList() };

        [Test]
        public void NoDoorNorWindowIsEverCovered()
        {
            int openings = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var plan = Hamlet(seed);
                foreach (var b in plan.Bodies)
                    foreach (var o in Of(plan, b))
                    {
                        openings++; var p = b.On(o.Face, o.S, out var n) + n * 0.1f;
                        for (int k = 0; k <= 2; k++) Assert.IsFalse(plan.Within(new Vector3(p.x, o.Y + 0.1f + (o.Tall - 0.1f) * k * 0.5f, p.y), b), $"hamlet {seed}");
                        Assert.LessOrEqual(o.Y + o.Tall, b.Tall + b.Rise);
                    }
            }
            Assert.Greater(openings, 1500);
        }

        [Test]
        public void OpeningsDoNotTouchEachOther()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                var plan = Hamlet(seed);
                foreach (var b in plan.Bodies)
                {
                    var l = Of(plan, b);
                    for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) if (l[i].Face == l[j].Face)
                    {
                        float s = Mathf.Abs(l[i].S - l[j].S); if (b.Round) s = Mathf.Min(s, b.Length(0) - s);
                        Assert.IsTrue(s > (l[i].Wide + l[j].Wide) * 0.5f || l[i].Y > l[j].Y + l[j].Tall || l[j].Y > l[i].Y + l[i].Tall);
                    }
                }
            }
        }

        [Test]
        public void APathMakesADoorWhereItArrives()
        {
            for (int turn = 0; turn < 360; turn += 15)
                foreach (bool round in new[] { false, true })
                {
                    var plan = new Plan(); var b = plan.Add(new Body { Round = round, Wide = 2.5f, Deep = 1.8f, Turn = 20f, Tall = 3f }); float a = turn * Mathf.Deg2Rad; var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var near = way; while (b.Distance(near) < 0.5f) near += way * 0.05f;
                    plan.Add(Path(near, way * 9f)); var doors = Of(plan, b).Where(o => o.Door).ToList();
                    Assert.AreEqual(1, doors.Count); Assert.Less((b.On(doors[0].Face, doors[0].S, out _) - near).magnitude, 1.6f);
                }
            var through = new Plan(); var c = through.Add(new Body { Wide = 2.5f, Deep = 1.8f, Tall = 3f }); through.Add(Path(new Vector2(0.3f, -8f), new Vector2(0.3f, 8f)));
            Assert.AreEqual(2, Of(through, c).Count(o => o.Door), "in by one side and out by the other");
        }

        [Test]
        public void PathsOpenArchesInWalls()
        {
            var random = new System.Random(2); var found = new List<float>();
            for (int k = 0; k < 200; k++)
            {
                float R() => (float)random.NextDouble() * 2f - 1f; var plan = new Plan(); var wall = plan.Add(new Line { Points = { new Vector2(-9f, R() * 3f), new Vector2(0f, R() * 3f), new Vector2(9f, R() * 3f) } });
                Openings.Gates(plan, wall, found); Assert.AreEqual(0, found.Count);
                float x = R() * 6f; plan.Add(Path(new Vector2(x, -12f), new Vector2(x, 12f))); Openings.Gates(plan, wall, found); Assert.AreEqual(1, found.Count);
                var s = wall.Smooth; float at = 0f; int i = 0; while (i + 1 < s.Count && at + (s[i + 1] - s[i]).magnitude < found[0]) at += (s[i + 1] - s[i++]).magnitude; Assert.AreEqual(x, s[i].x, 0.25f);
            }
        }

        [Test]
        public void StretchingKeepsTheWindowsThatWereThere()
        {
            var plan = new Plan(); var b = plan.Add(new Body { Wide = 3f, Deep = 1.8f, Tall = 2.7f, Seed = 11 }); plan.Add(Path(new Vector2(0f, 2f), new Vector2(0f, 8f)));
            var before = Of(plan, b).Where(o => !o.Door && o.Face == 0).Select(o => b.On(0, o.S, out _)).ToList(); b.Wide = 3.05f; var after = Of(plan, b).Where(o => !o.Door && o.Face == 0).Select(o => b.On(0, o.S, out _)).ToList();
            Assert.AreEqual(before.Count, after.Count); for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i].x, after[i].x, 1e-3f, "they are counted from the middle");
        }

        [Test]
        public void OnlyNewPiecesGrow()
        {
            var plan = Hamlet(3); var mason = new Mason(); var builder = new Builder(mason); var mesh = new Mesh(); var b = plan.Bodies[0];
            Dictionary<int, float> Build(Dictionary<int, float> known, float time) { mason.Begin(known, time); builder.Build(plan, b); return mason.End(mesh); }
            var first = Build(new Dictionary<int, float>(), 1f); var same = Build(first, 50f); Assert.AreEqual(first.Count, same.Count); Assert.IsTrue(same.All(k => first[k.Key] == k.Value), "nothing changed, so nothing grows");
            b.Tall += Body.Storey; var taller = Build(first, 50f); int grown = taller.Count(k => k.Value >= 50f), kept = taller.Count - grown;
            Assert.Greater(grown, 20); Assert.Greater(kept, first.Count * 0.7f, $"{kept} of {first.Count} stay");
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        [Test]
        public void ThePlanSurvivesBeingText()
        {
            for (int seed = 1; seed <= 20; seed++) { var p = Hamlet(seed); var t = p.Write(); Assert.AreEqual(t, Plan.Read(t).Write()); Assert.AreEqual(p.Next, Plan.Read(t).Next); }
            foreach (var bad in new[] { "", null, "house", "house 1 2 3", "tower a b c d e f g h i j k", "wall 1 2 3 2", "path 1 2 3 2 NaN 1 2 3", "rm -rf", "next 99999999999999" }) Assert.IsNull(Plan.Read(bad));
            var random = new System.Random(1); var text = Hamlet(1).Write();
            for (int k = 0; k < 2000; k++) { var c = text.ToCharArray(); for (int j = 0; j < 4; j++) c[random.Next(c.Length)] = (char)random.Next(32, 127); Assert.DoesNotThrow(() => Plan.Read(new string(c))); }
        }

        [Test]
        public void GoingBackAndForthGivesTheSame()
        {
            var plan = new Plan(); var past = new Past(); past.Keep(plan); var kept = new List<string> { plan.Write() };
            foreach (var step in Dreamer.Hamlet(5)) { step(plan); past.Keep(plan); kept.Add(plan.Write()); }
            for (int i = kept.Count - 2; i >= 0; i--) Assert.AreEqual(kept[i], past.Back().Write()); Assert.IsNull(past.Back());
            for (int i = 1; i < kept.Count; i++) Assert.AreEqual(kept[i], past.Forward().Write()); Assert.IsNull(past.Forward());
        }

        [Test]
        public void WhatIsHitIsWhatIsSeen()
        {
            var plan = Hamlet(4); foreach (var b in plan.Bodies) { var top = new Vector3(b.At.x, b.Tall + b.Rise * 0.5f, b.At.y); var hit = plan.Hit(new Ray(top + new Vector3(0f, 20f, 0f), Vector3.down), out _); Assert.IsInstanceOf<Body>(hit); Assert.IsTrue(hit == b || ((Body)hit).Distance(b.At) < 0f); }
            Assert.IsNull(plan.Hit(new Ray(new Vector3(26f, 10f, 26f), Vector3.down), out var ground)); Assert.AreEqual(0f, ground.y, 1e-4f);
        }

        [Test]
        public void ManyDraggedHousesBuildWithoutTroubleAndQuickly()
        {
            var random = new System.Random(7); float R(float a, float c) => a + (c - a) * (float)random.NextDouble(); var mason = new Mason(); var mesh = new Mesh(); var watch = new Stopwatch(); int built = 0;
            for (int k = 0; k < 12; k++)
            {
                var plan = new Plan(); for (int i = 0; i < 6; i++) plan.Add(new Body { Round = i % 3 == 0, At = new Vector2(R(-5f, 5f), R(-5f, 5f)), Wide = R(1.1f, 4f), Deep = R(1.1f, 4f), Turn = R(0f, 360f), Tall = R(2.3f, 9f), Roof = (Roof)random.Next(2), Finish = (Finish)random.Next(2) }); plan.Add(new Line { Points = { new Vector2(-8f, 0f), new Vector2(0f, R(-6f, 6f)), new Vector2(8f, 0f) } }); plan.Add(Path(new Vector2(0f, -10f), new Vector2(R(-4f, 4f), 10f)));
                foreach (var t in plan.All) { watch.Start(); mason.Begin(new Dictionary<int, float>(), 0f); new Builder(mason).Build(plan, t); mason.End(mesh); watch.Stop(); built++; foreach (var v in mesh.vertices) Assert.IsTrue(v.magnitude < 60f, "a point has flown away"); }
            }
            float each = (float)watch.Elapsed.TotalMilliseconds / built; UnityEngine.Debug.Log($"{each:0.0} ms for each thing"); Assert.Less(each, 60f); UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
