// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.City
{
    public enum Road : byte { Street, Avenue, Quay, Ring }

    /// <summary> A line that will be a street, before it is known where it crosses the others </summary>
    public sealed class StreetLine
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public Road Road;
    }

    /// <summary>
    ///     Draws streets by following the field, one step after another, keeping a set distance from the ones already
    ///     drawn (evenly spaced streamlines). Avenues go first, far apart; streets then fill what is left.
    /// </summary>
    public sealed class Tracer
    {
        const float Step = 8f;

        readonly StreetField field;
        readonly float radius;
        readonly System.Random random;
        public readonly List<StreetLine> Lines = new List<StreetLine>();

        // Points already drawn of each family, in buckets
        readonly Dictionary<long, List<Vector2>>[] drawn = { new Dictionary<long, List<Vector2>>(), new Dictionary<long, List<Vector2>>() };
        const float Bucket = 30f;

        public Tracer(StreetField field, float radius, int seed)
        {
            this.field = field;
            this.radius = radius;
            random = new System.Random(seed);
        }

        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        bool Free(int family, Vector2 p, float distance)
        {
            int reach = Mathf.CeilToInt(distance / Bucket), bx = Mathf.FloorToInt(p.x / Bucket), by = Mathf.FloorToInt(p.y / Bucket);
            for (int y = by - reach; y <= by + reach; y++)
                for (int x = bx - reach; x <= bx + reach; x++)
                    if (drawn[family].TryGetValue(Key(x, y), out var list))
                        foreach (var q in list)
                            if ((q - p).sqrMagnitude < distance * distance) return false;
            return true;
        }

        void Remember(int family, Vector2 p)
        {
            long key = Key(Mathf.FloorToInt(p.x / Bucket), Mathf.FloorToInt(p.y / Bucket));
            if (!drawn[family].TryGetValue(key, out var list)) drawn[family][key] = list = new List<Vector2>();
            list.Add(p);
        }

        Vector2 Way(Vector2 p, int family, Vector2 before)
        {
            var d = field.Direction(p);
            if (family == 1) d = new Vector2(-d.y, d.x);
            return Vector2.Dot(d, before) < 0 ? -d : d;
        }

        /// <summary> Covers the city with both families of lines about <paramref name="spacing"/> apart </summary>
        public void Fill(Road road, float spacing)
        {
            var seeds = new Queue<(Vector2 p, int family)>();
            seeds.Enqueue((new Vector2(3f, 5f), 0));
            seeds.Enqueue((new Vector2(3f, 5f), 1));
            int spare = 1500;
            while (true)
            {
                if (seeds.Count == 0)
                {
                    // What the lines next to other lines did not reach
                    if (spare-- == 0) break;
                    float r = radius * Mathf.Sqrt((float)random.NextDouble()), a = (float)random.NextDouble() * Mathf.PI * 2;
                    seeds.Enqueue((new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a)), random.Next(2)));
                }
                var (p, family) = seeds.Dequeue();
                if (!Inside(p, road) || !Free(family, p, spacing * 0.95f)) continue;
                var line = Follow(p, family, road, spacing * 0.6f);
                if (line == null) continue;
                Lines.Add(line);
                foreach (var q in line.Points) Remember(family, q);
                for (int i = 0; i < line.Points.Count; i += 4)
                {
                    var q = line.Points[i];
                    var side = Way(q, 1 - family, Vector2.right) * spacing;
                    seeds.Enqueue((q + side, family));
                    seeds.Enqueue((q - side, family));
                }
            }
        }

        /// <summary> Only avenues have bridges </summary>
        bool Inside(Vector2 p, Road road) =>
            p.sqrMagnitude < radius * radius && (road == Road.Avenue || field.River == null || !field.River.Contains(p));

        StreetLine Follow(Vector2 start, int family, Road road, float closest)
        {
            var line = new StreetLine { Road = road };
            for (int sense = 1; sense >= -1; sense -= 2)
            {
                var p = start;
                var before = Way(start, family, Vector2.right) * sense;
                var points = new List<Vector2>();
                for (int i = 0; i < 400; i++)
                {
                    // Half a step to see where it leads, then the whole step that way (midpoint method)
                    var half = Way(p + before * (Step / 2), family, before);
                    var next = p + half * Step;
                    before = Way(next, family, half);
                    p = next;
                    points.Add(p);
                    if (!Inside(p, road) || !Free(family, p, closest)) break; // that last point is kept: it reaches the other street
                    if (i > 6 && (p - start).sqrMagnitude < Step * Step)
                    {
                        // All the way round: a ring
                        points[points.Count - 1] = start;
                        line.Points.Add(start);
                        line.Points.AddRange(points);
                        return line;
                    }
                }
                if (sense == 1)
                {
                    line.Points.Add(start);
                    line.Points.AddRange(points);
                }
                else
                {
                    points.Reverse();
                    line.Points.InsertRange(0, points);
                }
            }
            return line.Points.Count > 4 ? line : null;
        }
    }

    /// <summary> Streets as a graph: corners, and stretches of road between them </summary>
    public sealed class StreetGraph
    {
        public readonly List<Vector2> Nodes = new List<Vector2>();

        /// <summary> Neighbours of each node, counter-clockwise, and what kind of road leads to them </summary>
        public readonly List<List<(int node, Road road)>> Links = new List<List<(int, Road)>>();

        const float Merge = 5f, Cell = 24f;

        public static StreetGraph From(List<StreetLine> lines)
        {
            foreach (var line in lines) Join(line, lines);
            var graph = Meet(lines, Merge, out _);
            // Joining corners that are too close moves streets a little, and a few may end up crossing where there is no
            // corner. The same again with each stretch as a line of its own, until no street goes over another.
            // Each time corners join from less far away, or two of them could keep pushing each other for ever
            for (int i = 0; i < 12; i++)
            {
                var stretches = new List<StreetLine>();
                for (int a = 0; a < graph.Nodes.Count; a++)
                    foreach (var (b, road) in graph.Links[a])
                        if (b > a) stretches.Add(new StreetLine { Road = road, Points = { graph.Nodes[a], graph.Nodes[b] } });
                graph = Meet(stretches, Merge * Mathf.Pow(0.6f, i), out int crossings);
                if (crossings == 0) break;
            }
            graph.Prune();
            graph.Sort();
            return graph;
        }

        static StreetGraph Meet(List<StreetLine> lines, float merge, out int crossings)
        {
            crossings = 0;
            var graph = new StreetGraph();
            var segments = new List<(Vector2 a, Vector2 b, int line)>();
            var buckets = new Dictionary<(int, int), List<int>>();
            for (int l = 0; l < lines.Count; l++)
                for (int i = 0; i + 1 < lines[l].Points.Count; i++)
                {
                    foreach (var key in Cells(lines[l].Points[i], lines[l].Points[i + 1]))
                    {
                        if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                        list.Add(segments.Count);
                    }
                    segments.Add((lines[l].Points[i], lines[l].Points[i + 1], l));
                }

            // Where each piece is crossed, as the share of the way along it
            var cuts = new List<float>[segments.Count];
            for (int i = 0; i < cuts.Length; i++) cuts[i] = new List<float>();
            var seen = new HashSet<(int, int)>();
            foreach (var list in buckets.Values)
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        int s = Math.Min(list[i], list[j]), t = Math.Max(list[i], list[j]);
                        if (segments[s].line == segments[t].line || !seen.Add((s, t))) continue;
                        if (Touch(segments[s], segments[t].a, merge, cuts[s]) | Touch(segments[s], segments[t].b, merge, cuts[s]) |
                            Touch(segments[t], segments[s].a, merge, cuts[t]) | Touch(segments[t], segments[s].b, merge, cuts[t])) crossings++;
                        if (!Cross(segments[s].a, segments[s].b, segments[t].a, segments[t].b, out float u, out float v)) continue;
                        cuts[s].Add(u);
                        cuts[t].Add(v);
                        if (Inner(u, segments[s]) && Inner(v, segments[t])) crossings++;
                    }

            var corners = new Dictionary<(int, int), List<int>>();
            int at = 0;
            foreach (var line in lines)
            {
                var stops = new List<(Vector2 p, bool corner)>();
                for (int i = 0; i + 1 < line.Points.Count; i++, at++)
                {
                    stops.Add((line.Points[i], i == 0));
                    cuts[at].Sort();
                    foreach (float u in cuts[at]) stops.Add((Vector2.Lerp(line.Points[i], line.Points[i + 1], u), true));
                }
                stops.Add((line.Points[line.Points.Count - 1], true));
                // A bend right next to a corner would only make a tiny stretch: the corner takes its place
                int before = -1;
                for (int i = 0; i < stops.Count; i++)
                {
                    if (!stops[i].corner && (Near(stops, i, -1, merge) || Near(stops, i, 1, merge))) continue;
                    int node = graph.Node(stops[i].p, merge, corners);
                    if (before >= 0 && before != node) graph.Link(before, node, line.Road);
                    before = node;
                }
            }
            return graph;
        }

        /// <summary> An end that is all but on top of another street makes a corner there, whether it falls short of it or not </summary>
        static bool Touch((Vector2 a, Vector2 b, int line) s, Vector2 end, float merge, List<float> cuts)
        {
            var ab = s.b - s.a;
            float u = Vector2.Dot(end - s.a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude);
            if (u <= 0 || u >= 1 || (s.a + ab * u - end).magnitude > merge * 0.2f) return false;
            if ((end - s.a).magnitude < merge || (end - s.b).magnitude < merge) return false;
            cuts.Add(u);
            return true;
        }

        /// <summary> Not at one of the ends, where two streets are meant to meet </summary>
        static bool Inner(float u, (Vector2 a, Vector2 b, int line) s) => u > 1e-3f && u < 1 - 1e-3f;

        static bool Near(List<(Vector2 p, bool corner)> stops, int i, int way, float merge)
        {
            for (int k = i + way; k >= 0 && k < stops.Count && (stops[k].p - stops[i].p).magnitude < merge; k += way)
                if (stops[k].corner) return true;
            return false;
        }

        /// <summary> A line that stopped just short of another is carried on until it meets it </summary>
        static void Join(StreetLine line, List<StreetLine> lines)
        {
            for (int end = 0; end < 2; end++)
            {
                var p = end == 0 ? line.Points[0] : line.Points[line.Points.Count - 1];
                var inner = end == 0 ? line.Points[1] : line.Points[line.Points.Count - 2];
                float best = 40f;
                Vector2 to = default;
                foreach (var other in lines)
                {
                    if (other == line) continue;
                    for (int i = 0; i + 1 < other.Points.Count; i++)
                    {
                        var a = other.Points[i];
                        if ((a - p).sqrMagnitude > 60f * 60f) continue;
                        var ab = other.Points[i + 1] - a;
                        var q = a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                        float d = (q - p).magnitude;
                        // Forwards, not back over what it has already walked
                        if (d >= best || Vector2.Dot(q - inner, p - inner) < 0) continue;
                        best = d;
                        to = q;
                    }
                }
                if (best >= 40f) continue;
                var tip = to + (to - inner).normalized * 0.05f;
                if (end == 0) line.Points.Insert(0, tip);
                else line.Points.Add(tip);
            }
        }

        static IEnumerable<(int, int)> Cells(Vector2 a, Vector2 b)
        {
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x) / Cell);
            int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / Cell), y1 = Mathf.FloorToInt(Mathf.Max(a.y, b.y) / Cell);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) yield return (x, y);
        }

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float u, out float v)
        {
            Vector2 r = b - a, s = d - c, q = c - a;
            float k = r.x * s.y - r.y * s.x;
            u = v = 0;
            if (Mathf.Abs(k) < 1e-6f) return false;
            u = (q.x * s.y - q.y * s.x) / k;
            v = (q.x * r.y - q.y * r.x) / k;
            return u >= 0 && u <= 1 && v >= 0 && v <= 1;
        }

        int Node(Vector2 p, float merge, Dictionary<(int, int), List<int>> corners)
        {
            int cx = Mathf.FloorToInt(p.x / Merge), cy = Mathf.FloorToInt(p.y / Merge);
            for (int y = cy - 1; y <= cy + 1; y++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    if (corners.TryGetValue((x, y), out var list))
                        foreach (int n in list)
                            if ((Nodes[n] - p).sqrMagnitude < merge * merge) return n;
            Nodes.Add(p);
            Links.Add(new List<(int, Road)>());
            if (!corners.TryGetValue((cx, cy), out var mine)) corners[(cx, cy)] = mine = new List<int>();
            mine.Add(Nodes.Count - 1);
            return Nodes.Count - 1;
        }

        void Link(int a, int b, Road road)
        {
            for (int i = 0; i < Links[a].Count; i++)
                if (Links[a][i].node == b)
                {
                    if (road <= Links[a][i].road) return;
                    Links[a][i] = (b, road);
                    Links[b][Links[b].FindIndex(l => l.node == a)] = (a, road);
                    return;
                }
            Links[a].Add((b, road));
            Links[b].Add((a, road));
        }

        /// <summary> Takes out dead ends: they close no block </summary>
        void Prune()
        {
            var ends = new Stack<int>();
            for (int i = 0; i < Nodes.Count; i++)
                if (Links[i].Count == 1) ends.Push(i);
            while (ends.Count > 0)
            {
                int i = ends.Pop();
                if (Links[i].Count != 1) continue;
                int j = Links[i][0].node;
                Links[i].Clear();
                Links[j].RemoveAll(l => l.node == i);
                if (Links[j].Count == 1) ends.Push(j);
            }
        }

        void Sort()
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                var p = Nodes[i];
                Links[i].Sort((a, b) => Angle(Nodes[a.node] - p).CompareTo(Angle(Nodes[b.node] - p)));
            }
        }

        static float Angle(Vector2 d) => Mathf.Atan2(d.y, d.x);

        /// <summary>
        ///     The blocks: walking along a street with the block on the left and turning left at every corner comes back
        ///     to the start. Each side of each street belongs to one block; the one walked clockwise is the outside.
        /// </summary>
        public List<Plot> Blocks()
        {
            var blocks = new List<Plot>();
            Faces = 0;
            var walked = new HashSet<(int, int)>();
            for (int a = 0; a < Nodes.Count; a++)
                foreach (var (b, _) in Links[a])
                {
                    if (walked.Contains((a, b))) continue;
                    var plot = new Plot();
                    int u = a, v = b;
                    while (walked.Add((u, v)))
                    {
                        plot.Points.Add(Nodes[u]);
                        var links = Links[v];
                        plot.Sides.Add((int)Links[u].Find(l => l.node == v).road);
                        int k = links.FindIndex(l => l.node == u);
                        int next = links[(k - 1 + links.Count) % links.Count].node;
                        (u, v) = (v, next);
                    }
                    Faces++;
                    if (plot.Area > 1) blocks.Add(plot);
                }
            return blocks;
        }

        /// <summary> Regions the streets cut the plane into, the outside and slivers included, counted by <see cref="Blocks"/> </summary>
        public int Faces { get; private set; }

        public int Corners(int streets) => Links.FindAll(l => l.Count == streets).Count;

        public float Length
        {
            get
            {
                float sum = 0;
                for (int i = 0; i < Nodes.Count; i++)
                    foreach (var (j, _) in Links[i])
                        if (j > i) sum += (Nodes[j] - Nodes[i]).magnitude;
                return sum;
            }
        }

        /// <summary> How much longer it is to go by the streets than straight, on average (4/π = 1.27 for an endless grid) </summary>
        public float Detour(int starts, int seed)
        {
            var random = new System.Random(seed);
            var real = new List<int>();
            for (int i = 0; i < Nodes.Count; i++)
                if (Links[i].Count > 0) real.Add(i);
            if (real.Count < 2) return 1;
            double sum = 0;
            int count = 0;
            var distance = new float[Nodes.Count];
            for (int s = 0; s < starts; s++)
            {
                int start = real[random.Next(real.Count)];
                for (int i = 0; i < distance.Length; i++) distance[i] = float.MaxValue;
                distance[start] = 0;
                var open = new SortedSet<(float d, int n)> { (0, start) };
                while (open.Count > 0)
                {
                    var (d, n) = open.Min;
                    open.Remove((d, n));
                    foreach (var (m, _) in Links[n])
                    {
                        float next = d + (Nodes[m] - Nodes[n]).magnitude;
                        if (next >= distance[m]) continue;
                        open.Remove((distance[m], m));
                        distance[m] = next;
                        open.Add((next, m));
                    }
                }
                foreach (int n in real)
                {
                    float straight = (Nodes[n] - Nodes[start]).magnitude;
                    if (straight < 200 || distance[n] == float.MaxValue) continue;
                    sum += distance[n] / straight;
                    count++;
                }
            }
            return count == 0 ? 1 : (float)(sum / count);
        }
    }
}
