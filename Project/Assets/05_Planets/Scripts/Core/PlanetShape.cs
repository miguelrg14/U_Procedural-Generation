// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;
using ProcGen.Isosurfaces;

namespace ProcGen.Planets
{
    public struct Crater
    {
        public Vector3 Center; // unit direction
        public float Radius;   // in radians of arc (chord, for small craters the same)
    }

    public sealed class PlanetSettings
    {
        public int Seed = 1;

        // Continents: low-frequency fBm pushed down by the ocean bias, so part of the planet sits below sea level
        public float ContinentFrequency = 1.2f, ContinentHeight = 0.05f, OceanBias = 0.05f;
        public bool HasOcean = true;

        // Mountains: ridged noise, only where the continents rise above the sea
        public float RidgeFrequency = 3.5f, RidgeHeight = 0.04f;

        // Small hills everywhere
        public float HillFrequency = 12f, HillHeight = 0.004f;

        // Craters, sized by a power law: many small, few large
        public int CraterCount;
        public float CraterMinRadius = 0.02f, CraterMaxRadius = 0.35f, CraterSizeExponent = 2.2f;
        public float CraterDepth = 0.25f, CraterRimHeight = 0.12f, CraterRimWidth = 0.35f, CraterFloor = 0.65f;

        public Palette Palette = Palette.Earth;
    }

    public enum Palette { Earth, Moon, Alien }

    /// <summary> Elevation of the planet's surface above its base radius, as a function of direction </summary>
    public sealed class PlanetShape
    {
        public readonly PlanetSettings Settings;
        public readonly Crater[] Craters;
        readonly Noise3D continents, ridges, hills;

        public PlanetShape(PlanetSettings settings)
        {
            Settings = settings;
            continents = new Noise3D(settings.Seed);
            ridges = new Noise3D(settings.Seed + 101);
            hills = new Noise3D(settings.Seed + 202);
            Craters = MakeCraters(settings);
        }

        /// <summary>
        ///     Crater radii from a truncated power law, N(&gt;r) ∝ r^(−exponent), by inverting its distribution;
        ///     centres uniform on the sphere (a normalised Gaussian vector)
        /// </summary>
        static Crater[] MakeCraters(PlanetSettings s)
        {
            var random = new Random(s.Seed * 7919 + 13);
            var craters = new Crater[s.CraterCount];
            double a = Math.Pow(s.CraterMinRadius, -s.CraterSizeExponent), b = Math.Pow(s.CraterMaxRadius, -s.CraterSizeExponent);
            for (int c = 0; c < craters.Length; c++)
            {
                double u = random.NextDouble();
                float radius = (float)Math.Pow(a + u * (b - a), -1.0 / s.CraterSizeExponent);
                Vector3 direction;
                do
                {
                    direction = new Vector3(Gaussian(random), Gaussian(random), Gaussian(random));
                } while (direction.LengthSquared() < 1e-8f);
                craters[c] = new Crater { Center = Vector3.Normalize(direction), Radius = radius };
            }
            return craters;
        }

        static float Gaussian(Random random)
        {
            double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }

        static float SmoothMax(float a, float b, float k)
        {
            float h = Math.Clamp(0.5f + 0.5f * (a - b) / k, 0f, 1f);
            return b + (a - b) * h + k * h * (1f - h);
        }

        /// <summary>
        ///     One crater's profile at x = distance / radius: a bowl x² − 1 whose bottom is cut flat by a smooth max
        ///     at the floor level, plus a Gaussian rim just outside the edge. In units of the crater radius
        /// </summary>
        public float CraterProfile(float x)
        {
            var s = Settings;
            float bowl = (x * x - 1f) * s.CraterDepth;
            float floor = -s.CraterFloor * s.CraterDepth;
            // Outside the edge the bowl turns positive; the min ends it there, and the rim takes over
            float shape = MathF.Min(SmoothMax(bowl, floor, 0.1f * s.CraterDepth), 0f);
            float rim = s.CraterRimHeight * MathF.Exp(-MathF.Pow((x - 1f) / s.CraterRimWidth, 2f));
            return shape + rim;
        }

        public float Continents(Vector3 p) => continents.Fbm(p * Settings.ContinentFrequency, 5) - Settings.OceanBias;

        /// <summary> Elevation for a unit direction </summary>
        public float Height(Vector3 p)
        {
            var s = Settings;
            float continent = Continents(p);
            float h = continent * s.ContinentHeight / 0.5f;

            // Ridges: 1 − |n| makes sharp crests; squared to narrow them. Faded in only above the sea
            float ridge = 0, amplitude = 1, total = 0;
            var q = p * s.RidgeFrequency;
            for (int o = 0; o < 4; o++)
            {
                float r = 1f - MathF.Abs(ridges.Sample(q));
                ridge += r * r * amplitude;
                total += amplitude;
                q *= 2.1f;
                amplitude *= 0.5f;
            }
            float land = Math.Clamp(continent * 8f, 0f, 1f);
            h += ridge / total * s.RidgeHeight * land;

            h += hills.Fbm(p * s.HillFrequency, 3) * s.HillHeight;

            if (Craters.Length > 0) h += CraterHeight(p);
            return h;
        }

        public float CraterHeight(Vector3 p)
        {
            float sum = 0;
            foreach (var c in Craters)
            {
                float reach = c.Radius * (1f + 4f * Settings.CraterRimWidth);
                // Chord length ≈ arc for the sizes used; a cheap dot test rejects far craters first
                float d2 = Vector3.DistanceSquared(p, c.Center);
                if (d2 > reach * reach) continue;
                // Scale depth with radius, so big craters are deeper but flatter relative to their size
                sum += CraterProfile(MathF.Sqrt(d2) / c.Radius) * c.Radius * 0.6f;
            }
            return sum;
        }
    }
}
