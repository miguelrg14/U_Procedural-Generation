// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using ProcGen.Shared;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace ProcGen.Isosurfaces
{
    /// <summary> Marching squares on a paintable 2D field, then marching cubes on four 3D fields, with mesh checks </summary>
    [DemoScene("IS_Isosurfaces")]
    public class IsosurfacesDemo : MonoBehaviour
    {
        enum Mode { Squares2D, Cubes3D }
        enum Field3 { Metaballs, Gyroid, Caves, Sphere }

        Mode mode = Mode.Cubes3D;

        // ---- 2D
        const int GridX = 48, GridY = 32;
        readonly float[] values2 = new float[GridX * GridY];
        readonly List<(NVector2 a, NVector2 b)> segments = new List<(NVector2, NVector2)>();
        readonly List<NVector2[]> fills = new List<NVector2[]>();
        SaddleRule saddle = SaddleRule.Average;
        bool interpolate2 = true, showSamples = true, showFill = true, animate2 = true;
        float brush = 3f, iso2;
        float time2;

        // ---- 3D
        Field3 field3 = Field3.Gyroid;
        int resolution = 48;
        float iso3, gyroidThickness = 0.35f, caveStrength = 0.8f;
        bool interpolate3 = true, seal = true, animate3 = true;
        ScalarField3 volume;
        readonly IsoMesh isoMesh = new IsoMesh();
        Mesh mesh;
        Material material;
        MeshTopology topology;
        double area, enclosed, fieldMs, marchMs;
        float time3;
        readonly Noise3D noise = new Noise3D(7);
        string builtSignature;

        ShapeBatch shapes;
        Camera2D camera2D;
        OrbitCamera orbit;
        Camera cam;

        static readonly Color Inside = new Color32(255, 196, 92, 255);
        static readonly Color Outside = new Color32(70, 82, 104, 255);
        static readonly Color ContourColor = new Color32(120, 210, 255, 255);
        static readonly Color FillColor = new Color32(58, 92, 128, 255);

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                cam.backgroundColor = new Color32(10, 12, 18, 255);
                camera2D.View = new Rect(-1f, -1f, GridX + 1f, GridY + 1f);
                orbit.Distance = 4.2f;
                orbit.Pitch = 24f;
                orbit.Yaw = 35f;
                orbit.MinDistance = 1f;
                orbit.MaxDistance = 20f;
            }
            var shader = Shader.Find("Hidden/ProcGen/Lit");
            if (shader != null) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mesh = new Mesh { indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            // -isoMode 2d opens the marching squares view (used for screenshots)
            var args = System.Environment.GetCommandLineArgs();
            for (int a = 0; a + 1 < args.Length; a++)
                if (args[a] == "-isoMode" && args[a + 1] == "2d") mode = Mode.Squares2D;
            ApplyMode();
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        void ApplyMode()
        {
            if (cam == null) return;
            camera2D.enabled = mode == Mode.Squares2D;
            orbit.enabled = mode == Mode.Cubes3D;
            cam.orthographic = mode == Mode.Squares2D;
            builtSignature = null;
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.Tab)) { mode = mode == Mode.Squares2D ? Mode.Cubes3D : Mode.Squares2D; ApplyMode(); }
            if (mode == Mode.Squares2D) Update2D();
            else Update3D();
        }

        // ------------------------------------------------------------------ 2D

        void Update2D()
        {
            if (LabInput.KeyDown(Key.C)) { time2 = 0; animate2 = false; System.Array.Clear(painted, 0, painted.Length); }
            if (animate2) time2 += Time.deltaTime;

            // Paint with the left button, erase with Shift
            if (LabInput.LeftHeld && !LabInput.MouseOverPanel && cam != null)
            {
                Vector3 world = cam.ScreenToWorldPoint(LabInput.MousePosition);
                float sign = LabInput.Shift ? -1f : 1f;
                for (int j = 0; j < GridY; j++)
                for (int i = 0; i < GridX; i++)
                {
                    float d2 = (i - world.x) * (i - world.x) + (j - world.y) * (j - world.y);
                    painted[j * GridX + i] += sign * 3f * Time.deltaTime * Mathf.Exp(-d2 / (brush * brush));
                }
            }

            // Three drifting metaballs plus what was painted
            for (int j = 0; j < GridY; j++)
            for (int i = 0; i < GridX; i++)
            {
                float v = -1f;
                for (int b = 0; b < 3; b++)
                {
                    float cx = GridX * (0.5f + 0.3f * Mathf.Sin(time2 * (0.31f + 0.17f * b) + b * 2.1f));
                    float cy = GridY * (0.5f + 0.3f * Mathf.Cos(time2 * (0.23f + 0.11f * b) + b * 1.3f));
                    float r = 4.5f + b;
                    float d2 = (i - cx) * (i - cx) + (j - cy) * (j - cy);
                    v += r * r / (d2 + 1e-3f);
                }
                values2[j * GridX + i] = Mathf.Clamp(v, -1f, 4f) + painted[j * GridX + i];
            }

            segments.Clear();
            fills.Clear();
            MarchingSquares.Contour(values2, GridX, GridY, iso2, interpolate2, saddle, segments, showFill ? fills : null);
        }

        readonly float[] painted = new float[GridX * GridY];

        // ------------------------------------------------------------------ 3D

        string Signature() => $"{field3}{resolution}{iso3}{interpolate3}{seal}{gyroidThickness}{caveStrength}";

        void Update3D()
        {
            if (animate3 && (field3 == Field3.Metaballs || field3 == Field3.Caves)) time3 += Time.deltaTime;
            string signature = Signature() + (animate3 ? time3.ToString() : "");
            if (signature == builtSignature) return;
            builtSignature = signature;
            Build3D();
        }

        void Build3D()
        {
            int n = resolution + 1;
            if (volume == null || volume.NX != n)
                volume = new ScalarField3(n, n, n) { Origin = new NVector3(-1f), Spacing = 2f / resolution };

            var watch = Stopwatch.StartNew();
            float t = time3;
            switch (field3)
            {
                case Field3.Metaballs:
                {
                    var balls = new NVector4[5];
                    for (int b = 0; b < balls.Length; b++)
                        balls[b] = new NVector4(
                            0.5f * Mathf.Sin(t * (0.5f + 0.13f * b) + b * 1.7f),
                            0.5f * Mathf.Sin(t * (0.37f + 0.11f * b) + b * 2.9f),
                            0.5f * Mathf.Cos(t * (0.43f + 0.07f * b) + b * 0.8f),
                            0.22f + 0.04f * b);
                    volume.Fill(p => Fields.Metaballs(p, balls));
                    break;
                }
                case Field3.Gyroid:
                    volume.Fill(p => Fields.Gyroid(p, 6f, gyroidThickness));
                    break;
                case Field3.Caves:
                {
                    var drift = new NVector3(0f, 0f, t * 0.15f);
                    volume.Fill(p => Fields.Caves(noise, p + drift, 1.6f, caveStrength));
                    break;
                }
                default:
                    volume.Fill(p => Fields.Sphere(p, NVector3.Zero, 0.75f));
                    break;
            }
            if (seal) volume.SealBorder(iso3 - 1f);
            fieldMs = watch.Elapsed.TotalMilliseconds;

            watch.Restart();
            MarchingCubes.Polygonise(volume, iso3, interpolate3, isoMesh);
            marchMs = watch.Elapsed.TotalMilliseconds;

            topology = new MeshTopology(isoMesh);
            (area, enclosed) = MarchingCubes.Measure(isoMesh);
            Upload();
        }

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();

        void Upload()
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            var low = new Color(0.32f, 0.5f, 0.78f);
            var high = new Color(0.95f, 0.78f, 0.42f);
            for (int k = 0; k < isoMesh.Vertices.Count; k++)
            {
                var p = isoMesh.Vertices[k];
                var nrm = isoMesh.Normals[k];
                vertices.Add(new Vector3(p.X, p.Y, p.Z));
                normals.Add(new Vector3(nrm.X, nrm.Y, nrm.Z));
                colors.Add(Color.Lerp(low, high, Mathf.InverseLerp(-1f, 1f, p.Y)));
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(isoMesh.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
        }

        // ------------------------------------------------------------------ drawing

        void LateUpdate()
        {
            shapes.Clear();
            if (mode == Mode.Squares2D) Draw2D();
            else Draw3D();
            shapes.Render();
        }

        void Draw2D()
        {
            shapes.Rect(new Rect(0, 0, GridX - 1, GridY - 1), new Color32(60, 70, 90, 255));
            var poly = new List<Vector3>(8);
            foreach (var fill in fills)
            {
                poly.Clear();
                foreach (var p in fill) poly.Add(new Vector3(p.X, p.Y, 0.1f));
                shapes.ConvexPolygon(poly, FillColor);
            }
            if (showSamples)
            {
                var grid = new Color32(36, 42, 56, 255);
                for (int i = 0; i < GridX; i++) shapes.Line(new Vector3(i, 0, 0.05f), new Vector3(i, GridY - 1, 0.05f), grid);
                for (int j = 0; j < GridY; j++) shapes.Line(new Vector3(0, j, 0.05f), new Vector3(GridX - 1, j, 0.05f), grid);
                for (int j = 0; j < GridY; j++)
                for (int i = 0; i < GridX; i++)
                    shapes.Disc(new Vector3(i, j, 0f), 0.09f, values2[j * GridX + i] > iso2 ? Inside : Outside, 8);
            }
            foreach (var (a, b) in segments)
                shapes.ThickLine(new Vector3(a.X, a.Y, -0.05f), new Vector3(b.X, b.Y, -0.05f), 0.12f, ContourColor);
        }

        void Draw3D()
        {
            // The sampling box
            var c = new Color32(60, 70, 90, 255);
            for (int e = 0; e < 12; e++)
            {
                var a = MarchingCubesTable.Corners[MarchingCubesTable.EdgeCorners[e, 0]] * 2f - NVector3.One;
                var b = MarchingCubesTable.Corners[MarchingCubesTable.EdgeCorners[e, 1]] * 2f - NVector3.One;
                shapes.Line(new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z), c);
            }
            if (material != null && isoMesh.Triangles.Count > 0)
            {
                var parameters = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
                Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
            }
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Isosurfaces", "Marching squares and marching cubes");
            var newMode = PanelGUI.Toolbar(mode, new[] { "2D squares", "3D cubes" });
            if (newMode != mode) { mode = newMode; ApplyMode(); }

            if (mode == Mode.Squares2D) Panel2D();
            else Panel3D();
            PanelGUI.End();
        }

        void Panel2D()
        {
            PanelGUI.Header("Field");
            animate2 = PanelGUI.Toggle("Drift the metaballs", animate2);
            brush = PanelGUI.Slider("Brush radius", brush, 1f, 8f, "0.0");
            iso2 = PanelGUI.Slider("Iso level", iso2, -0.8f, 2f, "0.00");
            if (PanelGUI.Button("Clear painting (C)")) System.Array.Clear(painted, 0, painted.Length);

            PanelGUI.Header("Contour");
            interpolate2 = PanelGUI.Toggle("Interpolate along edges", interpolate2);
            PanelGUI.Muted("Saddle cells");
            saddle = PanelGUI.Toolbar(saddle, new[] { "Separate", "Join", "Average" });
            showFill = PanelGUI.Toggle("Fill the inside", showFill);
            showSamples = PanelGUI.Toggle("Show samples", showSamples);

            PanelGUI.Header("Measures");
            float length = 0;
            foreach (var (a, b) in segments) length += (b - a).Length();
            float filled = 0;
            foreach (var f in fills) filled += MarchingSquares.Area(f);
            PanelGUI.Value("Segments", segments.Count.ToString());
            PanelGUI.Value("Contour length", $"{length:0.0} cells");
            if (showFill) PanelGUI.Value("Inside area", $"{filled:0.0} cells²");
        }

        void Panel3D()
        {
            PanelGUI.Header("Field");
            field3 = PanelGUI.Toolbar(field3, new[] { "Metaballs", "Gyroid", "Caves", "Sphere" });
            if (field3 == Field3.Metaballs || field3 == Field3.Caves) animate3 = PanelGUI.Toggle("Animate", animate3);
            if (field3 == Field3.Gyroid) gyroidThickness = PanelGUI.Slider("Sheet thickness", gyroidThickness, 0.05f, 1.2f, "0.00");
            if (field3 == Field3.Caves) caveStrength = PanelGUI.Slider("Noise strength", caveStrength, 0f, 2f, "0.00");
            iso3 = PanelGUI.Slider("Iso level", iso3, -0.5f, 0.5f, "0.00");

            PanelGUI.Header("Marching cubes");
            resolution = PanelGUI.IntSlider("Cells per side", resolution, 8, 96);
            interpolate3 = PanelGUI.Toggle("Interpolate along edges", interpolate3);
            seal = PanelGUI.Toggle("Close the surface at the box", seal);

            PanelGUI.Header("Mesh");
            PanelGUI.Value("Vertices · triangles", $"{isoMesh.Vertices.Count:N0} · {isoMesh.TriangleCount:N0}");
            PanelGUI.Value("Field · march", $"{fieldMs:0.0} · {marchMs:0.0} ms");
            PanelGUI.Value("Open edges", topology.BoundaryEdges.ToString("N0"),
                           topology.BoundaryEdges == 0 ? (Color?)null : new Color(1f, 0.75f, 0.4f));
            PanelGUI.Value("Wrongly wound edges", topology.FlippedEdges.ToString(),
                           topology.FlippedEdges == 0 ? (Color?)null : new Color(1f, 0.4f, 0.4f));
            PanelGUI.Value("Euler V − E + F", topology.Closed ? topology.Euler.ToString() : "open");
            PanelGUI.Value("Area · volume", topology.Closed ? $"{area:0.000} · {enclosed:0.000}" : $"{area:0.000} · —");
            if (field3 == Field3.Sphere)
                PanelGUI.Muted($"exact: {4 * Mathf.PI * 0.5625f:0.000} · {4f / 3f * Mathf.PI * 0.421875f:0.000}");
        }
    }
}
