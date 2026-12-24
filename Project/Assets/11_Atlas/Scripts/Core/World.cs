// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Atlas
{
    [Serializable]
    public struct AtlasSettings
    {
        public int Seed, Realms, Towns;
        /// <summary> Share of the map that is land </summary>
        public float Land;
        /// <summary> Where the wind goes, in degrees: 0 to the east </summary>
        public float Wind;
        public float Roughness;
        public static AtlasSettings Default => new AtlasSettings { Seed = 7, Realms = 5, Towns = 34, Land = 0.42f, Wind = 20f, Roughness = 0.5f };
    }

    public sealed class Town
    {
        public int Node, Realm;
        public Vector2 At;
        public bool Capital, Port;
        public float People;
        public string Name;
    }

    public sealed class River { public List<int> Nodes = new List<int>(); public string Name; public float Length; }
    public sealed class Road { public int From, To; public List<int> Nodes; public bool Sea; public float Days; }

    /// <summary> Land, water that shapes it, rain, people and the ways between them. Each step uses only the ones before </summary>
    public sealed class World
    {
        public readonly AtlasSettings Settings;
        public readonly Web Web;
        public readonly float[] Shape, Height, Rain, Flow, Coast;
        public readonly int[] Down, Realm;
        public readonly bool[] Land;
        public readonly List<Town> Towns = new List<Town>();
        public readonly List<River> Rivers = new List<River>();
        public readonly List<Road> Roads = new List<Road>();
        public readonly string[] RealmNames;
        public string SeaName;
        public float RiverFrom;
        readonly System.Random random;
        readonly Heap heap = new Heap();
        readonly float offsetX, offsetY;

        /// <param name="later">Do not make it yet: whoever asks runs <see cref="Make"/> a step at a time</param>
        public World(AtlasSettings settings, float step = 1f, bool later = false)
        {
            Settings = settings;
            random = new System.Random(settings.Seed);
            offsetX = (float)random.NextDouble() * 500f; offsetY = (float)random.NextDouble() * 500f;
            Web = new Web(random, step);
            int n = Web.Count;
            Shape = new float[n]; Height = new float[n]; Rain = new float[n]; Flow = new float[n]; Coast = new float[n];
            Down = new int[n]; Realm = new int[n]; Land = new bool[n];
            RealmNames = new string[settings.Realms];
            if (later) return;
            var making = Make();
            while (making.MoveNext()) { }
        }

        /// <summary> The same world in the same order, stopping between steps so that a picture can be shown </summary>
        public System.Collections.IEnumerator Make()
        {
            Outline(); yield return null;
            var cutting = Carve();
            while (cutting.MoveNext()) yield return null;
            Weather(); yield return null;
            Flood(Rain);
            FindRivers(); yield return null;
            Settle(); yield return null;
            Divide(); yield return null;
            Name();
            Connect();
        }

        // ───────────────────────────── Land ─────────────────────────────

        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }

        static float Noise(float x, float y)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float u = x - i, v = y - j;
            u = u * u * u * (u * (u * 6f - 15f) + 10f); v = v * v * v * (v * (v * 6f - 15f) + 10f);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), u), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), u), v) * 2f - 1f;
        }

        float Cloud(Vector2 p, float size, int octaves, float keep)
        {
            float sum = 0f, much = 1f, all = 0f, x = p.x / size + offsetX, y = p.y / size + offsetY;
            for (int o = 0; o < octaves; o++) { sum += Noise(x, y) * much; all += much; much *= keep; x = x * 2.03f + 17.3f; y = y * 2.03f + 9.1f; }
            return sum / all;
        }

        void Outline()
        {
            int n = Web.Count;
            var sorted = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p = Web.At[i];
                float x = p.x / Web.Wide * 2f - 1f, y = p.y / Web.High * 2f - 1f, edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                Shape[i] = Cloud(p, 40f, 6, Mathf.Lerp(0.42f, 0.62f, Settings.Roughness)) * 1.9f - 1.05f * Mathf.Pow(x * x + y * y, 1.2f) - 2.2f * Mathf.Pow(Mathf.Max(0f, edge - 0.74f) / 0.26f, 2f);
                sorted[i] = Shape[i];
            }
            Array.Sort(sorted);
            float level = sorted[Mathf.Clamp((int)(n * (1f - Settings.Land)), 0, n - 1)];
            for (int i = 0; i < n; i++) { Shape[i] -= level; if (Web.Edge(i)) Shape[i] = Mathf.Min(Shape[i], -0.05f); }
            // No islets of a couple of points, and no lakes: water that is shut in becomes land
            var seen = new bool[n];
            var part = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (seen[i]) continue;
                bool land = Shape[i] > 0f, open = false;
                part.Clear(); part.Add(i); seen[i] = true;
                for (int k = 0; k < part.Count; k++)
                {
                    open |= Web.Edge(part[k]);
                    for (int s = 0; s < 6; s++) { int j = Web.Near(part[k], s); if (j >= 0 && !seen[j] && Shape[j] > 0f == land) { seen[j] = true; part.Add(j); } }
                }
                if (land ? part.Count < 7 : !open) foreach (int j in part) Shape[j] = land ? -0.02f : 0.02f;
            }
            for (int i = 0; i < n; i++) Land[i] = Shape[i] > 0f;
            Distances();
        }

        /// <summary> How far each point is from the coast: positive inland </summary>
        void Distances()
        {
            heap.Clear();
            for (int i = 0; i < Web.Count; i++)
            {
                Coast[i] = float.MaxValue;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j >= 0 && Land[j] != Land[i]) Coast[i] = Mathf.Min(Coast[i], Vector2.Distance(Web.At[i], Web.At[j]) * Shape[i] / (Shape[i] - Shape[j]));
                }
                if (Coast[i] < float.MaxValue) heap.Push(Coast[i], i);
            }
            while (heap.Count > 0)
            {
                var (d, i) = heap.Pop();
                if (d > Coast[i]) continue;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0 || Land[j] != Land[i]) continue;
                    float to = d + Vector2.Distance(Web.At[i], Web.At[j]);
                    if (to < Coast[j]) { Coast[j] = to; heap.Push(to, j); }
                }
            }
            for (int i = 0; i < Web.Count; i++) if (!Land[i]) Coast[i] = -Coast[i];
        }

        /// <summary>
        ///     Water comes in from the sea and always takes the lowest way next: each point drains to the one it was reached
        ///     from, so that every drop gets to the sea and there are no pits. Then the rain is added up, from the top down
        /// </summary>
        void Flood(float[] rain)
        {
            int n = Web.Count;
            var order = new List<int>(n);
            var seen = new bool[n];
            heap.Clear();
            for (int i = 0; i < n; i++)
            {
                Down[i] = -1; Flow[i] = 0f;
                if (Land[i]) continue;
                seen[i] = true;
                for (int k = 0; k < 6; k++) { int j = Web.Near(i, k); if (j >= 0 && Land[j]) { heap.Push(0f, i); break; } }
            }
            while (heap.Count > 0)
            {
                var (h, i) = heap.Pop();
                if (Land[i]) order.Add(i);
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0 || seen[j]) continue;
                    seen[j] = true;
                    Down[j] = i;
                    Height[j] = Mathf.Max(Height[j], h + 1e-5f);
                    heap.Push(Height[j], j);
                }
            }
            // The way it was reached is not always the steepest
            foreach (int i in order)
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j >= 0 && (Land[j] ? Height[j] : 0f) < (Land[Down[i]] ? Height[Down[i]] : 0f)) Down[i] = j;
                }
            for (int k = order.Count - 1; k >= 0; k--)
            {
                int i = order[k];
                Flow[i] += rain[i];
                Flow[Down[i]] += Flow[i];
            }
            lastOrder = order;
        }

        List<int> lastOrder;

        /// <summary> The land rises and the rivers cut it, more where they carry more water: valleys come out of that alone </summary>
        System.Collections.IEnumerator Carve()
        {
            int n = Web.Count;
            var rise = new float[n]; var even = new float[n];
            for (int i = 0; i < n; i++)
            {
                even[i] = 1f;
                if (!Land[i]) continue;
                Vector2 p = Web.At[i];
                float ridge = 1f - Mathf.Abs(Cloud(p + new Vector2(300f, 0f), 34f, 4, 0.5f)) * 2.6f; // chains
                rise[i] = (0.12f + 1.5f * Mathf.Pow(Mathf.Clamp01(ridge), 3f)) * Mathf.Clamp01(Coast[i] / 9f) + 0.02f;
                Height[i] = 0.01f * (float)random.NextDouble() + 0.002f * Coast[i];
            }
            const float cut = 0.09f;
            for (int pass = 0; pass < 32; pass++)
            {
                Flood(even);
                // From the sea up, so that what each point drains to is already in place
                foreach (int i in lastOrder)
                {
                    int to = Down[i];
                    float f = cut * Mathf.Sqrt(Flow[i]) / Vector2.Distance(Web.At[i], Web.At[to]) * 1f;
                    Height[i] = (Height[i] + 0.1f * rise[i] + f * (Land[to] ? Height[to] : 0f)) / (1f + f);
                }
                if (pass % 4 == 3) yield return null;
            }
            // Loose ground slides: no needle of a single point
            for (int pass = 0; pass < 2; pass++)
            {
                var soft = (float[])Height.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (!Land[i]) continue;
                    float sum = 0f; int c = 0;
                    for (int k = 0; k < 6; k++) { int j = Web.Near(i, k); if (j >= 0) { sum += Land[j] ? Height[j] : 0f; c++; } }
                    soft[i] = Mathf.Lerp(Height[i], sum / c, 0.3f);
                }
                Array.Copy(soft, Height, n);
            }
            float top = 0f;
            for (int i = 0; i < n; i++) { if (!Land[i]) Height[i] = 0f; top = Mathf.Max(top, Height[i]); }
            for (int i = 0; i < n; i++) Height[i] /= top;
        }

        /// <summary> Air takes water from the sea and lets it go as it climbs: behind the mountains it arrives dry </summary>
        void Weather()
        {
            int n = Web.Count;
            float a = Settings.Wind * Mathf.Deg2Rad;
            var wind = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var order = new int[n]; var along = new float[n]; var wet = new float[n];
            for (int i = 0; i < n; i++) { order[i] = i; along[i] = Vector2.Dot(Web.At[i], wind); }
            Array.Sort(along, order);
            foreach (int i in order)
            {
                float air = 0f, from = 0f, all = 0f;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0) continue;
                    float w = Mathf.Max(0f, Vector2.Dot(Web.At[i] - Web.At[j], wind));
                    air += wet[j] * w; from += Height[j] * w; all += w;
                }
                if (all > 0f) { air /= all; from /= all; } else { air = 0.8f; from = Height[i]; }
                if (!Land[i]) { wet[i] = Mathf.Min(1f, air + 0.05f * (1f - air) * Web.Step); continue; }
                float falls = air * Mathf.Clamp01((0.012f + 0.9f * Mathf.Max(0f, Height[i] - from)) * Web.Step + 0.03f * Height[i]);
                Rain[i] = falls; wet[i] = air - falls + 0.0025f;
            }
            for (int pass = 0; pass < 5; pass++)
            {
                var soft = (float[])Rain.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (!Land[i]) continue;
                    float sum = Rain[i]; int c = 1;
                    for (int k = 0; k < 6; k++) { int j = Web.Near(i, k); if (j >= 0 && Land[j]) { sum += Rain[j]; c++; } }
                    soft[i] = sum / c;
                }
                Array.Copy(soft, Rain, n);
            }
            double total = 0; int count = 0;
            for (int i = 0; i < n; i++) if (Land[i]) { total += Rain[i]; count++; }
            for (int i = 0; i < n; i++) Rain[i] = Land[i] ? Rain[i] / (float)(total / count) : 0f; // 1: the average
        }

        void FindRivers()
        {
            int n = Web.Count;
            RiverFrom = 55f / (Web.Step * Web.Step);
            // At each meeting the one that brings more water keeps the name
            var main = new int[n];
            for (int i = 0; i < n; i++) main[i] = -1;
            foreach (int i in lastOrder)
            {
                if (Flow[i] < RiverFrom) continue;
                int to = Down[i];
                if (main[to] < 0 || Flow[i] > Flow[main[to]]) main[to] = i;
            }
            foreach (int i in lastOrder)
            {
                if (Flow[i] < RiverFrom || Land[Down[i]] && main[Down[i]] == i) continue;
                var river = new River();
                river.Nodes.Add(Down[i]);
                for (int at = i; at >= 0; at = main[at]) { river.Nodes.Add(at); if (main[at] == at) break; }
                river.Nodes.Reverse(); // from its source to the sea, or to the river it joins
                for (int k = 1; k < river.Nodes.Count; k++) river.Length += Vector2.Distance(Web.At[river.Nodes[k - 1]], Web.At[river.Nodes[k]]);
                if (river.Nodes.Count > 3) Rivers.Add(river);
            }
            Rivers.Sort((a, b) => b.Length.CompareTo(a.Length));
        }

        public bool Wet(int i) => Land[i] && Flow[i] >= RiverFrom;

        // ───────────────────────────── People ─────────────────────────────

        /// <summary> How steep the ground is here, by the highest and lowest of its neighbours </summary>
        public float Steep(int i)
        {
            float lo = Height[i], hi = lo;
            for (int k = 0; k < 6; k++) { int j = Web.Near(i, k); if (j >= 0) { lo = Mathf.Min(lo, Height[j]); hi = Mathf.Max(hi, Height[j]); } }
            return (hi - lo) / Web.Step;
        }

        void Settle()
        {
            int n = Web.Count;
            var good = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (!Land[i]) continue;
                float g = 0.5f * Mathf.Min(1.6f, Rain[i]) + 0.9f * Mathf.Min(2.2f, Mathf.Sqrt(Flow[i] / RiverFrom) * 0.6f);
                bool shore = Coast[i] < 1.3f * Web.Step;
                if (shore) g += 0.3f + (Wet(i) ? 0.9f : 0f); // a harbour, better in the mouth of a river
                int meets = 0;
                for (int k = 0; k < 6; k++) { int j = Web.Near(i, k); if (j >= 0 && Down[j] == i && Wet(j)) meets++; }
                if (meets > 1) g += 0.6f;
                good[i] = g - 9f * Steep(i) - 1.1f * Height[i] + 0.35f * (float)random.NextDouble();
            }
            float apart = Mathf.Sqrt(Settings.Land * Web.Wide * Web.High / Mathf.Max(1, Settings.Towns)) * 0.62f;
            for (int t = 0; t < Settings.Towns; t++)
            {
                int best = -1;
                for (int i = 0; i < n; i++) if (Land[i] && good[i] > -50f && (best < 0 || good[i] > good[best])) best = i;
                if (best < 0) break;
                var town = new Town { Node = best, At = Web.At[best], Port = Coast[best] < 1.3f * Web.Step, People = Mathf.Round(620f / Mathf.Pow(t + 1.6f, 0.95f)) * 100f };
                Towns.Add(town);
                for (int i = 0; i < n; i++)
                {
                    float d = Vector2.Distance(Web.At[i], town.At);
                    if (d < apart) good[i] = -100f; else good[i] -= 0.9f * Mathf.Exp(-(d - apart) / apart);
                }
            }
        }

        /// <summary> What it costs to go from one point to the next, in days on foot </summary>
        public float Cost(int i, int j)
        {
            float d = Vector2.Distance(Web.At[i], Web.At[j]);
            if (!Land[i] || !Land[j]) return d * 0.08f + (Land[i] != Land[j] ? 1f : 0f);
            float c = d * 0.2f * (1f + 14f * Mathf.Abs(Height[i] - Height[j]) / d + 1.2f * Height[i]);
            if (Wet(i) != Wet(j) && Wet(j)) c += 0.15f; // down to the ford
            return c;
        }

        /// <summary> From each capital outwards. A border falls where two of them would take as long to arrive: often a range or a strait </summary>
        void Divide()
        {
            int n = Web.Count, realms = Mathf.Min(Settings.Realms, Towns.Count);
            var capitals = new List<int>();
            while (capitals.Count < realms)
            {
                int best = -1; float most = float.MinValue;
                for (int t = 0; t < Towns.Count; t++)
                {
                    float far = 80f;
                    foreach (int c in capitals) far = Mathf.Min(far, Vector2.Distance(Towns[c].At, Towns[t].At));
                    float score = Mathf.Min(far, 50f) * (1.2f - 0.5f * t / Towns.Count);
                    if (!capitals.Contains(t) && score > most) { most = score; best = t; }
                }
                capitals.Add(best);
                Towns[best].Capital = true;
            }
            var cost = new float[n];
            for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; Realm[i] = -1; }
            heap.Clear();
            for (int k = 0; k < realms; k++) { int i = Towns[capitals[k]].Node; cost[i] = 0f; Realm[i] = k; heap.Push(0f, i); }
            while (heap.Count > 0)
            {
                var (c, i) = heap.Pop();
                if (c > cost[i]) continue;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0) continue;
                    float to = c + Cost(i, j) + (Land[j] ? 0f : 0.2f) + (Wet(j) && !Wet(i) ? 0.7f : 0f);
                    if (to < cost[j]) { cost[j] = to; Realm[j] = Realm[i]; heap.Push(to, j); }
                }
            }
            foreach (var t in Towns) t.Realm = Realm[t.Node];
        }

        void Name()
        {
            var used = new HashSet<string>();
            int family = random.Next(6);
            var tongues = new Tongue[Mathf.Max(1, RealmNames.Length)];
            for (int k = 0; k < tongues.Length; k++) { tongues[k] = new Tongue(random, family + k, used); if (k < RealmNames.Length) RealmNames[k] = tongues[k].Land(); }
            foreach (var t in Towns) t.Name = tongues[t.Realm].Town();
            for (int i = 0; i < Rivers.Count && i < 9; i++) if (Rivers[i].Length > 14f) Rivers[i].Name = tongues[Realm[Rivers[i].Nodes[Rivers[i].Nodes.Count / 2]]].River();
            SeaName = tongues[0].Land();
        }

        // ───────────────────────────── Ways ─────────────────────────────

        float[] reach; int[] came;

        /// <summary> The quickest way, over land or by sea. Where there is a road already it costs less, so roads join </summary>
        List<int> Way(int from, int to, bool sea, bool[] paved, out float days)
        {
            int n = Web.Count;
            reach ??= new float[n]; came ??= new int[n];
            for (int i = 0; i < n; i++) reach[i] = float.MaxValue;
            heap.Clear();
            reach[from] = 0f; came[from] = -1;
            heap.Push(0f, from);
            Vector2 goal = Web.At[to];
            float least = sea ? 0.08f : 0.2f * 0.35f;
            while (heap.Count > 0)
            {
                int i = heap.Pop().item;
                if (i == to) break;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0 || (sea ? Land[j] && j != to : !Land[j])) continue;
                    float c = Cost(i, j);
                    if (!sea && paved != null && paved[i] && paved[j]) c *= 0.35f;
                    // Not along the rocks
                    if (sea) c = Vector2.Distance(Web.At[i], Web.At[j]) * (0.08f + 0.05f * Mathf.Clamp01(1f + Coast[j] / 3f));
                    float d = reach[i] + c;
                    if (d >= reach[j]) continue;
                    reach[j] = d; came[j] = i;
                    heap.Push(d + Vector2.Distance(Web.At[j], goal) * least, j);
                }
            }
            days = reach[to];
            if (days == float.MaxValue) return null;
            var way = new List<int>();
            for (int i = to; i >= 0; i = came[i]) way.Add(i);
            way.Reverse();
            return way;
        }

        void Connect()
        {
            int n = Web.Count, m = Towns.Count;
            var paved = new bool[n];
            var group = new int[m];
            for (int i = 0; i < m; i++) group[i] = i;
            int Find(int i) => group[i] == i ? i : group[i] = Find(group[i]);
            // A road where no other town is a better stop on the way
            var pairs = new List<(float d, int a, int b)>();
            for (int a = 0; a < m; a++)
                for (int b = a + 1; b < m; b++)
                {
                    float d = Vector2.Distance(Towns[a].At, Towns[b].At);
                    bool free = true;
                    for (int c = 0; c < m && free; c++)
                        if (c != a && c != b && Mathf.Max(Vector2.Distance(Towns[a].At, Towns[c].At), Vector2.Distance(Towns[b].At, Towns[c].At)) < d * 0.94f) free = false;
                    if (free) pairs.Add((d, a, b));
                }
            pairs.Sort();
            foreach (var (d, a, b) in pairs)
            {
                var way = Way(Towns[a].Node, Towns[b].Node, false, paved, out float days);
                if (way == null || days > d * 0.2f * 3.2f) continue;
                foreach (int i in way) paved[i] = true;
                Roads.Add(new Road { From = a, To = b, Nodes = way, Days = Days(way) });
                group[Find(a)] = Find(b);
            }
            // What the roads leave apart is joined by land if there is any way, and if not by sea, from the nearest harbours
            while (true)
            {
                (float d, int a, int b) best = (float.MaxValue, -1, -1);
                for (int a = 0; a < m; a++)
                    for (int b = a + 1; b < m; b++)
                    {
                        if (Find(a) == Find(b)) continue;
                        float d = Vector2.Distance(Towns[a].At, Towns[b].At) + (Towns[a].Port ? 0f : 500f) + (Towns[b].Port ? 0f : 500f);
                        if (d < best.d) best = (d, a, b);
                    }
                if (best.a < 0) break;
                bool ports = Towns[best.a].Port && Towns[best.b].Port;
                var way = ports ? Way(Towns[best.a].Node, Towns[best.b].Node, true, null, out _) : null;
                bool sea = way != null;
                way ??= Way(Towns[best.a].Node, Towns[best.b].Node, false, paved, out _) ?? Ferry(best.a, best.b);
                Roads.Add(new Road { From = best.a, To = best.b, Nodes = way, Sea = sea, Days = Days(way) });
                group[Find(best.a)] = Find(best.b);
            }
        }

        /// <summary> A town inland of an island: down to the beach and over </summary>
        List<int> Ferry(int a, int b)
        {
            var saved = (bool[])Land.Clone();
            for (int i = 0; i < Land.Length; i++) Land[i] = true;
            var way = Way(Towns[a].Node, Towns[b].Node, false, null, out _);
            Array.Copy(saved, Land, Land.Length);
            return way;
        }

        float Days(List<int> way) { float d = 0f; for (int k = 1; k < way.Count; k++) d += Cost(way[k - 1], way[k]); return d; }

        /// <summary> The quickest journey between two towns by the roads and the sea lanes there are. Null if there is none </summary>
        public List<Road> Journey(int from, int to, out float days)
        {
            var best = new float[Towns.Count]; var by = new Road[Towns.Count]; var done = new bool[Towns.Count];
            for (int i = 0; i < best.Length; i++) best[i] = float.MaxValue;
            best[from] = 0f;
            for (int k = 0; k < best.Length; k++)
            {
                int at = -1;
                for (int i = 0; i < best.Length; i++) if (!done[i] && best[i] < float.MaxValue && (at < 0 || best[i] < best[at])) at = i;
                if (at < 0) break;
                done[at] = true;
                foreach (var r in Roads)
                {
                    int next = r.From == at ? r.To : r.To == at ? r.From : -1;
                    if (next >= 0 && best[at] + r.Days < best[next]) { best[next] = best[at] + r.Days; by[next] = r; }
                }
            }
            days = best[to];
            if (days == float.MaxValue) return null;
            var way = new List<Road>();
            for (int at = to; at != from;) { var r = by[at]; way.Add(r); at = r.From == at ? r.To : r.From; }
            way.Reverse();
            return way;
        }
    }
}
