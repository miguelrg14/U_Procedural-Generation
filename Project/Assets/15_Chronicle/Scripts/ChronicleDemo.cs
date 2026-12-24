// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using ProcGen.Shared;

namespace ProcGen.Chronicle
{
    /// <summary>
    ///     A small continent with a past: peoples settle it and four centuries go by, and then the years can be walked
    ///     along on an old map, asking of anything why it happened
    /// </summary>
    [DemoScene("CH_Chronicle")]
    public partial class ChronicleDemo : MonoBehaviour
    {
        sealed class Made
        {
            public History History;
            public Writer Writer;
            public MapArt Art;
            public List<Story> Stories;
            public Color32[] Field, Ids;
            public float Milliseconds, Longest;
            public string Slowest;
        }

        HistorySettings settings = HistorySettings.Default, asked;
        Made world;
        Coroutine making;
        float progress;
        string stage = "";

        float year = 1f, speed = 8f, goal = -1f;
        bool playing, quick;
        readonly MapState state = new MapState();
        int shown = -1;
        float shownPixels;
        bool dirty = true;
        float blend = 1f;

        Camera cam;
        Camera2D view;
        Mesh sheet, still, moving;
        Material ground, ink;
        Texture2D field, ids, palette;
        readonly Color32[] colourTo = new Color32[256], colourFrom = new Color32[256];
        readonly byte[] ownerTo = new byte[256], ownerFrom = new byte[256];
        readonly Color32[] palettePixels = new Color32[256 * 3];
        /// <summary> Milliseconds the last redraw of the year took </summary>
        float redraw;
        Vector2 focus, focusAt;
        float focusZoom = 1f, focusWant = 1f;
        float fpsTime, fpsWorst, fps;
        int fpsFrames;
        bool logFps;
        string[] args;

        string Argument(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        bool Flag(string name) => Array.IndexOf(args, name) >= 0;
        static int Number(string s, int otherwise) => int.TryParse(s, out int n) ? n : otherwise;

        void Awake()
        {
            args = Environment.GetCommandLineArgs();
            settings.Seed = Number(Argument("-crSeed"), settings.Seed);
            state.View = (MapView)Number(Argument("-crView"), 0);
            logFps = Flag("-crFps");
            cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.13f, 0.095f, 0.075f);
                if (!cam.TryGetComponent(out view)) view = cam.gameObject.AddComponent<Camera2D>();
                view.AllowRightDragPan = true;
            }
            ground = new Material(Resources.Load<Shader>("Chronicle-Map")) { hideFlags = HideFlags.HideAndDontSave };
            ink = new Material(Resources.Load<Shader>("Chronicle-Ink")) { hideFlags = HideFlags.HideAndDontSave };
            sheet = NewMesh("Sheet"); still = NewMesh("Still"); moving = NewMesh("Year");
            var r = MapArt.Sheet;
            sheet.SetVertices(new[] { new Vector3(r.xMin, r.yMin, 0.2f), new Vector3(r.xMax, r.yMin, 0.2f), new Vector3(r.xMax, r.yMax, 0.2f), new Vector3(r.xMin, r.yMax, 0.2f) });
            sheet.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            sheet.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0, false);
            field = NewTexture(MapArt.Wide, MapArt.High, FilterMode.Bilinear);
            ids = NewTexture(MapArt.Wide, MapArt.High, FilterMode.Point);
            palette = NewTexture(256, 3, FilterMode.Point);
            ground.SetTexture("_Field", field); ground.SetTexture("_Ids", ids); ground.SetTexture("_Palette", palette);
            ground.SetVector("_Sheet", new Vector4(r.x, r.y, r.width, r.height));
            Ask();
        }

        static Mesh NewMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
            return mesh;
        }

        static Texture2D NewTexture(int w, int h, FilterMode filter) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = filter, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };

        void OnDestroy()
        {
            foreach (var o in new UnityEngine.Object[] { sheet, still, moving, ground, ink, field, ids, palette }) Destroy(o);
            foreach (var t in shields.Values) Destroy(t);
        }

        // ───────────────────────────── Making a world, a slice at a time ─────────────────────────────

        void Ask()
        {
            asked = settings;
            if (making != null) StopCoroutine(making);
            making = StartCoroutine(Make(settings));
        }

        IEnumerator Steps(HistorySettings s, Made m)
        {
            stage = "Raising the land"; progress = 0f;
            var land = new Land(s.Seed, true);
            var step = land.Make();
            int n = 0;
            while (step.MoveNext()) { progress = Mathf.Min(0.25f, ++n * 0.015f); yield return null; }
            stage = "Living the years";
            var history = new History(land, s);
            yield return null;
            step = history.Run();
            while (step.MoveNext()) { progress = 0.25f + 0.4f * history.Year / s.Years; yield return null; }
            stage = "Preparing the parchment"; progress = 0.65f;
            m.History = history;
            m.Writer = new Writer(history);
            m.Field = new Color32[MapArt.Wide * MapArt.High]; m.Ids = new Color32[MapArt.Wide * MapArt.High];
            yield return null;
            step = MapArt.Pictures(land, m.Field, m.Ids);
            n = 0;
            while (step.MoveNext()) { progress = Mathf.Min(0.85f, 0.65f + ++n * 0.012f); yield return null; }
            stage = "Drawing the map"; progress = 0.87f; yield return null;
            m.Art = new MapArt(history); yield return null;
            step = m.Art.StillSteps();
            while (step.MoveNext()) { progress = Mathf.Min(0.95f, progress + 0.004f); yield return null; }
            stage = "Choosing what to tell"; yield return null;
            m.Stories = Teller.Stories(history);
            progress = 1f;
        }

        IEnumerator Make(HistorySettings s)
        {
            var m = new Made();
            var steps = Steps(s, m);
            var all = Stopwatch.StartNew();
            var slice = new Stopwatch();
            for (bool more = true; more;)
            {
                slice.Restart();
                while (more && slice.Elapsed.TotalMilliseconds < 13.0)
                {
                    double before = slice.Elapsed.TotalMilliseconds;
                    more = steps.MoveNext();
                    float took = (float)(slice.Elapsed.TotalMilliseconds - before);
                    if (took > m.Longest) { m.Longest = took; m.Slowest = stage; }
                }
                if (more) yield return null;
            }
            m.Milliseconds = (float)all.Elapsed.TotalMilliseconds;
            making = null;
            Take(m);
        }

        void Take(Made m)
        {
            world = m;
            field.SetPixels32(m.Field); field.Apply(false);
            ids.SetPixels32(m.Ids); ids.Apply(false);
            Upload(still, m.Art.Still);
            state.Picked = null; state.Chain = null; state.Step = -1;
            selected = (Page.None, -1); story = null; why = null; tree = -1; storyIndex = 0; family = null;
            focusWant = 1f;
            foreach (var t in shields.Values) Destroy(t);
            shields.Clear();
            ForgetText();
            FillChart();
            year = playing ? 1f : m.History.Settings.Years;
            shown = -1; goal = -1f; dirty = true;
            UnityEngine.Debug.Log($"[Chronicle] seed {m.History.Settings.Seed}: {m.History.Events.Count} events, made in {m.Milliseconds:0} ms, longest step {m.Longest:0} ms ({m.Slowest})");
            Commands();
        }

        /// <summary> For captures and checks without a person at the keyboard </summary>
        void Commands()
        {
            int y = Number(Argument("-crYear"), -1);
            if (y >= 0) { year = Mathf.Clamp(y, 1, Last); quick = true; }
            if (Flag("-crPlay")) { year = 1f; playing = true; speed = Number(Argument("-crSpeed"), 8); }
            if (Flag("-crStory")) { quick = true; Tell(Number(Argument("-crStory"), 0)); Go(Number(Argument("-crStep"), 0)); storyRuns = false; }
            if (Flag("-crWhy"))
            {
                // The latest war or fall with a long memory behind it
                int best = -1, most = 0;
                for (int i = world.History.Events.Count - 1; i >= 0; i--)
                {
                    var e = world.History.Events[i];
                    if (e.Kind != Kind.War && e.Kind != Kind.Restored && e.Kind != Kind.Fallen) continue;
                    int n = Teller.Why(world.History, i).Count;
                    if (n > most) { most = n; best = i; }
                }
                if (best >= 0) { quick = true; AskWhy(best); }
            }
            if (Flag("-crTree") || Flag("-crPage"))
            {
                int who = -1, most = 0;
                foreach (var p in world.History.Persons)
                {
                    if (p.Reigns.Count == 0 || Family.Parent(world.History, p) < 0) continue;
                    var tried = new Family(world.History, p.Id, 640f, 560f);
                    int size = tried.Rows * 100 + tried.Boxes.Count;
                    if (size > most) { most = size; who = p.Id; }
                }
                if (who >= 0) { Open(Page.Person, who); if (Flag("-crTree")) tree = who; }
            }
            if (Flag("-crChronicle")) tab = 1;
            var page = Argument("-crOpen");
            if (page == "town") Open(Page.Town, 0);
            if (page == "realm") Open(Page.Realm, 0);
            if (page == "thing") Open(Page.Thing, 0);
            if (page == "faith") Open(Page.Faith, world.History.Faiths.Count - 1);
        }

        static void Upload(Mesh mesh, Atlas.Pen pen)
        {
            mesh.Clear();
            mesh.SetVertices(pen.Points); mesh.SetColors(pen.Colors); mesh.SetTriangles(pen.Triangles, 0, false);
        }

        int Last => world.History.Settings.Years;

        // ───────────────────────────── Each frame ─────────────────────────────

        void Update()
        {
            Measure();
            Keys();
            if (world == null) return;
            if (playing && story == null)
            {
                year = Mathf.Min(Last, year + Mathf.Min(Time.deltaTime, 0.1f) * speed);
                if (year >= Last) playing = false;
            }
            if (goal >= 0f)
            {
                year = quick ? goal : Mathf.MoveTowards(year, goal, Time.deltaTime * Mathf.Max(12f, Mathf.Abs(goal - year) * 2.5f));
                if (year == goal) goal = -1f;
            }
            Story();
            Aim();
            int y = Mathf.Clamp(Mathf.FloorToInt(year), 0, Last);
            float pixels = cam != null ? Screen.height / (2f * cam.orthographicSize) : 6f;
            bool zoomed = Mathf.Abs(pixels - shownPixels) > shownPixels * 0.08f;
            if (y != shown || zoomed || dirty) Redraw(y, pixels);
            blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / (playing ? Mathf.Min(0.35f, 1f / speed) : 0.35f));
            ground.SetFloat("_Blend", quick ? 1f : blend);
            Graphics.DrawMesh(sheet, Matrix4x4.identity, ground, 0);
            Graphics.DrawMesh(still, Matrix4x4.Translate(Vector3.forward * 0.1f), ink, 0);
            Graphics.DrawMesh(moving, Matrix4x4.identity, ink, 0);
            Click();
        }

        void Redraw(int y, float pixels)
        {
            var clock = Stopwatch.StartNew();
            state.Pixels = shownPixels = pixels;
            if (y != shown || dirty)
            {
                Array.Copy(colourTo, colourFrom, 256); Array.Copy(ownerTo, ownerFrom, 256);
                world.Art.Colours(y, state.View, colourTo, ownerTo);
                if (shown < 0) { Array.Copy(colourTo, colourFrom, 256); Array.Copy(ownerTo, ownerFrom, 256); }
                for (int i = 0; i < 256; i++)
                {
                    palettePixels[i] = colourFrom[i];
                    palettePixels[256 + i] = colourTo[i];
                    palettePixels[512 + i] = new Color32(ownerFrom[i], ownerTo[i], 0, 255);
                }
                palette.SetPixels32(palettePixels); palette.Apply(false);
                blend = 0f;
            }
            shown = y; dirty = false;
            world.Art.Draw(y, state);
            Upload(moving, world.Art.Moving);
            redraw = (float)clock.Elapsed.TotalMilliseconds;
        }

        /// <summary> The sheet in the part of the screen that the panels and boxes leave free, closer when a story is told </summary>
        void Aim()
        {
            if (view == null) return;
            var r = MapArt.Sheet;
            float s = OverlayScale.Current;
            float top = topBox > 0f ? topBox + 6f * s : 0f, bottom = 112f * s;
            float freeW = Mathf.Max(200f, Screen.width * PanelGUI.FreeScreenFraction), freeH = Mathf.Max(200f, Screen.height - top - bottom);
            focusZoom = quick ? focusWant : Mathf.Lerp(focusZoom, focusWant, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            focus = quick ? focusAt : Vector2.Lerp(focus, focusAt, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            float unit = Mathf.Max(r.height / freeH, r.width / freeW) / focusZoom;
            // Close in, but never past the edge of the sheet
            var half = new Vector2(freeW, freeH) * unit * 0.5f;
            var centre = new Vector2(half.x * 2f >= r.width ? r.center.x : Mathf.Clamp(focus.x, r.xMin + half.x, r.xMax - half.x), half.y * 2f >= r.height ? r.center.y : Mathf.Clamp(focus.y, r.yMin + half.y, r.yMax - half.y));
            centre += Vector2.up * (top - bottom) * 0.5f * unit;
            var size = new Vector2(freeW, Screen.height) * unit / 1.05f;
            view.View = new Rect(centre - size / 2f, size);
        }

        void Measure()
        {
            fpsFrames++; fpsTime += Time.unscaledDeltaTime; fpsWorst = Mathf.Max(fpsWorst, Time.unscaledDeltaTime);
            if (fpsTime < 1f) return;
            fps = fpsFrames / fpsTime;
            if (logFps && world != null) UnityEngine.Debug.Log($"[Chronicle] fps {fps:0.0} worst {fpsWorst * 1000f:0} ms year {year:0} redraw {redraw:0.0} ms {SystemInfo.graphicsDeviceName}");
            fpsFrames = 0; fpsTime = 0f; fpsWorst = 0f;
        }

        void Keys()
        {
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) { settings.Seed = settings.Seed % 200 + 1; Ask(); }
            if (world == null) return;
            if (LabInput.KeyDown(Key.Space)) Play();
            int step = LabInput.Shift ? 25 : 1;
            int arrow = LabInput.KeyDown(Key.LeftArrow) ? -1 : LabInput.KeyDown(Key.RightArrow) ? 1 : 0;
            if (arrow != 0)
            {
                if (story != null) { storyRuns = false; Go(storyAt + arrow); }
                else { playing = false; goal = -1f; year = Mathf.Clamp(Mathf.Floor(year) + arrow * step, 1, Last); }
            }
            if (LabInput.KeyDown(Key.T)) Tell(story == null ? storyIndex : storyIndex + 1);
            for (int i = 0; i < 5; i++)
                if (LabInput.KeyDown(Key.Digit1 + i)) { state.View = (MapView)i; dirty = true; }
        }

        void Play()
        {
            if (story != null) { storyRuns = !storyRuns; return; }
            playing = !playing;
            goal = -1f;
            if (playing && year >= Last) year = 1f;
        }

        void Click()
        {
            if (view != null) view.AllowPan = !OverGui(LabInput.MousePosition) && tree < 0;
            if (cam == null || !LabInput.LeftDown || tree >= 0 || OverGui(LabInput.MousePosition) || LabInput.MouseOverPanel) return;
            Vector2 p = cam.ScreenToWorldPoint(LabInput.MousePosition);
            var h = world.History;
            var f = h.Frames[shown];
            int best = -1; float near = 14f / shownPixels;
            for (int t = 0; t < f.Pop.Length; t++)
            {
                var town = h.Towns[t];
                if (f.Pop[t] == 0 && (town.Abandoned < 0 || town.Abandoned > shown)) continue;
                float d = Vector2.Distance(h.Land.Web.At[town.Node], p);
                if (d < near) { near = d; best = t; }
            }
            if (best >= 0) { Open(Page.Town, best); return; }
            int district = h.Land.Of[h.Land.Web.Nearest(p)];
            if (district >= 0 && f.Owner[district] >= 0) Open(Page.Realm, f.Owner[district]);
        }
    }
}
