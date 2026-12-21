// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using ProcGen.Isosurfaces;
using ProcGen.Shared;
using NVector3 = System.Numerics.Vector3;

namespace ProcGen.Terraforming
{
    /// <summary> Raise and dig a noisy planet with the mouse; the GPU remeshes it with marching cubes every stroke </summary>
    [DemoScene("TF_Terraforming")]
    public class TerraformingDemo : MonoBehaviour
    {
        const int GpuCells = 128, CpuCells = 64;
        const float BaseRadius = 0.6f;

        TerrainVolume volume;
        GpuTerrain gpu; // null where there are no compute shaders
        CpuTerrain cpu; // the stand-in there, on a coarser volume
        Material material;
        ShapeBatch shapes;
        OrbitCamera orbit;
        Camera cam;

        int seed = 4;
        float noiseStrength = 0.14f, frequency = 2.2f;
        float brushRadius = 0.12f, brushStrength = 0.6f;
        string planetSignature;
        bool dirty = true, hasHit;
        Vector3 hitPoint, hitNormal;
        int strokes;
        double cpuMs = -1, gpuMs = -1;
        int cpuTriangles;
        bool timedOnce;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                cam.orthographic = false;
                cam.backgroundColor = new Color32(8, 10, 16, 255);
                cam.nearClipPlane = 0.01f;
                orbit.Distance = 2.0f;
                orbit.Pitch = 20f;
                orbit.Yaw = 30f;
                orbit.MinDistance = 0.8f;
                orbit.MaxDistance = 8f;
            }
            // -cpuTerrain runs the fallback on a machine that does have compute shaders
            if (GpuTerrain.Supported && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cpuTerrain") < 0)
            {
                volume = new TerrainVolume(GpuCells);
                gpu = new GpuTerrain(volume);
                var shader = Shader.Find("Hidden/ProcGen/TerraformSurface");
                if (shader != null)
                {
                    material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    material.SetFloat("_BaseRadius", BaseRadius);
                }
            }
            else
            {
                volume = new TerrainVolume(CpuCells);
                cpu = new CpuTerrain(volume, BaseRadius);
            }
            Generate();
            ExampleStrokes();
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            gpu?.Dispose();
            cpu?.Dispose();
            if (material != null) Destroy(material);
        }

        string Signature() => $"{seed}{noiseStrength}{frequency}";

        void Generate()
        {
            planetSignature = Signature();
            volume.GeneratePlanet(seed, BaseRadius, noiseStrength, frequency);
            gpu?.Upload();
            strokes = 0;
            cpuMs = gpuMs = -1;
            dirty = true;
        }

        /// <summary> A crater and a ridge, so the planet shows what the brush does before anyone touches it </summary>
        void ExampleStrokes()
        {
            var crater = new Vector3(0.25f, 0.42f, -0.4f).normalized * BaseRadius;
            for (int s = 0; s < 14; s++) Stroke(crater, 0.16f, -0.05f);
            for (int s = 0; s < 40; s++)
            {
                float a = s / 39f;
                var p = Quaternion.AngleAxis(-45f + 55f * a, Vector3.up) * new Vector3(0f, -0.1f, -1f).normalized * BaseRadius;
                Stroke(p, 0.11f, 0.03f);
            }
        }

        void Stroke(Vector3 center, float radius, float amount)
        {
            volume.Brush(new NVector3(center.x, center.y, center.z), radius, amount);
            gpu?.Brush(center, radius, amount);
            strokes++;
            dirty = true;
        }

        void Update()
        {
            // One GPU vs CPU timing a second in, so the numbers are on screen without a click
            if (gpu != null && !timedOnce && Time.timeSinceLevelLoad > 1f) { timedOnce = true; Compare(); }
            if (Signature() != planetSignature) Generate();
            if (LabInput.KeyDown(Key.R) && !LabInput.Shift) Generate();
            if (LabInput.KeyDown(Key.LeftBracket)) brushRadius = Mathf.Max(0.03f, brushRadius / 1.25f);
            if (LabInput.KeyDown(Key.RightBracket)) brushRadius = Mathf.Min(0.4f, brushRadius * 1.25f);

            hasHit = false;
            if (cam != null && !LabInput.MouseOverPanel)
            {
                var ray = cam.ScreenPointToRay(LabInput.MousePosition);
                if (volume.Raycast(new NVector3(ray.origin.x, ray.origin.y, ray.origin.z),
                                   new NVector3(ray.direction.x, ray.direction.y, ray.direction.z), out var hit))
                {
                    hasHit = true;
                    hitPoint = new Vector3(hit.X, hit.Y, hit.Z);
                    var n = volume.Normal(hit);
                    hitNormal = new Vector3(n.X, n.Y, n.Z);
                    if (LabInput.LeftHeld)
                        Stroke(hitPoint, brushRadius, (LabInput.Shift ? -1f : 1f) * brushStrength * Time.deltaTime);
                }
            }

            if (dirty)
            {
                gpu?.March();
                cpu?.March();
                dirty = false;
            }
        }

        /// <summary> Times one full remesh on each side: the GPU (dispatch plus a blocking read) and demo 03's CPU code </summary>
        void Compare()
        {
            var watch = Stopwatch.StartNew();
            gpu.March(false);
            int gpuTriangles = gpu.ReadTriangleCount();
            gpuMs = watch.Elapsed.TotalMilliseconds;

            var mesh = new IsoMesh();
            watch.Restart();
            MarchingCubes.Polygonise(volume.Field, 0f, true, mesh);
            cpuMs = watch.Elapsed.TotalMilliseconds;
            cpuTriangles = mesh.TriangleCount;
            UnityEngine.Debug.Log($"[Terraforming] GPU {gpuMs:0.0} ms {gpuTriangles} triangles, CPU {cpuMs:0.0} ms {cpuTriangles} triangles");
        }

        readonly List<Vector3> ring = new List<Vector3>(48);

        void LateUpdate()
        {
            if (gpu != null && material != null) gpu.Draw(material);
            cpu?.Draw();

            shapes.Clear();
            if (hasHit)
            {
                // The brush as a ring lying on the ground
                var tangent = Vector3.Cross(hitNormal, Mathf.Abs(hitNormal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var bitangent = Vector3.Cross(hitNormal, tangent);
                ring.Clear();
                for (int s = 0; s < 48; s++)
                {
                    float a = s / 48f * Mathf.PI * 2f;
                    ring.Add(hitPoint + (tangent * Mathf.Cos(a) + bitangent * Mathf.Sin(a)) * brushRadius + hitNormal * 0.004f);
                }
                shapes.Polyline(ring, LabInput.Shift ? new Color(1f, 0.55f, 0.4f) : new Color(0.55f, 0.85f, 1f), true);
            }
            shapes.Render();
        }

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Terraforming", gpu != null ? "Editable density, GPU marching cubes" : "Editable density, marching cubes on the CPU");
            if (gpu == null)
                PanelGUI.Text("No compute shaders here, so the mesh is rebuilt on the CPU at half the resolution.");

            PanelGUI.Header("Planet");
            seed = PanelGUI.IntSlider("Seed", seed, 0, 99);
            noiseStrength = PanelGUI.Slider("Noise strength", noiseStrength, 0f, 0.3f, "0.00");
            frequency = PanelGUI.Slider("Noise frequency", frequency, 0.5f, 5f, "0.0");
            if (PanelGUI.Button("Regenerate (R)")) Generate();

            PanelGUI.Header("Brush");
            brushRadius = PanelGUI.Slider("Radius ([ ])", brushRadius, 0.03f, 0.4f, "0.00");
            brushStrength = PanelGUI.Slider("Strength per second", brushStrength, 0.05f, 2f, "0.00");
            if (PanelGUI.Button("Example strokes")) ExampleStrokes();

            PanelGUI.Header("Mesh");
            PanelGUI.Value("Volume", $"{volume.Cells}³ cells ({volume.Field.Values.Length * 4 / 1048576f:0.0} MB)");
            PanelGUI.Value("Triangles", gpu != null ? $"{gpu.TriangleCount:N0} of {gpu.Capacity:N0}" : $"{cpu.TriangleCount:N0}");
            PanelGUI.Value("Strokes · remeshes", $"{strokes:N0} · {(gpu?.Meshings ?? cpu.Meshings):N0}");
            if (gpu != null && PanelGUI.Button("Time one remesh: GPU vs CPU")) Compare();
            if (gpuMs >= 0)
            {
                PanelGUI.Value("GPU (with read back)", $"{gpuMs:0.0} ms");
                PanelGUI.Value("CPU, demo 03 code", $"{cpuMs:0} ms · {cpuTriangles:N0} tris");
            }
            PanelGUI.End();
        }
    }
}
