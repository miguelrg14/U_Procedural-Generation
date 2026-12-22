// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Atlas
{
    /// <summary> Ink on paper, as triangles in the order they were drawn: showing only the first ones shows the map half made </summary>
    public sealed class Pen
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<int> Triangles = new List<int>();

        int Put(Vector2 p, Color c) { Points.Add(p); Colors.Add(c); return Points.Count - 1; }

        /// <summary> A line whose width goes from one to another, with its corners joined </summary>
        public void Stroke(IReadOnlyList<Vector2> line, float from, float to, Color color, bool fade = false)
        {
            int n = line.Count;
            if (n < 2) return;
            bool closed = n > 3 && (line[0] - line[n - 1]).sqrMagnitude < 1e-8f;
            int first = Points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = i > 0 ? line[i - 1] : closed ? line[n - 2] : line[i], b = i + 1 < n ? line[i + 1] : closed ? line[1] : line[i];
                Vector2 u = (line[i] - a).normalized, v = (b - line[i]).normalized, t = (u + v).normalized;
                if (t == Vector2.zero) t = v;
                var side = new Vector2(-t.y, t.x);
                // The outside of a corner is farther away
                float sharp = Mathf.Max(0.5f, Mathf.Sqrt((1f + Vector2.Dot(u == Vector2.zero ? v : u, v == Vector2.zero ? u : v)) * 0.5f)), s = i / (n - 1f), w = Mathf.Lerp(from, to, s) * 0.5f / sharp;
                Color c = color;
                if (fade) c.a *= Mathf.Clamp01(Mathf.Min(s, 1f - s) * 5f);
                Put(line[i] + side * w, c); Put(line[i] - side * w, c);
            }
            for (int i = 0; i + 1 < n; i++) { int a = first + i * 2; Triangles.Add(a); Triangles.Add(a + 2); Triangles.Add(a + 1); Triangles.Add(a + 1); Triangles.Add(a + 2); Triangles.Add(a + 3); }
        }

        public void Line(Vector2 a, Vector2 b, float width, Color color) => Stroke(new[] { a, b }, width, width, color);

        public void Dashes(IReadOnlyList<Vector2> line, float on, float off, float width, Color color)
        {
            float left = on; bool down = true;
            var dash = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float d = Vector2.Distance(a, b), at = 0f;
                while (d - at > left)
                {
                    at += left;
                    Vector2 p = Vector2.Lerp(a, b, at / d);
                    if (down) { dash.Add(p); Stroke(dash, width, width, color); }
                    dash.Clear(); dash.Add(p);
                    down = !down; left = down ? on : off;
                }
                left -= d - at;
                if (down) dash.Add(b);
            }
            if (down && dash.Count > 1) Stroke(dash, width, width, color);
        }

        /// <summary> Filled, as a fan from its first point: for shapes that can all be seen from it </summary>
        public void Fill(IReadOnlyList<Vector2> shape, Color color)
        {
            int first = Points.Count;
            foreach (var p in shape) Put(p, color);
            for (int i = 2; i < shape.Count; i++) { Triangles.Add(first); Triangles.Add(first + i - 1); Triangles.Add(first + i); }
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc) { int i = Put(a, ca); Put(b, cb); Put(c, cc); Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2); }

        public void Disc(Vector2 at, float radius, Color color, int around = 14)
        {
            var ring = new Vector2[around];
            for (int i = 0; i < around; i++) { float a = i * Mathf.PI * 2f / around; ring[i] = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }
            Fill(ring, color);
        }

        public void Ring(Vector2 at, float radius, float width, Color color, int around = 24)
        {
            var ring = new Vector2[around + 1];
            for (int i = 0; i <= around; i++) { float a = (i % around) * Mathf.PI * 2f / around; ring[i] = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }
            Stroke(ring, width, width, color);
        }
    }

    /// <summary>
    ///     Letters written with a broad nib held at an angle: the same stroke comes out thick or thin by where it goes, and
    ///     that is all there is to the style. Being strokes, they can follow a curve
    /// </summary>
    public static class Lettering
    {
        // Capitals one unit high. M: lift the pen and move, L: line, Q: curve
        static readonly Dictionary<char, string> Shapes = new Dictionary<char, string>
        {
            ['A'] = "M0 0L.4 1L.8 0M.15 .34L.65 .34", ['B'] = "M0 0L0 1L.28 1Q.56 1 .56 .77Q.56 .54 .28 .54L0 .54M.28 .54Q.63 .54 .63 .27Q.63 0 .28 0L0 0",
            ['C'] = "M.72 .82Q.6 1 .4 1Q0 1 0 .5Q0 0 .4 0Q.62 0 .74 .18", ['D'] = "M0 0L0 1L.26 1Q.74 1 .74 .5Q.74 0 .26 0L0 0",
            ['E'] = "M.54 1L0 1L0 0L.56 0M0 .53L.42 .53", ['F'] = "M.54 1L0 1L0 0M0 .52L.42 .52", ['G'] = "M.72 .82Q.6 1 .4 1Q0 1 0 .5Q0 0 .42 0Q.6 0 .74 .1L.74 .44L.48 .44",
            ['H'] = "M0 0L0 1M.68 0L.68 1M0 .52L.68 .52", ['I'] = "M0 0L0 1", ['J'] = "M.32 1L.32 .22Q.32 -.06 0 -.04", ['K'] = "M0 0L0 1M.58 1L0 .42M.2 .6L.64 0",
            ['L'] = "M0 1L0 0L.52 0", ['M'] = "M0 0L.08 1L.45 .2L.82 1L.9 0", ['N'] = "M0 0L0 1L.7 0L.7 1", ['O'] = "M.41 1Q0 1 0 .5Q0 0 .41 0Q.82 0 .82 .5Q.82 1 .41 1",
            ['P'] = "M0 0L0 1L.28 1Q.6 1 .6 .73Q.6 .46 .28 .46L0 .46", ['Q'] = "M.41 1Q0 1 0 .5Q0 0 .41 0Q.82 0 .82 .5Q.82 1 .41 1M.45 .26L.86 -.14",
            ['R'] = "M0 0L0 1L.28 1Q.6 1 .6 .75Q.6 .5 .28 .5L0 .5M.28 .5L.66 0", ['S'] = "M.52 .84Q.44 1 .28 1Q.03 1 .03 .77Q.03 .57 .28 .52Q.57 .46 .57 .25Q.57 0 .28 0Q.08 0 0 .18",
            ['T'] = "M0 1L.72 1M.36 1L.36 0", ['U'] = "M0 1L0 .34Q0 0 .34 0Q.68 0 .68 .34L.68 1", ['V'] = "M0 1L.39 0L.78 1", ['W'] = "M0 1L.28 0L.56 .86L.84 0L1.12 1",
            ['X'] = "M0 0L.68 1M0 1L.7 0", ['Y'] = "M0 1L.36 .5L.72 1M.36 .5L.36 0", ['Z'] = "M.04 1L.64 1L0 0L.68 0", ['\''] = "M.05 1L0 .74", ['-'] = "M0 .45L.32 .45", ['.'] = "M0 0L.05 .05",
            ['0'] = "M.3 1Q0 1 0 .5Q0 0 .3 0Q.6 0 .6 .5Q.6 1 .3 1", ['1'] = "M0 .78L.22 1L.22 0", ['2'] = "M.03 .8Q.08 1 .3 1Q.56 1 .56 .74Q.56 .52 0 0L.6 0", ['3'] = "M.03 .88Q.12 1 .28 1Q.52 1 .52 .77Q.52 .55 .22 .54Q.56 .53 .56 .27Q.56 0 .27 0Q.08 0 0 .14",
            ['4'] = "M.46 0L.46 1L0 .3L.64 .3", ['5'] = "M.52 1L.08 1L.04 .57Q.56 .7 .56 .32Q.56 0 .25 0Q.08 0 0 .12", ['6'] = "M.5 .97Q0 .85 0 .32Q0 0 .29 0Q.57 0 .57 .3Q.57 .58 .3 .58Q.06 .58 .01 .32", ['7'] = "M0 1L.58 1L.2 0",
            ['8'] = "M.29 .54Q.04 .58 .04 .78Q.04 1 .29 1Q.54 1 .54 .78Q.54 .58 .29 .54Q0 .48 0 .25Q0 0 .29 0Q.58 0 .58 .25Q.58 .48 .29 .54", ['9'] = "M.07 .03Q.57 .15 .57 .68Q.57 1 .28 1Q0 1 0 .7Q0 .42 .27 .42Q.51 .42 .56 .68",
        };
        static readonly Dictionary<char, (List<List<Vector2>> strokes, float width)> made = new Dictionary<char, (List<List<Vector2>>, float)>();

        static (List<List<Vector2>> strokes, float width) Letter(char c)
        {
            c = char.ToUpperInvariant(c);
            lock (made)
            {
                if (made.TryGetValue(c, out var known)) return known;
                var strokes = new List<List<Vector2>>();
                float width = 0.3f;
                if (Shapes.TryGetValue(c, out string path))
                {
                    var numbers = new List<float>();
                    width = 0f;
                    for (int i = 0; i < path.Length;)
                    {
                        char what = path[i++];
                        int end = path.IndexOfAny(new[] { 'M', 'L', 'Q' }, i);
                        if (end < 0) end = path.Length;
                        numbers.Clear();
                        foreach (string s in path.Substring(i, end - i).Split(' ')) numbers.Add(float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
                        i = end;
                        var p = new Vector2(numbers[0], numbers[1]);
                        if (what == 'M') strokes.Add(new List<Vector2> { p });
                        else if (what == 'L') strokes[strokes.Count - 1].Add(p);
                        else
                        {
                            var line = strokes[strokes.Count - 1];
                            Vector2 a = line[line.Count - 1], b = new Vector2(numbers[2], numbers[3]);
                            for (int k = 1; k <= 7; k++) { float t = k / 7f; line.Add(Vector2.Lerp(Vector2.Lerp(a, p, t), Vector2.Lerp(p, b, t), t)); }
                        }
                    }
                    foreach (var s in strokes) foreach (var p in s) width = Mathf.Max(width, p.x);
                }
                return made[c] = (strokes, width);
            }
        }

        const float Gap = 0.24f, Small = 0.76f;

        static float Size(string text, int i) => char.IsLower(text[i]) ? Small : 1f;

        /// <summary> Width of a text whose capitals are one unit high </summary>
        public static float Width(string text, float space = 0f)
        {
            float w = 0f;
            for (int i = 0; i < text.Length; i++) w += Letter(text[i]).width * Size(text, i) + (i + 1 < text.Length ? Gap + space : 0f);
            return w;
        }

        /// <summary> Writes centred on a point, along a curve given by its middle, its direction and how much it bends (1 / radius) </summary>
        public static void Write(Pen pen, string text, Vector2 at, float size, Color ink, float angle = 0f, float bend = 0f, float space = 0f, float weight = 0.15f, Color? halo = null)
        {
            float total = Width(text, space);
            for (int pass = halo.HasValue ? 0 : 1; pass < 2; pass++)
            {
                float x = -total * 0.5f;
                for (int i = 0; i < text.Length; i++)
                {
                    var (strokes, width) = Letter(text[i]);
                    float s = Size(text, i), middle = (x + width * s * 0.5f) * size, turn = angle + middle * bend;
                    // Where the middle of this letter falls on the arc
                    Vector2 along = Mathf.Abs(bend) < 1e-5f ? new Vector2(middle, 0f) : new Vector2(Mathf.Sin(middle * bend), 1f - Mathf.Cos(middle * bend)) / bend;
                    Vector2 origin = at + Turn(along, angle), right = Turn(new Vector2(size * s, 0f), turn), up = new Vector2(-right.y, right.x);
                    foreach (var stroke in strokes)
                    {
                        var line = new List<Vector2>(stroke.Count);
                        foreach (var p in stroke) line.Add(origin + right * (p.x - width * 0.5f) + up * (p.y - 0.5f * (s == 1f ? 1f : 1f / Small)));
                        if (pass == 0) pen.Stroke(line, size * 0.5f, size * 0.5f, halo.Value);
                        else Nib(pen, line, size * weight, turn, ink);
                    }
                    x += width * s + Gap + space;
                }
            }
        }

        static Vector2 Turn(Vector2 v, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        static void Nib(Pen pen, List<Vector2> line, float width, float turn, Color ink)
        {
            Vector2 nib = Turn(new Vector2(0.94f, 0.34f), turn) * (width * 0.5f);
            for (int i = 0; i + 1 < line.Count; i++) pen.Fill(new[] { line[i] - nib, line[i] + nib, line[i + 1] + nib, line[i + 1] - nib }, ink);
            pen.Stroke(line, width * 0.42f, width * 0.42f, ink);
        }
    }
}
