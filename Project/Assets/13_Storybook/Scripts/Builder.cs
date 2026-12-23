// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using static ProcGen.Storybook.Openings;

namespace ProcGen.Storybook
{
    /// <summary> Turns what was drawn into stones, tiles, beams, windows and ivy. A piece that falls inside something else is not put </summary>
    public sealed class Builder
    {
        public readonly List<Vector3> Chimneys = new List<Vector3>(), Lamps = new List<Vector3>();
        readonly Mason m; readonly List<Opening> openings = new List<Opening>(); readonly List<float> gates = new List<float>();
        Plan plan; Thing thing;

        static Color C(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, 1f);
        static readonly Color[] Plasters = { C(0xf3e4c4), C(0xf0c9ae), C(0xe9d59a), C(0xf5efe2), C(0xc9d8d6), C(0xe8b9a4) };
        static readonly Color[] Tiles = { C(0xc9603c), C(0x5f7f98), C(0xb84a3a), C(0x7c8a58), C(0x8f5f7a), C(0xd08a42) };
        static readonly Color[] Shutters = { C(0x4d8a86), C(0xb8503f), C(0x5b7fb0), C(0x6d9155), C(0xd29a3c), C(0x8c6a9e) };
        static readonly Color[] Flowers = { C(0xf06a8a), C(0xffd65a), C(0xf4f0ff), C(0xb48cf0), C(0xff8a4a) };
        static readonly Color Rock = C(0xb5aa98), Mortar = C(0x7f7566), Timber = C(0x6e4a30), Pale = C(0xe6d3b0);
        public static readonly Color Green = C(0x6fa044);

        public Builder(Mason mason) { m = mason; }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static Vector3 V(Vector2 p) => new Vector3(p.x, 0f, p.y);
        float H(int a, int b = 0, int c = 0) => Chance(thing.Seed, a, b, c);
        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Tint(int color, Color[] from) => from[((color % from.Length) + from.Length) % from.Length];
        Color Stony(float h) => Shade(Color.Lerp(Rock, h > 0.8f ? C(0xc4a882) : h < 0.15f ? C(0x9aa09c) : Rock, 0.7f), 0.84f + 0.3f * (h * 7.3f % 1f));

        public void Build(Plan in_, Thing t)
        {
            plan = in_; thing = t; Chimneys.Clear(); Lamps.Clear();
            if (t is Body b) { Of(plan, b, openings); Walls(b); if (b.Roof == Roof.Battlements) Battlements(b); else if (b.Round) Cone(b); else Gable(b); foreach (var o in openings) if (o.Door) Door(b, o); else Window(b, o); Ivy(b); Bushes(b); }
            else if (((Line)t).Path) Path((Line)t); else Wall((Line)t);
        }

        // ───────────────────────────── Walls of a body ─────────────────────────────

        bool Open(Body b, int face, float s, float y, float grow)
        {
            foreach (var o in openings) if (o.Face == face && y > o.Y - grow && y < o.Y + o.Tall + grow) { float d = Mathf.Abs(o.S - s); if (b.Round) d = Mathf.Min(d, b.Length(0) - d); if (d < o.Wide * 0.5f + grow) return true; }
            return false;
        }

        void Walls(Body b)
        {
            var plaster = Tint(b.Color, Plasters); bool stone = b.Finish == Finish.Stone; var skin = stone ? Mortar : plaster;
            m.Piece(Mason.Name(1), V(b.At), stone ? Stuff.Plain : Stuff.Plaster, skin);
            if (b.Round)
            {
                const int n = 32; Vector3 P(int i, float y, out Vector3 o) { float a = 2f * Mathf.PI * i / n; o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); return V(b.At, y) + o * b.Wide; }
                for (int i = 0; i < n; i++) { var a = P(i, -0.2f, out var na); var c = P(i + 1, -0.2f, out var nc); m.Quad(a, c, P(i + 1, b.Tall, out _), P(i, b.Tall, out _), (na + nc).normalized); }
            }
            else
                for (int f = 0; f < 4; f++)
                {
                    var p = b.On(f, 0f, out var n2); var q = b.On(f, b.Length(f), out _); var n = V(n2);
                    m.Quad(V(p, -0.2f), V(q, -0.2f), V(q, b.Tall), V(p, b.Tall), n);
                    if (b.Roof == Roof.Tiles && (f % 2 == 1) == b.Along) m.Triangle(V(p, b.Tall), V(q, b.Tall), V((p + q) * 0.5f, b.Tall + b.Rise), n);
                }
            const float row = 0.27f; int rows = Mathf.CeilToInt(b.Tall / row);
            for (int f = 0; f < b.Faces; f++)
            {
                float length = b.Length(f); int count = Mathf.Max(3, Mathf.RoundToInt(length / 0.46f)); float step = length / count;
                for (int r = 0; r < rows; r++)
                {
                    float y = (r + 0.5f) * row; if (y + row * 0.5f > b.Tall + 0.02f) break;
                    for (int i = 0; i < count + (b.Round ? 0 : r % 2); i++)
                    {
                        float s = (i + (r % 2 == 0 ? 0.5f : 0f)) * step, w = step; bool corner = !b.Round && (s < 0.35f || s > length - 0.35f);
                        // On plaster only the foot, the corners, and here and there where it has fallen
                        if (!stone && !(r < 1 || corner && r % 2 == 0 && b.Tall > 1f || r < rows - 2 && Fallen(b, f, s, y))) continue;
                        if (!b.Round) { float a = Mathf.Max(0f, s - w * 0.5f), c = Mathf.Min(length, s + w * 0.5f); s = (a + c) * 0.5f; w = c - a; if (w < 0.08f) continue; }
                        if (Open(b, f, s, y, 0.02f)) continue;
                        var p = b.On(f, s, out var n2); var n = V(n2); if (plan.Within(V(p, y) + n * 0.05f, b, 0.03f)) continue;
                        float h = H(20 + f, r, i); var t = new Vector3(-n.z, 0f, n.x);
                        m.Piece(Mason.Name(20 + f, r, i - count / 2), V(p, y), Stuff.Stone, Stony(h), y * 0.05f).Stone(V(p, y), t * (w * 0.5f - 0.008f), Vector3.up * (row * 0.5f - 0.008f), n * (0.035f + 0.03f * h));
                    }
                }
            }
            if (!stone && !b.Round) Timbers(b);
        }

        bool Fallen(Body b, int f, float s, float y) => Mathf.PerlinNoise(s * 0.55f + b.Seed % 91 + f * 13.7f, y * 0.6f + b.Seed % 57) > 0.71f;

        void Timbers(Body b)
        {
            for (int f = 0; f < 4; f++)
            {
                float length = b.Length(f); var a = b.On(f, 0f, out var n2); var c = b.On(f, length, out _); var n = V(n2) * 0.02f; bool gable = b.Roof == Roof.Tiles && (f % 2 == 1) == b.Along;
                Vector3 At(float s, float y) => V(Vector2.Lerp(a, c, s / length), y) + n;
                void Beam(int name, Vector3 p, Vector3 q, float wide) => m.Piece(Mason.Name(30 + f, name), (p + q) * 0.5f, Stuff.Wood, Shade(Timber, 0.85f + 0.3f * H(31, f, name)), 0.15f).Beam(p, q, n, wide, 0.11f);
                for (int k = 1; k < b.Storeys; k++) Beam(k, At(0f, k * Body.Storey), At(length, k * Body.Storey), 0.17f);
                float top = gable ? 0.07f : b.Roof == Roof.Tiles ? 0.42f : 0.1f; // under the eave, or it would come out through the tiles
                Beam(0, At(0f, b.Tall - top), At(length, b.Tall - top), 0.16f);
                int bays = Mathf.Max(1, Mathf.FloorToInt((length - 0.5f) / 1.65f)); float edge = (length - bays * 1.65f) * 0.5f;
                for (int k = 1; k < b.Storeys; k++)
                {
                    float low = k * Body.Storey + 0.08f, high = k + 1 == b.Storeys ? b.Tall - 0.14f : (k + 1) * Body.Storey - 0.08f;
                    if (k + 1 == b.Storeys) high = b.Tall - top - 0.07f;
                    Beam(100 + k, At(0.08f, low), At(0.08f, high), 0.15f); Beam(110 + k, At(length - 0.08f, low), At(length - 0.08f, high), 0.15f);
                    for (int i = 0; i <= bays; i++) if (edge + i * 1.65f > 0.3f && edge + i * 1.65f < length - 0.3f) Beam(200 + k * 40 + i - bays / 2, At(edge + i * 1.65f, low), At(edge + i * 1.65f, high), 0.12f);
                    // Braces where there is no window
                    for (int i = 0; i < bays; i++)
                    {
                        float mid = edge + (i + 0.5f) * 1.65f; if (Open(b, f, mid, low + 1f, 0f)) continue;
                        bool way = i * 2 < bays; Beam(500 + k * 40 + i - bays / 2, At(mid + (way ? -0.7f : 0.7f), low), At(mid + (way ? 0.7f : -0.7f), high), 0.11f);
                    }
                }
                if (gable && b.Rise > 1.2f)
                {
                    float at = Mathf.Min(0.34f, b.Rise * 0.2f), y = b.Tall + b.Rise * (1f - at * 2f) * 0.98f; bool window = Open(b, f, length * 0.5f, b.Tall + 0.4f, 0f);
                    if (!window) Beam(900, At(length * 0.5f, b.Tall), At(length * 0.5f, b.Tall + b.Rise * 0.97f), 0.13f);
                    foreach (float side in new[] { -1f, 1f }) Beam(901 + (int)side, At(length * (0.5f + side * 0.27f), b.Tall), At(length * (0.5f + side * 0.27f), b.Tall + b.Rise * 0.45f), 0.11f);
                }
            }
        }

        // ───────────────────────────── Roofs ─────────────────────────────

        void Gable(Body b)
        {
            Vector2 u2 = b.Along ? b.X : b.Z, v2 = b.Along ? b.Z : b.X; float half = b.Along ? b.Wide : b.Deep, deep = b.Along ? b.Deep : b.Wide, rise = b.Rise, over = 0.3f;
            float tilt = Mathf.Sqrt(deep * deep + rise * rise), slant = tilt * (1f + Body.Eave / deep); half += over;
            float Sag(float s) => -0.11f * Mathf.Min(1f, half / 4f) * (1f - s * s / (half * half));
            Vector3 On(int side, float s, float t) { float k = t / tilt; return V(b.At + u2 * s + v2 * (side * deep * k), b.Tall + rise * (1f - k) + Sag(s)); } // t goes down from the ridge
            var paint = Tint(b.Color, Tiles); Vector3 along = V(u2);
            const int parts = 8;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 down = (On(side, 0f, 1f) - On(side, 0f, 0f)).normalized, up = Vector3.Cross(along, down); if (up.y < 0f) up = -up;
                m.Piece(Mason.Name(40, side), V(b.At, b.Tall), Stuff.Wood, Shade(Timber, 0.6f), 0.2f);
                for (int i = 0; i < parts; i++) { float s0 = Mathf.Lerp(-half, half, i / (float)parts), s1 = Mathf.Lerp(-half, half, (i + 1f) / parts); m.Quad(On(side, s0, 0f), On(side, s1, 0f), On(side, s1, slant), On(side, s0, slant), up); }
                int rows = Mathf.CeilToInt(slant / 0.27f), count = Mathf.CeilToInt(half * 2f / 0.31f); float high = slant / rows, wide = half * 2f / count;
                for (int r = 0; r < rows; r++)
                    for (int i = 0; i < count + (r + 1) % 2; i++)
                    {
                        float s = -half + (i + (r % 2 == 0 ? 0f : 0.5f)) * wide, w = wide; float a = Mathf.Max(-half, s - w * 0.5f), c = Mathf.Min(half, s + w * 0.5f); s = (a + c) * 0.5f; w = c - a; if (w < 0.05f) continue;
                        float h = H(41 + side, r, i - count / 2), t = slant - (r + 0.5f) * high; var p = On(side, s, t);
                        if (plan.Within(p + up * 0.08f, b, 0.06f)) continue;
                        var lay = (down + up * 0.16f).normalized; var top = Vector3.Cross(along, lay); if (top.y < 0f) top = -top;
                        var turn = Quaternion.AngleAxis((h - 0.5f) * 5f, top); Vector3 x = turn * along * (w * 0.5f - 0.006f), d = turn * lay * (high * 0.62f), o = p + top * (0.045f + 0.02f * h);
                        m.Piece(Mason.Name(41 + side, r, i - count / 2), p, Stuff.Stone, Tile(paint, h), 0.25f + r * 0.035f);
                        m.Quad(o - x - d, o + x - d, o + x + d, o - x + d, top); m.Quad(o - x + d, o + x + d, o + x + d - top * 0.06f, o - x + d - top * 0.06f, lay); m.Quad(o + x - d, o + x + d, o + x + d - top * 0.06f, o + x - d - top * 0.06f, along); m.Quad(o - x - d, o - x + d, o - x + d - top * 0.06f, o - x - d - top * 0.06f, -along);
                    }
                // Boards at both ends
                foreach (int end in new[] { -1, 1 }) m.Piece(Mason.Name(44, side, end), On(side, end * half, slant * 0.5f), Stuff.Wood, Shade(Timber, 1.1f), 0.3f).Beam(On(side, end * half, -0.02f), On(side, end * half, slant + 0.03f), along * end, 0.17f, 0.09f);
            }
            int caps = Mathf.CeilToInt(half * 2f / 0.36f);
            for (int i = 0; i < caps; i++)
            {
                float s = -half + (i + 0.5f) * half * 2f / caps; var p = On(1, s, 0f) + Vector3.up * 0.05f; if (plan.Within(p, b)) continue;
                m.Piece(Mason.Name(45, i - caps / 2), p, Stuff.Stone, Tile(paint, H(45, i)) * 0.92f, 0.45f).Box(p, along * (half / caps * 1.06f), Vector3.up * 0.07f + V(v2) * 0.07f, Vector3.up * 0.07f - V(v2) * 0.07f);
            }
            float place = (H(46) < 0.5f ? -0.5f : 0.5f) * (half - over); var foot = b.At + u2 * place + v2 * 0.28f; float head = b.Tall + rise + 0.62f;
            if (H(47) < 0.85f && !plan.Within(V(foot, head - 0.3f), b)) Chimney(foot, V(u2), V(v2), b.Tall + rise * 0.55f, head);
        }

        Color Tile(Color paint, float h) => Shade(Color.Lerp(paint, h > 0.9f ? C(0xe0b070) : h < 0.1f ? C(0x6f7a4a) : paint, 0.55f), 0.78f + 0.42f * (h * 5.7f % 1f));

        void Chimney(Vector2 at, Vector3 x, Vector3 z, float low, float high)
        {
            int rows = Mathf.CeilToInt((high - low) / 0.2f);
            for (int r = 0; r < rows; r++)
            {
                float y = low + (r + 0.5f) * 0.2f, grow = r == rows - 2 ? 0.05f : 0f;
                for (int k = 0; k < 2; k++) { var side = (r % 2 == 0 ? x : z) * (k * 2 - 1) * (0.14f + grow * 0.5f); Vector3 a = (r % 2 == 0 ? x : z) * (0.135f + grow * 0.5f), c = (r % 2 == 0 ? z : x) * (0.27f + grow); m.Piece(Mason.Name(48, r, k), V(at, y), Stuff.Stone, Shade(Stony(H(48, r, k)), 0.95f), 0.5f + r * 0.04f).Box(V(at, y) + side, a, Vector3.up * 0.093f, c); }
            }
            m.Piece(Mason.Name(49), V(at, high), Stuff.Plain, C(0xb96a48), 0.8f).Box(V(at, high + 0.12f), x * 0.11f, Vector3.up * 0.13f, z * 0.11f);
            Chimneys.Add(V(at, high + 0.28f));
        }

        void Cone(Body b)
        {
            float rise = b.Rise, wide = b.Wide + 0.34f; var paint = Tint(b.Color, Tiles);
            // A witch's hat: flatter at the eave
            (float r, float y) At(float t) => (wide * Mathf.Pow(1f - t, 1.12f), b.Tall - 0.2f + (rise + 0.2f) * t);
            const int around = 28; m.Piece(Mason.Name(50), V(b.At, b.Tall), Stuff.Wood, Shade(Timber, 0.6f), 0.2f);
            for (int k = 0; k < 6; k++)
                for (int i = 0; i < around; i++)
                {
                    var (r0, y0) = At(k / 6f); var (r1, y1) = At((k + 1) / 6f); Vector3 P(int j, float r, float y) { float a = 2f * Mathf.PI * j / around; return V(b.At, y) + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }
                    m.Quad(P(i, r0, y0), P(i + 1, r0, y0), P(i + 1, r1, y1), P(i, r1, y1), (P(i, 1f, 0.5f) - V(b.At)).normalized);
                }
            int rows = Mathf.CeilToInt(Mathf.Sqrt(rise * rise + wide * wide) / 0.26f);
            for (int r = 0; r < rows; r++)
            {
                float t = (r + 0.5f) / rows; var (radius, y) = At(t); var (r2, y2) = At(Mathf.Min(1f, t + 0.02f)); int count = Mathf.Max(5, Mathf.RoundToInt(2f * Mathf.PI * radius / 0.31f)); float high = 0.27f;
                for (int i = 0; i < count; i++)
                {
                    float a = 2f * Mathf.PI * (i + 0.5f * (r % 2)) / count, h = H(51, r, i); var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var p = V(b.At, y) + out_ * radius; if (plan.Within(p + out_ * 0.05f, b, 0.05f)) continue;
                    var x = new Vector3(-out_.z, 0f, out_.x); var down = (out_ * (radius - r2) + Vector3.up * (y - y2)).normalized; var top = Vector3.Cross(x, down); if (Vector3.Dot(top, out_) < 0f) top = -top; down = (down + top * 0.16f).normalized;
                    float w = Mathf.PI * radius / count; Vector3 o = p + top * (0.05f + 0.02f * h), d = down * high * 0.62f, xl = x * (w - 0.005f), xh = x * Mathf.Max(0.01f, w * (1f - 0.12f / Mathf.Max(0.12f, radius)));
                    m.Piece(Mason.Name(51, r, i), p, Stuff.Stone, Tile(paint, h), 0.25f + r * 0.035f);
                    m.Quad(o - xh - d, o + xh - d, o + xl + d, o - xl + d, top); m.Quad(o - xl + d, o + xl + d, o + xl + d - top * 0.06f, o - xl + d - top * 0.06f, down);
                }
            }
            var tip = V(b.At, b.Tall + rise); if (plan.Within(tip, b)) return;
            m.Piece(Mason.Name(52), tip, Stuff.Plain, C(0xd8a93e), 0.7f); m.Ball(tip + Vector3.up * 0.06f, 0.1f, 0.1f, 0.1f); m.Beam(tip, tip + Vector3.up * 0.95f, Vector3.right, 0.045f, 0.045f);
            m.As(Stuff.Cloth, Tint(b.Color + 2, Shutters)); for (int i = 0; i < 6; i++) { float a = i * 0.13f + 0.02f, c = a + 0.13f, ha = 0.17f * (1f - i / 6f) + 0.03f, hc = 0.17f * (1f - (i + 1) / 6f) + 0.03f; var q = tip + Vector3.up * 0.74f; m.Quad(q + new Vector3(a, -ha, 0f), q + new Vector3(c, -hc, 0f), q + new Vector3(c, hc, 0f), q + new Vector3(a, ha, 0f), Vector3.back, c); }
        }

        void Battlements(Body b)
        {
            m.Piece(Mason.Name(60), V(b.At, b.Tall), Stuff.Stone, Shade(Rock, 0.85f), 0.2f); float y = b.Tall - 0.03f;
            if (b.Round) for (int i = 0; i < 24; i++) { Vector3 P(int j) { float a = 2f * Mathf.PI * j / 24f; return V(b.At, y) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * b.Wide; } m.Triangle(V(b.At, y), P(i), P(i + 1), Vector3.up); }
            else m.Quad(V(b.World(-b.Wide, -b.Deep), y), V(b.World(b.Wide, -b.Deep), y), V(b.World(b.Wide, b.Deep), y), V(b.World(-b.Wide, b.Deep), y), Vector3.up);
            for (int f = 0; f < b.Faces; f++)
            {
                float length = b.Length(f); int n = Mathf.Max(2, Mathf.RoundToInt(length / 0.42f)); if (b.Round && n % 2 == 1) n++; float w = length / n;
                for (int i = 0; i < n; i++)
                {
                    var p = b.On(f, (i + 0.5f) * w, out var n2); Vector3 o = V(n2), t = new Vector3(-o.z, 0f, o.x); if (plan.Within(V(p, b.Tall + 0.1f), b)) continue;
                    m.Piece(Mason.Name(61 + f, 0, i - n / 2), V(p, y), Stuff.Stone, Stony(H(61 + f, i)), 0.3f).Box(V(p, b.Tall + 0.06f) + o * 0.03f, t * (w * 0.5f - 0.008f), Vector3.up * 0.13f, o * 0.17f);
                    if (i % 2 == 0) m.Piece(Mason.Name(61 + f, 1, i - n / 2), V(p, y), Stuff.Stone, Stony(H(62 + f, i)), 0.4f).Box(V(p, b.Tall + 0.36f) + o * 0.02f, t * (w * 0.5f + 0.02f), Vector3.up * 0.18f, o * 0.15f);
                }
            }
        }

        // ───────────────────────────── Doors and windows ─────────────────────────────

        void Window(Body b, in Opening o)
        {
            int name = Mason.Name(o.Face, o.Storey, o.Bay - (b.Round ? 0 : Mathf.Max(1, Mathf.FloorToInt((b.Length(o.Face) - 0.5f) / 1.65f)) / 2)); var p = b.On(o.Face, o.S, out var n2); Vector3 n = V(n2), x = new Vector3(-n.z, 0f, n.x), y = Vector3.up, c = V(p, o.Y + o.Tall * 0.5f); float w = o.Wide * 0.5f, h = o.Tall * 0.5f, r = H(70, o.Face, name);
            bool stone = b.Finish == Finish.Stone; var frame = stone ? Shade(Pale, 0.85f) : Pale; float wait = 0.3f + o.Y * 0.05f; var g = c + n * 0.075f;
            m.Piece(Mason.Name(70, name), c, Stuff.Light, new Color(1f, 0.8f, 0.5f, r), wait); m.Quad(g - x * w - y * h, g + x * w - y * h, g + x * w + y * h, g - x * w + y * h, n);
            m.As(stone ? Stuff.Stone : Stuff.Wood, frame); var q = c + n * 0.06f;
            foreach (int s in new[] { -1, 1 }) { m.Box(q + x * (s * (w + 0.03f)), x * 0.055f, y * (h + 0.05f), n * 0.07f, false); m.Box(q + y * (s * (h + 0.03f)), x * (w + 0.085f), y * 0.055f, n * 0.07f, false); }
            m.As(Stuff.Wood, Pale); m.Box(g, x * 0.018f, y * h, n * 0.02f, false); m.Box(g + y * h * 0.2f, x * w, y * 0.018f, n * 0.02f, false);
            m.As(Stuff.Stone, Shade(Rock, 1.05f)); m.Box(c - y * (h + 0.1f) + n * 0.09f, x * (w + 0.14f), y * 0.04f, n * 0.1f, false);
            if (b.Round || o.Storey == 99) return;
            m.As(Stuff.Wood, Tint(b.Color, Shutters)); foreach (int s in new[] { -1, 1 }) { var e = c + x * (s * (w + 0.26f)) + n * 0.05f; m.Box(e, x * 0.16f, y * h, n * 0.022f, false); for (int k = -1; k <= 1; k += 2) m.Box(e + y * k * h * 0.55f, x * 0.13f, y * 0.035f, n * 0.04f, false); }
            if (r < 0.45f) return;
            var box = c - y * (h + 0.05f) + n * 0.2f; m.As(Stuff.Wood, Timber).Box(box, x * (w + 0.02f), y * 0.08f, n * 0.09f);
            for (int k = 0; k < 9; k++) { float a = H(71, name, k), d = H(72, name, k); var e = box + x * ((k - 4) * w * 0.24f) + y * (0.1f + 0.09f * a) + n * (0.06f * (d - 0.5f)); m.As(Stuff.Leaf, k % 2 == 0 ? Green : Tint((int)(r * 97f) + (k > 5 ? 1 : 0), Flowers)); m.Ball(e, 0.075f, 0.07f, 0.075f, 6, 0.02f); }
        }

        void Door(Body b, in Opening o)
        {
            int name = b.Round ? 0 : o.Face; var p = b.On(o.Face, o.S, out var n2); Vector3 n = V(n2), x = new Vector3(-n.z, 0f, n.x), y = Vector3.up, f = V(p); float w = o.Wide * 0.5f, spring = o.Tall - w;
            m.Piece(Mason.Name(80, name), f, Stuff.Wood, Tint(b.Color, Shutters), 0.25f);
            for (int i = 0; i < 6; i++) { float a = -w + (i + 0.5f) * o.Wide / 6f, h = spring + Mathf.Sqrt(Mathf.Max(0f, w * w - a * a)); m.As(Stuff.Wood, Shade(Tint(b.Color, Shutters), 0.82f + 0.3f * H(81, name, i))).Box(f + x * a + y * h * 0.5f + n * 0.05f, x * (o.Wide / 12f - 0.006f), y * h * 0.5f, n * 0.035f, false); }
            m.As(Stuff.Plain, C(0x3f3a38)); foreach (float h in new[] { 0.5f, 1.35f }) m.Box(f + y * h + n * 0.09f - x * 0.08f, x * (w - 0.1f), y * 0.03f, n * 0.012f, false); m.As(Stuff.Plain, C(0xe0b64c)).Ball(f + x * (w - 0.14f) + y * 0.95f + n * 0.13f, 0.045f, 0.045f, 0.045f, 6);
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++) { float h = spring / 4f; m.As(Stuff.Stone, Stony(H(82, k, s + 1))).Stone(f + x * (s * (w + 0.1f + 0.03f * (k % 2))) + y * (h * (k + 0.5f)), x * (0.11f + 0.03f * (k % 2)), y * (h * 0.5f - 0.008f), n * 0.13f); }
            for (int k = 0; k < 9; k++) { float a = Mathf.PI * (k + 0.5f) / 9f; Vector3 r = x * Mathf.Cos(a) + y * Mathf.Sin(a), t = y * Mathf.Cos(a) - x * Mathf.Sin(a); m.As(Stuff.Stone, Stony(H(83, k))).Stone(f + y * spring + r * (w + 0.12f + (k == 4 ? 0.04f : 0f)), t * ((w + 0.12f) * Mathf.PI / 18f - 0.006f), r * (0.12f + (k == 4 ? 0.04f : 0f)), n * 0.13f); }
            m.As(Stuff.Stone, Shade(Rock, 0.95f)).Box(f + n * 0.3f + y * 0.03f, x * (w + 0.16f), y * 0.06f, n * 0.28f);
            var lamp = f + x * (w + 0.42f) + y * 1.75f + n * 0.2f; if (plan.Within(lamp, b, -0.1f)) return;
            m.As(Stuff.Plain, C(0x3f3a38)); m.Beam(lamp + y * 0.17f - n * 0.2f, lamp + y * 0.17f, y, 0.03f, 0.03f); Lantern(lamp);
        }

        void Lantern(Vector3 at) { m.As(Stuff.Light, new Color(1f, 0.78f, 0.42f, 1f)).Box(at, Vector3.right * 0.065f, Vector3.up * 0.09f, Vector3.forward * 0.065f); m.As(Stuff.Plain, C(0x3f3a38)); m.Box(at + Vector3.up * 0.115f, Vector3.right * 0.09f, Vector3.up * 0.022f, Vector3.forward * 0.09f); m.Box(at - Vector3.up * 0.1f, Vector3.right * 0.08f, Vector3.up * 0.018f, Vector3.forward * 0.08f); Lamps.Add(at); }

        // ───────────────────────────── What grows ─────────────────────────────

        void Leaves(int name, int count, System.Func<float, float, (Vector3 at, Vector3 n)?> on, float wide, float tall, Color paint)
        {
            for (int i = 0; i < count; i++)
            {
                // Narrow at the foot, spread out and thin at the top
                float up = Mathf.Pow(H(name, i, 1), 0.8f), across = (H(name, i, 2) - 0.5f) + 0.4f * Mathf.Sin(up * 5f + H(name) * 6f) * up; if (H(name, i, 3) > 1.15f - up * 0.75f) continue;
                var p = on(across * wide * (0.35f + up * 0.9f), up * tall); if (p == null) continue; var (at, n) = p.Value;
                var j = new Vector3(H(name, i, 4) - 0.5f, H(name, i, 5) - 0.2f, H(name, i, 6) - 0.5f); float h = H(name, i, 7);
                m.Piece(Mason.Name(name, i), at, Stuff.Leaf, Shade(paint, 0.72f + 0.5f * h), 0.5f + up * 0.9f); m.Leaf(at + n * (0.05f + 0.07f * h), (n + j * 0.9f).normalized, (n + j * 0.5f + Vector3.up * 0.25f).normalized, 0.085f + 0.05f * h, h * 40f, 0.03f);
            }
        }

        void Ivy(Body b)
        {
            for (int k = 0; k < (b.Round ? 2 : 3); k++)
            {
                if (H(90, k) > 0.62f) continue;
                int f = b.Round ? 0 : (int)(H(91, k) * 4f); float s = b.Length(f) * (b.Round ? H(92, k) : H(92, k) < 0.5f ? 0.12f : 0.88f); var paint = H(93, k) > 0.8f ? C(0xc0563a) : Color.Lerp(Green, C(0x4f8a4a), H(94, k));
                Leaves(95 + k, 420, (a, y) =>
                {
                    float at = s + a; if (!b.Round && (at < 0.02f || at > b.Length(f) - 0.02f) || Open(b, f, at, y, 0.07f)) return null;
                    var p = b.On(f, at, out var n); return y > b.Tall - 0.05f || plan.Within(V(p, y) + V(n) * 0.05f, b) ? ((Vector3, Vector3)?)null : (V(p, y), V(n));
                }, 1.9f, Mathf.Min(b.Tall * 0.96f, 2.2f + 3f * H(98, k)), paint);
            }
        }

        bool Clear(Vector2 p, float room) { foreach (var b in plan.Bodies) if (b != thing && b.Distance(p) < room) return false; foreach (var l in plan.Lines) if (l != thing && l.Distance(p) < room + (l.Path ? Line.PathWide * 0.5f : 0.2f)) return false; return true; }

        void Bushes(Body b)
        {
            for (int f = 0; f < b.Faces; f++)
                for (int i = 0; i < Mathf.FloorToInt(b.Length(f) / 0.75f); i++)
                {
                    if (H(110 + f, i) > 0.4f) continue; float s = (i + 0.5f) * 0.75f, size = 0.2f + 0.17f * H(114, f, i); if (Open(b, f, s, 0.3f, 0.3f)) continue;
                    var p = b.On(f, s, out var n); p += n * (0.12f + size * 0.6f); if (Clear(p, 0.15f)) Bush(Mason.Name(110 + f, i), p, size);
                }
        }

        void Bush(int name, Vector2 p, float size)
        {
            float h = Chance(name, 1); var paint = Shade(Color.Lerp(Green, C(0x8fb04a), h), 0.85f); m.Piece(name, V(p), Stuff.Leaf, paint, 0.6f); var bloom = Tint((int)(h * 50f), Flowers); bool flowers = Chance(name, 2) < 0.6f;
            int n = 46; for (int i = 0; i < n; i++) { float a = i * 2.4f, y = 1f - (i + 0.5f) / n * 1.05f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)); var o = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); bool f = flowers && i % 5 == 0; m.As(Stuff.Leaf, f ? bloom : Shade(paint, 0.8f + 0.4f * Chance(name, 3, i))); m.Leaf(V(p, size * 0.55f) + new Vector3(o.x * size, o.y * size * 0.85f, o.z * size) * (f ? 1.1f : 1f), (o + new Vector3(Chance(name, 4, i) - 0.5f, 0.3f, Chance(name, 5, i) - 0.5f)).normalized, o, f ? size * 0.2f : size * 0.42f, i, 0.02f); }
        }

        // ───────────────────────────── Lines ─────────────────────────────

        void Wall(Line l)
        {
            Gates(plan, l, gates); var pts = l.Smooth; float whole = 0f; for (int i = 0; i + 1 < pts.Count; i++) whole += (pts[i + 1] - pts[i]).magnitude;
            Vector2 On(float s, out Vector2 n) { float k = Mathf.Clamp(s / whole, 0f, 0.99999f) * (pts.Count - 1); int i = (int)k; var a = pts[Mathf.Max(0, i - 1)]; var b = pts[Mathf.Min(pts.Count - 1, i + 2)]; var d = (b - a).normalized; n = new Vector2(d.y, -d.x); return Vector2.Lerp(pts[i], pts[i + 1], k - i); }
            const float row = 0.27f, spring = GateTall - GateWide * 0.5f; int rows = Mathf.Max(2, Mathf.RoundToInt(l.Tall / row)), count = Mathf.Max(1, Mathf.RoundToInt(whole / 0.46f)); float step = whole / count, tall = rows * row; bool high = l.Tall > 1.7f;
            bool Gate(float s, float y, float grow) { foreach (float g in gates) { float d = Mathf.Abs(s - g); if (d < GateWide * 0.5f + grow && (y < spring || d * d + (y - spring) * (y - spring) < (GateWide * 0.5f + grow) * (GateWide * 0.5f + grow))) return true; } return false; }
            for (int r = 0; r < rows + (high ? 2 : 1); r++)
                for (int i = 0; i < count + (r % 2); i++)
                {
                    bool cap = r >= rows; if (cap && high && r == rows + 1 && i % 2 == 1) continue;
                    float s = (i + (r % 2 == 0 ? 0.5f : 0f)) * step, w = step, a0 = Mathf.Max(0f, s - w * 0.5f), c0 = Mathf.Min(whole, s + w * 0.5f); s = (a0 + c0) * 0.5f; w = c0 - a0; if (w < 0.08f) continue;
                    float y = (r + 0.5f) * row, tallOf = row; if (Gate(s, y, 0.12f)) continue;
                    var p = On(s, out var n2); Vector3 n = V(n2), t = new Vector3(-n.z, 0f, n.x); if (plan.Within(V(p, y), l, 0.05f)) continue;
                    float h = H(120, r, i), thick = Line.Thick * 0.5f + (r == rows ? 0.07f : 0f) + (r == 0 ? 0.05f : 0f) + 0.025f * h;
                    m.Piece(Mason.Name(120, r, i), V(p, y), Stuff.Stone, Stony(h), r * 0.045f); Vector3 x = t * (w * 0.5f + 0.004f), u = Vector3.up * (tallOf * 0.5f - 0.007f); m.Stone(V(p, y), x, u, n * thick); m.Stone(V(p, y), x, u, -n * thick);
                }
            // The arch over each path, stone by stone
            for (int g = 0; g < gates.Count; g++)
            {
                var p = On(gates[g], out var n2); Vector3 n = V(n2), x = new Vector3(-n.z, 0f, n.x), y = Vector3.up; if (plan.Within(V(p, 1f), l)) continue; float w = GateWide * 0.5f; m.Piece(Mason.Name(130, (int)(gates[g] / 3f)), V(p), Stuff.Stone, Rock, 0.2f);
                for (int k = 0; k < 11; k++) { float a = Mathf.PI * (k + 0.5f) / 11f; Vector3 r = x * Mathf.Cos(a) + y * Mathf.Sin(a), t = y * Mathf.Cos(a) - x * Mathf.Sin(a); float key = k == 5 ? 0.06f : 0f; m.As(Stuff.Stone, Shade(Stony(H(131, k)), 1.06f)); foreach (int side in new[] { -1, 1 }) m.Stone(V(p, spring) + r * (w + 0.15f + key), t * ((w + 0.15f) * Mathf.PI / 22f - 0.004f), r * (0.16f + key), n * (side * (Line.Thick * 0.5f + 0.07f))); }
                for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++) { float h = spring / 4f; m.As(Stuff.Stone, Shade(Stony(H(132, k, s + 1)), 1.06f)); foreach (int side in new[] { -1, 1 }) m.Stone(V(p, h * (k + 0.5f)) + x * (s * (w + 0.13f + 0.04f * (k % 2))), x * (0.16f + 0.04f * (k % 2)), y * (h * 0.5f - 0.006f), n * (side * (Line.Thick * 0.5f + 0.07f))); }
                var lamp = V(p, tall * 0.5f + 0.45f) + x * (w + 0.55f) + n * (Line.Thick * 0.5f + 0.2f); if (!plan.Within(lamp, l)) { m.As(Stuff.Plain, C(0x3f3a38)).Beam(lamp + y * 0.17f - n * 0.2f, lamp + y * 0.17f, y, 0.03f, 0.03f); Lantern(lamp); }
            }
            for (int k = 0; k < Mathf.CeilToInt(whole / 4f); k++)
            {
                if (H(140, k) > 0.6f) continue; float s = (k + H(141, k)) * 4f; float side = H(142, k) < 0.5f ? 1f : -1f;
                Leaves(150 + k, 260, (a, y) => { float at = s + a; if (at < 0f || at > whole || Gate(at, y, 0.25f)) return null; var p = On(at, out var n); p += n * (side * Line.Thick * 0.5f); return plan.Within(V(p, y), l) ? ((Vector3, Vector3)?)null : (V(p, y), V(n) * side); }, 1.8f, tall * (0.7f + 0.35f * H(143, k)), Color.Lerp(Green, C(0x4f8a4a), H(144, k)));
            }
            for (int i = 0; i < Mathf.FloorToInt(whole / 1.1f); i++) { if (H(160, i) > 0.35f || Gate(i * 1.1f, 0.2f, 0.4f)) continue; var p = On(i * 1.1f, out var n); p += n * ((H(161, i) < 0.5f ? 1f : -1f) * 0.45f); if (Clear(p, 0.2f)) Bush(Mason.Name(160, i), p, 0.2f + 0.14f * H(162, i)); }
        }

        void Path(Line l)
        {
            var pts = l.Smooth; float at = 0f; int lamps = 0;
            for (int i = 1; i + 1 < pts.Count; i++)
            {
                at += (pts[i] - pts[i - 1]).magnitude; var d = (pts[i + 1] - pts[i - 1]).normalized; var n = new Vector2(d.y, -d.x);
                foreach (int side in new[] { -1, 1 })
                {
                    float h = H(170 + side, i); if (h > 0.42f) continue; var p = pts[i] + n * (side * (Line.PathWide * 0.5f + 0.02f + 0.12f * h)); if (!Clear(p, 0.05f)) continue; float w = 0.07f + 0.17f * h; var turn = Quaternion.Euler(0f, h * 900f, 0f);
                    m.Piece(Mason.Name(170 + side, i), V(p), Stuff.Stone, Stony(h * 2.3f), i * 0.012f).Stone(V(p, 0.02f), turn * Vector3.right * w, turn * Vector3.forward * w * 0.8f, Vector3.up * 0.05f, 0.03f);
                }
                if (at < 3f + lamps * 6.5f) continue; lamps++; var q = pts[i] + n * ((lamps % 2 == 0 ? 1f : -1f) * (Line.PathWide * 0.5f + 0.32f)); if (!Clear(q, 0.45f)) continue;
                m.Piece(Mason.Name(180, lamps), V(q), Stuff.Wood, Timber, 0.3f + i * 0.012f).Beam(V(q), V(q, 1.65f), Vector3.right, 0.09f, 0.09f); m.Beam(V(q, 1.6f), V(q, 1.6f) + V(-n) * (lamps % 2 == 0 ? 0.32f : -0.32f), Vector3.up, 0.05f, 0.05f); Lantern(V(q, 1.42f) + V(-n) * (lamps % 2 == 0 ? 0.27f : -0.27f));
            }
        }
    }
}
