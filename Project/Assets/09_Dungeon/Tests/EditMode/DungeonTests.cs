// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Dungeon.Tests
{
    public class DungeonTests
    {
        static IEnumerable<DungeonSettings> Many(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new DungeonSettings { Seed = i + 1, Rooms = 8 + i % 38, Locks = i % 7, Loops = i % 5 / 4f, Drops = i % 2 == 0 };
        }

        [Test] public void NobodyCanGetTrappedInAnyDungeon()
        {
            foreach (var s in Many(400))
            {
                var solver = new Solver(new Mission(s));
                Assert.IsTrue(solver.Solved, $"seed {s.Seed}");
                Assert.AreEqual(0, solver.Traps, $"seed {s.Seed}");
            }
        }

        [Test] public void TheSolverFindsATrapWhenThereIsOne()
        {
            // A key that is nowhere, or a hole nobody can climb out of: the solver has to notice
            var mission = new Mission(new DungeonSettings { Seed = 3, Rooms = 20, Locks = 3 });
            foreach (var room in mission.Rooms) if (room.Key == 1) room.Key = 0;
            Assert.IsFalse(new Solver(mission).Solved);
            mission = new Mission(new DungeonSettings { Seed = 3, Rooms = 20, Locks = 0 });
            Assert.AreEqual(0, new Solver(mission).Traps);
            var last = mission.Goal;
            var dead = new Room { Id = mission.Rooms.Count };
            mission.Rooms.Add(dead);
            var fall = new Link { A = mission.Start, B = dead, Drop = true };
            mission.Start.Links.Add(fall); dead.Links.Add(fall);
            Assert.AreEqual(1, new Solver(mission).Traps, "a hole with no way out");
            Assert.AreEqual(last, mission.Goal);
        }

        [Test] public void EveryKeyIsReachedWithoutTheDoorItOpens()
        {
            foreach (var s in Many(200))
            {
                var mission = new Mission(s);
                int found = 0;
                foreach (var room in mission.Rooms)
                {
                    if (room.Key == 0) continue;
                    found++;
                    Assert.AreEqual(0, mission.Needs[room.Region] >> room.Key & 1);
                    Assert.AreEqual(RoomKind.Key, room.Kind);
                }
                Assert.AreEqual(mission.Settings.Locks, found);
            }
        }

        [Test] public void AnExplorerAlwaysArrivesAndNeverBeatsTheShortestWay()
        {
            float explored = 0, shortest = 0;
            foreach (var s in Many(200))
            {
                var mission = new Mission(s);
                new Floor(mission); // gives the links their length
                var solver = new Solver(mission);
                var explorer = new Explorer(mission);
                Assert.IsTrue(explorer.Finished);
                Assert.GreaterOrEqual(explorer.Length, solver.Length - 0.01f);
                explored += explorer.Length; shortest += solver.Length;
            }
            Assert.That(explored / shortest, Is.InRange(1.2f, 2.2f));
        }

        [Test] public void RoomsDoNotOverlapAndTheFloorIsOnePiece()
        {
            foreach (var s in Many(80))
            {
                var mission = new Mission(s);
                var floor = new Floor(mission);
                for (int a = 0; a < floor.Areas.Length; a++) for (int b = 0; b < a; b++) Assert.IsFalse(floor.Areas[a].Overlaps(floor.Areas[b]));
                var seen = new bool[floor.Owner.Length];
                var queue = new Queue<int>();
                var start = floor.Middle(mission.Start);
                queue.Enqueue(start.y * floor.Width + start.x);
                seen[queue.Peek()] = true;
                int reached = 0, open = 0;
                while (queue.Count > 0)
                {
                    int tile = queue.Dequeue(); reached++;
                    foreach (int step in new[] { 1, -1, floor.Width, -floor.Width })
                        if (floor.Owner[tile + step] >= 0 && !seen[tile + step]) { seen[tile + step] = true; queue.Enqueue(tile + step); }
                }
                foreach (int owner in floor.Owner) if (owner >= 0) open++;
                Assert.AreEqual(open, reached);
            }
        }

        [Test] public void EachWayOnlyCrossesItsOwnRoomsAndCorridor()
        {
            foreach (var s in Many(80))
            {
                var mission = new Mission(s);
                var floor = new Floor(mission);
                foreach (var link in mission.Links)
                {
                    var way = floor.Ways[link.Id];
                    Assert.AreEqual(floor.Middle(link.A), way[0]);
                    Assert.AreEqual(floor.Middle(link.B), way[way.Count - 1]);
                    for (int i = 1; i < way.Count; i++)
                        for (float t = 0; t <= 1; t += 0.05f)
                        {
                            var p = Vector2.Lerp(way[i - 1], way[i], t);
                            int owner = floor.At((int)p.x, (int)p.y);
                            Assert.IsTrue(owner == link.A.Id || owner == link.B.Id || owner == floor.IdOf(link), $"seed {s.Seed}, link {link.Id}, owner {owner}");
                        }
                }
            }
        }

        [Test] public void DoorsStandInTheirCorridor()
        {
            foreach (var s in Many(80))
            {
                var mission = new Mission(s);
                var floor = new Floor(mission);
                foreach (var link in mission.Links)
                {
                    var door = floor.Doors[link.Id];
                    Assert.AreEqual(floor.IdOf(link), floor.At(Mathf.FloorToInt(door.x), Mathf.FloorToInt(door.y)), $"seed {s.Seed}, link {link.Id}");
                }
            }
        }

        [Test] public void LightDoesNotGoThroughRock()
        {
            var floor = new Floor(new Mission(DungeonSettings.Default));
            var a = floor.Middle(floor.Mission.Start) + Vector2.one * 0.5f;
            Assert.IsTrue(floor.Sees(a, a + new Vector2(0.5f, 0.5f)));
            Assert.IsFalse(floor.Sees(a, new Vector2(1, 1)));
            foreach (var room in floor.Mission.Rooms)
            {
                Vector2 b = floor.Middle(room) + Vector2.one * 0.5f;
                Assert.AreEqual(floor.Sees(a, b), floor.Sees(b, a), "seeing is mutual");
            }
        }

        [Test] public void TensionGrowsInsideEachAreaAndTheBossIsTheTop()
        {
            var mission = new Mission(DungeonSettings.Default);
            Assert.AreEqual(1, mission.Goal.Tension);
            Assert.AreEqual(0, mission.Start.Tension);
            foreach (var a in mission.Rooms)
                foreach (var b in mission.Rooms)
                    if (a.Region == b.Region && a.Kind == RoomKind.Fight && b.Kind == RoomKind.Fight && a.Depth < b.Depth) Assert.Less(a.Tension, b.Tension);
        }

        [Test] public void TheSameSeedGivesTheSameDungeon()
        {
            var a = new Floor(new Mission(DungeonSettings.Default));
            var b = new Floor(new Mission(DungeonSettings.Default));
            CollectionAssert.AreEqual(a.Owner, b.Owner);
            var other = DungeonSettings.Default; other.Seed++;
            CollectionAssert.AreNotEqual(a.Owner, new Floor(new Mission(other)).Owner);
        }
    }
}
