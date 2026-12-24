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
        public const string Maps = "Maps";

        /// <summary> Groups shown in the menu, in order </summary>
        public static readonly string[] Categories = { Terrain, Volumes, Planets, Maps };

        public static string CategoryBlurb(string category) => category switch
        {
            Terrain => "Heightmaps from noise, shaped by water",
            Volumes => "Shapes defined by a density field instead of a height",
            Planets => "Whole worlds, from a sphere to real geography",
            _ => "Grids of cells built by rules: biomes, caves and road networks",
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
                "Hundreds of thousands of raindrops carve valleys and deposit sediment on a noise heightmap, with every gram of material accounted for.",
                "ER_Erosion",
                new[] { "Right panel: terrain seed and frequency, rain rate, droplet settings and view",
                        "Space: start or stop the rain  ·  R: new terrain",
                        "View: hillshaded terrain, change map (red eroded, blue deposited) or grayscale",
                        "Wheel: zoom  ·  Middle drag: pan  ·  Shift + R: reset the view" },
                "Watch the change map while it rains: red channels are cut down the slopes and blue fans of sediment " +
                "spread where the water slows. The accounting shows that what the ground loses is exactly what the " +
                "droplets deposit plus what they carry off the map. Set the erosion radius to 0 and the water digs " +
                "narrow pits instead of valleys.",
                "Hans Theobald Beyer, \"Implementation of a method for hydraulic erosion\" (2015); " +
                "Sebastian Lague, \"Hydraulic Erosion\""),

            new DemoInfo("03", "Marching Squares & Cubes", "Isosurfaces", Volumes,
                "A scalar field turned into contours and meshes, with a marching cubes table generated at start-up and checks that every mesh is closed.",
                "IS_Isosurfaces",
                new[] { "Tab or the toolbar: 2D marching squares or 3D marching cubes",
                        "2D: left drag paints the field, Shift + left drag erases, C clears",
                        "3D: right drag orbits, wheel zooms, middle drag pans",
                        "Right panel: field, iso level, resolution, interpolation, saddle rule" },
                "In 2D, switch the saddle rule and watch two blobs merge or split in the ambiguous cells; turn off " +
                "interpolation and the contour snaps to the middle of every edge. In 3D the panel counts open and " +
                "wrongly wound edges, which stay at zero when the surface is closed at the box, and the Euler " +
                "characteristic: 2 for one blob, far below zero for the gyroid's tunnels. Back faces show in red.",
                "Lorensen & Cline, \"Marching Cubes\" (1987); Paul Bourke, \"Polygonising a scalar field\"; " +
                "Sebastian Lague, \"Marching Cubes\""),

            new DemoInfo("04", "Terraforming", "Editable Density · GPU Marching Cubes", Volumes,
                "Dig and raise the ground of a noisy planet; a compute shader remeshes the whole 128³ volume after every stroke and draws it without the CPU ever seeing the mesh.",
                "TF_Terraforming",
                new[] { "Left drag: raise the ground  ·  Shift + left drag: dig",
                        "[ and ]: brush radius  ·  R: new planet",
                        "Right drag: orbit  ·  Wheel: zoom  ·  Middle drag: pan",
                        "Right panel: planet noise, brush, and a GPU vs CPU timing" },
                "The brush is applied twice, to the density on the GPU and to a copy on the CPU that the mouse ray " +
                "is marched through, and a test checks both copies stay equal. Press the timing button to see one " +
                "full remesh on the GPU next to the same marching cubes run on the CPU by demo 03. Dig through the " +
                "planet: the walls of the volume stay empty, so the surface is always closed.",
                "Sebastian Lague, \"Terraforming\"; Lorensen & Cline (1987)"),

            new DemoInfo("05", "Procedural Planets", "Cube Sphere · Craters · Quadtree LOD", Planets,
                "Earth-like, Moon and alien planets from layered noise and power-law craters, drawn as quadtree patches built on worker threads, finer where the camera is close.",
                "PL_Planets",
                new[] { "Right drag: orbit  ·  Wheel: zoom down to the surface  ·  Middle drag: pan",
                        "Right panel: planet, seed, cube mapping, patch size and level of detail",
                        "Freeze the level of detail, then fly out to see the quadtree it chose" },
                "Zoom toward the ground with the patches tinted by level: squares split in four as you approach and " +
                "join again as you leave, while worker threads build them. Switch the cube mapping: the plain " +
                "normalised cube makes cells near the corners five times smaller than in the middle; the spherified " +
                "one keeps them within 1.3×. On the Moon, small craters vastly outnumber large ones, as on the real one.",
                "Sebastian Lague, \"Procedural Planets\" and \"Solar System\"; Philip Nowell, \"Mapping a cube to a sphere\""),

            new DemoInfo("06", "Earth from Data", "Map Projections · Real Elevation", Planets,
                "NASA elevation and Natural Earth borders through seven projections, with Tissot ellipses and the distortion of each map measured.",
                "EA_Earth",
                new[] { "Right panel: projection, overlays, globe centre",
                        "Globe and azimuthal: left drag turns the Earth",
                        "Point at the map to read position, height and the local scale",
                        "Wheel: zoom  ·  Middle drag: pan  ·  Shift + R: reset the view" },
                "Watch Greenland and Congo, outlined in orange: about the same size on the globe (0.94 : 1), yet on " +
                "Mercator Greenland looks fifteen times larger. The Tissot ellipses are 5° circles on the globe: " +
                "Mercator keeps them round but swells them toward the poles; Lambert, Mollweide and Equal Earth " +
                "keep their area but squash them. No flat map keeps both.",
                "NASA Visible Earth topography; Natural Earth; Šavrič, Patterson & Jenny, \"The Equal Earth map projection\" (2018); " +
                "John Snyder, \"Map Projections: A Working Manual\" (1987); Sebastian Lague, \"Geographical Adventures\""),

            new DemoInfo("07", "Map Generators", "Noise · Automata · WFC", Maps,
                "Three ways to make a map from rules instead of drawing it, on one grid: fractal noise cut into biomes (each cell on its own), a cellular automaton that smooths random rock into caves (each cell copies its neighbours), and wave function collapse laying 16 road tiles so every road connects (each choice rules out what can't fit next to it).",
                "MG_MapGenerators",
                new[] { "Right panel: pick the generator and turn its knobs", "Caves and WFC: play, pause or step them", "Point at a cell to read its height, neighbours or remaining tiles" },
                "In WFC the glowing blue front is the lowest entropy: the next choice is always next to what is already built. " +
                "In Caves, move the initial rock across 40% and 52% and watch the caverns join into one or break into pockets.",
                "Maxim Gumin, \"WaveFunctionCollapse\" (2016); Ken Perlin, \"An Image Synthesizer\" (1985); cave automata as popularised on RogueBasin"),

            new DemoInfo("08", "City", "Tensor Field · Streets · Plots", Maps,
                "A whole city from one seed: a field of directions, streets that follow it, the blocks they enclose, the plots inside them and a building on each, with a river, bridges, parks and traffic.",
                "CT_City",
                new[] { "Right drag: orbit  ·  Middle drag: move  ·  Wheel: from the skyline down to a street",
                        "R: another city  ·  N: day or night",
                        "Right panel: how the streets are laid, their spacing, the hour" },
                "Look at Field, then Streets, then City: each step only uses the one before. Orange and blue strokes are the two families of " +
                "streets, always at right angles; where two grids meet they bend into each other. Switch between Patchwork, Radial and Grid and " +
                "compare the detour: how much longer it is to walk by the streets than to fly.",
                "Chen, Esch, Wonka, Müller & Zhang, \"Interactive Procedural Street Modeling\" (2008); Parish & Müller, \"Procedural Modeling of Cities\" (2001)"),

            new DemoInfo("09", "Dungeon", "Mission Graph · Locks & Keys · Baked Light", Maps,
                "A dungeon made in the order a designer would: first a mission of locks, keys, shortcuts and one-way drops, then the rooms and corridors to play it in, lit by its torches. Every situation a player can reach is checked, so nobody gets shut in.",
                "DG_Dungeon",
                new[] { "Right drag: orbit  ·  Middle drag: move  ·  Wheel: zoom",
                        "R: another dungeon  ·  G: the mission graph  ·  F: follow the walker",
                        "Right panel: size, locks, and who walks. As yourself: WASD or arrows" },
                "The explorer has never been here: it goes to the nearest place not seen yet, meets doors it cannot open and comes back with the key. " +
                "Compare how much it walks with the shortest way. In the graph, thick lines are locks in the colour of their key and dashed arrows can only be taken one way.",
                "Joris Dormans, \"Adventures in Level Design: Generating Missions and Spaces for Action Adventure Games\" (2010); Tom Coxon, \"metazelda\""),

            new DemoInfo("10", "Trees", "Space Colonisation · Pipe Model", Terrain,
                "Trees that grow towards the light. The crown is filled with points, each one pulls the nearest twig, and it is used up when a twig arrives. Thickness, leaves, wind and the four seasons come after.",
                "TR_Trees",
                new[] { "Right drag: orbit  ·  Wheel: zoom",
                        "Space: grow again  ·  R: another tree  ·  L: points of light",
                        "Right panel: shape of the crown, how far a twig sees, season and wind" },
                "Watch the points go out as the branches reach them. Plant several trees and give each a colour: they stop where the light of the neighbour starts, " +
                "as real crowns do. Then let the year go by.",
                "Runions, Lane & Prusinkiewicz, \"Modeling Trees with a Space Colonization Algorithm\" (2007); Shinozaki et al., pipe model (1964)"),

            new DemoInfo("11", "Atlas", "Rivers · Rain · Realms · Hand-Drawn Map", Maps,
                "A whole land and the old map of it. Rivers carve the ground, wind carries rain over the mountains, towns settle where it pays, realms meet where both take as long to arrive, and each people name things in their own tongue. Then a pen draws it all, letters included.",
                "AT_Atlas",
                new[] { "R: another world  ·  D: draw it again",
                        "1-4: ink, realms, height, rain",
                        "Click a town and then another: the quickest way",
                        "Right or middle drag: move  ·  Wheel: zoom" },
                "Change the wind and look at the rain: the woods move to the other side of the mountains, and the rivers and towns with them. " +
                "Borders often follow ranges and straits though nothing asks them to. The letters are strokes of a broad nib, so the same hand writes along any curve.",
                "Braun & Willett, \"A very efficient O(n) method to solve stream power\" (2013); Barnes et al., \"Priority-Flood\" (2014)"),
            new DemoInfo("12", "Interiors", "Floor Plans · Annealing · Furniture", Maps,
                "A house from the inside. The plan is cut in two again and again, and thousands of orders of cuts are tried until every room has its shape, its door and its window. Then doors, windows and furniture that leaves room to walk, and somebody who lives there.",
                "IN_Interiors",
                new[] { "1-3: house, plan, inside  ·  R: another house  ·  N: night",
                        "Right drag: orbit or look  ·  Wheel: zoom",
                        "Click the floor: go there",
                        "Inside: WASD or arrows" },
                "While it looks, red lines are doors that do not fit yet. Ask for four bedrooms and a study and see how much longer it takes. " +
                "In the house, follow the sun through the windows over the floor as the hours go by, and at night the lamps that turn on as somebody comes in.",
                "Wong & Liu, \"A New Algorithm for Floorplan Design\" (1986); Merrell, Schkufza & Koltun, \"Computer-Generated Residential Building Layouts\" (2010)"),
            new DemoInfo("13", "Storybook Builder", "Procedural Building · Pieces that Find their Place", Maps,
                "Draw a rectangle and a cottage grows; draw a line and there is a wall. Tiles, stones, windows, doors, arches and ivy are not placed by anybody: each one asks what is around it, and all of them ask again while you pull.",
                "SB_Storybook",
                new[] { "1-6: shape, house, tower, wall, path, erase  ·  Left drag: draw or pull",
                        "Q, E: turn  ·  R: roof  ·  F: walls  ·  C: colours  ·  X: take away",
                        "Z: undo  ·  G: another hamlet  ·  Right drag: orbit  ·  Wheel: zoom" },
                "Push one house into another: windows that would be covered close, and the tiles of both roofs meet. " +
                "Draw a path up to a wall to make a door, or through a garden wall to open an arch. Trees and grass get out of the way, and come back.",
                "Tiny Glade (Pounce Light), for the idea of details that answer to the drawing"),
            new DemoInfo("14", "Living Patterns", "Reaction-Diffusion · Automata · Slime Mould", Maps,
                "A pottery where nobody paints. The glaze of each pot grows by itself: from two substances that spread at different speeds, from cells that look at two rings around them, or from thousands of walkers that follow their own trails.",
                "PT_Patterns",
                new[] { "G: what grows  ·  N: another one  ·  1, 2, 3: add, wipe, shape the clay with the left button  ·  C: colours",
                        "F: fire it  ·  P: another pot  ·  V: flat  ·  Right drag: turn it  ·  Wheel: zoom  ·  R: start again  ·  Space: stop" },
                "Open the map: every reaction there is, in one picture, with spots, mazes and holes next to each other. Click anywhere and that is what grows on the pot. " +
                "With the rings, look for another rule: most numbers give nothing, and one in seven gives something worth firing.",
                "Alan Turing, \"The Chemical Basis of Morphogenesis\" (1952); John Pearson, \"Complex Patterns in a Simple System\" (1993); Jeff Jones, \"Characteristics of Pattern Formation and Evolution in Approximations of Physarum Transport Networks\" (2010)"),
            new DemoInfo("15", "Chronicle", "Generated History · Causes · Old Map", Maps,
                "A world with a past. Peoples settle a small continent and four hundred years go by, one at a time: towns grow and starve, crowns pass, wars have reasons and results, plagues travel the roads. Then walk the years on the map and ask anything why.",
                "CH_Chronicle",
                new[] { "Space: play or pause  ·  Arrows: one year (Shift: 25)  ·  T: tell me a story  ·  R: new world",
                        "Click a town, a realm or a name: its page  ·  why?: the chain of causes, drawn on the map",
                        "1-5: realms, tongues, people, trade, faith  ·  Right drag: move  ·  Wheel: zoom" },
                "Ask for a story and follow it over the map. Open a ruler and their family tree, or a crown and everyone who has held it. " +
                "Watch the names: they drift as the tongues change, and a town held long by strangers is renamed by them.",
                "Grinblat & Bucklew, \"Subverting historical cause and effect\" (2017); Ryan, \"Curating Simulated Storyworlds\" (2018); Rosenfelder, \"The Language Construction Kit\""),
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
