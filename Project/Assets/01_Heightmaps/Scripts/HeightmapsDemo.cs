// Miguel Rodríguez Gallego
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using ProcGen.Shared;

namespace ProcGen.Heightmaps
{
    /// <summary> Fractal noise heightmaps: three noises, octaves, ridges, domain warping and island falloff </summary>
    [DemoScene("HM_Heightmaps")]
    public class HeightmapsDemo : MonoBehaviour
    {
        const int Size = 256;
        const float MapSize = 10f;

        enum View { Terrain, Grayscale, Compare }

        readonly HeightmapSettings settings = new HeightmapSettings();
        View view = View.Terrain;
        float seaLevel = 0f;
        float relief = 6f;
        bool scroll;

        readonly float[] heights = new float[Size * Size];
        readonly float[][] compareHeights = { new float[Size * Size], new float[Size * Size], new float[Size * Size] };
        TextureQuad map;
        readonly TextureQuad[] compareMaps = new TextureQuad[3];
        string signature;
        float minHeight, maxHeight;
        double generateMs;

        static readonly Color[] NoiseColors = { new Color32(240, 160, 80, 255), new Color32(96, 190, 235, 255), new Color32(150, 220, 120, 255) };
        static readonly string[] NoiseNames = { "Value", "Perlin", "Simplex" };
        readonly ChartSeries[] histogram =
        {
            new ChartSeries(NoiseColors[0], 64), new ChartSeries(NoiseColors[1], 64), new ChartSeries(NoiseColors[2], 64),
        };
        readonly ChartSeries profile = new ChartSeries(new Color32(220, 225, 235, 255), Size);

        ShapeBatch shapes;
        Camera2D camera2D;

        void Awake()
        {
            shapes = new ShapeBatch();
            map = new TextureQuad(Size, Size, new Rect(-0.5f * MapSize, -0.5f * MapSize, MapSize, MapSize));
            float w = MapSize / 3f * 0.95f;
            for (int k = 0; k < 3; k++)
                compareMaps[k] = new TextureQuad(Size, Size, new Rect(-0.5f * MapSize + k * MapSize / 3f, -0.5f * w, w, w));
            var cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                cam.backgroundColor = new Color32(10, 12, 18, 255);
                camera2D.View = new Rect(-0.5f * MapSize - 0.3f, -0.5f * MapSize - 0.3f, MapSize + 0.6f, MapSize + 0.6f);
            }
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            map?.Dispose();
            foreach (var m in compareMaps) m?.Dispose();
        }

        // ------------------------------------------------------------------ generation

        string Signature() =>
            $"{settings.Noise}{settings.Seed}{settings.Frequency}{settings.Octaves}{settings.Persistence}{settings.Lacunarity}" +
            $"{settings.Ridged}{settings.Warp}{settings.Island}{settings.IslandSize}{settings.OffsetX}{settings.OffsetY}{view}{seaLevel}{relief}";

        void Update()
        {
            if (LabInput.KeyDown(Key.N)) settings.Seed++;
            if (scroll) settings.OffsetX += Time.deltaTime * 0.05f;
            string s = Signature();
            if (s == signature) return;
            signature = s;
            Regenerate();
        }

        void Regenerate()
        {
            var watch = Stopwatch.StartNew();
            if (view == View.Compare)
            {
                var type = settings.Noise;
                for (int k = 0; k < 3; k++)
                {
                    settings.Noise = (NoiseType)k;
                    Heightmap.Generate(settings, compareHeights[k], Size, Size);
                    FillGrayscale(compareMaps[k], compareHeights[k]);
                    compareMaps[k].Upload();
                    FillHistogram(histogram[k], compareHeights[k]);
                }
                settings.Noise = type;
            }
            else
            {
                (minHeight, maxHeight) = Heightmap.Generate(settings, heights, Size, Size);
                if (view == View.Terrain) FillTerrain();
                else FillGrayscale(map, heights);
                map.Upload();
                for (int k = 0; k < 3; k++) histogram[k].Clear();
                FillHistogram(histogram[(int)settings.Noise], heights);
                profile.Clear();
                int row = Size / 2;
                for (int i = 0; i < Size; i++) profile.Add(i / (float)(Size - 1), heights[row * Size + i]);
            }
            generateMs = watch.Elapsed.TotalMilliseconds;
        }

        static void FillHistogram(ChartSeries series, float[] values)
        {
            const int bins = 40;
            var counts = new int[bins];
            foreach (float v in values) counts[Mathf.Clamp((int)((v + 1f) * 0.5f * bins), 0, bins - 1)]++;
            series.Clear();
            for (int b = 0; b < bins; b++) series.Add(-1f + (b + 0.5f) * 2f / bins, counts[b] / (float)values.Length);
        }

        static void FillGrayscale(TextureQuad quad, float[] values)
        {
            var pixels = quad.Pixels;
            for (int k = 0; k < values.Length; k++)
            {
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((values[k] * 0.5f + 0.5f) * 255f), 0, 255);
                pixels[k] = new Color32(g, g, g, 255);
            }
        }

        static readonly Color DeepWater = new Color32(18, 40, 90, 255);
        static readonly Color ShallowWater = new Color32(50, 110, 170, 255);
        static readonly Color Sand = new Color32(210, 196, 140, 255);
        static readonly Color Grass = new Color32(90, 150, 70, 255);
        static readonly Color Forest = new Color32(50, 100, 55, 255);
        static readonly Color Rock = new Color32(120, 110, 100, 255);
        static readonly Color Snow = new Color32(240, 242, 246, 255);

        Color TerrainColor(float h)
        {
            if (h < seaLevel) return Color.Lerp(DeepWater, ShallowWater, Mathf.InverseLerp(-1f, seaLevel, h));
            float t = Mathf.InverseLerp(seaLevel, 1f, h);
            if (t < 0.04f) return Sand;
            if (t < 0.3f) return Color.Lerp(Grass, Forest, Mathf.InverseLerp(0.04f, 0.3f, t));
            if (t < 0.55f) return Color.Lerp(Forest, Rock, Mathf.InverseLerp(0.3f, 0.55f, t));
            return Color.Lerp(Rock, Snow, Mathf.InverseLerp(0.55f, 0.75f, t));
        }

        /// <summary> Colour by height, then hillshade: light from the north-west on the slope of the land (water stays flat) </summary>
        void FillTerrain()
        {
            var pixels = map.Pixels;
            var light = new Vector3(-1f, 1f, 1.2f).normalized;
            float cell = 2f / Size;
            for (int j = 0; j < Size; j++)
            for (int i = 0; i < Size; i++)
            {
                int k = j * Size + i;
                float h = heights[k];
                var color = TerrainColor(h);
                if (h >= seaLevel)
                {
                    float hl = heights[j * Size + Mathf.Max(0, i - 1)], hr = heights[j * Size + Mathf.Min(Size - 1, i + 1)];
                    float hd = heights[Mathf.Max(0, j - 1) * Size + i], hu = heights[Mathf.Min(Size - 1, j + 1) * Size + i];
                    var normal = new Vector3(-(hr - hl) * relief / (2f * cell), -(hu - hd) * relief / (2f * cell), 1f).normalized;
                    float shade = Mathf.Clamp01(Vector3.Dot(normal, light) / light.z);
                    color *= Mathf.Lerp(0.45f, 1.1f, shade);
                }
                color.a = 1f;
                pixels[k] = color;
            }
        }

        // ------------------------------------------------------------------ drawing

        void LateUpdate()
        {
            shapes.Clear();
            if (view == View.Compare)
            {
                for (int k = 0; k < 3; k++)
                {
                    compareMaps[k].Render();
                    shapes.Rect(compareMaps[k].WorldRect, NoiseColors[k]);
                }
            }
            else
            {
                map.Render();
                shapes.Rect(map.WorldRect, new Color32(70, 80, 100, 255));
                // The row the profile chart shows
                shapes.Line(new Vector3(-0.5f * MapSize, 0f), new Vector3(0.5f * MapSize, 0f), new Color(1f, 1f, 1f, 0.35f));
            }
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Noise Heightmaps", "Fractal noise, ridges and domain warping");

            PanelGUI.Header("Noise");
            if (view != View.Compare) settings.Noise = PanelGUI.Toolbar(settings.Noise, NoiseNames);
            settings.Seed = PanelGUI.IntSlider("Seed", settings.Seed, 0, 999);
            if (PanelGUI.Button("New seed (N)")) settings.Seed++;
            settings.Frequency = PanelGUI.LogSlider("Frequency", settings.Frequency, 0.5f, 16f, "0.00");

            PanelGUI.Header("Fractal");
            settings.Octaves = PanelGUI.IntSlider("Octaves", settings.Octaves, 1, 10);
            settings.Persistence = PanelGUI.Slider("Persistence", settings.Persistence, 0.1f, 0.9f, "0.00");
            settings.Lacunarity = PanelGUI.Slider("Lacunarity", settings.Lacunarity, 1.2f, 3.5f, "0.00");
            settings.Ridged = PanelGUI.Toggle("Ridged (1 − |n|)", settings.Ridged);
            settings.Warp = PanelGUI.Slider("Domain warp", settings.Warp, 0f, 0.6f, "0.00");

            PanelGUI.Header("Shape");
            settings.Island = PanelGUI.Toggle("Island falloff", settings.Island);
            if (settings.Island) settings.IslandSize = PanelGUI.Slider("Island size", settings.IslandSize, 0.1f, 0.95f, "0.00");
            seaLevel = PanelGUI.Slider("Sea level", seaLevel, -1f, 0.8f, "0.00");
            relief = PanelGUI.LogSlider("Hillshade relief", relief, 0.5f, 40f, "0.0");
            scroll = PanelGUI.Toggle("Scroll the map", scroll);

            PanelGUI.Header("View");
            view = PanelGUI.Toolbar(view, new[] { "Terrain", "Grayscale", "Compare" });

            PanelGUI.Header("Statistics");
            PanelGUI.Value("Generation", $"{generateMs:0.0} ms for {(view == View.Compare ? 3 : 1)} × {Size}²");
            if (view != View.Compare)
            {
                PanelGUI.Value("Height range", $"{minHeight:0.00} … {maxHeight:0.00}");
                LineChart.Draw(PanelGUI.Reserve(70), new[] { profile }, -1f, 1f, "0.0", caption: "height along the middle row");
            }
            LineChart.Draw(PanelGUI.Reserve(80), histogram, 0f, float.NaN, "0.00", caption: "histogram of heights (−1 … 1)");

            PanelGUI.End();
        }
    }
}
