// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace ProcGen.Isosurfaces
{
    /// <summary>
    ///     The marching cubes triangle table, built at start-up instead of typed in. For each of the 256 inside/outside
    ///     patterns of the 8 corners, every face of the cube is contoured like a marching squares cell (walked
    ///     counter-clockwise from outside, so each segment has the inside on its left; saddles keep the inside corners
    ///     apart). Each crossed edge belongs to two faces, so the segments chain into closed loops, and each loop is
    ///     fanned into triangles. The face rule only looks at the face's own four corners, so two cubes sharing a face
    ///     cut it the same way: the surface has no cracks.
    /// </summary>
    public static class MarchingCubesTable
    {
        /// <summary> Corner c sits at (c &amp; 1, c &gt;&gt; 1 &amp; 1, c &gt;&gt; 2 &amp; 1) </summary>
        public static readonly Vector3[] Corners = new Vector3[8];

        /// <summary> Edge e joins EdgeCorners[e, 0] to EdgeCorners[e, 1], along axis EdgeAxis[e] </summary>
        public static readonly int[,] EdgeCorners = new int[12, 2];
        public static readonly int[] EdgeAxis = new int[12];

        /// <summary> Triangles[mask] lists edge indices, three per triangle, wound clockwise seen from outside (Unity's front face) </summary>
        public static readonly int[][] Triangles = new int[256][];

        static MarchingCubesTable()
        {
            for (int c = 0; c < 8; c++) Corners[c] = new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1);

            int edgeCount = 0;
            var edgeOf = new int[8, 8];
            for (int c = 0; c < 8; c++)
            for (int axis = 0; axis < 3; axis++)
            {
                if ((c & (1 << axis)) != 0) continue;
                int d = c | (1 << axis);
                EdgeCorners[edgeCount, 0] = c;
                EdgeCorners[edgeCount, 1] = d;
                EdgeAxis[edgeCount] = axis;
                edgeOf[c, d] = edgeOf[d, c] = edgeCount;
                edgeCount++;
            }

            // Faces: their four corners counter-clockwise seen from outside
            var faces = new int[6][];
            for (int axis = 0; axis < 3; axis++)
            for (int side = 0; side < 2; side++)
            {
                Vector3 u = Axis((axis + 1) % 3), v = Axis((axis + 2) % 3);
                if (side == 0) (u, v) = (v, u); // keep u × v = outward normal
                var center = new Vector3(axis == 0 ? side : 0.5f, axis == 1 ? side : 0.5f, axis == 2 ? side : 0.5f);
                var corners = new List<int>();
                for (int c = 0; c < 8; c++)
                    if (((c >> axis) & 1) == side) corners.Add(c);
                corners.Sort((a, b) => Angle(a).CompareTo(Angle(b)));
                faces[axis * 2 + side] = corners.ToArray();

                float Angle(int c)
                {
                    var d = Corners[c] - center;
                    return MathF.Atan2(Vector3.Dot(d, v), Vector3.Dot(d, u));
                }
            }

            for (int mask = 0; mask < 256; mask++)
            {
                bool In(int c) => (mask & (1 << c)) != 0;
                var next = new int[12];
                Array.Fill(next, -1);
                foreach (var face in faces)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        int a = face[k], b = face[(k + 1) & 3];
                        if (!In(a) || In(b)) continue; // not an exit
                        int exit = edgeOf[a, b];
                        bool saddle = In(face[(k + 2) & 3]) && !In(face[(k + 3) & 3]);
                        int entry;
                        if (saddle)
                            entry = edgeOf[face[(k + 3) & 3], a]; // back into the same corner: inside corners stay apart
                        else
                        {
                            entry = -1;
                            for (int e = 0; e < 4; e++)
                                if (!In(face[e]) && In(face[(e + 1) & 3])) entry = edgeOf[face[e], face[(e + 1) & 3]];
                        }
                        next[exit] = entry;
                    }
                }

                var triangles = new List<int>();
                var visited = new bool[12];
                for (int start = 0; start < 12; start++)
                {
                    if (next[start] < 0 || visited[start]) continue;
                    var loop = new List<int>();
                    for (int e = start; !visited[e]; e = next[e])
                    {
                        visited[e] = true;
                        loop.Add(e);
                    }
                    if (!Triangulate(loop, triangles, new Dictionary<string, List<int>>()))
                        throw new InvalidOperationException($"No triangulation of case {mask} keeps its diagonals off the faces");
                }
                Triangles[mask] = triangles.ToArray();
            }

            // The walk fixes one winding for every loop of every case; pick the one whose normal points outward.
            // With only corner 0 inside the single triangle must face away from it.
            var t = Triangles[1];
            Vector3 p0 = EdgeMid(t[0]), p1 = EdgeMid(t[1]), p2 = EdgeMid(t[2]);
            var normal0 = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(normal0, (p0 + p1 + p2) / 3f - Corners[0]) < 0)
                foreach (var tris in Triangles)
                    for (int k = 0; k < tris.Length; k += 3)
                        (tris[k + 1], tris[k + 2]) = (tris[k + 2], tris[k + 1]);
        }

        /// <summary>
        ///     Splits a loop into triangles whose new edges (diagonals) never lie on a face of the cube. A diagonal on a
        ///     face could also be drawn by the neighbouring cube, and the mesh would stop being a closed surface: a plain
        ///     fan did that in 8 of 200 random fields.
        /// </summary>
        static bool Triangulate(List<int> loop, List<int> output, Dictionary<string, List<int>> known)
        {
            if (loop.Count == 3)
            {
                output.AddRange(loop);
                return true;
            }
            // The same sub-loops come up again and again; remembering them keeps the search short
            string name = string.Join(",", loop);
            if (known.TryGetValue(name, out var found))
            {
                if (found == null) return false;
                output.AddRange(found);
                return true;
            }
            for (int i = 0; i < loop.Count; i++)
            for (int j = i + 2; j < loop.Count; j++)
            {
                if (i == 0 && j == loop.Count - 1) continue; // neighbours, not a diagonal
                if (ShareFace(loop[i], loop[j])) continue;
                var first = loop.GetRange(i, j - i + 1);
                var second = new List<int>(loop.GetRange(j, loop.Count - j));
                second.AddRange(loop.GetRange(0, i + 1));
                var attempt = new List<int>();
                if (Triangulate(first, attempt, known) && Triangulate(second, attempt, known))
                {
                    known[name] = attempt;
                    output.AddRange(attempt);
                    return true;
                }
            }
            known[name] = null;
            return false;
        }

        /// <summary> True when two cube edges lie on a common face </summary>
        static bool ShareFace(int e, int f)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                if (axis == EdgeAxis[e] || axis == EdgeAxis[f]) continue;
                if (((EdgeCorners[e, 0] >> axis) & 1) == ((EdgeCorners[f, 0] >> axis) & 1)) return true;
            }
            return false;
        }

        static Vector3 Axis(int a) => a == 0 ? Vector3.UnitX : a == 1 ? Vector3.UnitY : Vector3.UnitZ;

        public static Vector3 EdgeMid(int e) => (Corners[EdgeCorners[e, 0]] + Corners[EdgeCorners[e, 1]]) * 0.5f;
    }
}
