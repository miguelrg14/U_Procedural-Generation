// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Dungeon
{
    public enum RoomShape { Square, Cut, Round, Cross }

    /// <summary>
    ///     Gives the mission a shape: each room gets a place in its slot of the grid, a size and an outline, and each link a
    ///     corridor two tiles wide. Every tile knows which room or corridor it belongs to.
    /// </summary>
    public sealed class Floor
    {
        public const int Slot = 15;

        public readonly Mission Mission;
        public readonly int Width, Height;
        public readonly RectInt[] Areas;
        public readonly RoomShape[] Shapes;
        /// <summary> For each link, the corners of the way from the middle of A to the middle of B </summary>
        public readonly List<Vector2Int>[] Ways;
        /// <summary> Middle of the door of each link, and whether its corridor runs along x </summary>
        public readonly Vector2[] Doors;
        public readonly bool[] DoorAlongX;
        /// <summary> Room, number of rooms + link, or -1 where there is rock </summary>
        public readonly int[] Owner;
        public readonly bool[] Walked;

        public Floor(Mission mission)
        {
            Mission = mission;
            Width = mission.Columns * Slot; Height = mission.Rows * Slot;
            Owner = new int[Width * Height];
            Walked = new bool[Owner.Length];
            for (int i = 0; i < Owner.Length; i++) Owner[i] = -1;
            var random = new System.Random(mission.Settings.Seed * 31 + 5);
            int rooms = mission.Rooms.Count, links = mission.Links.Count;
            Areas = new RectInt[rooms]; Shapes = new RoomShape[rooms];
            Ways = new List<Vector2Int>[links]; Doors = new Vector2[links]; DoorAlongX = new bool[links];

            foreach (var room in mission.Rooms) Place(room, random);
            foreach (var link in mission.Links) Dig(link);
            foreach (var room in mission.Rooms) Pillars(room, random);
        }

        public int At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? -1 : Owner[y * Width + x];
        public bool Open(int x, int y) => At(x, y) >= 0;
        public int IdOf(Link link) => Mission.Rooms.Count + link.Id;
        public Vector2Int Middle(Room room) => new Vector2Int(Areas[room.Id].x + Areas[room.Id].width / 2, Areas[room.Id].y + Areas[room.Id].height / 2);

        void Place(Room room, System.Random random)
        {
            int least = 6, most = 9;
            if (room.Kind == RoomKind.Boss) (least, most) = (11, 11);
            else if (room.Kind == RoomKind.Key || room.Kind == RoomKind.Treasure) (least, most) = (5, 7);
            int w = random.Next(least, most + 1), h = random.Next(least, most + 1);
            // Two tiles away from the edge of its slot at least, so that corridors always have rock around them
            int x = room.X * Slot + random.Next(2, Slot - 2 - w + 1), y = room.Y * Slot + random.Next(2, Slot - 2 - h + 1);
            Areas[room.Id] = new RectInt(x, y, w, h);
            var shape = room.Kind == RoomKind.Boss ? RoomShape.Round : (RoomShape)random.Next(4);
            if (w < 7 || h < 7) shape = random.Next(2) == 0 ? RoomShape.Square : RoomShape.Cut;
            Shapes[room.Id] = shape;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float u = (i + 0.5f) / w * 2 - 1, v = (j + 0.5f) / h * 2 - 1;
                    int fromSide = Math.Min(i, w - 1 - i), fromEnd = Math.Min(j, h - 1 - j);
                    bool inside = shape == RoomShape.Square
                        || shape == RoomShape.Cut && fromSide + fromEnd >= 2
                        || shape == RoomShape.Round && u * u + v * v < 1.08f
                        || shape == RoomShape.Cross && (fromSide >= w / 3 || fromEnd >= h / 3);
                    if (inside) Owner[(y + j) * Width + x + i] = room.Id;
                }
        }

        void Dig(Link link)
        {
            // From the left or lower room to the other, and turned round at the end if the link goes the other way
            var a = link.A; var b = link.B;
            bool alongX = a.Y == b.Y, turned = alongX ? a.X > b.X : a.Y > b.Y;
            if (turned) (a, b) = (b, a);
            Vector2Int from = Middle(a), to = Middle(b);
            RectInt ra = Areas[a.Id], rb = Areas[b.Id];
            int low = alongX ? Math.Max(ra.yMin, rb.yMin) + 2 : Math.Max(ra.xMin, rb.xMin) + 2;
            int high = alongX ? Math.Min(ra.yMax, rb.yMax) - 2 : Math.Min(ra.xMax, rb.xMax) - 2;
            var way = new List<Vector2Int> { from };
            if (low <= high)
            {
                // They face each other: a straight corridor
                int middle = alongX ? (from.y + to.y) / 2 : (from.x + to.x) / 2;
                int line = Math.Min(high, Math.Max(low, middle));
                way.Add(alongX ? new Vector2Int(from.x, line) : new Vector2Int(line, from.y));
                way.Add(alongX ? new Vector2Int(to.x, line) : new Vector2Int(line, to.y));
            }
            else
            {
                int bend = alongX ? b.X * Slot : b.Y * Slot;
                way.Add(alongX ? new Vector2Int(bend, from.y) : new Vector2Int(from.x, bend));
                way.Add(alongX ? new Vector2Int(bend, to.y) : new Vector2Int(to.x, bend));
            }
            way.Add(to);
            for (int i = way.Count - 1; i > 0; i--) if (way[i] == way[i - 1]) way.RemoveAt(i);

            // The door goes in the wall of the farther room
            int across = alongX ? (low <= high ? way[way.Count - 2].y : to.y) : low <= high ? way[way.Count - 2].x : to.x;
            if (low <= high && way.Count > 2) across = alongX ? way[1].y : way[1].x;
            Doors[link.Id] = alongX ? new Vector2(rb.xMin - 0.5f, across) : new Vector2(across, rb.yMin - 0.5f);
            DoorAlongX[link.Id] = alongX;

            int id = IdOf(link);
            float length = 0;
            for (int i = 1; i < way.Count; i++)
            {
                Vector2Int p = way[i - 1], q = way[i];
                length += Math.Abs(p.x - q.x) + Math.Abs(p.y - q.y);
                for (int y = Math.Min(p.y, q.y) - 1; y <= Math.Max(p.y, q.y); y++)
                    for (int x = Math.Min(p.x, q.x) - 1; x <= Math.Max(p.x, q.x); x++)
                    {
                        int tile = y * Width + x;
                        if (Owner[tile] < 0) Owner[tile] = Inside(ra, x, y) ? a.Id : Inside(rb, x, y) ? b.Id : id;
                        Walked[tile] = true;
                    }
            }
            link.Length = length;
            if (turned) way.Reverse();
            Ways[link.Id] = way;
        }

        static bool Inside(RectInt r, int x, int y) => x >= r.xMin && y >= r.yMin && x < r.xMax && y < r.yMax;

        /// <summary> Columns in the big rooms, never on the way of anybody </summary>
        void Pillars(Room room, System.Random random)
        {
            var r = Areas[room.Id];
            if (r.width < 8 || r.height < 8 || room.Kind != RoomKind.Boss && random.Next(3) == 0) return;
            int inX = r.width / 4, inY = r.height / 4;
            foreach (int x in new[] { r.xMin + inX, r.xMax - 1 - inX })
                foreach (int y in new[] { r.yMin + inY, r.yMax - 1 - inY })
                {
                    if (Walked[y * Width + x]) continue;
                    bool free = true;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) free &= At(x + i, y + j) == room.Id;
                    if (free) Owner[y * Width + x] = -1;
                }
        }

        /// <summary> Whether a straight line crosses no rock. It goes from tile to tile, so it cannot miss a corner </summary>
        public bool Sees(Vector2 a, Vector2 b)
        {
            int x = Mathf.FloorToInt(a.x), y = Mathf.FloorToInt(a.y), endX = Mathf.FloorToInt(b.x), endY = Mathf.FloorToInt(b.y);
            float dx = b.x - a.x, dy = b.y - a.y;
            int stepX = dx > 0 ? 1 : -1, stepY = dy > 0 ? 1 : -1;
            float eachX = dx == 0 ? float.MaxValue : Math.Abs(1 / dx), eachY = dy == 0 ? float.MaxValue : Math.Abs(1 / dy);
            float nextX = dx == 0 ? float.MaxValue : (dx > 0 ? x + 1 - a.x : a.x - x) * eachX;
            float nextY = dy == 0 ? float.MaxValue : (dy > 0 ? y + 1 - a.y : a.y - y) * eachY;
            for (int guard = 0; guard < 400; guard++)
            {
                if (!Open(x, y)) return false;
                if (x == endX && y == endY) return true;
                if (Math.Abs(nextX - nextY) < 1e-5f)
                {
                    // Exactly through a corner: it passes unless both sides are closed, the same in either direction
                    if (!Open(x + stepX, y) && !Open(x, y + stepY)) return false;
                    nextX += eachX; nextY += eachY; x += stepX; y += stepY;
                }
                else if (nextX < nextY) { nextX += eachX; x += stepX; } else { nextY += eachY; y += stepY; }
            }
            return false;
        }
    }
}
