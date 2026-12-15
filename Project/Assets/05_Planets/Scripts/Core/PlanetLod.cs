// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace ProcGen.Planets
{
    /// <summary> A square of one cube face: (U, V) is its corner in [0, 1]², Size its side; depth d has size 2^−d </summary>
    public readonly struct QuadKey : IEquatable<QuadKey>
    {
        public readonly int Face, Depth, X, Y; // X, Y: index of the square among the 2^Depth per side

        public QuadKey(int face, int depth, int x, int y)
        {
            Face = face;
            Depth = depth;
            X = x;
            Y = y;
        }

        public float Size => 1f / (1 << Depth);
        public float U => X * Size;
        public float V => Y * Size;

        public QuadKey Child(int i) => new QuadKey(Face, Depth + 1, X * 2 + (i & 1), Y * 2 + (i >> 1));

        public bool Equals(QuadKey o) => Face == o.Face && Depth == o.Depth && X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is QuadKey k && Equals(k);
        public override int GetHashCode() => ((Face * 31 + Depth) * 1048583 + X) * 1048589 + Y;
        public override string ToString() => $"f{Face} d{Depth} ({X},{Y})";
    }

    /// <summary>
    ///     Level of detail by quadtree: each cube face starts as one square, and a square splits in four while the
    ///     camera is closer than SplitDistance times its size on the planet. The leaves are the patches to draw.
    /// </summary>
    public static class PlanetLod
    {
        public static void Leaves(Vector3 camera, float radius, CubeMapping mapping, float splitDistance, int maxDepth,
                                  List<QuadKey> leaves)
        {
            leaves.Clear();
            for (int face = 0; face < 6; face++) Visit(new QuadKey(face, 0, 0, 0), camera, radius, mapping, splitDistance, maxDepth, leaves);
        }

        static void Visit(QuadKey key, Vector3 camera, float radius, CubeMapping mapping, float splitDistance, int maxDepth,
                          List<QuadKey> leaves)
        {
            if (key.Depth < maxDepth && ShouldSplit(key, camera, radius, mapping, splitDistance))
            {
                for (int i = 0; i < 4; i++) Visit(key.Child(i), camera, radius, mapping, splitDistance, maxDepth, leaves);
                return;
            }
            leaves.Add(key);
        }

        /// <summary> Split while the camera is nearer than splitDistance × the square's width on the sphere </summary>
        public static bool ShouldSplit(QuadKey key, Vector3 camera, float radius, CubeMapping mapping, float splitDistance)
        {
            float half = key.Size * 0.5f;
            var center = CubeSphere.Direction(key.Face, key.U + half, key.V + half, mapping) * radius;
            // A face spans a quarter of a great circle, so a square of size s is about s · π/2 · radius wide
            float width = key.Size * MathF.PI * 0.5f * radius;
            return Vector3.Distance(camera, center) < splitDistance * width;
        }
    }
}
