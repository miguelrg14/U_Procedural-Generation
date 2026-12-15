// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.IO;

namespace ProcGen.Earth
{
    public sealed class Country
    {
        public string Name;
        /// <summary> Outer rings in (longitude, latitude) degrees </summary>
        public List<List<(float lon, float lat)>> Rings = new List<List<(float, float)>>();
    }

    /// <summary>
    ///     The real Earth: NASA's topography averaged to 1024 × 512 (equirectangular, 0 = sea level, highest = 1),
    ///     and Natural Earth's 1:110m country outlines. Files built by Tools/EarthData from the public-domain sources
    /// </summary>
    public sealed class EarthData
    {
        public int Width, Height;
        public float[] Heights; // row 0 at the north pole, column 0 at longitude −180°
        public readonly List<Country> Countries = new List<Country>();

        public static EarthData Load(byte[] heights, byte[] countries)
        {
            var data = new EarthData();
            using (var reader = new BinaryReader(new MemoryStream(heights)))
            {
                data.Width = reader.ReadInt32();
                data.Height = reader.ReadInt32();
                data.Heights = new float[data.Width * data.Height];
                var raw = new ushort[data.Heights.Length];
                ushort highest = 1;
                for (int i = 0; i < raw.Length; i++)
                {
                    raw[i] = reader.ReadUInt16();
                    if (raw[i] > highest) highest = raw[i];
                }
                for (int i = 0; i < raw.Length; i++) data.Heights[i] = raw[i] / (float)highest;
            }
            using (var reader = new BinaryReader(new MemoryStream(countries)))
            {
                int count = reader.ReadInt32();
                for (int c = 0; c < count; c++)
                {
                    var country = new Country { Name = reader.ReadString() };
                    int rings = reader.ReadInt32();
                    for (int r = 0; r < rings; r++)
                    {
                        int n = reader.ReadInt32();
                        var ring = new List<(float, float)>(n);
                        for (int k = 0; k < n; k++) ring.Add((reader.ReadSingle(), reader.ReadSingle()));
                        country.Rings.Add(ring);
                    }
                    data.Countries.Add(country);
                }
            }
            return data;
        }

        /// <summary> Bilinear height at (longitude, latitude) in degrees, wrapping round in longitude </summary>
        public float Sample(double lonDegrees, double latDegrees)
        {
            double fx = (lonDegrees + 180) / 360 * Width - 0.5;
            double fy = (90 - latDegrees) / 180 * Height - 0.5;
            fy = Math.Clamp(fy, 0, Height - 1);
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            double u = fx - x0, v = fy - y0;
            int y1 = Math.Min(y0 + 1, Height - 1);
            int Wrap(int x) => ((x % Width) + Width) % Width;
            float H(int x, int y) => Heights[y * Width + Wrap(x)];
            double top = H(x0, y0) * (1 - u) + H(x0 + 1, y0) * u;
            double bottom = H(x0, y1) * (1 - u) + H(x0 + 1, y1) * u;
            return (float)(top * (1 - v) + bottom * v);
        }

        public Country Find(string name) => Countries.Find(c => c.Name == name);

        /// <summary> A country's largest ring by area on the sphere: its mainland </summary>
        public static List<(float lon, float lat)> Mainland(Country country)
        {
            List<(float, float)> best = null;
            double bestArea = -1;
            foreach (var ring in country.Rings)
            {
                double area = Distortion.SphericalArea(ring);
                if (area > bestArea) { bestArea = area; best = ring; }
            }
            return best;
        }
    }
}
