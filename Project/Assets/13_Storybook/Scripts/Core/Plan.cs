// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ProcGen.Storybook
{
    public enum Roof { Tiles, Battlements }
    public enum Finish { Plaster, Stone }

    /// <summary> Anything the player draws. All the rest is worked out from these few numbers </summary>
    public abstract class Thing { public int Id, Seed, Color; }

    /// <summary> A house (a box with a gable) or a round tower. Wide and Deep are half of its sides; a tower only uses Wide </summary>
    public sealed class Body : Thing
    {
        public bool Round; public Vector2 At; public float Wide = 2f, Deep = 1.6f, Turn, Tall = 2.7f; public Roof Roof; public Finish Finish;

        public const float Storey = 2.35f, Eave = 0.32f;
        public int Storeys => Mathf.Max(1, Mathf.FloorToInt((Tall + 0.15f) / Storey));
        public bool Along => Wide >= Deep; // which way the ridge goes
        public float Rise => Roof == Roof.Battlements ? 0f : Round ? Wide * 1.9f : Mathf.Min(Wide, Deep) * 1.12f;
        public float Reach => Round ? Wide : Mathf.Sqrt(Wide * Wide + Deep * Deep);

        public Vector2 X { get { float a = Turn * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); } }
        public Vector2 Z { get { var x = X; return new Vector2(-x.y, x.x); } }
        public Vector2 Local(Vector2 p) { p -= At; return new Vector2(Vector2.Dot(p, X), Vector2.Dot(p, Z)); }
        public Vector2 World(float x, float z) => At + X * x + Z * z;

        /// <summary> To its walls on the ground, negative inside </summary>
        public float Distance(Vector2 p)
        {
            if (Round) return (p - At).magnitude - Wide;
            var l = Local(p); var q = new Vector2(Mathf.Abs(l.x) - Wide, Mathf.Abs(l.y) - Deep);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        /// <summary> Height of what covers it at a place, as if nothing else were there </summary>
        public float Top(Vector2 p)
        {
            if (Roof == Roof.Battlements) return Tall;
            if (Round) return Tall + Rise * Mathf.Max(0f, 1f - (p - At).magnitude / Wide);
            var l = Local(p);
            return Tall + Rise * Mathf.Max(0f, 1f - (Along ? Mathf.Abs(l.y) / Deep : Mathf.Abs(l.x) / Wide));
        }

        public bool Holds(Vector3 p, float skin = 0f) { var q = new Vector2(p.x, p.z); return Distance(q) < -skin && p.y < Top(q) - skin; }

        // The walls laid out flat: faces of a house go round it, and a tower has a single one
        public int Faces => Round ? 1 : 4;
        public float Length(int face) => Round ? 2f * Mathf.PI * Wide : face % 2 == 0 ? Wide * 2f : Deep * 2f;

        public Vector2 On(int face, float s, out Vector2 normal)
        {
            if (Round) { float a = s / Wide + Turn * Mathf.Deg2Rad; normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); return At + normal * Wide; }
            Vector2 x = X, z = Z;
            switch (face)
            {
                case 0: normal = -z; return At - z * Deep + x * (s - Wide);
                case 1: normal = x; return At + x * Wide + z * (s - Deep);
                case 2: normal = z; return At + z * Deep - x * (s - Wide);
                default: normal = -x; return At - x * Wide - z * (s - Deep);
            }
        }

        public void Nearest(Vector2 p, out int face, out float s)
        {
            if (Round) { var d = p - At; face = 0; s = Mathf.Repeat(Mathf.Atan2(d.y, d.x) - Turn * Mathf.Deg2Rad, 2f * Mathf.PI) * Wide; return; }
            face = 0; s = 0f; float best = float.MaxValue;
            for (int f = 0; f < 4; f++)
            {
                var a = On(f, 0f, out _); var b = On(f, Length(f), out _); float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude), d = (a + (b - a) * t - p).sqrMagnitude;
                if (d < best) { best = d; face = f; s = t * Length(f); }
            }
        }
    }

    /// <summary> A wall or a path, drawn by hand </summary>
    public sealed class Line : Thing
    {
        public bool Path; public float Tall = 2.1f; public List<Vector2> Points = new List<Vector2>();
        public const float Thick = 0.46f, PathWide = 1.25f;
        List<Vector2> smooth; int smoothOf;

        /// <summary> The same line without corners, a point every 20 cm </summary>
        public List<Vector2> Smooth
        {
            get
            {
                int now = Points.Count; foreach (var p in Points) now = unchecked(now * 31 + p.GetHashCode());
                if (smooth != null && now == smoothOf) return smooth;
                smoothOf = now;
                var a = new List<Vector2>(Points);
                for (int k = 0; k < 3 && a.Count > 2; k++)
                {
                    var b = new List<Vector2> { a[0] };
                    for (int i = 0; i + 1 < a.Count; i++) { if (i > 0) b.Add(Vector2.Lerp(a[i], a[i + 1], 0.25f)); if (i + 2 < a.Count) b.Add(Vector2.Lerp(a[i], a[i + 1], 0.75f)); }
                    b.Add(a[a.Count - 1]); a = b;
                }
                return smooth = Even(a, 0.2f);
            }
        }

        public static List<Vector2> Even(List<Vector2> a, float step)
        {
            float whole = 0f; for (int i = 0; i + 1 < a.Count; i++) whole += (a[i + 1] - a[i]).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(whole / step)); step = whole / n;
            var b = new List<Vector2>(n + 1) { a[0] }; float left = step; int k = 0; var at = a[0];
            while (b.Count < n && k + 1 < a.Count)
            {
                float d = (a[k + 1] - at).magnitude;
                if (d < left) { left -= d; at = a[++k]; } else { at += (a[k + 1] - at) / d * left; b.Add(at); left = step; }
            }
            if (a.Count > 1) b.Add(a[a.Count - 1]);
            return b;
        }

        public float Distance(Vector2 p)
        {
            var s = Smooth; float best = float.MaxValue;
            for (int i = 0; i < s.Count; i++) best = Mathf.Min(best, (s[i] - p).sqrMagnitude);
            return Mathf.Sqrt(best);
        }
    }

    /// <summary> All that has been drawn, and what can be asked about it </summary>
    public sealed class Plan
    {
        public readonly List<Body> Bodies = new List<Body>(); public readonly List<Line> Lines = new List<Line>();
        public int Next = 1;
        public const float Edge = 27f; // building goes no further

        public IEnumerable<Thing> All { get { foreach (var b in Bodies) yield return b; foreach (var l in Lines) yield return l; } }
        public Body Add(Body b) { b.Id = Next++; if (b.Seed == 0) b.Seed = b.Id * 7919; Bodies.Add(b); return b; }
        public Line Add(Line l) { l.Id = Next++; if (l.Seed == 0) l.Seed = l.Id * 7919; Lines.Add(l); return l; }
        public void Remove(Thing t) { if (t is Body b) Bodies.Remove(b); else Lines.Remove((Line)t); }

        /// <summary> Inside of a body that is not the one that asks </summary>
        public bool Within(Vector3 p, Thing asks, float skin = 0f) { foreach (var b in Bodies) if (b != asks && b.Holds(p, skin)) return true; return false; }

        /// <summary> Where a line goes through another, as metres along each </summary>
        public static void Cross(Line a, Line b, List<(float a, float b)> found)
        {
            found.Clear(); var p = a.Smooth; var q = b.Smooth; float u = 0f;
            for (int i = 0; i + 1 < p.Count; i++)
            {
                Vector2 d = p[i + 1] - p[i]; float v = 0f, l = d.magnitude;
                for (int j = 0; j + 1 < q.Count; j++)
                {
                    Vector2 e = q[j + 1] - q[j], w = q[j] - p[i]; float m = e.magnitude, c = d.x * e.y - d.y * e.x;
                    if (w.sqrMagnitude < 1f && Mathf.Abs(c) > 1e-7f)
                    {
                        float s = (w.x * e.y - w.y * e.x) / c, t = (w.x * d.y - w.y * d.x) / c;
                        if (s >= 0f && s < 1f && t >= 0f && t < 1f) found.Add((u + s * l, v + t * m));
                    }
                    v += m;
                }
                u += l;
            }
        }

        /// <summary> The first thing a ray meets </summary>
        public Thing Hit(Ray r, out Vector3 at)
        {
            at = r.GetPoint(200f);
            for (float t = 1f; t < 200f; t += 0.08f)
            {
                var p = r.GetPoint(t); if (p.y > 25f) continue;
                at = p;
                foreach (var b in Bodies) if (b.Holds(p)) return b;
                if (p.y < 4.5f) foreach (var l in Lines) if (p.y < (l.Path ? 0.03f : l.Tall) && l.Distance(new Vector2(p.x, p.z)) < (l.Path ? Line.PathWide * 0.5f : Line.Thick * 0.7f)) return l;
                if (p.y <= 0f) { at.y = 0f; return null; }
            }
            return null;
        }

        // ───────────────────────────── As text, to go back, to save and to share ─────────────────────────────

        public string Write()
        {
            var s = new StringBuilder(); var c = CultureInfo.InvariantCulture; string F(float f) => f.ToString("R", c);
            s.Append("next ").Append(Next).Append('\n');
            foreach (var b in Bodies) s.Append(string.Join(" ", b.Round ? "tower" : "house", b.Id, b.Seed, b.Color, F(b.At.x), F(b.At.y), F(b.Wide), F(b.Deep), F(b.Turn), F(b.Tall), (int)b.Roof, (int)b.Finish)).Append('\n');
            foreach (var l in Lines) { s.Append(string.Join(" ", l.Path ? "path" : "wall", l.Id, l.Seed, l.Color, F(l.Tall))); foreach (var p in l.Points) s.Append(' ').Append(F(p.x)).Append(' ').Append(F(p.y)); s.Append('\n'); }
            return s.ToString();
        }

        /// <summary> Null when it cannot be understood, so a bad paste changes nothing </summary>
        public static Plan Read(string text)
        {
            var plan = new Plan(); if (string.IsNullOrEmpty(text) || text.Length > 400000) return null;
            try
            {
                foreach (var row in text.Split('\n'))
                {
                    var w = row.Trim().Split(' '); if (w[0].Length == 0) continue;
                    int I(int k) => int.Parse(w[k], CultureInfo.InvariantCulture);
                    float N(int k) { float f = float.Parse(w[k], CultureInfo.InvariantCulture); if (!(Mathf.Abs(f) < 1000f)) throw new FormatException(); return f; }
                    if (w[0] == "next") plan.Next = I(1);
                    else if (w[0] == "house" || w[0] == "tower") plan.Bodies.Add(new Body { Round = w[0] == "tower", Id = I(1), Seed = I(2), Color = I(3), At = new Vector2(N(4), N(5)), Wide = Mathf.Clamp(N(6), 0.8f, 12f), Deep = Mathf.Clamp(N(7), 0.8f, 12f), Turn = N(8), Tall = Mathf.Clamp(N(9), 1.5f, 16f), Roof = (Roof)(I(10) & 1), Finish = (Finish)(I(11) & 1) });
                    else if (w[0] == "path" || w[0] == "wall") { var l = new Line { Path = w[0] == "path", Id = I(1), Seed = I(2), Color = I(3), Tall = Mathf.Clamp(N(4), 0.6f, 6f) }; for (int k = 5; k + 1 < w.Length; k += 2) l.Points.Add(new Vector2(N(k), N(k + 1))); if (l.Points.Count < 2) return null; plan.Lines.Add(l); }
                    else return null;
                }
            }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException) { return null; }
            foreach (var t in plan.All) plan.Next = Mathf.Max(plan.Next, t.Id + 1);
            return plan;
        }
    }

    /// <summary> Going back and forth. A plan is short, so each step keeps the whole of it </summary>
    public sealed class Past
    {
        readonly List<string> steps = new List<string>(); int at = -1;
        public bool CanBack => at > 0; public bool CanForward => at + 1 < steps.Count;
        public void Keep(Plan p) { var t = p.Write(); if (at >= 0 && steps[at] == t) return; steps.RemoveRange(at + 1, steps.Count - at - 1); steps.Add(t); if (steps.Count > 200) steps.RemoveAt(0); at = steps.Count - 1; }
        public Plan Back() => CanBack ? Plan.Read(steps[--at]) : null;
        public Plan Forward() => CanForward ? Plan.Read(steps[++at]) : null;
    }
}
