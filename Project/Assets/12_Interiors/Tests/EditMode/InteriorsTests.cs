// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Interiors.Tests
{
    public class InteriorsTests
    {
        static HouseSettings Ask(int seed, int beds, bool study = false) { var s = HouseSettings.Default; s.Seed = seed; s.Bedrooms = beds; s.Study = study; return s; }
        static Plan Found(HouseSettings s) { var p = new Plan(s); while (!p.Done) p.Search(2000); return p; }
        static IEnumerable<House> Houses(int each = 6) { for (int beds = 1; beds <= 4; beds++) for (int seed = 1; seed <= each; seed++) yield return new House(Found(Ask(seed, beds, beds > 2 && seed % 2 == 0))); }

        [Test]
        public void RoomsCoverTheHouseAndNeverOverlap()
        {
            foreach (var h in Houses(3))
            {
                float area = 0f; foreach (var r in h.Rooms) area += r.Rect.width * r.Rect.height;
                Assert.AreEqual(h.Plan.Width * h.Plan.Depth, area, 0.02f);
                foreach (var a in h.Rooms) foreach (var b in h.Rooms)
                    if (a.Id < b.Id) Assert.IsFalse(Mathf.Min(a.Rect.xMax, b.Rect.xMax) - Mathf.Max(a.Rect.xMin, b.Rect.xMin) > 0.001f && Mathf.Min(a.Rect.yMax, b.Rect.yMax) - Mathf.Max(a.Rect.yMin, b.Rect.yMin) > 0.001f, $"{a.Name} and {b.Name}");
            }
        }

        [Test]
        public void EveryHouseFoundHasNoFaults()
        {
            foreach (var h in Houses()) Assert.AreEqual(0, h.Plan.Faults(), $"house {h.Plan.Settings.Seed} of {h.Plan.Settings.Bedrooms}");
        }

        [Test]
        public void CutsInAnyOrderAreFarWorse()
        {
            float any = 0f, found = 0f;
            for (int seed = 1; seed <= 8; seed++) { found += Found(Ask(seed, 3)).Best; any += new Plan(Ask(seed, 3)).AnyCost(); }
            Assert.Greater(any, found * 8f);
        }

        [Test]
        public void TheSameSeedMakesTheSameHouse()
        {
            House a = new House(Found(Ask(7, 3))), b = new House(Found(Ask(7, 3)));
            Assert.AreEqual(a.Pieces.Count, b.Pieces.Count);
            for (int i = 0; i < a.Pieces.Count; i++) Assert.AreEqual(a.Pieces[i].Body, b.Pieces[i].Body);
        }

        [Test]
        public void EveryDoorFitsInItsWallAndJoinsTheRoomsItShould()
        {
            foreach (var h in Houses(3))
            {
                foreach (var w in h.Walls)
                {
                    var holes = new List<Opening>(w.Holes); holes.Sort((x, y) => x.From.CompareTo(y.From)); float at = w.From;
                    foreach (var o in holes) { Assert.GreaterOrEqual(o.From, at); at = o.To; } Assert.LessOrEqual(at, w.To);
                }
                var q = new Rect[h.Rooms.Count]; foreach (var r in h.Rooms) q[r.Id] = r.Rect;
                foreach (var (a, b) in h.Plan.Doors(q)) Assert.IsTrue(h.Openings.Exists(o => o.Passes && (o.Wall.Low == a && o.Wall.High == b || o.Wall.Low == b && o.Wall.High == a)), $"{h.Rooms[a].Name} to {h.Rooms[b].Name}");
                Assert.AreEqual(1, h.Openings.FindAll(o => o.Kind == Hole.Front).Count);
            }
        }

        [Test]
        public void RoomsToLiveInHaveAWindow()
        {
            foreach (var h in Houses(4)) foreach (var r in h.Rooms)
                if (r.Lived) Assert.IsTrue(h.Openings.Exists(o => o.Kind >= Hole.Glass && (o.Wall.Low == r.Id || o.Wall.High == r.Id)), $"{r.Name} of house {h.Plan.Settings.Seed} of {h.Plan.Settings.Bedrooms}");
        }

        [Test]
        public void FurnitureStaysInsideAndDoesNotOverlap()
        {
            foreach (var h in Houses(4))
                for (int i = 0; i < h.Pieces.Count; i++)
                {
                    var a = h.Pieces[i]; if (!a.Solid) continue; var room = h.Inside(a.Room);
                    Assert.IsTrue(a.Body.xMin > room.xMin - 0.01f && a.Body.xMax < room.xMax + 0.01f && a.Body.yMin > room.yMin - 0.01f && a.Body.yMax < room.yMax + 0.01f, $"{a.Kind} in {h.Rooms[a.Room].Name}");
                    for (int j = i + 1; j < h.Pieces.Count; j++) { var b = h.Pieces[j]; if (b.Solid && b.Room == a.Room) Assert.IsFalse(Mathf.Min(a.Body.xMax, b.Body.xMax) - Mathf.Max(a.Body.xMin, b.Body.xMin) > 0.01f && Mathf.Min(a.Body.yMax, b.Body.yMax) - Mathf.Max(a.Body.yMin, b.Body.yMin) > 0.01f, $"{a.Kind} and {b.Kind}"); }
                }
        }

        [Test]
        public void NothingIsInTheWayOfADoor()
        {
            foreach (var h in Houses(4)) foreach (var o in h.Openings)
            {
                if (!o.Passes) continue;
                foreach (int side in new[] { o.Wall.Low, o.Wall.High })
                {
                    if (side < 0) continue; var free = h.Before(o, side, o.Into == side ? o.Width : 0.65f);
                    foreach (var p in h.Pieces) if (p.Solid && p.Room == side) Assert.IsFalse(Mathf.Min(free.xMax, p.Body.xMax) - Mathf.Max(free.xMin, p.Body.xMin) > 0.01f && Mathf.Min(free.yMax, p.Body.yMax) - Mathf.Max(free.yMin, p.Body.yMin) > 0.01f, $"{p.Kind} at a door of {h.Rooms[side].Name}");
                }
            }
        }

        [Test]
        public void EverythingCanBeReachedFromTheStreet()
        {
            foreach (var h in Houses()) { var left = new List<Piece>(); Assert.AreEqual(0, h.Walk.Unreached(left), left.Count > 0 ? $"{left[0].Kind} in {h.Rooms[left[0].Room].Name}" : ""); }
        }

        [Test]
        public void NothingNeededIsMissing()
        {
            int missing = 0, houses = 0; foreach (var h in Houses()) { houses++; missing += h.Missing.Count; }
            Assert.LessOrEqual(missing, houses / 20);
        }

        [Test]
        public void WaysNeverCrossWallsOrFurniture()
        {
            var random = new System.Random(3);
            foreach (var h in Houses(2))
                for (int i = 0; i < 20; i++)
                {
                    Piece a = h.Pieces[random.Next(h.Pieces.Count)], b = h.Pieces[random.Next(h.Pieces.Count)]; if (!a.Solid || !b.Solid || a.Clear == a.Body || b.Clear == b.Body) continue;
                    var path = h.Walk.Path(a.Clear.center, b.Clear.center); Assert.Greater(path.Count, 0);
                    for (int k = 1; k < path.Count; k++) Assert.IsTrue(h.Walk.Clear(path[k - 1], path[k]));
                }
        }

        [Test]
        public void TheMeshHasARoofForTheSunAndWallsCutWhereAsked()
        {
            var h = new House(Found(Ask(1, 3))); var shape = new HouseShape(h, 1.1f); var shell = shape.Shell.ToMesh("a"); var shadow = shape.Shadow.ToMesh("b");
            Assert.AreEqual(1.1f, shell.bounds.max.y, 0.001f); Assert.Greater(shadow.bounds.max.y, HouseShape.Tall);
            Object.DestroyImmediate(shell); Object.DestroyImmediate(shadow);
        }
    }
}
