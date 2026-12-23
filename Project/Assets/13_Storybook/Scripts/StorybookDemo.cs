// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ProcGen.Shared;

namespace ProcGen.Storybook
{
    /// <summary> Draw boxes, circles and lines on a meadow. Tiles, windows, doors, arches and ivy find their own place </summary>
    [DemoScene("SB_Storybook")]
    public class StorybookDemo : MonoBehaviour
    {
        enum Tool { Shape, House, Tower, Wall, Path, Erase }
        enum Grip { None, Move, Tall, Right, Left, Front, Back, Bend }
        sealed class Built { public GameObject Go; public Mesh Mesh; public Renderer Look; public Dictionary<int, float> Births = new Dictionary<int, float>(); public int Own, All, Pieces; public Rect Where; public Vector3[] Chimneys, Lamps; }

        static readonly string[] ToolNames = { "Shape (1)", "House (2)", "Tower (3)", "Wall (4)", "Path (5)", "Erase (6)" };

        Plan plan = new Plan(); readonly Past past = new Past(); readonly Dictionary<int, Built> built = new Dictionary<int, Built>(); readonly List<int> gone = new List<int>();
        Land land; Mason mason; Builder builder; List<Action<Plan>> dream; int dreamt, seed = 1; float next;
        Tool tool; Grip grip; Thing chosen, over, drawing; Vector2 from, lastPoint; Vector3 grabbed; float grabTall; bool dirty = true, still; float turn;
        float hour = 16.4f, time, workMs; bool clock, turntable; int pieces, last;

        Camera cam; OrbitCamera orbit; Light sun; UniversalRenderPipelineAsset pipeline; float shadowDistance; int cascades;
        Material pieceStuff, treeStuff, groundStuff, grassStuff, skyStuff, knobStuff; Mesh knob, puff; MaterialPropertyBlock block; readonly Vector4[] lamps = new Vector4[12];
        readonly List<(Vector3 at, float age, float size)> puffs = new List<(Vector3, float, float)>(); float smoke;

        static float Arg(string name, float otherwise)
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise;
        }

        void Awake()
        {
            var shader = Resources.Load<Shader>("ProcGen-Storybook"); Material M(float mode, float grown = 0f) { var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; m.SetFloat("_Mode", mode); m.SetFloat("_Still", grown); return m; }
            pieceStuff = M(0f); treeStuff = M(0f, 1f); groundStuff = M(1f); grassStuff = M(2f); skyStuff = M(3f); knobStuff = M(0f, 1f); knobStuff.SetFloat("_Test", (float)CompareFunction.Always); knobStuff.renderQueue = 4000; block = new MaterialPropertyBlock();
            bool web = Application.platform == RuntimePlatform.WebGLPlayer; land = new Land(web ? 70000 : 150000); mason = new Mason(); builder = new Builder(mason);
            Mesh Ball(Stuff s, Color c) { var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; mason.Begin(new Dictionary<int, float>(), -100f); mason.Piece(1, Vector3.zero, s, c).Ball(Vector3.zero, 1f, 1f, 1f, 14); mason.End(m); return m; }
            knob = Ball(Stuff.Mark, new Color(1f, 0.82f, 0.4f)); puff = Ball(Stuff.Plain, new Color(0.95f, 0.93f, 0.9f));

            sun = FindFirstObjectByType<Light>(); if (sun == null) sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.2f;
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (pipeline != null) { shadowDistance = pipeline.shadowDistance; cascades = pipeline.shadowCascadeCount; pipeline.shadowDistance = 85f; pipeline.shadowCascadeCount = web ? 2 : 4; }
            cam = Camera.main; if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 34f; cam.nearClipPlane = 0.4f; cam.farClipPlane = 460f; orbit.MinDistance = 6f; orbit.MaxDistance = 80f;

            // -sbSeed N, -sbHour H, -sbYaw, -sbPitch, -sbFar, -sbX, -sbZ, -sbSteps N, -sbPick (the big house, with its handles), -sbStill: for pictures
            seed = (int)Arg("-sbSeed", seed); hour = Arg("-sbHour", hour); orbit.Yaw = Arg("-sbYaw", -28f); orbit.Pitch = Arg("-sbPitch", 27f); orbit.Distance = Arg("-sbFar", 38f); orbit.Target = new Vector3(Arg("-sbX", 0f), 1.8f, Arg("-sbZ", 0f));
            still = Array.IndexOf(Environment.GetCommandLineArgs(), "-sbStill") >= 0; Dream(); int steps = (int)Arg("-sbSteps", still ? 99f : 0f);
            while (dream != null && dreamt < steps) DreamStep();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sbPick") >= 0 && plan.Bodies.Count > 0) chosen = plan.Bodies[0];
            orbit.enabled = !still; Place();
        }

        void OnDestroy()
        {
            if (pipeline != null) { pipeline.shadowDistance = shadowDistance; pipeline.shadowCascadeCount = cascades; } if (cam != null) cam.ResetProjectionMatrix();
            foreach (var b in built.Values) { Destroy(b.Mesh); Destroy(b.Go); }
            foreach (var o in new UnityEngine.Object[] { pieceStuff, treeStuff, groundStuff, grassStuff, skyStuff, knobStuff, knob, puff, land.Map, land.Ground, land.Grass, land.Sky }) Destroy(o); foreach (var t in land.Trees) Destroy(t);
        }

        void Place() { var r = Quaternion.Euler(orbit.Pitch, orbit.Yaw, 0f); cam.transform.SetPositionAndRotation(orbit.Target - r * Vector3.forward * orbit.Distance, r); }

        void Dream() { plan = new Plan(); chosen = over = drawing = null; dream = Dreamer.Hamlet(seed); dreamt = 0; next = 0.3f; dirty = true; }
        void DreamStep() { dream[dreamt++](plan); dirty = true; if (dreamt >= dream.Count) { dream = null; past.Keep(plan); } }

        // ───────────────────────────── Every frame ─────────────────────────────

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f); time += dt; if (clock) hour = Mathf.Repeat(hour + dt * 0.5f, 24f); if (turntable) { orbit.Yaw += dt * 6f; if (!orbit.enabled) Place(); }
            if (dream != null && (next -= dt) < 0f) { next = 0.85f; DreamStep(); }
            if (!still) { Keys(); Hands(dt); }
            if (dirty) { dirty = false; Rebuild(); }
            land.Grow(plan, dt, false); if (still) for (int i = 0; i < land.Spots.Length; i++) land.Spots[i].Grown = land.Spots[i].Room ? 1f : 0f;
            Shine(); Smoke(dt); Draw(); cam.ResetProjectionMatrix(); var m = cam.projectionMatrix; m.m02 -= (PanelGUI.LeftInset - PanelGUI.ScreenWidth) / Screen.width; cam.projectionMatrix = m;
        }

        static int Hash(Thing t)
        {
            unchecked
            {
                if (t is Body b) { int h = b.At.GetHashCode(); foreach (float f in new[] { b.Wide, b.Deep, b.Turn, b.Tall }) h = h * 31 + f.GetHashCode(); return h * 31 + b.Color * 64 + (int)b.Roof * 8 + (int)b.Finish * 2 + (b.Round ? 1 : 0); }
                var l = (Line)t; int g = l.Tall.GetHashCode() + l.Color; foreach (var p in l.Points) g = g * 31 + p.GetHashCode(); return g;
            }
        }

        static Rect Around(Thing t)
        {
            if (t is Body b) return new Rect(b.At.x - b.Reach - 1.4f, b.At.y - b.Reach - 1.4f, b.Reach * 2f + 2.8f, b.Reach * 2f + 2.8f);
            var l = (Line)t; Vector2 a = l.Points[0], c = a; foreach (var p in l.Points) { a = Vector2.Min(a, p); c = Vector2.Max(c, p); } return new Rect(a.x - 1.4f, a.y - 1.4f, c.x - a.x + 2.8f, c.y - a.y + 2.8f);
        }

        /// <summary> Only what changed, and whatever touches it, is built again </summary>
        void Rebuild()
        {
            var watch = Stopwatch.StartNew(); Rect? paint = null; void Dirt(Rect r) => paint = paint == null ? r : Rect.MinMaxRect(Mathf.Min(paint.Value.xMin, r.xMin), Mathf.Min(paint.Value.yMin, r.yMin), Mathf.Max(paint.Value.xMax, r.xMax), Mathf.Max(paint.Value.yMax, r.yMax));
            var all = new List<Thing>(plan.All); var own = new int[all.Count]; var where = new Rect[all.Count]; var alive = new HashSet<int>(); last = 0;
            for (int i = 0; i < all.Count; i++) { own[i] = Hash(all[i]); where[i] = Around(all[i]); alive.Add(all[i].Id); }
            for (int i = 0; i < all.Count; i++)
            {
                int whole = own[i]; for (int j = 0; j < all.Count; j++) if (j != i && where[i].Overlaps(where[j])) whole = unchecked(whole * 31 + own[j]);
                if (!built.TryGetValue(all[i].Id, out var b))
                {
                    var go = new GameObject("Built", typeof(MeshFilter), typeof(MeshRenderer)); b = built[all[i].Id] = new Built { Go = go, Mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }, Look = go.GetComponent<Renderer>(), Own = own[i] + 1, All = whole + 1 };
                    b.Mesh.MarkDynamic(); go.GetComponent<MeshFilter>().sharedMesh = b.Mesh; b.Look.sharedMaterial = pieceStuff; b.Where = where[i];
                }
                if (b.Own != own[i]) { Dirt(b.Where); Dirt(where[i]); b.Own = own[i]; b.Where = where[i]; }
                if (b.All == whole) continue;
                b.All = whole; last++; mason.Begin(b.Births, still ? time - 10f : time); builder.Build(plan, all[i]); b.Births = mason.End(b.Mesh); b.Pieces = mason.Pieces; b.Chimneys = builder.Chimneys.ToArray(); b.Lamps = builder.Lamps.ToArray();
                // Growing pieces overshoot their place a little
                var box = b.Mesh.bounds; box.Expand(0.5f); b.Mesh.bounds = box;
            }
            gone.Clear(); foreach (var k in built.Keys) if (!alive.Contains(k)) gone.Add(k);
            foreach (int k in gone) { var b = built[k]; Dirt(b.Where); if (!still) for (int i = 0; i < 14; i++) puffs.Add((new Vector3(UnityEngine.Random.Range(b.Where.xMin + 1f, b.Where.xMax - 1f), UnityEngine.Random.Range(0.2f, 1.5f), UnityEngine.Random.Range(b.Where.yMin + 1f, b.Where.yMax - 1f)), 2.6f, 0.5f)); Destroy(b.Mesh); Destroy(b.Go); built.Remove(k); }
            if (!painted) land.Paint(plan, new Rect(-32f, -32f, 64f, 64f)); else if (paint != null) land.Paint(plan, paint.Value); painted = true; land.Grow(plan, 0f, true);
            pieces = 0; foreach (var b in built.Values) pieces += b.Pieces; workMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        void Shine()
        {
            float a = (hour - 6f) / 12f * Mathf.PI, high = Mathf.Sin(a), day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.22f, high)), low = Mathf.Exp(-high * high * 9f);
            var to = day > 0.02f ? new Vector3(-Mathf.Cos(a) * 0.95f, Mathf.Max(0.14f, high * 0.85f), -0.5f).normalized : new Vector3(0.4f, 0.75f, -0.4f).normalized; sun.transform.rotation = Quaternion.LookRotation(-to);
            Color Mix(Color night, Color noon, Color dusk) => Color.Lerp(night, Color.Lerp(noon, dusk, low), day);
            Shader.SetGlobalVector("_SbSun", to); Shader.SetGlobalVector("_SbSunColor", Mix(new Color(0.1f, 0.14f, 0.27f), new Color(1f, 0.93f, 0.8f), new Color(1.05f, 0.55f, 0.26f)));
            Shader.SetGlobalVector("_SbHigh", Mix(new Color(0.02f, 0.035f, 0.1f), new Color(0.24f, 0.46f, 0.76f), new Color(0.27f, 0.32f, 0.56f))); Shader.SetGlobalVector("_SbLow", Mix(new Color(0.06f, 0.09f, 0.18f), new Color(0.72f, 0.82f, 0.86f), new Color(0.92f, 0.62f, 0.45f)));
            Shader.SetGlobalFloat("_SbNight", Mathf.Max(1f - day, low * 0.55f)); Shader.SetGlobalFloat("_SbTime", time); Shader.SetGlobalTexture("_SbMap", land.Map);
            // The dozen lanterns nearest to what is looked at
            var list = new List<Vector3>(); foreach (var b in built.Values) if (b.Lamps != null) list.AddRange(b.Lamps); var eye = orbit.Target; list.Sort((p, q) => (p - eye).sqrMagnitude.CompareTo((q - eye).sqrMagnitude));
            for (int i = 0; i < 12; i++) lamps[i] = i < list.Count ? new Vector4(list[i].x, list[i].y, list[i].z, 1f) : new Vector4(0f, -99f, 0f, 0f); Shader.SetGlobalVectorArray("_SbLamps", lamps);
        }

        void Smoke(float dt)
        {
            if ((smoke -= dt) < 0f) { smoke = 0.35f; foreach (var b in built.Values) if (b.Chimneys != null) foreach (var c in b.Chimneys) puffs.Add((c + new Vector3(UnityEngine.Random.Range(-0.06f, 0.06f), 0f, UnityEngine.Random.Range(-0.06f, 0.06f)), UnityEngine.Random.Range(0f, 0.4f), UnityEngine.Random.Range(0.07f, 0.13f))); }
            for (int i = puffs.Count - 1; i >= 0; i--) { var (at, age, size) = puffs[i]; age += dt; if (age > 3.6f) puffs.RemoveAt(i); else puffs[i] = (at + new Vector3(0.12f + age * 0.22f + 0.2f * Mathf.Sin(age * 3f + size * 90f), 0.62f - age * 0.1f, 0.12f + 0.1f * Mathf.Sin(age * 2f + size * 50f)) * dt, age, size); }
        }

        void Draw()
        {
            var one = Matrix4x4.identity; Graphics.DrawMesh(land.Ground, one, groundStuff, 0, null, 0, null, false, true); Graphics.DrawMesh(land.Grass, one, grassStuff, 0, null, 0, null, false, true); Graphics.DrawMesh(land.Sky, Matrix4x4.Translate(cam.transform.position), skyStuff, 0, null, 0, null, false, false);
            foreach (var t in land.Spots) if (t.Grown > 0.01f) Graphics.DrawMesh(land.Trees[t.Kind], Matrix4x4.TRS(new Vector3(t.At.x, Land.Height(t.At.x, t.At.y) - 0.05f, t.At.y), Quaternion.Euler(0f, t.Turn, 0f), Vector3.one * (t.Scale * Mathf.SmoothStep(0f, 1f, t.Grown))), treeStuff, 0);
            foreach (var (at, age, size) in puffs) Graphics.DrawMesh(puff, Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * (size * (1f + age * 0.7f) * Mathf.Clamp01((3.6f - age) * 1.2f))), treeStuff, 0, null, 0, null, false, true);
            foreach (var kv in built) { block.SetFloat("_Glow", over != null && over.Id == kv.Key || chosen != null && chosen.Id == kv.Key && grip == Grip.None ? 1f : 0f); kv.Value.Look.SetPropertyBlock(block); }
            if (chosen == null) return;
            foreach (var g in Grips()) { var p = Handle(g); block.SetFloat("_Glow", grip == g || grip == Grip.None && Near(g) ? 5f : 1.5f); Graphics.DrawMesh(knob, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * (0.0075f * (cam.transform.position - p).magnitude)), knobStuff, 0, null, 0, block, false, false); }
        }

        // ───────────────────────────── Drawing and pulling ─────────────────────────────

        IEnumerable<Grip> Grips() { if (chosen is Body b) { yield return Grip.Tall; yield return Grip.Right; if (!b.Round) { yield return Grip.Left; yield return Grip.Front; yield return Grip.Back; } } else if (chosen is Line l && !l.Path) yield return Grip.Tall; }

        Vector3 Handle(Grip g)
        {
            if (chosen is Line l) { var s = l.Smooth; var q = s[s.Count / 2]; return new Vector3(q.x, l.Tall + 0.9f, q.y); }
            var b = (Body)chosen; if (g == Grip.Tall) return new Vector3(b.At.x, b.Tall + b.Rise + (b.Round ? 1.5f : 1f), b.At.y);
            float out_ = 0.6f; var p = b.Round ? b.World(b.Wide + out_, 0f) : g == Grip.Right ? b.World(b.Wide + out_, 0f) : g == Grip.Left ? b.World(-b.Wide - out_, 0f) : g == Grip.Back ? b.World(0f, b.Deep + out_) : b.World(0f, -b.Deep - out_); return new Vector3(p.x, 0.5f, p.y);
        }

        bool Near(Grip g) { var p = cam.WorldToScreenPoint(Handle(g)); return p.z > 0f && ((Vector2)p - LabInput.MousePosition).magnitude < 20f * OverlayScale.Current; }
        Ray Look => cam.ScreenPointToRay(LabInput.MousePosition);
        static bool Floor(Ray r, float y, out Vector3 at) { float t = (y - r.origin.y) / r.direction.y; at = r.GetPoint(t); return t > 0f && t < 300f; }
        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        void Keys()
        {
            bool ctrl = LabInput.KeyHeld(Key.LeftCtrl) || LabInput.KeyHeld(Key.RightCtrl) || LabInput.KeyHeld(Key.LeftMeta);
            if (ctrl) { if (LabInput.KeyDown(Key.Z)) Restore(LabInput.Shift ? past.Forward() : past.Back()); if (LabInput.KeyDown(Key.Y)) Restore(past.Forward()); return; }
            if (LabInput.KeyDown(Key.Z)) Restore(past.Back());
            for (int i = 0; i < 6; i++) if (LabInput.KeyDown(Key.Digit1 + i)) Take((Tool)i);
            if (LabInput.KeyDown(Key.G)) { seed++; Dream(); }
            if (chosen == null) return;
            if (LabInput.KeyDown(Key.X) || LabInput.KeyDown(Key.Delete) || LabInput.KeyDown(Key.Backspace)) { plan.Remove(chosen); chosen = null; Kept(); return; }
            if (LabInput.KeyDown(Key.C)) { chosen.Color++; Kept(); }
            if (chosen is Body b) { if (LabInput.KeyDown(Key.R)) { b.Roof = 1 - b.Roof; Kept(); } if (LabInput.KeyDown(Key.F)) { b.Finish = 1 - b.Finish; Kept(); } float way = (LabInput.KeyHeld(Key.E) ? 1f : 0f) - (LabInput.KeyHeld(Key.Q) ? 1f : 0f); if (way != 0f) { b.Turn += way * 70f * Mathf.Min(Time.deltaTime, 0.05f); turn = b.Turn; dirty = true; } if (LabInput.KeyDown(Key.Q) || LabInput.KeyDown(Key.E)) turning = true; }
            if (turning && !LabInput.KeyHeld(Key.Q) && !LabInput.KeyHeld(Key.E)) { turning = false; past.Keep(plan); }
        }
        bool turning, painted;

        void Take(Tool t) { tool = t; chosen = null; drawing = null; }
        void Kept() { dirty = true; past.Keep(plan); }
        void Restore(Plan p) { if (p == null) return; plan = p; chosen = over = drawing = null; grip = Grip.None; dream = null; dirty = true; }

        void Hands(float dt)
        {
            over = null; if (drawing == null && grip == Grip.None && (LabInput.MouseOverPanel || LabInput.MousePosition.x < PanelGUI.LeftInset && LabInput.MousePosition.y > Screen.height * 0.3f)) return;
            var ray = Look;
            if (drawing != null) { Drag(ray); if (!LabInput.LeftHeld) Finish(); return; }
            if (grip != Grip.None) { Pull(ray); if (!LabInput.LeftHeld) { grip = Grip.None; past.Keep(plan); } return; }
            if (chosen != null && LabInput.LeftDown) foreach (var g in Grips()) if (Near(g)) { grip = g; grabTall = chosen is Body b ? b.Tall : ((Line)chosen).Tall; grabbed = Upright(ray, Handle(g)); return; }
            var hit = plan.Hit(ray, out var at); if (tool == Tool.Shape || tool == Tool.Erase) over = hit; if (!LabInput.LeftDown) return;
            if (dream != null) { while (dream != null) DreamStep(); }
            var p = Flat(at); if (tool != Tool.Shape && tool != Tool.Erase && Floor(ray, 0f, out var f)) p = Flat(f);
            switch (tool)
            {
                case Tool.Shape: chosen = hit; if (hit == null) break; turn = hit is Body body ? body.Turn : turn; grip = hit is Body ? Grip.Move : Grip.Bend; grabbed = at; lastPoint = p; if (hit is Line bent && bent.Points.Count < 40) bent.Points = Line.Even(bent.Smooth, 1f); break;
                case Tool.Erase: if (hit != null) { plan.Remove(hit); Kept(); } break;
                case Tool.House: if (p.magnitude < Plan.Edge) { from = p; drawing = plan.Add(new Body { At = p, Wide = 1f, Deep = 1f, Turn = turn, Color = UnityEngine.Random.Range(0, 6), Tall = 2.7f }); dirty = true; } break;
                case Tool.Tower: if (p.magnitude < Plan.Edge) { from = p; drawing = plan.Add(new Body { Round = true, At = p, Wide = 1.2f, Finish = Finish_, Turn = turn, Color = UnityEngine.Random.Range(0, 6), Tall = 5.2f }); dirty = true; } break;
                default: if (p.magnitude < Plan.Edge) { from = p; drawing = plan.Add(new Line { Path = tool == Tool.Path, Points = { p, p + new Vector2(0.3f, 0f) } }); dirty = true; } break;
            }
        }
        const Finish Finish_ = ProcGen.Storybook.Finish.Stone;

        /// <summary> On the upright plane through a place that faces the camera, to pull things up </summary>
        Vector3 Upright(Ray r, Vector3 through) { var n = cam.transform.forward; n.y = 0f; n.Normalize(); float d = Vector3.Dot(n, r.direction); return d < 1e-3f ? through : r.GetPoint(Vector3.Dot(through - r.origin, n) / d); }

        void Drag(Ray ray)
        {
            if (!Floor(ray, 0f, out var f)) return; var p = Vector2.ClampMagnitude(Flat(f), Plan.Edge);
            if (drawing is Body b)
            {
                if (b.Round) b.Wide = Mathf.Clamp((p - from).magnitude, 1.1f, 4f);
                else { var d = p - from; float x = Vector2.Dot(d, b.X), z = Vector2.Dot(d, b.Z); b.Wide = Mathf.Clamp(Mathf.Abs(x) * 0.5f, 1.1f, 8f); b.Deep = Mathf.Clamp(Mathf.Abs(z) * 0.5f, 1.1f, 5f); b.At = from + b.X * (Mathf.Sign(x) * b.Wide) + b.Z * (Mathf.Sign(z) * b.Deep); }
                dirty = true; return;
            }
            var l = (Line)drawing; var pts = l.Points; int n = pts.Count; if ((p - pts[n - 2]).magnitude > 0.9f) { if ((p - pts[n - 1]).magnitude > 0.25f || true) pts.Add(p); } else pts[n - 1] = p; dirty = true;
        }

        void Finish()
        {
            var t = drawing; drawing = null; dirty = true;
            if (t is Line l) { float whole = 0f; for (int i = 0; i + 1 < l.Points.Count; i++) whole += (l.Points[i + 1] - l.Points[i]).magnitude; if (whole < 1.2f) plan.Remove(t); }
            else if ((Flat(Floor(Look, 0f, out var f) ? f : (Vector3)from) - from).magnitude < 0.3f && t is Body b && !b.Round) { b.Wide = 2.1f; b.Deep = 1.6f; b.At = from; }
            past.Keep(plan);
        }

        void Pull(Ray ray)
        {
            if (grip == Grip.Tall) { float y = Upright(ray, grabbed).y - grabbed.y; if (chosen is Body a) a.Tall = Mathf.Clamp(grabTall + y, 2.3f, 13f); else ((Line)chosen).Tall = Mathf.Clamp(grabTall + y, 0.6f, 5f); dirty = true; return; }
            if (!Floor(ray, grip == Grip.Move || grip == Grip.Bend ? grabbed.y : 0.5f, out var f)) return; var p = Vector2.ClampMagnitude(Flat(f), Plan.Edge);
            if (grip == Grip.Bend) { var d = p - lastPoint; if (d.sqrMagnitude < 1e-6f) return; var l = (Line)chosen; for (int i = 0; i < l.Points.Count; i++) { float k = (l.Points[i] - lastPoint).magnitude / 4f; l.Points[i] += d * Mathf.Exp(-k * k * 2f); } lastPoint = p; dirty = true; return; }
            var b = (Body)chosen;
            if (grip == Grip.Move) { var d = p - lastPoint; if (d.sqrMagnitude > 1e-6f) { b.At = Vector2.ClampMagnitude(b.At + d, Plan.Edge); lastPoint = p; dirty = true; } return; }
            if (b.Round) { b.Wide = Mathf.Clamp((p - b.At).magnitude - 0.6f, 1.1f, 4f); dirty = true; return; }
            // The side that is pulled moves and the other stays
            bool x = grip == Grip.Right || grip == Grip.Left; float side = grip == Grip.Right || grip == Grip.Back ? 1f : -1f; var axis = x ? b.X : b.Z; float half = x ? b.Wide : b.Deep; var other = b.At - axis * (side * half); float now = Mathf.Clamp((Vector2.Dot(p - other, axis) * side - 0.6f) * 0.5f, 1.1f, x ? 8f : 8f);
            if (x) b.Wide = now; else b.Deep = now; b.At = other + axis * (side * now); dirty = true;
        }

        // ───────────────────────────── Panel ─────────────────────────────

        void OnGUI()
        {
            GUI.skin = LabSkin.Get(OverlayScale.Current); PanelGUI.Begin(); PanelGUI.Title("Storybook builder", dream != null ? "Drawing a hamlet, one stroke at a time" : "Draw, and the details follow");
            for (int r = 0; r < 2; r++) { var names = new string[3]; Array.Copy(ToolNames, r * 3, names, 0, 3); int was = (int)tool / 3 == r ? (int)tool % 3 : -1, now = PanelGUI.Toolbar(was, names); if (now != was) Take((Tool)(r * 3 + now)); }
            PanelGUI.Muted(tool switch { Tool.Shape => "Click something, then pull it or its yellow knobs", Tool.House => "Press and drag a rectangle", Tool.Tower => "Press where it goes and drag its width", Tool.Wall => "Draw a line. Paths open arches in it", Tool.Path => "Draw a line. It makes doors where it arrives", _ => "Click what is not wanted" });
            if (chosen != null)
            {
                PanelGUI.Header(chosen is Body c ? c.Round ? "Tower" : "House" : ((Line)chosen).Path ? "Path" : "Wall");
                if (chosen is Body b) { if (PanelGUI.Button("Roof: tiles or battlements (R)")) { b.Roof = 1 - b.Roof; Kept(); } if (PanelGUI.Button("Walls: plaster or stone (F)")) { b.Finish = 1 - b.Finish; Kept(); } PanelGUI.Muted("Q, E: turn it"); }
                if (!(chosen is Line)) if (PanelGUI.Button("Other colours (C)")) { chosen.Color++; Kept(); }
                if (PanelGUI.Button("Other details")) { chosen.Seed = UnityEngine.Random.Range(1, 99999); if (built.TryGetValue(chosen.Id, out var q)) { q.All++; q.Births.Clear(); } Kept(); }
                if (PanelGUI.Button("Take it away (X)")) { plan.Remove(chosen); chosen = null; Kept(); }
            }
            PanelGUI.Header("Meadow"); if (PanelGUI.Button("Another hamlet (G)")) { seed++; Dream(); } if (PanelGUI.Button("Empty meadow")) { dream = null; plan = new Plan { Next = plan.Next }; chosen = null; Kept(); }
            GUI.enabled = past.CanBack; if (PanelGUI.Button("Undo (Z)")) Restore(past.Back()); GUI.enabled = past.CanForward; if (PanelGUI.Button("Redo (Ctrl+Y)")) Restore(past.Forward()); GUI.enabled = true;
            if (PanelGUI.Button("Copy as text")) GUIUtility.systemCopyBuffer = plan.Write(); if (PanelGUI.Button("Paste from text")) { var p = Plan.Read(GUIUtility.systemCopyBuffer); if (p != null) { Restore(p); past.Keep(plan); } }
            PanelGUI.Header("Light"); hour = PanelGUI.Slider("Hour", hour, 0f, 24f, "0.0"); clock = PanelGUI.Toggle("Let time go by", clock); turntable = PanelGUI.Toggle("Go round", turntable);
            PanelGUI.Header("Work"); PanelGUI.Value("Drawn by hand", $"{plan.Bodies.Count + plan.Lines.Count}"); PanelGUI.Value("Pieces placed", $"{pieces:N0}"); PanelGUI.Value("Last change", $"{last} rebuilt, {workMs:0.0} ms"); PanelGUI.End();
        }
    }
}
