# Procedural Generation

[![CI](https://github.com/miguelrg14/U_Procedural-Generation/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Procedural-Generation/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Procedural generation written from scratch in Unity (C#, URP): noise terrain, erosion, isosurfaces, editable planets and the real Earth from data. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo | Status |
|---|-----------|------|--------|
| 01 | Value · Perlin · simplex noise · fBm · domain warping | Noise heightmaps | ✅ |
| 02 | Particle-based hydraulic erosion · mass accounting | Erosion | ✅ |
| 03 | Marching squares · marching cubes | Isosurfaces | Planned |
| 04 | Editable SDF · GPU marching cubes | Terraforming | Planned |
| 05 | Cube sphere · noise layers | Procedural planets | Planned |
| 06 | Map projections · elevation data | Earth from data | Planned |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Noise Heightmaps** | **02 · Hydraulic Erosion** |
|---|---|
| ![A hillshaded island map from six octaves of simplex noise, with its height profile and histogram](docs/media/01_heightmaps.png) | ![A noise terrain after 150,000 raindrops: rock channels cut down the slopes, sediment settled in the lowlands](docs/media/02_erosion.png) |

## Highlights

- **Noise heightmaps (01).** Three 2D noises written from their definitions, all seeded and scaled to [−1, 1]: value noise (random heights blended with a quintic fade), Perlin gradient noise (zero on the lattice) and simplex noise (a skewed triangular lattice; measured over 400,000 points, its raw sum peaks at ±0.0101, hence the scale of 99 for unit gradients). They are layered as fBm divided by the sum of amplitudes, so any number of octaves stays in range, with ridges (1 − |n|), Quilez-style domain warping and a smooth island falloff. The map is hillshaded from its own slopes; the panel shows the height profile across the map and the histogram of heights, and a compare view puts the three noises side by side. 256² with six octaves takes about 40 ms with Parallel.For.
- **Hydraulic erosion (02).** Raindrops after Beyer (2015): each one follows the bilinear gradient with a little inertia, carries sediment up to a capacity of slope × speed × water, erodes over a weighted disc (so it cuts valleys, not one-cell pits: without the disc the deepest cut is 1.9× deeper) and fills pits when it climbs. Every unit of material is tracked: ground lost = sediment carried off the map, to 1e-7 relative. Two findings while measuring: the map border is a drain, and without a base level the cells beside it deepened to −300 after 300,000 droplets; renormalising the clipped brush at the border made it worse. A base level (the sea) fixes both. 2,000 droplets take about 44 ms on 256² in the Mono player.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `ProcGen.Shared`, and keeps its logic in plain C# under `Scripts/Core` so the EditMode tests run it directly.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `ProcGen.Heightmaps.Tests` | Every noise stays in [−1, 1] and uses most of it; Perlin is zero on the lattice; value noise interpolates its lattice values; seeds are deterministic; every noise is continuous; fBm stays in range for any octave count; more octaves add fine detail (measured 0.023 → 0.039); without warp or island the map is plain fBm; the falloff is 0 inside and rises to 1 at the edges; an island sinks to −1 at the border |
| `ProcGen.Erosion.Tests` | The mass balance closes (ground lost = carried off = eroded − deposited); the gradient is the slope of the bilinear surface; a droplet cuts only downhill of its start, along its path; flat ground does not change; the brush makes shallower cuts than single cells; nothing is cut below the base level and no NaN appears; the same seed erodes the same way |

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
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Ken Perlin, "Improving Noise" (SIGGRAPH 2002); Stefan Gustavson, "Simplex noise demystified" (2005); Inigo Quilez, "Domain warping": demo 01.
- Hans Theobald Beyer, "Implementation of a method for hydraulic erosion" (TU München, 2015): demo 02.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
