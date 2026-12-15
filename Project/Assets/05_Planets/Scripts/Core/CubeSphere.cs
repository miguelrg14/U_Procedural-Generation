// Miguel Rodríguez Gallego
using System;
using System.Numerics;

namespace ProcGen.Planets
{
    public enum CubeMapping
    {
        /// <summary> Project each cube point straight onto the sphere: cells near the face corners come out small </summary>
        Normalize,
        /// <summary> The "spherified cube" mapping: cells keep a much more even size </summary>
        Spherify,
    }

    /// <summary> A sphere built from the six faces of a cube, each addressed by (u, v) in [0, 1]² </summary>
    public static class CubeSphere
    {
        // Per face: the outward normal and two axes along the face, with A × B = normal so every face winds the same way
        public static readonly Vector3[] Normal =
        {
            Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ,
        };
        public static readonly Vector3[] AxisA = new Vector3[6];
        public static readonly Vector3[] AxisB = new Vector3[6];

        static CubeSphere()
        {
            for (int f = 0; f < 6; f++)
            {
                var n = Normal[f];
                // Any axis not along the normal, then the third completes a right-handed frame
                var a = MathF.Abs(n.Y) > 0.5f ? Vector3.UnitZ : Vector3.UnitY;
                var b = Vector3.Cross(n, a);
                a = Vector3.Cross(b, n);
                AxisA[f] = a;
                AxisB[f] = b;
            }
        }

        /// <summary> Point on the cube [−1, 1]³ for face coordinates in [0, 1]² (values outside extend the face plane) </summary>
        public static Vector3 PointOnCube(int face, float u, float v)
            => Normal[face] + (2f * u - 1f) * AxisA[face] + (2f * v - 1f) * AxisB[face];

        /// <summary> Unit-sphere direction for a point on the cube </summary>
        public static Vector3 ToSphere(Vector3 c, CubeMapping mapping)
        {
            if (mapping == CubeMapping.Normalize) return Vector3.Normalize(c);
            // Each coordinate is shrunk by how far the point is along the other two; the result is already unit length
            // on the cube's surface. Off the surface (padding beyond a face) it is close, so normalise anyway
            float x2 = c.X * c.X, y2 = c.Y * c.Y, z2 = c.Z * c.Z;
            var s = new Vector3(
                c.X * MathF.Sqrt(MathF.Max(0f, 1f - y2 / 2f - z2 / 2f + y2 * z2 / 3f)),
                c.Y * MathF.Sqrt(MathF.Max(0f, 1f - z2 / 2f - x2 / 2f + z2 * x2 / 3f)),
                c.Z * MathF.Sqrt(MathF.Max(0f, 1f - x2 / 2f - y2 / 2f + x2 * y2 / 3f)));
            return Vector3.Normalize(s);
        }

        public static Vector3 Direction(int face, float u, float v, CubeMapping mapping)
            => ToSphere(PointOnCube(face, u, v), mapping);

        /// <summary> Largest over smallest cell area on the unit sphere for an n × n grid per face </summary>
        public static float AreaRatio(int n, CubeMapping mapping)
        {
            float smallest = float.MaxValue, largest = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                Vector3 p00 = Direction(0, (float)i / n, (float)j / n, mapping);
                Vector3 p10 = Direction(0, (float)(i + 1) / n, (float)j / n, mapping);
                Vector3 p01 = Direction(0, (float)i / n, (float)(j + 1) / n, mapping);
                Vector3 p11 = Direction(0, (float)(i + 1) / n, (float)(j + 1) / n, mapping);
                float area = 0.5f * (Vector3.Cross(p10 - p00, p01 - p00).Length() + Vector3.Cross(p10 - p11, p01 - p11).Length());
                smallest = MathF.Min(smallest, area);
                largest = MathF.Max(largest, area);
            }
            return largest / smallest;
        }
    }
}
