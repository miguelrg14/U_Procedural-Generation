// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Atlas.Tests
{
    public class AtlasTests
    {
        static readonly Dictionary<int, World> made = new Dictionary<int, World>();

        static World Of(int seed)
        {
            if (made.TryGetValue(seed, out var w)) return w;
            var s = AtlasSettings.Default; s.Seed = seed;
            return made[seed] = new World(s);
        }

        [Test]
        public void NeighboursAreMutual_AndTheTrianglesCoverTheMap()
        {
            var web = new Web(new System.Random(1));
            for (int i = 0; i < web.Count; i++)
                for (int k = 0; k < 6; k++) { int j = web.Near(i, k); if (j >= 0) Assert.That(web.Near(j, (k + 3) % 6), Is.EqualTo(i)); }
            float area = 0f;
            foreach (var (a, b, c) in web.Triangles())
            {
                Vector2 u = web.At[b] - web.At[a], v = web.At[c] - web.At[a];
                float t = (u.x * v.y - u.y * v.x) * 0.5f;
                Assert.That(t, Is.GreaterThan(0f), "no triangle turned over");
                area += t;
            }
            Assert.That(area, Is.InRange(Web.Wide * Web.High, Web.Wide * Web.High * 1.08f));
        }

        [Test]
        public void AContour_GoesRoundWhatItShould()
        {
            var web = new Web(new System.Random(2));
            var middle = new Vector2(Web.Wide, Web.High) * 0.5f;
            var lines = web.Contour(i => 30f - Vector2.Distance(web.At[i], middle), 0f);
            Assert.That(lines.Count, Is.EqualTo(1));
            Assert.That(Web.Closed(lines[0]), Is.True);
            float area = 0f;
            for (int i = 0; i + 1 < lines[0].Count; i++) area += (lines[0][i].x * lines[0][i + 1].y - lines[0][i].y * lines[0][i + 1].x) * 0.5f;
            Assert.That(area, Is.EqualTo(Mathf.PI * 900f).Within(15f), "and the higher side is on its left");
        }

        [Test]
        public void EveryDropGetsToTheSea([NUnit.Framework.Range(1, 8)] int seed)
        {
            var w = Of(seed);
            double rain = 0, sea = 0;
            for (int i = 0; i < w.Web.Count; i++)
            {
                if (!w.Land[i]) { sea += w.Flow[i]; continue; }
                rain += w.Rain[i];
                int at = i, steps = 0;
                while (w.Land[at])
                {
                    int to = w.Down[at];
                    if (w.Land[to]) Assert.That(w.Height[to], Is.LessThan(w.Height[at]), "water does not climb");
                    at = to;
                    Assert.That(++steps, Is.LessThan(2000));
                }
            }
            Assert.That(sea, Is.EqualTo(rain).Within(rain * 0.001));
        }

        [Test]
        public void RiversGrowDownstream_AndEndInTheSeaOrInAnother()
        {
            var w = Of(3);
            var wet = new HashSet<int>();
            foreach (var r in w.Rivers) for (int k = 0; k + 1 < r.Nodes.Count; k++) wet.Add(r.Nodes[k]);
            Assert.That(w.Rivers.Count, Is.GreaterThan(8));
            foreach (var r in w.Rivers)
            {
                for (int k = 1; k + 1 < r.Nodes.Count; k++) Assert.That(w.Flow[r.Nodes[k]], Is.GreaterThanOrEqualTo(w.Flow[r.Nodes[k - 1]]));
                int end = r.Nodes[r.Nodes.Count - 1];
                Assert.That(!w.Land[end] || wet.Contains(end), Is.True);
            }
        }

        [Test]
        public void BehindTheMountainsItRainsLess()
        {
            // The same land with the wind from the west and from the east
            float Lean(float wind)
            {
                double windward = 0, lee = 0; int a = 0, b = 0;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var s = AtlasSettings.Default; s.Seed = seed; s.Wind = wind;
                    var w = new World(s);
                    for (int i = 0; i < w.Web.Count; i++)
                    {
                        int west = w.Web.Near(i, 3), east = w.Web.Near(i, 0);
                        if (!w.Land[i] || west < 0 || east < 0 || w.Height[i] < 0.15f) continue;
                        float climb = w.Height[east] - w.Height[west];
                        if (climb > 0.02f) { windward += w.Rain[i]; a++; } else if (climb < -0.02f) { lee += w.Rain[i]; b++; }
                    }
                }
                return (float)(windward / a / (lee / b));
            }
            Assert.That(Lean(0f), Is.GreaterThan(1.3f));
            Assert.That(Lean(180f), Is.LessThan(1f / 1.3f));
        }

        [Test]
        public void EveryTownCanBeReachedFromEveryOther([NUnit.Framework.Range(1, 12)] int seed)
        {
            var w = Of(seed);
            Assert.That(w.Towns.Count, Is.EqualTo(w.Settings.Towns));
            foreach (var road in w.Roads)
            {
                Assert.That(road.Nodes[0] == w.Towns[road.From].Node && road.Nodes[road.Nodes.Count - 1] == w.Towns[road.To].Node, Is.True);
                Assert.That(road.Days, Is.GreaterThan(0f));
                for (int k = 1; k < road.Nodes.Count; k++)
                {
                    bool next = false;
                    for (int s = 0; s < 6; s++) next |= w.Web.Near(road.Nodes[k - 1], s) == road.Nodes[k];
                    Assert.That(next, Is.True, "without jumps");
                    if (road.Sea && k + 1 < road.Nodes.Count) Assert.That(w.Land[road.Nodes[k]], Is.False);
                }
            }
            for (int t = 1; t < w.Towns.Count; t++)
            {
                var there = w.Journey(0, t, out float days); w.Journey(t, 0, out float back);
                Assert.That(there, Is.Not.Null);
                Assert.That(back, Is.EqualTo(days).Within(0.001f));
            }
        }

        [Test]
        public void EachRealmHasItsCapital_AndTheLandIsAllShared()
        {
            var w = Of(5);
            var capitals = new int[w.RealmNames.Length];
            foreach (var t in w.Towns) if (t.Capital) capitals[t.Realm]++;
            Assert.That(capitals, Is.All.EqualTo(1));
            for (int i = 0; i < w.Web.Count; i++) if (w.Land[i]) Assert.That(w.Realm[i], Is.InRange(0, capitals.Length - 1));
        }

        [Test]
        public void NoTwoNamesAreTheSame()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var w = Of(seed);
                var names = new HashSet<string>(w.RealmNames) { w.SeaName };
                int count = names.Count;
                Assert.That(count, Is.EqualTo(w.RealmNames.Length + 1));
                foreach (var t in w.Towns) { Assert.That(names.Add(t.Name), Is.True, t.Name); Assert.That(t.Name.Length, Is.InRange(4, 12)); }
                foreach (var r in w.Rivers) if (r.Name != null) Assert.That(names.Add(r.Name), Is.True, r.Name);
            }
        }

        [Test]
        public void NoNameCoversAnother_AndNearlyAllFit([NUnit.Framework.Range(1, 12)] int seed)
        {
            var w = Of(seed);
            var chart = new Chart(w, Tint.Ink);
            Assert.That(chart.Crossings(), Is.EqualTo(0));
            Assert.That(chart.LeftOut, Is.LessThanOrEqualTo(2));
            Assert.That(chart.Lines.Triangles.Count % 3, Is.EqualTo(0));
            foreach (var p in chart.Lines.Points) Assert.That(float.IsNaN(p.x) || float.IsNaN(p.y) || Mathf.Abs(p.x) > 200f || Mathf.Abs(p.y) > 200f, Is.False);
        }

        [Test]
        public void EveryLetterCanBeWritten()
        {
            foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'-")
            {
                var pen = new Pen();
                Lettering.Write(pen, c.ToString(), Vector2.zero, 1f, Color.black);
                Assert.That(pen.Triangles.Count, Is.GreaterThan(0), c.ToString());
                foreach (var p in pen.Points) Assert.That(p.magnitude, Is.LessThan(1f), c.ToString());
            }
        }

        [Test]
        public void TheSameSeed_IsTheSameWorld()
        {
            var a = Of(9); var s = AtlasSettings.Default; s.Seed = 9; var b = new World(s);
            Assert.That(b.Height, Is.EqualTo(a.Height));
            for (int i = 0; i < a.Towns.Count; i++) Assert.That(b.Towns[i].Name, Is.EqualTo(a.Towns[i].Name));
        }

        [Test]
        public void AWorldMadeInSteps_IsTheSameAsOneMadeAtOnce()
        {
            var a = Of(9); var s = AtlasSettings.Default; s.Seed = 9;
            var b = new World(s, later: true);
            Assert.That(b.Towns, Is.Empty, "nothing is made until asked");
            int steps = 0;
            var making = b.Make();
            while (making.MoveNext()) steps++;
            Assert.That(steps, Is.GreaterThan(8));
            Assert.That(b.Height, Is.EqualTo(a.Height));
            Assert.That(b.Rain, Is.EqualTo(a.Rain));
            Assert.That(b.Flow, Is.EqualTo(a.Flow));
            Assert.That(b.Down, Is.EqualTo(a.Down));
            Assert.That(b.Realm, Is.EqualTo(a.Realm));
            Assert.That(b.SeaName, Is.EqualTo(a.SeaName));
            Assert.That(b.Towns.Count, Is.EqualTo(a.Towns.Count));
            for (int i = 0; i < a.Towns.Count; i++) { Assert.That(b.Towns[i].Name, Is.EqualTo(a.Towns[i].Name)); Assert.That(b.Towns[i].Node, Is.EqualTo(a.Towns[i].Node)); }
            Assert.That(b.Roads.Count, Is.EqualTo(a.Roads.Count));
            for (int i = 0; i < a.Roads.Count; i++) Assert.That(b.Roads[i].Nodes, Is.EqualTo(a.Roads[i].Nodes));
        }
    }
}
