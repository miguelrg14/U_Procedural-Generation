// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace ProcGen.Isosurfaces
{
    /// <summary> Samples on a regular 3D grid of NX × NY × NZ points </summary>
    public sealed class ScalarField3
    {
        public readonly int NX, NY, NZ;
        public readonly float[] Values;
        public Vector3 Origin;
        public float Spacing = 1f;

        public ScalarField3(int nx, int ny, int nz)
        {
            NX = nx;
            NY = ny;
            NZ = nz;
            Values = new float[nx * ny * nz];
        }

        public int Index(int i, int j, int k) => (k * NY + j) * NX + i;
        public Vector3 Position(int i, int j, int k) => Origin + new Vector3(i, j, k) * Spacing;

        /// <summary> Fills every sample from a function of position </summary>
        public void Fill(Func<Vector3, float> f)
        {
            System.Threading.Tasks.Parallel.For(0, NZ, k =>
            {
                for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                    Values[Index(i, j, k)] = f(Position(i, j, k));
            });
        }

        /// <summary> Sets the outer layer of samples to a value, so a surface through the box is closed at its walls </summary>
        public void SealBorder(float outside)
        {
            for (int k = 0; k < NZ; k++)
            for (int j = 0; j < NY; j++)
            for (int i = 0; i < NX; i++)
                if (i == 0 || j == 0 || k == 0 || i == NX - 1 || j == NY - 1 || k == NZ - 1)
                    Values[Index(i, j, k)] = outside;
        }

        /// <summary> Gradient by central differences (one-sided at the border), in field units per world unit </summary>
        public Vector3 Gradient(int i, int j, int k)
        {
            int i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, NX - 1);
            int j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, NY - 1);
            int k0 = Math.Max(k - 1, 0), k1 = Math.Min(k + 1, NZ - 1);
            return new Vector3(
                (Values[Index(i1, j, k)] - Values[Index(i0, j, k)]) / ((i1 - i0) * Spacing),
                (Values[Index(i, j1, k)] - Values[Index(i, j0, k)]) / ((j1 - j0) * Spacing),
                (Values[Index(i, j, k1)] - Values[Index(i, j, k0)]) / ((k1 - k0) * Spacing));
        }
    }

    /// <summary> An indexed triangle mesh; vertices are shared, one per crossed grid edge </summary>
    public sealed class IsoMesh
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            Triangles.Clear();
        }

        public int TriangleCount => Triangles.Count / 3;
    }

    /// <summary> Mesh checks: a closed, consistently wound surface has every directed edge matched by its reverse </summary>
    public readonly struct MeshTopology
    {
        /// <summary> Directed edges with no reverse: holes or the open walls of the box </summary>
        public readonly int BoundaryEdges;
        /// <summary> Directed edges used twice: two triangles that disagree about which side is out </summary>
        public readonly int FlippedEdges;
        public readonly int Vertices, Edges, Faces;
        /// <summary> V − E + F: 2 for each closed blob, minus 2 for each tunnel through it </summary>
        public int Euler => Vertices - Edges + Faces;
        public bool Closed => BoundaryEdges == 0 && FlippedEdges == 0;

        // long.GetHashCode xors the two halves, so (a, b) and (b, a) collide and so do most edges: a mesh of
        // 150,000 triangles took 70 s to check. Multiplying by an odd constant spreads the bits first
        sealed class EdgeComparer : IEqualityComparer<long>
        {
            public bool Equals(long a, long b) => a == b;
            public int GetHashCode(long key) => (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> 32);
        }

        static long Key(int from, int to) => ((long)from << 32) | (uint)to;

        public MeshTopology(IsoMesh mesh)
        {
            var directed = new Dictionary<long, int>(mesh.Triangles.Count, new EdgeComparer());
            var t = mesh.Triangles;
            for (int n = 0; n < t.Count; n += 3)
                for (int e = 0; e < 3; e++)
                {
                    long key = Key(t[n + e], t[n + (e + 1) % 3]);
                    directed[key] = directed.TryGetValue(key, out int c) ? c + 1 : 1;
                }

            int boundary = 0, flipped = 0, paired = 0;
            foreach (var pair in directed)
            {
                if (pair.Value > 1) flipped += pair.Value - 1;
                if (directed.ContainsKey(Key((int)pair.Key, (int)(pair.Key >> 32)))) paired++;
                else boundary++;
            }
            BoundaryEdges = boundary;
            FlippedEdges = flipped;
            Vertices = mesh.Vertices.Count;
            Edges = boundary + paired / 2;
            Faces = t.Count / 3;
        }
    }

    /// <summary> Marching cubes (Lorensen &amp; Cline, 1987) over a ScalarField3, with the generated table </summary>
    public static class MarchingCubes
    {
        [ThreadStatic] static int[] edgeVertex;

        /// <summary>
        ///     Builds the surface value = iso. Inside is above iso; normals point out, down the field's gradient.
        ///     Without interpolation each vertex sits at the middle of its edge, which shows the grid as terraces.
        /// </summary>
        public static void Polygonise(ScalarField3 field, float iso, bool interpolate, IsoMesh mesh)
        {
            mesh.Clear();
            int points = field.Values.Length;
            if (edgeVertex == null || edgeVertex.Length < points * 3) edgeVertex = new int[points * 3];
            Array.Fill(edgeVertex, -1, 0, points * 3);

            var values = field.Values;
            var corner = new float[8];
            for (int k = 0; k < field.NZ - 1; k++)
            for (int j = 0; j < field.NY - 1; j++)
            for (int i = 0; i < field.NX - 1; i++)
            {
                int mask = 0;
                for (int c = 0; c < 8; c++)
                {
                    corner[c] = values[field.Index(i + (c & 1), j + ((c >> 1) & 1), k + ((c >> 2) & 1))];
                    if (corner[c] > iso) mask |= 1 << c;
                }
                var triangles = MarchingCubesTable.Triangles[mask];
                for (int n = 0; n < triangles.Length; n++)
                    mesh.Triangles.Add(Vertex(field, iso, interpolate, mesh, i, j, k, triangles[n], corner));
            }
        }

        static int Vertex(ScalarField3 field, float iso, bool interpolate, IsoMesh mesh, int i, int j, int k, int edge, float[] corner)
        {
            int c0 = MarchingCubesTable.EdgeCorners[edge, 0], c1 = MarchingCubesTable.EdgeCorners[edge, 1];
            int pi = i + (c0 & 1), pj = j + ((c0 >> 1) & 1), pk = k + ((c0 >> 2) & 1);
            int key = field.Index(pi, pj, pk) * 3 + MarchingCubesTable.EdgeAxis[edge];
            if (edgeVertex[key] >= 0) return edgeVertex[key];

            int qi = i + (c1 & 1), qj = j + ((c1 >> 1) & 1), qk = k + ((c1 >> 2) & 1);
            float t = interpolate ? (iso - corner[c0]) / (corner[c1] - corner[c0]) : 0.5f;
            var position = Vector3.Lerp(field.Position(pi, pj, pk), field.Position(qi, qj, qk), t);
            var gradient = Vector3.Lerp(field.Gradient(pi, pj, pk), field.Gradient(qi, qj, qk), t);
            float length = gradient.Length();
            var normal = length > 1e-12f ? -gradient / length : Vector3.UnitY;

            edgeVertex[key] = mesh.Vertices.Count;
            mesh.Vertices.Add(position);
            mesh.Normals.Add(normal);
            return edgeVertex[key];
        }

        /// <summary> Surface area and enclosed volume (divergence theorem; exact for a closed mesh) </summary>
        public static (double area, double volume) Measure(IsoMesh mesh)
        {
            double area = 0, volume = 0;
            var v = mesh.Vertices;
            var t = mesh.Triangles;
            for (int n = 0; n < t.Count; n += 3)
            {
                Vector3 a = v[t[n]], b = v[t[n + 1]], c = v[t[n + 2]];
                // The table winds triangles clockwise from outside in Unity's left-handed sense, so the
                // right-handed cross product of (b − a, c − a) points outward
                var cross = Vector3.Cross(b - a, c - a);
                area += 0.5 * cross.Length();
                volume += Vector3.Dot(a, cross) / 6.0;
            }
            return (area, volume);
        }
    }
}
