// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using ProcGen.Shared;

namespace ProcGen.Atlas
{
    /// <summary> A world with rivers, rain, realms and roads, and the old map that somebody would have drawn of it </summary>
    [DemoScene("AT_Atlas")]
    public class AtlasDemo : MonoBehaviour
    {
        sealed class Made { public World World; public Chart Chart; public float WorldMs, ChartMs; public int Crossings; }

        AtlasSettings settings = AtlasSettings.Default, asked;
        Tint tint, askedTint;
        Task<Made> work;
        World old;
        Made made;
        Mesh ground, lines;
        float drawn, speed = 1f;
        bool drawing = true;
        Camera2D view;
        Camera cam;
        ShapeBatch shapes;
        int from = -1, to = -1, over = -1;
        List<Road> journey;
        float days;
        readonly List<Vector3> path = new List<Vector3>();

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-atSeed");
            if (at >= 0 && at + 1 < args.Length) int.TryParse(args[at + 1], out settings.Seed);
            at = Array.IndexOf(args, "-atTint");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int t)) tint = (Tint)t;
            if (Array.IndexOf(args, "-atDone") >= 0) drawing = false;
            at = Array.IndexOf(args, "-atSlow");
            if (at >= 0) speed = 0.35f;
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.115f, 0.085f);
                if (!cam.TryGetComponent(out view)) view = cam.gameObject.AddComponent<Camera2D>();
                view.View = new Rect(-7f, -7f, Web.Wide + 14f, Web.High + 14f);
                view.AllowRightDragPan = true;
            }
            at = Array.IndexOf(args, "-atZoom");
            if (at >= 0 && view != null) view.View = new Rect(Web.Wide * 0.42f, Web.High * 0.36f, 46f, 40f);
            Ask();
        }

        void OnDestroy() { shapes?.Dispose(); Destroy(ground); Destroy(lines); }

        static Mesh Build(Pen pen)
        {
            var mesh = new Mesh { name = "Map", hideFlags = HideFlags.HideAndDontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pen.Points); mesh.SetColors(pen.Colors); mesh.SetTriangles(pen.Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void Ask()
        {
            asked = settings; askedTint = tint;
            var s = settings; var t = tint; var known = old != null && old.Settings.Equals(s) ? old : null;
            Made Make()
            {
                var m = new Made();
                var clock = Stopwatch.StartNew();
                m.World = known ?? new World(s);
                m.WorldMs = (float)clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                m.Chart = new Chart(m.World, t);
                m.ChartMs = (float)clock.Elapsed.TotalMilliseconds;
                m.Crossings = m.Chart.Crossings();
                return m;
            }
            // A browser has one thread only
            work = Application.platform == RuntimePlatform.WebGLPlayer ? Task.FromResult(Make()) : Task.Run(Make);
        }

        void Take(Made m)
        {
            bool same = made != null && made.World == m.World;
            if (same) m.WorldMs = made.WorldMs;
            made = m; old = m.World;
            Destroy(ground); Destroy(lines);
            ground = Build(m.Chart.Ground); lines = Build(m.Chart.Lines);
            if (!same) { drawn = drawing ? 0f : 1f; from = to = over = -1; journey = null; }
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) settings.Seed++;
            if (LabInput.KeyDown(Key.D)) { drawn = 0f; }
            for (int i = 0; i < 4; i++) if (LabInput.KeyDown(Key.Digit1 + i)) tint = (Tint)i;
            if (work != null && work.IsCompleted)
            {
                if (work.IsFaulted) UnityEngine.Debug.LogException(work.Exception);
                else Take(work.Result);
                work = null;
            }
            if (work == null && (!asked.Equals(settings) || askedTint != tint)) Ask();
            if (made == null) return;
            drawn = Mathf.Min(1f, drawn + Time.deltaTime * speed / 14f);
            Pick();

            Graphics.DrawMesh(ground, Matrix4x4.identity, ShapeBatch.Material, 0);
            int all = made.Chart.Lines.Triangles.Count, count = Mathf.Min(all, (int)(drawn * all / 3) * 3);
            if (count > 0)
            {
                lines.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, count), UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
                Graphics.DrawMesh(lines, Matrix4x4.Translate(Vector3.back * 0.1f), ShapeBatch.Material, 0);
            }
            shapes.Clear();
            if (drawn < 1f && count > 0)
            {
                // The pen, over the last thing drawn
                Vector3 p = made.Chart.Lines.Points[made.Chart.Lines.Triangles[count - 1]] + Vector3.back;
                shapes.ConvexPolygon(new[] { p, p + new Vector3(1.1f, 2.6f), p + new Vector3(2.3f, 1.9f) }, new Color(0.13f, 0.11f, 0.1f));
                shapes.ConvexPolygon(new[] { p + new Vector3(1.1f, 2.6f), p + new Vector3(6.5f, 11.4f), p + new Vector3(7.7f, 10.7f), p + new Vector3(2.3f, 1.9f) }, new Color(0.62f, 0.3f, 0.17f));
            }
            Mark(from, new Color(0.7f, 0.1f, 0.06f)); Mark(to, new Color(0.7f, 0.1f, 0.06f)); if (over != from && over != to) Mark(over, new Color(0.2f, 0.13f, 0.08f, 0.6f));
            if (journey != null)
                foreach (var road in journey)
                {
                    path.Clear();
                    foreach (int i in road.Nodes) path.Add((Vector3)made.World.Web.At[i] + Vector3.back * 0.5f);
                    shapes.ThickPolyline(path, 0.55f, new Color(0.75f, 0.1f, 0.06f, 0.75f));
                }
            shapes.Render();
        }

        void Mark(int town, Color c)
        {
            if (town < 0) return;
            for (int k = 0; k < 5; k++) shapes.Circle((Vector3)made.World.Towns[town].At + Vector3.back * 0.6f, 2f + 0.06f * k, c);
        }

        void Pick()
        {
            over = -1;
            if (cam == null || LabInput.MouseOverPanel) return;
            Vector2 p = cam.ScreenToWorldPoint(LabInput.MousePosition);
            float best = 4f;
            for (int i = 0; i < made.World.Towns.Count; i++) { float d = Vector2.Distance(made.World.Towns[i].At, p); if (d < best) { best = d; over = i; } }
            if (!LabInput.LeftDown) return;
            if (over < 0) { from = to = -1; journey = null; }
            else if (from < 0 || to >= 0) { from = over; to = -1; journey = null; }
            else if (over != from) { to = over; journey = made.World.Journey(from, to, out days); }
        }

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Atlas", "A world, and the map somebody drew of it");
            PanelGUI.Header("World");
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 1, 200);
            settings.Land = Mathf.Round(PanelGUI.Slider("Land", settings.Land * 100f, 20f, 60f, "0' %'")) / 100f;
            settings.Roughness = Mathf.Round(PanelGUI.Slider("Broken coast", settings.Roughness, 0f, 1f) * 20f) / 20f;
            settings.Wind = Mathf.Round(PanelGUI.Slider("Wind towards", settings.Wind, 0f, 360f, "0°") / 5f) * 5f;
            settings.Realms = PanelGUI.IntSlider("Realms", settings.Realms, 1, 8);
            settings.Towns = PanelGUI.IntSlider("Towns", settings.Towns, 8, 60);
            if (PanelGUI.Button("Another world (R)")) settings.Seed++;
            PanelGUI.Header("Map");
            tint = PanelGUI.Toolbar(tint, new[] { "Ink", "Realms", "Height", "Rain" });
            speed = PanelGUI.Slider("How fast the pen goes", speed, 0.2f, 5f, "×0.0");
            if (PanelGUI.Button("Draw it again (D)")) drawn = 0f;
            if (made == null) { PanelGUI.End(); return; }
            var w = made.World;
            int town = over >= 0 ? over : to >= 0 ? to : from;
            PanelGUI.Header("Journey");
            if (town >= 0) { var t = w.Towns[town]; PanelGUI.Value(t.Name + (t.Capital ? ", capital" : t.Port ? ", port" : ""), $"{t.People:N0} people"); PanelGUI.Muted("In " + w.RealmNames[t.Realm]); }
            if (journey != null) PanelGUI.Value($"{w.Towns[from].Name} to {w.Towns[to].Name}", $"{days:0.0} days, {journey.Count} stage{(journey.Count == 1 ? "" : "s")}");
            else PanelGUI.Muted(from >= 0 ? "And now where to?" : "Click a town and then another to find the quickest way.");
            PanelGUI.Header("Measured");
            int sea = 0; foreach (var r in w.Roads) if (r.Sea) sea++;
            PanelGUI.Value("Rivers · roads · sea lanes", $"{w.Rivers.Count} · {w.Roads.Count - sea} · {sea}");
            PanelGUI.Value("Names on the map", $"{made.Chart.Labels.Count}, {made.Crossings} crossing");
            if (made.Chart.LeftOut > 0) PanelGUI.Value("Did not fit", $"{made.Chart.LeftOut}");
            PanelGUI.Value("World · map", $"{made.WorldMs:0} · {made.ChartMs:0} ms");
            PanelGUI.Value("Triangles of ink", $"{made.Chart.Lines.Triangles.Count / 3:N0}");
            PanelGUI.End();
        }
    }
}
