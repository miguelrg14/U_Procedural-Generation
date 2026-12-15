// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace ProcGen.Earth
{
    /// <summary> Tissot's indicatrix: how a tiny circle on the globe comes out on the map </summary>
    public readonly struct Tissot
    {
        /// <summary> Largest and smallest scale (the ellipse's semi-axes for a unit circle) </summary>
        public readonly double A, B;
        /// <summary> Direction of the long axis on the map, radians from +x </summary>
        public readonly double Angle;

        public Tissot(double a, double b, double angle)
        {
            A = a;
            B = b;
            Angle = angle;
        }

        /// <summary> Area on the map over area on the globe </summary>
        public double AreaScale => A * B;
        /// <summary> Largest change of an angle, in radians: 2 asin((a − b) / (a + b)); 0 for a conformal map </summary>
        public double AngularDistortion => 2 * Math.Asin((A - B) / (A + B));
    }

    public static class Distortion
    {
        /// <summary>
        ///     Tissot ellipse from the Jacobian by central differences. Its columns are the map vectors for a step east
        ///     (divided by cos φ, the true length of a step in longitude) and a step north; the singular values of that
        ///     2 × 2 matrix are the ellipse's axes
        /// </summary>
        public static Tissot At(MapProjection p, double lon, double lat, double h = 1e-5)
        {
            p.Forward(lon + h, lat, out double xe, out double ye);
            p.Forward(lon - h, lat, out double xw, out double yw);
            p.Forward(lon, lat + h, out double xn, out double yn);
            p.Forward(lon, lat - h, out double xs, out double ys);
            double cos = Math.Cos(lat);
            double a = (xe - xw) / (2 * h * cos), c = (ye - yw) / (2 * h * cos);
            double b = (xn - xs) / (2 * h), d = (yn - ys) / (2 * h);

            // Singular values of [[a, b], [c, d]] in closed form
            double s1 = a * a + b * b + c * c + d * d;
            double det = Math.Abs(a * d - b * c);
            double root = Math.Sqrt(Math.Max(0, s1 * s1 / 4 - det * det));
            double major = Math.Sqrt(s1 / 2 + root), minor = Math.Sqrt(Math.Max(0, s1 / 2 - root));
            // Long axis: eigenvector of J Jᵀ for the larger eigenvalue
            double p11 = a * a + b * b, p12 = a * c + b * d;
            double angle = Math.Atan2(major * major - p11, p12);
            if (Math.Abs(p12) < 1e-12) angle = p11 >= c * c + d * d ? 0 : Math.PI / 2;
            return new Tissot(major, minor, angle);
        }

        /// <summary>
        ///     Area of a ring of (lon, lat) degrees on the unit sphere, by summing (λ₂ − λ₁)(2 + sin φ₁ + sin φ₂) / 2
        ///     over its edges: exact for edges along parallels, and within a fraction of a percent for the short
        ///     edges of real coastlines
        /// </summary>
        public static double SphericalArea(IReadOnlyList<(float lon, float lat)> ring)
        {
            double sum = 0;
            const double d = Math.PI / 180;
            for (int i = 0; i < ring.Count; i++)
            {
                var p = ring[i];
                var q = ring[(i + 1) % ring.Count];
                double dl = (q.lon - p.lon) * d;
                if (dl > Math.PI) dl -= 2 * Math.PI;
                if (dl < -Math.PI) dl += 2 * Math.PI;
                sum += dl * (2 + Math.Sin(p.lat * d) + Math.Sin(q.lat * d));
            }
            return Math.Abs(sum) / 2;
        }

        /// <summary> Area of the same ring on the map (shoelace); NaN if any point is off the map </summary>
        public static double MapArea(MapProjection projection, IReadOnlyList<(float lon, float lat)> ring)
        {
            const double d = Math.PI / 180;
            double sum = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                var p = ring[i];
                var q = ring[(i + 1) % ring.Count];
                if (!projection.Forward(p.lon * d, p.lat * d, out double x1, out double y1)) return double.NaN;
                projection.Forward(q.lon * d, q.lat * d, out double x2, out double y2);
                sum += x1 * y2 - x2 * y1;
            }
            return Math.Abs(sum) / 2;
        }
    }
}
