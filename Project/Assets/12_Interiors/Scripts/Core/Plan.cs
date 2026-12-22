// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Interiors
{
    public enum RoomKind { Hall, Living, Kitchen, Master, Bedroom, Bath, Ensuite, Study, Terrace }

    [Serializable]
    public struct HouseSettings : IEquatable<HouseSettings>
    {
        public int Seed, Bedrooms;
        public bool Study, Ensuite, Terrace;
        /// <summary> Size of everything, and how much wider than deep the house is </summary>
        public float Size, Wide;

        public static HouseSettings Default => new HouseSettings { Seed = 1, Bedrooms = 3, Study = false, Ensuite = true, Terrace = true, Size = 1f, Wide = 1.35f };
        public bool Equals(HouseSettings o) => Seed == o.Seed && Bedrooms == o.Bedrooms && Study == o.Study && Ensuite == o.Ensuite && Terrace == o.Terrace && Size == o.Size && Wide == o.Wide;
    }

    public sealed class Room
    {
        public int Id; public RoomKind Kind; public float Area; public Rect Rect;
        public bool Lived => Kind != RoomKind.Hall && Kind != RoomKind.Bath && Kind != RoomKind.Ensuite && Kind != RoomKind.Terrace;
        public bool Wet => Kind == RoomKind.Kitchen || Kind == RoomKind.Bath || Kind == RoomKind.Ensuite;
        public string Name => Kind switch { RoomKind.Hall => "Hall", RoomKind.Living => "Living room", RoomKind.Kitchen => "Kitchen", RoomKind.Master => "Main bedroom", RoomKind.Bath => "Bathroom", RoomKind.Ensuite => "En suite", RoomKind.Study => "Study", RoomKind.Terrace => "Terrace", _ => "Bedroom" };
        public float Narrowest => Kind switch { RoomKind.Hall => 1.25f, RoomKind.Living => 3.5f, RoomKind.Kitchen => 2.3f, RoomKind.Master => 2.9f, RoomKind.Bedroom => 2.55f, RoomKind.Study => 2.3f, RoomKind.Terrace => 1.8f, _ => 1.6f };
        public float Longest => Kind == RoomKind.Hall ? 9f : Kind == RoomKind.Terrace ? 3f : Kind == RoomKind.Bath || Kind == RoomKind.Ensuite || Kind == RoomKind.Kitchen ? 2f : 1.65f;
    }

    /// <summary>
    ///     A floor plan as those who lay out chips do it (Wong and Liu, 1986): the house is cut in two again and again, the cuts
    ///     are written as an expression, and small changes to it are tried while it cools down. No room is ever
    ///     lost nor overlaps another; what is looked for is an order of cuts in which they also have a good shape and touch whom they must
    /// </summary>
    public sealed class Plan
    {
        public const float Door = 1.15f, Pane = 1.3f;
        const float Cooling = 0.99985f;
        const int Across = -1, Along = -2; // cut side by side, or one behind the other

        public readonly HouseSettings Settings;
        public readonly List<Room> Rooms = new List<Room>();
        public float Width { get; private set; }
        public float Depth { get; private set; }
        public int Tried { get; private set; }
        public float Cost { get; private set; }
        public float Best { get; private set; } = float.MaxValue;
        public float Heat { get; private set; }
        public bool Done { get; private set; }
        public int Restarts { get; private set; }
        /// <summary> Best cost found so far, every now and then </summary>
        public readonly List<float> Story = new List<float>();

        readonly System.Random random;
        int[] now, trial, best;
        float[] give, giveTrial, giveBest; // how much bigger or smaller than asked for each room is
        readonly float[] sums; readonly int[] left, right, stack; readonly Rect[] rects;
        readonly Rect[] at;

        public Plan(HouseSettings settings)
        {
            Settings = settings; random = new System.Random(settings.Seed * 7919 + settings.Bedrooms);
            void Add(RoomKind kind, float area) => Rooms.Add(new Room { Id = Rooms.Count, Kind = kind, Area = area * settings.Size * (kind == RoomKind.Hall ? 1f : 0.94f + 0.12f * (float)random.NextDouble()) });
            int beds = Mathf.Clamp(settings.Bedrooms, 1, 4);
            Add(RoomKind.Hall, 4.6f + 2.6f * beds); Add(RoomKind.Living, 21f + 3f * beds); Add(RoomKind.Kitchen, 9.5f + 1f * beds); Add(RoomKind.Bath, 5.2f); Add(RoomKind.Master, 14f);
            for (int i = 1; i < beds; i++) Add(RoomKind.Bedroom, 10.5f);
            if (settings.Ensuite) Add(RoomKind.Ensuite, 4.6f);
            if (settings.Study) Add(RoomKind.Study, 8.5f);
            if (settings.Terrace) Add(RoomKind.Terrace, 10f);
            float whole = 0f; foreach (var r in Rooms) whole += r.Area;
            Width = Mathf.Sqrt(whole * settings.Wide); Depth = whole / Width;
            int n = Rooms.Count, m = 2 * n - 1;
            now = new int[m]; trial = new int[m]; best = new int[m]; sums = new float[m]; left = new int[m]; right = new int[m]; stack = new int[m]; rects = new Rect[m]; at = new Rect[n];
            give = new float[n]; giveTrial = new float[n]; giveBest = new float[n];
            Shuffle();
            Cost = Judge(now, give); Keep(); Heat = 6f;
        }

        void Shuffle()
        {
            for (int i = 0; i < give.Length; i++) give[i] = 1f;
            int n = Rooms.Count; var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            // One room, then room and cut, room and cut
            now[0] = order[0]; for (int i = 1; i < n; i++) { now[2 * i - 1] = order[i]; now[2 * i] = random.Next(2) == 0 ? Across : Along; }
        }

        void Keep() { if (Cost >= Best) return; Best = Cost; Array.Copy(now, best, now.Length); Array.Copy(give, giveBest, give.Length); }

        // ───────────────────────────── The search ─────────────────────────────

        /// <summary> Tries a number of changes. When it is cold it stops, or starts again from somewhere else if something is still wrong </summary>
        public void Search(int tries)
        {
            for (int i = 0; i < tries && !Done; i++)
            {
                Array.Copy(now, trial, now.Length); Array.Copy(give, giveTrial, give.Length);
                if (!Change(trial)) continue;
                float cost = Judge(trial, giveTrial); Tried++;
                if (cost <= Cost || random.NextDouble() < Math.Exp((Cost - cost) / Heat)) { (now, trial) = (trial, now); (give, giveTrial) = (giveTrial, give); Cost = cost; Keep(); }
                Heat *= Cooling;
                if (Tried % 200 == 0) Story.Add(Best);
                if (Heat < 0.004f)
                {
                    if (Faults(best, giveBest) == 0 || Restarts >= 40) { Done = true; break; }
                    Restarts++; Heat = 6f; Shuffle(); Cost = Judge(now, give);
                }
            }
            if (Done) Judge(best, giveBest); else Judge(now, give);
            for (int i = 0; i < Rooms.Count; i++) Rooms[i].Rect = at[i];
        }

        bool Change(int[] e)
        {
            int kind = random.Next(125);
            if (kind >= 100)
            {
                // A room takes a little from the rest, or gives it
                int i = random.Next(give.Length); float most = Rooms[i].Kind == RoomKind.Hall ? 1.5f : 1.25f;
                giveTrial[i] = Mathf.Clamp(giveTrial[i] + ((float)random.NextDouble() - 0.5f) * 0.3f, 0.85f, most); return true;
            }
            if (kind < 45)
            {
                // Two rooms change places, next to each other or not
                int a = Operand(e), b = Operand(e); if (a == b) return false;
                (e[a], e[b]) = (e[b], e[a]); return true;
            }
            if (kind < 70)
            {
                // A row of cuts turns the other way
                int i = random.Next(e.Length); while (e[i] >= 0) i = random.Next(e.Length);
                if (random.Next(2) == 0) { e[i] = -3 - e[i]; return true; }
                while (i > 0 && e[i - 1] < 0) i--;
                for (; i < e.Length && e[i] < 0; i++) e[i] = -3 - e[i];
                return true;
            }
            // A room and the cut beside it swap: the shape of the tree changes
            int k = random.Next(e.Length - 1);
            if (e[k] >= 0 == e[k + 1] >= 0) return false;
            (e[k], e[k + 1]) = (e[k + 1], e[k]);
            int open = 0; foreach (int v in e) { open += v >= 0 ? 1 : -1; if (open < 1) return false; }
            return true;
        }

        int Operand(int[] e) { int i = random.Next(e.Length); while (e[i] < 0) i = random.Next(e.Length); return i; }

        void Lay(int[] e, float[] give)
        {
            int top = 0;
            for (int i = 0; i < e.Length; i++)
            {
                if (e[i] >= 0) sums[i] = Rooms[e[i]].Area * give[e[i]]; else { right[i] = stack[--top]; left[i] = stack[--top]; sums[i] = sums[left[i]] + sums[right[i]]; }
                stack[top++] = i;
            }
            rects[e.Length - 1] = new Rect(0f, 0f, Width, Depth);
            for (int i = e.Length - 1; i >= 0; i--)
            {
                var r = rects[i]; if (e[i] >= 0) { at[e[i]] = r; continue; }
                float share = sums[left[i]] / sums[i];
                if (e[i] == Across) { rects[left[i]] = new Rect(r.x, r.y, r.width * share, r.height); rects[right[i]] = new Rect(r.x + r.width * share, r.y, r.width * (1f - share), r.height); }
                else { rects[left[i]] = new Rect(r.x, r.y, r.width, r.height * share); rects[right[i]] = new Rect(r.x, r.y + r.height * share, r.width, r.height * (1f - share)); }
            }
        }

        // ───────────────────────────── What makes a good house ─────────────────────────────

        /// <summary> Length of wall that two rooms share, or how far they are from sharing any, below zero </summary>
        public static float Shared(Rect a, Rect b)
        {
            float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            const float e = 1e-3f;
            if (Mathf.Abs(x) < e && y > 0f) return y;
            if (Mathf.Abs(y) < e && x > 0f) return x;
            return Mathf.Min(0f, x) + Mathf.Min(0f, y);
        }

        public Room Find(RoomKind kind) => Rooms.Find(r => r.Kind == kind);

        /// <summary> Which rooms must be joined by a door </summary>
        public IEnumerable<(int a, int b)> Doors(Rect[] q)
        {
            foreach (var r in Rooms)
                switch (r.Kind)
                {
                    case RoomKind.Living: case RoomKind.Bath: case RoomKind.Master: case RoomKind.Bedroom: yield return (0, r.Id); break;
                    // The study does as well off the living room
                    case RoomKind.Study: yield return (Shared(q[0], q[r.Id]) >= Door || Shared(q[0], q[r.Id]) >= Shared(q[1], q[r.Id]) ? 0 : 1, r.Id); break;
                    case RoomKind.Kitchen: yield return (1, r.Id); break;
                    case RoomKind.Ensuite: yield return (4, r.Id); break;
                    case RoomKind.Terrace: yield return (1, r.Id); break;
                }
        }

        public float Outside(Rect r)
        {
            float most = 0f; const float e = 1e-3f;
            if (r.xMin < e || r.xMax > Width - e) most = r.height;
            if (r.yMin < e || r.yMax > Depth - e) most = Mathf.Max(most, r.width);
            return most;
        }

        float Judge(int[] e, float[] give)
        {
            Lay(e, give);
            float cost = 0f;
            foreach (var r in Rooms)
            {
                var q = at[r.Id]; float small = Mathf.Min(q.width, q.height), big = Mathf.Max(q.width, q.height);
                float thin = Mathf.Max(0f, r.Narrowest - small), stretched = Mathf.Max(0f, big / small - r.Longest);
                cost += thin * 5f + stretched * 1.6f + 0.12f * (big / small - 1f) * (r.Kind == RoomKind.Hall ? 0f : 1f);
                if (r.Lived || r.Kind == RoomKind.Terrace) cost += Mathf.Max(0f, Mathf.Min(2f, 0.55f * small) - Outside(q)) * 2f + (Outside(q) <= 0f ? 2f : 0f);
                else if (r.Wet && Outside(q) <= 0f) cost += 0.25f;
            }
            for (int i = 0; i < give.Length; i++) cost += 0.4f * Mathf.Abs(give[i] - 1f);
            foreach (var (a, b) in Doors(at)) { float wall = Shared(at[a], at[b]); if (wall < Door) cost += 1.5f + (Door - wall) * 0.8f; }
            // The front door gives on to the street, and the living room rather not
            var hall = at[0]; if (hall.yMin > 1e-3f) cost += 2f + hall.yMin * 0.5f;
            // Pipes: the wet rooms close to each other
            foreach (var r in Rooms) if (r.Kind == RoomKind.Bath || r.Kind == RoomKind.Ensuite) cost += Mathf.Max(0f, -Shared(at[r.Id], at[2])) * 0.05f;
            return cost;
        }

        int Faults(int[] e, float[] give) { Lay(e, give); return CountFaults(at); }

        /// <summary> Things that would make it a bad house: a door that does not fit, a room without a window or too narrow </summary>
        public int CountFaults(Rect[] q)
        {
            int n = 0;
            foreach (var (a, b) in Doors(q)) if (Shared(q[a], q[b]) < Door) n++;
            foreach (var r in Rooms)
            {
                if ((r.Lived || r.Kind == RoomKind.Terrace) && Outside(q[r.Id]) < Pane) n++;
                if (Mathf.Min(q[r.Id].width, q[r.Id].height) < r.Narrowest - 0.15f) n++;
            }
            if (q[0].yMin > 1e-3f) n++;
            return n;
        }

        public int Faults() { var q = new Rect[Rooms.Count]; foreach (var r in Rooms) q[r.Id] = r.Rect; return CountFaults(q); }

        /// <summary> A plan with its cuts in any order, to compare </summary>
        public float AnyCost() { Shuffle(); return Judge(now, give); }
        public int AnyFaults() { Shuffle(); return Faults(now, give); }
    }
}
