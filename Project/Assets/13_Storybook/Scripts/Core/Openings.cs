// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace ProcGen.Storybook
{
    /// <summary> A door or a window: which face, how far along it, how high its foot is </summary>
    public struct Opening { public bool Door; public int Face, Storey, Bay; public float S, Y, Wide, Tall; }

    /// <summary> Where doors, windows and gates go. Nobody places them: they are asked again each time something changes </summary>
    public static class Openings
    {
        public const float DoorWide = 0.95f, DoorTall = 1.95f, WindowWide = 0.72f, WindowTall = 1.02f, GateWide = 1.7f, GateTall = 1.75f;

        /// <summary> The same number for the same question always, so what is not touched does not change </summary>
        public static float Chance(int seed, int a, int b = 0, int c = 0) { unchecked { uint h = (uint)(seed * 374761393 + a * 668265263 + b * 1274126177 + c * 2147483629); h = (h ^ h >> 13) * 1274126177u; h = (h ^ h >> 15) * 2246822519u; return (h ^ h >> 16) / 4294967296f; } }

        static readonly List<(float a, float b)> crossings = new List<(float, float)>();

        public static void Of(Plan plan, Body body, List<Opening> found)
        {
            found.Clear(); bool reached = false;
            foreach (var l in plan.Lines)
            {
                if (!l.Path) continue;
                var p = l.Smooth; bool was = body.Distance(p[0]) < 0f;
                for (int i = 1; i < p.Count; i++) { bool now = body.Distance(p[i]) < 0f; if (now != was) reached |= Door(plan, body, (p[i] + p[i - 1]) * 0.5f, found); was = now; }
                foreach (var end in new[] { p[0], p[p.Count - 1] }) { float d = body.Distance(end); if (d >= 0f && d < 1.2f) reached |= Door(plan, body, end, found); }
            }
            // Without a path it has a door all the same, on the first side that is free
            if (!reached)
                for (int k = 0, first = (int)(Chance(body.Seed, 5) * 4f); k < (body.Round ? 6 : 4) && !reached; k++)
                {
                    int face = body.Round ? 0 : (first + k) % 4; float s = body.Round ? body.Length(0) * ((first + k) % 6) / 6f : body.Length(face) * 0.5f;
                    reached = Door(plan, body, body.On(face, s, out _), found);
                }
            for (int f = 0; f < body.Faces; f++)
            {
                float long_ = body.Length(f); int bays = body.Round ? Mathf.Max(3, Mathf.FloorToInt(long_ / 2.6f)) : Mathf.Max(1, Mathf.FloorToInt((long_ - 0.5f) / 1.65f));
                if (!body.Round && long_ < WindowWide + 0.7f) continue;
                for (int k = 0; k < body.Storeys; k++)
                    for (int b = 0; b < bays; b++)
                    {
                        // Counted from the middle, so stretching a house adds windows at its ends and leaves the others alone
                        if (Chance(body.Seed, f, k, b) < (body.Round ? 0.35f : 0.12f)) continue;
                        float step = body.Round ? long_ / bays : 1.65f, s = body.Round ? (b + 0.5f * (k % 2)) * step : long_ * 0.5f + (b - (bays - 1) * 0.5f) * step;
                        var o = new Opening { Face = f, Storey = k, Bay = b, S = s, Y = k * Body.Storey + 0.92f, Wide = body.Round ? 0.5f : WindowWide, Tall = WindowTall };
                        if (o.Y + o.Tall + 0.2f > body.Tall) continue;
                        if (Free(plan, body, o, found)) found.Add(o);
                    }
                // One more under the ridge
                if (!body.Round && body.Roof == Roof.Tiles && (f % 2 == 1) == body.Along && body.Rise > 1.7f)
                {
                    var o = new Opening { Face = f, Storey = 99, S = long_ * 0.5f, Y = body.Tall + 0.15f, Wide = 0.55f, Tall = 0.75f };
                    if (Free(plan, body, o, found)) found.Add(o);
                }
            }
        }

        static bool Door(Plan plan, Body body, Vector2 near, List<Opening> found)
        {
            body.Nearest(near, out int face, out float s); float long_ = body.Length(face), side = DoorWide * 0.5f + 0.28f;
            if (!body.Round) { if (long_ < side * 2f) return false; s = Mathf.Clamp(s, side, long_ - side); }
            foreach (var o in found) if (o.Door && o.Face == face && Apart(body, face, o.S, s) < DoorWide + 0.3f) return true; // it already leads there
            var door = new Opening { Door = true, Face = face, S = s, Wide = DoorWide, Tall = DoorTall };
            if (!Free(plan, body, door, found)) return false;
            found.Add(door); return true;
        }

        static float Apart(Body body, int face, float a, float b) { float d = Mathf.Abs(a - b); return body.Round ? Mathf.Min(d, body.Length(face) - d) : d; }

        static bool Free(Plan plan, Body body, in Opening o, List<Opening> found)
        {
            foreach (var other in found) if (other.Face == o.Face && Apart(body, o.Face, other.S, o.S) < (other.Wide + o.Wide) * 0.5f + 0.3f && other.Y < o.Y + o.Tall + 0.1f && o.Y < other.Y + other.Tall + 0.1f) return false;
            for (int i = -1; i <= 1; i++)
            {
                var p = body.On(o.Face, o.S + i * (o.Wide * 0.5f + 0.12f), out var n);
                foreach (float out_ in new[] { 0.06f, 0.5f })
                {
                    if (i != 0 && out_ > 0.1f) continue;
                    var q = p + n * out_;
                    for (int j = 0; j <= 2; j++) if (plan.Within(new Vector3(q.x, Mathf.Max(0.05f, o.Y + o.Tall * j * 0.5f), q.y), body)) return false;
                    foreach (var l in plan.Lines) if (!l.Path && o.Y < l.Tall && l.Distance(q) < Line.Thick * 0.5f + 0.06f) return false;
                }
            }
            return true;
        }

        /// <summary> Metres along a wall where paths go through it </summary>
        public static void Gates(Plan plan, Line wall, List<float> found)
        {
            found.Clear();
            foreach (var l in plan.Lines)
            {
                if (!l.Path) continue;
                Plan.Cross(wall, l, crossings);
                foreach (var (a, _) in crossings) { bool near = false; foreach (float g in found) near |= Mathf.Abs(g - a) < GateWide + 0.3f; if (!near) found.Add(a); }
            }
        }
    }
}
