// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Chronicle.Tests
{
    public class ChronicleTests
    {
        const int Seeds = 12;
        static readonly Dictionary<int, History> made = new Dictionary<int, History>();

        static History Of(int seed)
        {
            if (made.TryGetValue(seed, out var h)) return h;
            var s = HistorySettings.Default; s.Seed = seed;
            return made[seed] = History.Of(s);
        }

        static IEnumerable<History> All() { for (int seed = 1; seed <= Seeds; seed++) yield return Of(seed); }

        static string Told(History h)
        {
            var w = new Writer(h);
            return string.Join("\n", h.Events.Select(e => e.Year + " " + w.Line(e)));
        }

        [Test]
        public void TheSameSeedGivesTheSameHistory()
        {
            var s = HistorySettings.Default; s.Seed = 5;
            var again = History.Of(s);
            Assert.AreEqual(Told(Of(5)), Told(again));
            Assert.AreEqual(Of(5).Frames[400].Total, again.Frames[400].Total);
            Assert.AreNotEqual(Told(Of(5)), Told(Of(6)));
        }

        [Test]
        public void EveryCauseIsEarlierThanItsEffect()
        {
            foreach (var h in All())
                for (int i = 0; i < h.Events.Count; i++)
                {
                    var e = h.Events[i];
                    Assert.AreEqual(i, e.Id);
                    if (i > 0) Assert.GreaterOrEqual(e.Year, h.Events[i - 1].Year);
                    foreach (int c in e.Causes)
                    {
                        Assert.Less(c, e.Id, $"seed {h.Settings.Seed}: {e.Kind}");
                        Assert.LessOrEqual(h.Events[c].Year, e.Year);
                    }
                }
        }

        [Test]
        public void NobodyActsBeforeBirthOrAfterDeath()
        {
            foreach (var h in All())
                foreach (var e in h.Events)
                {
                    foreach (int id in new[] { e.A, e.B, e.C })
                    {
                        if (id < 0) continue;
                        var p = h.Persons[id];
                        Assert.LessOrEqual(p.Born, e.Year, $"seed {h.Settings.Seed}: {e.Kind} of year {e.Year} before a birth");
                        Assert.IsTrue(p.Alive || p.Died >= e.Year, $"seed {h.Settings.Seed}: {e.Kind} of year {e.Year}, dead since {p.Died}");
                    }
                    if (e.Late >= 0) Assert.IsTrue(!h.Persons[e.Late].Alive && h.Persons[e.Late].Died <= e.Year);
                }
        }

        [Test]
        public void ChildrenAreYoungerThanTheirParentsBySensibleAges()
        {
            int children = 0;
            foreach (var h in All())
                foreach (var p in h.Persons)
                {
                    if (p.Mother < 0) continue;
                    var mother = h.Persons[p.Mother]; var father = h.Persons[p.Father];
                    Assert.IsTrue(mother.Female && !father.Female);
                    Assert.That(p.Born - mother.Born, Is.InRange(17, 42));
                    Assert.That(p.Born - father.Born, Is.InRange(16, 60));
                    Assert.IsTrue(mother.Alive || mother.Died >= p.Born);
                    Assert.IsTrue(father.Alive || father.Died >= p.Born);
                    children++;
                }
            Assert.Greater(children, 1000);
        }

        [Test]
        public void EveryNamedThingHasOneHolderAtATime()
        {
            int changes = 0;
            foreach (var h in All())
                foreach (var thing in h.Things)
                {
                    Assert.Greater(thing.Owners.Count, 0);
                    for (int i = 0; i < thing.Owners.Count; i++)
                    {
                        var (from, holder, id, _) = thing.Owners[i];
                        int until = i + 1 < thing.Owners.Count ? thing.Owners[i + 1].year : h.Settings.Years;
                        Assert.GreaterOrEqual(until, from, "in order of years");
                        if (holder == Holder.Person)
                        {
                            var p = h.Persons[id];
                            Assert.LessOrEqual(p.Born, from);
                            Assert.IsTrue(p.Alive || p.Died >= until, $"seed {h.Settings.Seed}: held by the dead from {p.Died} to {until}");
                        }
                        if (holder == Holder.Town && i + 1 == thing.Owners.Count) Assert.IsTrue(h.Towns[id].Alive, "kept in a ruin");
                        changes++;
                    }
                }
            Assert.Greater(changes, 500);
        }

        [Test]
        public void TownsStandOnLandOneToADistrict()
        {
            foreach (var h in All())
            {
                foreach (var t in h.Towns) Assert.IsTrue(h.Land.World.Land[t.Node]);
                var living = h.Towns.Where(t => t.Alive).Select(t => t.District).ToList();
                Assert.AreEqual(living.Count, living.Distinct().Count());
            }
        }

        [Test]
        public void RealmsHoldOnlyWhatTheyTook()
        {
            int taken = 0;
            foreach (var h in All())
            {
                var owner = Enumerable.Repeat(-1, h.Land.Districts.Count).ToArray();
                int next = 0;
                for (int y = 0; y <= h.Settings.Years; y++)
                {
                    for (; next < h.Frames[y].Events; next++)
                    {
                        var e = h.Events[next];
                        if (e.Transfers == null) continue;
                        foreach (var (district, realm) in e.Transfers)
                        {
                            if (e.Kind == Kind.Taken) { Assert.AreEqual(e.Realm2, owner[district], "taken from somebody else"); taken++; }
                            owner[district] = realm;
                        }
                    }
                    for (int d = 0; d < owner.Length; d++) Assert.AreEqual(owner[d], h.Frames[y].Owner[d], $"seed {h.Settings.Seed} year {y}");
                }
            }
            Assert.Greater(taken, 100);
        }

        [Test]
        public void PeopleAreOnlyBornOrDieNeverAppear()
        {
            foreach (var h in All())
                for (int y = 1; y <= h.Settings.Years; y++)
                {
                    var f = h.Frames[y];
                    Assert.AreEqual(h.Frames[y - 1].Total + f.Births - f.Deaths, f.Total, $"seed {h.Settings.Seed} year {y}");
                    Assert.AreEqual(f.Total, f.Pop.Sum());
                }
        }

        [Test]
        public void HistoriesAreFullOfThings()
        {
            foreach (var h in All())
            {
                Assert.Greater(h.Events.Count, 400, $"seed {h.Settings.Seed}");
                Assert.Greater(h.AllWars.Count, 3, $"seed {h.Settings.Seed}");
                Assert.Greater(h.Frames[400].Towns, 30);
                Assert.Greater(h.Frames[400].Realms, 0);
                Assert.Greater(h.Roads.Count, 20);
            }
        }

        [Test]
        public void EverySentenceIsComplete()
        {
            var wrong = new Regex(@"[{}]|  |\b[Aa] [aeiouAEIOU]|\b1 (souls|lives|people|years|towns)\b|\b(one) (years|towns)\b|\b(two|three|four|five) (year|town)\b|\d\.\d{3}|\(\)| [,.;]|\bof [,.]|\bthe the\b|\.\.");
            int count = 0;
            foreach (var h in All())
            {
                var w = new Writer(h);
                foreach (var e in h.Events)
                {
                    string line = w.Line(e);
                    Assert.IsTrue(char.IsUpper(line[0]) || char.IsDigit(line[0]), line);
                    Assert.IsTrue(line.EndsWith("."), line);
                    Assert.IsFalse(wrong.IsMatch(line), $"seed {h.Settings.Seed}, {e.Kind}: {line}");
                    foreach (var span in w.Sentence(e)) if (span.Page != Page.None) Assert.Greater(span.Text.Length, 2, line);
                    count++;
                }
            }
            Assert.Greater(count, 8000);
        }

        /// <summary> How often each pair of letters comes in a list of names, and the cosine between two such counts </summary>
        static Dictionary<string, float> Pairs(IEnumerable<string> names)
        {
            var count = new Dictionary<string, float>();
            foreach (var name in names)
            {
                string s = "^" + name.ToLowerInvariant() + "$";
                for (int i = 0; i + 1 < s.Length; i++) { string k = s.Substring(i, 2); count.TryGetValue(k, out float n); count[k] = n + 1; }
            }
            return count;
        }

        static float Alike(Dictionary<string, float> a, Dictionary<string, float> b)
        {
            float dot = 0f;
            foreach (var p in a) if (b.TryGetValue(p.Key, out float n)) dot += p.Value * n;
            return dot / Mathf.Sqrt(a.Values.Sum(v => v * v) * b.Values.Sum(v => v * v));
        }

        [Test]
        public void NamesOfOneTongueSoundAlike()
        {
            var random = new System.Random(4);
            var halves = new List<(Dictionary<string, float>, Dictionary<string, float>)>();
            for (int family = 0; family < 6; family++)
            {
                var tongue = new Tongue(random, family, 400, new HashSet<string>());
                var names = Enumerable.Range(0, 200).Select(i => tongue.Say(tongue.Root(random, i % 4), 0)).ToList();
                halves.Add((Pairs(names.Take(100)), Pairs(names.Skip(100))));
            }
            float within = 0f, between = 0f, leastWithin = 1f, mostBetween = 0f;
            for (int a = 0; a < 6; a++)
                for (int b = 0; b < 6; b++)
                {
                    float like = Alike(halves[a].Item1, halves[b].Item2);
                    if (a == b) { within += like / 6f; leastWithin = Mathf.Min(leastWithin, like); }
                    else { between += like / 30f; mostBetween = Mathf.Max(mostBetween, like); }
                }
            TestContext.WriteLine($"cosine of letter pairs: within a tongue {within:0.00} (least {leastWithin:0.00}), between tongues {between:0.00} (most {mostBetween:0.00})");
            Assert.Greater(within, between + 0.25f);
            Assert.Greater(leastWithin, mostBetween);
        }

        [Test]
        public void TonguesDriftAndTakeTheirNamesWithThem()
        {
            int changed = 0, towns = 0;
            foreach (var h in All())
                foreach (var t in h.Towns.Where(t => t.Founded < 50))
                {
                    towns++;
                    if (h.NameOf(t, t.Founded) != h.NameOf(t, 400)) changed++;
                    Assert.AreEqual(h.NameOf(t, 200), h.NameOf(t, 200));
                }
            Assert.That(changed, Is.InRange(towns / 4, towns));
        }

        [Test]
        public void StoriesAreChainsOfRealCauses()
        {
            foreach (var h in All())
            {
                var stories = Teller.Stories(h);
                Assert.GreaterOrEqual(stories.Count, 3, $"seed {h.Settings.Seed}");
                foreach (var s in stories)
                {
                    Assert.That(s.Steps.Count, Is.InRange(5, 8), s.Title);
                    for (int i = 1; i < s.Steps.Count; i++) CollectionAssert.Contains(h.Events[s.Steps[i]].Causes, s.Steps[i - 1], s.Title);
                }
                Assert.AreEqual(stories.Count, stories.Select(s => s.Title).Distinct().Count());
                var five = Teller.Stories(h, 3, 5, 5);
                Assert.IsTrue(five.All(s => s.Steps.Count == 5));
            }
        }

        [Test]
        public void WhyWalksBackThroughCauses()
        {
            var h = Of(7);
            int longest = 0;
            foreach (var e in h.Events)
            {
                var chain = Teller.Why(h, e.Id);
                Assert.AreEqual(e.Id, chain[chain.Count - 1]);
                for (int i = 1; i < chain.Count; i++) CollectionAssert.Contains(h.Events[chain[i]].Causes, chain[i - 1]);
                longest = Mathf.Max(longest, chain.Count);
            }
            Assert.AreEqual(8, longest);
        }

        [Test]
        public void NoNameCoversAnother()
        {
            var h = Of(7);
            var art = new MapArt(h);
            art.DrawStill();
            var state = new MapState();
            foreach (float pixels in new[] { 4.6f, 6f, 9f, 14f })
                foreach (int year in new[] { 1, 100, 200, 300, 400 })
                {
                    state.Pixels = pixels;
                    art.Draw(year, state);
                    var boxes = art.Labels.Written;
                    for (int i = 0; i < boxes.Count; i++)
                        for (int j = i + 1; j < boxes.Count; j++)
                            Assert.IsFalse(boxes[i].box.Overlaps(boxes[j].box), $"{boxes[i].text} and {boxes[j].text} in year {year}");
                    if (year == 400)
                    {
                        TestContext.WriteLine($"{pixels} px a unit: {boxes.Count} names written, {art.Labels.LeftOut} left out");
                        Assert.Greater(boxes.Count, h.Frames[400].Towns * 0.6f);
                    }
                }
        }

        [Test]
        public void FourHundredYearsAreMadeInAFewSeconds()
        {
            var clock = Stopwatch.StartNew();
            var land = new Land(31);
            float ground = (float)clock.Elapsed.TotalMilliseconds;
            var s = HistorySettings.Default; s.Seed = 31;
            var h = new History(land, s);
            var run = h.Run();
            while (run.MoveNext()) { }
            float years = (float)clock.Elapsed.TotalMilliseconds - ground;
            var field = new Color32[MapArt.Wide * MapArt.High]; var ids = new Color32[field.Length];
            var pictures = MapArt.Pictures(land, field, ids);
            while (pictures.MoveNext()) { }
            var art = new MapArt(h);
            art.DrawStill();
            Teller.Stories(h);
            float all = (float)clock.Elapsed.TotalMilliseconds;
            TestContext.WriteLine($"land {ground:0} ms, 400 years {years:0} ms, everything {all:0} ms, {h.Events.Count} events");
            Assert.Less(years, 3000f);
            Assert.Less(all, 8000f);
        }

        [Test]
        public void AnyYearIsReachedAtOnceAndIsTheSameAsPlayingUpToIt()
        {
            var h = Of(7);
            var s = h.Settings;
            var played = new History(new Land(s.Seed), s);
            var run = played.Run(230);
            while (run.MoveNext()) { }
            var a = h.Frames[230]; var b = played.Frames[230];
            CollectionAssert.AreEqual(a.Owner, b.Owner);
            CollectionAssert.AreEqual(a.Pop, b.Pop);
            CollectionAssert.AreEqual(a.Faith, b.Faith);
            Assert.AreEqual(a.Events, b.Events);

            var art = new MapArt(h);
            art.DrawStill();
            var state = new MapState { Pixels = 6f };
            var colour = new Color32[256]; var owner = new byte[256];
            var random = new System.Random(1);
            art.Draw(400, state);
            float worst = 0f;
            for (int i = 0; i < 20; i++)
            {
                int year = random.Next(1, 401);
                var clock = Stopwatch.StartNew();
                art.Colours(year, MapView.Realms, colour, owner);
                art.Draw(year, state);
                worst = Mathf.Max(worst, (float)clock.Elapsed.TotalMilliseconds);
            }
            TestContext.WriteLine($"slowest jump to a year: {worst:0.0} ms");
            Assert.Less(worst, 150f);
        }

        [Test]
        public void FamilyTreesHaveNoBoxOnAnother()
        {
            var h = Of(7);
            foreach (var p in h.Persons.Where(p => p.Reigns.Count > 0))
            {
                var family = new Family(h, p.Id, 640f, 560f);
                Assert.IsTrue(family.Boxes.Any(b => b.Person == p.Id), "the one asked about is in it");
                for (int i = 0; i < family.Boxes.Count; i++)
                {
                    var box = family.Boxes[i];
                    Assert.That(box.At.xMin, Is.InRange(0f, 640f));
                    Assert.That(box.At.xMax, Is.InRange(0f, 640f));
                    for (int j = i + 1; j < family.Boxes.Count; j++) Assert.IsFalse(box.At.Overlaps(family.Boxes[j].At));
                    if (box.Parent < 0 || box.Person < 0) continue;
                    var parent = family.Boxes[box.Parent];
                    Assert.AreEqual(box.Row - 1, parent.Row);
                    var child = h.Persons[box.Person];
                    Assert.IsTrue(child.Father == parent.Person || child.Mother == parent.Person);
                }
            }
        }

        [Test]
        public void LongRivers_HaveNamesInTheTongueOfThoseBesideThem()
        {
            var h = History.Of(HistorySettings.Default);
            Assert.That(h.Streams.Count, Is.GreaterThan(2));
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var stream in h.Streams)
            {
                Assert.That(stream.People, Is.InRange(0, h.Tongues.Count - 1));
                Assert.That(names.Add(h.NameOf(stream, 0)), Is.True, "two rivers of one name");
                Assert.That(h.NameOf(stream, h.Settings.Years), Has.Length.GreaterThan(2));
            }
        }

        [Test]
        public void ArmsNeverPutMetalOnMetal()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var arms = new Arms(seed);
                Assert.Greater(Mathf.Abs(arms.Charge.grayscale - arms.Field.grayscale), 0.2f);
                Assert.AreNotEqual(arms.Field, arms.Second);
            }
        }
    }
}
