// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcGen.Dungeon
{
    /// <summary> Flat-shaded triangles with a colour, the light that reaches them and the room they belong to </summary>
    public class DungeonMesh
    {
        /// <summary> Number of what is always seen: things that move </summary>
        public const int Always = 255;

        protected readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        protected readonly List<Color> colors = new List<Color>();
        protected readonly List<Vector4> lights = new List<Vector4>();
        protected readonly List<int> triangles = new List<int>();
        protected int owner = Always;
        /// <summary> Light of what is added now, unless it works it out by itself </summary>
        protected Color light = new Color(0.55f, 0.5f, 0.48f);

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetUVs(0, lights);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        protected virtual Color LightAt(Vector3 position, Vector3 normal) => light;

        /// <summary> Corners clockwise as seen from the side it faces </summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int first = positions.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            foreach (var p in new[] { a, b, c, d })
            {
                var l = LightAt(p, n);
                positions.Add(p); normals.Add(n); colors.Add(color); lights.Add(new Vector4(l.r, l.g, l.b, owner));
            }
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        }

        public void Box(Vector3 bottom, Vector3 size, Color color, float topShrink = 0)
        {
            float x = size.x / 2, z = size.z / 2, tx = x - topShrink, tz = z - topShrink;
            Vector3 up = Vector3.up * size.y;
            Vector3 a = bottom + new Vector3(-x, 0, -z), b = bottom + new Vector3(-x, 0, z), c = bottom + new Vector3(x, 0, z), d = bottom + new Vector3(x, 0, -z);
            Vector3 ta = bottom + up + new Vector3(-tx, 0, -tz), tb = bottom + up + new Vector3(-tx, 0, tz), tc = bottom + up + new Vector3(tx, 0, tz), td = bottom + up + new Vector3(tx, 0, -tz);
            Quad(ta, tb, tc, td, color);
            Quad(a, ta, td, d, color); Quad(d, td, tc, c, color); Quad(c, tc, tb, b, color); Quad(b, tb, ta, a, color);
        }

        public void Prism(Vector3 bottom, float below, float above, float height, int sides, Color color)
        {
            Vector3 up = Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float p = i * Mathf.PI * 2 / sides, q = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 a = new Vector3(Mathf.Cos(p), 0, Mathf.Sin(p)), b = new Vector3(Mathf.Cos(q), 0, Mathf.Sin(q));
                Quad(bottom + a * below, bottom + up + a * above, bottom + up + b * above, bottom + b * below, color);
                if (above > 0.001f && i % 2 == 0)
                {
                    float r = (i + 2) * Mathf.PI * 2 / sides;
                    Vector3 c = new Vector3(Mathf.Cos(r), 0, Mathf.Sin(r));
                    Quad(bottom + up, bottom + up + c * above, bottom + up + b * above, bottom + up + a * above, color);
                }
            }
        }
    }

    /// <summary> The whole floor in one mesh, with the light of its torches worked out for each corner </summary>
    public sealed class FloorMesh : DungeonMesh
    {
        struct Lamp { public Vector3 At; public Color Color; public float Reach; }

        public const float Height = 1.5f;
        const int Cell = 6;

        readonly Floor floor;
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly List<int>[] near; // the lamps that may reach each square of 6 x 6 tiles
        readonly int columns;
        readonly System.Random random;
        bool glowing;

        public int Lamps => lamps.Count;

        public static readonly Color[] KeyColors =
        {
            Color.white, new Color(0.95f, 0.18f, 0.14f), new Color(0.12f, 0.45f, 1f), new Color(1f, 0.68f, 0.05f), new Color(0.15f, 0.8f, 0.25f), new Color(0.72f, 0.22f, 0.95f), new Color(0.1f, 0.85f, 0.85f),
        };
        static readonly Color Fire = new Color(1f, 0.56f, 0.24f), Calm = new Color(0.35f, 0.75f, 0.6f);

        public static Vector3 World(Floor floor, float x, float y, float height = 0) => new Vector3(x - floor.Width * 0.5f, height, y - floor.Height * 0.5f);

        public FloorMesh(Floor floor)
        {
            this.floor = floor;
            random = new System.Random(floor.Mission.Settings.Seed * 7 + 1);
            columns = floor.Width / Cell + 1;
            near = new List<int>[columns * (floor.Height / Cell + 1)];
            var torches = Hang();
            Stones();
            foreach (var (at, wall) in torches) Torch(at, wall);
            foreach (var room in floor.Mission.Rooms) Furnish(room);
            foreach (var link in floor.Mission.Links) if (link.Drop) Arrows(link);
        }

        Vector3 W(float x, float y, float height = 0) => World(floor, x, y, height);

        void Shine(Vector2 at, float height, Color color, float reach)
        {
            int id = lamps.Count;
            lamps.Add(new Lamp { At = new Vector3(at.x, height, at.y), Color = color, Reach = reach });
            for (int y = Mathf.Max(0, (int)(at.y - reach) / Cell); y <= (int)(at.y + reach) / Cell && y < near.Length / columns; y++)
                for (int x = Mathf.Max(0, (int)(at.x - reach) / Cell); x <= (int)(at.x + reach) / Cell && x < columns; x++)
                    (near[y * columns + x] ?? (near[y * columns + x] = new List<int>())).Add(id);
        }

        /// <summary> Chooses walls for the torches: some in each room, evenly spread, and one here and there in the corridors </summary>
        List<(Vector2, Vector2)> Hang()
        {
            var placed = new List<(Vector2, Vector2)>();
            var walls = new Dictionary<int, List<(Vector2, Vector2)>>();
            for (int y = 0; y < floor.Height; y++)
                for (int x = 0; x < floor.Width; x++)
                {
                    int id = floor.At(x, y);
                    if (id < 0) continue;
                    foreach (var side in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
                    {
                        if (floor.Open(x + side.x, y + side.y)) continue;
                        if (!walls.TryGetValue(id, out var list)) walls[id] = list = new List<(Vector2, Vector2)>();
                        list.Add((new Vector2(x + 0.5f + side.x * 0.42f, y + 0.5f + side.y * 0.42f), -(Vector2)side));
                    }
                }
            foreach (var room in floor.Mission.Rooms)
            {
                Vector2 middle = floor.Middle(room);
                if (room.Kind == RoomKind.Key) Shine(middle, 1.3f, KeyColors[room.Key] * 1.7f, 6);
                if (room.Kind == RoomKind.Boss) Shine(middle, 1.5f, new Color(1f, 0.12f, 0.08f) * 2.2f, 9);
                if (room.Kind == RoomKind.Rest || room.Kind == RoomKind.Start) Shine(middle, 0.7f, (room.Kind == RoomKind.Rest ? Fire : Calm) * 1.7f, 8);
            }
            foreach (var pair in walls)
            {
                bool room = pair.Key < floor.Mission.Rooms.Count;
                int wanted = room ? Mathf.Clamp(pair.Value.Count / 9, 1, 4) : pair.Value.Count > 22 ? 2 : pair.Value.Count > 8 ? 1 : 0;
                float apart = 5;
                for (int tries = 0; tries < 60 && wanted > 0; tries++)
                {
                    var (at, wall) = pair.Value[random.Next(pair.Value.Count)];
                    bool free = true;
                    foreach (var other in placed) free &= Vector2.Distance(other.Item1, at) > apart;
                    apart *= 0.98f;
                    if (!free) continue;
                    placed.Add((at, wall));
                    Shine(at, 1.05f, Fire * (room ? 1.25f : 0.8f), room ? 7.5f : 5.5f);
                    wanted--;
                }
            }
            return placed;
        }

        protected override Color LightAt(Vector3 position, Vector3 normal)
        {
            if (glowing) return light;
            float x = position.x + floor.Width * 0.5f, y = position.z + floor.Height * 0.5f;
            // A little off the wall, or a corner would be inside the rock
            var eye = new Vector2(x, y) + new Vector2(normal.x, normal.z) * 0.06f + inwards * 0.04f;
            var sum = new Color(0.055f, 0.065f, 0.1f);
            int cell = Mathf.Clamp((int)y / Cell, 0, near.Length / columns - 1) * columns + Mathf.Clamp((int)x / Cell, 0, columns - 1);
            if (near[cell] == null) return sum;
            foreach (int i in near[cell])
            {
                var lamp = lamps[i];
                var to = new Vector3(lamp.At.x - x, lamp.At.y - position.y, lamp.At.z - y);
                float away = to.magnitude;
                if (away > lamp.Reach) continue;
                float facing = Vector3.Dot(normal, to) / Mathf.Max(away, 0.05f) * 0.8f + 0.2f;
                if (facing <= 0 || !floor.Sees(eye, new Vector2(lamp.At.x, lamp.At.z))) continue;
                float fade = 1 - away / lamp.Reach;
                sum += lamp.Color * (facing * fade * fade * 1.5f);
            }
            return sum;
        }

        Vector2 inwards; // from the corner being lit to the middle of its tile

        float Noise(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ h >> 13) * 1274126177;
                return (h ^ h >> 16) % 1024 / 1024f;
            }
        }

        Color Stone(int id, float noise)
        {
            var color = Color.Lerp(new Color(0.3f, 0.29f, 0.29f), new Color(0.42f, 0.4f, 0.38f), noise);
            if (id >= floor.Mission.Rooms.Count) return color * 0.8f;
            var room = floor.Mission.Rooms[id];
            if (room.Kind == RoomKind.Boss) return Color.Lerp(color, new Color(0.36f, 0.16f, 0.15f), 0.6f);
            if (room.Kind == RoomKind.Rest || room.Kind == RoomKind.Start) return Color.Lerp(color, new Color(0.24f, 0.36f, 0.2f), 0.25f + noise * 0.4f);
            if (room.Region > 0) return Color.Lerp(color, KeyColors[room.Region] * 0.5f, 0.24f);
            return color;
        }

        void Stones()
        {
            for (int y = -1; y <= floor.Height; y++)
                for (int x = -1; x <= floor.Width; x++)
                {
                    owner = floor.At(x, y);
                    if (owner >= 0) { Tile(x, y); continue; }
                    // Rock is only drawn next to a room, and seen with it
                    for (int j = -1; j <= 1 && owner < 0; j++) for (int i = -1; i <= 1 && owner < 0; i++) owner = floor.At(x + i, y + j);
                    if (owner < 0) continue;
                    glowing = true;
                    light = new Color(0.2f, 0.2f, 0.25f);
                    Quad(W(x, y, Height), W(x, y + 1, Height), W(x + 1, y + 1, Height), W(x + 1, y, Height), new Color(0.2f, 0.19f, 0.22f) * (0.85f + Noise(x, y) * 0.3f));
                    glowing = false;
                }
        }

        void Tile(int x, int y)
        {
            var color = Stone(owner, Noise(x, y));
            int first = positions.Count;
            var corners = new[] { new Vector2(x, y), new Vector2(x, y + 1), new Vector2(x + 1, y + 1), new Vector2(x + 1, y) };
            foreach (var c in corners)
            {
                inwards = new Vector2(x + 0.5f, y + 0.5f) - c;
                var l = LightAt(W(c.x, c.y), Vector3.up);
                // Corners against a wall are darker
                int rock = 0;
                for (int j = -1; j <= 0; j++) for (int i = -1; i <= 0; i++) if (!floor.Open((int)c.x + i, (int)c.y + j)) rock++;
                l *= 1 - 0.17f * rock;
                positions.Add(W(c.x, c.y)); normals.Add(Vector3.up); colors.Add(color); lights.Add(new Vector4(l.r, l.g, l.b, owner));
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });

            foreach (var side in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
            {
                if (floor.Open(x + side.x, y + side.y)) continue;
                Vector2 middle = new Vector2(x + 0.5f + side.x * 0.5f, y + 0.5f + side.y * 0.5f), along = new Vector2(-side.y, side.x) * 0.5f;
                Vector2 a = middle + along, b = middle - along;
                // Two courses of stone, the lower one darker
                for (int k = 0; k < 2; k++)
                {
                    float low = k * Height / 2, high = low + Height / 2;
                    var stone = color * (0.8f + 0.25f * Noise(x * 3 + side.x + k * 7, y * 5 + side.y));
                    int start = positions.Count;
                    var n = new Vector3(-side.x, 0, -side.y);
                    foreach (var (p, h) in new[] { (a, low), (a, high), (b, high), (b, low) })
                    {
                        inwards = (middle - p) * 0.2f - (Vector2)side;
                        var l = LightAt(W(p.x, p.y, h), n) * (h == 0 ? 0.6f : 1);
                        positions.Add(W(p.x, p.y, h)); normals.Add(n); colors.Add(stone); lights.Add(new Vector4(l.r, l.g, l.b, owner));
                    }
                    // Clockwise as seen from inside the room
                    bool flip = Vector3.Dot(Vector3.Cross(positions[start + 1] - positions[start], positions[start + 2] - positions[start]), n) < 0;
                    triangles.AddRange(flip ? new[] { start, start + 2, start + 1, start, start + 3, start + 2 } : new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }
            inwards = Vector2.zero;
        }

        void Torch(Vector2 at, Vector2 wall)
        {
            owner = floor.At(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
            glowing = true;
            light = Color.white * 0.5f;
            Box(W(at.x, at.y, 0.7f), new Vector3(0.09f, 0.3f, 0.09f), new Color(0.3f, 0.18f, 0.1f));
            light = Color.white * 3;
            Box(W(at.x + wall.x * 0.03f, at.y + wall.y * 0.03f, 1), new Vector3(0.17f, 0.24f, 0.17f), Fire, 0.07f);
            glowing = false;
        }

        void Furnish(Room room)
        {
            owner = room.Id;
            Vector2 m = floor.Middle(room);
            if (room.Kind == RoomKind.Key)
            {
                Prism(W(m.x, m.y), 0.62f, 0.52f, 0.16f, 8, new Color(0.45f, 0.44f, 0.46f));
                Prism(W(m.x, m.y, 0.16f), 0.3f, 0.26f, 0.4f, 8, new Color(0.5f, 0.48f, 0.5f));
            }
            else if (room.Kind == RoomKind.Rest || room.Kind == RoomKind.Start)
            {
                bool rest = room.Kind == RoomKind.Rest;
                Prism(W(m.x, m.y), 0.6f, 0.5f, 0.14f, 8, new Color(0.38f, 0.36f, 0.36f));
                glowing = true;
                light = Color.white * 2.6f;
                Prism(W(m.x, m.y, 0.14f), 0.3f, 0.04f, rest ? 0.62f : 0.1f, 6, rest ? Fire : Calm);
                glowing = false;
            }
            else if (room.Kind == RoomKind.Treasure)
            {
                Box(W(m.x, m.y), new Vector3(0.9f, 0.4f, 0.6f), new Color(0.42f, 0.24f, 0.11f));
                Box(W(m.x, m.y, 0.4f), new Vector3(0.94f, 0.22f, 0.64f), new Color(0.5f, 0.29f, 0.13f), 0.1f);
                glowing = true;
                light = Color.white * 1.2f;
                Box(W(m.x, m.y - 0.32f, 0.26f), new Vector3(0.16f, 0.2f, 0.06f), new Color(1f, 0.75f, 0.2f));
                glowing = false;
            }
        }

        /// <summary> Marks on the ground that say which way a drop can be taken </summary>
        void Arrows(Link link)
        {
            owner = floor.IdOf(link);
            glowing = true;
            light = Color.white * 0.75f;
            var way = floor.Ways[link.Id];
            for (int i = 1; i < way.Count; i++)
            {
                Vector2 a = way[i - 1], b = way[i], d = (b - a).normalized, s = new Vector2(-d.y, d.x);
                for (float t = 0.8f; t < Vector2.Distance(a, b); t += 1.6f)
                {
                    Vector2 p = a + d * t;
                    if (floor.At(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y)) != owner) continue;
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector2 tip = p + d * 0.35f, end = p + s * (side * 0.5f) - d * 0.1f, back = d * -0.2f;
                        Vector3 q = W(tip.x, tip.y, 0.02f), r = W(end.x, end.y, 0.02f), u = W(end.x + back.x, end.y + back.y, 0.02f), v = W(tip.x + back.x, tip.y + back.y, 0.02f);
                        if (side > 0) Quad(q, v, u, r, new Color(0.75f, 0.8f, 0.9f)); else Quad(q, r, u, v, new Color(0.75f, 0.8f, 0.9f));
                    }
                }
            }
            glowing = false;
        }
    }
}
