// Miguel Rodríguez Gallego
using System;

namespace ProcGen.Erosion
{
    public sealed class ErosionSettings
    {
        /// <summary> How much a droplet keeps its direction instead of following the slope </summary>
        public float Inertia = 0.05f;
        /// <summary> Sediment a droplet can carry per unit of speed, water and slope </summary>
        public float Capacity = 4f;
        /// <summary> Smallest slope used for capacity, so droplets on flat ground still carry a little </summary>
        public float MinSlope = 0.01f;
        /// <summary> Fraction of the free capacity taken from the ground per step </summary>
        public float ErodeSpeed = 0.3f;
        /// <summary> Fraction of the excess sediment dropped per step </summary>
        public float DepositSpeed = 0.3f;
        /// <summary> Fraction of the water lost per step </summary>
        public float Evaporation = 0.01f;
        public float Gravity = 4f;
        public int MaxSteps = 30;
        /// <summary> Erosion is spread over a disc of this radius, in cells, so it does not dig one-cell pits </summary>
        public int Radius = 3;
        public float StartSpeed = 1f, StartWater = 1f;
        /// <summary>
        ///     Base level (the sea): water cannot cut below it. Droplets that leave the map take their sediment with
        ///     them, so the border is a drain; without a floor, the cells next to it deepen without bound
        /// </summary>
        public float BaseLevel = 0f;
    }

    /// <summary>
    ///     Particle-based hydraulic erosion after Hans Theobald Beyer's thesis (2015): each raindrop rolls downhill,
    ///     picks up sediment while it is fast and on a slope, and drops it where it slows down or climbs.
    ///     Every gram is accounted for: what the ground loses, the droplets carry, deposit, or take off the map.
    /// </summary>
    public sealed class HydraulicErosion
    {
        public readonly int Width, Height;
        public readonly float[] Heights;
        public ErosionSettings Settings = new ErosionSettings();

        /// <summary> Totals since the last reset, in height units × cells </summary>
        public double Eroded, Deposited, LostOffMap;
        public long Droplets;

        int[][] brushIndices;
        float[][] brushWeights;
        int brushRadius = -1;
        Random random;

        public HydraulicErosion(float[] heights, int width, int height, int seed = 1)
        {
            Heights = heights;
            Width = width;
            Height = height;
            random = new Random(seed);
        }

        public void ResetCounters(int seed)
        {
            Eroded = Deposited = LostOffMap = 0;
            Droplets = 0;
            random = new Random(seed);
        }

        // ------------------------------------------------------------------ sampling

        /// <summary> Bilinear height and gradient at a point, in cell units (cell (i, j) holds the value at (i, j)) </summary>
        public (float h, float gx, float gy) HeightAndGradient(float x, float y)
        {
            int i = (int)x, j = (int)y;
            float u = x - i, v = y - j;
            int k = j * Width + i;
            float h00 = Heights[k], h10 = Heights[k + 1], h01 = Heights[k + Width], h11 = Heights[k + Width + 1];
            float gx = (h10 - h00) * (1 - v) + (h11 - h01) * v;
            float gy = (h01 - h00) * (1 - u) + (h11 - h10) * u;
            float h = h00 * (1 - u) * (1 - v) + h10 * u * (1 - v) + h01 * (1 - u) * v + h11 * u * v;
            return (h, gx, gy);
        }

        bool Inside(float x, float y) => x >= 0 && y >= 0 && x < Width - 1 && y < Height - 1;

        // ------------------------------------------------------------------ brush

        void BuildBrush(int radius)
        {
            brushRadius = radius;
            brushIndices = new int[Width * Height][];
            brushWeights = new float[Width * Height][];
            var offsets = new System.Collections.Generic.List<(int dx, int dy, float w)>();
            float sum = 0;
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d > radius) continue;
                float w = 1f - d / (radius + 1e-3f);
                offsets.Add((dx, dy, w));
                sum += w;
            }
            // Weights are precomputed per cell and clipped at the map edge, but NOT renormalised: renormalising piles the
            // whole amount onto the few cells left at the border, breaking the "never deeper than the drop" limit, and
            // pits run away there (measured: 31 height units deep after 30,000 droplets on a 96² map)
            for (int j = 0; j < Height; j++)
            for (int i = 0; i < Width; i++)
            {
                var idx = new System.Collections.Generic.List<int>();
                var wts = new System.Collections.Generic.List<float>();
                float s = 0;
                foreach (var (dx, dy, w) in offsets)
                {
                    int x = i + dx, y = j + dy;
                    if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                    idx.Add(y * Width + x);
                    wts.Add(w);
                    s += w;
                }
                for (int n = 0; n < wts.Count; n++) wts[n] /= sum;
                brushIndices[j * Width + i] = idx.ToArray();
                brushWeights[j * Width + i] = wts.ToArray();
            }
        }

        // ------------------------------------------------------------------ droplets

        public void Run(int droplets)
        {
            var s = Settings;
            if (brushRadius != s.Radius) BuildBrush(Math.Max(0, s.Radius));
            for (int n = 0; n < droplets; n++)
                Droplet((float)random.NextDouble() * (Width - 1), (float)random.NextDouble() * (Height - 1));
        }

        /// <summary> Simulates one raindrop from (x, y) until it evaporates, stops or leaves the map </summary>
        public void Droplet(float x, float y)
        {
            var s = Settings;
            if (brushRadius != s.Radius) BuildBrush(Math.Max(0, s.Radius));
            Droplets++;
            float dirX = 0, dirY = 0, speed = s.StartSpeed, water = s.StartWater, sediment = 0;

            for (int step = 0; step < s.MaxSteps; step++)
            {
                int cellX = (int)x, cellY = (int)y;
                float offsetX = x - cellX, offsetY = y - cellY;
                var (h, gx, gy) = HeightAndGradient(x, y);

                // Mix the old direction with the downhill direction
                dirX = dirX * s.Inertia - gx * (1 - s.Inertia);
                dirY = dirY * s.Inertia - gy * (1 - s.Inertia);
                float length = MathF.Sqrt(dirX * dirX + dirY * dirY);
                if (length < 1e-9f) break; // perfectly flat: a puddle, the droplet stops
                dirX /= length;
                dirY /= length;
                x += dirX;
                y += dirY;

                if (!Inside(x, y))
                {
                    LostOffMap += sediment;
                    sediment = 0;
                    break;
                }

                float newH = HeightAndGradient(x, y).h;
                float deltaH = newH - h;
                float capacity = MathF.Max(-deltaH, s.MinSlope) * speed * water * s.Capacity;

                if (sediment > capacity || deltaH > 0)
                {
                    // Uphill: fill the pit behind, but never above the new position. Otherwise drop part of the excess
                    float amount = deltaH > 0 ? MathF.Min(deltaH, sediment) : (sediment - capacity) * s.DepositSpeed;
                    sediment -= amount;
                    Deposit(cellX, cellY, offsetX, offsetY, amount);
                }
                else
                {
                    // Never dig deeper than the drop to the next position, or the droplet would carve a pit
                    float amount = MathF.Min((capacity - sediment) * s.ErodeSpeed, -deltaH);
                    sediment += Erode(cellX, cellY, amount);
                }

                speed = MathF.Sqrt(MathF.Max(0f, speed * speed - deltaH * s.Gravity));
                water *= 1f - s.Evaporation;
            }

            // Whatever is still carried settles where the droplet ended
            if (sediment > 0)
            {
                if (Inside(x, y)) Deposit((int)x, (int)y, x - (int)x, y - (int)y, sediment);
                else LostOffMap += sediment;
            }
        }

        /// <summary> Bilinear deposit on the four corners of the cell </summary>
        void Deposit(int i, int j, float u, float v, float amount)
        {
            int k = j * Width + i;
            Heights[k] += amount * (1 - u) * (1 - v);
            Heights[k + 1] += amount * u * (1 - v);
            Heights[k + Width] += amount * (1 - u) * v;
            Heights[k + Width + 1] += amount * u * v;
            Deposited += amount;
        }

        /// <summary> Removes the amount spread over the brush disc, never below the base level; returns what was taken </summary>
        float Erode(int i, int j, float amount)
        {
            int c = j * Width + i;
            var idx = brushIndices[c];
            var wts = brushWeights[c];
            float taken = 0;
            for (int n = 0; n < idx.Length; n++)
            {
                float t = MathF.Min(amount * wts[n], MathF.Max(0f, Heights[idx[n]] - Settings.BaseLevel));
                Heights[idx[n]] -= t;
                taken += t;
            }
            Eroded += taken;
            return taken;
        }

        public double TotalHeight()
        {
            double sum = 0;
            foreach (float h in Heights) sum += h;
            return sum;
        }
    }
}
