// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace ProcGen.Dungeon
{
    /// <summary>
    ///     Plays the dungeon in every possible way. A state is a room and the keys in hand; there are at most a few thousand,
    ///     so it can be proved, and not only tried, that there is a way out of all of them.
    /// </summary>
    public sealed class Solver
    {
        public int States { get; private set; }
        /// <summary> States that can be reached and from which the goal cannot </summary>
        public int Traps { get; private set; }
        public bool Solved => Route.Count > 0;
        /// <summary> The shortest way, as rooms from the start to the goal </summary>
        public readonly List<Room> Route = new List<Room>();
        public float Length { get; private set; }
        /// <summary> Keys taken on the shortest way, one bit each </summary>
        public int Keys { get; private set; }

        public Solver(Mission mission)
        {
            int keys = 2 << mission.Settings.Locks, n = mission.Rooms.Count * keys;
            int Of(Room room, int held) => room.Id * keys + held;
            var cost = new float[n];
            var from = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; }
            var back = new List<int>[n];
            var open = new SortedSet<(float, int)>();
            int start = Of(mission.Start, 0), goal = -1;
            cost[start] = 0;
            open.Add((0, start));
            var reached = new List<int>();
            while (open.Count > 0)
            {
                var (c, state) = open.Min;
                open.Remove(open.Min);
                if (done[state]) continue;
                done[state] = true;
                reached.Add(state);
                var room = mission.Rooms[state / keys];
                int held = state % keys;
                if (room == mission.Goal) { if (goal < 0) goal = state; continue; }
                foreach (var link in room.Links)
                {
                    if (!link.Opens(room, held)) continue;
                    var to = link.Other(room);
                    int next = Of(to, to.Key > 0 ? held | 1 << to.Key : held);
                    (back[next] ?? (back[next] = new List<int>())).Add(state);
                    if (c + link.Length >= cost[next]) continue;
                    cost[next] = c + link.Length;
                    from[next] = state;
                    open.Add((cost[next], next));
                }
            }
            States = reached.Count;

            // Backwards from every way of reaching the goal: whatever is not found is a trap
            var free = new bool[n];
            var queue = new Queue<int>();
            foreach (int state in reached) if (state / keys == mission.Goal.Id) { free[state] = true; queue.Enqueue(state); }
            int found = queue.Count;
            while (queue.Count > 0)
            {
                var before = back[queue.Dequeue()];
                if (before == null) continue;
                foreach (int state in before) if (!free[state]) { free[state] = true; found++; queue.Enqueue(state); }
            }
            Traps = States - found;

            if (goal < 0) return;
            Length = cost[goal]; Keys = goal % keys;
            for (int state = goal; state >= 0; state = from[state]) Route.Add(mission.Rooms[state / keys]);
            Route.Reverse();
        }
    }

    /// <summary>
    ///     Somebody who has never been here: goes to the nearest room not seen yet that can be entered, picks up the keys it
    ///     finds and remembers the doors it could not open.
    /// </summary>
    public sealed class Explorer
    {
        public readonly List<Link> Walk = new List<Link>();
        public readonly List<Room> Rooms = new List<Room>();
        public float Length { get; private set; }
        public bool Finished { get; private set; }

        public Explorer(Mission mission)
        {
            int n = mission.Rooms.Count, keys = 0;
            var seen = new bool[n];
            var room = mission.Start;
            seen[room.Id] = true;
            Rooms.Add(room);
            var cost = new float[n];
            var by = new Link[n];
            var done = new bool[n];
            while (room != mission.Goal)
            {
                for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; by[i] = null; done[i] = false; }
                cost[room.Id] = 0;
                Room target = null;
                while (true)
                {
                    Room near = null;
                    foreach (var r in mission.Rooms) if (!done[r.Id] && cost[r.Id] < float.MaxValue && (near == null || cost[r.Id] < cost[near.Id])) near = r;
                    if (near == null) break;
                    done[near.Id] = true;
                    if (!seen[near.Id]) { target = near; break; }
                    foreach (var link in near.Links)
                    {
                        var to = link.Other(near);
                        if (!link.Opens(near, keys) || cost[near.Id] + link.Length >= cost[to.Id]) continue;
                        cost[to.Id] = cost[near.Id] + link.Length;
                        by[to.Id] = link;
                    }
                }
                if (target == null) return; // shut in: the solver says this never happens
                int insert = Walk.Count;
                for (var r = target; r != room; r = by[r.Id].Other(r)) Walk.Insert(insert, by[r.Id]);
                for (int i = insert; i < Walk.Count; i++)
                {
                    Length += Walk[i].Length;
                    room = Walk[i].Other(room);
                    Rooms.Add(room);
                }
                seen[room.Id] = true;
                if (room.Key > 0) keys |= 1 << room.Key;
            }
            Finished = true;
        }
    }
}
