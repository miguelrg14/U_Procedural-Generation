// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using ProcGen.Shared;

namespace ProcGen.Earth
{
    /// <summary> The real Earth through seven map projections, with Tissot's ellipses and measured distortion </summary>
    [DemoScene("EA_Earth")]
    public class EarthDemo : MonoBehaviour
    {
        const double Deg = Math.PI / 180;

        EarthData data;
        Color32[] lonLatColours; // the shaded map, equirectangular, row 0 at the north
        MapProjection projection = new MapProjection(Projection.Mollweide, 10 * Deg, 30 * Deg);
        Projection drawnKind = (Projection)(-1);
        double drawnLon = double.NaN, drawnLat = double.NaN;

        bool showGraticule = true, showCountries = true, showTissot = true;
        TextureQuad map;
        ShapeBatch shapes;
        Camera2D camera2D;
        Camera cam;

        // Measured once per projection
        double greenlandToCongoTrue, greenlandToCongoMap, areaScaleMin, areaScaleMax, angularMax;
        List<(float lon, float lat)> greenland, congo;

        bool hover;
        double hoverLon, hoverLat;
        Tissot hoverTissot;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                cam.backgroundColor = new Color32(9, 11, 17, 255);
            }
            var heights = Resources.Load<TextAsset>("ProcGen-EarthHeight");
            var countries = Resources.Load<TextAsset>("ProcGen-EarthCountries");
            data = EarthData.Load(heights.bytes, countries.bytes);
            greenland = EarthData.Mainland(data.Find("Greenland"));
            congo = EarthData.Mainland(data.Find("Dem. Rep. Congo"));
            greenlandToCongoTrue = Distortion.SphericalArea(greenland) / Distortion.SphericalArea(congo);
            ShadeMap();

            // -earthProjection mercator|globe|... picks the first view (used for screenshots)
            var args = Environment.GetCommandLineArgs();
            for (int a = 0; a + 1 < args.Length; a++)
                if (args[a] == "-earthProjection" && Enum.TryParse(args[a + 1], true, out Projection kind)) projection.Kind = kind;
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            map?.Dispose();
        }

        // ------------------------------------------------------------------ the shaded map, once

        /// <summary> Hypsometric colours by height, lit from the north-west by the slope of the data itself </summary>
        void ShadeMap()
        {
            int w = data.Width, h = data.Height;
            lonLatColours = new Color32[w * h];
            var stops = new[]
            {
                (0.00f, new Color(0.35f, 0.55f, 0.32f)),
                (0.10f, new Color(0.55f, 0.66f, 0.38f)),
                (0.25f, new Color(0.78f, 0.72f, 0.48f)),
                (0.45f, new Color(0.62f, 0.48f, 0.34f)),
                (0.70f, new Color(0.55f, 0.5f, 0.48f)),
                (0.85f, new Color(0.95f, 0.95f, 0.97f)),
            };
            Parallel.For(0, h, y =>
            {
                double lat = 90 - (y + 0.5) * 180.0 / h;
                double cosLat = Math.Max(0.05, Math.Cos(lat * Deg));
                for (int x = 0; x < w; x++)
                {
                    float v = data.Heights[y * w + x];
                    Color c;
                    if (v <= 0f)
                    {
                        // No bathymetry in this data set: a plain ocean, a little darker toward the poles
                        c = Color.Lerp(new Color(0.1f, 0.25f, 0.45f), new Color(0.07f, 0.15f, 0.3f), (float)Math.Abs(lat) / 90f);
                    }
                    else
                    {
                        c = stops[stops.Length - 1].Item2;
                        for (int s = 0; s + 1 < stops.Length; s++)
                            if (v < stops[s + 1].Item1)
                            {
                                c = Color.Lerp(stops[s].Item2, stops[s + 1].Item2, Mathf.InverseLerp(stops[s].Item1, stops[s + 1].Item1, v));
                                break;
                            }
                        // Slope: east-west steps shrink with cos(latitude)
                        float east = data.Heights[y * w + (x + 1) % w], west = data.Heights[y * w + (x + w - 1) % w];
                        float north = data.Heights[Math.Max(0, y - 1) * w + x], south = data.Heights[Math.Min(h - 1, y + 1) * w + x];
                        float dx = (float)((east - west) / cosLat), dy = north - south;
                        float shade = Mathf.Clamp(1f + 5f * (-dx + dy) * 0.5f, 0.55f, 1.35f);
                        c *= shade;
                    }
                    c.a = 1f;
                    lonLatColours[y * w + x] = c;
                }
            });
        }

        Color32 LookUp(double lon, double lat)
        {
            int w = data.Width, h = data.Height;
            int x = (int)((lon / Deg + 180) / 360 * w);
            int y = (int)((90 - lat / Deg) / 180 * h);
            x = ((x % w) + w) % w;
            y = Math.Clamp(y, 0, h - 1);
            return lonLatColours[y * w + x];
        }

        // ------------------------------------------------------------------ reprojection

        void Reproject()
        {
            drawnKind = projection.Kind;
            drawnLon = projection.CenterLon;
            drawnLat = projection.CenterLat;
            var (ew, eh) = projection.Extent;
            int pw = projection.Kind == Projection.Orthographic || projection.Kind == Projection.AzimuthalEquidistant ? 720 : 1024;
            int ph = Math.Max(1, (int)Math.Round(pw * eh / ew));
            var rect = new Rect((float)-ew, (float)-eh, (float)(2 * ew), (float)(2 * eh));
            if (map == null || map.Width != pw || map.Height != ph)
            {
                map?.Dispose();
                map = new TextureQuad(pw, ph, rect);
            }
            map.WorldRect = rect;
            if (camera2D != null) camera2D.View = new Rect(rect.x - 0.1f, rect.y - 0.1f, rect.width + 0.2f, rect.height + 0.2f);

            var pixels = map.Pixels;
            var p = projection;
            var empty = new Color32(9, 11, 17, 255); // the texture is opaque: off-map pixels take the background colour
            Parallel.For(0, ph, j =>
            {
                double y = -eh + (j + 0.5) / ph * 2 * eh;
                for (int i = 0; i < pw; i++)
                {
                    double x = -ew + (i + 0.5) / pw * 2 * ew;
                    pixels[j * pw + i] = p.Inverse(x, y, out double lon, out double lat) ? LookUp(lon, lat) : empty;
                }
            });
            map.Upload();
            Measure();
        }

        /// <summary> Area scale and angular distortion over a grid of the visible globe, and Greenland against Congo </summary>
        void Measure()
        {
            areaScaleMin = double.MaxValue;
            areaScaleMax = 0;
            angularMax = 0;
            for (int lat = -75; lat <= 75; lat += 5)
            for (int lon = -175; lon <= 175; lon += 5)
            {
                if (!projection.Forward(lon * Deg, lat * Deg, out _, out _)) continue;
                var t = Distortion.At(projection, lon * Deg, lat * Deg);
                if (double.IsNaN(t.A) || t.B < 1e-9) continue;
                areaScaleMin = Math.Min(areaScaleMin, t.AreaScale);
                areaScaleMax = Math.Max(areaScaleMax, t.AreaScale);
                angularMax = Math.Max(angularMax, t.AngularDistortion);
            }
            double g = Distortion.MapArea(projection, greenland), c = Distortion.MapArea(projection, congo);
            greenlandToCongoMap = double.IsNaN(g) || double.IsNaN(c) ? double.NaN : g / c;
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            bool azimuthal = projection.Kind == Projection.Orthographic || projection.Kind == Projection.AzimuthalEquidistant;
            if (azimuthal && LabInput.LeftHeld && !LabInput.MouseOverPanel)
            {
                // Drag the globe round: one map unit of drag turns it by about one radian
                var delta = LabInput.MouseDelta * (2f * cam.orthographicSize / Mathf.Max(1, Screen.height));
                projection.CenterLon -= delta.x;
                projection.CenterLat = Math.Clamp(projection.CenterLat - delta.y, -89.9 * Deg, 89.9 * Deg);
            }
            if (projection.Kind != drawnKind || projection.CenterLon != drawnLon || projection.CenterLat != drawnLat) Reproject();

            hover = false;
            if (cam != null && !LabInput.MouseOverPanel)
            {
                Vector3 world = cam.ScreenToWorldPoint(LabInput.MousePosition);
                if (projection.Inverse(world.x, world.y, out hoverLon, out hoverLat))
                {
                    hover = true;
                    hoverTissot = Distortion.At(projection, hoverLon, hoverLat);
                }
            }
        }

        readonly List<Vector3> line = new List<Vector3>(256);

        /// <summary> Draws a path of (lon, lat) degrees, lifting the pen where it leaves the map or jumps across a seam </summary>
        void Path(IReadOnlyList<(float lon, float lat)> points, Color color, bool closed)
        {
            var (ew, _) = projection.Extent;
            line.Clear();
            int count = points.Count + (closed ? 1 : 0);
            Vector3 previous = default;
            for (int k = 0; k < count; k++)
            {
                var (lon, lat) = points[k % points.Count];
                if (!projection.Forward(lon * Deg, lat * Deg, out double x, out double y))
                {
                    Flush(color);
                    continue;
                }
                var point = new Vector3((float)x, (float)y, -0.05f);
                if (line.Count > 0 && Mathf.Abs(point.x - previous.x) > ew * 0.5f) Flush(color);
                line.Add(point);
                previous = point;
            }
            Flush(color);
        }

        void Flush(Color color)
        {
            if (line.Count > 1) shapes.Polyline(line, color);
            line.Clear();
        }

        readonly List<(float lon, float lat)> scratch = new List<(float, float)>(200);

        void LateUpdate()
        {
            if (map == null) return;
            map.Render();
            shapes.Clear();

            if (showGraticule)
            {
                var grid = new Color(1f, 1f, 1f, 0.18f);
                for (int lon = -180; lon <= 180; lon += 30)
                {
                    scratch.Clear();
                    for (float lat = -90; lat <= 90; lat += 2) scratch.Add((lon, lat));
                    Path(scratch, grid, false);
                }
                for (int lat = -60; lat <= 60; lat += 30)
                {
                    scratch.Clear();
                    for (float lon = -180; lon <= 180; lon += 2) scratch.Add((lon, lat));
                    Path(scratch, lat == 0 ? new Color(1f, 1f, 1f, 0.35f) : grid, false);
                }
            }

            if (showCountries)
            {
                var border = new Color(0.05f, 0.06f, 0.08f, 0.55f);
                foreach (var country in data.Countries)
                    foreach (var ring in country.Rings)
                        Path(ring, border, true);
                Path(greenland, new Color(1f, 0.55f, 0.3f), true);
                Path(congo, new Color(1f, 0.55f, 0.3f), true);
            }

            if (showTissot)
            {
                // Each ellipse is what a circle of 5° radius on the globe becomes
                var ellipse = new Color(1f, 0.85f, 0.3f, 0.9f);
                const float r = (float)(5 * Deg);
                for (int lat = -60; lat <= 60; lat += 30)
                for (int lon = -150; lon <= 180; lon += 30)
                {
                    if (!projection.Forward(lon * Deg, lat * Deg, out double cx, out double cy)) continue;
                    var t = Distortion.At(projection, lon * Deg, lat * Deg);
                    if (double.IsNaN(t.A) || t.A > 20) continue;
                    line.Clear();
                    float ca = (float)Math.Cos(t.Angle), sa = (float)Math.Sin(t.Angle);
                    for (int s = 0; s <= 32; s++)
                    {
                        float u = s / 32f * Mathf.PI * 2f;
                        float ex = (float)t.A * r * Mathf.Cos(u), ey = (float)t.B * r * Mathf.Sin(u);
                        line.Add(new Vector3((float)cx + ex * ca - ey * sa, (float)cy + ex * sa + ey * ca, -0.1f));
                    }
                    Flush(ellipse);
                }
            }
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        static readonly Projection[] Cylindrical = { Projection.Equirectangular, Projection.Mercator, Projection.LambertCylindrical };
        static readonly Projection[] Others = { Projection.Mollweide, Projection.EqualEarth, Projection.Orthographic, Projection.AzimuthalEquidistant };

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Earth from Data", "Real elevation and borders through seven projections");

            PanelGUI.Header("Projection");
            int a = PanelGUI.Toolbar(Array.IndexOf(Cylindrical, projection.Kind), new[] { "Plate", "Mercator", "Lambert" });
            if (a >= 0) projection.Kind = Cylindrical[a];
            int b = PanelGUI.Toolbar(Array.IndexOf(Others, projection.Kind), new[] { "Mollw.", "Eq. Earth", "Globe", "Azim." });
            if (b >= 0) projection.Kind = Others[b];
            if (projection.Kind == Projection.Orthographic || projection.Kind == Projection.AzimuthalEquidistant)
            {
                PanelGUI.Muted("Left drag turns the globe");
                projection.CenterLon = PanelGUI.Slider("Centre longitude", (float)(projection.CenterLon / Deg), -180f, 180f, "0") * Deg;
                projection.CenterLat = PanelGUI.Slider("Centre latitude", (float)(projection.CenterLat / Deg), -89f, 89f, "0") * Deg;
            }

            PanelGUI.Header("Overlays");
            showCountries = PanelGUI.Toggle("Countries (1:110m)", showCountries);
            showGraticule = PanelGUI.Toggle("Graticule every 30°", showGraticule);
            showTissot = PanelGUI.Toggle("Tissot ellipses (5° circles)", showTissot);

            PanelGUI.Header("Distortion, measured");
            PanelGUI.Value("Area scale", Math.Abs(areaScaleMax - areaScaleMin) < 1e-3 ? "1 (equal area)" : $"{areaScaleMin:0.0}–{areaScaleMax:0.0}×");
            PanelGUI.Value("Angles bent by", $"{angularMax / Deg:0.0}°");
            PanelGUI.Muted("Greenland / Congo area");
            PanelGUI.Value("True · on this map", double.IsNaN(greenlandToCongoMap)
                ? $"{greenlandToCongoTrue:0.00} · hidden"
                : $"{greenlandToCongoTrue:0.00} · {greenlandToCongoMap:0.00}");

            PanelGUI.Header("Under the mouse");
            if (hover)
            {
                PanelGUI.Value("Position", $"{Math.Abs(hoverLat / Deg):0.0}°{(hoverLat >= 0 ? "N" : "S")}  {Math.Abs(hoverLon / Deg):0.0}°{(hoverLon >= 0 ? "E" : "W")}");
                PanelGUI.Value("Height (Everest = 1)", $"{data.Sample(hoverLon / Deg, hoverLat / Deg):0.00}");
                PanelGUI.Value("Scale max · min", $"{hoverTissot.A:0.00} · {hoverTissot.B:0.00}");
                PanelGUI.Value("Area ×", $"{hoverTissot.AreaScale:0.00}");
            }
            else PanelGUI.Muted("Point at the map");
            PanelGUI.End();
        }
    }
}
