// Miguel Rodríguez Gallego
using System;

namespace ProcGen.Earth
{
    public enum Projection
    {
        Equirectangular,
        Mercator,
        LambertCylindrical,
        Mollweide,
        EqualEarth,
        Orthographic,
        AzimuthalEquidistant,
    }

    /// <summary>
    ///     Map projections on the unit sphere, forward (longitude, latitude in radians → map x, y) and inverse.
    ///     The azimuthal ones are centred on (CenterLon, CenterLat).
    /// </summary>
    public sealed class MapProjection
    {
        public Projection Kind;
        public double CenterLon, CenterLat;

        /// <summary> Mercator runs to infinity at the poles; it is cut at the latitude where y = ±π, so the map is square </summary>
        public const double MercatorLimit = 1.4844222297453324; // 85.0511°

        // Equal Earth polynomial (Šavrič, Patterson and Jenny, 2018)
        const double A1 = 1.340264, A2 = -0.081106, A3 = 0.000893, A4 = 0.003796;
        static readonly double M = Math.Sqrt(3) / 2;

        public MapProjection(Projection kind, double centerLon = 0, double centerLat = 0)
        {
            Kind = kind;
            CenterLon = centerLon;
            CenterLat = centerLat;
        }

        public bool IsEqualArea => Kind == Projection.LambertCylindrical || Kind == Projection.Mollweide || Kind == Projection.EqualEarth;

        /// <summary> Half extents of the map: x in [−W, W], y in [−H, H] </summary>
        public (double w, double h) Extent => Kind switch
        {
            Projection.Equirectangular => (Math.PI, Math.PI / 2),
            Projection.Mercator => (Math.PI, Math.PI),
            Projection.LambertCylindrical => (Math.PI, 1),
            Projection.Mollweide => (2 * Math.Sqrt(2), Math.Sqrt(2)),
            Projection.EqualEarth => (2 * Math.Sqrt(3) * Math.PI / (3 * A1), EqualEarthY(Math.PI / 3)),
            Projection.Orthographic => (1, 1),
            _ => (Math.PI, Math.PI),
        };

        static double Wrap(double lon)
        {
            lon = (lon + Math.PI) % (2 * Math.PI);
            if (lon < 0) lon += 2 * Math.PI;
            return lon - Math.PI;
        }

        static double EqualEarthY(double t) => t * (A1 + t * t * (A2 + t * t * t * t * (A3 + A4 * t * t)));

        /// <summary> Map position of a point; false when the projection does not show it (the far side of a globe) </summary>
        public bool Forward(double lon, double lat, out double x, out double y)
        {
            x = y = 0;
            switch (Kind)
            {
                case Projection.Equirectangular:
                    x = Wrap(lon); y = lat;
                    return true;

                case Projection.Mercator:
                    if (Math.Abs(lat) > MercatorLimit) return false;
                    x = Wrap(lon); y = Math.Log(Math.Tan(Math.PI / 4 + lat / 2));
                    return true;

                case Projection.LambertCylindrical:
                    x = Wrap(lon); y = Math.Sin(lat);
                    return true;

                case Projection.Mollweide:
                {
                    // 2θ + sin 2θ = π sin φ, by Newton's method (starting at θ = φ converges in a few steps)
                    double target = Math.PI * Math.Sin(lat), theta = lat;
                    for (int i = 0; i < 30; i++)
                    {
                        double f = 2 * theta + Math.Sin(2 * theta) - target;
                        double df = 2 + 2 * Math.Cos(2 * theta);
                        if (Math.Abs(df) < 1e-12) break;
                        double step = f / df;
                        theta -= step;
                        if (Math.Abs(step) < 1e-12) break;
                    }
                    x = 2 * Math.Sqrt(2) / Math.PI * Wrap(lon) * Math.Cos(theta);
                    y = Math.Sqrt(2) * Math.Sin(theta);
                    return true;
                }

                case Projection.EqualEarth:
                {
                    double t = Math.Asin(M * Math.Sin(lat)), t2 = t * t, t6 = t2 * t2 * t2;
                    x = 2 * Math.Sqrt(3) * Wrap(lon) * Math.Cos(t) / (3 * (9 * A4 * t6 * t2 + 7 * A3 * t6 + 3 * A2 * t2 + A1));
                    y = EqualEarthY(t);
                    return true;
                }

                case Projection.Orthographic:
                {
                    double dl = lon - CenterLon;
                    double cosC = Math.Sin(CenterLat) * Math.Sin(lat) + Math.Cos(CenterLat) * Math.Cos(lat) * Math.Cos(dl);
                    x = Math.Cos(lat) * Math.Sin(dl);
                    y = Math.Cos(CenterLat) * Math.Sin(lat) - Math.Sin(CenterLat) * Math.Cos(lat) * Math.Cos(dl);
                    return cosC >= 0;
                }

                default: // azimuthal equidistant: distance from the centre kept true
                {
                    double dl = lon - CenterLon;
                    double cosC = Math.Clamp(Math.Sin(CenterLat) * Math.Sin(lat) + Math.Cos(CenterLat) * Math.Cos(lat) * Math.Cos(dl), -1, 1);
                    double c = Math.Acos(cosC);
                    if (c > Math.PI - 1e-6) return false; // the antipode is the whole outer circle
                    double k = c < 1e-9 ? 1 : c / Math.Sin(c);
                    x = k * Math.Cos(lat) * Math.Sin(dl);
                    y = k * (Math.Cos(CenterLat) * Math.Sin(lat) - Math.Sin(CenterLat) * Math.Cos(lat) * Math.Cos(dl));
                    return true;
                }
            }
        }

        /// <summary> The point a map position shows; false outside the map </summary>
        public bool Inverse(double x, double y, out double lon, out double lat)
        {
            lon = lat = 0;
            var (w, h) = Extent;
            switch (Kind)
            {
                case Projection.Equirectangular:
                    if (Math.Abs(x) > w || Math.Abs(y) > h) return false;
                    lon = x; lat = y;
                    return true;

                case Projection.Mercator:
                    if (Math.Abs(x) > w || Math.Abs(y) > h) return false;
                    lon = x; lat = 2 * Math.Atan(Math.Exp(y)) - Math.PI / 2;
                    return true;

                case Projection.LambertCylindrical:
                    if (Math.Abs(x) > w || Math.Abs(y) > 1) return false;
                    lon = x; lat = Math.Asin(y);
                    return true;

                case Projection.Mollweide:
                {
                    if (Math.Abs(y) > Math.Sqrt(2)) return false;
                    double theta = Math.Asin(y / Math.Sqrt(2));
                    double cosT = Math.Cos(theta);
                    if (cosT < 1e-12) { lon = 0; lat = Math.Sign(y) * Math.PI / 2; return true; }
                    lon = Math.PI * x / (2 * Math.Sqrt(2) * cosT);
                    if (Math.Abs(lon) > Math.PI) return false;
                    lat = Math.Asin(Math.Clamp((2 * theta + Math.Sin(2 * theta)) / Math.PI, -1, 1));
                    return true;
                }

                case Projection.EqualEarth:
                {
                    if (Math.Abs(y) > h) return false;
                    // Newton on the polynomial for y(θ)
                    double t = y / A1;
                    for (int i = 0; i < 30; i++)
                    {
                        double t2 = t * t, t6 = t2 * t2 * t2;
                        double f = EqualEarthY(t) - y;
                        double df = A1 + 3 * A2 * t2 + 7 * A3 * t6 + 9 * A4 * t6 * t2;
                        double step = f / df;
                        t -= step;
                        if (Math.Abs(step) < 1e-12) break;
                    }
                    double u2 = t * t, u6 = u2 * u2 * u2;
                    lon = 3 * x * (9 * A4 * u6 * u2 + 7 * A3 * u6 + 3 * A2 * u2 + A1) / (2 * Math.Sqrt(3) * Math.Cos(t));
                    if (Math.Abs(lon) > Math.PI) return false;
                    lat = Math.Asin(Math.Clamp(Math.Sin(t) / M, -1, 1));
                    return true;
                }

                default:
                {
                    double rho = Math.Sqrt(x * x + y * y);
                    double c;
                    if (Kind == Projection.Orthographic)
                    {
                        if (rho > 1) return false;
                        c = Math.Asin(rho);
                    }
                    else
                    {
                        if (rho > Math.PI) return false;
                        c = rho;
                    }
                    if (rho < 1e-12) { lon = CenterLon; lat = CenterLat; return true; }
                    double sinC = Math.Sin(c), cosC = Math.Cos(c);
                    lat = Math.Asin(Math.Clamp(cosC * Math.Sin(CenterLat) + y * sinC * Math.Cos(CenterLat) / rho, -1, 1));
                    lon = Wrap(CenterLon + Math.Atan2(x * sinC, rho * cosC * Math.Cos(CenterLat) - y * sinC * Math.Sin(CenterLat)));
                    return true;
                }
            }
        }
    }
}
