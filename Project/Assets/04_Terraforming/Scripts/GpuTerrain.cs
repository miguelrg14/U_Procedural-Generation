// Miguel Rodríguez Gallego
using System;
using UnityEngine;
using UnityEngine.Rendering;
using ProcGen.Isosurfaces;

namespace ProcGen.Terraforming
{
    /// <summary>
    ///     The density volume on the GPU, meshed by a compute shader into an append buffer of triangles that is drawn
    ///     straight from GPU memory: three vertices per instance, one instance per triangle, the count copied by the
    ///     GPU into the draw arguments. The CPU never sees the mesh.
    /// </summary>
    public sealed class GpuTerrain : IDisposable
    {
        public const int TriangleStride = 6 * 3 * sizeof(float);

        readonly ComputeShader shader;
        readonly int marchKernel, editKernel;
        readonly int samples;
        readonly TerrainVolume volume;

        public readonly GraphicsBuffer Density, Triangles, Table, EdgeCorners, DrawArgs;
        public readonly int Capacity;

        /// <summary> Triangle count from the last finished readback (a frame or two behind) </summary>
        public int TriangleCount { get; private set; }
        public int Meshings { get; private set; }

        public static bool Supported =>
            SystemInfo.supportsComputeShaders && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null &&
            Resources.Load<ComputeShader>("ProcGen-Terraform") is ComputeShader cs && cs.HasKernel("March");

        public GpuTerrain(TerrainVolume volume, float trianglesPerCell = 0.25f)
        {
            this.volume = volume;
            shader = Resources.Load<ComputeShader>("ProcGen-Terraform");
            marchKernel = shader.FindKernel("March");
            editKernel = shader.FindKernel("Edit");
            samples = volume.Field.NX;

            Density = new GraphicsBuffer(GraphicsBuffer.Target.Structured, volume.Field.Values.Length, sizeof(float));
            int cells = volume.Cells * volume.Cells * volume.Cells;
            Capacity = Math.Max(1024, (int)(cells * trianglesPerCell));
            Triangles = new GraphicsBuffer(GraphicsBuffer.Target.Append, Capacity, TriangleStride);

            // The table demo 03 generates, padded to 16 entries per case
            var table = new int[256 * 16];
            for (int mask = 0; mask < 256; mask++)
            {
                var t = MarchingCubesTable.Triangles[mask];
                for (int k = 0; k < 16; k++) table[mask * 16 + k] = k < t.Length ? t[k] : -1;
            }
            Table = new GraphicsBuffer(GraphicsBuffer.Target.Structured, table.Length, sizeof(int));
            Table.SetData(table);
            var edges = new int[24];
            for (int e = 0; e < 12; e++)
            {
                edges[e * 2] = MarchingCubesTable.EdgeCorners[e, 0];
                edges[e * 2 + 1] = MarchingCubesTable.EdgeCorners[e, 1];
            }
            EdgeCorners = new GraphicsBuffer(GraphicsBuffer.Target.Structured, edges.Length, sizeof(int));
            EdgeCorners.SetData(edges);

            // Draw arguments: 3 vertices per instance, instance count filled in by CopyCount
            DrawArgs = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 4, sizeof(uint));
            DrawArgs.SetData(new uint[] { 3, 0, 0, 0 });

            foreach (int kernel in new[] { marchKernel, editKernel })
                shader.SetBuffer(kernel, "_Density", Density);
            shader.SetBuffer(marchKernel, "_Triangles", Triangles);
            shader.SetBuffer(marchKernel, "_Table", Table);
            shader.SetBuffer(marchKernel, "_EdgeCorners", EdgeCorners);
            Upload();
        }

        public void Dispose()
        {
            Density?.Dispose();
            Triangles?.Dispose();
            Table?.Dispose();
            EdgeCorners?.Dispose();
            DrawArgs?.Dispose();
        }

        /// <summary> Copies the whole CPU volume to the GPU (after generating a new planet) </summary>
        public void Upload() => Density.SetData(volume.Field.Values);

        void SetCommon()
        {
            shader.SetInt("_N", samples);
            shader.SetFloat("_Iso", 0f);
            shader.SetVector("_Origin", new Vector3(volume.Field.Origin.X, volume.Field.Origin.Y, volume.Field.Origin.Z));
            shader.SetFloat("_Spacing", volume.Spacing);
        }

        /// <summary> Applies a brush stroke on the GPU, on the same samples TerrainVolume.Brush changes on the CPU </summary>
        public void Brush(Vector3 center, float radius, float amount)
        {
            var box = volume.BrushBox(new System.Numerics.Vector3(center.x, center.y, center.z), radius);
            if (box.IsEmpty) return;
            SetCommon();
            shader.SetVector("_BrushCenter", center);
            shader.SetFloat("_BrushRadius", radius);
            shader.SetFloat("_BrushAmount", amount);
            shader.SetFloat("_Clamp", volume.Clamp);
            shader.SetInts("_BoxMin", box.X, box.Y, box.Z);
            shader.SetInts("_BoxSize", box.SizeX, box.SizeY, box.SizeZ);
            shader.Dispatch(editKernel, Groups(box.SizeX), Groups(box.SizeY), Groups(box.SizeZ));
        }

        static int Groups(int n) => (n + 3) / 4;

        /// <summary> Rebuilds every triangle from the density and copies the count into the draw arguments </summary>
        public void March(bool readCount = true)
        {
            SetCommon();
            Triangles.SetCounterValue(0);
            int groups = Groups(samples - 1);
            shader.Dispatch(marchKernel, groups, groups, groups);
            GraphicsBuffer.CopyCount(Triangles, DrawArgs, sizeof(uint));
            Meshings++;
            if (readCount)
                AsyncGPUReadback.Request(DrawArgs, request =>
                {
                    if (!request.hasError) TriangleCount = (int)request.GetData<uint>()[1];
                });
        }

        /// <summary> Blocking read of the triangle count, for tests </summary>
        public int ReadTriangleCount()
        {
            var args = new uint[4];
            DrawArgs.GetData(args);
            return (int)args[1];
        }

        public void Draw(Material material, int layer = 0)
        {
            material.SetBuffer("_Triangles", Triangles);
            var parameters = new RenderParams(material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 2.2f),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                layer = layer,
            };
            Graphics.RenderPrimitivesIndirect(parameters, UnityEngine.MeshTopology.Triangles, DrawArgs);
        }
    }
}
