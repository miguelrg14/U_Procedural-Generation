// Miguel Rodríguez Gallego
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProcGen.Atlas;

namespace ProcGen.Chronicle
{
    public enum Ore { None, Iron, Silver, Gold, Salt }

    /// <summary> A piece of country that somebody can hold: it has room for one town </summary>
    public sealed class District
    {
        public int Id, Node, Seat, Points, Room;
        public float Fertility;
        public bool Coast, River, High, Timber, Volcano;
        public Ore Ore;
        public readonly List<int> Near = new List<int>(), OverSea = new List<int>();
    }

    /// <summary>
    ///     The ground of a history: the land, rivers and rain of the atlas, cut into districts whose edges follow the hard
    ///     ground, each with what it can feed and what it hides
    /// </summary>
    public sealed class Land
    {
        public readonly World World;
        public Web Web => World.Web;
        public readonly List<District> Districts = new List<District>();
        public int[] Of;
        readonly System.Random random;
        readonly Heap heap = new Heap();
        float[] reach; int[] came;

        public Land(int seed, bool later = false)
        {
            var settings = AtlasSettings.Default;
            settings.Seed = seed; settings.Land = 0.46f; settings.Towns = 6; settings.Realms = 1;
            World = new World(settings, 1f, true);
            random = new System.Random(seed * 7919 + 1);
            if (later) return;
            var making = Make();
            while (making.MoveNext()) { }
        }

        public IEnumerator Make()
        {
            var world = World.Make();
            while (world.MoveNext()) yield return null;
            Cut(); yield return null;
            Weigh(); yield return null;
        }

        void Cut()
        {
            int n = Web.Count;
            Of = new int[n];
            for (int i = 0; i < n; i++) Of[i] = -1;
            // Seats far enough apart, in the order chance gives
            var order = new List<int>();
            for (int i = 0; i < n; i++) if (World.Land[i]) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            var seats = new List<int>();
            foreach (int i in order)
            {
                if (seats.Count >= 120) break;
                if (World.Coast[i] < 1f) continue;
                bool free = true;
                foreach (int s in seats) if ((Web.At[s] - Web.At[i]).sqrMagnitude < 49f) { free = false; break; }
                if (free) seats.Add(i);
            }
            var cost = new float[n];
            for (int i = 0; i < n; i++) cost[i] = float.MaxValue;
            heap.Clear();
            void Seat(int i) { cost[i] = 0f; Of[i] = Districts.Count; Districts.Add(new District { Id = Districts.Count, Node = i }); heap.Push(0f, i); }
            void Grow()
            {
                while (heap.Count > 0)
                {
                    var (c, i) = heap.Pop();
                    if (c > cost[i]) continue;
                    for (int k = 0; k < 6; k++)
                    {
                        int j = Web.Near(i, k);
                        if (j < 0 || !World.Land[j]) continue;
                        float to = c + World.Cost(i, j) + (World.Wet(j) != World.Wet(i) ? 0.3f : 0f);
                        if (to < cost[j]) { cost[j] = to; Of[j] = Of[i]; heap.Push(to, j); }
                    }
                }
            }
            foreach (int s in seats) Seat(s);
            Grow();
            // Islands that no seat fell on
            foreach (int i in order) if (Of[i] < 0 && Districts.Count < 250) { Seat(i); Grow(); }
            foreach (int i in order) if (Of[i] >= 0) Districts[Of[i]].Points++;
            for (int i = 0; i < n; i++)
            {
                if (Of[i] < 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0 || Of[j] < 0 || Of[j] == Of[i]) continue;
                    var a = Districts[Of[i]]; var b = Districts[Of[j]];
                    if (!a.Near.Contains(b.Id)) { a.Near.Add(b.Id); b.Near.Add(a.Id); }
                }
            }
        }

        /// <summary> Where the town of each district goes, how many it can feed and what there is to dig </summary>
        void Weigh()
        {
            var w = World;
            foreach (var d in Districts) { d.Seat = d.Node; d.Timber = false; }
            var rain = new float[Districts.Count]; var high = new float[Districts.Count];
            var best = new float[Districts.Count];
            for (int i = 0; i < best.Length; i++) best[i] = float.MinValue;
            for (int i = 0; i < Web.Count; i++)
            {
                if (Of[i] < 0) continue;
                var d = Districts[Of[i]];
                rain[d.Id] += w.Rain[i]; high[d.Id] += w.Height[i];
                bool shore = w.Coast[i] < 1.3f;
                if (shore) d.Coast = true;
                if (w.Wet(i)) d.River = true;
                float good = (shore ? 0.7f : 0f) + (w.Wet(i) ? 1f : 0f) + (shore && w.Wet(i) ? 0.8f : 0f) - 6f * w.Steep(i) - w.Height[i]
                    - 0.04f * Vector2.Distance(Web.At[i], Web.At[d.Node]);
                if (good > best[d.Id]) { best[d.Id] = good; d.Seat = i; }
            }
            foreach (var d in Districts)
            {
                float wet = rain[d.Id] / Mathf.Max(1, d.Points), up = high[d.Id] / Mathf.Max(1, d.Points);
                d.High = up > 0.34f;
                d.Timber = wet > 1f && !d.High;
                d.Fertility = Mathf.Clamp(0.25f + 0.45f * Mathf.Min(1.6f, wet) + (d.River ? 0.45f : 0f) - 1.1f * up, 0.1f, 1.4f);
                d.Room = 400 + Mathf.RoundToInt(d.Fertility * Mathf.Min(70, d.Points) * 55f) + (d.Coast ? 700 : 0);
                double r = random.NextDouble();
                d.Ore = d.High ? (r < 0.3 ? Ore.Iron : r < 0.45 ? Ore.Silver : r < 0.52 ? Ore.Gold : Ore.None)
                    : d.Coast && wet < 0.9f && r < 0.25 ? Ore.Salt : r < 0.05 ? Ore.Iron : Ore.None;
                foreach (var o in Districts)
                    if (o != d && d.Coast && o.Coast && !d.Near.Contains(o.Id) && Vector2.Distance(Web.At[d.Seat], Web.At[o.Seat]) < 30f) d.OverSea.Add(o.Id);
            }
            // Two or three mountains that are not asleep
            var tall = new List<District>();
            foreach (var d in Districts) if (d.High) tall.Add(d);
            for (int k = 0; k < 3 && tall.Count > 0; k++) { int i = random.Next(tall.Count); tall[i].Volcano = true; tall.RemoveAt(i); }
        }

        /// <summary> The way a road or a ship would take between two points </summary>
        public List<int> Way(int from, int to, bool sea)
        {
            int n = Web.Count;
            reach ??= new float[n]; came ??= new int[n];
            for (int i = 0; i < n; i++) reach[i] = float.MaxValue;
            heap.Clear();
            reach[from] = 0f; came[from] = -1; heap.Push(0f, from);
            Vector2 goal = Web.At[to];
            while (heap.Count > 0)
            {
                int i = heap.Pop().item;
                if (i == to) break;
                for (int k = 0; k < 6; k++)
                {
                    int j = Web.Near(i, k);
                    if (j < 0 || (sea ? World.Land[j] && j != to : !World.Land[j] && j != to)) continue;
                    float d = reach[i] + (sea ? Vector2.Distance(Web.At[i], Web.At[j]) * (0.08f + 0.05f * Mathf.Clamp01(1f + World.Coast[j] / 3f)) : World.Cost(i, j));
                    if (d >= reach[j]) continue;
                    reach[j] = d; came[j] = i;
                    heap.Push(d + Vector2.Distance(Web.At[j], goal) * 0.07f, j);
                }
            }
            if (reach[to] == float.MaxValue) return null;
            var way = new List<int>();
            for (int i = to; i >= 0; i = came[i]) way.Add(i);
            way.Reverse();
            return way;
        }
    }
}
