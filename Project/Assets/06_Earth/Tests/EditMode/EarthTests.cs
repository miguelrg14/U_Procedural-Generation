// Miguel Rodríguez Gallego
using System;
using NUnit.Framework;
using UnityEngine;

namespace ProcGen.Earth.Tests
{
    public class EarthTests
    {
        const double Deg = Math.PI / 180;

        static EarthData Data() => EarthData.Load(
            Resources.Load<TextAsset>("ProcGen-EarthHeight").bytes,
            Resources.Load<TextAsset>("ProcGen-EarthCountries").bytes);

        [Test]
        public void EveryProjectionRoundTrips()
        {
            var random = new System.Random(1);
            foreach (Projection kind in Enum.GetValues(typeof(Projection)))
            {
                var p = new MapProjection(kind, 0.3, 0.6);
                for (int i = 0; i < 500; i++)
                {
                    double lon = (random.NextDouble() * 2 - 1) * Math.PI * 0.98, lat = (random.NextDouble() * 2 - 1) * Math.PI / 2 * 0.9;
                    if (!p.Forward(lon, lat, out double x, out double y)) continue;
                    Assert.IsTrue(p.Inverse(x, y, out double lon2, out double lat2), $"{kind}");
                    Assert.AreEqual(lat, lat2, 1e-9, $"{kind}");
                    Assert.AreEqual(0, Math.IEEERemainder(lon2 - lon, 2 * Math.PI), 1e-9, $"{kind}");
                }
            }
        }

        [Test]
        public void KnownValues()
        {
            new MapProjection(Projection.Mercator).Forward(0, 45 * Deg, out _, out double y);
            Assert.AreEqual(Math.Log(Math.Tan(67.5 * Deg)), y, 1e-12);
            new MapProjection(Projection.Mollweide).Forward(0, 90 * Deg, out _, out y);
            Assert.AreEqual(Math.Sqrt(2), y, 1e-9);
            var equalEarth = new MapProjection(Projection.EqualEarth);
            Assert.AreEqual(2.70663, equalEarth.Extent.w, 1e-4);
            Assert.AreEqual(1.31736, equalEarth.Extent.h, 1e-4);
            Assert.IsFalse(new MapProjection(Projection.Orthographic, 0, 0).Forward(Math.PI, 0, out _, out _), "far side hidden");
        }

        [Test]
        public void EqualAreaProjectionsKeepAreaAndMercatorKeepsAngles()
        {
            foreach (var kind in new[] { Projection.LambertCylindrical, Projection.Mollweide, Projection.EqualEarth })
                for (int lat = -75; lat <= 75; lat += 15)
                    Assert.AreEqual(1.0, Distortion.At(new MapProjection(kind), 0.4, lat * Deg).AreaScale, 1e-4, $"{kind} at {lat}°");

            var mercator = new MapProjection(Projection.Mercator);
            for (int lat = -75; lat <= 75; lat += 15)
            {
                var t = Distortion.At(mercator, 0.4, lat * Deg);
                Assert.AreEqual(t.A, t.B, 1e-4 * t.A, "conformal: circles stay circles");
                Assert.AreEqual(1 / Math.Pow(Math.Cos(lat * Deg), 2), t.AreaScale, 1e-3 * t.AreaScale);
            }

            // Plate carrée at 60°: east-west stretched by 1 / cos 60° = 2, north-south true
            var plate = Distortion.At(new MapProjection(Projection.Equirectangular), 0.4, 60 * Deg);
            Assert.AreEqual(2.0, plate.A, 1e-4);
            Assert.AreEqual(1.0, plate.B, 1e-4);
        }

        [Test]
        public void TheDataLoadsWhereTheWorldIs()
        {
            var data = Data();
            Assert.AreEqual(1024, data.Width);
            Assert.AreEqual(512, data.Height);
            Assert.AreEqual(177, data.Countries.Count);
            Assert.AreEqual(0f, data.Sample(-30, 0), 1e-6f, "mid-Atlantic is sea");
            Assert.Greater(data.Sample(86.9, 28), 0.8f, "the Himalaya near Everest");
            Assert.Greater(data.Sample(-68, -22), 0.6f, "the Altiplano");
            Assert.Less(data.Sample(5, 52), 0.05f, "the Netherlands");
        }

        [Test]
        public void GreenlandIsAboutTheSizeOfCongoExceptOnMercator()
        {
            var data = Data();
            var greenland = EarthData.Mainland(data.Find("Greenland"));
            var congo = EarthData.Mainland(data.Find("Dem. Rep. Congo"));
            double km2 = 6371.0 * 6371.0;
            // Official areas: 2.166 and 2.345 million km²; the 1:110m outlines are coarse, so allow 3 %
            Assert.AreEqual(2.166e6, Distortion.SphericalArea(greenland) * km2, 0.03 * 2.166e6);
            Assert.AreEqual(2.345e6, Distortion.SphericalArea(congo) * km2, 0.03 * 2.345e6);

            double truth = Distortion.SphericalArea(greenland) / Distortion.SphericalArea(congo);
            foreach (var kind in new[] { Projection.LambertCylindrical, Projection.Mollweide, Projection.EqualEarth })
            {
                var p = new MapProjection(kind);
                Assert.AreEqual(truth, Distortion.MapArea(p, greenland) / Distortion.MapArea(p, congo), 0.01 * truth, $"{kind}");
            }
            var mercator = new MapProjection(Projection.Mercator);
            Assert.Greater(Distortion.MapArea(mercator, greenland) / Distortion.MapArea(mercator, congo), 10 * truth);
        }
    }
}
