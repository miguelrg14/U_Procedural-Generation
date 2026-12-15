// Miguel Rodríguez Gallego
using System;
using System.Numerics;

namespace ProcGen.Planets
{
    /// <summary> Mesh data for one quadtree square: a (Resolution + 1)² grid on the sphere, plus a skirt round the edge </summary>
    public sealed class PlanetPatch
    {
        public QuadKey Key;
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public float[] Heights;
        public int[] Triangles;

        /// <summary> Filled in by whoever builds it: worker time and which settings it was built for </summary>
        public double BuildMs;
        public int Generation;

        /// <summary>
        ///     Builds the patch. Heights come from one extra ring of samples beyond the square, so normals at its edge
        ///     match the neighbour's even across cube faces (the face plane just extends). Neighbours at another depth
        ///     do not share every edge vertex: a skirt hangs down from the edge and hides the cracks.
        /// </summary>
        public static PlanetPatch Build(QuadKey key, int resolution, PlanetShape shape, float radius, CubeMapping mapping,
                                        float seaLevel = float.NegativeInfinity)
        {
            int n = resolution + 1;     // vertices per side
            int padded = n + 2;         // with the extra ring
            float step = key.Size / resolution;
            var positions = new Vector3[padded * padded];
            var heights = new float[padded * padded];
            for (int j = 0; j < padded; j++)
            for (int i = 0; i < padded; i++)
            {
                var direction = CubeSphere.Direction(key.Face, key.U + (i - 1) * step, key.V + (j - 1) * step, mapping);
                float h = shape.Height(direction);
                heights[j * padded + i] = h;
                positions[j * padded + i] = direction * (radius * (1f + MathF.Max(h, seaLevel)));
            }

            int skirt = 4 * resolution;
            var patch = new PlanetPatch
            {
                Key = key,
                Vertices = new Vector3[n * n + skirt],
                Normals = new Vector3[n * n + skirt],
                Heights = new float[n * n + skirt],
                Triangles = new int[resolution * resolution * 6 + skirt * 6],
            };

            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int p = (j + 1) * padded + i + 1;
                var du = positions[p + 1] - positions[p - 1];
                var dv = positions[p + padded] - positions[p - padded];
                // A × B points outward on every face, so du × dv does too
                var normal = Vector3.Normalize(Vector3.Cross(du, dv));
                int v = j * n + i;
                patch.Vertices[v] = positions[p];
                patch.Normals[v] = normal;
                patch.Heights[v] = heights[p];
            }

            // Two triangles per cell, wound clockwise seen from outside in Unity's left-handed view
            int t = 0;
            for (int j = 0; j < resolution; j++)
            for (int i = 0; i < resolution; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                // (b − a) × (c − a) = A × B, the outward normal: Unity draws that side
                patch.Triangles[t++] = a; patch.Triangles[t++] = b; patch.Triangles[t++] = c;
                patch.Triangles[t++] = b; patch.Triangles[t++] = d; patch.Triangles[t++] = c;
            }

            // Skirt: walk the border counter-clockwise in (u, v) and drop a copy of each vertex toward the centre
            float drop = radius * 0.6f * step * MathF.PI * 0.5f; // a little more than any step between depths
            int border = 0;
            int first = n * n;
            Span<int> ring = stackalloc int[skirt];
            for (int i = 0; i < resolution; i++) ring[border++] = i;                        // bottom, left to right
            for (int j = 0; j < resolution; j++) ring[border++] = j * n + resolution;       // right, upward
            for (int i = resolution; i > 0; i--) ring[border++] = resolution * n + i;       // top, right to left
            for (int j = resolution; j > 0; j--) ring[border++] = j * n;                    // left, downward
            for (int k = 0; k < skirt; k++)
            {
                int top = ring[k];
                var position = patch.Vertices[top];
                patch.Vertices[first + k] = position - Vector3.Normalize(position) * drop;
                patch.Normals[first + k] = patch.Normals[top];
                patch.Heights[first + k] = patch.Heights[top];
            }
            for (int k = 0; k < skirt; k++)
            {
                int a = ring[k], b = ring[(k + 1) % skirt];
                int a2 = first + k, b2 = first + (k + 1) % skirt;
                // The border runs counter-clockwise seen from outside, so (a2 − a) × (b − a) points away from the patch
                patch.Triangles[t++] = a; patch.Triangles[t++] = a2; patch.Triangles[t++] = b;
                patch.Triangles[t++] = b; patch.Triangles[t++] = a2; patch.Triangles[t++] = b2;
            }
            return patch;
        }
    }
}
