// Miguel Rodríguez Gallego
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using ProcGen.Heightmaps;
using ProcGen.Shared;

namespace ProcGen.Erosion
{
    /// <summary> Raindrops carve a noise heightmap: valleys, ridges and alluvial fans, with every gram accounted for </summary>
    [DemoScene("ER_Erosion")]
    public class ErosionDemo : MonoBehaviour
    {
        const int Size = 256;
        const float MapSize = 10f;

        enum View { Terrain, Change, Grayscale }

        readonly HeightmapSettings terrain = new HeightmapSettings { Frequency = 2.5f, Octaves = 7, Seed = 3 };
        float[] original, heights;
        HydraulicErosion erosion;
        View view = View.Terrain;
        int dropletsPerFrame = 2000;
        int targetDroplets = 150000;
        bool raining = true;
        float relief = 30f;
        string terrainSignature;
        double totalBefore, stepMs;

        TextureQuad map;
        ShapeBatch shapes;
        Camera2D camera2D;
        readonly ChartSeries erodedSeries = new ChartSeries(new Color32(235, 120, 90, 255), 400);
        readonly ChartSeries depositedSeries = new ChartSeries(new Color32(96, 190, 235, 255), 400);

        void Awake()
        {
            shapes = new ShapeBatch();
            map = new TextureQuad(Size, Size, new Rect(-0.5f * MapSize, -0.5f * MapSize, MapSize, MapSize));
            var cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                cam.backgroundColor = new Color32(10, 12, 18, 255);
                camera2D.View = new Rect(-0.5f * MapSize - 0.3f, -0.5f * MapSize - 0.3f, MapSize + 0.6f, MapSize + 0.6f);
            }
            original = new float[Size * Size];
            heights = new float[Size * Size];
            erosion = new HydraulicErosion(heights, Size, Size);
            Restart();
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            map?.Dispose();
        }

        string TerrainSignature() => $"{terrain.Seed}{terrain.Frequency}{terrain.Octaves}{terrain.Ridged}{terrain.Island}";

        /// <summary> New terrain from noise, heights in [0, 1], and the counters back to zero </summary>
        void Restart()
        {
            terrainSignature = TerrainSignature();
            Heightmap.Generate(terrain, original, Size, Size);
            for (int k = 0; k < original.Length; k++) original[k] = original[k] * 0.5f + 0.5f;
            System.Array.Copy(original, heights, original.Length);
            erosion.ResetCounters(terrain.Seed);
            totalBefore = erosion.TotalHeight();
            erodedSeries.Clear();
            depositedSeries.Clear();
            Redraw();
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.Space)) raining = !raining;
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) Restart();
            if (TerrainSignature() != terrainSignature) Restart();

            if (raining && erosion.Droplets < targetDroplets)
            {
                var watch = Stopwatch.StartNew();
                erosion.Run((int)Mathf.Min(dropletsPerFrame, targetDroplets - erosion.Droplets));
                stepMs = watch.Elapsed.TotalMilliseconds;
                erodedSeries.Add(erosion.Droplets / 1000f, (float)erosion.Eroded);
                depositedSeries.Add(erosion.Droplets / 1000f, (float)erosion.Deposited);
                Redraw();
            }
        }

        // ------------------------------------------------------------------ drawing

        View drawnView;

        void Redraw()
        {
            drawnView = view;
            var pixels = map.Pixels;
            switch (view)
            {
                case View.Terrain: FillTerrain(pixels); break;
                case View.Change: FillChange(pixels); break;
                default:
                    for (int k = 0; k < heights.Length; k++)
                    {
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(heights[k] * 255f), 0, 255);
                        pixels[k] = new Color32(g, g, g, 255);
                    }
                    break;
            }
            map.Upload();
        }

        static readonly Color Low = new Color32(196, 178, 128, 255);
        static readonly Color Mid = new Color32(96, 140, 72, 255);
        static readonly Color High = new Color32(122, 112, 102, 255);
        static readonly Color Peak = new Color32(236, 238, 242, 255);

        static readonly Color Sediment = new Color32(214, 190, 136, 255);
        static readonly Color Cut = new Color32(92, 84, 78, 255);

        /// <summary> Height colours and hillshade, tinted by what the rain changed: sandy sediment, dark rock where it cut </summary>
        void FillTerrain(Color32[] pixels)
        {
            float change = 0;
            for (int k = 0; k < heights.Length; k++) change = Mathf.Max(change, Mathf.Abs(heights[k] - original[k]));
            change = change > 0 ? 1f / (change * 0.5f) : 0f;
            var light = new Vector3(-1f, 1f, 1.2f).normalized;
            float cell = 1f / Size;
            for (int j = 0; j < Size; j++)
            for (int i = 0; i < Size; i++)
            {
                int k = j * Size + i;
                float h = heights[k];
                // Steep ground shows rock whatever its height: that is where the water has cut
                float hl = heights[j * Size + Mathf.Max(0, i - 1)], hr = heights[j * Size + Mathf.Min(Size - 1, i + 1)];
                float hd = heights[Mathf.Max(0, j - 1) * Size + i], hu = heights[Mathf.Min(Size - 1, j + 1) * Size + i];
                var normal = new Vector3(-(hr - hl) * relief / (2f * cell * Size), -(hu - hd) * relief / (2f * cell * Size), 1f).normalized;
                Color color = h < 0.45f ? Color.Lerp(Low, Mid, Mathf.InverseLerp(0.2f, 0.45f, h))
                            : h < 0.7f ? Color.Lerp(Mid, High, Mathf.InverseLerp(0.45f, 0.7f, h))
                            : Color.Lerp(High, Peak, Mathf.InverseLerp(0.7f, 0.85f, h));
                color = Color.Lerp(color, High, Mathf.InverseLerp(0.85f, 0.55f, normal.z));
                float d = (h - original[k]) * change;
                color = d > 0 ? Color.Lerp(color, Sediment, Mathf.Clamp01(d) * 0.6f) : Color.Lerp(color, Cut, Mathf.Clamp01(-d) * 0.7f);
                float shade = Mathf.Clamp01(Vector3.Dot(normal, light) / light.z);
                color *= Mathf.Lerp(0.4f, 1.1f, shade);
                color.a = 1f;
                pixels[k] = color;
            }
        }

        /// <summary> Red where the ground was lowered, blue where sediment settled, over a grey hillshade </summary>
        void FillChange(Color32[] pixels)
        {
            float scale = 0;
            for (int k = 0; k < heights.Length; k++) scale = Mathf.Max(scale, Mathf.Abs(heights[k] - original[k]));
            scale = scale > 0 ? 1f / (scale * 0.4f) : 0f;
            for (int k = 0; k < heights.Length; k++)
            {
                float d = (heights[k] - original[k]) * scale;
                float g = 30 + 70 * heights[k];
                Color baseColor = new Color32((byte)g, (byte)g, (byte)(g + 6), 255);
                pixels[k] = d < 0 ? Color.Lerp(baseColor, new Color32(240, 90, 70, 255), Mathf.Clamp01(-d))
                                  : Color.Lerp(baseColor, new Color32(80, 170, 245, 255), Mathf.Clamp01(d));
            }
        }

        void LateUpdate()
        {
            if (view != drawnView) Redraw();
            map.Render();
            shapes.Clear();
            shapes.Rect(map.WorldRect, new Color32(70, 80, 100, 255));
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            var s = erosion.Settings;
            PanelGUI.Begin();
            PanelGUI.Title("Hydraulic Erosion", "Raindrops that carry sediment");

            PanelGUI.Header("Terrain");
            terrain.Seed = PanelGUI.IntSlider("Seed", terrain.Seed, 0, 99);
            terrain.Frequency = PanelGUI.Slider("Frequency", terrain.Frequency, 1f, 6f, "0.0");
            terrain.Ridged = PanelGUI.Toggle("Ridged noise", terrain.Ridged);

            PanelGUI.Header("Rain");
            dropletsPerFrame = PanelGUI.IntSlider("Droplets per frame", dropletsPerFrame, 100, 10000);
            targetDroplets = PanelGUI.IntSlider("Total droplets", targetDroplets, 10000, 500000);
            raining = PanelGUI.Toggle("Raining (Space)", raining);

            PanelGUI.Header("Droplet");
            s.Inertia = PanelGUI.Slider("Inertia", s.Inertia, 0f, 0.5f, "0.00");
            s.Capacity = PanelGUI.Slider("Sediment capacity", s.Capacity, 0.5f, 12f, "0.0");
            s.ErodeSpeed = PanelGUI.Slider("Erode speed", s.ErodeSpeed, 0.01f, 1f, "0.00");
            s.DepositSpeed = PanelGUI.Slider("Deposit speed", s.DepositSpeed, 0.01f, 1f, "0.00");
            s.Evaporation = PanelGUI.Slider("Evaporation", s.Evaporation, 0.001f, 0.1f, "0.000");
            s.Radius = PanelGUI.IntSlider("Erosion radius (cells)", s.Radius, 0, 6);

            PanelGUI.Header("View");
            view = PanelGUI.Toolbar(view, new[] { "Terrain", "Change", "Grayscale" });

            PanelGUI.Header("Accounting");
            PanelGUI.Value("Droplets", erosion.Droplets.ToString("N0"));
            PanelGUI.Value("Eroded · deposited", $"{erosion.Eroded:0.0} · {erosion.Deposited:0.0}");
            PanelGUI.Value("Carried off the map", $"{erosion.LostOffMap:0.00}");
            double balance = totalBefore - erosion.TotalHeight() - erosion.LostOffMap;
            PanelGUI.Value("Unaccounted", $"{balance:0.0000}");
            PanelGUI.Value("Rain step", $"{stepMs:0.0} ms");
            LineChart.Draw(PanelGUI.Reserve(60), new[] { erodedSeries, depositedSeries }, 0f, float.NaN, "0", caption: "eroded (red) and deposited (blue), thousands of droplets");

            if (PanelGUI.Button("Restart (R)")) Restart();
            PanelGUI.End();
        }
    }
}
