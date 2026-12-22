// Miguel Rodríguez Gallego
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ProcGen.Shared;

namespace ProcGen.City
{
    /// <summary> A city grown from a field of directions, by day and by night </summary>
    [DemoScene("CT_City")]
    public class CityDemo : MonoBehaviour
    {
        enum Look { City, Streets, Field }

        static readonly Color[] RoadColors = { new Color(0.62f, 0.68f, 0.78f), new Color(1f, 0.62f, 0.2f), new Color(0.3f, 0.75f, 0.95f), new Color(0.9f, 0.4f, 0.55f) };

        CitySettings settings = CitySettings.Default, asked;
        Look look = Look.City;
        float hour = 16.5f, grown;
        bool turn = true, clock, cars = true;

        CityPlan plan;
        Traffic traffic;
        Task<(CityPlan plan, float ms, float detour)> work;
        float planMs, detour, meshMs;
        int vertices;

        Mesh mesh;
        readonly Mesh[] carMeshes = new Mesh[4];
        readonly Matrix4x4[][] places = new Matrix4x4[4][];
        Material material;
        MeshRenderer body;
        Light sun;
        ShapeBatch shapes;
        OrbitCamera orbit;
        Camera cam;

        UniversalRenderPipelineAsset pipeline;
        float shadowDistance;
        int shadowCascades;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ctHour");
            if (at >= 0 && at + 1 < args.Length) float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hour);
            at = Array.IndexOf(args, "-ctLook");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int chosen)) look = (Look)chosen;
            at = Array.IndexOf(args, "-ctStyle");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int style)) settings.Style = (CityStyle)style;

            shapes = new ShapeBatch();
            material = new Material(Resources.Load<Shader>("ProcGen-City")) { enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
            var holder = new GameObject("City", typeof(MeshFilter), typeof(MeshRenderer));
            body = holder.GetComponent<MeshRenderer>();
            body.sharedMaterial = material;
            var paint = new[] { new Color(0.75f, 0.76f, 0.78f), new Color(0.12f, 0.13f, 0.15f), new Color(0.55f, 0.1f, 0.08f), new Color(0.12f, 0.22f, 0.42f) };
            for (int i = 0; i < 4; i++)
            {
                carMeshes[i] = CityMesh.Car(paint[i]);
                places[i] = new Matrix4x4[128];
            }

            sun = FindFirstObjectByType<Light>();
            if (sun == null) sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            // The scene is a kilometre wide and the project's shadows end long before: longer here, and back as they were on leaving
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                shadowDistance = pipeline.shadowDistance;
                shadowCascades = pipeline.shadowCascadeCount;
                pipeline.shadowDistance = 1500;
            }

            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Target = new Vector3(0, 15, 0);
                orbit.Distance = look == Look.City ? 760 : 1500;
                orbit.Pitch = look == Look.City ? 27 : 89;
                orbit.Yaw = 25;
                orbit.MinDistance = 25;
                orbit.MaxDistance = 2500;
                cam.fieldOfView = 45;
                cam.nearClipPlane = 1.5f;
                cam.farClipPlane = 5000;
                cam.clearFlags = CameraClearFlags.SolidColor;
                turn = look == Look.City;
            }
            Ask();
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            if (pipeline != null)
            {
                pipeline.shadowDistance = shadowDistance;
                pipeline.shadowCascadeCount = shadowCascades;
            }
            Destroy(mesh);
            Destroy(material);
            foreach (var m in carMeshes) Destroy(m);
        }

        void Ask()
        {
            var wanted = asked = settings;
            work = Threads.Run(() =>
            {
                var watch = Stopwatch.StartNew();
                var made = new CityPlan(wanted);
                float ms = (float)watch.Elapsed.TotalMilliseconds;
                return (made, ms, made.Streets.Detour(6, 1));
            });
        }

        void Update()
        {
            if (work == null && !asked.Equals(settings)) Ask();
            if (work != null && work.IsCompleted)
            {
                var done = work;
                work = null;
                if (done.IsFaulted) UnityEngine.Debug.LogException(done.Exception);
                else Show(done.Result);
            }
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) settings.Seed = settings.Seed % 999 + 1;
            if (LabInput.KeyDown(Key.N)) hour = hour > 6.5f && hour < 19.5f ? 22f : 14f;
            if (LabInput.RightHeld) turn = false;
            if (turn && orbit != null) orbit.Yaw += Time.deltaTime * 2.5f;
            if (clock) hour = Mathf.Repeat(hour + Time.deltaTime * 0.6f, 24);
            grown += Time.deltaTime * 0.45f;
            Shine();
            if (plan == null) return;
            if (look == Look.City && cars) Drive();
            else if (look != Look.City) DrawPlan();
        }

        void Show((CityPlan plan, float ms, float detour) result)
        {
            (plan, planMs, detour) = result;
            var watch = Stopwatch.StartNew();
            Destroy(mesh);
            mesh = CityMesh.Build(plan);
            meshMs = (float)watch.Elapsed.TotalMilliseconds;
            vertices = mesh.vertexCount;
            body.GetComponent<MeshFilter>().sharedMesh = mesh;
            traffic = new Traffic(plan.Streets, 480, plan.Settings.Seed);
            grown = 0;
        }

        void Shine()
        {
            // The sun rises at 6 and sets at 20; the moon takes its place
            float day = (hour - 6) / 14 * Mathf.PI, height = Mathf.Sin(day);
            bool up = hour > 6 && hour < 20;
            float light = up ? Mathf.Clamp01(height * 4) : 0, low = up ? 1 - Mathf.Clamp01(height * 1.6f) : 0, night = 1 - Mathf.SmoothStep(0, 1, up ? Mathf.Clamp01(height * 3.2f) : 0);
            var way = up ? new Vector3(-Mathf.Cos(day) * 0.8f, Mathf.Max(0.12f, height * 0.85f), -0.45f).normalized : new Vector3(0.45f, 0.7f, 0.35f).normalized;
            var sunColor = Color.Lerp(new Color(1.5f, 1.36f, 1.14f), new Color(1.6f, 0.75f, 0.34f), low) * light + new Color(0.09f, 0.115f, 0.19f) * night;
            var sky = Color.Lerp(Color.Lerp(new Color(0.24f, 0.36f, 0.54f), new Color(0.22f, 0.24f, 0.4f), low), new Color(0.03f, 0.042f, 0.085f), night);
            var haze = Color.Lerp(Color.Lerp(new Color(0.56f, 0.64f, 0.72f), new Color(0.78f, 0.5f, 0.36f), low), new Color(0.028f, 0.032f, 0.055f), night);
            sun.transform.rotation = Quaternion.LookRotation(-way);
            sun.intensity = 1;
            material.SetVector("_SunDirection", way);
            material.SetVector("_SunColor", sunColor);
            material.SetVector("_SkyColor", sky);
            material.SetVector("_HazeColor", haze);
            material.SetFloat("_Night", night);
            material.SetFloat("_Grown", grown);
            material.SetFloat("_Haze", look == Look.City ? 0.00022f : 0);
            body.enabled = look == Look.City;
            // The background is given in display values and the haze in linear ones
            if (cam != null) cam.backgroundColor = look == Look.City ? haze.gamma : new Color(0.055f, 0.063f, 0.09f);
        }

        void Drive()
        {
            traffic.Step(Mathf.Min(Time.deltaTime, 0.05f));
            for (int k = 0; k < 4; k++)
            {
                int n = 0;
                for (int i = k; i < traffic.Cars.Length && n < places[k].Length; i += 4)
                {
                    var car = traffic.Cars[i];
                    places[k][n++] = Matrix4x4.TRS(new Vector3(car.Position.x, 0.02f, car.Position.y), Quaternion.LookRotation(new Vector3(car.Way.x, 0, car.Way.y)), Vector3.one);
                }
                if (n == 0) continue;
                var how = new RenderParams(material) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000), shadowCastingMode = ShadowCastingMode.Off };
                Graphics.RenderMeshInstanced(how, carMeshes[k], 0, places[k], n);
            }
        }

        static Vector3 On(Vector2 p, float height = 0) => new Vector3(p.x, height, p.y);

        void Stretch(Vector2 a, Vector2 b, float width, Color color, float height)
        {
            var side = new Vector2(a.y - b.y, b.x - a.x).normalized * (width / 2);
            quad[0] = On(a - side, height);
            quad[1] = On(b - side, height);
            quad[2] = On(b + side, height);
            quad[3] = On(a + side, height);
            shapes.ConvexPolygon(quad, color);
        }

        readonly Vector3[] quad = new Vector3[4];

        void DrawPlan()
        {
            shapes.Clear();
            float r = plan.Settings.Radius;
            if (look == Look.Field)
            {
                // Both families of directions, one short stroke of each
                for (float y = -r; y <= r; y += 26)
                    for (float x = -r; x <= r; x += 26)
                    {
                        var p = new Vector2(x, y);
                        if (p.magnitude > r) continue;
                        var d = plan.Field.Direction(p) * 10;
                        bool wet = plan.Field.River != null && plan.Field.River.Contains(p);
                        float k = wet ? 0.35f : 1;
                        Stretch(p - d, p + d, 2.4f, new Color(0.85f, 0.2f, 0.02f, k), 1);
                        d = new Vector2(-d.y, d.x) * 0.6f;
                        Stretch(p - d, p + d, 2.4f, new Color(0.03f, 0.25f, 0.85f, k), 1);
                    }
            }
            else
                foreach (var b in plan.Buildings)
                {
                    polygon.Clear();
                    foreach (var p in b.Base.Points) polygon.Add(On(p));
                    float t = Mathf.Clamp01(b.Floors / 30f);
                    shapes.ConvexPolygon(polygon, Color.Lerp(new Color(0.09f, 0.11f, 0.16f), new Color(0.75f, 0.28f, 0.08f), t));
                }
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < plan.Streets.Nodes.Count; a++)
                    foreach (var (b, road) in plan.Streets.Links[a])
                    {
                        if (b < a || road == Road.Street != (pass == 0)) continue;
                        var color = RoadColors[(int)road].linear;
                        if (look == Look.Field) color.a = 0.25f;
                        Stretch(plan.Streets.Nodes[a], plan.Streets.Nodes[b], road == Road.Street ? 3.4f : 7, color, 2);
                    }
            shapes.Render();
        }

        readonly System.Collections.Generic.List<Vector3> polygon = new System.Collections.Generic.List<Vector3>();

        void Look_(Look value)
        {
            if (look == value) return;
            // A plan is read from above
            if (orbit != null && value != Look.City && look == Look.City) (orbit.Pitch, orbit.Distance, orbit.Target, turn) = (89, 1500, new Vector3(0, 15, 0), false);
            if (orbit != null && value == Look.City) (orbit.Pitch, orbit.Distance) = (27, 760);
            look = value;
        }

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("City", "From a field of directions to streets, blocks, plots and towers");
            Look_(PanelGUI.Toolbar(look, new[] { "City", "Streets", "Field" }));

            PanelGUI.Header("Plan");
            settings.Style = PanelGUI.Toolbar(settings.Style, new[] { "Patchwork", "Radial", "Grid" });
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 1, 999);
            settings.AvenueSpacing = Mathf.Round(PanelGUI.Slider("Between avenues", settings.AvenueSpacing, 120, 320, "0 m") / 10) * 10;
            settings.StreetSpacing = Mathf.Round(PanelGUI.Slider("Between streets", settings.StreetSpacing, 45, 110, "0 m"));
            if (settings.Style != CityStyle.Grid) settings.Twist = Mathf.Round(PanelGUI.Slider("Winding", settings.Twist, 0, 0.6f, "0.00") * 50) / 50;
            settings.River = PanelGUI.Toggle("River", settings.River);
            settings.Height = Mathf.Round(PanelGUI.Slider("Building height", settings.Height, 0.3f, 2, "0.0 ×") * 10) / 10;

            PanelGUI.Header("Light");
            hour = PanelGUI.Slider("Hour", hour, 0, 24, "00.0");
            clock = PanelGUI.Toggle("Let time pass", clock);
            turn = PanelGUI.Toggle("Turn round the city", turn);
            cars = PanelGUI.Toggle("Traffic", cars);
            if (PanelGUI.Button("Build again")) grown = 0;

            if (plan != null)
            {
                PanelGUI.Header(work != null ? "Working…" : "Results");
                var s = plan.Streets;
                PanelGUI.Value("Streets", $"{s.Length / 1000:0.0} km");
                PanelGUI.Value("Corners of 3 · 4 streets", $"{s.Corners(3)} · {s.Corners(4)}");
                PanelGUI.Value("Blocks · plots", $"{plan.Blocks.Count} · {plan.Plots:N0}");
                PanelGUI.Value("Buildings · trees", $"{plan.Buildings.Count:N0} · {plan.Trees.Count:N0}");
                PanelGUI.Value("Detour by the streets", $"{(detour - 1) * 100:0} %");
                PanelGUI.Muted("How much longer it is to go by the streets than straight. An endless grid: 27 %.");
                PanelGUI.Value("Plan · mesh", $"{planMs:0} · {meshMs:0} ms");
                PanelGUI.Value("Vertices", $"{vertices:N0}");
            }
            PanelGUI.End();
        }
    }
}
