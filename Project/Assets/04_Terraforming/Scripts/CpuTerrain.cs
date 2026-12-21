// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ProcGen.Isosurfaces;
using ProcGen.Shared;

namespace ProcGen.Terraforming
{
    /// <summary>
    ///     The ground where there are no compute shaders, such as a WebGL build: demo 03's marching cubes on the CPU
    ///     volume, drawn as an ordinary mesh with the same colours the GPU surface shader paints
    /// </summary>
    public sealed class CpuTerrain : IDisposable
    {
        readonly TerrainVolume volume;
        readonly float baseRadius;
        readonly IsoMesh iso = new IsoMesh();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly Mesh mesh;
        readonly Material material;

        public int TriangleCount => iso.TriangleCount;
        public int Meshings { get; private set; }

        public CpuTerrain(TerrainVolume volume, float baseRadius)
        {
            this.volume = volume;
            this.baseRadius = baseRadius;
            mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            var shader = Shader.Find("Hidden/ProcGen/Lit");
            if (shader == null) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetVector("_LightDirection", new Vector4(0.5f, 0.7f, -0.5f, 0f));
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
            if (material != null) UnityEngine.Object.Destroy(material);
        }

        public void March()
        {
            iso.Clear();
            MarchingCubes.Polygonise(volume.Field, 0f, true, iso);
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            for (int v = 0; v < iso.Vertices.Count; v++)
            {
                var p = new Vector3(iso.Vertices[v].X, iso.Vertices[v].Y, iso.Vertices[v].Z);
                var n = new Vector3(iso.Normals[v].X, iso.Normals[v].Y, iso.Normals[v].Z);
                vertices.Add(p);
                normals.Add(n);
                colors.Add(Colour(p.magnitude - baseRadius, Mathf.Clamp01(Vector3.Dot(n, p.normalized))));
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(iso.Triangles, 0);
            mesh.RecalculateBounds();
            Meshings++;
        }

        public void Draw()
        {
            if (material == null) return;
            var parameters = new RenderParams(material) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 4f) };
            Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
        }

        /// <summary> The colours of ProcGen-TerraformSurface.shader: sand, grass, snow, dark stone below, rock on slopes </summary>
        static Color Colour(float height, float flat)
        {
            var c = Color.Lerp(new Color(0.82f, 0.74f, 0.52f), new Color(0.33f, 0.52f, 0.25f), Step(-0.045f, -0.03f, height));
            c = Color.Lerp(c, new Color(0.93f, 0.95f, 0.98f), Step(0.045f, 0.06f, height));
            c = Color.Lerp(c, new Color(0.30f, 0.24f, 0.22f), Step(-0.07f, -0.11f, height));
            return Color.Lerp(new Color(0.45f, 0.41f, 0.38f), c, Step(0.55f, 0.8f, flat));
        }

        static float Step(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
