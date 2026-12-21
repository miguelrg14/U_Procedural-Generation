// Miguel Rodríguez Gallego
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using ProcGen.Shared;
using NVector3 = System.Numerics.Vector3;

namespace ProcGen.Planets
{
    /// <summary> Procedural planets on a cube sphere, with quadtree level of detail built on worker threads </summary>
    [DemoScene("PL_Planets")]
    public class PlanetsDemo : MonoBehaviour
    {
        const float Radius = 1f;

        Palette preset = Palette.Earth;
        PlanetSettings settings;
        PlanetShape shape;
        CubeMapping mapping = CubeMapping.Spherify;
        int resolution = 32, maxDepth = 9, seed = 3;
        float splitDistance = 4.5f;
        bool freezeLod, tintDepth;
        string signature;

        // Patches: built on worker threads, turned into meshes here
        sealed class Entry
        {
            public Mesh Mesh;
            public int LastUsed;
        }
        readonly Dictionary<QuadKey, Entry> cache = new Dictionary<QuadKey, Entry>();
        readonly HashSet<QuadKey> pending = new HashSet<QuadKey>();
        readonly ConcurrentQueue<PlanetPatch> finished = new ConcurrentQueue<PlanetPatch>();
        readonly List<QuadKey> leaves = new List<QuadKey>();
        readonly HashSet<QuadKey> drawn = new HashSet<QuadKey>();
        int generation; // bumps on every settings change, so stale worker results are dropped
        NVector3 lodCamera;
        double buildMsTotal;
        int built;

        Material material;
        OrbitCamera orbit;
        Camera cam;

        void Awake()
        {
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                cam.orthographic = false;
                cam.nearClipPlane = 0.001f;
                cam.farClipPlane = 100f;
                cam.backgroundColor = new Color32(5, 6, 12, 255);
                orbit.Distance = 3.2f;
                orbit.Pitch = 15f;
                orbit.Yaw = 20f;
                orbit.MinDistance = 1.03f;
                orbit.MaxDistance = 12f;
            }
            var shader = Shader.Find("Hidden/ProcGen/Lit");
            if (shader != null)
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                // From the side: a low sun shows relief that a light behind the camera flattens
                material.SetVector("_LightDirection", new Vector4(1f, 0.35f, 0.1f, 0f));
            }
            // -planetPreset moon|alien picks another planet (used for screenshots)
            var args = System.Environment.GetCommandLineArgs();
            for (int a = 0; a + 1 < args.Length; a++)
                if (args[a] == "-planetPreset")
                    preset = args[a + 1] == "moon" ? Palette.Moon : args[a + 1] == "alien" ? Palette.Alien : Palette.Earth;
        }

        void OnDestroy()
        {
            ClearCache();
            if (material != null) Destroy(material);
        }

        void ClearCache()
        {
            foreach (var e in cache.Values) Destroy(e.Mesh);
            cache.Clear();
            pending.Clear();
            while (finished.TryDequeue(out _)) { }
            generation++;
            buildMsTotal = 0;
            built = 0;
        }

        static PlanetSettings Preset(Palette palette, int seed)
        {
            switch (palette)
            {
                case Palette.Moon:
                    return new PlanetSettings
                    {
                        Seed = seed, Palette = palette, HasOcean = false, OceanBias = 0f,
                        ContinentHeight = 0.012f, RidgeHeight = 0.004f, HillHeight = 0.002f,
                        CraterCount = 600, CraterMinRadius = 0.012f, CraterMaxRadius = 0.3f,
                    };
                case Palette.Alien:
                    return new PlanetSettings
                    {
                        Seed = seed, Palette = palette, HasOcean = true, OceanBias = 0.12f,
                        ContinentFrequency = 1.8f, ContinentHeight = 0.04f, RidgeFrequency = 5f, RidgeHeight = 0.07f,
                        CraterCount = 40, CraterMinRadius = 0.03f, CraterMaxRadius = 0.15f,
                    };
                default:
                    return new PlanetSettings { Seed = seed, Palette = palette, RidgeHeight = 0.025f };
            }
        }

        string Signature() => $"{preset}{seed}{mapping}{resolution}";

        void Update()
        {
            if (Signature() != signature)
            {
                signature = Signature();
                settings = Preset(preset, seed);
                shape = new PlanetShape(settings);
                ClearCache();
            }

            if (!freezeLod && cam != null)
            {
                var p = cam.transform.position;
                lodCamera = new NVector3(p.x, p.y, p.z);
            }
            PlanetLod.Leaves(lodCamera, Radius, mapping, splitDistance, maxDepth, leaves);

            // Ask the workers for missing patches, nearest first by depth (the coarse ones are needed to fill gaps)
            int frame = Time.frameCount;
            int started = 0;
            int perFrame = Threads.Available ? 48 : 4; // on a single thread each patch comes out of this frame
            foreach (var key in leaves)
            {
                if (cache.TryGetValue(key, out var e)) { e.LastUsed = frame; continue; }
                if (pending.Contains(key) || started >= perFrame || pending.Count >= 96) continue;
                pending.Add(key);
                started++;
                int gen = generation;
                var s = shape;
                int res = resolution;
                var map = mapping;
                float sea = settings.HasOcean ? 0f : float.NegativeInfinity;
                Threads.Run(() =>
                {
                    var watch = Stopwatch.StartNew();
                    var patch = PlanetPatch.Build(key, res, s, Radius, map, sea);
                    patch.BuildMs = watch.Elapsed.TotalMilliseconds;
                    patch.Generation = gen;
                    finished.Enqueue(patch);
                    return patch;
                });
            }

            // Turn finished patches into meshes (a bounded number per frame keeps the frame time flat)
            for (int n = 0; n < 64 && finished.TryDequeue(out var done); n++)
            {
                if (done.Generation != generation) continue;
                pending.Remove(done.Key);
                cache[done.Key] = new Entry { Mesh = ToMesh(done), LastUsed = frame };
                buildMsTotal += done.BuildMs;
                built++;
            }

            // Forget patches nobody has drawn for a while
            if (cache.Count > 900)
            {
                var stale = new List<QuadKey>();
                foreach (var pair in cache)
                    if (frame - pair.Value.LastUsed > 120) stale.Add(pair.Key);
                foreach (var key in stale)
                {
                    Destroy(cache[key].Mesh);
                    cache.Remove(key);
                }
            }
        }

        // ------------------------------------------------------------------ meshes and colours

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();

        Mesh ToMesh(PlanetPatch patch)
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            var tint = tintDepth ? Color.HSVToRGB(patch.Key.Depth * 0.13f % 1f, 0.55f, 1f) : Color.white;
            for (int k = 0; k < patch.Vertices.Length; k++)
            {
                var p = patch.Vertices[k];
                var n = patch.Normals[k];
                vertices.Add(new Vector3(p.X, p.Y, p.Z));
                normals.Add(new Vector3(n.X, n.Y, n.Z));
                float flat = NVector3.Dot(n, NVector3.Normalize(p));
                colors.Add(Colour(patch.Heights[k], flat) * tint);
            }
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(patch.Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        Color Colour(float h, float flat)
        {
            switch (settings.Palette)
            {
                case Palette.Moon:
                {
                    // Dark plains low down, bright highlands and crater rims
                    var c = Color.Lerp(new Color(0.32f, 0.31f, 0.3f), new Color(0.72f, 0.7f, 0.67f), Mathf.InverseLerp(-0.015f, 0.012f, h));
                    return Color.Lerp(c * 0.8f, c, Mathf.InverseLerp(0.8f, 0.97f, flat));
                }
                case Palette.Alien:
                {
                    if (h < 0f) return Color.Lerp(new Color(0.08f, 0.3f, 0.28f), new Color(0.2f, 0.65f, 0.55f), Mathf.InverseLerp(-0.06f, 0f, h));
                    var c = Color.Lerp(new Color(0.55f, 0.35f, 0.6f), new Color(0.85f, 0.55f, 0.4f), Mathf.InverseLerp(0f, 0.06f, h));
                    return Color.Lerp(new Color(0.3f, 0.22f, 0.3f), c, Mathf.InverseLerp(0.75f, 0.95f, flat));
                }
                default:
                {
                    if (h < 0f) return Color.Lerp(new Color(0.03f, 0.1f, 0.3f), new Color(0.12f, 0.42f, 0.62f), Mathf.InverseLerp(-0.04f, 0f, h));
                    Color c;
                    if (h < 0.002f) c = new Color(0.84f, 0.78f, 0.58f);
                    else if (h < 0.025f) c = Color.Lerp(new Color(0.3f, 0.5f, 0.2f), new Color(0.2f, 0.38f, 0.17f), Mathf.InverseLerp(0.002f, 0.025f, h));
                    else c = Color.Lerp(new Color(0.42f, 0.38f, 0.32f), new Color(0.95f, 0.96f, 0.98f), Mathf.InverseLerp(0.04f, 0.06f, h));
                    return Color.Lerp(new Color(0.4f, 0.36f, 0.32f), c, Mathf.InverseLerp(0.6f, 0.85f, flat));
                }
            }
        }

        // ------------------------------------------------------------------ drawing

        void LateUpdate()
        {
            if (material == null) return;
            var parameters = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            drawn.Clear();
            foreach (var key in leaves)
            {
                // A missing patch is covered by its nearest built ancestor until it arrives
                var k = key;
                while (!cache.ContainsKey(k) && k.Depth > 0) k = new QuadKey(k.Face, k.Depth - 1, k.X / 2, k.Y / 2);
                if (!cache.TryGetValue(k, out var entry) || !drawn.Add(k)) continue;
                Graphics.RenderMesh(parameters, entry.Mesh, 0, Matrix4x4.identity);
            }
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Procedural Planets", "Cube sphere, noise layers, craters, quadtree LOD");

            PanelGUI.Header("Planet");
            preset = PanelGUI.Toolbar(preset, new[] { "Earth-like", "Moon", "Alien" });
            seed = PanelGUI.IntSlider("Seed", seed, 0, 99);
            if (settings != null)
                PanelGUI.Value("Craters", shape.Craters.Length.ToString());

            PanelGUI.Header("Sphere");
            PanelGUI.Muted("Cube to sphere mapping");
            mapping = PanelGUI.Toolbar(mapping, new[] { "Normalize", "Spherify" });
            PanelGUI.Value("Cell area, largest / smallest", $"{CubeSphere.AreaRatio(16, mapping):0.00}");
            resolution = PanelGUI.Toolbar(resolution == 8 ? 0 : resolution == 16 ? 1 : 2, new[] { "8²", "16²", "32²" }) switch
            {
                0 => 8, 1 => 16, _ => 32,
            };

            PanelGUI.Header("Level of detail");
            splitDistance = PanelGUI.Slider("Split distance", splitDistance, 1f, 8f, "0.0");
            maxDepth = PanelGUI.IntSlider("Deepest level", maxDepth, 2, 12);
            freezeLod = PanelGUI.Toggle("Freeze (fly out to see it)", freezeLod);
            bool newTint = PanelGUI.Toggle("Tint patches by level", tintDepth);
            if (newTint != tintDepth) { tintDepth = newTint; ClearCache(); }

            PanelGUI.Header("Statistics");
            int deepest = 0;
            foreach (var k in leaves) deepest = Mathf.Max(deepest, k.Depth);
            PanelGUI.Value("Patches drawn · deepest", $"{drawn.Count} · {deepest}");
            PanelGUI.Value("Triangles drawn", $"{drawn.Count * (resolution * resolution * 2 + resolution * 8):N0}");
            PanelGUI.Value("Cached · building", $"{cache.Count} · {pending.Count}");
            if (built > 0) PanelGUI.Value("Build time per patch", $"{buildMsTotal / built:0.00} ms (worker)");
            float altitude = cam != null ? cam.transform.position.magnitude - Radius : 0f;
            PanelGUI.Value("Camera altitude", $"{altitude * 6371f:N0} km (Earth scale)");
            PanelGUI.End();
        }
    }
}
