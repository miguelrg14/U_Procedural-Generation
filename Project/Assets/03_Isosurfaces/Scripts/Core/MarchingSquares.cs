// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Numerics;

namespace ProcGen.Isosurfaces
{
    /// <summary> How a saddle cell (two inside corners on a diagonal) is split </summary>
    public enum SaddleRule
    {
        /// <summary> The two inside corners stay apart </summary>
        Separate,
        /// <summary> The two inside corners are joined across the cell </summary>
        Join,
        /// <summary> Decided by the mean of the four corners, a cheap stand-in for the true centre value </summary>
        Average,
    }

    /// <summary>
    ///     Marching squares on a grid of samples. A point is inside when its value is above the iso level.
    ///     Each cell is walked counter-clockwise: where the walk leaves the inside region the contour starts (an exit),
    ///     where it comes back it ends (an entry). So every segment has the inside on its left, and neighbouring cells,
    ///     which share their crossings, join into closed loops.
    /// </summary>
    public static class MarchingSquares
    {
        // Cell corners counter-clockwise: (0,0) (1,0) (1,1) (0,1)
        static readonly int[] CornerX = { 0, 1, 1, 0 };
        static readonly int[] CornerY = { 0, 0, 1, 1 };

        /// <summary>
        ///     Contours a grid of nx × ny points (value index j * nx + i, position (i, j)).
        ///     Segments go with the inside on their left; fills, if given, receive the convex inside piece(s) of every cell.
        /// </summary>
        public static void Contour(float[] values, int nx, int ny, float iso, bool interpolate, SaddleRule rule,
                                   List<(Vector2 a, Vector2 b)> segments, List<Vector2[]> fills = null)
        {
            var value = new float[4];
            var inside = new bool[4];
            var crossing = new Vector2[4];
            var boundary = new List<(Vector2 p, int exitOf, int entryOf)>(8);
            var polygon = new List<Vector2>(8);

            for (int j = 0; j < ny - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int mask = 0;
                for (int k = 0; k < 4; k++)
                {
                    value[k] = values[(j + CornerY[k]) * nx + i + CornerX[k]];
                    inside[k] = value[k] > iso;
                    if (inside[k]) mask |= 1 << k;
                }
                if (mask == 0) continue;
                if (mask == 15)
                {
                    fills?.Add(new[] { new Vector2(i, j), new Vector2(i + 1, j), new Vector2(i + 1, j + 1), new Vector2(i, j + 1) });
                    continue;
                }

                // Crossing on edge k (from corner k to corner k + 1)
                for (int k = 0; k < 4; k++)
                {
                    int n = (k + 1) & 3;
                    if (inside[k] == inside[n]) continue;
                    float t = interpolate ? (iso - value[k]) / (value[n] - value[k]) : 0.5f;
                    var a = new Vector2(i + CornerX[k], j + CornerY[k]);
                    var b = new Vector2(i + CornerX[n], j + CornerY[n]);
                    crossing[k] = a + (b - a) * t;
                }

                // Pair every exit edge with the entry edge its contour segment goes to
                var entryForExit = new int[4];
                bool saddle = mask == 5 || mask == 10;
                bool join = saddle && (rule == SaddleRule.Join ||
                                       rule == SaddleRule.Average && (value[0] + value[1] + value[2] + value[3]) * 0.25f > iso);
                for (int k = 0; k < 4; k++)
                {
                    if (!(inside[k] && !inside[(k + 1) & 3])) continue; // not an exit
                    if (!saddle)
                    {
                        for (int e = 0; e < 4; e++)
                            if (!inside[e] && inside[(e + 1) & 3]) entryForExit[k] = e;
                    }
                    else
                    {
                        // Separate: back into the same corner (entry edge k - 1). Join: on to the next inside corner (edge k + 1)
                        entryForExit[k] = join ? (k + 1) & 3 : (k + 3) & 3;
                    }
                    segments.Add((crossing[k], crossing[entryForExit[k]]));
                }

                if (fills == null) continue;

                // Walk the cell border collecting inside corners and crossings, jumping across the contour at each exit
                boundary.Clear();
                for (int k = 0; k < 4; k++)
                {
                    if (inside[k]) boundary.Add((new Vector2(i + CornerX[k], j + CornerY[k]), -1, -1));
                    int n = (k + 1) & 3;
                    if (inside[k] && !inside[n]) boundary.Add((crossing[k], k, -1));
                    else if (!inside[k] && inside[n]) boundary.Add((crossing[k], -1, k));
                }
                var used = new bool[boundary.Count];
                for (int start = 0; start < boundary.Count; start++)
                {
                    if (used[start] || boundary[start].entryOf < 0) continue;
                    polygon.Clear();
                    int at = start;
                    while (!used[at])
                    {
                        used[at] = true;
                        polygon.Add(boundary[at].p);
                        if (boundary[at].exitOf >= 0)
                        {
                            int entryEdge = entryForExit[boundary[at].exitOf];
                            at = boundary.FindIndex(x => x.entryOf == entryEdge);
                        }
                        else at = (at + 1) % boundary.Count;
                    }
                    fills.Add(polygon.ToArray());
                }
            }
        }

        /// <summary> Shoelace area of a polygon, positive when counter-clockwise </summary>
        public static float Area(IReadOnlyList<Vector2> polygon)
        {
            float sum = 0;
            for (int k = 0; k < polygon.Count; k++)
            {
                var a = polygon[k];
                var b = polygon[(k + 1) % polygon.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return 0.5f * sum;
        }
    }
}
