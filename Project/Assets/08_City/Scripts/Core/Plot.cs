// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.City
{
    /// <summary> A piece of land, counter-clockwise, that knows which of its sides give onto a road and of which kind (-1: a neighbour) </summary>
    public sealed class Plot
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public readonly List<int> Sides = new List<int>();

        public float Area
        {
            get
            {
                float sum = 0;
                for (int i = 0; i < Points.Count; i++) sum += Wedge(Points[i], Points[(i + 1) % Points.Count]);
                return sum / 2;
            }
        }

        static float Wedge(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public Vector2 Center
        {
            get
            {
                // Measured from a corner, so that being far from the origin costs no precision
                Vector2 sum = Vector2.zero, o = Points[0];
                float area = 0;
                for (int i = 1; i + 1 < Points.Count; i++)
                {
                    float w = Wedge(Points[i] - o, Points[i + 1] - o);
                    sum += (Points[i] + Points[i + 1] - 2 * o) * (w / 3);
                    area += w;
                }
                return Mathf.Abs(area) < 1e-6f ? o : o + sum / area;
            }
        }

        public bool HasRoad => Sides.Exists(s => s >= 0);

        /// <summary> How much the boundary turns at a corner: positive to the left, negative where the plot is dented </summary>
        float Turn(int i)
        {
            int n = Points.Count;
            Vector2 a = Points[i] - Points[(i + n - 1) % n], b = Points[(i + 1) % n] - Points[i];
            return Mathf.Atan2(Wedge(a, b), Vector2.Dot(a, b));
        }

        /// <summary> Drops the corners that hardly are any: they come from the steps of a curved street </summary>
        public void Simplify(float tolerance)
        {
            for (bool again = true; again && Points.Count > 3;)
            {
                again = false;
                int flattest = -1;
                float least = tolerance;
                for (int i = 0; i < Points.Count; i++)
                {
                    int n = Points.Count, h = (i + n - 1) % n;
                    if (Sides[h] != Sides[i]) continue;
                    Vector2 a = Points[h], ab = Points[(i + 1) % n] - a;
                    float off = Mathf.Abs(Wedge(ab, Points[i] - a)) / Mathf.Max(1e-4f, ab.magnitude);
                    if (off >= least) continue;
                    least = off;
                    flattest = i;
                }
                if (flattest < 0) break;
                Points.RemoveAt(flattest);
                Sides.RemoveAt(flattest);
                again = true;
            }
        }

        /// <summary> Cuts the plot at each dent, straight inwards, until every piece is convex </summary>
        public void SplitDents(List<Plot> into, int depth = 0)
        {
            int n = Points.Count, dent = -1;
            float worst = -0.02f;
            for (int i = 0; i < n; i++)
            {
                float turn = Turn(i);
                if (turn >= worst) continue;
                worst = turn;
                dent = i;
            }
            if (dent < 0 || n < 4 || depth > 24)
            {
                into.Add(this);
                return;
            }
            Vector2 p = Points[dent], back = (Points[(dent + n - 1) % n] - p).normalized, forward = (Points[(dent + 1) % n] - p).normalized;
            var way = -(back + forward);
            way = way.sqrMagnitude < 1e-6f ? new Vector2(-forward.y, forward.x) : way.normalized;
            float best = float.MaxValue;
            int side = -1;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                if (i == dent || k == dent) continue;
                Vector2 a = Points[i], ab = Points[k] - a, q = a - p;
                float cross = Wedge(way, ab);
                if (Mathf.Abs(cross) < 1e-6f) continue;
                float t = Wedge(q, ab) / cross, u = Wedge(q, way) / cross;
                if (t < 1e-3f || t >= best || u < 0 || u > 1) continue;
                best = t;
                side = i;
            }
            if (side < 0)
            {
                into.Add(this);
                return;
            }
            var hit = p + way * best;
            Plot one = new Plot(), two = new Plot();
            // From the dent round to the side that was hit, and back across the cut
            for (int i = dent; ; i = (i + 1) % n)
            {
                one.Add(Points[i], Sides[i]);
                if (i == side) break;
            }
            one.Add(hit, -1);
            two.Add(hit, Sides[side]);
            for (int i = (side + 1) % n; i != dent; i = (i + 1) % n) two.Add(Points[i], Sides[i]);
            two.Add(p, -1);
            one.SplitDents(into, depth + 1);
            two.SplitDents(into, depth + 1);
        }

        void Add(Vector2 p, int side)
        {
            Points.Add(p);
            Sides.Add(side);
        }

        /// <summary> The part of a convex plot on the left of a line; the new side is labelled </summary>
        public Plot Clip(Vector2 on, Vector2 way, int label)
        {
            var result = new Plot();
            int n = Points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = Points[i], q = Points[(i + 1) % n];
                float a = Wedge(way, p - on), b = Wedge(way, q - on);
                if (a >= 0) result.Add(p, Sides[i]);
                if (a >= 0 == b >= 0) continue;
                result.Add(Vector2.Lerp(p, q, a / (a - b)), a >= 0 ? label : Sides[i]);
            }
            return result;
        }

        /// <summary> Moves each side of a convex plot inwards by its own amount. Null if nothing is left. </summary>
        public Plot Inset(Func<int, float> by)
        {
            var result = this;
            for (int i = 0; i < Points.Count && result.Points.Count > 2; i++)
            {
                Vector2 a = Points[i], way = (Points[(i + 1) % Points.Count] - a).normalized;
                if (way == Vector2.zero) continue;
                result = result.Clip(a + new Vector2(-way.y, way.x) * by(Sides[i]), way, Sides[i]);
            }
            return result.Points.Count > 2 && result.Area > 1 ? result : null;
        }

        /// <summary> The narrowest box around it: direction of its long side, and how long and wide it is </summary>
        public (Vector2 way, float length, float width) Box()
        {
            float least = float.MaxValue;
            (Vector2, float, float) best = (Vector2.right, 0, 0);
            for (int i = 0; i < Points.Count; i++)
            {
                var way = (Points[(i + 1) % Points.Count] - Points[i]).normalized;
                if (way == Vector2.zero) continue;
                var side = new Vector2(-way.y, way.x);
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (var p in Points)
                {
                    float a = Vector2.Dot(p, way), b = Vector2.Dot(p, side);
                    a0 = Mathf.Min(a0, a);
                    a1 = Mathf.Max(a1, a);
                    b0 = Mathf.Min(b0, b);
                    b1 = Mathf.Max(b1, b);
                }
                float length = a1 - a0, width = b1 - b0;
                if (length * width >= least) continue;
                least = length * width;
                best = length >= width ? (way, length, width) : (side, width, length);
            }
            return best;
        }

        /// <summary> Splits a convex plot across its long side, again and again, until the pieces are about the size asked for </summary>
        public void Divide(float size, System.Random random, List<Plot> into)
        {
            var (way, length, width) = Box();
            if (Area < size * 1.5f || length < 14f)
            {
                into.Add(this);
                return;
            }
            float middle = 0;
            foreach (var p in Points) middle += Vector2.Dot(p, way) / Points.Count;
            middle += ((float)random.NextDouble() - 0.5f) * 0.2f * length;
            var on = way * middle;
            var across = new Vector2(-way.y, way.x);
            Plot a = Clip(on, across, -1), b = Clip(on, -across, -1);
            // Everyone wants a door to the street: if one half would have none, try the other way round
            if (!a.HasRoad || !b.HasRoad)
            {
                float m = 0;
                foreach (var p in Points) m += Vector2.Dot(p, across) / Points.Count;
                Plot c = Clip(across * m, way, -1), d = Clip(across * m, -way, -1);
                if (c.HasRoad && d.HasRoad && width > 14f) (a, b) = (c, d);
            }
            if (a.Points.Count < 3 || b.Points.Count < 3)
            {
                into.Add(this);
                return;
            }
            a.Divide(size, random, into);
            b.Divide(size, random, into);
        }
    }
}
