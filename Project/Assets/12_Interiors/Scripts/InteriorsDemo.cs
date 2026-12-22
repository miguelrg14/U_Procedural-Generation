// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ProcGen.Shared;

namespace ProcGen.Interiors
{
    /// <summary> A house looked for by trying cuts until it can be lived in, then furnished, and somebody who lives in it </summary>
    [DemoScene("IN_Interiors")]
    public class InteriorsDemo : MonoBehaviour
    {
        enum View { House, Plan, Inside }

        HouseSettings settings = HouseSettings.Default, asked;
        Plan plan; House house; HouseShape shape;
        View view; float cut = 1.15f, hour = 15.5f, tries = 350f, searchMs, furnishMs, held, builtCut;
        bool watch = true, clock, lamps = true, dirty;

        Mesh shell, shadow, glass, things, person;
        MeshFilter shellBody, shadowBody, glassBody, thingsBody;
        Material solid, clear, body;
        Light sun; Camera cam; OrbitCamera orbit; ShapeBatch shapes;
        UniversalRenderPipelineAsset pipeline; float shadowDistance; int shadowCascades;
        readonly float[] lit = new float[16];
        GUIStyle label, small;

        // Whoever lives here
        Vector2 at, way = Vector2.up; readonly List<Vector2> path = new List<Vector2>(); float wait, gait, walked; Piece errand; System.Random random = new System.Random(4);
        float lookYaw, lookPitch = 6f;

        static readonly Color[] Tints = { new Color(0.86f, 0.80f, 0.66f), new Color(0.95f, 0.72f, 0.45f), new Color(0.93f, 0.86f, 0.42f), new Color(0.48f, 0.62f, 0.88f), new Color(0.62f, 0.74f, 0.93f), new Color(0.46f, 0.80f, 0.80f), new Color(0.56f, 0.86f, 0.82f), new Color(0.76f, 0.62f, 0.88f), new Color(0.60f, 0.80f, 0.50f) };

        static float Arg(string name, float otherwise)
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise;
        }

        void Awake()
        {
            view = (View)(int)Arg("-inView", 0); hour = Arg("-inHour", hour); settings.Seed = (int)Arg("-inSeed", settings.Seed); settings.Bedrooms = (int)Arg("-inBeds", settings.Bedrooms); tries = Arg("-inTries", tries); cut = Arg("-inCut", cut); settings.Study = Arg("-inStudy", 0) > 0;
            shapes = new ShapeBatch(); person = HouseShape.Person();
            solid = new Material(Resources.Load<Shader>("ProcGen-Interiors")) { hideFlags = HideFlags.HideAndDontSave };
            clear = new Material(solid) { hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent };
            body = new Material(solid) { hideFlags = HideFlags.HideAndDontSave };
            clear.SetFloat("_Src", (float)BlendMode.SrcAlpha); clear.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); clear.SetFloat("_Write", 0f);
            MeshFilter Holder(string name, Material m, ShadowCastingMode cast) { var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = cast; return g.GetComponent<MeshFilter>(); }
            shellBody = Holder("Walls and floors", solid, ShadowCastingMode.Off); shadowBody = Holder("Whole house, for the sun", solid, ShadowCastingMode.ShadowsOnly); glassBody = Holder("Glass", clear, ShadowCastingMode.Off); thingsBody = Holder("Furniture", solid, ShadowCastingMode.On);

            sun = FindFirstObjectByType<Light>(); if (sun == null) sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowBias = 0.02f; sun.shadowNormalBias = 0.1f;
            // All the shadow map for the house, and back as it was on leaving
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null) { shadowDistance = pipeline.shadowDistance; shadowCascades = pipeline.shadowCascadeCount; pipeline.shadowCascadeCount = 1; }
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                cam.clearFlags = CameraClearFlags.SolidColor; orbit.MinDistance = 4f; orbit.MaxDistance = 70f;
            }
            Ask(); Go(view);
        }

        void OnDestroy()
        {
            shapes?.Dispose(); if (pipeline != null) { pipeline.shadowDistance = shadowDistance; pipeline.shadowCascadeCount = shadowCascades; }
            foreach (var m in new UnityEngine.Object[] { shell, shadow, glass, things, person, solid, clear, body }) Destroy(m);
        }

        void Ask() { asked = settings; plan = new Plan(settings); house = null; searchMs = 0f; held = 0f; path.Clear(); }

        void Go(View v)
        {
            view = v; if (orbit == null) return; cam.nearClipPlane = v == View.Inside ? 0.05f : 0.5f; cam.farClipPlane = 220f; cam.fieldOfView = v == View.Inside ? 72f : 34f; orbit.enabled = v != View.Inside; orbit.Target = Vector3.zero;
            float whole = Mathf.Max(plan.Width / Mathf.Max(0.8f, cam.aspect * PanelGUI.FreeScreenFraction), plan.Depth);
            if (v == View.House) { orbit.Yaw = 18f; orbit.Pitch = 52f; orbit.Distance = Mathf.Clamp(whole * 2.2f + 3f, 12f, 60f); } else if (v == View.Plan) { orbit.Yaw = 0f; orbit.Pitch = 89f; orbit.Distance = Mathf.Clamp(whole * 2.15f + 3f, 12f, 60f); }
            dirty = true;
        }

        // ───────────────────────────── Every frame ─────────────────────────────

        void Update()
        {
            if (!asked.Equals(settings)) Ask();
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) settings.Seed = settings.Seed % 999 + 1;
            if (LabInput.KeyDown(Key.Digit1)) Go(View.House); if (LabInput.KeyDown(Key.Digit2)) Go(View.Plan); if (LabInput.KeyDown(Key.Digit3)) Go(View.Inside);
            if (LabInput.KeyDown(Key.N)) hour = hour > 7f && hour < 19f ? 22f : 15.5f;
            float dt = Mathf.Min(Time.deltaTime, 0.05f); if (clock) hour = Mathf.Repeat(hour + dt * 0.7f, 24f);
            Shine();
            if (house == null) Look_();
            else
            {
                if (dirty || Mathf.Abs(Height - builtCut) > 0.001f) Build();
                Live(dt);
            }
            bool solidView = house != null && view != View.Plan; foreach (var b in new[] { shellBody, shadowBody, glassBody, thingsBody }) b.gameObject.SetActive(solidView);
            if (!solidView) Draw();
        }

        float Height => view == View.Inside ? HouseShape.Tall : cut;

        /// <summary> The search, a little of it in each frame so that it can be seen </summary>
        void Look_()
        {
            var clock = Stopwatch.StartNew(); plan.Search(watch ? (int)tries : 4000); searchMs += (float)clock.Elapsed.TotalMilliseconds; if (!plan.Done) return;
            held += Time.deltaTime; if (watch && held < 1.1f) return;
            clock.Restart(); house = new House(plan); furnishMs = (float)clock.Elapsed.TotalMilliseconds; dirty = true; walked = 0f; wait = 0.6f; errand = null; Array.Clear(lit, 0, lit.Length);
            var front = house.Openings.Find(o => o.Kind == Hole.Front); at = front != null ? new Vector2(front.Middle, 0.7f) : plan.Rooms[0].Rect.center; int free = house.Walk.Nearest(at); if (free >= 0) at = house.Walk.Point(free); way = Vector2.up; lookYaw = 0f;
        }

        void Build()
        {
            dirty = false; builtCut = Height; shape = new HouseShape(house, builtCut); foreach (var m in new[] { shell, shadow, glass, things }) Destroy(m);
            shellBody.sharedMesh = shell = shape.Shell.ToMesh("Shell"); shadowBody.sharedMesh = shadow = shape.Shadow.ToMesh("Shadow"); glassBody.sharedMesh = glass = shape.Glass.ToMesh("Glass"); thingsBody.sharedMesh = things = shape.Things.ToMesh("Things");
        }

        void Shine()
        {
            float day = (hour - 6f) / 14f * Mathf.PI, height = Mathf.Sin(day); bool up = hour > 6f && hour < 20f; float light = up ? Mathf.Clamp01(height * 4f) : 0f, low = up ? 1f - Mathf.Clamp01(height * 1.5f) : 0f, night = 1f - Mathf.SmoothStep(0f, 1f, up ? Mathf.Clamp01(height * 3f) : 0f);
            // From the side of the street, never overhead: it has to get in
            var to = up ? new Vector3(-Mathf.Cos(day) * 0.85f, Mathf.Max(0.16f, height * 0.72f), -0.55f).normalized : new Vector3(0.5f, 0.62f, -0.4f).normalized;
            var sunColor = Color.Lerp(new Color(2.3f, 2.02f, 1.62f), new Color(2.2f, 1.05f, 0.45f), low) * light + new Color(0.16f, 0.21f, 0.36f) * night;
            var sky = Color.Lerp(Color.Lerp(new Color(0.72f, 0.76f, 0.82f), new Color(0.42f, 0.36f, 0.42f), low), new Color(0.075f, 0.1f, 0.18f), night); var fog = Color.Lerp(Color.Lerp(new Color(0.60f, 0.71f, 0.80f), new Color(0.75f, 0.52f, 0.40f), low), new Color(0.016f, 0.021f, 0.04f), night);
            sun.transform.rotation = Quaternion.LookRotation(-to);
            foreach (var m in new[] { solid, clear, body }) { m.SetVector("_SunDirection", to); m.SetVector("_SunColor", sunColor); m.SetVector("_SkyColor", sky); m.SetVector("_Fog", fog); m.SetVector("_LampColor", new Vector4(1f, 0.66f, 0.36f, 1f)); }
            bool paperView = house == null || view == View.Plan; if (cam != null) cam.backgroundColor = paperView ? new Color(0.055f, 0.063f, 0.09f) : fog.gamma;
            if (pipeline != null) pipeline.shadowDistance = view == View.Inside ? 26f : (orbit != null ? orbit.Distance : 30f) + 22f;
            // Whoever comes in turns the light on, and it goes out a while after they leave
            int here = house == null ? -1 : In(at);
            for (int i = 0; i < lit.Length; i++) { float want = night < 0.25f || !lamps ? 0f : i == here ? 1f : house != null && i < plan.Rooms.Count && (plan.Rooms[i].Kind == RoomKind.Living || plan.Rooms[i].Kind == RoomKind.Hall) ? 0.75f : 0f; lit[i] = Mathf.MoveTowards(lit[i], want, Time.deltaTime * (want > lit[i] ? 4f : 0.5f)); }
            Shader.SetGlobalFloatArray("_RoomLamps", lit);
        }

        int In(Vector2 p) { foreach (var r in plan.Rooms) if (r.Rect.Contains(p)) return r.Id; return -1; }

        // ───────────────────────────── Whoever lives here ─────────────────────────────

        void Live(float dt)
        {
            float pace = 1.25f; Vector2 want = Vector2.zero;
            if (view == View.Inside)
            {
                if (LabInput.RightHeld) { var d = LabInput.MouseDelta; lookYaw += d.x * 0.22f; lookPitch = Mathf.Clamp(lookPitch - d.y * 0.22f, -70f, 70f); }
                float x = Axis(Key.A, Key.LeftArrow, Key.D, Key.RightArrow), y = Axis(Key.S, Key.DownArrow, Key.W, Key.UpArrow); var turn = Quaternion.Euler(0f, lookYaw, 0f) * new Vector3(x, 0f, y); want = Vector2.ClampMagnitude(new Vector2(turn.x, turn.z), 1f); pace = 2.1f;
                if (want != Vector2.zero) { path.Clear(); wait = 6f; }
            }
            if (want != Vector2.zero)
            {
                // Against a wall it slides along it
                var w = house.Walk; Vector2 step = want * pace * dt; if (w.Free[w.Cell(at + step)]) at += step; else if (w.Free[w.Cell(at + new Vector2(step.x, 0f))]) at.x += step.x; else if (w.Free[w.Cell(at + new Vector2(0f, step.y))]) at.y += step.y; way = want; gait += dt * 9f;
            }
            else if (path.Count > 0)
            {
                Vector2 to = path[0] - at; float go = pace * dt; if (to.magnitude <= go) { at = path[0]; path.RemoveAt(0); if (path.Count == 0) wait = 1.5f + (float)random.NextDouble() * 2f; } else { at += to.normalized * go; walked += go; gait += dt * 9f; way = Vector2.Lerp(way, to.normalized, 1f - Mathf.Exp(-dt * 9f)).normalized; }
                if (view == View.Inside && !LabInput.RightHeld) lookYaw = Mathf.LerpAngle(lookYaw, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 1f - Mathf.Exp(-dt * 3f));
            }
            else
            {
                if (errand != null) { Vector2 face = errand.Body.center - at; if (face.sqrMagnitude > 0.01f) way = Vector2.Lerp(way, face.normalized, 1f - Mathf.Exp(-dt * 6f)).normalized; }
                wait -= dt; if (wait <= 0f) Errand();
            }
            if (view != View.Inside && LabInput.LeftDown && !LabInput.MouseOverPanel && cam != null)
            {
                var ray = cam.ScreenPointToRay(LabInput.MousePosition); if (ray.direction.y < -0.01f) { var hit = ray.origin - ray.direction * (ray.origin.y / ray.direction.y); Send(new Vector2(hit.x + plan.Width / 2f, hit.z + plan.Depth / 2f), null); }
            }
            int here = In(at); body.SetFloat("_Own", here); if (here >= 0) { var r = house.Inside(here); Vector3 low = World(r.min), high = World(r.max); body.SetVector("_OwnRoom", new Vector4(low.x, low.z, high.x, high.z)); if (plan.Rooms[here].Kind == RoomKind.Terrace) body.SetFloat("_Own", -1f); }
            if (view == View.House) Graphics.RenderMesh(new RenderParams(body) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 80f) }, person, 0, Matrix4x4.TRS(World(at, Mathf.Abs(Mathf.Sin(gait)) * (path.Count > 0 ? 0.03f : 0f)), Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)), Vector3.one));
        }

        static float Axis(Key low, Key low2, Key high, Key high2) => (LabInput.KeyHeld(high) || LabInput.KeyHeld(high2) ? 1f : 0f) - (LabInput.KeyHeld(low) || LabInput.KeyHeld(low2) ? 1f : 0f);

        /// <summary> Something to do somewhere else in the house </summary>
        void Errand()
        {
            var things = house.Pieces.FindAll(p => p.Solid && p.Clear != p.Body && p.Kind != Thing.Plant && In(p.Body.center) != In(at)); if (things.Count == 0) { wait = 2f; return; }
            var to = things[random.Next(things.Count)]; Send(to.Clear.center, to);
        }

        void Send(Vector2 to, Piece why) { if (house.Walk.Nearest(to) < 0) return; var found = house.Walk.Path(at, to); if (found.Count == 0) { wait = 1f; return; } path.Clear(); path.AddRange(found); errand = why; }

        Vector3 World(Vector2 p, float height = 0f) => new Vector3(p.x - plan.Width / 2f, height, p.y - plan.Depth / 2f);

        void LateUpdate()
        {
            if (cam == null) return;
            if (view == View.Inside && house != null) cam.transform.SetPositionAndRotation(World(at, 1.6f + 0.02f * Mathf.Sin(gait)), Quaternion.Euler(lookPitch, lookYaw, 0f));
            // The middle of the picture goes to the middle of what the panels leave free
            cam.ResetProjectionMatrix(); var projection = cam.projectionMatrix; projection.m02 = (PanelGUI.ScreenWidth - PanelGUI.LeftInset) / Mathf.Max(1, Screen.width); cam.projectionMatrix = projection;
        }

        // ───────────────────────────── The plan on paper ─────────────────────────────

        readonly Vector3[] four = new Vector3[4];
        void Fill(Rect r, Color c, float y) { four[0] = World(r.min, y); four[1] = World(new Vector2(r.xMin, r.yMax), y); four[2] = World(r.max, y); four[3] = World(new Vector2(r.xMax, r.yMin), y); shapes.ConvexPolygon(four, c.linear); }
        void Line(Vector2 a, Vector2 b, float wide, Color c, float y)
        {
            Vector2 d = b - a; if (d.sqrMagnitude < 1e-8f) return; d = new Vector2(-d.y, d.x).normalized * (wide / 2f); four[0] = World(a - d, y); four[1] = World(a + d, y); four[2] = World(b + d, y); four[3] = World(b - d, y); shapes.ConvexPolygon(four, c.linear);
        }
        void Frame(Rect r, float wide, Color c, float y) { Line(r.min, new Vector2(r.xMax, r.yMin), wide, c, y); Line(new Vector2(r.xMax, r.yMin), r.max, wide, c, y); Line(r.max, new Vector2(r.xMin, r.yMax), wide, c, y); Line(new Vector2(r.xMin, r.yMax), r.min, wide, c, y); }

        static readonly Color Ink = new Color(0.10f, 0.13f, 0.19f), Paper = new Color(0.95f, 0.94f, 0.90f), Good = new Color(0.10f, 0.62f, 0.36f), Bad = new Color(0.88f, 0.18f, 0.14f);

        void Draw()
        {
            shapes.Clear(); float m = 1.1f; Fill(Rect.MinMaxRect(-m, -m, plan.Width + m, plan.Depth + m), Paper, 0f);
            if (house == null)
            {
                // Rooms as they are being tried, and which doors would fit
                var q = new Rect[plan.Rooms.Count]; foreach (var r in plan.Rooms) { q[r.Id] = r.Rect; Fill(r.Rect, Tints[(int)r.Kind], 0.01f); Frame(r.Rect, 0.07f, Ink, 0.02f); }
                foreach (var (a, b) in plan.Doors(q))
                {
                    bool fits = Plan.Shared(q[a], q[b]) >= Plan.Door; var c = fits ? Good : Bad; Line(q[a].center, q[b].center, fits ? 0.07f : 0.13f, c, 0.03f);
                }
                foreach (var r in plan.Rooms) if ((r.Lived || r.Kind == RoomKind.Terrace) && plan.Outside(r.Rect) < Plan.Pane) Frame(new Rect(r.Rect.x + 0.12f, r.Rect.y + 0.12f, r.Rect.width - 0.24f, r.Rect.height - 0.24f), 0.1f, Bad, 0.025f);
            }
            else
            {
                foreach (var r in plan.Rooms) Fill(r.Rect, Color.Lerp(Tints[(int)r.Kind], Paper, 0.62f), 0.01f);
                foreach (var p in house.Pieces) if (!p.Solid && p.Kind != Thing.Chair) Frame(p.Body, 0.02f, Color.Lerp(Ink, Paper, 0.6f), 0.02f);
                foreach (var p in house.Pieces)
                {
                    if (!p.Solid && p.Kind != Thing.Chair) continue; Fill(p.Body, p.Kind == Thing.Plant ? new Color(0.62f, 0.78f, 0.55f) : Color.white, 0.03f); Frame(p.Body, 0.03f, Ink, 0.04f);
                    // Its back, so that it is known where it looks
                    if (p.Kind == Thing.Plant || p.Kind == Thing.Table || p.Kind == Thing.LowTable) continue;
                    Vector2 side = Piece.Ways[(p.Face + 1) % 4], middle = p.Body.center - p.Way * ((p.Face % 2 == 0 ? p.Body.height : p.Body.width) / 2f - 0.08f); float half = (p.Face % 2 == 0 ? p.Body.width : p.Body.height) / 2f; Line(middle - side * half, middle + side * half, 0.05f, Ink, 0.04f);
                }
                foreach (var w in house.Walls)
                {
                    bool rail = Out(w.Low) && Out(w.High); float thick = rail ? 0.06f : Out(w.Low) || Out(w.High) ? 0.26f : 0.14f, at = w.From - 0.06f; var holes = new List<Opening>(w.Holes); holes.Sort((x, y) => x.From.CompareTo(y.From));
                    foreach (var h in holes) { Line(w.Point(at), w.Point(h.From), thick, Ink, 0.05f); at = h.To; } Line(w.Point(at), w.Point(w.To + 0.06f), thick, Ink, 0.05f);
                    foreach (var h in holes)
                    {
                        if (h.Kind == Hole.Window || h.Kind == Hole.High || h.Kind == Hole.Glass) { foreach (float t in new[] { -0.09f, 0f, 0.09f }) Line(w.Point(h.From, t), w.Point(h.To, t), 0.025f, new Color(0.16f, 0.46f, 0.78f), 0.05f); continue; }
                        if (h.Kind == Hole.Wide) { Line(w.Point(h.From), w.Point(h.To), 0.02f, Color.Lerp(Ink, Paper, 0.5f), 0.05f); continue; }
                        // The leaf and the quarter of a circle it sweeps
                        float dir = w.High == h.Into ? 1f : -1f, hinge = h.HingeLow ? h.From : h.To, sweep = h.HingeLow ? 1f : -1f; Vector2 last = w.Point(hinge, dir * h.Width); Line(w.Point(hinge), last, 0.05f, Ink, 0.055f);
                        for (int i = 1; i <= 12; i++) { float a = i / 12f * Mathf.PI / 2f; var next = w.Point(hinge + sweep * Mathf.Sin(a) * h.Width, dir * Mathf.Cos(a) * h.Width); Line(last, next, 0.02f, Color.Lerp(Ink, Paper, 0.35f), 0.055f); last = next; }
                    }
                }
                for (int i = 0; i < path.Count; i++) Line(i == 0 ? at : path[i - 1], path[i], 0.05f, new Color(0.85f, 0.35f, 0.2f), 0.06f);
                Dot(at, 0.22f, new Color(0.85f, 0.35f, 0.2f));
                // How long it is
                float o = -0.62f; Line(new Vector2(0f, o), new Vector2(plan.Width, o), 0.025f, Ink, 0.05f); Line(new Vector2(o, 0f), new Vector2(o, plan.Depth), 0.025f, Ink, 0.05f);
                foreach (float x in new[] { 0f, plan.Width }) Line(new Vector2(x - 0.1f, o - 0.1f), new Vector2(x + 0.1f, o + 0.1f), 0.04f, Ink, 0.05f); foreach (float y in new[] { 0f, plan.Depth }) Line(new Vector2(o - 0.1f, y - 0.1f), new Vector2(o + 0.1f, y + 0.1f), 0.04f, Ink, 0.05f);
            }
            shapes.Render();
        }

        bool Out(int room) => room < 0 || plan.Rooms[room].Kind == RoomKind.Terrace;
        readonly List<Vector3> ring = new List<Vector3>();
        void Dot(Vector2 p, float radius, Color c) { ring.Clear(); for (int i = 0; i < 20; i++) { float a = -i * Mathf.PI / 10f; ring.Add(World(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, 0.065f)); } shapes.ConvexPolygon(ring, c.linear); }

        // ───────────────────────────── The panel ─────────────────────────────

        void Say(Vector2 p, string text, GUIStyle style, Color c, float up = 0f)
        {
            var s = cam.WorldToScreenPoint(World(p)); if (s.z < 0f) return; var size = style.CalcSize(new GUIContent(text)); style.normal.textColor = c; GUI.Label(new Rect(s.x - size.x / 2f, Screen.height - s.y - size.y / 2f + up, size.x + 2f, size.y), text, style);
        }

        void OnGUI()
        {
            if (cam != null && Event.current.type == EventType.Repaint && (house == null || view == View.Plan))
            {
                label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset() }; small ??= new GUIStyle(label) { fontStyle = FontStyle.Normal };
                label.fontSize = OverlayScale.Font(19f, OverlayScale.Current); small.fontSize = OverlayScale.Font(17f, OverlayScale.Current); float line = label.fontSize * 0.62f;
                foreach (var r in plan.Rooms) { Vector2 c = Spot(r); Say(c, r.Name, label, Ink, -line); Say(c, $"{r.Rect.width * r.Rect.height:0.0} m²", small, Ink, line); }
                if (house != null) { Say(new Vector2(plan.Width / 2f, -0.86f), $"{plan.Width:0.00} m", small, Ink); Say(new Vector2(-0.62f, plan.Depth / 2f), $"{plan.Depth:0.00} m", small, Ink); }
            }

            PanelGUI.Begin(); PanelGUI.Title("Interiors", "Cuts, doors and furniture until it can be lived in");
            int chosen = PanelGUI.Toolbar((int)view, new[] { "House (1)", "Plan (2)", "Inside (3)" }); if (chosen != (int)view) Go((View)chosen);
            PanelGUI.Header("What is asked for");
            settings.Seed = PanelGUI.IntSlider("House", settings.Seed, 1, 999); settings.Bedrooms = PanelGUI.IntSlider("Bedrooms", settings.Bedrooms, 1, 4);
            settings.Wide = Mathf.Round(PanelGUI.Slider("Wide · deep", settings.Wide, 0.8f, 2f, "0.00") * 20f) / 20f; settings.Size = Mathf.Round(PanelGUI.Slider("Size", settings.Size, 0.9f, 1.4f, "0.00 ×") * 20f) / 20f;
            settings.Ensuite = PanelGUI.Toggle("Bathroom in the main bedroom", settings.Ensuite); settings.Study = PanelGUI.Toggle("Study", settings.Study); settings.Terrace = PanelGUI.Toggle("Terrace", settings.Terrace);
            if (PanelGUI.Button("Another house (R)")) settings.Seed = settings.Seed % 999 + 1;
            PanelGUI.Header("Search"); watch = PanelGUI.Toggle("Watch it", watch); if (watch) tries = Mathf.Round(PanelGUI.LogSlider("Tries per frame", tries, 5f, 3000f, "0")); if (PanelGUI.Button("Look for it again")) Ask();
            if (view != View.Plan)
            {
                PanelGUI.Header("Light"); hour = PanelGUI.Slider("Hour (N: night)", hour, 0f, 24f, "00.0"); clock = PanelGUI.Toggle("Let time pass", clock); lamps = PanelGUI.Toggle("Lamps at night", lamps);
                if (view == View.House) cut = Mathf.Round(PanelGUI.Slider("Walls cut at", cut, 0.3f, HouseShape.Tall, "0.0 m") * 10f) / 10f;
            }
            PanelGUI.Header("Measured");
            PanelGUI.Value("Tries · from scratch", $"{plan.Tried:N0} · {plan.Restarts + 1}"); PanelGUI.Value("Search", $"{searchMs:0} ms"); Graph();
            int faults = plan.Faults(); PanelGUI.Value("Faults", $"{faults}", faults == 0 ? new Color(0.45f, 0.85f, 0.6f) : new Color(0.95f, 0.4f, 0.35f));
            PanelGUI.Muted("Doors that do not fit, rooms with no window or too narrow, a hall far from the street.");
            if (house != null)
            {
                float area = 0f; foreach (var r in plan.Rooms) area += r.Rect.width * r.Rect.height;
                PanelGUI.Value("Area", $"{area:0} m²"); PanelGUI.Value("Furniture", $"{house.Pieces.Count} pieces · {furnishMs:0.0} ms"); PanelGUI.Value("Out of reach", $"{Unreached}"); if (house.Missing.Count > 0) PanelGUI.Value("No room for", string.Join(", ", house.Missing));
                PanelGUI.Value("Walked", $"{walked:0} m");
            }
            PanelGUI.End();
        }

        House counted; int unreached; int Unreached { get { if (counted != house) { counted = house; unreached = house.Walk.Unreached(); } return unreached; } }

        /// <summary> The name goes where there is no furniture </summary>
        readonly Dictionary<int, Vector2> spots = new Dictionary<int, Vector2>(); House spotted;
        Vector2 Spot(Room r)
        {
            if (house == null) return r.Rect.center; if (spotted != house) { spotted = house; spots.Clear(); } if (spots.TryGetValue(r.Id, out var known)) return known;
            var inner = house.Inside(r.Id); float best = float.MaxValue; Vector2 found = inner.center; const float w = 2f, h = 0.75f;
            for (float x = inner.xMin + 0.3f; x < inner.xMax - 0.3f; x += 0.15f) for (float y = inner.yMin + 0.35f; y < inner.yMax - 0.35f; y += 0.15f)
            {
                var box = new Rect(x - w / 2f, y - h / 2f, w, h); float cost = (new Vector2(x, y) - inner.center).magnitude * 0.05f + Mathf.Max(0f, inner.xMin - box.xMin) + Mathf.Max(0f, box.xMax - inner.xMax);
                foreach (var p in house.Pieces) if (p.Room == r.Id && (p.Solid || p.Kind == Thing.Chair)) { float ox = Mathf.Min(box.xMax, p.Body.xMax) - Mathf.Max(box.xMin, p.Body.xMin), oy = Mathf.Min(box.yMax, p.Body.yMax) - Mathf.Max(box.yMin, p.Body.yMin); if (ox > 0f && oy > 0f) cost += ox * oy * 4f; }
                if (cost < best) { best = cost; found = new Vector2(x, y); }
            }
            return spots[r.Id] = found;
        }

        /// <summary> How the best house so far gets better </summary>
        void Graph()
        {
            var r = PanelGUI.Reserve(64f); if (Event.current.type != EventType.Repaint) return; GUI.color = new Color(0f, 0f, 0f, 0.35f); GUI.DrawTexture(r, Texture2D.whiteTexture); int n = plan.Story.Count; GUI.color = new Color(0.45f, 0.72f, 1f);
            if (n > 1) { float most = Mathf.Log(1f + plan.Story[0]); int columns = Mathf.Min(120, n); for (int i = 0; i < columns; i++) { float v = Mathf.Log(1f + plan.Story[i * (n - 1) / Mathf.Max(1, columns - 1)]) / Mathf.Max(0.01f, most), h = Mathf.Clamp01(v) * r.height; GUI.DrawTexture(new Rect(r.x + r.width * i / columns, r.yMax - h, r.width / columns - 0.5f, h), Texture2D.whiteTexture); } }
            GUI.color = Color.white;
        }
    }
}
