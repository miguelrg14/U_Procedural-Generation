// Miguel Rodríguez Gallego
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ProcGen.Shared;

namespace ProcGen.Trees
{
    /// <summary> Trees that grow towards the light, alone or competing for it, through the four seasons </summary>
    [DemoScene("TR_Trees")]
    public class TreesDemo : MonoBehaviour
    {
        sealed class Made
        {
            public Grove Grove;
            public GroveMesh Bark, Leaves, Points;
            public float GrowMs, MeshMs, Bifurcation, Used;
            public int[] Branches;
        }

        static readonly string[] Seasons = { "spring", "summer", "autumn", "winter" };

        GroveSettings settings = GroveSettings.Default, asked;
        float leaves = 2.6f, leafSize = 0.2f, askedLeaves, askedSize;
        float grown, season = 1, wind = 0.45f, growSpeed = 0.16f;
        bool growing = true, passing, points = true, byTree, turn = true;
        Task<Made> work;
        Made made;

        readonly Mesh[] meshes = new Mesh[5];
        readonly Material[] materials = new Material[5];
        Light sun;
        OrbitCamera orbit;
        Camera cam;
        UniversalRenderPipelineAsset pipeline;
        float shadowDistance;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            float Read(string name, float value)
            {
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float read) ? read : value;
            }
            season = Read("-trSeason", season);
            settings.Trees = (int)Read("-trTrees", settings.Trees);
            settings.Crown = (Crown)(int)Read("-trCrown", (int)settings.Crown);
            float stop = Read("-trGrown", -1);
            if (stop >= 0) { growing = false; grown = stop; }
            byTree = Array.IndexOf(args, "-trByTree") >= 0;

            var shader = Resources.Load<Shader>("ProcGen-Trees");
            for (int i = 0; i < 5; i++)
            {
                materials[i] = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                materials[i].SetFloat("_Kind", i);
                materials[i].SetFloat("_Cull", i == 0 || i == 2 ? 2 : 0);
            }
            meshes[2] = GroveMesh.Ground().ToMesh("Ground");
            meshes[3] = GroveMesh.Grass(26000).ToMesh("Grass");

            sun = FindFirstObjectByType<Light>();
            if (sun == null) sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(43, -125, 0);
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null) { shadowDistance = pipeline.shadowDistance; pipeline.shadowDistance = 75; }

            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Target = Vector3.up * 5; orbit.Distance = 21; orbit.Pitch = 9; orbit.Yaw = 25;
                orbit.MinDistance = 2; orbit.MaxDistance = 60;
                cam.fieldOfView = 38; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200;
                cam.clearFlags = CameraClearFlags.SolidColor;
            }
            Frame();
            Ask();
        }

        void OnDestroy()
        {
            if (pipeline != null) pipeline.shadowDistance = shadowDistance;
            foreach (var m in meshes) Destroy(m);
            foreach (var m in materials) Destroy(m);
        }

        void Frame()
        {
            if (orbit == null) return;
            float wide = settings.Trees == 1 ? settings.Spread : settings.Spread * (1 + Mathf.Sqrt(settings.Trees) * 0.8f);
            orbit.Target = Vector3.up * settings.Height * 0.47f;
            orbit.Distance = Mathf.Max(settings.Height * 2.05f, wide * 3.9f);
        }

        void Ask()
        {
            var wanted = asked = settings;
            float many = askedLeaves = leaves, size = askedSize = leafSize;
            var old = made != null && made.Grove.Settings.Equals(wanted) ? made : null; // only the leaves change
            work = Threads.Run(() =>
            {
                var result = new Made();
                var watch = Stopwatch.StartNew();
                result.Grove = old != null ? old.Grove : new Grove(wanted);
                result.GrowMs = old != null ? old.GrowMs : (float)watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                result.Bark = GroveMesh.Bark(result.Grove);
                result.Leaves = GroveMesh.Leaves(result.Grove, many, size);
                result.Points = GroveMesh.Points(result.Grove);
                result.MeshMs = (float)watch.Elapsed.TotalMilliseconds;
                result.Bifurcation = result.Grove.Bifurcation();
                result.Branches = result.Grove.Branches();
                result.Used = result.Grove.ShareUsed();
                return result;
            });
        }

        void Show(Made result)
        {
            if (growing && (made == null || made.Grove != result.Grove)) grown = 0;
            made = result;
            foreach (int i in new[] { 0, 1, 4 }) Destroy(meshes[i]);
            meshes[0] = made.Bark.ToMesh("Bark"); meshes[1] = made.Leaves.ToMesh("Leaves"); meshes[4] = made.Points.ToMesh("Points");
        }

        void Update()
        {
            if (work == null && (!asked.Equals(settings) || askedLeaves != leaves || askedSize != leafSize)) Ask();
            if (work != null && work.IsCompleted)
            {
                var done = work;
                work = null;
                if (done.IsFaulted) UnityEngine.Debug.LogException(done.Exception); else Show(done.Result);
            }
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) settings.Seed = settings.Seed % 999 + 1;
            if (LabInput.KeyDown(Key.Space)) { grown = 0; growing = true; }
            if (LabInput.KeyDown(Key.L)) points = !points;
            if (LabInput.RightHeld && !LabInput.MouseOverPanel) turn = false;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (turn && orbit != null) orbit.Yaw += dt * 4;
            if (growing) { grown += dt * growSpeed; if (grown >= 1.25f) growing = false; }
            if (passing) season = Mathf.Repeat(season + dt * 0.13f, 4);
            Draw();
        }

        void Draw()
        {
            // The year ends where it starts: the last part of winter goes back to bare twigs with buds
            float shown = season < 3.4f ? season : Mathf.Lerp(3.4f, 4, (season - 3.4f) / 0.6f);
            bool budding = season > 3.6f;
            var haze = Color.Lerp(Color.Lerp(new Color(0.55f, 0.68f, 0.82f), new Color(0.72f, 0.66f, 0.6f), Mathf.Clamp01(season - 1.4f)), new Color(0.66f, 0.71f, 0.78f), Mathf.Clamp01(season - 2.4f));
            if (season > 3.4f) haze = Color.Lerp(haze, new Color(0.55f, 0.68f, 0.82f), (season - 3.4f) / 0.6f);
            if (cam != null) cam.backgroundColor = haze;
            for (int i = 0; i < 5; i++)
            {
                if (meshes[i] == null || i == 4 && !(points && grown < 1)) continue;
                var m = materials[i];
                m.SetVector("_SunDirection", -sun.transform.forward);
                m.SetFloat("_Season", budding && i > 1 ? Mathf.Lerp(3, 2, (season - 3.6f) / 0.3f) : shown);
                m.SetFloat("_Grown", grown);
                m.SetFloat("_Wind", wind);
                m.SetFloat("_ByTree", byTree ? 1 : 0);
                m.SetColor("_Haze", haze);
                var how = new RenderParams(m) { worldBounds = new Bounds(Vector3.up * 8, new Vector3(80, 40, 80)), shadowCastingMode = i < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMesh(how, meshes[i], 0, Matrix4x4.identity);
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            cam.ResetProjectionMatrix();
            var projection = cam.projectionMatrix;
            projection.m02 = (PanelGUI.ScreenWidth - PanelGUI.LeftInset) / Mathf.Max(1, Screen.width);
            cam.projectionMatrix = projection;
        }

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Trees", "Branches that grow towards points of light and use them up");

            PanelGUI.Header("Shape");
            // In two rows: five names do not fit in one
            int row = PanelGUI.Toolbar(settings.Crown <= Crown.Umbrella ? (int)settings.Crown : -1, new[] { "Round", "Cone", "Flat" });
            if (row >= 0) settings.Crown = (Crown)row;
            row = PanelGUI.Toolbar(settings.Crown > Crown.Umbrella ? (int)settings.Crown - 3 : -1, new[] { "Weeping", "Heart" });
            if (row >= 0) settings.Crown = (Crown)(row + 3);
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 1, 999);
            int trees = PanelGUI.IntSlider("Trees", settings.Trees, 1, 9);
            if (trees != settings.Trees) { settings.Trees = trees; Frame(); }
            settings.Height = Mathf.Round(PanelGUI.Slider("Height", settings.Height, 5, 15, "0.0 m") * 2) / 2;
            settings.Spread = Mathf.Round(PanelGUI.Slider("Crown radius", settings.Spread, 2, 7, "0.0 m") * 5) / 5;

            PanelGUI.Header("Growth");
            settings.Points = Mathf.RoundToInt(PanelGUI.Slider("Points of light per tree", settings.Points, 400, 8000, "N0") / 200) * 200;
            settings.Influence = Mathf.Round(PanelGUI.Slider("Seen from", settings.Influence, 0.6f, 4, "0.0 m") * 10) / 10;
            settings.Reach = Mathf.Round(PanelGUI.Slider("Used up from", settings.Reach, 0.2f, 1, "0.00 m") * 50) / 50;
            settings.Rise = Mathf.Round(PanelGUI.Slider("Pull up or down", settings.Rise, -0.8f, 0.8f, "+0.00;-0.00") * 20) / 20;
            float before = grown;
            grown = PanelGUI.Slider("Age", Mathf.Min(grown, 1.25f), 0, 1.25f, "0.00");
            if (Mathf.Abs(grown - before) > 0.001f && before < 1.25f) growing = false;
            if (PanelGUI.Button("Grow again (Space)")) { grown = 0; growing = true; }

            PanelGUI.Header($"Season: {Seasons[Mathf.Min(3, (int)(season + 0.5f) % 4)]}");
            season = PanelGUI.Slider("Time of year", season, 0, 4, "0.0");
            passing = PanelGUI.Toggle("Let the year go by", passing);
            wind = PanelGUI.Slider("Wind", wind, 0, 1.5f);
            leaves = Mathf.Round(PanelGUI.Slider("Leaves", leaves, 0, 4, "0.0") * 5) / 5;
            leafSize = Mathf.Round(PanelGUI.Slider("Leaf size", leafSize, 0.06f, 0.35f, "0.00 m") * 100) / 100;

            PanelGUI.Header("View");
            points = PanelGUI.Toggle("Points of light not used yet (L)", points);
            byTree = PanelGUI.Toggle("A colour for each tree", byTree);
            turn = PanelGUI.Toggle("Turn round", turn);

            if (made != null)
            {
                PanelGUI.Header(work != null ? "Working…" : "Results");
                var g = made.Grove;
                PanelGUI.Value("Pieces of branch", $"{g.Nodes.Count:N0}");
                PanelGUI.Value("Light used", $"{made.Used * 100:0} %");
                PanelGUI.Value("Trunk", $"{g.Radii[0] * 200:0} cm across");
                PanelGUI.Value("Branches by order", string.Join(" · ", made.Branches, 1, made.Branches.Length - 1));
                PanelGUI.Value("Each order over the next", $"× {made.Bifurcation:0.0}");
                PanelGUI.Muted("Order 1 are the tips; two of one order make one of the next. Real trees: between 3 and 5.");
                PanelGUI.Value("Growth · mesh", $"{made.GrowMs:0} · {made.MeshMs:0} ms");
                PanelGUI.Value("Vertices", $"{made.Bark.Vertices + made.Leaves.Vertices:N0}");
            }
            PanelGUI.End();
        }
    }
}
