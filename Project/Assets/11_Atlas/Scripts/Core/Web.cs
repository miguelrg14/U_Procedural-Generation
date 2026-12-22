// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Atlas
{
    /// <summary>
    ///     The points everything is worked out on: a honeycomb with every point moved a little, so that no line of the map
    ///     follows a grid. Each has six neighbours, in order, and there is no triangulation to compute.
    /// </summary>
    public sealed class Web
    {
        public const float Wide = 126f, High = 100f;
        public readonly int Columns, Rows, Count;
        public readonly float Step;
        public readonly Vector2[] At;
        readonly int[] near;

        public Web(System.Random random, float step = 1f)
        {
            Step = step;
            Columns = Mathf.CeilToInt(Wide / step) + 2;
            Rows = Mathf.CeilToInt(High / (step * 0.8660254f)) + 2;
            Count = Columns * Rows;
            At = new Vector2[Count];
            near = new int[Count * 6];
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int i = r * Columns + c, odd = r & 1;
                    float a = (float)random.NextDouble() * Mathf.PI * 2f, d = 0.3f * Mathf.Sqrt((float)random.NextDouble());
                    At[i] = new Vector2(c - 0.75f + 0.5f * odd + Mathf.Cos(a) * d, (r - 0.5f) * 0.8660254f + Mathf.Sin(a) * d) * step;
                    // Anticlockwise from the right
                    near[i * 6] = Index(c + 1, r); near[i * 6 + 1] = Index(c + odd, r + 1); near[i * 6 + 2] = Index(c - 1 + odd, r + 1);
                    near[i * 6 + 3] = Index(c - 1, r); near[i * 6 + 4] = Index(c - 1 + odd, r - 1); near[i * 6 + 5] = Index(c + odd, r - 1);
                }
        }

        int Index(int c, int r) => c < 0 || r < 0 || c >= Columns || r >= Rows ? -1 : r * Columns + c;

        /// <summary> Neighbour k (0 to 5), or -1 off the edge </summary>
        public int Near(int i, int k) => near[i * 6 + k];

        public bool Edge(int i) { for (int k = 0; k < 6; k++) if (near[i * 6 + k] < 0) return true; return false; }

        public int Nearest(Vector2 p)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(p.y / (Step * 0.8660254f) + 0.5f), 1, Rows - 2), c = Mathf.Clamp(Mathf.RoundToInt(p.x / Step + 0.75f - 0.5f * (r & 1)), 1, Columns - 2);
            int best = r * Columns + c;
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int k = 0; k < 6; k++) { int j = near[best * 6 + k]; if (j >= 0 && (At[j] - p).sqrMagnitude < (At[best] - p).sqrMagnitude) { best = j; moved = true; } }
            }
            return best;
        }

        /// <summary> Each triangle once, anticlockwise </summary>
        public IEnumerable<(int, int, int)> Triangles()
        {
            for (int i = 0; i < Count; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = near[i * 6 + k], b = near[i * 6 + k + 1];
                    if (a >= 0 && b >= 0) yield return (i, a, b);
                }
        }

        /// <summary> Lines where a field crosses a level, with the higher side on their left. A line that does not leave the map closes on itself </summary>
        public List<List<Vector2>> Contour(Func<int, float> field, float level)
        {
            var next = new Dictionary<long, long>();
            var place = new Dictionary<long, Vector2>();
            var entered = new HashSet<long>();
            foreach (var (a, b, c) in Triangles())
            {
                float fa = field(a) - level, fb = field(b) - level, fc = field(c) - level;
                int high = (fa > 0f ? 1 : 0) + (fb > 0f ? 1 : 0) + (fc > 0f ? 1 : 0);
                if (high == 0 || high == 3) continue;
                // Where the walk round the triangle goes down and where it goes up again
                long down = 0, up = 0;
                Side(a, b, fa, fb); Side(b, c, fb, fc); Side(c, a, fc, fa);
                next[down] = up; entered.Add(up);

                void Side(int i, int j, float fi, float fj)
                {
                    if (fi > 0f == fj > 0f) return;
                    long key = i < j ? (long)i * Count + j : (long)j * Count + i;
                    place[key] = Vector2.Lerp(At[i], At[j], fi / (fi - fj));
                    if (fi > 0f) down = key; else up = key;
                }
            }
            var lines = new List<List<Vector2>>();
            // First the ones that come in from the edge of the map, then the closed ones
            var starts = new List<long>();
            foreach (long k in next.Keys) if (!entered.Contains(k)) starts.Add(k);
            starts.AddRange(next.Keys);
            foreach (long start in starts)
            {
                if (!next.ContainsKey(start)) continue;
                var line = new List<Vector2> { place[start] };
                long at = start;
                while (next.Remove(at, out long to)) { line.Add(place[to]); at = to; }
                lines.Add(line);
            }
            return lines;
        }

        public static bool Closed(List<Vector2> line) => line.Count > 3 && (line[0] - line[line.Count - 1]).sqrMagnitude < 1e-8f;

        /// <summary> Cuts the corners (Chaikin). The ends stay where they are </summary>
        public static List<Vector2> Soften(List<Vector2> line, int times)
        {
            for (; times > 0 && line.Count > 2; times--)
            {
                bool closed = Closed(line);
                var soft = new List<Vector2>(line.Count * 2);
                if (!closed) soft.Add(line[0]);
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    if (closed || i > 0) soft.Add(Vector2.Lerp(line[i], line[i + 1], 0.25f));
                    if (closed || i + 2 < line.Count) soft.Add(Vector2.Lerp(line[i], line[i + 1], 0.75f));
                }
                soft.Add(closed ? soft[0] : line[line.Count - 1]);
                line = soft;
            }
            return line;
        }
    }

    /// <summary> The smallest first </summary>
    public sealed class Heap
    {
        (float cost, int item)[] a = new (float, int)[1024];
        public int Count { get; private set; }
        public void Clear() => Count = 0;

        public void Push(float cost, int item)
        {
            if (Count == a.Length) Array.Resize(ref a, Count * 2);
            int i = Count++;
            while (i > 0) { int p = (i - 1) / 2; if (a[p].cost <= cost) break; a[i] = a[p]; i = p; }
            a[i] = (cost, item);
        }

        public (float cost, int item) Pop()
        {
            var top = a[0]; var last = a[--Count];
            int i = 0;
            while (true)
            {
                int c = i * 2 + 1;
                if (c >= Count) break;
                if (c + 1 < Count && a[c + 1].cost < a[c].cost) c++;
                if (a[c].cost >= last.cost) break;
                a[i] = a[c]; i = c;
            }
            a[i] = last;
            return top;
        }
    }
}
