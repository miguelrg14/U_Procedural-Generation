// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Interiors
{
    public enum Hole { Door, Front, Wide, Glass, Window, High }

    /// <summary> A stretch of wall with the same room on each side all along. −1 is the street or the garden </summary>
    public sealed class Wall
    {
        /// <summary> Upright on the plan: it goes along y and At is its x </summary>
        public bool Upright; public float At, From, To; public int Low = -1, High = -1;
        public readonly List<Opening> Holes = new List<Opening>();
        public float Length => To - From;
        public Vector2 Point(float along, float side = 0f) => Upright ? new Vector2(At + side, along) : new Vector2(along, At + side);
    }

    public sealed class Opening
    {
        public Hole Kind; public Wall Wall; public float From, To;
        /// <summary> The room a door opens into, and whether its hinges are at the From end </summary>
        public int Into = -1; public bool HingeLow;
        public float Middle => (From + To) / 2f; public float Width => To - From;
        public bool Passes => Kind <= Hole.Glass;
    }

    public enum Thing { Bed, Cot, Nightstand, Wardrobe, Desk, Chair, Shelf, Sofa, Armchair, Table, Screen, LowTable, Fridge, Sink, Stove, Counter, Toilet, Basin, Shower, Tub, Washer, Coats, Plant, Rug, Mat, Lounger, Lamp }

    public sealed class Piece
    {
        public Thing Kind; public int Room; public Rect Body, Clear; public float Height;
        /// <summary> Where its front looks: 0 up the plan, 1 right, 2 down, 3 left </summary>
        public int Face; public bool Solid = true;
        public int Look;
        public static readonly Vector2[] Ways = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
        public Vector2 Way => Ways[Face];
    }

    /// <summary> The plan made into a house: walls with doors and windows, and furniture that leaves room to walk and to use it </summary>
    public sealed class House
    {
        public const float Half = 0.07f, Outer = 0.22f, Body = 0.22f, Step = 0.1f;

        public readonly Plan Plan; public readonly List<Room> Rooms;
        public readonly List<Wall> Walls = new List<Wall>();
        public readonly List<Opening> Openings = new List<Opening>();
        public readonly List<Piece> Pieces = new List<Piece>();
        /// <summary> What a room should have and there was no way to fit </summary>
        public readonly List<string> Missing = new List<string>();
        readonly System.Random random; bool anywhere;

        public House(Plan plan)
        {
            Plan = plan; Rooms = plan.Rooms; random = new System.Random(plan.Settings.Seed * 31 + 5);
            Raise(); Open(); Glaze();
            foreach (var r in Rooms) Furnish(r);
            if (Pieces.Exists(p => p.Kind == Thing.Table && Rooms[p.Room].Kind != RoomKind.Terrace)) return;
            // Nowhere to eat: better in front of the screen than standing
            Pieces.RemoveAll(p => p.Room == 1); anywhere = true; Furnish(Rooms[1]);
        }

        public Rect Inside(int room) { var r = Rooms[room].Rect; return Rect.MinMaxRect(r.xMin + Half, r.yMin + Half, r.xMax - Half, r.yMax - Half); }
        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();

        // ───────────────────────────── Walls, doors and windows ─────────────────────────────

        void Raise()
        {
            const float e = 1e-3f;
            for (int i = 0; i < Rooms.Count; i++)
            {
                var a = Rooms[i].Rect;
                for (int j = 0; j < Rooms.Count; j++)
                {
                    if (i == j) continue; var b = Rooms[j].Rect;
                    float y0 = Mathf.Max(a.yMin, b.yMin), y1 = Mathf.Min(a.yMax, b.yMax), x0 = Mathf.Max(a.xMin, b.xMin), x1 = Mathf.Min(a.xMax, b.xMax);
                    if (Mathf.Abs(a.xMax - b.xMin) < e && y1 - y0 > e) Walls.Add(new Wall { Upright = true, At = a.xMax, From = y0, To = y1, Low = i, High = j });
                    if (Mathf.Abs(a.yMax - b.yMin) < e && x1 - x0 > e) Walls.Add(new Wall { At = a.yMax, From = x0, To = x1, Low = i, High = j });
                }
                if (a.xMin < e) Walls.Add(new Wall { Upright = true, At = 0f, From = a.yMin, To = a.yMax, High = i });
                if (a.xMax > Plan.Width - e) Walls.Add(new Wall { Upright = true, At = Plan.Width, From = a.yMin, To = a.yMax, Low = i });
                if (a.yMin < e) Walls.Add(new Wall { At = 0f, From = a.xMin, To = a.xMax, High = i });
                if (a.yMax > Plan.Depth - e) Walls.Add(new Wall { At = Plan.Depth, From = a.xMin, To = a.xMax, Low = i });
            }
        }

        Opening Cut(Wall w, Hole kind, float from, float to, int into = -1, bool hingeLow = true)
        {
            var o = new Opening { Kind = kind, Wall = w, From = from, To = to, Into = into, HingeLow = hingeLow };
            w.Holes.Add(o); Openings.Add(o); return o;
        }

        void Open()
        {
            var rects = new Rect[Rooms.Count]; foreach (var r in Rooms) rects[r.Id] = r.Rect;
            foreach (var (a, b) in Plan.Doors(rects))
            {
                var w = Walls.Find(q => q.Low == a && q.High == b || q.Low == b && q.High == a); if (w == null) continue;
                var kind = Rooms[b].Kind; float length = w.Length, most = length - 0.5f;
                if (kind == RoomKind.Terrace) { float g = Mathf.Min(2.4f, most); Cut(w, Hole.Glass, w.From + (length - g) / 2f, w.From + (length + g) / 2f); continue; }
                if ((kind == RoomKind.Living || kind == RoomKind.Kitchen) && most > 1.1f)
                {
                    // Wide and to one side, for the walls to be of use
                    float g = Mathf.Min(1.6f, most); bool low = random.Next(2) == 0; float at = low ? w.From + 0.25f : w.To - 0.25f - g; Cut(w, Hole.Wide, at, at + g); continue;
                }
                const float door = 0.82f; float in1 = Half + 0.1f;
                // By the corner of the room it opens into, so that the leaf lies against its wall
                var room = Rooms[b].Rect; float lo = w.Upright ? room.yMin : room.xMin, hi = w.Upright ? room.yMax : room.xMax;
                bool atLow = Mathf.Abs(w.From - lo) <= Mathf.Abs(hi - w.To) + (random.Next(2) == 0 ? 1e-3f : -1e-3f);
                float from = atLow ? w.From + in1 : w.To - in1 - door; Cut(w, Hole.Door, from, from + door, b, atLow);
            }
            Wall front = null; foreach (var w in Walls) if (!w.Upright && w.At == 0f && w.High == 0) front = w;
            if (front != null) { float at = front.From + Mathf.Max(in2, (front.Length - 0.95f) / 2f); Cut(front, Hole.Front, at, at + 0.95f, 0, true); }
        }

        const float in2 = Half + 0.05f;

        bool Out(int room) => room < 0 || Rooms[room].Kind == RoomKind.Terrace;

        void Glaze()
        {
            foreach (var w in Walls)
            {
                bool low = Out(w.Low), high = Out(w.High); if (low == high) continue;
                var room = Rooms[low ? w.High : w.Low]; if (w.Holes.Count > 0 || w.Length < 1f) continue;
                if (room.Kind == RoomKind.Hall) { if (w.Length < 2f) Cut(w, Hole.High, w.From + w.Length / 2f - 0.3f, w.From + w.Length / 2f + 0.3f); continue; }
                bool wet = room.Kind == RoomKind.Bath || room.Kind == RoomKind.Ensuite;
                int many = w.Length > 4.6f && !wet ? 2 : 1; float each = w.Length / many, wide = wet ? 0.6f : Mathf.Clamp(each * 0.45f, 0.7f, room.Kind == RoomKind.Living ? 2.2f : 1.5f);
                for (int i = 0; i < many; i++) { float m = w.From + each * (i + 0.5f); Cut(w, wet ? Hole.High : Hole.Window, m - wide / 2f, m + wide / 2f); }
            }
        }

        // ───────────────────────────── Furniture ─────────────────────────────

        Room room; Rect inner;
        readonly List<Piece> here = new List<Piece>();
        readonly List<Rect> keep = new List<Rect>(), panes = new List<Rect>();
        readonly List<Vector2> entries = new List<Vector2>();
        readonly List<Rect> thresholds = new List<Rect>();

        struct Spot { public Rect Body, Clear; public int Face; public float Score, Corner, Off; public Vector2 Middle; }

        public static Rect Swept(Rect r, int face, float far)
        {
            switch (face) { case 0: return new Rect(r.x, r.yMax, r.width, far); case 1: return new Rect(r.xMax, r.y, far, r.height); case 2: return new Rect(r.x, r.y - far, r.width, far); default: return new Rect(r.x - far, r.y, far, r.height); }
        }

        static bool Hit(Rect a, Rect b) { const float e = 0.005f; return a.xMin < b.xMax - e && b.xMin < a.xMax - e && a.yMin < b.yMax - e && b.yMin < a.yMax - e; }
        static bool Holds(Rect a, Rect b) { const float e = 0.003f; return b.xMin > a.xMin - e && b.xMax < a.xMax + e && b.yMin > a.yMin - e && b.yMax < a.yMax + e; }

        /// <summary> The floor in front of an opening, on the side of a room </summary>
        public Rect Before(Opening o, int side, float far)
        {
            bool isLow = o.Wall.Low == side; float at = o.Wall.At + (isLow ? -Half - far : Half);
            return o.Wall.Upright ? new Rect(at, o.From, far, o.Width) : new Rect(o.From, at, o.Width, far);
        }

        void Furnish(Room r)
        {
            room = r; inner = Inside(r.Id); here.Clear(); keep.Clear(); panes.Clear(); entries.Clear(); thresholds.Clear();
            foreach (var o in Openings)
            {
                if (o.Wall.Low != r.Id && o.Wall.High != r.Id) continue;
                if (o.Passes) { keep.Add(Before(o, r.Id, o.Into == r.Id ? o.Width : 0.65f)); var b = Before(o, r.Id, 0.6f); entries.Add(b.center); if (o.Kind != Hole.Front) thresholds.Add(Threshold(o)); }
                else if (o.Kind == Hole.Window) panes.Add(Before(o, r.Id, 0.4f));
            }
            // Again if something it needs did not fit, and the best of all the tries stays
            List<Piece> best = null; var lacks = new List<string>();
            for (attempt = 0; attempt < 14; attempt++)
            {
                here.Clear(); lack.Clear(); Fill(r);
                if (best == null || lack.Count < lacks.Count) { best = new List<Piece>(here); lacks = new List<string>(lack); }
                if (lacks.Count == 0) break;
            }
            Pieces.AddRange(best); Missing.AddRange(lacks);
        }

        int attempt; readonly List<string> lack = new List<string>();

        void Fill(Room r)
        {
            switch (r.Kind)
            {
                case RoomKind.Master: Bedroom(true); break;
                case RoomKind.Bedroom: Bedroom(false); break;
                case RoomKind.Study: Study(); break;
                case RoomKind.Living: Living(); break;
                case RoomKind.Kitchen: Kitchen(); break;
                case RoomKind.Bath: case RoomKind.Ensuite: Bath(r.Kind == RoomKind.Bath); break;
                case RoomKind.Hall: Hallway(); break;
                default: Terrace(); break;
            }
        }

        /// <summary> Every place with its back to a wall where it fits, with nothing in front of it </summary>
        List<Spot> AlongWalls(float wide, float deep, float clear, bool tall)
        {
            var found = new List<Spot>();
            for (int f = 0; f < 4; f++)
            {
                bool level = f % 2 == 0; float span = level ? inner.width : inner.height; if (span < wide) continue;
                int steps = Mathf.Max(1, Mathf.CeilToInt((span - wide) / Step));
                for (int i = 0; i <= steps; i++)
                {
                    float s = (span - wide) * i / steps;
                    Rect b = f switch { 0 => new Rect(inner.x + s, inner.yMin, wide, deep), 1 => new Rect(inner.xMin, inner.y + s, deep, wide), 2 => new Rect(inner.x + s, inner.yMax - deep, wide, deep), _ => new Rect(inner.xMax - deep, inner.y + s, deep, wide) };
                    var c = Swept(b, f, clear); if (!Fits(b, c, tall)) continue;
                    found.Add(new Spot { Body = b, Clear = c, Face = f, Corner = Mathf.Min(s, span - wide - s), Off = Mathf.Abs(s - (span - wide) / 2f), Middle = b.center });
                }
            }
            return found;
        }

        bool Fits(Rect body, Rect clear, bool tall)
        {
            if (!Holds(inner, body) || !Holds(inner, clear)) return false;
            foreach (var k in keep) if (Hit(k, body)) return false;
            if (tall) foreach (var p in panes) if (Hit(p, body)) return false;
            foreach (var p in here) { if (!p.Solid) continue; if (Hit(p.Body, body) || Hit(p.Body, clear) || Hit(p.Clear, body)) return false; }
            return true;
        }

        float FromDoor(Vector2 p) { float least = 9f; foreach (var e in entries) least = Mathf.Min(least, (e - p).magnitude); return least; }
        float FromPane(Vector2 p) { float least = 9f; foreach (var e in panes) least = Mathf.Min(least, (e.center - p).magnitude); return least; }
        bool UnderPane(Rect b) { foreach (var p in panes) if (Hit(p, b)) return true; return false; }

        /// <summary> Puts it in the best place from which everything can still be reached </summary>
        Piece Put(Thing kind, float wide, float deep, float high, float clear, Func<Spot, float> score, Action<Spot, Piece> after = null)
        {
            var spots = AlongWalls(wide, deep, clear, high > 0.95f);
            for (int i = 0; i < spots.Count; i++) { var s = spots[i]; s.Score = score(s) + R(0f, 0.05f + 0.25f * attempt); spots[i] = s; }
            spots.Sort((a, b) => b.Score.CompareTo(a.Score));
            for (int i = 0; i < Mathf.Min(40, spots.Count); i++)
            {
                int count = here.Count; var p = new Piece { Kind = kind, Room = room.Id, Body = spots[i].Body, Clear = spots[i].Clear, Face = spots[i].Face, Height = high, Look = random.Next(1000) }; here.Add(p);
                after?.Invoke(spots[i], p);
                if (Reachable()) return p;
                here.RemoveRange(count, here.Count - count);
            }
            return null;
        }

        Piece Loose(Thing kind, Rect body, int face, float high, float clear = 0f, bool solid = true)
        {
            var p = new Piece { Kind = kind, Room = room.Id, Body = body, Clear = clear > 0f ? Swept(body, face, clear) : body, Face = face, Height = high, Solid = solid, Look = random.Next(1000) }; here.Add(p); return p;
        }

        /// <summary> Try something that may not leave room to walk; if so, as if nothing had happened </summary>
        bool Try(Func<bool> put) { int count = here.Count; if (put() && Reachable()) return true; here.RemoveRange(count, here.Count - count); return false; }

        void Need(string what, Piece p) { if (p == null) lack.Add($"{room.Name}: {what}"); }

        bool[] shut; int gridW, gridH; readonly Queue<int> open = new Queue<int>();

        /// <summary> The middle of a doorway, as far into the room as a body needs to be past the wall </summary>
        public static Rect Threshold(Opening o)
        {
            float far = Half + Body + 0.12f, side = Mathf.Min(Body, o.Width / 2f - 0.08f);
            return o.Wall.Upright ? Rect.MinMaxRect(o.Wall.At - far, o.From + side, o.Wall.At + far, o.To - side) : Rect.MinMaxRect(o.From + side, o.Wall.At - far, o.To - side, o.Wall.At + far);
        }

        /// <summary>
        ///     Walks the room with a body of 44 cm, from the first door to the others and to the front of each piece. The squares
        ///     are those of the whole house (Ways), so that what works in a room also works in the house
        /// </summary>
        bool Reachable()
        {
            const float g = Step; int ox = Mathf.FloorToInt(inner.x / g), oy = Mathf.FloorToInt(inner.y / g); gridW = Mathf.CeilToInt(inner.xMax / g) - ox; gridH = Mathf.CeilToInt(inner.yMax / g) - oy;
            if (shut == null || shut.Length < gridW * gridH) shut = new bool[gridW * gridH * 2];
            Vector2 At(int x, int y) => new Vector2((x + ox + 0.5f) * g, (y + oy + 0.5f) * g);
            for (int y = 0; y < gridH; y++) for (int x = 0; x < gridW; x++) { var v = At(x, y); shut[y * gridW + x] = v.x < inner.xMin + Body || v.y < inner.yMin + Body || v.x > inner.xMax - Body || v.y > inner.yMax - Body; }
            foreach (var p in here)
            {
                if (!p.Solid) continue; var b = p.Body;
                int x0 = Mathf.Max(0, (int)((b.xMin - Body) / g) - ox - 1), x1 = Mathf.Min(gridW - 1, (int)((b.xMax + Body) / g) - ox + 1), y0 = Mathf.Max(0, (int)((b.yMin - Body) / g) - oy - 1), y1 = Mathf.Min(gridH - 1, (int)((b.yMax + Body) / g) - oy + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var v = At(x, y); if (v.x >= b.xMin - Body && v.x <= b.xMax + Body && v.y >= b.yMin - Body && v.y <= b.yMax + Body) shut[y * gridW + x] = true; }
            }
            if (thresholds.Count == 0) return true;
            var seen = new bool[gridW * gridH]; open.Clear();
            void Go(int c) { if (!shut[c] && !seen[c]) { seen[c] = true; open.Enqueue(c); } }
            for (int y = 0; y < gridH; y++) for (int x = 0; x < gridW; x++) if (thresholds[0].Contains(At(x, y))) Go(y * gridW + x);
            while (open.Count > 0)
            {
                int c = open.Dequeue(), x = c % gridW;
                if (x > 0) Go(c - 1); if (x < gridW - 1) Go(c + 1); if (c >= gridW) Go(c - gridW); if (c < gridW * (gridH - 1)) Go(c + gridW);
            }
            bool Seen(Rect r)
            {
                for (int y = Mathf.Max(0, (int)(r.yMin / g) - oy - 1); y < Mathf.Min(gridH, (int)(r.yMax / g) - oy + 2); y++) for (int x = Mathf.Max(0, (int)(r.xMin / g) - ox - 1); x < Mathf.Min(gridW, (int)(r.xMax / g) - ox + 2); x++) if (seen[y * gridW + x] && r.Contains(At(x, y))) return true;
                return false;
            }
            foreach (var e in thresholds) if (!Seen(e)) return false;
            foreach (var p in here) if (p.Solid && p.Clear != p.Body && !Seen(p.Clear)) return false;
            return true;
        }

        static Rect Around(Vector2 centre, float w, float h) => new Rect(centre.x - w / 2f, centre.y - h / 2f, w, h);
        static Vector2 Side(int face) => Piece.Ways[(face + 1) % 4];
        static Rect Sized(Vector2 centre, int face, float wide, float deep) => face % 2 == 0 ? Around(centre, wide, deep) : Around(centre, deep, wide);
        void Plant() => Put(Thing.Plant, 0.42f, 0.42f, 1.3f, 0.25f, s => (s.Corner < 0.05f ? 1.5f : 0f) - 0.3f * FromPane(s.Middle));

        void Bedroom(bool main)
        {
            Piece bed = null;
            if (main)
            {
                // The bed with a table on each side; if not, with one, and if not, on its own
                for (int tables = attempt > 6 ? 1 : 2; tables >= 0 && bed == null; tables--)
                    foreach (float wide in attempt > 6 ? new[] { 1.4f } : new[] { 1.6f, 1.4f })
                    {
                        if (bed != null) break; int t = tables; float w = wide;
                        bed = Put(Thing.Bed, w + 0.46f * t, 2.05f, 0.9f, 0.55f, s => -0.6f * s.Off + 0.35f * FromDoor(s.Middle) - (UnderPane(s.Body) ? 0.5f : 0f), (s, p) =>
                        {
                            Vector2 side = Side(s.Face), way = Piece.Ways[s.Face]; Vector2 middle = s.Middle - side * (t == 1 ? 0.23f : 0f);
                            p.Body = Sized(middle, s.Face, w, 2.05f); p.Clear = Swept(p.Body, s.Face, 0.55f);
                            for (int k = 0; k < t; k++) { Vector2 at = middle + side * ((k == 0 ? 1f : -1f) * (w / 2f + 0.23f)) - way * (2.05f / 2f - 0.21f); Loose(Thing.Nightstand, Sized(at, s.Face, 0.42f, 0.4f), s.Face, 0.5f, 0.6f); }
                        });
                    }
            }
            else
            {
                bed = Put(Thing.Cot, 2f, 0.95f, 0.6f, 0.55f, s => (s.Corner < 0.05f ? 1f : 0f) + 0.3f * FromDoor(s.Middle)) ?? Put(Thing.Cot, 2f, 0.9f, 0.6f, 0.5f, s => 0f);
            }
            Need("bed", bed);
            Piece closet = null; foreach (float w in main ? new[] { 2.4f, 1.8f, 1.2f, 0.9f } : new[] { 1.5f, 1.2f, 0.9f, 0.7f }) if (closet == null) closet = Put(Thing.Wardrobe, w, 0.6f, 2.1f, 0.6f, s => (s.Corner < 0.05f ? 1f : 0f) - 0.1f * FromDoor(s.Middle));
            Need("wardrobe", closet);
            if (!main || random.Next(3) > 0) Desk(main ? 1f : 1.2f);
            if (!main) Put(Thing.Shelf, 0.8f, 0.32f, 1.5f, 0.5f, s => s.Corner < 0.05f ? 0.6f : 0f);
            Plant();
            if (bed != null) { Vector2 c = bed.Body.center + (main ? bed.Way * 0.75f : bed.Way * 1.1f); Carpet(c, bed.Face, main ? 2.6f : 1.9f, main ? 1.7f : 1.3f); }
        }

        void Desk(float wide)
        {
            Put(Thing.Desk, wide, 0.6f, 0.75f, 0.85f, s => -0.5f * FromPane(s.Middle), (s, p) => { var c = Loose(Thing.Chair, Sized(p.Body.center + p.Way * 0.5f, (s.Face + 2) % 4, 0.45f, 0.45f), (s.Face + 2) % 4, 0.85f); c.Solid = false; });
        }

        void Carpet(Vector2 centre, int face, float wide, float deep)
        {
            var r = Sized(centre, face, wide, deep); r = Rect.MinMaxRect(Mathf.Max(r.xMin, inner.xMin + 0.25f), Mathf.Max(r.yMin, inner.yMin + 0.25f), Mathf.Min(r.xMax, inner.xMax - 0.25f), Mathf.Min(r.yMax, inner.yMax - 0.25f));
            if (r.width > 0.7f && r.height > 0.7f) Loose(Thing.Rug, r, face, 0.01f, 0f, false);
        }

        void Study()
        {
            Desk(1.4f); if (!here.Exists(p => p.Kind == Thing.Desk)) { Desk(1f); Need("desk", here.Find(p => p.Kind == Thing.Desk)); }
            for (int i = 0; i < 2; i++) Put(Thing.Shelf, 1f, 0.34f, 2f, 0.5f, s => s.Corner < 0.05f ? 0.6f : 0f);
            Put(Thing.Armchair, 0.8f, 0.8f, 0.8f, 0.4f, s => -0.4f * FromPane(s.Middle)); Plant();
            Carpet(inner.center, inner.width > inner.height ? 0 : 1, 1.8f, 1.3f);
        }

        void Living()
        {
            // The sofa and the screen are one thing: each needs the other in front
            bool seated = false; Piece sofa = null, screen = null;
            foreach (float wide in new[] { 2.3f, 1.9f, 1.6f })
            {
                if (seated) break;
                foreach (var s in Ranked(AlongWalls(1.6f, 0.4f, 0.6f, false), s => -0.5f * s.Off - (UnderPane(s.Body) ? 0.6f : 0f) + 0.15f * FromDoor(s.Middle)))
                {
                    Vector2 way = Piece.Ways[s.Face]; int back = (s.Face + 2) % 4; float room4 = s.Face % 2 == 0 ? inner.height : inner.width;
                    // Against the opposite wall if it is near, or in the middle of the room
                    foreach (float away in new[] { room4 - 0.2f - 0.45f, 2.9f, 2.5f, 3.3f })
                    {
                        if (away > 4.1f || away < 2.2f) continue; float w = wide;
                        seated = Try(() =>
                        {
                            screen = Loose(Thing.Screen, s.Body, s.Face, 0.5f, 0.6f); var body = Sized(s.Middle + way * away, back, w, 0.9f); var clear = Swept(body, back, 0.45f);
                            if (!Fits(body, clear, false)) return false;
                            sofa = Loose(Thing.Sofa, body, back, 0.8f, 0.45f); return true;
                        });
                        if (seated) break;
                    }
                    if (seated) break;
                }
            }
            if (!seated) sofa = Put(Thing.Sofa, 1.8f, 0.9f, 0.8f, 0.5f, s => -s.Off); Need("sofa", sofa);
            // A table for as many as live here
            Vector2 heart = sofa != null ? sofa.Body.center : inner.center;
            // and never between the sofa and the screen
            if (seated && !anywhere) keep.Add(Rect.MinMaxRect(Mathf.Min(sofa.Body.xMin, screen.Body.xMin), Mathf.Min(sofa.Body.yMin, screen.Body.yMin), Mathf.Max(sofa.Body.xMax, screen.Body.xMax), Mathf.Max(sofa.Body.yMax, screen.Body.yMax)));
            Table(heart, true); if (seated && !anywhere) keep.RemoveAt(keep.Count - 1);
            if (seated)
            {
                Vector2 low = sofa.Body.center + sofa.Way * 1.15f; Try(() => { Loose(Thing.LowTable, Sized(low, sofa.Face, 1f, 0.55f), sofa.Face, 0.38f); return Clean(here[here.Count - 1]); });
                Carpet(sofa.Body.center + sofa.Way * 1.05f, sofa.Face, 2.7f, 1.8f);
                foreach (int k in new[] { 1, -1 })
                {
                    Vector2 at = sofa.Body.center + sofa.Way * 1.1f + Side(sofa.Face) * (k * (sofa.Face % 2 == 0 ? sofa.Body.width : sofa.Body.height) * 0.5f + k * 0.45f); int look = (sofa.Face + (k == 1 ? 3 : 1)) % 4;
                    if (Try(() => { Loose(Thing.Armchair, Around(at, 0.8f, 0.8f), look, 0.8f, 0f); return Clean(here[here.Count - 1]); })) break;
                }
            }
            for (int i = 0; i < 2; i++) Put(Thing.Shelf, i == 0 ? 1.6f : 1f, 0.36f, 1.9f, 0.55f, s => (s.Corner < 0.05f ? 0.4f : 0f) + 0.1f * (s.Middle - heart).magnitude);
            Plant(); Plant(); Put(Thing.Lamp, 0.35f, 0.35f, 1.6f, 0.25f, s => -(s.Middle - heart).magnitude);
        }

        bool Clean(Piece p)
        {
            if (!Holds(inner, p.Body)) return false; foreach (var k in keep) if (Hit(k, p.Body)) return false;
            foreach (var q in here) if (q != p && q.Solid && Hit(q.Body, p.Body)) return false;
            return true;
        }

        List<Spot> Ranked(List<Spot> spots, Func<Spot, float> score)
        {
            for (int i = 0; i < spots.Count; i++) { var s = spots[i]; s.Score = score(s) + R(0f, 0.05f); spots[i] = s; }
            spots.Sort((a, b) => b.Score.CompareTo(a.Score)); if (spots.Count > 60) spots.RemoveRange(60, spots.Count - 60); return spots;
        }

        /// <summary> A table with chairs in the middle of the free floor, with room to pull them out </summary>
        bool Table(Vector2 far, bool big)
        {
            foreach (float length in big ? new[] { 1.8f, 1.4f, 0.9f } : new[] { 1.2f, 0.8f })
            {
                float deep = length < 1f ? length : 0.9f; var tries = new List<(float score, Vector2 at, int face)>();
                for (int f = 0; f < 2; f++)
                    for (float x = inner.xMin; x < inner.xMax; x += 0.15f) for (float y = inner.yMin; y < inner.yMax; y += 0.15f)
                    {
                        var c = new Vector2(x, y); var whole = Sized(c, f, length + 0.5f, deep + 1.3f); if (!Holds(inner, whole)) continue; bool ok = true;
                        foreach (var k in keep) if (Hit(k, whole)) { ok = false; break; }
                        if (ok) foreach (var p in here) if (p.Solid && (Hit(p.Body, whole) || Hit(p.Clear, Sized(c, f, length, deep + 0.7f)))) { ok = false; break; }
                        if (ok) tries.Add((0.4f * (c - far).magnitude - 0.35f * FromPane(c) + R(0f, 0.05f), c, f));
                    }
                tries.Sort((a, b) => b.score.CompareTo(a.score));
                for (int i = 0; i < Mathf.Min(20, tries.Count); i++)
                {
                    var (_, at, face) = tries[i]; Vector2 side = Side(face), way = Piece.Ways[face];
                    if (Try(() =>
                    {
                        var t = Loose(Thing.Table, Sized(at, face, length, deep), face, 0.75f); t.Clear = Sized(at, face, length + 0.1f, deep + 1.3f);
                        int seats = length > 1.5f ? 3 : length > 1f ? 2 : 1;
                        for (int k = 0; k < seats; k++) foreach (int s in new[] { 0, 2 }) { Vector2 c = at + side * ((k - (seats - 1) / 2f) * 0.58f) + (s == 0 ? -1f : 1f) * (deep / 2f + 0.12f) * way; var chair = Loose(Thing.Chair, Sized(c, (face + s) % 4, 0.44f, 0.44f), (face + s) % 4, 0.85f); chair.Solid = false; }
                        return true;
                    })) return true;
                }
            }
            return false;
        }

        void Kitchen()
        {
            // One run of counter with the fridge at the end nearest to the door, and the sink by the window if it can be
            var order = new[] { Thing.Fridge, Thing.Counter, Thing.Sink, Thing.Counter, Thing.Stove, Thing.Counter }; bool done = false;
            foreach (var (length, count) in new[] { (3.6f, 6), (3f, 5), (2.4f, 4) })
            {
                if (done) break;
                foreach (var s in Ranked(AlongWalls(length, 0.62f, 0.85f, false), s => (s.Corner < 0.05f ? 0.8f : 0f) - 0.3f * FromPane(s.Middle)))
                {
                    var kinds = count == 6 ? order : count == 5 ? new[] { Thing.Fridge, Thing.Counter, Thing.Sink, Thing.Counter, Thing.Stove } : new[] { Thing.Fridge, Thing.Sink, Thing.Counter, Thing.Stove };
                    foreach (int turn in random.Next(2) == 0 ? new[] { 1, -1 } : new[] { -1, 1 })
                    {
                        done = Try(() =>
                        {
                            Vector2 side = Side(s.Face) * turn, start = s.Middle - side * (length / 2f);
                            for (int k = 0; k < count; k++)
                            {
                                var body = Sized(start + side * (0.6f * (k + 0.5f)), s.Face, 0.6f, 0.62f);
                                if (kinds[k] == Thing.Fridge) foreach (var p in panes) if (Hit(p, body)) return false;
                                Loose(kinds[k], body, s.Face, kinds[k] == Thing.Fridge ? 1.9f : 0.9f, 0.85f);
                            }
                            return true;
                        });
                        if (done) break;
                    }
                    if (done) break;
                }
            }
            if (!done)
            {
                // No wall is long enough: each thing where it fits
                foreach (var k in new[] { Thing.Fridge, Thing.Sink, Thing.Stove }) Need(k.ToString().ToLowerInvariant(), Put(k, 0.6f, 0.62f, k == Thing.Fridge ? 1.9f : 0.9f, 0.7f, s => s.Corner < 0.05f ? 0.5f : 0f));
            }
            // Another run on another wall, if there is one to spare
            foreach (float w in new[] { 1.8f, 1.2f }) if (Put(Thing.Counter, w, 0.62f, 0.9f, 0.8f, s => s.Corner < 0.05f ? 0.6f : 0f) != null) break;
            Table(here.Count > 0 ? here[0].Body.center : inner.center, false); Plant();
        }

        void Bath(bool main)
        {
            Piece wash = null;
            if (main && attempt < 5) wash = Put(Thing.Tub, 1.65f, 0.72f, 0.55f, 0.5f, s => (s.Corner < 0.05f ? 1f : 0f) + 0.3f * FromDoor(s.Middle));
            foreach (float w in new[] { 0.9f, 0.8f, 0.7f }) wash = wash ?? Put(Thing.Shower, w, w, 2f, 0.45f, s => (s.Corner < 0.05f ? 1.5f : 0f) + 0.3f * FromDoor(s.Middle));
            Need("shower", wash);
            Need("toilet", Put(Thing.Toilet, 0.42f, 0.66f, 0.75f, 0.45f, s => 0.2f * FromDoor(s.Middle) + (s.Corner < 0.6f && s.Corner > 0.15f ? 0.2f : 0f)));
            Need("basin", Put(Thing.Basin, 0.8f, 0.46f, 0.85f, 0.5f, s => -0.1f * FromDoor(s.Middle)) ?? Put(Thing.Basin, 0.5f, 0.42f, 0.85f, 0.45f, s => 0f));
            if (main) Put(Thing.Washer, 0.6f, 0.6f, 0.85f, 0.45f, s => s.Corner < 0.05f ? 0.5f : 0f);
            if (wash != null) Loose(Thing.Mat, Sized(wash.Body.center + wash.Way * ((wash.Face % 2 == 0 ? wash.Body.height : wash.Body.width) / 2f + 0.28f), wash.Face, 0.7f, 0.42f), wash.Face, 0.01f, 0f, false);
        }

        void Hallway()
        {
            Put(Thing.Coats, 1f, 0.32f, 1.7f, 0.5f, s => -0.4f * (s.Middle - entries[entries.Count - 1]).magnitude);
            Put(Thing.Shelf, 0.9f, 0.3f, 0.9f, 0.55f, s => 0f); Plant();
            // Inside the front door
            foreach (var o in Openings) if (o.Kind == Hole.Front) { var b = Before(o, 0, 0.55f); Loose(Thing.Mat, Around(b.center + Vector2.up * 0.1f, 0.8f, 0.5f), 0, 0.01f, 0f, false); }
        }

        void Terrace()
        {
            Table(inner.center, false);
            Put(Thing.Lounger, 0.7f, 1.8f, 0.4f, 0.1f, s => s.Corner < 0.3f ? 0.3f : 0f); for (int i = 0; i < 3; i++) Plant();
        }

        // ───────────────────────────── The whole house on foot ─────────────────────────────

        public Ways Walk => walk ??= new Ways(this); Ways walk;
    }

    /// <summary> Where somebody can walk in the whole house, on squares of 10 cm </summary>
    public sealed class Ways
    {
        public readonly int Width, Height; public readonly bool[] Free; const float G = House.Step;
        readonly House house;

        public Ways(House house, float body = House.Body)
        {
            this.house = house; Width = Mathf.CeilToInt(house.Plan.Width / G); Height = Mathf.CeilToInt(house.Plan.Depth / G); Free = new bool[Width * Height];
            void Fill(Rect r, bool free, bool inside)
            {
                for (int y = Mathf.Max(0, Mathf.FloorToInt(r.yMin / G) - 1); y < Mathf.Min(Height, r.yMax / G + 1); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(r.xMin / G) - 1); x < Mathf.Min(Width, r.xMax / G + 1); x++)
                    { var p = Point(y * Width + x); if (p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax) Free[y * Width + x] = free; }
            }
            Rect Grown(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);
            foreach (var r in house.Rooms) Fill(Grown(house.Inside(r.Id), -body), true, true);
            foreach (var p in house.Pieces) if (p.Solid) Fill(Grown(p.Body, body), false, false);
            foreach (var o in house.Openings)
            {
                if (o.Passes && o.Kind != Hole.Front) Fill(House.Threshold(o), true, true);
            }
        }

        public Vector2 Point(int cell) => new Vector2((cell % Width + 0.5f) * G, (cell / Width + 0.5f) * G);
        public int Cell(Vector2 p) => Mathf.Clamp((int)(p.y / G), 0, Height - 1) * Width + Mathf.Clamp((int)(p.x / G), 0, Width - 1);

        public int Nearest(Vector2 p, float within = 1.2f)
        {
            int best = -1; float least = within * within;
            for (int y = Mathf.Max(0, (int)((p.y - within) / G)); y < Mathf.Min(Height, (p.y + within) / G); y++) for (int x = Mathf.Max(0, (int)((p.x - within) / G)); x < Mathf.Min(Width, (p.x + within) / G); x++)
            { int c = y * Width + x; if (!Free[c]) continue; float d = (Point(c) - p).sqrMagnitude; if (d < least) { least = d; best = c; } }
            return best;
        }

        /// <summary> Steps from a place to everywhere; −1 where there is no way </summary>
        public int[] From(int start)
        {
            var far = new int[Free.Length]; for (int i = 0; i < far.Length; i++) far[i] = -1; if (start < 0) return far;
            var q = new Queue<int>(); q.Enqueue(start); far[start] = 0;
            while (q.Count > 0)
            {
                int c = q.Dequeue(), x = c % Width, y = c / Width;
                for (int d = 0; d < 4; d++) { int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0), n = ny * Width + nx; if (nx < 0 || ny < 0 || nx >= Width || ny >= Height || !Free[n] || far[n] >= 0) continue; far[n] = far[c] + 1; q.Enqueue(n); }
            }
            return far;
        }

        public bool Clear(Vector2 a, Vector2 b) { int n = Mathf.CeilToInt((b - a).magnitude / (G * 0.5f)); for (int i = 0; i <= n; i++) if (!Free[Cell(Vector2.Lerp(a, b, i / (float)Mathf.Max(1, n)))]) return false; return true; }

        /// <summary> A way from one place to another, with the corners that are not needed taken out </summary>
        public List<Vector2> Path(Vector2 from, Vector2 to)
        {
            var path = new List<Vector2>(); int a = Nearest(from), b = Nearest(to); if (a < 0 || b < 0) return path; var far = From(b); if (far[a] < 0) return path;
            var cells = new List<Vector2> { Point(a) };
            for (int c = a; c != b;) { int x = c % Width, best = c; foreach (int n in new[] { x > 0 ? c - 1 : c, x < Width - 1 ? c + 1 : c, c >= Width ? c - Width : c, c < Free.Length - Width ? c + Width : c }) if (far[n] >= 0 && far[n] < far[best]) best = n; c = best; cells.Add(Point(c)); }
            for (int i = 0; i < cells.Count;) { path.Add(cells[i]); if (i == cells.Count - 1) break; int j = cells.Count - 1; while (j > i + 1 && !Clear(cells[i], cells[j])) j--; i = j; }
            return path;
        }

        /// <summary> Pieces that cannot be reached from the front door </summary>
        public int Unreached(List<Piece> which = null)
        {
            var front = house.Openings.Find(o => o.Kind == Hole.Front); if (front == null) return house.Pieces.Count; var far = From(Nearest(new Vector2(front.Middle, 0.6f))); int n = 0;
            foreach (var p in house.Pieces)
            {
                if (!p.Solid || p.Clear == p.Body) continue; bool ok = false; var near = Rect.MinMaxRect(p.Clear.xMin - G, p.Clear.yMin - G, p.Clear.xMax + G, p.Clear.yMax + G);
                for (int c = 0; c < far.Length && !ok; c++) if (far[c] >= 0 && near.Contains(Point(c))) ok = true;
                if (!ok) { n++; which?.Add(p); }
            }
            return n;
        }
    }
}
