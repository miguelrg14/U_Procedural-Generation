// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using ProcGen.Shared;

namespace ProcGen.Patterns
{
    /// <summary> A pottery where nobody paints: the glaze of each pot grows by itself, from two substances, from cells or from a slime mould </summary>
    [DemoScene("PT_Patterns")]
    public class PatternsDemo : MonoBehaviour
    {
        enum View { Pot, Tile, Map }
        enum Tool { Add, Wipe, Clay }

        sealed class Kept { public Mesh Mesh; public RenderTexture Cover; public Palette Colors; public float Width, Tall, Height, Heat, Turn; public Vector3 At; public float Moving; }
        struct Palette { public string Name; public Color Base, One, Two, Three; public Palette(string name, int a, int b, int c, int d) { Color C(int h) => new Color((h >> 16) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f).linear; Name = name; Base = C(a); One = C(b); Two = C(c); Three = C(d); } }

        static readonly (string name, float feed, float kill, float lean)[] Reactions = { ("Coral", 0.0545f, 0.062f, 0f), ("Leopard", 0.03f, 0.0615f, 0f), ("Zebra", 0.042f, 0.0605f, -0.35f), ("Hoops", 0.042f, 0.0605f, 0.35f), ("Maze", 0.029f, 0.057f, 0f), ("Holes", 0.039f, 0.058f, 0f), ("Worms", 0.078f, 0.061f, 0f), ("Giraffe", 0.098f, 0.0555f, 0f) };
        static readonly (string name, int seed)[] Rules = { ("Prints", 6), ("Weave", 21), ("Circuit", 763), ("Pebbles", 1262), ("Rings", 1504), ("Basket", 1994), ("Stitch", 1997), ("Storm", 250) };
        static readonly (string name, Habit habit)[] Habits = {
            ("Veins", new Habit { Look = 14f, Angle = 0.8f, Turn = 0.35f, Speed = 1f, Fade = 0.04f, Spread = 0.6f, Kinds = 1 }), ("Roots", new Habit { Look = 9f, Angle = 0.4f, Turn = 0.4f, Speed = 1f, Fade = 0.07f, Spread = 0.5f, Kinds = 1 }),
            ("Three rivals", new Habit { Look = 9f, Angle = 0.6f, Turn = 0.4f, Speed = 1f, Fade = 0.06f, Spread = 0.6f, Rivals = 1f, Kinds = 3 }), ("Two rivals", new Habit { Look = 16f, Angle = 1.6f, Turn = 0.7f, Speed = 1f, Fade = 0.05f, Spread = 0.6f, Rivals = 0.6f, Kinds = 2 }),
            ("Marble", new Habit { Look = 5f, Angle = 0.35f, Turn = 0.35f, Speed = 1f, Fade = 0.08f, Spread = 0.5f, Rivals = 0.8f, Kinds = 3 }), ("Islands", new Habit { Look = 12f, Angle = 2f, Turn = 1.2f, Speed = 1f, Fade = 0.05f, Spread = 0.6f, Kinds = 1 }) };
        static readonly Palette[] Palettes = { new Palette("Celadon", 0x8fb8a0, 0x1f4f4a, 0xc9dcc0, 0xe8e2c4), new Palette("Cobalt", 0xeae6da, 0x1c3f94, 0x9db4d8, 0x101f4f), new Palette("Tenmoku", 0x2a1712, 0xc98a3a, 0x6e3018, 0xf0d9a0), new Palette("Coral", 0xf2dcc4, 0xc8452f, 0xefa27e, 0x57201e), new Palette("Jade", 0x123b36, 0x7fd0a8, 0x2a7060, 0xf2f0c8), new Palette("Peacock", 0x14233f, 0x1fa3a6, 0xe0a12e, 0xd6472f), new Palette("Ink", 0xf0ece2, 0x23222a, 0xb4aca0, 0x7a2f2a), new Palette("Plum", 0xe6c7c0, 0x5a1f49, 0xb7698a, 0xf6ead2) };
        static readonly int[] Sizes = { 192, 256, 384 };

        Grower grower, apprentice; Kind kind; int[] chosen = { 0, 0, 0 }; Rule rule; int ruleSeed; Habit habit; float feed, kill, lean; int size = 1, seed = 1, palette = 1, hunted; bool hunting, running = true, turning = true;
        Pot pot; int potSeed = 5; Mesh potMesh, tile, box, plate; Material potStuff, tileStuff, wood, wall, wheel; MaterialPropertyBlock block; float turn, speed = 1f, owed, heat; View view; Tool tool; bool firing;
        readonly List<Kept> shelf = new List<Kept>(); int warm, warmSteps; Camera cam; float far = 8.2f, high = 1.75f; Vector3 lastHit; bool holding; float grabX; readonly Vector4[] places = new Vector4[8];
        readonly List<(float x, float y, float z)> p3 = new List<(float, float, float)>(); readonly List<(float u, float v)> uv2 = new List<(float, float)>(); readonly List<(float inside, float height)> ex2 = new List<(float, float)>(); readonly List<int> tris = new List<int>();
        const float Plinth = 0.16f; static readonly (Kind kind, int which, int palette, int pot, int steps)[] First = { (Kind.Reaction, 1, 2, 10, 5200), (Kind.Rings, 0, 6, 6, 150), (Kind.Slime, 2, 5, 13, 420), (Kind.Reaction, 2, 6, 14, 6000), (Kind.Rings, 5, 0, 17, 150), (Kind.Reaction, 7, 3, 5, 6000) };

        static float Arg(string name, float otherwise) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise; }

        void Awake()
        {
            var shader = Resources.Load<Shader>("Patterns-Studio"); Material M(float mode) { var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; m.SetFloat("_Mode", mode); m.SetFloat("_Relief", -1f); return m; }
            potStuff = M(0f); tileStuff = M(1f); wood = M(2f); wall = M(3f); wheel = M(4f); block = new MaterialPropertyBlock(); grower = new Grower(); apprentice = new Grower(); potMesh = Fresh(); tile = Quad(); box = Box(); plate = Plate();
            cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.17f, 0.15f); cam.fieldOfView = 30f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 60f;
            // -ptKind 0-2, -ptWhich N, -ptColor N, -ptPot N, -ptSteps N, -ptView 0-2, -ptFar D: for pictures
            kind = (Kind)(int)Arg("-ptKind", 0f); chosen[(int)kind] = (int)Arg("-ptWhich", 0f); palette = (int)Arg("-ptColor", 1f); potSeed = (int)Arg("-ptPot", 5f); view = (View)(int)Arg("-ptView", 0f); far = Arg("-ptFar", far); turn = Arg("-ptTurn", 0f); pot = new Pot(potSeed); Throw(pot, potMesh); Take(chosen[(int)kind]); grower.Grow((int)Arg("-ptSteps", 0f)); warm = 0; warmSteps = -1; if (Arg("-ptFire", 0f) > 0f) Fire();
        }

        void OnDestroy() { grower.Dispose(); apprentice.Dispose(); foreach (var k in shelf) Forget(k); foreach (var o in new UnityEngine.Object[] { potMesh, tile, box, plate, potStuff, tileStuff, wood, wall, wheel }) Destroy(o); }
        static void Forget(Kept k) { if (k.Cover != null) { k.Cover.Release(); Destroy(k.Cover); } Destroy(k.Mesh); }
        static Mesh Fresh() => new Mesh { hideFlags = HideFlags.HideAndDontSave };

        // ───────────────────────────── What grows ─────────────────────────────

        void Take(int which)
        {
            chosen[(int)kind] = which; if (which >= 0) switch (kind) { case Kind.Reaction: (_, feed, kill, lean) = Reactions[which]; break; case Kind.Rings: ruleSeed = Rules[which].seed; rule = Rule.Random(ruleSeed); break; default: habit = Habits[which].habit; break; } Again();
        }

        void Again()
        {
            if (kind != Kind.Reaction && view == View.Map) view = View.Pot; if (kind == Kind.Rings && rule == null) rule = Rule.Random(ruleSeed = Rules[0].seed); if (kind == Kind.Slime && habit.Kinds == 0) habit = Habits[0].habit;
            hunting = false; grower.Map = view == View.Map; Send(grower, kind); grower.Begin(kind, Dots(kind), seed, rule); grower.Show(); owed = 0f;
        }

        int Dots(Kind k) => k == Kind.Slime ? Sizes[size] * 2 : view == View.Map ? 384 : Sizes[size];
        void Send(Grower g, Kind k) { if (k == Kind.Reaction) g.Set(feed, kill, lean); else if (k == Kind.Rings) g.Set(rule); else g.Set(habit); }

        void Hunting()
        {
            // One rule for each frame until one of them gives something worth looking at
            hunted++; ruleSeed = UnityEngine.Random.Range(3000, 999999); var r = Rule.Random(ruleSeed); if (!Hunt.Good(r)) return; rule = r; chosen[1] = -1; Again();
        }

        /// <summary> The pots of the shelf are made at the start, a bit in each frame </summary>
        void Apprentice()
        {
            if (warm >= First.Length) return; var f = First[warm];
            if (warmSteps < 0)
            {
                warmSteps = 0; if (f.kind == Kind.Reaction) { var r = Reactions[f.which]; apprentice.Set(r.feed, r.kill, r.lean); } else if (f.kind == Kind.Rings) apprentice.Set(Rule.Random(Rules[f.which].seed)); else apprentice.Set(Habits[f.which].habit);
                apprentice.Begin(f.kind, f.kind == Kind.Slime ? 384 : 192, warm + 3, f.kind == Kind.Rings ? Rule.Random(Rules[f.which].seed) : null);
            }
            int n = Mathf.Min(f.steps - warmSteps, f.kind == Kind.Reaction ? 260 : f.kind == Kind.Rings ? 10 : 25); apprentice.Grow(n); warmSteps += n; if (warmSteps < f.steps) return;
            var p = new Pot(f.pot); var mesh = Fresh(); Throw(p, mesh); Place(new Kept { Mesh = mesh, Cover = apprentice.Keep(), Colors = Palettes[f.palette], Width = Widest(p), Tall = p.Height, Height = p.Height, Turn = warm * 1.3f, Moving = 1f }); warm++; warmSteps = -1;
        }

        static float Widest(Pot p) { float w = 0f; foreach (float r in p.Radius) w = Mathf.Max(w, r); return w; }

        void Place(Kept k)
        {
            shelf.Add(k); if (shelf.Count > 6) { Forget(shelf[0]); shelf.RemoveAt(0); } for (int i = 0; i < shelf.Count; i++) shelf[i].At = new Vector3((i - 2.5f) * 0.98f, 2.72f, 2.35f);
        }

        void Fire() { if (firing || view != View.Pot) return; firing = true; heat = 0f; running = false; }

        void Kiln(float dt)
        {
            foreach (var k in shelf) { k.Heat = Mathf.Max(0f, k.Heat - dt * 0.35f); k.Moving = Mathf.Min(1f, k.Moving + dt * 0.9f); }
            if (!firing) return; heat += dt * 0.75f; if (heat < 1f) return;
            Place(new Kept { Mesh = potMesh, Cover = grower.Keep(), Colors = Palettes[palette], Width = Widest(pot), Tall = pot.Height, Height = pot.Height, Heat = 1f, Turn = turn }); potMesh = Fresh(); firing = false; heat = 0f; running = true; seed++; potSeed++; pot = new Pot(potSeed); Throw(pot, potMesh); Again();
        }

        // ───────────────────────────── Every frame ─────────────────────────────

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f); Keys(); if (hunting) Hunting(); Apprentice(); Kiln(dt); if (turning && !holding) turn += dt * 0.35f; Hands(dt);
            if (running) { owed += dt * speed * (kind == Kind.Reaction ? 900f : kind == Kind.Rings ? 14f : 60f); int n = Mathf.Min((int)owed, kind == Kind.Reaction ? 40 : 4); owed = Mathf.Min(owed - n, 40f); if (n > 0) { Send(grower, kind); grower.Grow(n); } } grower.Show();
            Look(); Draw();
        }

        void Look()
        {
            float free = PanelGUI.FreeScreenFraction, aspect = cam.aspect * free, back = far * Mathf.Max(1f, 1.05f / aspect); cam.transform.position = new Vector3(0f, high + 0.55f, -back); cam.transform.LookAt(new Vector3(0f, high, 0f)); cam.ResetProjectionMatrix(); var m = cam.projectionMatrix; m.m02 += -(PanelGUI.LeftInset - PanelGUI.ScreenWidth) / Screen.width; cam.projectionMatrix = m;
        }

        void Draw()
        {
            for (int i = 0; i < 8; i++) places[i] = Vector4.zero; if (view == View.Pot) places[7] = new Vector4(0f, Plinth, 0f, Widest(pot)); for (int i = 0; i < shelf.Count; i++) { var k = shelf[i]; places[i] = new Vector4(k.At.x, k.At.y, k.At.z, k.Width * 0.4f * Mathf.SmoothStep(0f, 1f, k.Moving)); } Shader.SetGlobalVectorArray("_Pots", places);
            void Put(Mesh mesh, Matrix4x4 at, Material stuff) => Graphics.DrawMesh(mesh, at, stuff, 0, null, 0, block, false, false);
            block.Clear(); Put(box, Matrix4x4.TRS(new Vector3(0f, -0.15f, 1f), Quaternion.identity, new Vector3(16f, 0.3f, 5.4f)), wood); Put(box, Matrix4x4.TRS(new Vector3(0f, 2.66f, 2.45f), Quaternion.identity, new Vector3(7.2f, 0.12f, 1.1f)), wood); foreach (float x in new[] { -3f, 3f }) Put(box, Matrix4x4.TRS(new Vector3(x, 2.38f, 2.75f), Quaternion.identity, new Vector3(0.12f, 0.46f, 0.5f)), wood); Put(box, Matrix4x4.TRS(new Vector3(0f, 3f, 3.2f), Quaternion.identity, new Vector3(30f, 14f, 0.4f)), wall);
            if (view == View.Pot) { Put(plate, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, -turn * Mathf.Rad2Deg, 0f), new Vector3(1.05f, Plinth, 1.05f)), wheel); Paint(Palettes[palette], grower.Cover, firing ? Mathf.SmoothStep(0f, 1f, heat * 1.4f) : 0f, firing ? 0f : 0.35f, 7f, pot.Height); Put(potMesh, Matrix4x4.TRS(new Vector3(0f, Plinth, 0f), Quaternion.Euler(0f, -turn * Mathf.Rad2Deg, 0f), Vector3.one), potStuff); }
            else { Paint(Palettes[palette], grower.Cover, 0f, 0f, -1f, 1f); Put(tile, TileAt, tileStuff); }
            for (int i = 0; i < shelf.Count; i++)
            {
                var k = shelf[i]; float t = Mathf.SmoothStep(0f, 1f, k.Moving), s = Mathf.Lerp(1f, 0.4f, t); var at = Vector3.Lerp(new Vector3(0f, Plinth, 0f), k.At, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.9f; Paint(k.Colors, k.Cover, k.Heat, 0f, i, k.Height); Put(k.Mesh, Matrix4x4.TRS(at, Quaternion.Euler(0f, -k.Turn * Mathf.Rad2Deg, 0f), Vector3.one * s), potStuff);
            }
        }

        static Matrix4x4 TileAt => Matrix4x4.TRS(new Vector3(0f, 1.55f, 0f), Quaternion.Euler(8f, 0f, 0f), new Vector3(2.9f, 2.9f, 1f));
        void Paint(Palette p, Texture cover, float heat, float raw, float place, float top) { block.Clear(); block.SetTexture("_Cover", cover); block.SetVector("_Base", p.Base); block.SetVector("_One", p.One); block.SetVector("_Two", p.Two); block.SetVector("_Three", p.Three); block.SetFloat("_Heat", heat); block.SetFloat("_Raw", raw); block.SetFloat("_Relief", place); block.SetFloat("_Top", top); }

        // ───────────────────────────── Hands ─────────────────────────────

        void Keys()
        {
            if (LabInput.KeyDown(Key.Digit1)) tool = Tool.Add; if (LabInput.KeyDown(Key.Digit2)) tool = Tool.Wipe; if (LabInput.KeyDown(Key.Digit3)) tool = Tool.Clay; if (LabInput.KeyDown(Key.R)) { seed++; Again(); } if (LabInput.KeyDown(Key.Space)) running = !running; if (LabInput.KeyDown(Key.F)) Fire(); if (LabInput.KeyDown(Key.C)) palette = (palette + 1) % Palettes.Length; if (LabInput.KeyDown(Key.P)) NewPot(); if (LabInput.KeyDown(Key.T)) turning = !turning; if (LabInput.KeyDown(Key.V)) See(view == View.Pot ? View.Tile : View.Pot);
            if (LabInput.KeyDown(Key.G)) { kind = (Kind)(((int)kind + 1) % 3); Again(); } if (LabInput.KeyDown(Key.N)) { if (kind == Kind.Rings) { hunting = true; hunted = 0; } else Take((chosen[(int)kind] + 1) % (kind == Kind.Reaction ? Reactions.Length : Habits.Length)); }
        }

        void NewPot() { if (firing) return; potSeed++; pot = new Pot(potSeed); Throw(pot, potMesh); }
        void See(View v) { if (v == view || firing) return; bool again = v == View.Map || view == View.Map; view = v; if (v == View.Map) kind = Kind.Reaction; if (again) Again(); }

        void Hands(float dt)
        {
            holding = false; if (LabInput.MouseOverPanel || firing) return; far = Mathf.Clamp(far * Mathf.Exp(-LabInput.Scroll * 0.08f), 4f, 12f); if (LabInput.RightHeld) { turn += LabInput.MouseDelta.x * 0.008f; high = Mathf.Clamp(high - LabInput.MouseDelta.y * 0.004f, 0.9f, 2.2f); holding = true; }
            if (!LabInput.LeftHeld || LabInput.MousePosition.x < PanelGUI.LeftInset) { grabX = float.NaN; return; } var ray = cam.ScreenPointToRay(LabInput.MousePosition);
            if (view != View.Pot)
            {
                var inv = TileAt.inverse; var o = inv.MultiplyPoint(ray.origin); var d = inv.MultiplyVector(ray.direction); var q = o - d * (o.z / d.z); var uv = new Vector2(q.x + 0.5f, q.y + 0.5f); if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return;
                if (view == View.Map) { if (!LabInput.LeftDown) return; (feed, kill) = Reaction.OnMap(uv.x, uv.y); lean = 0f; chosen[0] = -1; view = View.Pot; Again(); return; } if (tool != Tool.Clay) Touch(uv); return;
            }
            var from = ray.origin - Vector3.up * Plinth; holding = true;
            if (tool == Tool.Clay)
            {
                // The clay follows the hand: how far from the axis the ray passes is how wide the pot has to be there
                float t = -ray.origin.z / ray.direction.z; var p = from + ray.direction * t; if (p.y < 0.05f || p.y > pot.Height + 0.1f) return; float want = Mathf.Abs(p.x), now = pot.RadiusAt(p.y); if (float.IsNaN(grabX)) grabX = want - now; if (Mathf.Abs(grabX) > 0.45f) return; pot.Push(p.y, Mathf.Clamp(want - grabX - now, -dt * 1.6f, dt * 1.6f)); Throw(pot, potMesh); return;
            }
            if (!pot.Hit(from.x, from.y, from.z, ray.direction.x, ray.direction.y, ray.direction.z, out float y, out float angle)) { holding = false; return; } Touch(new Vector2((angle - turn) / 6.2832f, pot.At(y, pot.Along)));
        }

        void Touch(Vector2 uv) => grower.Paint(uv, tool == Tool.Add ? 0.022f : 0.05f, tool == Tool.Add);

        // ───────────────────────────── Shapes ─────────────────────────────

        void Throw(Pot p, Mesh mesh)
        {
            p.Build(p3, uv2, ex2, tris); var v = new Vector3[p3.Count]; var u = new Vector2[v.Length]; var e = new Vector2[v.Length]; for (int i = 0; i < v.Length; i++) { v[i] = new Vector3(p3[i].x, p3[i].y, p3[i].z); u[i] = new Vector2(uv2[i].u, uv2[i].v); e[i] = new Vector2(ex2[i].inside, ex2[i].height); }
            mesh.Clear(); mesh.vertices = v; mesh.uv = u; mesh.uv2 = e; mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); var n = mesh.normals; for (int i = 0; i + 96 < n.Length; i += 97) { var m = (n[i] + n[i + 96]).normalized; n[i] = n[i + 96] = m; } mesh.normals = n; mesh.RecalculateBounds();
        }

        static Mesh Quad() { var m = Fresh(); m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }; m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }; m.uv2 = new[] { Vector2.up, Vector2.up, Vector2.up, Vector2.up }; m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }; m.triangles = new[] { 0, 2, 1, 0, 3, 2 }; return m; }
        static Mesh Box() { var m = Fresh(); var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) { var a = new Vector3(d.y, d.z, d.x); var b = Vector3.Cross(d, a); int k = v.Count; foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { v.Add((d + a * x + b * y) * 0.5f); n.Add(d); } t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); } m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, new Vector2[v.Count]); m.SetTriangles(t, 0); return m; }
        static Mesh Plate()
        {
            var m = Fresh(); var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); const int k = 64; v.Add(Vector3.up); n.Add(Vector3.up); u.Add(Vector2.zero);
            for (int i = 0; i <= k; i++) { float a = i * 6.2832f / k; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); v.Add(d + Vector3.up); n.Add(Vector3.up); u.Add(new Vector2(d.x, d.z)); v.Add(d + Vector3.up); n.Add(d); u.Add(new Vector2(0.3f, 0f)); v.Add(d); n.Add(d); u.Add(new Vector2(0.3f, 0f)); if (i == k) continue; int b = 1 + i * 3; t.AddRange(new[] { 0, b + 3, b, b + 1, b + 4, b + 2, b + 2, b + 4, b + 5 }); } m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); return m;
        }

        // ───────────────────────────── Panel ─────────────────────────────

        static int Pick(int now, int count, Func<int, string> name, int across) { int picked = now; for (int r = 0; r < count; r += across) { int n = Mathf.Min(across, count - r); var names = new string[n]; for (int i = 0; i < n; i++) names[i] = name(r + i); int was = now >= r && now < r + n ? now - r : -1, got = PanelGUI.Toolbar(was, names); if (got != was && got >= 0) picked = r + got; } return picked; }

        void OnGUI()
        {
            GUI.skin = LabSkin.Get(OverlayScale.Current); PanelGUI.Begin(); PanelGUI.Title("Living patterns", "Nobody paints these pots: the glaze grows");
            PanelGUI.Header("What grows (G)"); int k = PanelGUI.Toolbar((int)kind, new[] { "Reaction", "Rings", "Slime" }); if (k != (int)kind && !firing) { kind = (Kind)k; Again(); }
            GUI.enabled = !firing; int c = chosen[(int)kind];
            if (kind == Kind.Reaction)
            {
                PanelGUI.Muted("Two substances: one is food, the other eats it to make more of itself, and they spread at different speeds."); int n = Pick(c, Reactions.Length, i => Reactions[i].name, 4); if (n != c) Take(n); float f = PanelGUI.Slider("Food poured in", feed, 0.008f, 0.1f, "0.0000"), q = PanelGUI.Slider("Eater taken away", kill, 0.043f, 0.07f, "0.0000"), l = PanelGUI.Slider("Lean", lean, -0.5f, 0.5f); if (f != feed || q != kill || l != lean) { feed = f; kill = q; lean = l; chosen[0] = -1; }
            }
            else if (kind == Kind.Rings)
            {
                PanelGUI.Muted("Cells that live or die by how many are alive in two rings around them. The rules come out of a number."); int n = Pick(c, Rules.Length, i => Rules[i].name, 4); if (n != c) Take(n); if (PanelGUI.Button(hunting ? $"Looking for one… {hunted} tried" : "Look for another rule (N)")) { hunting = !hunting; hunted = 0; } PanelGUI.Value("Rule number", ruleSeed.ToString()); foreach (var b in rule.Bands) PanelGUI.Muted($"{(b.Outer ? "Far" : "Near")} ring {b.Low * 100f:0} to {b.High * 100f:0} % alive: {(b.Lives ? "lives" : "dies")}");
            }
            else
            {
                PanelGUI.Muted("65,536 walkers that leave a trail and turn towards the trail they find ahead."); int n = Pick(c, Habits.Length, i => Habits[i].name, 3); if (n != c) Take(n); habit.Look = PanelGUI.Slider("Looks ahead", habit.Look, 2f, 30f, "0"); habit.Angle = PanelGUI.Slider("To the sides", habit.Angle, 0.1f, 2.6f); habit.Turn = PanelGUI.Slider("Turns", habit.Turn, 0.05f, 1.6f); habit.Fade = PanelGUI.Slider("Trail that fades", habit.Fade, 0.01f, 0.2f, "0.000"); if (habit.Kinds > 1) habit.Rivals = PanelGUI.Slider("Shuns the others", habit.Rivals, 0f, 2f);
            }
            PanelGUI.Header("Pot"); int look = PanelGUI.Toolbar((int)view, new[] { "On the pot (V)", "Flat", "Map" }); if (look != (int)view) See((View)look); if (view == View.Map) PanelGUI.Muted("Every reaction there is: more food upwards, more taken away to the right. Click a place to put it on the pot.");
            tool = (Tool)PanelGUI.Toolbar((int)tool, new[] { "Add (1)", "Wipe (2)", "Clay (3)" }); int col = Pick(palette, Palettes.Length, i => Palettes[i].Name, 4); palette = col; if (PanelGUI.Button("Another pot (P)")) NewPot(); if (PanelGUI.Button(firing ? "In the kiln…" : "Fire it and put it on the shelf (F)")) Fire(); GUI.enabled = true;
            PanelGUI.Header("Time"); speed = PanelGUI.Slider("Speed", speed, 0.1f, 2.5f, "0.0"); int s = PanelGUI.Toolbar(size, new[] { "Big", "Medium", "Fine" }); if (s != size) { size = s; Again(); } if (PanelGUI.Button("Start again (R)")) { seed++; Again(); } if (PanelGUI.Button(running ? "Stop (Space)" : "Go on (Space)")) running = !running; turning = PanelGUI.Toggle("Turn the wheel (T)", turning); PanelGUI.Value("Steps", $"{grower.Steps:N0}"); PanelGUI.Value("Cells", $"{grower.Size} × {grower.Size}"); PanelGUI.End();
        }
    }
}
