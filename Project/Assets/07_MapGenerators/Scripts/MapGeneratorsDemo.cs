// Miguel Rodríguez Gallego
using System;
using ProcGen.Shared;
using UnityEngine;

namespace ProcGen.MapGenerators
{
    /// <summary>
    ///     Three ways to make a map from rules instead of drawing it, on one grid:
    ///     <list type="bullet">
    ///         <item>Noise: every cell is a function of its coordinates (fractal Perlin noise cut into biomes)</item>
    ///         <item>Caves: a cellular automaton smooths random rock into caverns, one generation at a time</item>
    ///         <item>Wave function collapse: road tiles are fixed one by one, each choice ruling out what can't fit next
    ///               to it, until the whole map is a connected road network</item>
    ///     </list>
    /// </summary>
    [DemoScene("MG_MapGenerators")]
    public class MapGeneratorsDemo : MonoBehaviour
    {
        enum Mode { Noise, Caves, Wfc }

        static readonly string[] ModeNames = { "Noise", "Caves", "WFC" };

        const int MapWidth = 64, MapHeight = 40;
        const int TileWidth = 40, TileHeight = 25;

        Mode mode = Mode.Noise;
        int seed = 1;

        // Noise
        float[,] heights;
        Biome[,] biomes;
        float featureSize = 22f;
        int octaves = 4;
        float persistence = 0.5f;
        bool island = true, showHeight;

        // Caves
        CaveAutomaton caves;
        float caveFill = 0.46f, caveTimer;
        bool caveRunning = true;
        const int CaveTargetIterations = 6;
        const float CaveStepDelay = 0.45f;

        // Wave function collapse
        WaveFunctionCollapse wfc;
        bool wfcRunning = true, wfcAutoRestart = true;
        float wfcSpeed = 120f, wfcBudget, wfcFinishedTime = -1f;

        Camera cam;
        Camera2D view;
        ShapeBatch shapes;
        Vector2Int hovered = new Vector2Int(-1, -1);

        static readonly Color[] BiomeColours =
        {
            new Color32(46, 98, 168, 255),   // water
            new Color32(222, 204, 146, 255), // sand
            new Color32(112, 170, 84, 255),  // grass
            new Color32(52, 112, 66, 255),   // forest
            new Color32(132, 126, 122, 255), // mountain
        };
        static readonly Color RockColour = new Color32(54, 57, 70, 255);
        static readonly Color FloorColour = new Color32(186, 168, 132, 255);
        static readonly Color FloorEdgeColour = new Color32(150, 134, 104, 255);
        static readonly Color GroundColour = new Color32(66, 108, 72, 255);
        static readonly Color RoadColour = new Color32(214, 214, 220, 255);
        static readonly Color UndecidedColour = new Color32(30, 34, 48, 255);

        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            cam.backgroundColor = new Color32(17, 19, 27, 255);
            if (!cam.TryGetComponent(out view)) view = cam.gameObject.AddComponent<Camera2D>();

            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            if (int.TryParse(Arg("-mgMode"), out int m)) mode = (Mode)Mathf.Clamp(m, 0, 2);
            if (int.TryParse(Arg("-mgSeed"), out int s)) seed = s;
            Regenerate();
            if (int.TryParse(Arg("-mgSteps"), out int steps))
            {
                for (int i = 0; i < steps; i++)
                    if (mode == Mode.Wfc && wfc.Status == WfcStatus.Running) wfc.Step();
                    else if (mode == Mode.Caves) caves.Step();
                wfcRunning = caveRunning = false;
            }
        }

        void OnDestroy() => shapes?.Dispose();

        // ---------------------------------------------------------------- generation

        void Regenerate()
        {
            switch (mode)
            {
                case Mode.Noise: BuildNoise(); break;
                case Mode.Caves: RestartCaves(); break;
                case Mode.Wfc: RestartWfc(); break;
            }
            var (w, h) = GridSize();
            // Cells sit on integer coordinates, rows going down
            view.View = new Rect(-1.5f, -h - 0.5f, w + 2f, h + 2f);
        }

        void BuildNoise()
        {
            var noise = new NoiseTerrain(MapWidth, MapHeight, seed)
            {
                FeatureSize = featureSize,
                Octaves = octaves,
                Persistence = persistence,
                Island = island,
            };
            heights = noise.Heights(octaves);
            biomes = new Biome[MapWidth, MapHeight];
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
                biomes[x, y] = NoiseTerrain.BiomeAt(heights[x, y]);
        }

        void RestartCaves()
        {
            caves = new CaveAutomaton(MapWidth, MapHeight, seed) { Fill = caveFill };
            caves.Randomize();
            caveRunning = true;
            caveTimer = CaveStepDelay * 1.5f; // let the random start be seen first
        }

        void RestartWfc()
        {
            wfc = new WaveFunctionCollapse(TileWidth, TileHeight, seed);
            wfcBudget = 0f;
            wfcFinishedTime = -1f;
        }

        void NewSeed()
        {
            seed = UnityEngine.Random.Range(1, 100000);
            Regenerate();
        }

        (int width, int height) GridSize() => mode == Mode.Wfc ? (TileWidth, TileHeight) : (MapWidth, MapHeight);

        static Vector3 CellCentre(int x, int y) => new Vector3(x, -y);

        void Update()
        {
            UpdateHover();

            if (mode == Mode.Caves && caveRunning && caves != null)
            {
                caveTimer -= Time.deltaTime;
                if (caveTimer <= 0f)
                {
                    caves.Step();
                    caveTimer = CaveStepDelay;
                    if (caves.Iteration >= CaveTargetIterations) caveRunning = false;
                }
            }

            if (mode == Mode.Wfc && wfc != null)
            {
                if (wfcRunning && wfc.Status == WfcStatus.Running)
                {
                    wfcBudget += wfcSpeed * Time.deltaTime;
                    int steps = Mathf.Min((int)wfcBudget, 5000);
                    wfcBudget -= steps;
                    for (int i = 0; i < steps && wfc.Status == WfcStatus.Running; i++) wfc.Step();
                }

                if (wfc.Status != WfcStatus.Running)
                {
                    if (wfcFinishedTime < 0f) wfcFinishedTime = Time.time;
                    // A contradiction restarts at once; a finished map stays a moment so it can be seen
                    float wait = wfc.Status == WfcStatus.Contradiction ? 0.3f : 4f;
                    if (wfcRunning && wfcAutoRestart && Time.time - wfcFinishedTime > wait)
                    {
                        seed++;
                        RestartWfc();
                    }
                }
            }
            Draw();
        }

        void UpdateHover()
        {
            hovered = new Vector2Int(-1, -1);
            if (LabInput.MouseOverPanel) return;
            Vector3 world = cam.ScreenToWorldPoint(LabInput.MousePosition);
            int x = Mathf.FloorToInt(world.x + 0.5f), y = Mathf.FloorToInt(-world.y + 0.5f);
            var (width, height) = GridSize();
            if (x >= 0 && y >= 0 && x < width && y < height) hovered = new Vector2Int(x, y);
        }

        // ---------------------------------------------------------------- drawing

        void Quad(Vector3 c, float half, Color colour) => shapes.FillRect(new Rect(c.x - half, c.y - half, 2f * half, 2f * half), Lin(colour));

        void Draw()
        {
            shapes.Clear();
            switch (mode)
            {
                case Mode.Noise: DrawNoise(); break;
                case Mode.Caves: DrawCaves(); break;
                case Mode.Wfc: DrawWfc(); break;
            }
            if (hovered.x >= 0)
            {
                var c = CellCentre(hovered.x, hovered.y);
                shapes.Rect(new Rect(c.x - 0.5f, c.y - 0.5f, 1f, 1f), Lin(new Color(1f, 1f, 1f, 0.9f)), -0.01f);
            }
            shapes.Render();
        }

        void DrawNoise()
        {
            if (heights == null) return;
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
            {
                float h = heights[x, y];
                Color colour = showHeight ? new Color(h, h, h) : BiomeColours[(int)biomes[x, y]] * (0.82f + 0.36f * h);
                colour.a = 1f;
                Quad(CellCentre(x, y), 0.5f, colour);
            }
        }

        void DrawCaves()
        {
            if (caves == null) return;
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
                Quad(CellCentre(x, y), 0.5f, caves.IsRock(x, y) ? RockColour : caves.RockNeighbours(x, y) > 0 ? FloorEdgeColour : FloorColour);
        }

        void DrawWfc()
        {
            if (wfc == null) return;
            for (int x = 0; x < TileWidth; x++)
            for (int y = 0; y < TileHeight; y++)
            {
                var c = CellCentre(x, y);
                int tile = wfc.TileAt(x, y);
                if (tile < 0)
                {
                    // Undecided: the fewer options left, the brighter, so the front of the collapse glows
                    int count = wfc.OptionCount(x, y);
                    float certainty = count == 0 ? 1f : 1f - (count - 1) / (float)(WaveFunctionCollapse.TileCount - 1);
                    Quad(c, 0.47f, count == 0 ? new Color(0.8f, 0.2f, 0.25f) : Color.Lerp(UndecidedColour, new Color(0.25f, 0.42f, 0.55f), certainty * certainty));
                    continue;
                }
                Quad(c, 0.5f, GroundColour);
                DrawRoad(c, tile);
            }

            var (lx, ly) = wfc.LastObserved;
            if (lx >= 0 && wfc.Status == WfcStatus.Running) Quad(CellCentre(lx, ly), 0.5f, new Color(1f, 0.85f, 0.3f, 0.55f));
        }

        void DrawRoad(Vector3 c, int tile)
        {
            if (tile == 0) return;
            const float half = 0.17f;
            var road = Lin(RoadColour);
            void Span(float x0, float y0, float x1, float y1) => shapes.FillRect(new Rect(x0, y0, x1 - x0, y1 - y0), road, -0.001f);
            Span(c.x - half, c.y - half, c.x + half, c.y + half);
            if ((tile & WaveFunctionCollapse.North) != 0) Span(c.x - half, c.y, c.x + half, c.y + 0.5f);
            if ((tile & WaveFunctionCollapse.South) != 0) Span(c.x - half, c.y - 0.5f, c.x + half, c.y);
            if ((tile & WaveFunctionCollapse.East) != 0) Span(c.x, c.y - half, c.x + 0.5f, c.y + half);
            if ((tile & WaveFunctionCollapse.West) != 0) Span(c.x - 0.5f, c.y - half, c.x, c.y + half);
        }

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Map Generators", "Three ways to make a map from rules");
            PanelGUI.Header("Generator");
            int newMode = PanelGUI.Toolbar((int)mode, ModeNames);
            if (newMode != (int)mode)
            {
                mode = (Mode)newMode;
                Regenerate();
            }

            switch (mode)
            {
                case Mode.Noise: NoisePanel(); break;
                case Mode.Caves: CavesPanel(); break;
                case Mode.Wfc: WfcPanel(); break;
            }

            PanelGUI.Header("Under the cursor");
            PanelGUI.Text(HoverText());
            PanelGUI.End();
        }

        void NoisePanel()
        {
            PanelGUI.Muted("Every cell asks the noise function for a height at its coordinates and gets a biome from it. " +
                           "No cell looks at any other: the smooth shapes come from the noise itself.");
            PanelGUI.Header("Parameters");
            float newSize = Mathf.Round(PanelGUI.Slider("Feature size (cells)", featureSize, 6f, 48f, "0"));
            int newOctaves = PanelGUI.IntSlider("Octaves", octaves, 1, 7);
            float newPersistence = PanelGUI.Slider("Persistence", persistence, 0.2f, 0.8f);
            bool newIsland = PanelGUI.Toggle("Island: lower the edges", island);
            showHeight = PanelGUI.Toggle("Show the raw height instead of biomes", showHeight);
            if (!Mathf.Approximately(newSize, featureSize) || newOctaves != octaves || !Mathf.Approximately(newPersistence, persistence) || newIsland != island)
            {
                featureSize = newSize;
                octaves = newOctaves;
                persistence = newPersistence;
                island = newIsland;
                BuildNoise();
            }
            if (PanelGUI.Button("New seed")) NewSeed();

            PanelGUI.Header("Result");
            var shares = Biomes.Composition(biomes);
            Rect bar = PanelGUI.Reserve(14f);
            float x = bar.x;
            for (int i = 0; i < Biomes.Count; i++)
            {
                float w = bar.width * shares[i];
                GUI.color = BiomeColours[i];
                GUI.DrawTexture(new Rect(x, bar.y, w, bar.height), Texture2D.whiteTexture);
                x += w;
            }
            GUI.color = Color.white;
            for (int i = 0; i < Biomes.Count; i++) PanelGUI.Value(Biomes.Names[i], $"{shares[i]:P0}", Color.Lerp(BiomeColours[i], Color.white, 0.45f));
            PanelGUI.Muted("Octave 1 gives the continents; each extra octave adds detail twice as small and 'persistence' times as strong. Try 1 octave, then 7.");
        }

        void CavesPanel()
        {
            PanelGUI.Muted("Start from random rock. Each generation, a cell becomes rock if more than 4 of its 8 neighbours are rock " +
                           "and floor if fewer than 4. Noise melts into caverns in a few steps.");
            PanelGUI.Header("Parameters");
            float newFill = PanelGUI.Slider("Initial rock", caveFill, 0.3f, 0.6f, "0%");
            if (!Mathf.Approximately(newFill, caveFill))
            {
                caveFill = newFill;
                RestartCaves();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(caveRunning ? "Pause" : "Play"))
            {
                caveRunning = !caveRunning;
                if (caveRunning && caves.Iteration >= CaveTargetIterations) RestartCaves();
            }
            if (GUILayout.Button("Step"))
            {
                caveRunning = false;
                caves.Step();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Random start"))
            {
                caveRunning = false;
                caves.Fill = caveFill;
                caves.Randomize();
            }
            if (GUILayout.Button("New seed")) NewSeed();
            GUILayout.EndHorizontal();

            PanelGUI.Header("Result");
            PanelGUI.Value("Generation", caves.Iteration.ToString());
            PanelGUI.Value("Rock", $"{caves.RockShare():P0}");
            PanelGUI.Muted("Below ~40% rock the caves open into one big space; above ~52% they close into separate pockets. " +
                           "The darker floor marks cells that touch a wall.");
        }

        void WfcPanel()
        {
            PanelGUI.Muted("Each cell can be any of 16 road tiles. A road on a side must meet a road on the neighbour's side. " +
                           "Each step fixes the most certain cell and removes what no longer fits around it.");
            PanelGUI.Header("Speed");
            wfcSpeed = Mathf.Round(PanelGUI.LogSlider("Cells per second", wfcSpeed, 1f, 3000f, "0"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(wfcRunning ? "Pause" : "Play")) wfcRunning = !wfcRunning;
            if (GUILayout.Button("Step"))
            {
                wfcRunning = false;
                wfc.Step();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart")) RestartWfc();
            if (GUILayout.Button("New seed")) NewSeed();
            GUILayout.EndHorizontal();
            wfcAutoRestart = PanelGUI.Toggle("Start a new map when one is finished", wfcAutoRestart);

            PanelGUI.Header("Progress");
            int total = TileWidth * TileHeight;
            Rect bar = PanelGUI.Reserve(10f);
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.65f, 1f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * wfc.Decided / total, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            string status = wfc.Status switch
            {
                WfcStatus.Done => "Done: every road is connected",
                WfcStatus.Contradiction => "Contradiction: a cell ran out of tiles, starting over",
                _ => $"{wfc.Decided} / {total} cells decided",
            };
            PanelGUI.Text(status);
            PanelGUI.Value("Tile options ruled out", $"{wfc.Eliminations:N0}");
            PanelGUI.Muted("Brighter blue = fewer tiles left (lower entropy), so the next choice is always on the edge of what is " +
                           "already built. The yellow cell is the last one chosen.");
        }

        string HoverText()
        {
            if (hovered.x < 0) return "Point at a cell.";
            int x = hovered.x, y = hovered.y;
            switch (mode)
            {
                case Mode.Noise:
                    return $"({x}, {y})   height {heights[x, y]:F2}   ·   {Biomes.Names[(int)biomes[x, y]]}";
                case Mode.Caves:
                    return $"({x}, {y})   {(caves.IsRock(x, y) ? "rock" : "floor")}   ·   {caves.RockNeighbours(x, y)} rock neighbours";
                default:
                    int count = wfc.OptionCount(x, y);
                    return count == 1
                        ? $"({x}, {y})   decided: {TileName(wfc.TileAt(x, y))}"
                        : $"({x}, {y})   {count} tiles still possible   ·   entropy {wfc.Entropy(x, y):F2}";
            }
        }

        static string TileName(int tile) => WaveFunctionCollapse.BitCount(tile) switch
        {
            0 => "open ground",
            1 => "dead end",
            2 => tile == (WaveFunctionCollapse.North | WaveFunctionCollapse.South) || tile == (WaveFunctionCollapse.East | WaveFunctionCollapse.West) ? "straight road" : "corner",
            3 => "T junction",
            _ => "crossroads",
        };
    }
}
