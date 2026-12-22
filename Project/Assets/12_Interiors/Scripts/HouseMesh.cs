// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.Interiors
{
    public enum Stuff { Plain, Boards, Tiles, Grass, Wall, Lamp, Cloth, Paving, Wood, Glass, Shade }

    /// <summary> Flat quads that know what they are made of and which room they are in </summary>
    public class HouseMesh
    {
        protected readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        protected readonly List<Color> colors = new List<Color>();
        protected readonly List<Vector4> kinds = new List<Vector4>(), rooms = new List<Vector4>();
        protected readonly List<int> triangles = new List<int>();
        public int Room = -1; public Vector4 Walls;
        public int Triangles => triangles.Count / 3;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetUVs(0, kinds); mesh.SetUVs(1, rooms); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary> Corners clockwise as seen from the side it faces. Colours as they are picked on a screen </summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Stuff stuff = Stuff.Plain)
        {
            int first = positions.Count; Vector3 n = Vector3.Cross(b - a, c - a).normalized; float alpha = color.a; color = color.linear; color.a = alpha;
            for (int i = 0; i < 4; i++)
            {
                positions.Add(i == 0 ? a : i == 1 ? b : i == 2 ? c : d); normals.Add(n); colors.Add(color); rooms.Add(Walls);
                kinds.Add(new Vector4((int)stuff, Room, i == 0 || i == 1 ? -1 : 1, i == 0 || i == 3 ? -1 : 1));
            }
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        }

        // A frame to build in: x to the side of a piece and z to its front
        Vector3 origin, right = Vector3.right, front = Vector3.forward;
        public void Frame(Vector3 at, Vector3 side, Vector3 way) { origin = at; right = side; front = way; }
        public Vector3 In(float x, float y, float z) => origin + right * x + Vector3.up * y + front * z;

        /// <summary> A box by the middle of its base. The one below has no underside </summary>
        public void Box(float x, float y, float z, float wide, float high, float deep, Color color, Stuff stuff = Stuff.Plain, float slope = 0f)
        {
            float w = wide / 2f, d = deep / 2f, tw = w - slope, td = d - slope;
            Vector3 a = In(x - w, y, z - d), b = In(x - w, y, z + d), c = In(x + w, y, z + d), e = In(x + w, y, z - d);
            Vector3 ta = In(x - tw, y + high, z - td), tb = In(x - tw, y + high, z + td), tc = In(x + tw, y + high, z + td), te = In(x + tw, y + high, z - td);
            Quad(ta, tb, tc, te, color, stuff); Quad(a, ta, te, e, color, stuff); Quad(e, te, tc, c, color, stuff); Quad(c, tc, tb, b, color, stuff); Quad(b, tb, ta, a, color, stuff);
            if (y > 0.03f) Quad(a, e, c, b, color, stuff);
        }

        public void Prism(float x, float y, float z, float below, float above, float high, int sides, Color color, Stuff stuff = Stuff.Plain, float squash = 1f)
        {
            for (int i = 0; i < sides; i++)
            {
                float p = i * Mathf.PI * 2f / sides, q = (i + 1) * Mathf.PI * 2f / sides; float cp = Mathf.Cos(p), sp = Mathf.Sin(p) * squash, cq = Mathf.Cos(q), sq = Mathf.Sin(q) * squash;
                Vector3 b0 = In(x + cp * below, y, z + sp * below), b1 = In(x + cq * below, y, z + sq * below), t0 = In(x + cp * above, y + high, z + sp * above), t1 = In(x + cq * above, y + high, z + sq * above);
                Quad(b0, t0, t1, b1, color, stuff); if (above > 0.001f) Quad(In(x, y + high, z), t1, t0, In(x, y + high, z), color, stuff);
            }
        }
    }

    /// <summary> The walls and floors as they are seen, the ones that give shade, the glass and the furniture </summary>
    public sealed class HouseShape
    {
        public const float Tall = 2.5f;
        public readonly HouseMesh Shell = new HouseMesh(), Shadow = new HouseMesh(), Glass = new HouseMesh(), Things = new HouseMesh();
        readonly House house; readonly float cut; readonly Vector3 middle;

        static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
        static readonly int[] Fabrics = { 0x3E6C8F, 0xB5583F, 0x5C7F5A, 0xC79A3B, 0x7A5C86, 0x4C5560, 0xA8763E }, Woods = { 0xB98A5B, 0x8F623D, 0xD3AE7E, 0x6E4A30 }, Paints = { 0xE9E4D8, 0xDCE4E4, 0xE6D9CC, 0xD9E1D2, 0xE4DDE6 };
        static readonly Color White = C(0xF1F0EC), Steel = C(0xB9BEC4), Dark = C(0x24272C), Section = C(0x3A3F48), Render = C(0xEFE9DC);

        public Vector3 World(Vector2 p, float height = 0f) => new Vector3(p.x, height, p.y) - middle;
        public Color Accent(int salt) => C(Fabrics[(house.Plan.Settings.Seed * 5 + salt * 3) % Fabrics.Length]);

        public HouseShape(House house, float cut)
        {
            this.house = house; this.cut = Mathf.Clamp(cut, 0.2f, Tall); middle = new Vector3(house.Plan.Width / 2f, 0f, house.Plan.Depth / 2f);
            Garden(); foreach (var r in house.Rooms) Floor(r); foreach (var w in house.Walls) Raise(w); foreach (var p in house.Pieces) Furnish(p);
        }

        void Enter(int room)
        {
            foreach (var m in new[] { Shell, Glass, Things })
            {
                m.Room = room; if (room < 0 || house.Rooms[room].Kind == RoomKind.Terrace) { m.Room = -1; m.Walls = Vector4.zero; continue; }
                var r = house.Inside(room); m.Walls = new Vector4(r.xMin - middle.x, r.yMin - middle.z, r.xMax - middle.x, r.yMax - middle.z);
            }
        }

        static void Flat(HouseMesh m, Vector3 low, Vector3 high, Color color, Stuff stuff) => m.Quad(low, new Vector3(low.x, low.y, high.z), high, new Vector3(high.x, low.y, low.z), color, stuff);

        void Garden()
        {
            Enter(-1); Flat(Shell, new Vector3(-90f, -0.12f, -90f), new Vector3(90f, -0.12f, 90f), C(0x64874A), Stuff.Grass);
            Shell.Frame(Vector3.zero, Vector3.right, Vector3.forward); float o = House.Outer + 0.45f; // the footing around the house
            Shell.Box(0f, -0.12f, 0f, house.Plan.Width + 2f * o, 0.07f, house.Plan.Depth + 2f * o, C(0xA9A79F), Stuff.Paving);
            var front = house.Openings.Find(h => h.Kind == Hole.Front); if (front == null) return; var at = World(new Vector2(front.Middle, 0f));
            Shell.Frame(new Vector3(at.x, 0f, 0f), Vector3.right, Vector3.forward); for (int i = 0; i < 9; i++) Shell.Box((i % 2 - 0.5f) * 0.12f, -0.12f, at.z - 1.1f - i * 0.8f, 1.3f, 0.05f, 0.66f, C(0xB9B4A8), Stuff.Plain);
            var random = new System.Random(house.Plan.Settings.Seed); Things.Room = -1;
            for (int i = 0; i < 26; i++)
            {
                // Bushes and trees round the house, never on the path
                float a = i * 0.2417f + (float)random.NextDouble() * 0.15f; a *= Mathf.PI * 2f; float f = 1.25f + (float)random.NextDouble() * 0.75f; var p = new Vector3(Mathf.Cos(a) * (house.Plan.Width / 2f + 1f) * f, 0f, Mathf.Sin(a) * (house.Plan.Depth / 2f + 1f) * f);
                if (Mathf.Abs(p.x) < house.Plan.Width / 2f + 1.3f && Mathf.Abs(p.z) < house.Plan.Depth / 2f + 1.3f || Mathf.Abs(p.x - at.x) < 1.8f && p.z < 0f) continue;
                Things.Frame(p, Vector3.right, Vector3.forward); float s = 0.45f + (float)random.NextDouble() * 0.45f; var green = Color.Lerp(C(0x4F7A3C), C(0x7C9B45), (float)random.NextDouble());
                if (p.z > 0f && i % 3 == 0) { Things.Prism(0f, -0.12f, 0f, 0.13f, 0.09f, 1.3f, 6, C(0x6B4B34)); for (int k = 0; k < 3; k++) Things.Prism(0f, 0.95f + k * 0.62f, 0f, 1.25f * s * (1.5f - k * 0.38f), 0.35f * s, 0.95f, 9, green); }
                else { Things.Prism(0f, -0.12f, 0f, s * 0.8f, s, s * 0.55f, 8, green); Things.Prism(0f, -0.12f + s * 0.55f, 0f, s, s * 0.45f, s * 0.5f, 8, green); }
            }
        }

        void Floor(Room room)
        {
            Enter(room.Id); var r = room.Rect; Vector3 low = World(r.min), high = World(r.max); bool out_ = room.Kind == RoomKind.Terrace;
            var (color, stuff) = room.Wet ? (C(room.Kind == RoomKind.Kitchen ? 0xD9CFC0 : 0xC9D6D8), Stuff.Tiles) : out_ ? (C(0xC2A98A), Stuff.Paving) : (C(Woods[house.Plan.Settings.Seed % 3 == 1 ? 2 : 0]), Stuff.Boards);
            Flat(Shell, low, high, color, stuff); if (out_) return;
            // The ceiling is only seen from below, and for the sun there is always a roof
            Vector3 up = Vector3.up * Tall; Vector3 b = new Vector3(low.x, 0f, high.z), d = new Vector3(high.x, 0f, low.z);
            if (cut >= Tall - 0.01f) Shell.Quad(low + up, d + up, high + up, b + up, C(0xF4F2EC), Stuff.Wall);
            Shadow.Frame((low + high) / 2f, Vector3.right, Vector3.forward); Shadow.Box(0f, Tall, 0f, r.width + 0.4f, 0.5f, r.height + 0.4f, Color.white);
        }

        Color Paint(int room) { if (room < 0) return Render; var r = house.Rooms[room]; return r.Kind == RoomKind.Terrace ? Render : r.Kind == RoomKind.Bath || r.Kind == RoomKind.Ensuite ? C(0xCFE0E2) : r.Kind == RoomKind.Kitchen ? C(0xE8E2D2) : C(Paints[(room * 2 + house.Plan.Settings.Seed) % Paints.Length]); }
        bool Open(int room) => room < 0 || house.Rooms[room].Kind == RoomKind.Terrace;

        void Raise(Wall w)
        {
            bool low = Open(w.Low), high = Open(w.High), rail = low && high; float bottom = rail ? -0.05f : 0f, tall = rail ? 0.9f : Tall;
            float a = low ? House.Outer : House.Half, b = high ? House.Outer : House.Half; if (rail) a = b = House.Half;
            // Which way it goes, seen so that the high side is ahead
            Vector3 along = w.Upright ? Vector3.forward : Vector3.right, over = w.Upright ? Vector3.right : Vector3.forward;
            Vector3 P(float s, float y, float t) => World(w.Point(s), y) + over * t;
            void Side(HouseMesh m, float s0, float s1, float y0, float y1, bool up, Color color)
            {
                float t = up ? b : -a; Vector3 p = P(s0, y0, t), q = P(s0, y1, t), r = P(s1, y1, t), s = P(s1, y0, t);
                if (up == w.Upright) m.Quad(p, q, r, s, color, Stuff.Wall); else m.Quad(s, r, q, p, color, Stuff.Wall);
            }
            void Solid(float s0, float s1, float y0, float y1)
            {
                if (s1 - s0 < 0.001f) return;
                // For the sun, always whole, and up into the roof so that no line of light gets in between
                Shadow.Frame(P((s0 + s1) / 2f, 0f, (b - a) / 2f), along, w.Upright ? Vector3.left : Vector3.forward); Shadow.Box(0f, y0, 0f, s1 - s0, (y1 >= Tall ? y1 + 0.4f : y1) - y0, a + b, Color.white);
                y1 = Mathf.Min(y1, Mathf.Max(cut, rail ? 0.9f : 0f)); if (y1 <= y0) return;
                Enter(low ? -1 : w.Low); Side(Shell, s0, s1, y0, y1, false, Paint(low ? -1 : w.Low)); Enter(high ? -1 : w.High); Side(Shell, s0, s1, y0, y1, true, Paint(high ? -1 : w.High));
                Enter(-1); Color top = y1 >= cut - 0.001f && cut < Tall && !rail ? Section : White;
                Shell.Frame(P((s0 + s1) / 2f, 0f, (b - a) / 2f), along, w.Upright ? Vector3.left : Vector3.forward); float l = (s1 - s0) / 2f, d = (a + b) / 2f;
                Shell.Quad(Shell.In(-l, y1, -d), Shell.In(-l, y1, d), Shell.In(l, y1, d), Shell.In(l, y1, -d), top);
                Shell.Quad(Shell.In(-l, y0, d), Shell.In(-l, y1, d), Shell.In(-l, y1, -d), Shell.In(-l, y0, -d), White); Shell.Quad(Shell.In(l, y0, -d), Shell.In(l, y1, -d), Shell.In(l, y1, d), Shell.In(l, y0, d), White);
                if (y0 > 0.1f) Shell.Quad(Shell.In(-l, y0, d), Shell.In(-l, y0, -d), Shell.In(l, y0, -d), Shell.In(l, y0, d), White);
            }
            // Ends go into the wall they meet
            bool edge = low || high; float reach = edge && !rail ? House.Outer : House.Half; bool first = w.From < 0.01f, last = w.To > (w.Upright ? house.Plan.Depth : house.Plan.Width) - 0.01f;
            float at = w.From - (first ? reach : House.Half), end = w.To + (last ? reach : House.Half); var holes = new List<Opening>(w.Holes); holes.Sort((p, q) => p.From.CompareTo(q.From));
            foreach (var h in holes)
            {
                Solid(at, h.From, bottom, tall); at = h.To;
                float sill = h.Kind == Hole.Window ? 0.9f : h.Kind == Hole.High ? 1.45f : 0f, top = h.Kind == Hole.Door ? 2.05f : h.Kind == Hole.Wide ? 2.2f : 2.1f;
                if (sill > 0f) Solid(h.From, h.To, bottom, sill); Solid(h.From, h.To, top, tall); Fit(w, h, sill, top, P, along, over, a, b);
            }
            Solid(at, end, bottom, tall);
        }

        delegate Vector3 Place(float s, float y, float t);

        /// <summary> What goes in a hole: a frame with glass, or a door </summary>
        void Fit(Wall w, Opening h, float sill, float top, Place P, Vector3 along, Vector3 over, float a, float b)
        {
            Enter(-1); float high = Mathf.Min(top, cut), mid = (b - a) / 2f; Vector3 way = w.Upright ? Vector3.left : Vector3.forward;
            if (h.Kind == Hole.Wide) return;
            if (h.Kind == Hole.Window || h.Kind == Hole.High || h.Kind == Hole.Glass)
            {
                Things.Frame(P(h.Middle, 0f, mid), along, way); float wide = h.Width, f = 0.05f; if (high - sill < 0.02f) return;
                Things.Box(0f, sill, 0f, wide, 0.05f, a + b + 0.06f, White); Things.Box(-wide / 2f + f / 2f, sill, 0f, f, high - sill, 0.07f, White); Things.Box(wide / 2f - f / 2f, sill, 0f, f, high - sill, 0.07f, White);
                if (wide > 0.8f) Things.Box(0f, sill, 0f, f, high - sill, 0.06f, White); if (cut > top) Things.Box(0f, top - f, 0f, wide, f, 0.07f, White);
                Vector3 p = P(h.From, sill, mid), q = P(h.From, high, mid), r = P(h.To, high, mid), s = P(h.To, sill, mid); Glass.Quad(p, q, r, s, White, Stuff.Glass); Glass.Quad(s, r, q, p, White, Stuff.Glass); return;
            }
            // Doors stand open at a right angle, by the wall. The one to the street is shut
            float tall = Mathf.Min(2f, Mathf.Max(cut, 0.3f)), leaf = h.Width - 0.04f; var wood = h.Kind == Hole.Front ? Accent(1) : C(0xE2D6C2);
            if (h.Kind == Hole.Front) { Things.Frame(P(h.Middle, 0f, mid), along, way); Things.Box(0f, 0f, 0f, leaf, tall, 0.06f, wood, Stuff.Wood); if (cut > 1.1f) foreach (int s in new[] { -1, 1 }) Things.Box(leaf / 2f - 0.1f, 1f, s * 0.06f, 0.05f, 0.05f, 0.07f, Steel); return; }
            Enter(h.Into); float dir = w.High == h.Into ? 1f : -1f, hinge = h.HingeLow ? h.From + 0.03f : h.To - 0.03f; Vector3 open = over * dir;
            Things.Frame(P(hinge, 0f, dir > 0f ? b : -a) + open * (leaf / 2f), new Vector3(open.z, 0f, -open.x), open); Things.Box(0f, 0.01f, 0f, 0.045f, tall, leaf, wood, Stuff.Wood);
            if (cut > 1.1f) Things.Box(0f, 1f, leaf / 2f - 0.08f, 0.16f, 0.04f, 0.04f, Steel);
        }

        // ───────────────────────────── Furniture ─────────────────────────────

        void Furnish(Piece p)
        {
            Enter(p.Room); var m = Things; var way = new Vector3(p.Way.x, 0f, p.Way.y); var side = new Vector3(way.z, 0f, -way.x); m.Frame(World(p.Body.center), side, way);
            float w = p.Face % 2 == 0 ? p.Body.width : p.Body.height, d = p.Face % 2 == 0 ? p.Body.height : p.Body.width; Color wood = C(Woods[(p.Room + house.Plan.Settings.Seed) % Woods.Length]), cloth = Accent(p.Room), other = Accent(p.Room + 2); var r = new System.Random(p.Look);
            if (p.Solid || p.Kind == Thing.Chair) Shade(p);
            switch (p.Kind)
            {
                case Thing.Bed: case Thing.Cot:
                {
                    // A cot lies along the wall: its head is to one side
                    bool cot = p.Kind == Thing.Cot; if (cot) { m.Frame(World(p.Body.center), -way, side); (w, d) = (d, w); }
                    m.Box(0f, 0.08f, 0f, w, 0.2f, d, wood, Stuff.Wood); m.Box(0f, 0.28f, 0.02f, w - 0.06f, 0.2f, d - 0.08f, White, Stuff.Cloth); m.Box(0f, 0f, -d / 2f + 0.03f, w, cot ? 0.75f : 1.05f, 0.06f, wood, Stuff.Wood);
                    m.Box(0f, 0.3f, d * 0.14f, w - 0.01f, 0.23f, d * 0.7f, cloth, Stuff.Cloth, 0.02f); m.Box(0f, 0.5f, -d * 0.16f, w - 0.02f, 0.05f, d * 0.13f, Color.Lerp(cloth, White, 0.65f), Stuff.Cloth, 0.01f);
                    int pillows = cot ? 1 : 2; for (int i = 0; i < pillows; i++) m.Box((i - (pillows - 1) / 2f) * w * 0.47f, 0.48f, -d / 2f + 0.3f, cot ? w * 0.7f : w * 0.4f, 0.12f, 0.36f, White, Stuff.Cloth, 0.04f);
                    if (!cot) m.Box(0f, 0.53f, d * 0.36f, w, 0.03f, d * 0.2f, other, Stuff.Cloth); break;
                }
                case Thing.Nightstand: m.Box(0f, 0.06f, 0f, w, 0.42f, d, wood, Stuff.Wood); m.Box(0f, 0.26f, d / 2f, w * 0.85f, 0.015f, 0.01f, Dark); m.Prism(0f, 0.48f, 0f, 0.05f, 0.03f, 0.16f, 6, Steel); m.Prism(0f, 0.62f, 0f, 0.13f, 0.09f, 0.17f, 10, C(0xFFE7BE), Stuff.Lamp); break;
                case Thing.Wardrobe:
                {
                    int doors = Mathf.Max(2, Mathf.RoundToInt(w / 0.55f)); m.Box(0f, 0f, -0.01f, w, 2.1f, d - 0.03f, Color.Lerp(wood, White, 0.45f), Stuff.Wood);
                    for (int i = 0; i < doors; i++) { float x = (i + 0.5f) * w / doors - w / 2f; m.Box(x, 0.08f, d / 2f - 0.02f, w / doors - 0.02f, 1.98f, 0.03f, Color.Lerp(wood, White, 0.6f), Stuff.Wood); m.Box(x + (i % 2 == 0 ? 1f : -1f) * (w / doors / 2f - 0.05f), 1f, d / 2f + 0.005f, 0.02f, 0.22f, 0.03f, Dark); }
                    break;
                }
                case Thing.Desk:
                    m.Box(0f, 0.71f, 0f, w, 0.04f, d, wood, Stuff.Wood); m.Box(-w / 2f + 0.03f, 0f, 0f, 0.05f, 0.71f, d - 0.06f, wood, Stuff.Wood); m.Box(w / 2f - 0.2f, 0f, -0.02f, 0.38f, 0.71f, d - 0.08f, wood, Stuff.Wood);
                    m.Box(-0.05f, 0.75f, -0.08f, 0.2f, 0.02f, 0.14f, Dark); m.Box(-0.05f, 0.82f, -0.12f, 0.56f, 0.34f, 0.03f, Dark); m.Box(-0.05f, 0.835f, -0.103f, 0.53f, 0.31f, 0.004f, C(0x8FC1E8), Stuff.Lamp); m.Box(-0.05f, 0.75f, 0.13f, 0.4f, 0.02f, 0.13f, C(0xDADADA)); m.Prism(w / 2f - 0.14f, 0.75f, -0.05f, 0.04f, 0.045f, 0.1f, 8, other); break;
                case Thing.Chair:
                    m.Box(0f, 0.43f, 0f, 0.42f, 0.04f, 0.42f, wood, Stuff.Wood); m.Box(0f, 0.47f, -0.19f, 0.42f, 0.4f, 0.035f, wood, Stuff.Wood); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) m.Box(i * 0.18f, 0f, j * 0.18f, 0.04f, 0.43f, 0.04f, wood, Stuff.Wood);
                    m.Box(0f, 0.47f, 0.01f, 0.36f, 0.03f, 0.34f, cloth, Stuff.Cloth, 0.01f); break;
                case Thing.Shelf:
                {
                    float h = p.Height; int rows = Mathf.Max(2, Mathf.RoundToInt(h / 0.38f)); m.Box(0f, 0f, -d / 2f + 0.01f, w, h, 0.02f, wood * 0.8f + Color.black * 0.2f, Stuff.Wood); m.Box(-w / 2f + 0.015f, 0f, 0f, 0.03f, h, d, wood, Stuff.Wood); m.Box(w / 2f - 0.015f, 0f, 0f, 0.03f, h, d, wood, Stuff.Wood);
                    for (int i = 0; i <= rows; i++) m.Box(0f, i * (h - 0.03f) / rows, 0f, w - 0.06f, 0.03f, d, wood, Stuff.Wood);
                    for (int i = 0; i < rows; i++)
                        for (float x = -w / 2f + 0.06f; x < w / 2f - 0.1f;)
                        {
                            // Books of any size, a gap now and then, and a box
                            float t = 0.03f + 0.04f * (float)r.NextDouble(), high = (h / rows - 0.05f) * (0.55f + 0.4f * (float)r.NextDouble()); if (r.Next(9) == 0) { x += 0.12f; continue; }
                            if (r.Next(14) == 0 && x < w / 2f - 0.3f) { m.Box(x + 0.11f, i * (h - 0.03f) / rows + 0.03f, 0f, 0.2f, 0.16f, d * 0.7f, C(0xD8C7A2), Stuff.Cloth); x += 0.25f; continue; }
                            m.Box(x + t / 2f, i * (h - 0.03f) / rows + 0.03f, -0.02f, t * 0.92f, high, d * 0.62f, Color.Lerp(C(Fabrics[r.Next(Fabrics.Length)]), White, 0.25f * (float)r.NextDouble())); x += t;
                        }
                    break;
                }
                case Thing.Sofa: case Thing.Armchair:
                {
                    float arm = p.Kind == Thing.Sofa ? 0.2f : 0.15f; m.Box(0f, 0.08f, 0f, w, 0.24f, d, cloth, Stuff.Cloth); m.Box(0f, 0.32f, -d / 2f + 0.12f, w, 0.48f, 0.24f, cloth, Stuff.Cloth, 0.03f); foreach (int i in new[] { -1, 1 }) m.Box(i * (w / 2f - arm / 2f), 0.32f, 0.03f, arm, 0.28f, d - 0.1f, cloth, Stuff.Cloth, 0.02f);
                    int seats = p.Kind == Thing.Sofa ? w > 2f ? 3 : 2 : 1; float each = (w - 2f * arm) / seats; for (int i = 0; i < seats; i++) m.Box(-w / 2f + arm + each * (i + 0.5f), 0.32f, 0.1f, each - 0.02f, 0.13f, d - 0.28f, Color.Lerp(cloth, White, 0.18f), Stuff.Cloth, 0.02f);
                    m.Box(-w / 2f + arm + 0.2f, 0.45f, -d / 2f + 0.32f, 0.36f, 0.32f, 0.12f, other, Stuff.Cloth, 0.03f); if (seats > 1) m.Box(w / 2f - arm - 0.22f, 0.45f, -d / 2f + 0.33f, 0.36f, 0.3f, 0.12f, C(0xE8DFC8), Stuff.Cloth, 0.03f); break;
                }
                case Thing.Table:
                    m.Box(0f, 0.71f, 0f, w, 0.04f, d, wood, Stuff.Wood); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) m.Box(i * (w / 2f - 0.07f), 0f, j * (d / 2f - 0.07f), 0.07f, 0.71f, 0.07f, wood, Stuff.Wood);
                    m.Prism(0f, 0.75f, 0f, 0.1f, 0.17f, 0.08f, 10, White); for (int i = 0; i < 4; i++) m.Prism(Mathf.Cos(i * 1.7f) * 0.07f, 0.79f, Mathf.Sin(i * 1.7f) * 0.07f, 0.05f, 0.03f, 0.07f, 7, i % 2 == 0 ? C(0xD9682F) : C(0xB6BF3C)); break;
                case Thing.LowTable: m.Box(0f, 0.32f, 0f, w, 0.05f, d, wood, Stuff.Wood); m.Box(0f, 0f, 0f, w * 0.7f, 0.32f, d * 0.5f, Dark); m.Box(-0.2f, 0.37f, 0.02f, 0.3f, 0.03f, 0.21f, other); m.Box(-0.18f, 0.4f, 0.01f, 0.24f, 0.025f, 0.18f, White); break;
                case Thing.Screen: m.Box(0f, 0.08f, 0f, w, 0.38f, d, Color.Lerp(wood, White, 0.3f), Stuff.Wood); for (int i = 1; i < 4; i++) m.Box((i / 4f - 0.5f) * w, 0.1f, d / 2f, 0.012f, 0.34f, 0.01f, Dark); m.Box(0f, 0.46f, -0.05f, 0.3f, 0.05f, 0.18f, Dark); m.Box(0f, 0.53f, -0.06f, 1.25f, 0.7f, 0.05f, Dark); m.Box(0f, 0.55f, -0.033f, 1.21f, 0.66f, 0.004f, C(0x3F6E9E), Stuff.Lamp); break;
                case Thing.Fridge: m.Box(0f, 0.02f, -0.02f, w - 0.02f, 1.86f, d - 0.05f, Steel); m.Box(0f, 0.04f, d / 2f - 0.03f, w - 0.03f, 0.62f, 0.04f, C(0xCDD2D8)); m.Box(0f, 0.68f, d / 2f - 0.03f, w - 0.03f, 1.18f, 0.04f, C(0xCDD2D8)); m.Box(w / 2f - 0.07f, 0.8f, d / 2f + 0.005f, 0.025f, 0.6f, 0.03f, Dark); break;
                case Thing.Counter: case Thing.Sink: case Thing.Stove:
                {
                    m.Box(0f, 0f, -0.03f, w, 0.86f, d - 0.08f, Color.Lerp(other, White, 0.35f)); m.Box(0f, 0.86f, 0f, w, 0.04f, d, C(0x8D8A86)); int doors = Mathf.Max(1, Mathf.RoundToInt(w / 0.6f)); for (int i = 0; i < doors; i++) { float x = (i + 0.5f) * w / doors - w / 2f; m.Box(x, 0.1f, d / 2f - 0.07f, w / doors - 0.03f, 0.72f, 0.03f, Color.Lerp(other, White, 0.5f)); m.Box(x, 0.74f, d / 2f - 0.05f, 0.16f, 0.02f, 0.02f, Steel); }
                    if (p.Kind == Thing.Sink) { m.Box(0f, 0.9f, 0.02f, 0.46f, 0.012f, 0.38f, Steel); m.Box(0f, 0.905f, 0.02f, 0.4f, 0.01f, 0.32f, C(0x6F777E)); m.Box(0f, 0.9f, -0.23f, 0.03f, 0.24f, 0.03f, Steel); m.Box(0f, 1.12f, -0.15f, 0.025f, 0.025f, 0.17f, Steel); }
                    else if (p.Kind == Thing.Stove) { m.Box(0f, 0.9f, 0f, 0.54f, 0.015f, 0.5f, Dark); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) m.Prism(i * 0.13f, 0.915f, j * 0.12f, 0.085f, 0.085f, 0.006f, 12, C(0x53585F)); m.Box(0f, 0.2f, d / 2f - 0.05f, 0.48f, 0.42f, 0.02f, Dark); m.Prism(-0.13f, 0.92f, -0.12f, 0.09f, 0.1f, 0.12f, 10, C(0xC4502F)); }
                    else if (r.Next(2) == 0) { m.Box(-w * 0.2f, 0.9f, -0.12f, 0.22f, 0.2f, 0.18f, C(0x3C4048)); m.Prism(w * 0.2f, 0.9f, -0.1f, 0.05f, 0.06f, 0.16f, 8, C(0xD9A441)); }
                    break;
                }
                case Thing.Toilet: m.Box(0f, 0.35f, -d / 2f + 0.09f, w, 0.4f, 0.18f, White, Stuff.Plain, 0.01f); m.Prism(0f, 0f, 0.09f, 0.13f, 0.2f, 0.38f, 12, White, Stuff.Plain, 1.2f); m.Prism(0f, 0.38f, 0.09f, 0.2f, 0.2f, 0.035f, 12, C(0xDDE1E2), Stuff.Plain, 1.2f); break;
                case Thing.Basin: m.Box(0f, 0.3f, -0.02f, w - 0.04f, 0.46f, d - 0.06f, wood, Stuff.Wood); m.Box(0f, 0.76f, 0f, w, 0.1f, d, White, Stuff.Plain, 0.01f); m.Prism(0f, 0.862f, 0.03f, 0.16f, 0.16f, 0.004f, 12, C(0xB9C6CA), Stuff.Plain, 0.8f); m.Box(0f, 0.86f, -d / 2f + 0.06f, 0.03f, 0.14f, 0.03f, Steel); m.Box(0f, 0.97f, -d / 2f + 0.1f, 0.025f, 0.02f, 0.1f, Steel); if (cut > 1.9f) m.Box(0f, 1.15f, -d / 2f + 0.01f, w * 0.85f, 0.75f, 0.02f, C(0xBFD3DC)); break;
                case Thing.Shower:
                {
                    m.Box(0f, 0f, 0f, w, 0.06f, d, White); m.Box(0f, 0.062f, 0f, w - 0.1f, 0.004f, d - 0.1f, C(0xC9D3D6)); m.Box(-w / 2f + 0.12f, 0.06f, -d / 2f + 0.04f, 0.03f, 1.9f, 0.03f, Steel); m.Prism(-w / 2f + 0.12f, 1.92f, -d / 2f + 0.16f, 0.1f, 0.1f, 0.02f, 10, Steel);
                    Vector3 a = m.In(-w / 2f, 0.06f, d / 2f), b = m.In(-w / 2f, 1.9f, d / 2f), c = m.In(w / 2f, 1.9f, d / 2f), e = m.In(w / 2f, 0.06f, d / 2f); Glass.Quad(a, b, c, e, White, Stuff.Glass); Glass.Quad(e, c, b, a, White, Stuff.Glass); m.Box(w / 2f - 0.01f, 0.06f, d / 2f, 0.02f, 1.86f, 0.03f, Steel); m.Box(-w / 2f + 0.01f, 0.06f, d / 2f, 0.02f, 1.86f, 0.03f, Steel); break;
                }
                case Thing.Tub:
                    foreach (int i in new[] { -1, 1 }) { m.Box(i * (w / 2f - 0.05f), 0f, 0f, 0.1f, 0.55f, d, White); m.Box(0f, 0f, i * (d / 2f - 0.05f), w - 0.2f, 0.55f, 0.1f, White); } m.Box(0f, 0f, 0f, w - 0.2f, 0.4f, d - 0.2f, C(0x9CCBD6)); m.Box(-w / 2f + 0.05f, 0.55f, 0f, 0.04f, 0.14f, 0.12f, Steel); break;
                case Thing.Washer: m.Box(0f, 0f, 0f, w - 0.02f, 0.85f, d - 0.02f, White); m.Box(0f, 0.72f, d / 2f - 0.005f, w - 0.06f, 0.09f, 0.012f, C(0xC8CDD2)); m.Box(0f, 0.2f, d / 2f - 0.002f, 0.36f, 0.36f, 0.02f, Steel); m.Box(0f, 0.24f, d / 2f + 0.005f, 0.28f, 0.28f, 0.02f, Dark); break;
                case Thing.Coats: m.Box(0f, 0f, 0f, w, 0.42f, d, wood, Stuff.Wood); m.Box(0f, 1.55f, -d / 2f + 0.02f, w, 0.1f, 0.03f, wood, Stuff.Wood); for (int i = 0; i < 4; i++) if (r.Next(4) > 0) m.Box((i - 1.5f) * w * 0.23f, 0.75f, -d / 2f + 0.09f, 0.17f, 0.82f, 0.12f, C(Fabrics[r.Next(Fabrics.Length)]), Stuff.Cloth, 0.02f); m.Box(-w * 0.2f, 0.42f, 0f, 0.11f, 0.09f, 0.26f, Dark); m.Box(-w * 0.2f + 0.14f, 0.42f, 0f, 0.11f, 0.09f, 0.26f, Dark); break;
                case Thing.Plant:
                {
                    m.Prism(0f, 0f, 0f, 0.12f, 0.17f, 0.3f, 10, C(0xC27A4E)); float h = 0.6f + 0.4f * (float)r.NextDouble();
                    for (int i = 0; i < 11; i++)
                    {
                        // Leaves that bend outwards
                        float a = i * 2.4f, o = 0.11f + 0.13f * (i % 3) / 2f, y = 0.32f + h * (0.45f + 0.5f * (float)r.NextDouble()); Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), across = new Vector3(-dir.z, 0f, dir.x) * 0.06f, foot = m.In(0f, 0.3f, 0f), top = foot + dir * o + Vector3.up * (y - 0.3f), tip = top + dir * 0.13f - Vector3.up * 0.1f; var green = Color.Lerp(C(0x3E7A3F), C(0x86AB48), (float)r.NextDouble());
                        m.Quad(foot, top - across, tip, top + across, green); m.Quad(foot, top + across, tip, top - across, green);
                    }
                    break;
                }
                case Thing.Rug: m.Box(0f, 0f, 0f, w, 0.012f, d, other, Stuff.Cloth); m.Box(0f, 0.012f, 0f, w - 0.2f, 0.002f, d - 0.2f, Color.Lerp(other, White, 0.55f), Stuff.Cloth); m.Box(0f, 0.014f, 0f, w - 0.34f, 0.002f, d - 0.34f, Color.Lerp(other, White, 0.12f), Stuff.Cloth); break;
                case Thing.Mat: m.Box(0f, 0f, 0f, w, 0.02f, d, Color.Lerp(other, White, 0.4f), Stuff.Cloth); break;
                case Thing.Lounger: m.Box(0f, 0.2f, 0.15f, w, 0.08f, d - 0.3f, wood, Stuff.Wood); m.Box(0f, 0.28f, 0.15f, w - 0.06f, 0.06f, d - 0.36f, White, Stuff.Cloth); m.Box(0f, 0.28f, -d / 2f + 0.25f, w - 0.06f, 0.35f, 0.12f, cloth, Stuff.Cloth, 0.03f); foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) m.Box(i * (w / 2f - 0.05f), 0f, j * (d / 2f - 0.25f), 0.05f, 0.2f, 0.05f, wood, Stuff.Wood); break;
                case Thing.Lamp: m.Prism(0f, 0f, 0f, 0.15f, 0.14f, 0.03f, 12, Dark); m.Prism(0f, 0.03f, 0f, 0.015f, 0.015f, 1.35f, 6, Dark); m.Prism(0f, 1.3f, 0f, 0.2f, 0.13f, 0.28f, 12, C(0xFFE7BE), Stuff.Lamp); break;
            }
        }

        /// <summary> Soft shade on the floor around the foot of a piece </summary>
        void Shade(Piece p)
        {
            var g = Glass; float by = p.Kind == Thing.Chair ? 0.1f : 0.16f; float w = p.Body.width / 2f + by, d = p.Body.height / 2f + by; var c = World(p.Body.center, 0.017f); var keep = g.Walls; g.Walls = new Vector4(2f * by / w, 2f * by / d, 0f, 0f);
            g.Quad(c + new Vector3(-w, 0f, -d), c + new Vector3(-w, 0f, d), c + new Vector3(w, 0f, d), c + new Vector3(w, 0f, -d), new Color(0f, 0f, 0f, p.Kind == Thing.Chair || p.Kind == Thing.Table ? 0.28f : 0.55f), Stuff.Shade); g.Walls = keep;
        }

        /// <summary> Somebody 1.7 m tall, looking ahead </summary>
        public static Mesh Person()
        {
            var m = new HouseMesh { Room = -2 }; var skin = C(0xD9A27E);
            foreach (int i in new[] { -1, 1 }) { m.Box(i * 0.09f, 0f, 0.02f, 0.11f, 0.06f, 0.24f, Dark); m.Prism(i * 0.09f, 0.05f, 0f, 0.055f, 0.075f, 0.75f, 7, C(0x37465C)); m.Prism(i * 0.235f, 0.78f, 0f, 0.035f, 0.05f, 0.6f, 6, C(0xD2553D)); m.Prism(i * 0.235f, 0.7f, 0f, 0.035f, 0.035f, 0.09f, 6, skin); }
            m.Prism(0f, 0.78f, 0f, 0.16f, 0.2f, 0.42f, 9, C(0xD2553D), Stuff.Cloth, 0.7f); m.Prism(0f, 1.2f, 0f, 0.2f, 0.09f, 0.2f, 9, C(0xD2553D), Stuff.Cloth, 0.7f); m.Prism(0f, 1.38f, 0f, 0.05f, 0.05f, 0.1f, 7, skin);
            m.Prism(0f, 1.44f, 0f, 0.075f, 0.11f, 0.1f, 9, skin); m.Prism(0f, 1.54f, 0f, 0.11f, 0.105f, 0.08f, 9, skin); m.Prism(0f, 1.6f, -0.012f, 0.12f, 0.07f, 0.11f, 9, C(0x4A3223)); m.Box(0f, 1.42f, -0.09f, 0.18f, 0.2f, 0.06f, C(0x4A3223)); m.Box(0f, 1.52f, 0.115f, 0.025f, 0.035f, 0.02f, skin);
            return m.ToMesh("Person");
        }
    }
}
