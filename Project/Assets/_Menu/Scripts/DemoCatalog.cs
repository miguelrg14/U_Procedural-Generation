// Miguel Rodríguez Gallego
using UnityEngine;

namespace ProcGen.Menu
{
    /// <summary>
    ///     Single place to register the demos. Scene names must match the scenes in the build profile
    ///     (menu <c>Lab/Rebuild scenes and build settings</c> adds them).
    /// </summary>
    public static class DemoCatalog
    {
        public const string MenuScene = "MainMenu";
        public const string AppTitle = "Procedural Generation";
        public const string AppSubtitle = "Terrain, planets and worlds generated from scratch in Unity";
        public const string Author = "Miguel Rodríguez Gallego";

        public const string Terrain = "Terrain";
        public const string Volumes = "Volumes";
        public const string Planets = "Planets";

        /// <summary> Groups shown in the menu, in order </summary>
        public static readonly string[] Categories = { Terrain, Volumes, Planets };

        public static string CategoryBlurb(string category) => category switch
        {
            Terrain => "Heightmaps from noise, shaped by water",
            Volumes => "Shapes defined by a density field instead of a height",
            _ => "Whole worlds, from a sphere to real geography",
        };

        public static Color CategoryColor(string category) => category switch
        {
            Terrain => new Color32(110, 205, 165, 255),
            Volumes => new Color32(184, 146, 236, 255),
            _ => new Color32(96, 190, 235, 255),
        };

        public static readonly DemoInfo[] Demos =
        {
            new DemoInfo("01", "Noise Heightmaps", "Fractal Noise", Terrain,
                "Value, Perlin and simplex noise written from scratch and layered into fractal terrain, with ridges, domain warping and an island falloff.",
                "HM_Heightmaps",
                new[] { "Right panel: noise, seed, frequency, octaves, persistence, lacunarity, ridges, warp and island",
                        "N: new seed",
                        "View: hillshaded terrain, grayscale, or the three noises side by side",
                        "Wheel: zoom  ·  Middle drag: pan  ·  Shift + R: reset the view" },
                "Compare the histograms: value noise spreads its heights widely, Perlin piles them near zero, and " +
                "simplex sits between with the fewest grid artefacts. Each octave adds detail at twice the frequency " +
                "and half the height; ridges fold the noise into mountain chains, and domain warping bends the whole " +
                "map like a fluid. The line across the map is the profile drawn under the panel.",
                "Ken Perlin, \"Improving Noise\" (2002); Stefan Gustavson, \"Simplex noise demystified\" (2005); " +
                "Inigo Quilez, \"Domain warping\"; Sebastian Lague, \"Procedural Landmass Generation\""),

            new DemoInfo("02", "Hydraulic Erosion", "Particle Erosion", Terrain,
                "Thousands of raindrops carve valleys and deposit sediment on a heightmap, on the CPU and then on the GPU.",
                null, null, null, "Sebastian Lague, \"Hydraulic Erosion\" and \"Erosion Demo\"; Hans Theobald Beyer, erosion thesis"),

            new DemoInfo("03", "Marching Squares & Cubes", "Isosurfaces", Volumes,
                "A density field turned into a mesh, first in 2D and then in 3D, with interpolated edges.",
                null, null, null, "Sebastian Lague, \"Marching Cubes\"; Lorensen & Cline (1987)"),

            new DemoInfo("04", "Terraforming", "Editable SDF · GPU Marching Cubes", Volumes,
                "Dig and build on a planet whose surface is regenerated in chunks as the density field changes.",
                null, null, null, "Sebastian Lague, \"Terraforming\""),

            new DemoInfo("05", "Procedural Planets", "Cube Sphere · Noise Layers", Planets,
                "Planets built from a cube sphere with layered noise, craters and colour gradients by height.",
                null, null, null, "Sebastian Lague, \"Procedural Planets\" and \"Solar System\""),

            new DemoInfo("06", "Earth from Data", "Map Projections · Real Elevation", Planets,
                "The real Earth built from elevation data, with map projections and country outlines.",
                null, null, null, "Sebastian Lague, \"Geographical Adventures\""),
        };

        public static bool TryGet(string scene, out DemoInfo demo)
        {
            foreach (var d in Demos)
            {
                if (d.Playable && d.Scene == scene)
                {
                    demo = d;
                    return true;
                }
            }
            demo = default;
            return false;
        }
    }
}
