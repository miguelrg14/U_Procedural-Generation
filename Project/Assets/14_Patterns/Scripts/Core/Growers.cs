// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.Patterns
{
    /// <summary>
    ///     Two substances that spread at different speeds. A is poured in everywhere, B eats it to make more of itself and is taken
    ///     away. It is the idea that Turing had in 1952 for the spots of animals, in the version of Gray and Scott. The world goes
    ///     round: what leaves by one side comes in by the other, so that it fits around a pot.
    /// </summary>
    public sealed class Reaction
    {
        public readonly int Size; public float[] A, B; float[] a2, b2;
        public float Feed = 0.055f, Kill = 0.062f, Lean; // Lean: B spreads more to the sides (1) or up and down (-1)
        public const float SpreadA = 1f, SpreadB = 0.5f;

        /// <summary> All the reactions in a square. To the right more is taken away, counted from the line where a world full of B can no longer feed itself, because everything worth seeing is around that line </summary>
        public static (float feed, float kill) OnMap(float x, float y) { float feed = 0.012f + 0.088f * y; return (feed, (float)Math.Sqrt(feed) * 0.5f - feed - 0.011f + 0.019f * x); }

        public Reaction(int size) { Size = size; A = new float[size * size]; B = new float[size * size]; a2 = new float[size * size]; b2 = new float[size * size]; for (int i = 0; i < A.Length; i++) A[i] = 1f; }

        public void Seed(int seed, int drops)
        {
            var random = new Random(seed); for (int k = 0; k < drops; k++) Drop(random.Next(Size), random.Next(Size), 2 + random.Next(3));
        }

        public void Drop(int x, int y, int r) { for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) if (i * i + j * j <= r * r) { int k = ((y + j) % Size + Size) % Size * Size + ((x + i) % Size + Size) % Size; A[k] = 0.5f; B[k] = 0.5f; } }

        public void Step()
        {
            int n = Size;
            for (int y = 0; y < n; y++)
            {
                int d = (y + n - 1) % n * n, m = y * n, u = (y + 1) % n * n;
                for (int x = 0; x < n; x++)
                {
                    int l = (x + n - 1) % n, r = (x + 1) % n, i = m + x; float a = A[i], b = B[i], eaten = a * b * b;
                    float la = 0.2f * (A[m + l] + A[m + r] + A[d + x] + A[u + x]) + 0.05f * (A[d + l] + A[d + r] + A[u + l] + A[u + r]) - a;
                    float lb = 0.2f * ((1f + Lean) * (B[m + l] + B[m + r]) + (1f - Lean) * (B[d + x] + B[u + x])) + 0.05f * (B[d + l] + B[d + r] + B[u + l] + B[u + r]) - b;
                    a2[i] = Clamp(a + SpreadA * la - eaten + Feed * (1f - a)); b2[i] = Clamp(b + SpreadB * lb + eaten - (Kill + Feed) * b);
                }
            }
            (A, a2) = (a2, A); (B, b2) = (b2, B);
        }

        static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary> If the share of living neighbours in a ring is between two values, the cell lives or dies </summary>
    public struct Band { public bool Outer, Lives; public float Low, High; public Band(bool outer, float low, float high, bool lives) { Outer = outer; Low = low; High = high; Lives = lives; } }

    /// <summary> What a cell does after looking at two rings around it: every band that holds has its say and the last one wins </summary>
    public sealed class Rule
    {
        public const int MostBands = 8, Reach = 9; public float Inner = 3.2f, From = 4.5f, To = 7.5f; public List<Band> Bands = new List<Band>(); public float Start = 0.5f;

        /// <summary> A rule out of nothing but a number </summary>
        public static Rule Random(int seed)
        {
            var r = new System.Random(seed); float F(float a, float b) => a + (b - a) * (float)r.NextDouble(); var rule = new Rule { Inner = F(1.5f, 4.2f), Start = F(0.3f, 0.6f) }; rule.From = rule.Inner + F(0f, 2.5f); rule.To = Math.Min(Reach, rule.From + F(1.5f, 4f));
            int n = 3 + r.Next(4); for (int i = 0; i < n; i++) { float at = F(0.08f, 0.85f); rule.Bands.Add(new Band(r.Next(2) == 0, at, at + F(0.05f, 0.4f), i % 2 == 0)); } return rule;
        }
    }

    /// <summary> Cells that are alive or not and look further than their neighbours, at two rings </summary>
    public sealed class Rings
    {
        public readonly int Size; public readonly Rule Rule; public bool[] Alive; bool[] next; readonly List<(int x, int y)> inner = new List<(int, int)>(), outer = new List<(int, int)>();
        public int InnerCount => inner.Count; public int OuterCount => outer.Count;

        public Rings(int size, Rule rule)
        {
            Size = size; Rule = rule; Alive = new bool[size * size]; next = new bool[size * size];
            for (int y = -Rule.Reach; y <= Rule.Reach; y++) for (int x = -Rule.Reach; x <= Rule.Reach; x++) { float d = (float)Math.Sqrt(x * x + y * y); if (d > 0f && d <= rule.Inner) inner.Add((x, y)); if (d > rule.From && d <= rule.To) outer.Add((x, y)); }
        }

        public void Seed(int seed) { var r = new Random(seed); for (int i = 0; i < Alive.Length; i++) Alive[i] = r.NextDouble() < Rule.Start; }

        /// <summary> Returns the share of cells that changed </summary>
        public float Step()
        {
            int n = Size, changed = 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float a = Share(inner, x, y), b = Share(outer, x, y); bool was = Alive[y * n + x], now = was; foreach (var q in Rule.Bands) { float v = q.Outer ? b : a; if (v >= q.Low && v <= q.High) now = q.Lives; } next[y * n + x] = now; if (now != was) changed++;
            }
            (Alive, next) = (next, Alive); return changed / (float)(n * n);
        }

        float Share(List<(int x, int y)> ring, int x, int y) { int c = 0; foreach (var (i, j) in ring) { int u = x + i, v = y + j; if (u < 0) u += Size; else if (u >= Size) u -= Size; if (v < 0) v += Size; else if (v >= Size) v -= Size; if (Alive[v * Size + u]) c++; } return c / (float)Math.Max(1, ring.Count); }

        public float Density { get { int c = 0; foreach (bool b in Alive) if (b) c++; return c / (float)Alive.Length; } }

        /// <summary> Share of neighbouring pairs that differ, against what the same number of cells thrown at random would give. Small when there are shapes, one when there is only noise </summary>
        public float Noise { get { int n = Size, edges = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { bool a = Alive[y * n + x]; if (a != Alive[y * n + (x + 1) % n]) edges++; if (a != Alive[(y + 1) % n * n + x]) edges++; } float d = Density, chance = 2f * d * (1f - d); return chance < 1e-4f ? 0f : edges / (2f * n * n) / chance; } }
    }

    /// <summary> Tries rules made by chance and keeps those that neither die, nor fill everything, nor stay as noise </summary>
    public static class Hunt
    {
        public static bool Good(Rule rule, int size = 64, int steps = 45)
        {
            var c = new Rings(size, rule); if (c.InnerCount < 6 || c.OuterCount < 6) return false; c.Seed(1); float change = 0f; for (int k = 0; k < steps; k++) { change = c.Step(); if (k == 8 && (c.Density < 0.03f || c.Density > 0.97f)) return false; }
            float d = c.Density; return d > 0.12f && d < 0.8f && change < 0.25f && c.Noise < 0.5f && c.Noise > 0.12f;
        }
    }

    [Serializable] public struct Habit { public float Look, Angle, Turn, Speed, Fade, Spread, Rivals; public int Kinds; }

    /// <summary> A slime mould: thousands of walkers that leave a trail and turn towards the trail that they find ahead </summary>
    public sealed class Slime
    {
        public readonly int Size, Count; public Habit Habit; public readonly float[] X, Y, Way; public float[][] Trail; float[] old; readonly Random random;

        public Slime(int size, int count, Habit habit, int seed) { Size = size; Count = count; Habit = habit; random = new Random(seed); X = new float[count]; Y = new float[count]; Way = new float[count]; Trail = new float[habit.Kinds][]; for (int k = 0; k < habit.Kinds; k++) Trail[k] = new float[size * size]; old = new float[size * size]; for (int i = 0; i < count; i++) { X[i] = (float)random.NextDouble() * size; Y[i] = (float)random.NextDouble() * size; Way[i] = (float)random.NextDouble() * 6.2832f; } }

        int Cell(float x, float y) { int n = Size, i = (int)Math.Floor(x) % n, j = (int)Math.Floor(y) % n; if (i < 0) i += n; if (j < 0) j += n; return j * n + i; }
        float Sense(int kind, float x, float y, float way) { int c = Cell(x + (float)Math.Cos(way) * Habit.Look, y + (float)Math.Sin(way) * Habit.Look); float v = 0f; for (int k = 0; k < Trail.Length; k++) v += Trail[k][c] * (k == kind ? 1f : -Habit.Rivals); return v; }

        public void Step()
        {
            for (int i = 0; i < Count; i++)
            {
                int kind = i % Habit.Kinds; float w = Way[i], m = Sense(kind, X[i], Y[i], w), l = Sense(kind, X[i], Y[i], w + Habit.Angle), r = Sense(kind, X[i], Y[i], w - Habit.Angle);
                if (m >= l && m >= r) { } else if (m < l && m < r) w += random.Next(2) == 0 ? Habit.Turn : -Habit.Turn; else w += l > r ? Habit.Turn : -Habit.Turn;
                X[i] = Wrap(X[i] + (float)Math.Cos(w) * Habit.Speed); Y[i] = Wrap(Y[i] + (float)Math.Sin(w) * Habit.Speed); Way[i] = w; Trail[kind][Cell(X[i], Y[i])] += 1f;
            }
            int n = Size; for (int k = 0; k < Trail.Length; k++)
            {
                var t = Trail[k]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float s = 0f; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) s += t[(y + j + n) % n * n + (x + i + n) % n]; old[y * n + x] = (t[y * n + x] + (s / 9f - t[y * n + x]) * Habit.Spread) * (1f - Habit.Fade); }
                (Trail[k], old) = (old, Trail[k]);
            }
        }

        float Wrap(float v) => v < 0f ? v + Size : v >= Size ? v - Size : v;

        /// <summary> How much of the whole trail is on the busiest tenth of the ground </summary>
        public float Gathered { get { var all = new float[Size * Size]; foreach (var t in Trail) for (int i = 0; i < all.Length; i++) all[i] += t[i]; Array.Sort(all); double top = 0, sum = 0; for (int i = 0; i < all.Length; i++) { sum += all[i]; if (i >= all.Length * 9 / 10) top += all[i]; } return sum > 0 ? (float)(top / sum) : 0f; } }
    }

    /// <summary> Counts the separate pieces of a pattern, in a world that goes round </summary>
    public static class Pieces
    {
        public static List<int> Sizes(Func<int, bool> on, int n)
        {
            var seen = new bool[n * n]; var sizes = new List<int>(); var stack = new Stack<int>();
            for (int s = 0; s < seen.Length; s++) { if (seen[s] || !on(s)) continue; int c = 0; seen[s] = true; stack.Push(s); while (stack.Count > 0) { int p = stack.Pop(); c++; int x = p % n, y = p / n; foreach (int q in new[] { y * n + (x + 1) % n, y * n + (x + n - 1) % n, (y + 1) % n * n + x, (y + n - 1) % n * n + x }) if (!seen[q] && on(q)) { seen[q] = true; stack.Push(q); } } sizes.Add(c); }
            return sizes;
        }
    }
}
