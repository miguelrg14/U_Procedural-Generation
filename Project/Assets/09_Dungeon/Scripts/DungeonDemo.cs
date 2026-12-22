// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using ProcGen.Shared;

namespace ProcGen.Dungeon
{
    /// <summary> A dungeon of locks and keys, made as a graph first, and somebody walking through it for the first time </summary>
    [DemoScene("DG_Dungeon")]
    public class DungeonDemo : MonoBehaviour
    {
        sealed class Made
        {
            public Mission Mission;
            public Floor Floor;
            public Solver Solver;
            public Explorer Explorer;
            public FloorMesh Mesh;
            public float PlanMs, SolveMs, MeshMs;
        }

        enum Walk { Explorer, Shortest, You }

        DungeonSettings settings = DungeonSettings.Default, asked;
        Task<Made> work;
        Made made;
        Mesh mesh, slime, person, bars, key, boss;
        Material material;
        MeshFilter body;
        MaterialPropertyBlock block;
        Texture2D seenTexture;
        readonly float[] seen = new float[256];
        readonly bool[] known = new bool[256];

        bool graph = true, fog = true, follow;
        Walk walk;
        float speed = 9, ended;
        // Where the walk is: which link, and how far along it
        int step;
        float along;
        Vector2 at, way = Vector2.up;
        int keys;
        float walked;
        readonly float[] opened = new float[256], gone = new float[64];
        readonly List<Link> route = new List<Link>();

        OrbitCamera orbit;
        Camera cam;
        ShapeBatch shapes;
        GUIStyle label;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            fog = Array.IndexOf(args, "-dgAll") < 0;
            graph = Array.IndexOf(args, "-dgPlain") < 0;
            follow = Array.IndexOf(args, "-dgFollow") >= 0;
            int at = Array.IndexOf(args, "-dgSpeed");
            if (at >= 0 && at + 1 < args.Length) float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out speed);

            shapes = new ShapeBatch();
            block = new MaterialPropertyBlock();
            seenTexture = new Texture2D(256, 1, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            material = new Material(Resources.Load<Shader>("ProcGen-Dungeon")) { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture("_Seen", seenTexture);
            var holder = new GameObject("Dungeon", typeof(MeshFilter), typeof(MeshRenderer));
            body = holder.GetComponent<MeshFilter>();
            holder.GetComponent<MeshRenderer>().sharedMaterial = material;
            MakeThings();

            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                cam.fieldOfView = 34;
                cam.nearClipPlane = 1; cam.farClipPlane = 600;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.045f, 0.047f, 0.068f);
                orbit.MinDistance = 12; orbit.MaxDistance = 320;
                orbit.Yaw = 0; orbit.Pitch = 62;
            }
            Ask();
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            foreach (var m in new[] { mesh, slime, person, bars, key, boss }) Destroy(m);
            Destroy(material); Destroy(seenTexture);
        }

        void MakeThings()
        {
            var dark = new Color(0.04f, 0.03f, 0.05f);
            var m = new DungeonMesh();
            m.Prism(Vector3.zero, 0.42f, 0.36f, 0.24f, 10, Color.white);
            m.Prism(Vector3.up * 0.24f, 0.36f, 0.14f, 0.22f, 10, Color.white);
            m.Box(new Vector3(-0.12f, 0.2f, -0.35f), new Vector3(0.08f, 0.11f, 0.08f), dark);
            m.Box(new Vector3(0.12f, 0.2f, -0.35f), new Vector3(0.08f, 0.11f, 0.08f), dark);
            slime = m.ToMesh("Slime");
            m = new DungeonMesh();
            m.Prism(Vector3.zero, 1.15f, 1.0f, 0.8f, 10, Color.white);
            m.Prism(Vector3.up * 0.8f, 1.0f, 0.45f, 0.7f, 10, Color.white);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Prism(new Vector3(s * 0.6f, 1.15f, 0), 0.2f, 0, 0.8f, 6, new Color(0.8f, 0.75f, 0.65f));
                m.Box(new Vector3(s * 0.36f, 0.75f, -0.95f), new Vector3(0.26f, 0.2f, 0.12f), new Color(4f, 2.4f, 0.4f));
            }
            boss = m.ToMesh("Boss");
            m = new DungeonMesh();
            m.Prism(Vector3.zero, 0.34f, 0.2f, 0.62f, 8, new Color(0.25f, 0.45f, 0.75f));
            m.Prism(Vector3.up * 0.62f, 0.19f, 0.15f, 0.27f, 8, new Color(0.85f, 0.65f, 0.5f));
            m.Prism(Vector3.up * 0.8f, 0.24f, 0, 0.3f, 8, new Color(0.2f, 0.34f, 0.62f));
            m.Box(new Vector3(0.32f, 0.36f, 0.2f), new Vector3(0.14f, 0.2f, 0.14f), new Color(4f, 2.6f, 1f));
            person = m.ToMesh("Person");
            m = new DungeonMesh();
            for (int i = -2; i <= 2; i++) m.Box(new Vector3(i * 0.42f, 0, 0), new Vector3(0.16f, 1.3f, 0.16f), Color.white);
            m.Box(new Vector3(0, 0.4f, 0), new Vector3(2, 0.14f, 0.22f), Color.white);
            m.Box(new Vector3(0, 0.95f, 0), new Vector3(2, 0.14f, 0.22f), Color.white);
            bars = m.ToMesh("Bars");
            m = new DungeonMesh();
            m.Box(new Vector3(0, 0, 0), new Vector3(0.1f, 0.5f, 0.08f), Color.white);
            m.Box(new Vector3(0.12f, 0.04f, 0), new Vector3(0.16f, 0.08f, 0.08f), Color.white);
            m.Box(new Vector3(0.1f, 0.18f, 0), new Vector3(0.12f, 0.07f, 0.08f), Color.white);
            foreach (var (x, y, w, h) in new[] { (0f, 0.5f, 0.34f, 0.09f), (0f, 0.75f, 0.34f, 0.09f), (-0.13f, 0.5f, 0.09f, 0.34f), (0.13f, 0.5f, 0.09f, 0.34f) }) m.Box(new Vector3(x, y, 0), new Vector3(w, h, 0.08f), Color.white);
            key = m.ToMesh("Key");
        }

        void Ask()
        {
            var wanted = asked = settings;
            work = Threads.Run(() =>
            {
                var result = new Made();
                var watch = Stopwatch.StartNew();
                result.Mission = new Mission(wanted);
                result.Floor = new Floor(result.Mission);
                result.PlanMs = (float)watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                result.Solver = new Solver(result.Mission);
                result.Explorer = new Explorer(result.Mission);
                result.SolveMs = (float)watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                result.Mesh = new FloorMesh(result.Floor);
                result.MeshMs = (float)watch.Elapsed.TotalMilliseconds;
                return result;
            });
        }

        void Show(Made result)
        {
            made = result;
            Destroy(mesh);
            mesh = made.Mesh.ToMesh("Dungeon");
            body.sharedMesh = mesh;
            material.SetVector("_Shift", new Vector4(made.Floor.Width % 2 * 0.5f, made.Floor.Height % 2 * 0.5f));
            Restart();
            Frame();
            if (follow && orbit != null) { orbit.Target = FloorMesh.World(made.Floor, at.x, at.y); orbit.Distance = 40; }
        }

        void Restart()
        {
            step = 0; along = 0; keys = 0; walked = 0; ended = 0;
            Array.Clear(known, 0, known.Length); Array.Clear(seen, 0, seen.Length); Array.Clear(opened, 0, opened.Length); Array.Clear(gone, 0, gone.Length);
            at = made.Floor.Middle(made.Mission.Start);
            route.Clear();
            if (walk == Walk.Shortest)
                for (int i = 1; i < made.Solver.Route.Count; i++)
                {
                    Room a = made.Solver.Route[i - 1], b = made.Solver.Route[i];
                    Link best = null;
                    foreach (var link in a.Links) if (link.Other(a) == b && (best == null || link.Length < best.Length)) best = link;
                    route.Add(best);
                }
            else if (walk == Walk.Explorer) route.AddRange(made.Explorer.Walk);
            Arrive(made.Mission.Start);
        }

        void Frame()
        {
            if (orbit == null) return;
            float left = float.MaxValue, right = 0, low = float.MaxValue, high = 0;
            foreach (var r in made.Floor.Areas) { left = Mathf.Min(left, r.xMin); right = Mathf.Max(right, r.xMax); low = Mathf.Min(low, r.yMin); high = Mathf.Max(high, r.yMax); }
            whole = FloorMesh.World(made.Floor, (left + right) / 2, (low + high) / 2);
            float free = Screen.width * PanelGUI.FreeScreenFraction / Mathf.Max(1, Screen.height), half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            wholeDistance = Mathf.Max((right - left + 12) / 2 / (half * Mathf.Max(0.5f, free)), (high - low + 6) / 2 / half * 0.95f);
            orbit.Target = whole; orbit.Distance = wholeDistance;
        }

        Vector3 whole;
        float wholeDistance;

        void Update()
        {
            if (work == null && !asked.Equals(settings)) Ask();
            if (work != null && work.IsCompleted)
            {
                var done = work;
                work = null;
                if (done.IsFaulted) UnityEngine.Debug.LogException(done.Exception); else Show(done.Result);
            }
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) settings.Seed = settings.Seed % 999 + 1;
            if (LabInput.KeyDown(Key.G)) graph = !graph;
            if (LabInput.KeyDown(Key.F)) follow = !follow;
            if (made == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (walk == Walk.You) Steer(dt); else Advance(dt * speed);
            Look(dt);
            if (follow && orbit != null) orbit.Target = Vector3.Lerp(orbit.Target, FloorMesh.World(made.Floor, at.x, at.y), 1 - Mathf.Exp(-dt * 5));
            var place = FloorMesh.World(made.Floor, at.x, at.y, 1.1f);
            material.SetVector("_Walker", new Vector4(place.x, place.y, place.z, 7.5f));
            DrawThings();
            if (graph) DrawGraph();
        }

        void LateUpdate()
        {
            if (cam == null) return;
            // The middle of the picture goes to the middle of what the panels leave free
            cam.ResetProjectionMatrix();
            var projection = cam.projectionMatrix;
            projection.m02 = (PanelGUI.ScreenWidth - PanelGUI.LeftInset) / Mathf.Max(1, Screen.width);
            cam.projectionMatrix = projection;
        }

        // ------------------------------------------------------------------ walking

        void Advance(float distance)
        {
            if (step >= route.Count)
            {
                ended += Time.deltaTime;
                if (ended > 5) Restart();
                return;
            }
            var link = route[step];
            var from = Room(step);
            var corners = made.Floor.Ways[link.Id];
            along += distance; walked += distance;
            opened[link.Id] = Mathf.Max(opened[link.Id], 0.001f);
            float left = along;
            for (int i = 1; i < corners.Count; i++)
            {
                Vector2 a = from == link.A ? corners[i - 1] : corners[corners.Count - i], b = from == link.A ? corners[i] : corners[corners.Count - 1 - i];
                float length = Vector2.Distance(a, b);
                if (left <= length)
                {
                    at = Vector2.Lerp(a, b, left / length);
                    way = (b - a).normalized;
                    return;
                }
                left -= length;
            }
            var to = link.Other(from);
            at = made.Floor.Middle(to);
            step++; along = 0;
            Arrive(to);
        }

        Room Room(int index) => walk == Walk.Shortest ? made.Solver.Route[index] : made.Explorer.Rooms[index];

        void Arrive(Room room)
        {
            if (room.Key > 0) keys |= 1 << room.Key;
            if (gone[room.Id] == 0) gone[room.Id] = 0.001f;
        }

        void Steer(float dt)
        {
            Vector2 push = Vector2.zero;
            if (LabInput.KeyHeld(Key.W) || LabInput.KeyHeld(Key.UpArrow)) push.y++;
            if (LabInput.KeyHeld(Key.S) || LabInput.KeyHeld(Key.DownArrow)) push.y--;
            if (LabInput.KeyHeld(Key.D) || LabInput.KeyHeld(Key.RightArrow)) push.x++;
            if (LabInput.KeyHeld(Key.A) || LabInput.KeyHeld(Key.LeftArrow)) push.x--;
            if (push == Vector2.zero) return;
            float yaw = -orbit.Yaw * Mathf.Deg2Rad;
            push = new Vector2(push.x * Mathf.Cos(yaw) - push.y * Mathf.Sin(yaw), push.x * Mathf.Sin(yaw) + push.y * Mathf.Cos(yaw)).normalized;
            way = push;
            var move = push * (dt * 7);
            // One axis after the other, to slide along the walls
            if (Fits(at + new Vector2(move.x, 0))) { at.x += move.x; walked += Mathf.Abs(move.x); }
            if (Fits(at + new Vector2(0, move.y))) { at.y += move.y; walked += Mathf.Abs(move.y); }
            int here = made.Floor.At(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
            if (here >= 0 && here < made.Mission.Rooms.Count && Vector2.Distance(at, made.Floor.Middle(made.Mission.Rooms[here])) < 2.2f) Arrive(made.Mission.Rooms[here]);
        }

        bool Fits(Vector2 p)
        {
            const float r = 0.3f;
            int before = made.Floor.At(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y)), rooms = made.Mission.Rooms.Count;
            for (int k = 0; k < 4; k++)
            {
                int id = made.Floor.At(Mathf.FloorToInt(p.x + (k % 2 == 0 ? -r : r)), Mathf.FloorToInt(p.y + (k < 2 ? -r : r)));
                if (id < 0) return false;
                if (id < rooms || before >= rooms) continue;
                var link = made.Mission.Links[id - rooms];
                if (link.Drop && before == link.B.Id) return false; // a drop cannot be climbed
            }
            foreach (var link in made.Mission.Links)
            {
                if (link.Lock == 0) continue;
                var door = made.Floor.Doors[link.Id];
                bool x = made.Floor.DoorAlongX[link.Id];
                if (Mathf.Abs(p.x - door.x) > (x ? 0.5f : 1.2f) || Mathf.Abs(p.y - door.y) > (x ? 1.2f : 0.5f)) continue;
                if ((keys >> link.Lock & 1) == 0) return false;
                opened[link.Id] = Mathf.Max(opened[link.Id], 0.001f);
            }
            return true;
        }

        void Look(float dt)
        {
            int here = made.Floor.At(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
            if (here >= 0) known[here] = true;
            int rooms = made.Mission.Rooms.Count;
            var pixels = seenTexture.GetRawTextureData<byte>();
            for (int i = 0; i < 256; i++)
            {
                bool visible = !fog || known[i] || i == DungeonMesh.Always;
                seen[i] = Mathf.MoveTowards(seen[i], visible ? 1 : 0, dt * 2.5f);
                pixels[i] = (byte)(seen[i] * 255);
            }
            seenTexture.Apply(false);
            for (int i = 0; i < made.Mission.Links.Count; i++) if (opened[i] > 0) opened[i] = Mathf.Min(1, opened[i] + dt * 2.5f);
            for (int i = 0; i < rooms && i < gone.Length; i++) if (gone[i] > 0) gone[i] = Mathf.Min(1, gone[i] + dt * 2.5f);
        }

        // ------------------------------------------------------------------ drawing

        void Draw(Mesh what, Vector3 where, float turn, float size, Color tint)
        {
            block.SetColor("_Tint", tint);
            Graphics.RenderMesh(new RenderParams(material) { matProps = block, worldBounds = new Bounds(where, Vector3.one * 6) }, what, 0, Matrix4x4.TRS(where, Quaternion.Euler(0, turn, 0), Vector3.one * size));
        }

        void DrawThings()
        {
            float t = Time.time;
            foreach (var room in made.Mission.Rooms)
            {
                if (seen[room.Id] < 0.5f) continue;
                Vector2 middle = made.Floor.Middle(room);
                float left = 1 - gone[room.Id];
                if (room.Key > 0 && left > 0.01f) Draw(key, FloorMesh.World(made.Floor, middle.x, middle.y, 0.75f + 0.08f * Mathf.Sin(t * 2.4f)), t * 70, 1.1f * left, FloorMesh.KeyColors[room.Key] * 2.6f);
                if (room.Kind == RoomKind.Boss && left > 0.01f) Draw(boss, FloorMesh.World(made.Floor, middle.x, middle.y), 0, left * (1 + 0.03f * Mathf.Sin(t * 3)), new Color(0.8f, 0.16f, 0.2f));
                if (room.Kind != RoomKind.Fight && room.Kind != RoomKind.Key || left < 0.01f) continue;
                // The more tension, the more of them
                int many = Mathf.RoundToInt(room.Tension * 6);
                var area = made.Floor.Areas[room.Id];
                for (int i = 0; i < many; i++)
                {
                    float a = i * 2.4f + room.Id, r = Mathf.Min(area.width, area.height) * (0.24f + 0.1f * (i % 2));
                    var p = middle + new Vector2(Mathf.Cos(a + t * 0.25f), Mathf.Sin(a + t * 0.25f)) * r;
                    if (!made.Floor.Open(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) continue;
                    Draw(slime, FloorMesh.World(made.Floor, p.x, p.y, Mathf.Abs(Mathf.Sin(t * 4 + i)) * 0.16f), 20 * i, (0.8f + room.Tension * 0.6f) * left, Color.Lerp(new Color(0.25f, 0.75f, 0.3f), new Color(0.85f, 0.25f, 0.5f), room.Tension));
                }
            }
            foreach (var link in made.Mission.Links)
            {
                if (link.Lock == 0) continue;
                int id = made.Floor.IdOf(link);
                bool visible = !fog || seen[id] > 0.3f || seen[link.A.Id] > 0.3f || seen[link.B.Id] > 0.3f;
                if (!visible || opened[link.Id] >= 1) continue;
                var door = made.Floor.Doors[link.Id];
                Draw(bars, FloorMesh.World(made.Floor, door.x, door.y, -opened[link.Id] * 1.4f), made.Floor.DoorAlongX[link.Id] ? 90 : 0, 1, FloorMesh.KeyColors[link.Lock] * 1.3f);
            }
            Draw(person, FloorMesh.World(made.Floor, at.x, at.y), Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 1.15f, Color.white * 1.3f);
        }

        static readonly Vector3[] ring = new Vector3[20];

        void Disc(Vector3 middle, float radius, Color color)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                float a = -i * Mathf.PI * 2 / ring.Length;
                ring[i] = middle + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
            }
            shapes.ConvexPolygon(ring, color);
        }

        static readonly Vector3[] quad = new Vector3[4];

        void Stroke(Vector3 a, Vector3 b, float width, Color color)
        {
            var side = new Vector3(a.z - b.z, 0, b.x - a.x).normalized * (width / 2);
            (quad[0], quad[1], quad[2], quad[3]) = (a - side, a + side, b + side, b - side);
            shapes.ConvexPolygon(quad, color);
        }

        Vector3 Node(Room room, float height = 2.2f) { var m = made.Floor.Middle(room); return FloorMesh.World(made.Floor, m.x, m.y, height); }

        void DrawGraph()
        {
            shapes.Clear();
            foreach (var link in made.Mission.Links)
            {
                Vector3 a = Node(link.A), b = Node(link.B);
                var color = link.Lock > 0 ? FloorMesh.KeyColors[link.Lock] : link.Drop ? new Color(0.6f, 0.65f, 0.75f) : FloorMesh.KeyColors[link.A.Region] * 0.55f;
                color.a = 0.9f;
                if (!link.Drop) { Stroke(a, b, link.Lock > 0 ? 0.7f : 0.4f, color); continue; }
                // One way: dashes and the head of an arrow
                float length = Vector3.Distance(a, b);
                Vector3 d = (b - a) / length, s = new Vector3(-d.z, 0, d.x);
                for (float t = 2; t < length - 3.4f; t += 1.6f) Stroke(a + d * t, a + d * (t + 0.9f), 0.3f, color);
                Vector3 tip = b - d * 2;
                Stroke(tip - d * 1.2f + s * 0.8f, tip, 0.35f, color);
                Stroke(tip - d * 1.2f - s * 0.8f, tip, 0.35f, color);
            }
            foreach (var room in made.Mission.Rooms)
            {
                bool big = room.Kind == RoomKind.Boss || room.Kind == RoomKind.Start || room.Key > 0;
                float r = big ? 1.7f : 1.2f;
                Disc(Node(room, 2.25f), r, room.Region == 0 ? new Color(0.75f, 0.75f, 0.75f) : FloorMesh.KeyColors[room.Region]);
                Disc(Node(room, 2.3f), r * 0.78f, room.Key > 0 ? FloorMesh.KeyColors[room.Key] : Color.Lerp(new Color(0.015f, 0.018f, 0.03f), new Color(0.6f, 0.03f, 0.03f), room.Tension * room.Tension));
            }
            Disc(FloorMesh.World(made.Floor, at.x, at.y, 2.4f), 1.25f, Color.white);
            Disc(FloorMesh.World(made.Floor, at.x, at.y, 2.45f), 0.9f, new Color(0.03f, 0.35f, 1f));
            shapes.Render();
        }

        void OnGUI()
        {
            if (graph && made != null && cam != null && Event.current.type == EventType.Repaint) DrawNames();
            PanelGUI.Begin();
            PanelGUI.Title("Dungeon", "A mission of locks and keys, and then the rooms to play it in");

            PanelGUI.Header("Mission");
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 1, 999);
            settings.Rooms = PanelGUI.IntSlider("Rooms", settings.Rooms, 8, 45);
            settings.Locks = PanelGUI.IntSlider("Locks", settings.Locks, 0, 6);
            settings.Loops = Mathf.Round(PanelGUI.Slider("Shortcuts", settings.Loops, 0, 1, "0 %") * 20) / 20;
            settings.Drops = PanelGUI.Toggle("One-way drops between areas", settings.Drops);

            PanelGUI.Header("Who walks");
            var chosen = PanelGUI.Toolbar(walk, new[] { "Explorer", "Shortest", "You" });
            if (chosen != walk) { walk = chosen; follow = walk == Walk.You; if (made != null) { Restart(); if (follow) orbit.Distance = 34; else Frame(); } }
            PanelGUI.Muted(walk == Walk.You ? "WASD or arrows. Pick up keys by walking up to them." : walk == Walk.Explorer ? "Goes to the nearest place it has not seen, as somebody new would." : "Knows it all: the fastest way to the boss.");
            if (walk != Walk.You) speed = PanelGUI.Slider("Speed", speed, 2, 60, "0 tiles/s");
            bool followed = PanelGUI.Toggle("Follow (F)", follow);
            if (followed != follow) { follow = followed; if (follow) orbit.Distance = 40; else Frame(); }
            fog = PanelGUI.Toggle("Hide what has not been seen", fog);
            graph = PanelGUI.Toggle("Show the mission graph (G)", graph);
            if (PanelGUI.Button("Start again")) if (made != null) Restart();

            if (made != null)
            {
                PanelGUI.Header(work != null ? "Working…" : "Results");
                int taken = 0;
                for (int k = 1; k <= made.Mission.Settings.Locks; k++) if ((keys >> k & 1) != 0) taken++;
                PanelGUI.Value("Keys in hand", $"{taken} of {made.Mission.Settings.Locks}");
                PanelGUI.Value("Walked", $"{walked:0} tiles");
                PanelGUI.Value("Explorer · shortest", $"{made.Explorer.Length:0} · {made.Solver.Length:0} tiles");
                PanelGUI.Value("Rooms · links", $"{made.Mission.Rooms.Count} · {made.Mission.Links.Count}");
                PanelGUI.Value("Situations checked", $"{made.Solver.States:N0}");
                PanelGUI.Value("With no way out", $"{made.Solver.Traps}", made.Solver.Traps == 0 ? new Color(0.45f, 0.85f, 0.6f) : new Color(0.95f, 0.4f, 0.35f));
                PanelGUI.Muted("A situation is a room and the keys in hand. From every one that can be reached, the boss can too.");
                PanelGUI.Value("Plan · check · light", $"{made.PlanMs:0.0} · {made.SolveMs:0.0} · {made.MeshMs:0} ms");
                PanelGUI.Value("Torches and lamps", $"{made.Mesh.Lamps}");
            }
            PanelGUI.End();
        }

        void DrawNames()
        {
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset() };
            label.normal.textColor = Color.white;
            foreach (var room in made.Mission.Rooms)
            {
                string text = room.Kind == RoomKind.Start ? "S" : room.Kind == RoomKind.Boss ? "B" : room.Key > 0 ? "K" : room.Kind == RoomKind.Rest ? "z" : room.Kind == RoomKind.Treasure ? "$" : null;
                if (text == null) continue;
                Vector3 p = cam.WorldToScreenPoint(Node(room, 2.3f)), q = cam.WorldToScreenPoint(Node(room, 2.3f) + cam.transform.right);
                if (p.z < 0) continue;
                label.fontSize = Mathf.Clamp(Mathf.RoundToInt((q.x - p.x) * 1.5f), 6, 60);
                GUI.Label(new Rect(p.x - 40, Screen.height - p.y - 40, 80, 80), text, label);
            }
        }
    }
}
