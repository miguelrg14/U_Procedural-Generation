# Procedural Generation

[![CI](https://github.com/miguelrg14/U_Procedural-Generation/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Procedural-Generation/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Procedural generation written from scratch in Unity (C#, URP): noise terrain, erosion, isosurfaces, editable planets, the real Earth from data, three classic map generators, a whole city, dungeons with locks and keys, and trees. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo |
|---|-----------|------|
| 01 | Value · Perlin · simplex noise · fBm · domain warping | Noise heightmaps |
| 02 | Particle-based hydraulic erosion · mass accounting | Erosion |
| 03 | Marching squares · marching cubes · generated table | Isosurfaces |
| 04 | Editable density · GPU marching cubes · indirect draw | Terraforming |
| 05 | Cube sphere · power-law craters · quadtree LOD | Procedural planets |
| 06 | Real elevation and borders · seven map projections · Tissot | Earth from data |
| 07 | Noise · Cellular automata · Wave function collapse | Map generators |
| 08 | Tensor field · street graph · plots · procedural windows | City |
| 09 | Mission graph · locks and keys · exhaustive check · baked torch light | Dungeon |
| 10 | Space colonisation · pipe model · seasons in the shader | Trees |
| 11 | Stream power rivers · rain shadow · realms · names · pen drawing | Atlas |
| 12 | Slicing floor plans · simulated annealing · furniture with room to walk | Interiors |
| 13 | Drawn houses, walls and paths · details that find their place · pieces that grow | Storybook builder |
| 14 | Reaction-diffusion · automata that look at two rings · slime mould · glaze on pots | Living patterns |
| 15 | Causal history simulation · sound changes · parchment map · story picking | Chronicle |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Noise Heightmaps** | **02 · Hydraulic Erosion** |
|---|---|
| ![A hillshaded island map from six octaves of simplex noise, with its height profile and histogram](docs/media/01_heightmaps.png) | ![A noise terrain after 150,000 raindrops: rock channels cut down the slopes, sediment settled in the lowlands](docs/media/02_erosion.png) |
| **03 · Isosurfaces (3D)** | **03 · Isosurfaces (2D)** |
| ![A gyroid sheet meshed by marching cubes in its sampling box: closed, Euler characteristic −106](docs/media/03_isosurfaces_3d.png) | ![Marching squares contours of three metaballs over the sample grid, filled inside](docs/media/03_isosurfaces_2d.png) |
| **04 · Terraforming** | **05 · Procedural Planets (Earth-like)** |
| ![A noisy planet with a dug crater and a raised ridge, meshed on the GPU; the panel shows 1.9 ms on the GPU against 130 ms on the CPU](docs/media/04_terraforming.png) | ![An Earth-like planet with oceans flattened at sea level, green lowlands and rocky ridges](docs/media/05_planets_earth.png) |
| **05 · Procedural Planets (Moon)** | **06 · Earth from Data (Mollweide)** |
| ![A grey moon covered in craters of every size, a large one with a flat floor and raised rim](docs/media/05_planets_moon.png) | ![The real Earth on a Mollweide map: shaded NASA elevation, Natural Earth borders and Tissot ellipses squashed toward the poles](docs/media/06_earth_mollweide.png) |
| **06 · Earth (Mercator)** | **06 · Earth (globe)** |
| ![The same data on Mercator: round Tissot circles that swell toward the poles, Greenland as large as Africa looks](docs/media/06_earth_mercator.png) | ![An orthographic globe centred on Europe and Africa, with country outlines and the graticule](docs/media/06_earth_globe.png) |
| **07 · Map Generators (noise)** | **07 · Map Generators (WFC)** |
| ![An island of fractal noise cut into water, sand, grass, forest and mountain, with the share of each biome in the panel](docs/media/07_map_generators_noise.png) | ![A road network half built by wave function collapse: the glowing blue front is where the fewest tiles are left](docs/media/07_map_generators_wfc.png) |
| **08 · City (day)** | **08 · City (night)** |
| ![A city by day: towers by the river, blocks around them and houses with tiled roofs out to the edge](docs/media/08_city_day.png) | ![A radial city by night, with lit windows, shop fronts and streets in rings](docs/media/08_city_night.png) |
| **08 · City (field)** | **08 · City (streets)** |
| ![The field of directions as small crosses, with the streets that follow it](docs/media/08_city_field.png) | ![The plan: avenues in orange, streets in grey, quays in blue, and the buildings coloured by height](docs/media/08_city_streets.png) |
| **09 · Dungeon** | **09 · Dungeon (mission)** |
| ![Rooms and corridors of a dungeon lit by their torches](docs/media/09_dungeon_rooms.png) | ![The mission graph over the rooms: thick lines are locks in the colour of their key](docs/media/09_dungeon_mission.png) |
| **10 · Trees (summer)** | **10 · Trees (autumn)** |
| ![A tree in full leaf](docs/media/10_trees_summer.png) | ![The same tree in autumn, with its leaves falling](docs/media/10_trees_autumn.png) |
| **10 · Trees (competition)** | **10 · Trees (growing)** |
| ![Several trees in different colours whose crowns stop where the next one begins](docs/media/10_trees_competition.png) | ![A tree half grown among the points of light it has not reached yet](docs/media/10_trees_growing.png) |
| **11 · Atlas** | **11 · Atlas (close)** |
| ![An old map of a land with five realms, mountains, woods, roads and a compass rose](docs/media/11_atlas.png) | ![Close up: hatched mountains, trees, a capital by its river and lettering with thick and thin strokes](docs/media/11_atlas_close.png) |
| **12 · Interiors** | **12 · Interiors (night)** |
| ![A house of four bedrooms seen from above with its walls cut, furnished, with the sun coming in through the windows](docs/media/12_interiors.png) | ![The same house at night, with the lamps on in the rooms in use](docs/media/12_interiors_night.png) |
| **12 · Interiors (plan)** | **12 · Interiors (search)** |
| ![The floor plan of the house, with the swing of its doors, its windows, its furniture and its measures](docs/media/12_interiors_plan.png) | ![A plan half way through the search: red lines are doors that do not fit yet](docs/media/12_interiors_search.png) |
| **13 · Storybook builder** | **13 · Storybook builder (dusk)** |
| ![A hamlet drawn with a few strokes: a half-timbered house joined to a round stone tower, a garden wall with arches where the paths go through, and cottages](docs/media/13_storybook.png) | ![The same kind of hamlet at dusk, with its windows and lanterns lit](docs/media/13_storybook_night.png) |
| **13 · Storybook builder (editing)** | |
| ![A house with yellow knobs on its sides and over its roof, ready to be pulled](docs/media/13_storybook_edit.png) | |
| **14 · Living patterns** | **14 · Living patterns (every reaction)** |
| ![A bowl on a wheel with glaze like the coat of a leopard, and a shelf behind with six more pots, each with a pattern of its own](docs/media/14_patterns.png) | ![A square tile where solid colour turns into holes, mazes, stripes and spots from left to right](docs/media/14_patterns_map.png) |
| **14 · Living patterns (slime mould)** | **14 · Living patterns (rings)** |
| ![A jar with veins of three colours that keep away from each other](docs/media/14_patterns_slime.png) | ![A jar covered by black and white stripes like a fingerprint](docs/media/14_patterns_rings.png) |
| **15 · Chronicle** | **15 · Chronicle (why)** |
| ![An old map on parchment with realms painted in colour, towns named along coasts and rivers, and coats of arms over the capitals](docs/media/15_chronicle.png) | ![The same map with eight numbered causes joined by red arrows, and their sentences above](docs/media/15_chronicle_why.png) |
| **15 · Chronicle (a story)** | **15 · Chronicle (family tree)** |
| ![A step of a story: one sentence above the map, which has moved to the town it happened in](docs/media/15_chronicle_story.png) | ![A family tree of rulers in five generations, each with a coat of arms](docs/media/15_chronicle_tree.png) |

## Highlights

- **Noise heightmaps (01).** Three 2D noises written from their definitions, all seeded and scaled to [−1, 1]: value noise (random heights blended with a quintic fade), Perlin gradient noise (zero on the lattice) and simplex noise (a skewed triangular lattice; measured over 400,000 points, its raw sum peaks at ±0.0101, hence the scale of 99 for unit gradients). They are layered as fBm divided by the sum of amplitudes, so any number of octaves stays in range, with ridges (1 − |n|), Quilez-style domain warping and a smooth island falloff. The map is hillshaded from its own slopes; the panel shows the height profile across the map and the histogram of heights, and a compare view puts the three noises side by side. 256² with six octaves takes about 40 ms with Parallel.For.
- **Hydraulic erosion (02).** Raindrops after Beyer (2015): each one follows the bilinear gradient with a little inertia, carries sediment up to a capacity of slope × speed × water, erodes over a weighted disc (so it cuts valleys, not one-cell pits: without the disc the deepest cut is 1.9× deeper) and fills pits when it climbs. Every unit of material is tracked: ground lost = sediment carried off the map, to 1e-7 relative. Two findings while measuring: the map border is a drain, and without a base level the cells beside it deepened to −300 after 300,000 droplets; renormalising the clipped brush at the border made it worse. A base level (the sea) fixes both. 2,000 droplets take about 44 ms on 256² in the Mono player.
- **Isosurfaces (03).** Marching squares and marching cubes, with the 256-case triangle table *generated* at start-up rather than typed in: each cube face is contoured like a marching squares cell, walked counter-clockwise from outside so every segment has the inside on its left; the segments chain into loops through the shared edges, and each loop is triangulated so that no diagonal lies on a cube face. That last rule matters: with a plain fan, 8 of 200 random fields gave meshes that were not closed, because a neighbouring cube could draw the same face diagonal. Now every mesh is checked live: open edges, wrongly wound edges and the Euler characteristic (2 for a sphere, 4 for two, −106 for the gyroid). A sphere of radius 0.7 on 40³ cells comes out within 0.2 % of its exact area and volume. 2D adds three saddle rules and filled convex pieces; the scene paints the field with the mouse. Checking the mesh topology at first took 70 s for 150,000 triangles: `long.GetHashCode` xors the two halves of an (a, b) edge key, so nearly every key collided; a multiplicative hash brought it to milliseconds.
- **Terraforming (04).** A 128³ density volume on the GPU, remeshed in full by a compute shader after every brush stroke, using the table demo 03 generates (uploaded as a buffer). Triangles go to an append buffer and are drawn straight from it: one instance per triangle, three vertices each, with the instance count copied into the draw arguments by the GPU, so the CPU never touches the mesh. The mouse needs the surface on the CPU, so every stroke is applied twice, by the kernel and by a CPU copy the ray is marched through; a test reads the GPU volume back and finds both within 1e-5. Another test finds the GPU and demo 03's CPU code produce the same number of triangles. Measured: one remesh takes 1.9 ms on a GTX 1660 Ti (with a blocking read back) against 130 ms on the CPU, for 60,000 triangles.
- **Procedural planets (05).** Each cube face is a quadtree: a square splits in four while the camera is closer than a few times its width on the sphere, and the leaves become 32² patches built on worker threads (a missing patch is covered by its nearest built ancestor until it arrives). Patches sample one extra ring of heights, so their normals agree across patch and cube-face borders, and a skirt hides the cracks between levels. The cube is mapped to the sphere by the "spherify" formula: measured on a 64² grid, the largest cell is 1.29× the smallest, against 5.03× for plain normalisation. Shape: continents from 3D fBm, ridged mountains only above the sea, hills, and craters with a flat floor (a smooth max) and a Gaussian rim, sized by inverting a truncated power law N(>r) ∝ r^−2.2 so small craters vastly outnumber large ones. Earth-like, Moon (600 craters) and alien presets.
- **Earth from data (06).** NASA Visible Earth topography (box-averaged to 1024 × 512) and Natural Earth 1:110m borders, both public domain, packed into two small binary files by a console tool in `Tools/EarthData`. Seven projections are written forward and inverse: plate carrée, Mercator, Lambert cylindrical equal-area, Mollweide (Newton on 2θ + sin 2θ = π sin φ), Equal Earth, orthographic and azimuthal equidistant. The map is drawn by inverting every pixel back to longitude and latitude; borders, graticule and Tissot ellipses go the other way. Each ellipse comes from the singular values of the projection's Jacobian, so the panel measures area scale and angle distortion instead of asserting them: Greenland and Congo are 0.94 : 1 on the sphere, 0.94 on the equal-area maps and 15.4 on Mercator.
- **Map generators (07).** Three ways to make a map from rules on one grid: fractal Perlin noise cut into biomes (every cell on its own), a cellular automaton that smooths random rock into caves (every cell copies its neighbours) and wave function collapse with 16 road tiles (the lowest-entropy cell is fixed and the tiles that no longer fit are propagated away, so every road connects). Moved here from U_AI_Cookbook, where it started as a university assignment.
- **City (08).** Five steps, each using only the one before: a field of directions, streets that follow it, the graph where they cross, the blocks it encloses and a building on each plot. A street has a direction but no sense, so directions are added with their angle doubled; otherwise two opposite grids would cancel out. Blocks are the faces of the street graph, which only works if no street passes over another without a corner. Joining corners closer than 5 m kept creating such crossings, and simply repeating it could go on for ever; joining from less far away each time settles it. Euler's formula then holds in all 240 cities tried (3 styles, 2 sizes, 40 seeds), and the blocks cover the city within 2 %. About 40 km of streets and 1,500 buildings are planned in about 0.4 s on a worker thread. Going by the streets is 17–25 % longer than flying; an endless grid would be 4/π, 27 %. Windows are laid by the shader in metres, with no textures, and fade to their average when smaller than a pixel. At night each decides by a hash whether someone is home. 480 cars wander the graph.
- **Dungeon (09).** First the mission and then the place: a graph of rooms, locks, keys, shortcuts and one-way drops grows by areas, each hanging from an earlier one through a door whose key lies at the end of an area that can be reached before. A solver walks every situation (a room and the keys in hand) and then goes back from the boss; whatever it does not meet is a trap. In 3,000 dungeons there were none. An explorer who knows nothing walks 1.6 times the shortest way. Each corner of the mesh adds up the torches it sees, and a texture of 256 × 1 says which rooms have been seen.
- **Trees (10).** The crown is filled with points of light, each pulls the nearest twig, and it is used up when a twig arrives. Branches that fork and keep apart come out of those three rules. Trees planted together share the points, so their crowns stop where the next begins. Thickness follows the pipe model. The mesh is built once: growth, wind, seasons, falling leaves and snow happen in the shader. Nothing looks for it, but each order of branches has 3.5 to 5.4 times as many as the next, as in real trees.
- **Atlas (11).** A land and the old map of it. The ground rises and rivers cut it down (stream power), so valleys come out of water alone, and every drop reaches the sea. Wind carries rain from the sea and leaves it on the mountains; behind them it is dry. Towns settle where there is water, harbour and flat ground, realms meet where both take as long to arrive, and each people name things with their own sounds. Then a pen draws everything, in order. The letters are strokes of a broad nib, with no font. No name covers another.
- **Interiors (12).** A floor plan laid out as chips are: the house is cut in two again and again, the cuts are written as an expression, and small changes to it are tried while it cools down. Rooms can never overlap nor leave gaps, so all the effort goes into what makes a house: a hall that touches every bedroom and the street, a window in each room to live in, sensible shapes. Of 150,000 orders of cuts at random not one is a house without faults; the search finds one in all of 300 houses, in 36 ms with one bedroom and 173 ms with four and a study (.NET; about four times that in the Windows player). Furniture goes against walls and tries places until a body 44 cm wide can still get to every door and to the front of every piece, on the same squares that are used to walk the house. An invisible house with its roof on gives the shade, so the sun comes in through the windows even with the walls cut, and each lamp stays in its room because every vertex knows which one it is in.
- **Storybook builder (13).** Draw a rectangle, a circle or a line on a meadow and a house, a tower, a wall or a path grows there. Nobody places the details: every stone, tile, window, door and leaf asks whether something else is in its way, and all of them ask again while a house is pulled, so two houses pushed together share a roof line, a path that arrives makes a door, and one that crosses a wall opens an arch. No meshes are cut. Each piece has a name that does not depend on its place, so stretching a house grows only the new tiles. Only what changed and what touches it is built again: about 6 ms for each. A whole hamlet is a few lines of text, which is also how undo, copy and paste work.
- **Living patterns (14).** A pottery where the glaze grows by itself, in three ways. Two substances that spread at different speeds (Gray and Scott) give spots, stripes, mazes or holes with only two numbers changed, and a map shows all of them at once: click a place and it grows on the pot. Cells that look at two rings around them follow rules made out of a number; most of them die or fill everything, so the demo tries one in each frame until one makes shapes, about one in seven. 65,536 walkers that follow their own trails draw veins, and three rival kinds never share the same ground. Everything runs on the graphics card without compute shaders, so it also works in a browser, and a plain C# version of the same rules checks it: the worst difference in the reaction after 400 steps is under a millionth, and the rings do not differ in a single cell.
- **Chronicle (15).** A small continent with a past. Peoples settle it and four centuries are lived one year at a time: towns grow as far as their ground feeds them, crowns pass to heirs, wars start for a reason and end with a result, plagues travel the roads, crowns and banners change hands and get lost. Every event keeps what caused it, so any of them answers **why?** with a chain drawn on the map, and a story picker strings together the most eventful chains. Each people names towns, rivers and children with its own sounds, and the names drift as the tongue changes. The map is parchment painted by a shader, with ink on top and no name over another. The land comes from the atlas (11); 400 years take about 150 ms in .NET.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `ProcGen.Shared`, and keeps its logic in plain C# under `Scripts/Core` so the EditMode tests run it directly.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `ProcGen.Heightmaps.Tests` | Every noise stays in [−1, 1] and uses most of it; Perlin is zero on the lattice; value noise interpolates its lattice values; seeds are deterministic; every noise is continuous; fBm stays in range for any octave count; more octaves add fine detail (measured 0.023 → 0.039); without warp or island the map is plain fBm; the falloff is 0 inside and rises to 1 at the edges; an island sinks to −1 at the border |
| `ProcGen.Erosion.Tests` | The mass balance closes (ground lost = carried off = eroded − deposited); the gradient is the slope of the bilinear surface; a droplet cuts only downhill of its start, along its path; flat ground does not change; the brush makes shallower cuts than single cells; nothing is cut below the base level and no NaN appears; the same seed erodes the same way |
| `ProcGen.Isosurfaces.Tests` | The generated table has the known shapes (corner, edge, face) and uses only crossed edges; 200 random sealed fields all give closed, consistently wound meshes; a sphere is one blob (Euler 2) within 1 % of its area and volume, with vertices on it; normals and winding point outward (only interpolation slivers fold); two spheres give Euler 4 and the gyroid far below 0; a removed triangle shows as 3 open edges; an unsealed field is open at the walls; marching squares gets a circle's length and area within 0.2 %, chains into loops with the inside on the left, and the saddle rule decides whether two corners join |
| `ProcGen.Terraforming.Tests` | The brush only changes samples inside its ball and never the walls; densities stay clamped; a ray hits the sphere at its radius with an outward normal and misses when it should; digging moves the hit inward; the mesh stays closed after raising ground into the wall; on the GPU (skipped without compute shaders), the triangle count equals the CPU's and the brush kernel matches the CPU brush |
| `ProcGen.Planets.Tests` | Face frames are right-handed; spherify keeps cells within 1.35× (normalise over 4.5×); faces meet without seams; LOD leaves cover the six faces exactly once and are deeper under the camera than opposite it, six from far away; patches face outward and sit at 1 + height; side-by-side patches share their edge and their normals; an ocean is flat at sea level; craters have a flat floor and a raised rim and fade to nothing; crater sizes follow the power law; the same seed gives the same planet |
| `ProcGen.Earth.Tests` | Every projection round-trips forward and inverse to 1e-9; known values (Mercator at 45°, Mollweide pole, Equal Earth extents, the hidden far side of the globe); Lambert, Mollweide and Equal Earth keep area 1 everywhere; Mercator is conformal with area 1 / cos²φ; plate carrée stretches 2× at 60°; the data puts sea in the mid-Atlantic and mountains in the Himalaya and the Altiplano; Greenland and Congo come out within 3 % of their official areas, equal-area maps keep their ratio within 1 % and Mercator inflates it over 10× |
| `ProcGen.MapGenerators.Tests` | WFC always finishes with every road connected and starts with every tile everywhere; an observation propagates to the neighbours; tiles fit only on matching sides; entropy is zero only on decided cells; same seed, same map; noise is deterministic, in range, has every biome and an island has water on its border; the automaton removes isolated cells |
| `ProcGen.City.Tests` | Opposite grids add up instead of cancelling, and a centre gives rings; the river banks are half its width away; no street crosses another without a corner (Euler's formula) and there are no dead ends; the blocks cover the city within 2 %; only avenues cross the river; splitting, insetting and dividing plots keep their land and give convex pieces; buildings stay off the streets and out of the water; same seed, same city; the detour of a grid is near 4/π; cars stay on their street and keep moving |
| `ProcGen.Dungeon.Tests` | Nobody can get trapped in any dungeon, and the solver finds a trap when there is one; every key is reached without the door it opens; an explorer always arrives and never beats the shortest way; rooms do not overlap and the floor is one piece; doors stand in their corridor; light does not go through rock; tension grows inside each area; same seed, same dungeon |
| `ProcGen.Trees.Tests` | Every crown fills and uses nearly all its light; each piece grows from an earlier one near it; points within reach are used and the rest are not; a branch carries the water of all its children; branching looks like that of real trees; trees together use the light of their neighbours; same seed, same tree; meshes are finite and as long as they should |
| `ProcGen.Atlas.Tests` | Neighbours are mutual and the triangles cover the map; a contour keeps the higher side on its left; every drop gets to the sea without climbing; rivers grow downstream; it rains less behind the mountains, whichever way the wind blows; every town can be reached from every other; each realm has one capital; no two names are the same and none covers another on the map; same seed, same world |
| `ProcGen.Interiors.Tests` | Rooms cover the house and never overlap; no house found has a fault, and cuts in any order are over 8 times worse; every door fits and joins the rooms it should; rooms to live in have a window; furniture stays inside, does not overlap and leaves doors free; everything can be reached from the street; nothing needed is missing; ways never cross walls or furniture; the same seed makes the same house |
| `ProcGen.Storybook.Tests` | No door nor window of 60 hamlets is covered or touches another; a path makes one door where it arrives and two when it goes through; 200 walls crossed by a path have one arch, in its place; a house made taller keeps its pieces and only the new ones grow; plans survive being text, and 2,000 damaged texts never break the reader; undo and redo give back the same |
| `ProcGen.Patterns.Tests` | The same two substances give spots, a maze or nothing; leaning turns the stripes; patterns have no seam where they close around the pot; the rules kept by the hunt make shapes; slime gathers into veins and rivals share under 15% of the ground; pots close, and the mouse finds the right place on 30 of them; with a graphics card, its reaction, its rings and its walkers are the same as those of the C# reference |
| `ProcGen.Chronicle.Tests` | Same seed, same history; over many seeds nobody acts before birth or after death, parents are of a sensible age, each object has one holder, towns are on land, realms hold only what they took, causes come before effects and no one is lost from the count; every sentence is complete; names of one tongue are closer to each other than to those of another; stories are chains of real causes; no label covers another; any year is reached within a time limit and equals playing up to it |

## How to run

1. Open the `Project/` folder with Unity Hub (Unity 6000.7.0f1).
2. Open `Assets/_Menu/Scenes/MainMenu.unity` and press Play.

## Adding a demo

1. Create `Assets/NN_Name/` with its own `.asmdef` that references `ProcGen.Shared`.
2. Put the logic in plain C# under `Scripts/Core`, so EditMode tests can run it without a scene.
3. Mark the MonoBehaviour that runs the demo with `[DemoScene("SceneName")]`.
4. Fill in its entry in `Assets/_Menu/Scripts/DemoCatalog.cs` with the scene name.
5. Run **Lab → Rebuild scenes and build settings**: it creates the scene and adds it to the build profile.

## Project structure

```
Project/                        Unity project
  Assets/
    _Menu/                      Main menu, demo catalog, help panel, navigation and editor setup
    _Shared/                    Code reused by every demo: skin, settings panel, charts, shape drawing, cameras, input
    01_Heightmaps/              Noise heightmaps
    02_Erosion/                 Hydraulic erosion
    03_Isosurfaces/             Marching squares and marching cubes
    04_Terraforming/            Editable density with GPU marching cubes
    05_Planets/                 Cube-sphere planets with quadtree LOD
    06_Earth/                   Real elevation and borders through map projections
    07_MapGenerators/           Noise biomes, cave automaton and wave function collapse
    08_City/                    Streets from a field of directions, blocks, plots, buildings and traffic
    09_Dungeon/                 Missions of locks and keys, their rooms and corridors, and torch light
    10_Trees/                   Trees that grow towards the light, with seasons
    11_Atlas/                   A land with rivers, rain, realms and roads, drawn as an old map
    12_Interiors/               A house: floor plan, doors, windows, furniture and who lives in it
    13_Storybook/               Houses, towers, walls and paths drawn by hand, and details that find their place
    14_Patterns/                Glaze that grows on pots: reaction-diffusion, two-ring automata and slime mould
    15_Chronicle/               A land with a past: history by simulation, its languages, its old map and its stories
Documentacion/                  Study notes for each demo (Spanish)
Tools/EarthData/                Console tool that builds the Earth data files from the public-domain sources
docs/media/                     Screenshots for this README
```

## References

- Ken Perlin, "Improving Noise" (SIGGRAPH 2002); Stefan Gustavson, "Simplex noise demystified" (2005); Inigo Quilez, "Domain warping": demo 01.
- Hans Theobald Beyer, "Implementation of a method for hydraulic erosion" (TU München, 2015): demo 02.
- William Lorensen and Harvey Cline, "Marching Cubes" (SIGGRAPH 1987); Paul Bourke, "Polygonising a scalar field": demo 03.
- NASA Visible Earth, "Topography" (public domain); Natural Earth, 1:110m Admin 0 countries (public domain); Bojan Šavrič, Tom Patterson and Bernhard Jenny, "The Equal Earth map projection" (2018); John Snyder, "Map Projections: A Working Manual" (USGS, 1987): demo 06.
- Maxim Gumin, [WaveFunctionCollapse](https://github.com/mxgmn/WaveFunctionCollapse) (2016); Ken Perlin, "An Image Synthesizer" (SIGGRAPH 1985): demo 07 (my own implementation, with simple tiles).
- Guoning Chen, Gregory Esch, Peter Wonka, Pascal Müller and Eugene Zhang, "Interactive Procedural Street Modeling" (SIGGRAPH 2008); Yoav Parish and Pascal Müller, "Procedural Modeling of Cities" (SIGGRAPH 2001): demo 08.
- Joris Dormans, "Adventures in Level Design: Generating Missions and Spaces for Action Adventure Games" (2010); Tom Coxon, *metazelda*: demo 09.
- Adam Runions, Brendan Lane and Przemyslaw Prusinkiewicz, "Modeling Trees with a Space Colonization Algorithm" (2007); Shinozaki et al., "A Quantitative Analysis of Plant Form: The Pipe Model Theory" (1964): demo 10.
- D. F. Wong and C. L. Liu, "A New Algorithm for Floorplan Design" (DAC, 1986); Paul Merrell, Eric Schkufza and Vladlen Koltun, "Computer-Generated Residential Building Layouts" (SIGGRAPH Asia, 2010): demo 12.
- Pounce Light, *Tiny Glade* (2024): the idea of details that answer to what is drawn, in demo 13. Nothing of the game is used.
- Alan Turing, "The Chemical Basis of Morphogenesis" (1952); John Pearson, "Complex Patterns in a Simple System" (1993); Jeff Jones, "Characteristics of Pattern Formation and Evolution in Approximations of Physarum Transport Networks" (2010); Sebastian Lague's videos on slime, reaction-diffusion and cellular automata: the ideas in demo 14. Everything is written from scratch.
- Joey Grinblat and C. Brian Bucklew, "Subverting historical cause and effect: generation of mythic biographies" (FDG, 2017); James Ryan, "Curating Simulated Storyworlds" (2018); Mark Rosenfelder, "The Language Construction Kit": ideas behind demo 15.
- Jean Braun and Sean Willett, "A very efficient O(n), implicit and parallel method to solve the stream power equation" (2013); Richard Barnes et al., "Priority-Flood" (2014): demo 11.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
