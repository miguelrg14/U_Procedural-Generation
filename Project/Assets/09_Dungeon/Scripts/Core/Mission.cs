// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.Dungeon
{
    [Serializable]
    public struct DungeonSettings : IEquatable<DungeonSettings>
    {
        public int Seed, Rooms, Locks;
        /// <summary> Share of the possible shortcuts that are opened, from 0 (a tree) to 1 </summary>
        public float Loops;
        /// <summary> Drops can only be taken one way: down </summary>
        public bool Drops;

        public static DungeonSettings Default => new DungeonSettings { Seed = 7, Rooms = 26, Locks = 4, Loops = 0.35f, Drops = true };

        public bool Equals(DungeonSettings o) => Seed == o.Seed && Rooms == o.Rooms && Locks == o.Locks && Loops == o.Loops && Drops == o.Drops;
    }

    public enum RoomKind { Start, Fight, Rest, Key, Treasure, Boss }

    public sealed class Room
    {
        public int Id, X, Y;
        /// <summary> Rooms with the same region can be walked between without opening anything </summary>
        public int Region;
        /// <summary> Rooms to go through from the entrance of the region </summary>
        public int Depth;
        public RoomKind Kind = RoomKind.Fight;
        /// <summary> The lock its key opens, or 0 </summary>
        public int Key;
        /// <summary> From 0 (calm) to 1 (the boss) </summary>
        public float Tension;
        public readonly List<Link> Links = new List<Link>();
    }

    public sealed class Link
    {
        public int Id;
        public Room A, B;
        /// <summary> The key it needs, or 0 if it is open </summary>
        public int Lock;
        /// <summary> Can only be taken from A to B </summary>
        public bool Drop;
        public float Length = 1;

        public Room Other(Room room) => room == A ? B : A;
        public bool Opens(Room from, int keys) => (Lock == 0 || (keys >> Lock & 1) != 0) && (!Drop || from == A);
    }

    /// <summary>
    ///     The dungeon as a graph, before it has any shape. It grows region by region: each region is behind a lock whose key
    ///     lies in an earlier one, so every key can be reached without what it opens.
    /// </summary>
    public sealed class Mission
    {
        public readonly DungeonSettings Settings;
        public readonly int Columns, Rows;
        public readonly List<Room> Rooms = new List<Room>();
        public readonly List<Link> Links = new List<Link>();
        /// <summary> The keys needed to stand in each region, one bit each </summary>
        public readonly int[] Needs;
        public readonly int Attempts;

        public Room Start => Rooms[0];
        public Room Goal { get; private set; }
        public int Regions => Needs.Length;

        readonly Random random;
        readonly Room[,] at;

        static readonly (int x, int y)[] Sides = { (1, 0), (0, 1), (-1, 0), (0, -1) };

        public Mission(DungeonSettings settings)
        {
            Settings = settings;
            Settings.Locks = Math.Min(settings.Locks, Math.Max(0, settings.Rooms / 3 - 1));
            random = new Random(settings.Seed);
            Rows = Math.Max(3, (int)Math.Ceiling(Math.Sqrt(settings.Rooms * 1.05)));
            Columns = Math.Max(4, (int)Math.Ceiling(settings.Rooms * 1.75 / Rows));
            at = new Room[Columns, Rows];
            Needs = new int[Settings.Locks + 1];
            // A region can be left with no room to grow, or without a place for a key: then it starts again
            while (!Try()) if (++Attempts > 5000) throw new InvalidOperationException("No dungeon fits these settings");
        }

        bool Try()
        {
            Rooms.Clear(); Links.Clear(); Goal = null;
            Array.Clear(at, 0, at.Length);
            int regions = Needs.Length, left = Settings.Rooms;
            for (int region = 0; region < regions; region++)
            {
                int size = left / (regions - region);
                if (region < regions - 1 && size > 3) size += random.Next(-1, 2);
                left -= size;
                if (region == 0) Add(Columns / 2, 0, 0, null, 0);
                else
                {
                    // Usually behind the last region; sometimes the way goes back to an older one
                    int parent = random.NextDouble() < 0.6 ? region - 1 : random.Next(region);
                    if (!Grow(parent, region, region)) return false;
                    Needs[region] = Needs[Rooms[Rooms.Count - 1].Links[0].Other(Rooms[Rooms.Count - 1]).Region] | 1 << region;
                }
                for (int i = 1; i < size; i++) if (!Grow(region, region, 0)) return false;
            }
            Goal = Farthest(regions - 1, true);
            if (Goal == null) return false;
            Goal.Kind = RoomKind.Boss;
            for (int k = regions - 1; k > 0; k--)
            {
                int where = random.NextDouble() < 0.65 ? k - 1 : random.Next(k);
                var room = Farthest(where, false);
                for (int r = k - 1; r >= 0 && room == null; r--) room = Farthest(r, false);
                if (room == null) return false;
                room.Kind = RoomKind.Key; room.Key = k;
            }
            AddShortcuts();
            Furnish();
            return true;
        }

        Room Add(int x, int y, int region, Room from, int needed)
        {
            var room = new Room { Id = Rooms.Count, X = x, Y = y, Region = region, Depth = from != null && from.Region == region ? from.Depth + 1 : 0 };
            if (from == null) room.Kind = RoomKind.Start;
            Rooms.Add(room);
            at[x, y] = room;
            if (from != null) Join(from, room, needed, false);
            return room;
        }

        void Join(Room a, Room b, int needed, bool drop)
        {
            var link = new Link { Id = Links.Count, A = a, B = b, Lock = needed, Drop = drop };
            Links.Add(link);
            a.Links.Add(link); b.Links.Add(link);
        }

        /// <summary> Adds a room of a region next to one of another (or of itself) that has a free side </summary>
        bool Grow(int from, int region, int needed)
        {
            Room best = null;
            int bestX = 0, bestY = 0;
            double bestScore = double.MaxValue;
            foreach (var room in Rooms)
            {
                if (room.Region != from || room.Links.Count >= 4) continue;
                foreach (var (dx, dy) in Sides)
                {
                    int x = room.X + dx, y = room.Y + dy;
                    if (x < 0 || y < 0 || x >= Columns || y >= Rows || at[x, y] != null) continue;
                    // Rooms with few doors first, so that corridors and dead ends appear
                    double score = random.NextDouble() + room.Links.Count * 0.35;
                    if (score < bestScore) (best, bestX, bestY, bestScore) = (room, x, y, score);
                }
            }
            if (best == null) return false;
            Add(bestX, bestY, region, best, needed);
            return true;
        }

        /// <summary> The deepest free room of a region, a dead end if there is one </summary>
        Room Farthest(int region, bool any)
        {
            Room best = null;
            float bestScore = float.MinValue;
            foreach (var room in Rooms)
            {
                if (room.Region != region || room.Kind != RoomKind.Fight) continue;
                float score = room.Depth + (room.Links.Count == 1 ? 10 : 0);
                if (score > bestScore) (best, bestScore) = (room, score);
            }
            return best;
        }

        void AddShortcuts()
        {
            foreach (var a in Rooms)
                for (int side = 0; side < 2; side++)
                {
                    int x = a.X + Sides[side].x, y = a.Y + Sides[side].y;
                    if (x >= Columns || y >= Rows || at[x, y] == null) continue;
                    var b = at[x, y];
                    // Keys and the boss stay at the end of their way
                    if (a.Kind == RoomKind.Key || b.Kind == RoomKind.Key || a == Goal || b == Goal || Linked(a, b)) continue;
                    if (random.NextDouble() >= Settings.Loops) continue;
                    if (a.Region == b.Region) { Join(a, b, 0, false); continue; }
                    // Between regions only downwards, from where more keys were needed to where they were not, so nobody gets shut in
                    if (!Settings.Drops) continue;
                    if ((Needs[a.Region] & Needs[b.Region]) == Needs[b.Region]) Join(a, b, 0, true);
                    else if ((Needs[a.Region] & Needs[b.Region]) == Needs[a.Region]) Join(b, a, 0, true);
                }
        }

        static bool Linked(Room a, Room b)
        {
            foreach (var link in a.Links) if (link.Other(a) == b) return true;
            return false;
        }

        /// <summary> Tension climbs inside each region and starts again, a bit higher, in the next </summary>
        void Furnish()
        {
            var deepest = new int[Regions];
            foreach (var room in Rooms) deepest[room.Region] = Math.Max(deepest[room.Region], room.Depth);
            foreach (var room in Rooms)
            {
                float progress = Regions == 1 ? 0 : room.Region / (Regions - 1f), inside = room.Depth / Math.Max(1f, deepest[room.Region]);
                room.Tension = Math.Min(0.95f, 0.15f + 0.4f * progress + 0.4f * inside);
                if (room.Kind == RoomKind.Fight && room.Region > 0 && room.Depth == 0) room.Kind = RoomKind.Rest;
                else if (room.Kind == RoomKind.Fight && room.Links.Count == 1) room.Kind = RoomKind.Treasure;
                if (room.Kind == RoomKind.Start) room.Tension = 0;
                if (room.Kind == RoomKind.Rest) room.Tension = 0.05f;
                if (room.Kind == RoomKind.Boss) room.Tension = 1;
            }
        }
    }
}
