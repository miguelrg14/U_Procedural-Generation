// Miguel Rodríguez Gallego
using System;
using System.Numerics;
using ProcGen.Isosurfaces;

namespace ProcGen.Terraforming
{
    /// <summary> An axis-aligned block of samples: the part of the volume a brush stroke touched </summary>
    public readonly struct SampleBox
    {
        public readonly int X, Y, Z, SizeX, SizeY, SizeZ;

        public SampleBox(int x, int y, int z, int sizeX, int sizeY, int sizeZ)
        {
            X = x; Y = y; Z = z;
            SizeX = sizeX; SizeY = sizeY; SizeZ = sizeZ;
        }

        public bool IsEmpty => SizeX <= 0 || SizeY <= 0 || SizeZ <= 0;
        public int Count => IsEmpty ? 0 : SizeX * SizeY * SizeZ;
    }

    /// <summary>
    ///     The editable ground: a density volume in the box [−1, 1]³, solid where positive. It lives on the GPU for
    ///     meshing; this CPU copy gets the very same brush strokes so the mouse can be raycast against it.
    /// </summary>
    public sealed class TerrainVolume
    {
        public readonly ScalarField3 Field;
        public readonly int Cells;

        /// <summary>
        ///     Densities are kept in [−Clamp, Clamp]. Far from the surface the value does not matter, and without a
        ///     limit, digging the same spot for long would need ever longer strokes to fill it back
        /// </summary>
        public float Clamp = 0.2f;

        public TerrainVolume(int cells)
        {
            Cells = cells;
            Field = new ScalarField3(cells + 1, cells + 1, cells + 1) { Origin = new Vector3(-1f), Spacing = 2f / cells };
        }

        public float Spacing => Field.Spacing;

        /// <summary> A noisy planet: distance below the radius plus 3D fBm, with the box walls kept empty </summary>
        public void GeneratePlanet(int seed, float radius, float strength, float frequency)
        {
            var noise = new Noise3D(seed);
            float clamp = Clamp;
            Field.Fill(p => Math.Clamp(radius - p.Length() + strength * noise.Fbm(p * frequency, 5), -clamp, clamp));
            Field.SealBorder(-clamp);
        }

        /// <summary> Brush weight: 1 at the centre, 0 at the radius, smooth at both ends </summary>
        public static float Falloff(float distance, float radius)
        {
            if (distance >= radius) return 0f;
            float t = distance / radius;
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary> The samples a brush can reach, without the outer layer, which stays empty so the surface is closed </summary>
        public SampleBox BrushBox(Vector3 center, float radius)
        {
            int n = Field.NX;
            int Lo(float v, float origin) => Math.Max(1, (int)MathF.Floor((v - radius - origin) / Spacing));
            int Hi(float v, float origin) => Math.Min(n - 2, (int)MathF.Ceiling((v + radius - origin) / Spacing));
            var o = Field.Origin;
            int x0 = Lo(center.X, o.X), y0 = Lo(center.Y, o.Y), z0 = Lo(center.Z, o.Z);
            return new SampleBox(x0, y0, z0, Hi(center.X, o.X) - x0 + 1, Hi(center.Y, o.Y) - y0 + 1, Hi(center.Z, o.Z) - z0 + 1);
        }

        /// <summary> Raises (amount &gt; 0) or digs (amount &lt; 0) the ground around a point. Same formula as the GPU kernel </summary>
        public SampleBox Brush(Vector3 center, float radius, float amount)
        {
            var box = BrushBox(center, radius);
            if (box.IsEmpty) return box;
            var values = Field.Values;
            float clamp = Clamp;
            System.Threading.Tasks.Parallel.For(0, box.SizeZ, dz =>
            {
                int k = box.Z + dz;
                for (int j = box.Y; j < box.Y + box.SizeY; j++)
                for (int i = box.X; i < box.X + box.SizeX; i++)
                {
                    float w = Falloff(Vector3.Distance(Field.Position(i, j, k), center), radius);
                    if (w <= 0f) continue;
                    int index = Field.Index(i, j, k);
                    values[index] = Math.Clamp(values[index] + amount * w, -clamp, clamp);
                }
            });
            return box;
        }

        /// <summary> Trilinear density at a point inside the box </summary>
        public float Sample(Vector3 p)
        {
            var g = (p - Field.Origin) / Spacing;
            int n = Field.NX - 1;
            float gx = Math.Clamp(g.X, 0f, n - 1e-4f), gy = Math.Clamp(g.Y, 0f, n - 1e-4f), gz = Math.Clamp(g.Z, 0f, n - 1e-4f);
            int i = (int)gx, j = (int)gy, k = (int)gz;
            float u = gx - i, v = gy - j, w = gz - k;
            float V(int a, int b, int c) => Field.Values[Field.Index(i + a, j + b, k + c)];
            float x00 = V(0, 0, 0) + (V(1, 0, 0) - V(0, 0, 0)) * u;
            float x10 = V(0, 1, 0) + (V(1, 1, 0) - V(0, 1, 0)) * u;
            float x01 = V(0, 0, 1) + (V(1, 0, 1) - V(0, 0, 1)) * u;
            float x11 = V(0, 1, 1) + (V(1, 1, 1) - V(0, 1, 1)) * u;
            float y0 = x00 + (x10 - x00) * v, y1 = x01 + (x11 - x01) * v;
            return y0 + (y1 - y0) * w;
        }

        /// <summary> Outward surface normal at a point: down the density gradient </summary>
        public Vector3 Normal(Vector3 p)
        {
            float h = Spacing;
            var gradient = new Vector3(
                Sample(p + new Vector3(h, 0, 0)) - Sample(p - new Vector3(h, 0, 0)),
                Sample(p + new Vector3(0, h, 0)) - Sample(p - new Vector3(0, h, 0)),
                Sample(p + new Vector3(0, 0, h)) - Sample(p - new Vector3(0, 0, h)));
            float length = gradient.Length();
            return length > 1e-12f ? -gradient / length : Vector3.UnitY;
        }

        /// <summary>
        ///     First point where a ray enters the ground: half-cell steps until the density turns positive, then
        ///     bisection between the last two samples
        /// </summary>
        public bool Raycast(Vector3 origin, Vector3 direction, out Vector3 hit)
        {
            hit = default;
            direction = Vector3.Normalize(direction);
            // Clip the ray to the box
            float tMin = 0f, tMax = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                float o = a == 0 ? origin.X : a == 1 ? origin.Y : origin.Z;
                float d = a == 0 ? direction.X : a == 1 ? direction.Y : direction.Z;
                if (MathF.Abs(d) < 1e-9f)
                {
                    if (o < -1f || o > 1f) return false;
                    continue;
                }
                float t0 = (-1f - o) / d, t1 = (1f - o) / d;
                if (t0 > t1) (t0, t1) = (t1, t0);
                tMin = MathF.Max(tMin, t0);
                tMax = MathF.Min(tMax, t1);
            }
            if (tMin > tMax) return false;

            float step = Spacing * 0.5f;
            float previousT = tMin;
            if (Sample(origin + direction * tMin) > 0f) { hit = origin + direction * tMin; return true; }
            for (float t = tMin + step; t <= tMax; t += step)
            {
                if (Sample(origin + direction * t) <= 0f)
                {
                    previousT = t;
                    continue;
                }
                float lo = previousT, hi = t;
                for (int b = 0; b < 12; b++)
                {
                    float mid = 0.5f * (lo + hi);
                    if (Sample(origin + direction * mid) > 0f) hi = mid;
                    else lo = mid;
                }
                hit = origin + direction * hi;
                return true;
            }
            return false;
        }
    }
}
