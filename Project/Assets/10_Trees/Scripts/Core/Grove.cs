// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Trees
{
    public enum Crown { Round, Cone, Umbrella, Weeping, Heart }

    [Serializable]
    public struct GroveSettings : IEquatable<GroveSettings>
    {
        public int Seed, Trees;
        public Crown Crown;
        /// <summary> Metres </summary>
        public float Height, Spread;
        /// <summary> Points of light in the crown of each tree </summary>
        public int Points;
        /// <summary> From how far a branch feels a point, and how close it has to get to use it up. In metres </summary>
        public float Influence, Reach;
        /// <summary> Pull up (positive) or down on every new twig </summary>
        public float Rise;

        public const float Step = 0.17f;

        public static GroveSettings Default => new GroveSettings { Seed = 4, Trees = 1, Crown = Crown.Round, Height = 10, Spread = 4.2f, Points = 4200, Influence = 1.6f, Reach = 0.36f, Rise = 0.1f };

        public bool Equals(GroveSettings o) => Seed == o.Seed && Trees == o.Trees && Crown == o.Crown && Height == o.Height && Spread == o.Spread
            && Points == o.Points && Influence == o.Influence && Reach == o.Reach && Rise == o.Rise;
    }

    /// <summary>
    ///     Trees grown by space colonisation: the crown is filled with points of light, each point pulls the nearest twig, and
    ///     it is used up when a twig arrives. Trees that grow together share the points, so they compete for them.
    /// </summary>
    public sealed class Grove
    {
        public readonly GroveSettings Settings;
        public readonly List<Vector3> Nodes = new List<Vector3>();
        /// <summary> The node each one grew from, always an earlier one; -1 for the foot of a tree </summary>
        public readonly List<int> Parents = new List<int>();
        /// <summary> Round in which each node grew, and its tree </summary>
        public readonly List<int> Born = new List<int>(), Tree = new List<int>();
        public readonly Vector3[] Light;
        /// <summary> Round in which each point was used up, or int.MaxValue </summary>
        public readonly int[] Used;
        public readonly Vector2[] Feet;
        public int Rounds { get; private set; }

        public float[] Radii { get; private set; }
        /// <summary> The thickest child of each node, which continues its branch, or -1 </summary>
        public int[] Main { get; private set; }
        /// <summary> Strahler number: 1 at the tips, and one more where two equal branches meet </summary>
        public int[] Order { get; private set; }

        const float Tip = 0.019f, Pipe = 2.35f;
        const int MostNodes = 60000, MostRounds = 400;

        public Grove(GroveSettings settings)
        {
            Settings = settings;
            var random = new System.Random(settings.Seed);
            Feet = Place(random);
            var light = new List<Vector3>();
            foreach (var foot in Feet) Fill(foot, 0.85f + (float)random.NextDouble() * 0.3f, random, light);
            Light = light.ToArray();
            Used = new int[Light.Length];
            for (int i = 0; i < Used.Length; i++) Used[i] = int.MaxValue;
            Grow();
            Smooth();
            Thicken();
        }

        Vector2[] Place(System.Random random)
        {
            var feet = new Vector2[Settings.Trees];
            if (feet.Length == 1) return feet;
            // Closer than two crowns, so that they have to share
            float apart = Settings.Spread * 1.45f, wide = apart * Mathf.Sqrt(feet.Length) * 0.62f;
            for (int i = 0, tries = 0; i < feet.Length; tries++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)random.NextDouble()) * wide;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                bool free = true;
                for (int k = 0; k < i; k++) free &= Vector2.Distance(p, feet[k]) > apart;
                if (free) feet[i++] = p;
                else if (tries % 50 == 49) { apart *= 0.95f; wide *= 1.03f; }
            }
            return feet;
        }

        void Fill(Vector2 foot, float size, System.Random random, List<Vector3> light)
        {
            float height = Settings.Height * size, spread = Settings.Spread * size;
            for (int made = 0, tries = 0; made < Settings.Points && tries < Settings.Points * 60; tries++)
            {
                float x = (float)random.NextDouble() * 2 - 1, y = (float)random.NextDouble(), z = (float)random.NextDouble() * 2 - 1;
                float rim = Rim(Settings.Crown, x, y, z);
                // More light on the outside than in the shade within
                if (rim > 1 || random.NextDouble() > 0.3f + 0.7f * rim * rim) continue;
                float low = Settings.Crown == Crown.Umbrella ? 0.62f : Settings.Crown == Crown.Weeping ? 0.12f : Settings.Crown == Crown.Cone ? 0.14f : 0.26f;
                light.Add(new Vector3(foot.x + x * spread, height * Mathf.Lerp(low, 1, y), foot.y + z * spread));
                made++;
            }
        }

        /// <summary> 0 in the middle of the crown, 1 on its surface and more outside. y goes from 0 at the bottom to 1 at the top </summary>
        public static float Rim(Crown crown, float x, float y, float z)
        {
            float side = Mathf.Sqrt(x * x + z * z), v = y * 2 - 1;
            switch (crown)
            {
                case Crown.Cone: return side / Mathf.Max(0.02f, 0.72f * (1 - y));
                case Crown.Umbrella: return Mathf.Sqrt(side * side + (v < 0 ? v * v * 2.2f : v * v));
                case Crown.Weeping:
                    // A dome, and a curtain that hangs from its edge
                    float dome = y > 0.55f ? Mathf.Sqrt(side * side + (y - 0.55f) * (y - 0.55f) / 0.2f) : side;
                    return y < 0.55f && side < 0.62f ? 2 : dome;
                case Crown.Heart:
                    float hx = x * 1.2f, hy = v * 1.2f + 0.08f, hz = z * 2.1f, a = hx * hx + hz * hz * 1.2f + hy * hy - 1;
                    return a * a * a - hx * hx * hy * hy * hy - hz * hz * hy * hy * hy * 0.1f < 0 ? Mathf.Clamp01(1 + a) : 2;
                default: return Mathf.Sqrt(side * side + v * v);
            }
        }

        // ------------------------------------------------------------------ growing

        void Add(Vector3 position, int parent, int tree)
        {
            Nodes.Add(position); Parents.Add(parent); Born.Add(Rounds); Tree.Add(tree);
        }

        void Grow()
        {
            // The points in a grid as wide as the influence, so a new twig only looks at the ones around it
            float cell = Settings.Influence;
            var grid = new Dictionary<(int, int, int), List<int>>();
            (int, int, int) CellOf(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
            for (int i = 0; i < Light.Length; i++)
            {
                var key = CellOf(Light[i]);
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                list.Add(i);
            }
            var nearest = new int[Light.Length];
            var distance = new float[Light.Length];
            for (int i = 0; i < Light.Length; i++) { nearest[i] = -1; distance[i] = Settings.Influence * Settings.Influence; }

            void Notice(int node)
            {
                var p = Nodes[node];
                var (cx, cy, cz) = CellOf(p);
                for (int z = cz - 1; z <= cz + 1; z++) for (int y = cy - 1; y <= cy + 1; y++) for (int x = cx - 1; x <= cx + 1; x++)
                {
                    if (!grid.TryGetValue((x, y, z), out var list)) continue;
                    for (int k = list.Count - 1; k >= 0; k--)
                    {
                        int i = list[k];
                        float d = (Light[i] - p).sqrMagnitude;
                        if (d >= distance[i]) continue;
                        distance[i] = d; nearest[i] = node;
                        if (d >= Settings.Reach * Settings.Reach) continue;
                        Used[i] = Rounds;
                        list[k] = list[list.Count - 1];
                        list.RemoveAt(list.Count - 1);
                    }
                }
            }

            for (int t = 0; t < Feet.Length; t++) { Add(new Vector3(Feet[t].x, 0, Feet[t].y), -1, t); Notice(t); }
            var pull = new Dictionary<int, Vector3>();
            var children = new Dictionary<int, List<int>>();
            var trunk = new int[Feet.Length];
            for (int t = 0; t < trunk.Length; t++) trunk[t] = t;
            while (Rounds < MostRounds && Nodes.Count < MostNodes)
            {
                pull.Clear();
                for (int i = 0; i < Light.Length; i++)
                {
                    if (Used[i] != int.MaxValue || nearest[i] < 0) continue;
                    pull.TryGetValue(nearest[i], out var sum);
                    pull[nearest[i]] = sum + (Light[i] - Nodes[nearest[i]]).normalized;
                }
                Rounds++;
                int before = Nodes.Count;
                foreach (var pair in pull)
                {
                    int node = pair.Key;
                    if (trunk[Tree[node]] == node) trunk[Tree[node]] = -1; // it has found light: no longer a bare trunk
                    var way = pair.Value.normalized + Vector3.up * Settings.Rise;
                    if (way.sqrMagnitude < 1e-4f) continue;
                    var to = Nodes[node] + way.normalized * GroveSettings.Step;
                    // Two points on opposite sides pull for ever towards the same place: once is enough
                    if (!children.TryGetValue(node, out var born)) children[node] = born = new List<int>();
                    bool again = false;
                    foreach (int child in born) again |= (Nodes[child] - to).sqrMagnitude < GroveSettings.Step * GroveSettings.Step * 0.02f;
                    if (again) continue;
                    born.Add(Nodes.Count);
                    Add(to, node, Tree[node]);
                }
                for (int t = 0; t < trunk.Length; t++)
                {
                    if (trunk[t] < 0 || Nodes[trunk[t]].y > Settings.Height) continue;
                    var p = Nodes[trunk[t]];
                    // Nearly straight up until it sees light
                    float a = t * 2.4f + p.y * 0.9f;
                    Add(p + new Vector3(Mathf.Cos(a) * 0.09f, 1, Mathf.Sin(a) * 0.09f).normalized * GroveSettings.Step, trunk[t], t);
                    trunk[t] = Nodes.Count - 1;
                }
                if (Nodes.Count == before) break;
                for (int i = before; i < Nodes.Count; i++) Notice(i);
            }
        }

        // ------------------------------------------------------------------ from a skeleton to branches

        /// <summary> Each node moves towards the middle of its neighbours, so branches curve instead of zigzagging </summary>
        void Smooth()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var sum = new Vector3[Nodes.Count];
                var count = new int[Nodes.Count];
                for (int i = 0; i < Nodes.Count; i++)
                {
                    int p = Parents[i];
                    if (p < 0) continue;
                    sum[i] += Nodes[p]; count[i]++;
                    sum[p] += Nodes[i]; count[p]++;
                }
                for (int i = 0; i < Nodes.Count; i++)
                    if (Parents[i] >= 0 && count[i] > 1) Nodes[i] = Nodes[i] * 0.5f + sum[i] / count[i] * 0.5f;
            }
        }

        /// <summary>
        ///     The pipe model: a branch carries the water of everything above it, so its radius to the power of 2.35 is the sum
        ///     of those of its children
        /// </summary>
        void Thicken()
        {
            int n = Nodes.Count;
            var power = new float[n];
            Radii = new float[n]; Main = new int[n]; Order = new int[n];
            var highest = new int[n]; var twice = new bool[n];
            for (int i = 0; i < n; i++) Main[i] = -1;
            for (int i = n - 1; i >= 0; i--)
            {
                if (power[i] == 0) power[i] = Mathf.Pow(Tip, Pipe);
                Radii[i] = Mathf.Pow(power[i], 1 / Pipe);
                Order[i] = highest[i] == 0 ? 1 : highest[i] + (twice[i] ? 1 : 0);
                int p = Parents[i];
                if (p < 0) continue;
                power[p] += power[i];
                if (Main[p] < 0 || Radii[i] > Radii[Main[p]]) Main[p] = i;
                if (Order[i] > highest[p]) { highest[p] = Order[i]; twice[p] = false; }
                else if (Order[i] == highest[p]) twice[p] = true;
            }
        }

        /// <summary> Branches of each Strahler order, from 1. In real trees each order has three to five times more than the next </summary>
        public int[] Branches()
        {
            int most = 0;
            foreach (int o in Order) most = Mathf.Max(most, o);
            var count = new int[most + 1];
            for (int i = 0; i < Nodes.Count; i++) if (Parents[i] < 0 || Order[Parents[i]] != Order[i]) count[Order[i]]++;
            return count;
        }

        /// <summary> Average of how many times more branches each order has than the one above </summary>
        public float Bifurcation()
        {
            var count = Branches();
            double sum = 0; int n = 0;
            for (int o = 1; o + 1 < count.Length; o++) if (count[o + 1] > 0) { sum += Math.Log((double)count[o] / count[o + 1]); n++; }
            return n == 0 ? 0 : (float)Math.Exp(sum / n);
        }

        public float ShareUsed()
        {
            int used = 0;
            foreach (int u in Used) if (u != int.MaxValue) used++;
            return used / (float)Mathf.Max(1, Used.Length);
        }
    }
}
