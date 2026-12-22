// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Atlas
{
    public enum Tint { Ink, Realms, Height, Rain }

    /// <summary> Draws a world as somebody with a pen would, in the order they would: coast, water, hills, woods, roads and names </summary>
    public sealed class Chart
    {
        public struct Label { public string Text; public Vector2 At; public float Angle, Size, Half; public Town Town; }

        static readonly Color Paper = new Color(0.93f, 0.87f, 0.73f), Ink = new Color(0.2f, 0.13f, 0.08f), Sea = new Color(0.8f, 0.8f, 0.7f), Blue = new Color(0.24f, 0.37f, 0.44f), Red = new Color(0.6f, 0.15f, 0.1f);
        public static readonly Color[] Dyes = { new Color(0.79f, 0.33f, 0.24f), new Color(0.28f, 0.5f, 0.58f), new Color(0.86f, 0.64f, 0.22f), new Color(0.42f, 0.56f, 0.3f), new Color(0.55f, 0.36f, 0.55f), new Color(0.45f, 0.4f, 0.34f), new Color(0.83f, 0.5f, 0.45f), new Color(0.35f, 0.42f, 0.66f) };

        public readonly Pen Ground = new Pen(), Lines = new Pen();
        public readonly List<Label> Labels = new List<Label>();
        /// <summary> Town names that did not fit anywhere without covering another </summary>
        public int LeftOut;
        public int Mountains, Woods;
        readonly World world;
        readonly Web web;
        readonly System.Random random;
        readonly List<(Vector2 at, float r)> taken = new List<(Vector2, float)>();
        readonly List<List<Vector2>> riverLines = new List<List<Vector2>>();

        /// <summary> Colours are given as they are seen, and stored as the screen wants them </summary>
        static Color C(Color c, float a = 1f) { c = c.linear; c.a = a; return c; }

        public Chart(World world, Tint tint)
        {
            this.world = world; web = world.Web;
            random = new System.Random(world.Settings.Seed * 31 + 5);
            PaintGround(tint);
            Names();
            CoastAndSea();
            RiversOf();
            Borders(tint);
            Roads();
            Relief();
            TownsOf();
            WriteNames();
            Frame();
        }

        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();

        // ───────────────────────────── Ground ─────────────────────────────

        Color Dye(int i, Tint tint)
        {
            float h = world.Height[i], rain = world.Rain[i];
            switch (tint)
            {
                case Tint.Realms: return Color.Lerp(Paper, Dyes[world.Realm[i] % Dyes.Length], 0.42f);
                case Tint.Height: return h < 0.35f ? Color.Lerp(new Color(0.55f, 0.66f, 0.4f), new Color(0.88f, 0.79f, 0.5f), h / 0.35f) : Color.Lerp(new Color(0.88f, 0.79f, 0.5f), new Color(0.58f, 0.36f, 0.24f), (h - 0.35f) / 0.65f);
                case Tint.Rain: return rain < 1f ? Color.Lerp(new Color(0.9f, 0.76f, 0.48f), new Color(0.72f, 0.76f, 0.5f), rain) : Color.Lerp(new Color(0.72f, 0.76f, 0.5f), new Color(0.22f, 0.46f, 0.5f), (rain - 1f) / 1.8f);
                default: return Color.Lerp(Paper, rain < 0.55f ? new Color(0.92f, 0.79f, 0.56f) : new Color(0.76f, 0.78f, 0.58f), Mathf.Clamp01(Mathf.Abs(rain - 0.6f) * 0.8f));
            }
        }

        void PaintGround(Tint tint)
        {
            const int w = 126, h = 100;
            const float edge = 7f;
            // Old paper: stained, and darker towards its edges
            float Stain(Vector2 p) => Mathf.PerlinNoise(p.x * 0.05f + 11f, p.y * 0.05f + 3f) * 0.6f + Mathf.PerlinNoise(p.x * 0.21f, p.y * 0.21f + 40f) * 0.4f;
            Color Old(Color c, Vector2 p)
            {
                float d = Mathf.Min(Mathf.Min(p.x + edge, Web.Wide + edge - p.x), Mathf.Min(p.y + edge, Web.High + edge - p.y));
                return c * (0.93f + 0.12f * Stain(p) - 0.3f * Mathf.Exp(-Mathf.Max(0f, d) * 0.55f));
            }
            int first = Ground.Points.Count;
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++)
                {
                    var p = new Vector2(Mathf.Lerp(-edge, Web.Wide + edge, i / (float)w), Mathf.Lerp(-edge, Web.High + edge, j / (float)h));
                    Ground.Points.Add(p); Ground.Colors.Add(C(Old(p.x < 0f || p.y < 0f || p.x > Web.Wide || p.y > Web.High ? Paper : Sea, p)));
                }
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) { int a = first + j * (w + 1) + i, b = a + w + 1; Ground.Triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var dye = new Color[web.Count];
            for (int i = 0; i < web.Count; i++) if (world.Land[i]) dye[i] = Old(Dye(i, tint), web.At[i]);
            // Dyes run into each other
            for (int pass = 0; pass < (tint == Tint.Realms ? 1 : 3); pass++)
            {
                var soft = (Color[])dye.Clone();
                for (int i = 0; i < web.Count; i++)
                {
                    if (!world.Land[i]) continue;
                    Color sum = dye[i]; int c = 1;
                    for (int k = 0; k < 6; k++) { int j = web.Near(i, k); if (j >= 0 && world.Land[j]) { sum += dye[j]; c++; } }
                    soft[i] = sum / c;
                }
                dye = soft;
            }
            // The land, cut along the coast inside the triangles it crosses
            var cut = new List<Vector2>(4); var cutDye = new List<Color>(4);
            foreach (var (a, b, c) in web.Triangles())
            {
                if (!world.Land[a] && !world.Land[b] && !world.Land[c]) continue;
                cut.Clear(); cutDye.Clear();
                Side(a, b); Side(b, c); Side(c, a);
                for (int k = 2; k < cut.Count; k++) Ground.Triangle(cut[0], cut[k - 1], cut[k], C(cutDye[0]), C(cutDye[k - 1]), C(cutDye[k]));
                void Side(int i, int j)
                {
                    if (world.Land[i]) { cut.Add(web.At[i]); cutDye.Add(dye[i]); }
                    if (world.Land[i] == world.Land[j]) return;
                    cut.Add(Vector2.Lerp(web.At[i], web.At[j], world.Shape[i] / (world.Shape[i] - world.Shape[j]))); cutDye.Add(dye[world.Land[i] ? i : j]);
                }
            }
        }

        // ───────────────────────────── Lines ─────────────────────────────

        void CoastAndSea()
        {
            foreach (var line in web.Contour(i => world.Shape[i], 0f)) Lines.Stroke(Web.Soften(line, 1), 0.3f, 0.3f, C(Ink));
            for (int k = 0; k < 4; k++)
            {
                float d = -0.75f - 0.85f * k - 0.16f * k * k;
                foreach (var line in web.Contour(i => world.Coast[i], d)) if (line.Count > 8) Lines.Stroke(Web.Soften(line, 2), 0.1f, 0.1f, C(Blue, 0.62f - 0.14f * k));
            }
        }

        void RiversOf()
        {
            foreach (var river in world.Rivers)
            {
                var line = new List<Vector2>();
                var nodes = river.Nodes;
                for (int k = 0; k < nodes.Count; k++)
                {
                    int i = nodes[k];
                    if (!world.Land[i] && k > 0) { int j = nodes[k - 1]; line.Add(Vector2.Lerp(web.At[j], web.At[i], world.Shape[j] / (world.Shape[j] - world.Shape[i]))); }
                    else line.Add(web.At[i]);
                }
                line = Web.Soften(line, 2);
                riverLines.Add(line);
                float much = world.Flow[nodes[nodes.Count - 2]] / world.RiverFrom;
                Lines.Stroke(line, 0.1f, Mathf.Min(0.75f, 0.2f + 0.085f * Mathf.Sqrt(much)), C(Blue));
            }
        }

        void Borders(Tint tint)
        {
            for (int r = 0; r < world.RealmNames.Length; r++)
            {
                int realm = r;
                foreach (var line in web.Contour(i => world.Realm[i] == realm ? 1f : 0f, 0.5f))
                {
                    var soft = Web.Soften(line, 2);
                    // Only over land, and each a little to its own side, as if each had drawn it
                    var part = new List<Vector2>();
                    for (int k = 0; k < soft.Count; k++)
                    {
                        Vector2 t = (soft[Mathf.Min(k + 1, soft.Count - 1)] - soft[Mathf.Max(0, k - 1)]).normalized;
                        bool land = world.Land[web.Nearest(soft[k])];
                        if (land) part.Add(soft[k] + new Vector2(-t.y, t.x) * 0.34f);
                        if ((!land || k == soft.Count - 1) && part.Count > 0)
                        {
                            if (part.Count > 3)
                            {
                                Lines.Stroke(part, 0.62f, 0.62f, C(Dyes[r % Dyes.Length], 0.55f));
                                Lines.Dashes(part, 0.9f, 0.55f, 0.13f, C(Ink, 0.45f));
                            }
                            part.Clear();
                        }
                    }
                }
            }
        }

        void Roads()
        {
            foreach (var road in world.Roads)
            {
                var line = new List<Vector2>();
                foreach (int i in road.Nodes) line.Add(web.At[i]);
                line = Web.Soften(line, 2);
                if (road.Sea) Lines.Dashes(line, 0.35f, 0.75f, 0.16f, C(Red, 0.75f));
                else Lines.Dashes(line, 0.85f, 0.45f, 0.16f, C(Red, 0.7f));
            }
        }

        // ───────────────────────────── Hills and woods ─────────────────────────────

        bool Free(Vector2 at, float r)
        {
            foreach (var (p, q) in taken) if ((p - at).sqrMagnitude < (r + q) * (r + q)) return false;
            return true;
        }

        void Relief()
        {
            // Those of the north first: the ones in front cover them
            var things = new List<(Vector2 at, float size, int kind)>();
            var order = new List<int>();
            for (int i = 0; i < web.Count; i++) if (world.Land[i] && world.Coast[i] > 1.1f) order.Add(i);
            order.Sort((a, b) => world.Height[b].CompareTo(world.Height[a]));
            var near = new Dictionary<(int, int), List<(Vector2 at, float r)>>();
            bool Room(Vector2 at, float r)
            {
                int x = Mathf.FloorToInt(at.x / 5f), y = Mathf.FloorToInt(at.y / 5f);
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    if (near.TryGetValue((x + i, y + j), out var list)) foreach (var (p, q) in list) if ((p - at).sqrMagnitude < (r + q) * (r + q)) return false;
                if (!near.TryGetValue((x, y), out var own)) near[(x, y)] = own = new List<(Vector2, float)>();
                own.Add((at, r));
                return true;
            }
            foreach (int i in order)
            {
                float h = world.Height[i];
                Vector2 p = web.At[i] + new Vector2(R(-0.3f, 0.3f), R(-0.3f, 0.3f));
                if (h > 0.3f)
                {
                    float size = Mathf.Lerp(1.5f, 3.3f, (h - 0.3f) / 0.6f);
                    if (Free(p, size * 0.45f) && Room(p, size * 0.46f)) { things.Add((p, size, 0)); Mountains++; }
                }
                else if (h > 0.19f) { if (Free(p, 0.7f) && Room(p, 0.95f)) things.Add((p, R(1f, 1.4f), 1)); }
            }
            foreach (int i in order)
            {
                float h = world.Height[i], rain = world.Rain[i];
                if (h > 0.33f || world.Wet(i)) continue;
                Vector2 p = web.At[i] + new Vector2(R(-0.35f, 0.35f), R(-0.35f, 0.35f));
                float cloud = Mathf.PerlinNoise(p.x * 0.09f + 60f, p.y * 0.09f + 20f);
                if (rain > 0.75f && cloud * 1.2f + rain * 0.35f > 1.0f) { if (Free(p, 0.55f) && Room(p, 0.42f)) { things.Add((p, R(0.8f, 1.15f), 2)); Woods++; } }
                else if (rain < 0.42f && cloud > 0.35f) { if (Free(p, 0.4f) && Room(p, 0.9f)) things.Add((p, 0.6f, 3)); }
            }
            things.Sort((a, b) => b.at.y.CompareTo(a.at.y));
            foreach (var (at, size, kind) in things)
                switch (kind)
                {
                    case 0: Mountain(at, size); break;
                    case 1: Hill(at, size); break;
                    case 2: Tree(at, size); break;
                    default: for (int k = 0; k < 3; k++) Lines.Disc(at + new Vector2(R(-0.7f, 0.7f), R(-0.4f, 0.4f)), 0.075f, C(Ink, 0.5f), 6); break;
                }
        }

        Color GroundAt(Vector2 p) => C(Color.Lerp(Paper, new Color(0.97f, 0.93f, 0.82f), 0.5f));

        void Mountain(Vector2 at, float size)
        {
            float w = size * R(0.5f, 0.6f), h = size * R(0.85f, 1.05f), lean = R(-0.12f, 0.12f) * size;
            Vector2 top = at + new Vector2(lean, h - size * 0.35f), left = at + new Vector2(-w, -size * 0.35f), right = at + new Vector2(w, -size * 0.35f);
            var a = Slope(left, top, size); var b = Slope(right, top, size);
            var face = new List<Vector2> { new Vector2(top.x, left.y) };
            face.AddRange(a); for (int i = b.Count - 2; i >= 0; i--) face.Add(b[i]);
            Lines.Fill(face, GroundAt(at));
            // The side away from the light, in shade and hatched down the slope
            var fall = Slope(at + new Vector2(lean * 0.3f + size * 0.06f, -size * 0.35f), top, size * 1.3f);
            for (int i = 0; i + 1 < b.Count; i++) Lines.Fill(new[] { fall[i], fall[i + 1], b[i + 1], b[i] }, C(Ink, 0.16f));
            int hatch = 3 + (int)(size * 1.7f);
            for (int k = 1; k <= hatch; k++)
            {
                float t = 1f - k / (hatch + 1f);
                Vector2 from = Vector2.Lerp(right, top, t);
                float run = (from.x - Mathf.Lerp(fall[0].x, top.x, t)) * R(0.5f, 0.85f);
                Lines.Stroke(new[] { from, from + new Vector2(-run, -run * 0.55f) }, 0.12f, 0.05f, C(Ink, 0.75f));
            }
            Lines.Stroke(fall, 0.07f, 0.05f, C(Ink, 0.6f));
            Lines.Stroke(a, 0.13f, 0.17f, C(Ink)); Lines.Stroke(b, 0.2f, 0.2f, C(Ink));
        }

        List<Vector2> Slope(Vector2 foot, Vector2 top, float size)
        {
            var line = new List<Vector2> { foot };
            for (int k = 1; k < 6; k++) line.Add(Vector2.Lerp(foot, top, k / 6f) + new Vector2(R(-0.05f, 0.05f), R(-0.05f, 0.03f)) * size - new Vector2(0f, 0.06f * size * Mathf.Sin(k / 6f * Mathf.PI)));
            line.Add(top);
            return line;
        }

        void Hill(Vector2 at, float size)
        {
            var arc = new List<Vector2>();
            for (int k = 0; k <= 8; k++) { float a = Mathf.PI * (1f - k / 8f); arc.Add(at + new Vector2(Mathf.Cos(a) * size * 0.6f, Mathf.Sin(a) * size * 0.42f - size * 0.2f)); }
            Lines.Fill(arc, GroundAt(at));
            Lines.Stroke(arc, 0.07f, 0.17f, C(Ink, 0.85f));
            for (int k = 0; k < 2; k++) { Vector2 p = at + new Vector2(size * (0.28f + 0.14f * k), size * (0.08f - 0.1f * k)); Lines.Stroke(new[] { p, p + new Vector2(-0.12f, -0.2f) * size }, 0.09f, 0.04f, C(Ink, 0.6f)); }
        }

        void Tree(Vector2 at, float size)
        {
            float r = size * 0.36f;
            Vector2 c = at + new Vector2(0f, size * 0.25f);
            Lines.Line(at + new Vector2(0f, -size * 0.32f), c, 0.12f, C(Ink));
            Lines.Disc(c, r, C(new Color(0.56f, 0.64f, 0.4f)), 10);
            var shade = new List<Vector2>();
            for (int k = 0; k <= 6; k++) { float a = -Mathf.PI * 0.6f + k * Mathf.PI * 0.95f / 6f; shade.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            Lines.Fill(shade, C(new Color(0.3f, 0.4f, 0.24f), 0.7f));
            Lines.Ring(c, r, 0.1f, C(Ink, 0.9f), 10);
        }

        // ───────────────────────────── Names ─────────────────────────────

        void Take(Label label)
        {
            // A row of circles along the text
            int n = Mathf.Max(1, Mathf.CeilToInt(label.Half * 2f / label.Size));
            var way = new Vector2(Mathf.Cos(label.Angle), Mathf.Sin(label.Angle));
            for (int i = 0; i < n; i++) taken.Add((label.At + way * (-label.Half + label.Half * 2f * (i + 0.5f) / n), label.Size * 0.58f));
        }

        static bool Cross(Label a, Label b)
        {
            // Both are boxes: apart if they are along any of their four sides
            foreach (float angle in new[] { a.Angle, a.Angle + Mathf.PI * 0.5f, b.Angle, b.Angle + Mathf.PI * 0.5f })
            {
                var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                if (Mathf.Abs(Vector2.Dot(axis, a.At - b.At)) > Reach(a, axis) + Reach(b, axis)) return false;
            }
            return true;
        }

        static float Reach(Label l, Vector2 axis) => Mathf.Abs(axis.x * Mathf.Cos(l.Angle) + axis.y * Mathf.Sin(l.Angle)) * l.Half + Mathf.Abs(-axis.x * Mathf.Sin(l.Angle) + axis.y * Mathf.Cos(l.Angle)) * l.Size * 0.62f;

        public int Crossings() { int n = 0; for (int i = 0; i < Labels.Count; i++) for (int j = i + 1; j < Labels.Count; j++) if (Cross(Labels[i], Labels[j])) n++; return n; }

        readonly List<float> bends = new List<float>(), spaces = new List<float>();

        bool Try(Label label, float bend = 0f, float space = 0f)
        {
            var way = new Vector2(Mathf.Cos(label.Angle), Mathf.Sin(label.Angle));
            foreach (int s in new[] { -1, 1 }) { Vector2 end = label.At + way * (label.Half * s); if (end.x < 1.5f || end.y < 1.5f || end.x > Web.Wide - 1.5f || end.y > Web.High - 1.5f) return false; }
            foreach (var other in Labels) if (Cross(label, other)) return false;
            foreach (var t in world.Towns) if (t != label.Town && Cross(label, new Label { At = t.At, Half = 0.8f, Size = 1.3f })) return false;
            Labels.Add(label); bends.Add(bend); spaces.Add(space);
            return true;
        }

        void Names()
        {
            foreach (var t in world.Towns) taken.Add((t.At, t.Capital ? 1.5f : 1f));
            foreach (var r in world.Rivers) for (int k = 0; k < r.Nodes.Count; k++) taken.Add((web.At[r.Nodes[k]], 0.25f));
            // The biggest things first
            for (int r = 0; r < world.RealmNames.Length; r++)
            {
                // Along the longest way through the realm
                Vector2 mean = Vector2.zero; int n = 0;
                for (int i = 0; i < web.Count; i++) if (world.Land[i] && world.Realm[i] == r) { mean += web.At[i]; n++; }
                if (n < 60) continue;
                mean /= n;
                float xx = 0f, xy = 0f, yy = 0f;
                for (int i = 0; i < web.Count; i++) if (world.Land[i] && world.Realm[i] == r) { Vector2 d = web.At[i] - mean; xx += d.x * d.x; xy += d.x * d.y; yy += d.y * d.y; }
                float angle = Mathf.Clamp(0.5f * Mathf.Atan2(2f * xy, xx - yy), -0.7f, 0.7f), room = Mathf.Sqrt(n) * web.Step * 0.62f;
                string name = world.RealmNames[r].ToUpperInvariant();
                bool put = false;
                for (float size = 3.1f; size > 1.5f && !put; size -= 0.4f)
                    for (int tries = 0; tries < 40 && !put; tries++)
                    {
                        float space = Mathf.Clamp((room / size - Lettering.Width(name)) / name.Length, 0.15f, 1.5f), half = Lettering.Width(name, space) * size * 0.5f;
                        float a = tries * 2.4f, d = Mathf.Sqrt(tries) * 1.7f;
                        Vector2 at = mean + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                        float turn = angle * (tries % 3 == 0 ? 1f : tries % 3 == 1 ? 0.5f : 0f);
                        int inside = 0;
                        for (int k = -4; k <= 4; k++) { int i = web.Nearest(at + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (half * k / 4f)); if (world.Land[i] && world.Realm[i] == r) inside++; }
                        if (inside < (tries < 25 ? 9 : 8)) continue;
                        put = Try(new Label { Text = name, At = at, Angle = turn, Size = size * 1.1f, Half = half }, 0f, space);
                    }
            }
            // The sea, where it is widest
            string sea = "Sea of " + world.SeaName;
            int far = -1;
            for (int i = 0; i < web.Count; i++)
            {
                Vector2 p = web.At[i];
                if (world.Land[i] || p.x < 20f || p.x > Web.Wide - 20f || p.y < 6f || p.y > Web.High - 6f) continue;
                if (far < 0 || Mathf.Min(-world.Coast[i], 14f) - 0.05f * Mathf.Abs(p.x - Web.Wide * 0.5f) > Mathf.Min(-world.Coast[far], 14f) - 0.05f * Mathf.Abs(web.At[far].x - Web.Wide * 0.5f)) far = i;
            }
            if (far >= 0)
                for (float size = 2.9f; size > 1.3f; size -= 0.4f)
                {
                    float half = Lettering.Width(sea, 0.35f) * size * 0.5f; bool wet = true;
                    for (int k = -6; k <= 6; k++) wet &= world.Coast[web.Nearest(web.At[far] + Vector2.right * (half * k / 5f))] < -1.2f;
                    if (wet && Try(new Label { Text = sea, At = web.At[far], Size = size, Half = half }, 0.012f, 0.35f)) break;
                }
            foreach (var t in world.Towns)
            {
                float size = t.Capital ? 2f : Mathf.Lerp(1.25f, 1.5f, Mathf.Clamp01(t.People / 20000f)), half = Lettering.Width(t.Name, 0.02f) * size * 0.5f, off = t.Capital ? 1.6f : 1.1f;
                bool put = false;
                // To the right is best, then the left, above and below
                foreach (var d in new[] { new Vector2(1, 0.1f), new Vector2(-1, 0.1f), new Vector2(0, 1.2f), new Vector2(0, -1.25f), new Vector2(0.75f, 0.9f), new Vector2(0.75f, -0.9f), new Vector2(-0.75f, 0.9f), new Vector2(-0.75f, -0.9f) })
                {
                    var at = t.At + new Vector2(d.x * (half + off), d.y * (off * 0.6f + size * 0.6f));
                    if (put = Try(new Label { Text = t.Name, At = at, Size = size, Half = half, Town = t }, 0f, 0.02f)) break;
                }
                if (!put) LeftOut++;
            }
            foreach (var r in world.Rivers)
            {
                if (r.Name == null) continue;
                const float size = 1.1f;
                float half = Lettering.Width(r.Name, 0.12f) * size * 0.5f;
                for (int k = r.Nodes.Count / 4; k < r.Nodes.Count - 4; k++)
                {
                    int span = Mathf.Max(2, Mathf.RoundToInt(half / web.Step));
                    Vector2 a = web.At[r.Nodes[Mathf.Max(0, k - span)]], b = web.At[r.Nodes[Mathf.Min(r.Nodes.Count - 1, k + span)]], way = (b - a).normalized;
                    if (way.x < 0f) way = -way;
                    if (Mathf.Abs(way.y) > 0.94f || (b - a).magnitude < half * 1.7f) continue;
                    Vector2 at = (a + b + web.At[r.Nodes[k]]) / 3f + new Vector2(-way.y, way.x) * 1.35f;
                    if (Try(new Label { Text = r.Name, At = at, Angle = Mathf.Atan2(way.y, way.x), Size = size, Half = half }, 0f, 0.12f)) break;
                }
            }
            foreach (var l in Labels) Take(l);
        }

        void WriteNames()
        {
            for (int i = 0; i < Labels.Count; i++)
            {
                var l = Labels[i];
                bool river = l.Town == null && l.Size < 1.15f, sea = l.Text.StartsWith("Sea of"), realm = l.Town == null && !river && !sea;
                Color ink = river || sea ? Blue : realm ? Color.Lerp(Ink, Red, 0.55f) : Ink;
                float size = realm ? l.Size / 1.1f : l.Size;
                Lettering.Write(Lines, l.Text, l.At, size, C(ink), l.Angle, bends[i], spaces[i], realm ? 0.17f : l.Town != null && l.Town.Capital ? 0.19f : 0.16f, sea ? (Color?)null : C(new Color(0.94f, 0.89f, 0.76f), realm ? 0.5f : 0.8f));
            }
        }

        void TownsOf()
        {
            foreach (var t in world.Towns)
            {
                Vector2 p = t.At;
                if (t.Capital)
                {
                    // A keep between two towers
                    foreach (float x in new[] { -0.75f, 0.75f, 0f })
                    {
                        float w = x == 0f ? 0.5f : 0.28f, h = x == 0f ? 1.5f : 1.15f;
                        var wall = new[] { p + new Vector2(x - w, -0.7f), p + new Vector2(x - w, h - 0.7f), p + new Vector2(x + w, h - 0.7f), p + new Vector2(x + w, -0.7f), p + new Vector2(x - w, -0.7f) };
                        Lines.Fill(wall, C(new Color(0.97f, 0.93f, 0.84f)));
                        Lines.Stroke(wall, 0.14f, 0.14f, C(Ink));
                        var roof = new[] { p + new Vector2(x - w - 0.1f, h - 0.7f), p + new Vector2(x, h + 0.05f), p + new Vector2(x + w + 0.1f, h - 0.7f), p + new Vector2(x - w - 0.1f, h - 0.7f) };
                        Lines.Fill(roof, C(Red)); Lines.Stroke(roof, 0.12f, 0.12f, C(Ink));
                    }
                    Lines.Fill(new[] { p + new Vector2(-0.17f, -0.7f), p + new Vector2(-0.17f, -0.25f), p + new Vector2(0.17f, -0.25f), p + new Vector2(0.17f, -0.7f) }, C(Ink));
                }
                else
                {
                    float r = Mathf.Lerp(0.38f, 0.56f, Mathf.Clamp01(t.People / 18000f));
                    Lines.Disc(p, r, C(new Color(0.97f, 0.93f, 0.84f))); Lines.Ring(p, r, 0.15f, C(Ink), 16); Lines.Disc(p, r * 0.42f, C(Red), 10);
                }
            }
        }

        // ───────────────────────────── The rest of the sheet ─────────────────────────────

        void Frame()
        {
            const float w = Web.Wide, h = Web.High;
            Box(0f, 0.3f); Box(1.6f, 0.12f); Box(2.2f, 0.35f);
            void Box(float o, float line) => Lines.Stroke(new[] { new Vector2(-o, -o), new Vector2(w + o, -o), new Vector2(w + o, h + o), new Vector2(-o, h + o), new Vector2(-o, -o) }, line, line, C(Ink));
            // Black and white, every ten leagues
            for (int i = 0; i < 12; i += 2) foreach (float y in new[] { -0.8f, h + 0.8f }) Lines.Line(new Vector2(i * 10f, y), new Vector2(i * 10f + 10f, y), 1.1f, C(Ink, 0.85f));
            for (int i = 0; i < 10; i += 2) foreach (float x in new[] { -0.8f, w + 0.8f }) Lines.Line(new Vector2(x, i * 10f), new Vector2(x, i * 10f + 10f), 1.1f, C(Ink, 0.85f));

            // The rose and the scale, in the two emptiest corners
            var corners = new List<Vector2> { new Vector2(12f, 13f), new Vector2(w - 12f, 13f), new Vector2(12f, h - 13f), new Vector2(w - 12f, h - 13f) };
            float Empty(Vector2 c)
            {
                float worst = float.MaxValue;
                for (int k = 0; k < 24; k++) { float a = k * 0.8f, r = k * 0.4f; worst = Mathf.Min(worst, -world.Coast[web.Nearest(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r)]); }
                foreach (var l in Labels) worst = Mathf.Min(worst, Mathf.Max(Mathf.Abs(l.At.x - c.x) - l.Half, Mathf.Abs(l.At.y - c.y)) - 7f);
                return worst;
            }
            corners.Sort((a, b) => Empty(b).CompareTo(Empty(a)));
            if (Empty(corners[0]) > 0f) Rose(corners[0], 6.5f);
            if (Empty(corners[1]) > -1f)
            {
                Vector2 at = corners[1] + new Vector2(-9f, 0f);
                at.x = Mathf.Clamp(at.x, 4f, w - 24f);
                for (int i = 0; i < 4; i++)
                {
                    var bar = new[] { at + new Vector2(i * 5f, 0f), at + new Vector2(i * 5f, 0.7f), at + new Vector2(i * 5f + 5f, 0.7f), at + new Vector2(i * 5f + 5f, 0f), at + new Vector2(i * 5f, 0f) };
                    Lines.Fill(bar, C(i % 2 == 0 ? Ink : Paper)); Lines.Stroke(bar, 0.12f, 0.12f, C(Ink));
                }
                Lettering.Write(Lines, "0", at + new Vector2(0f, 1.9f), 1.1f, C(Ink)); Lettering.Write(Lines, "20 leagues", at + new Vector2(18f, 1.9f), 1.1f, C(Ink));
            }
        }

        void Rose(Vector2 at, float r)
        {
            Lines.Ring(at, r * 0.62f, 0.12f, C(Ink), 48); Lines.Ring(at, r * 0.68f, 0.07f, C(Ink), 48);
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < 4; k++)
                {
                    float a = (k + (ring == 0 ? 0.5f : 0f)) * Mathf.PI * 0.5f, len = ring == 0 ? r * 0.6f : r * 0.86f, wide = ring == 0 ? 0.13f : 0.16f;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), s = new Vector2(-d.y, d.x), tip = at + d * len, l = at + (d + s).normalized * r * wide, m = at + (d - s).normalized * r * wide;
                    Lines.Fill(new[] { at, tip, l }, C(Paper)); Lines.Fill(new[] { at, tip, m }, C(ring == 0 ? Blue : Red));
                    Lines.Stroke(new[] { at, tip, l, at, m, tip }, 0.1f, 0.1f, C(Ink));
                }
            Lettering.Write(Lines, "N", at + new Vector2(0f, r * 1.02f), 1.5f, C(Ink));
        }
    }
}
