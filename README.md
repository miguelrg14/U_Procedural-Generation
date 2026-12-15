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
| 02 | Particle-based hydraulic erosion | Erosion | Planned |
| 03 | Marching squares · marching cubes | Isosurfaces | Planned |
| 04 | Editable SDF · GPU marching cubes | Terraforming | Planned |
| 05 | Cube sphere · noise layers | Procedural planets | Planned |
| 06 | Map projections · elevation data | Earth from data | Planned |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Noise Heightmaps** | |
|---|---|
| ![A hillshaded island map from six octaves of simplex noise, with its height profile and histogram](docs/media/01_heightmaps.png) | |

## Highlights

- **Noise heightmaps (01).** Three 2D noises written from their definitions, all seeded and scaled to [−1, 1]: value noise (random heights blended with a quintic fade), Perlin gradient noise (zero on the lattice) and simplex noise (a skewed triangular lattice; measured over 400,000 points, its raw sum peaks at ±0.0101, hence the scale of 99 for unit gradients). They are layered as fBm divided by the sum of amplitudes, so any number of octaves stays in range, with ridges (1 − |n|), Quilez-style domain warping and a smooth island falloff. The map is hillshaded from its own slopes; the panel shows the height profile across the map and the histogram of heights, and a compare view puts the three noises side by side. 256² with six octaves takes about 40 ms with Parallel.For.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `ProcGen.Shared`, and keeps its logic in plain C# under `Scripts/Core` so the EditMode tests run it directly.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `ProcGen.Heightmaps.Tests` | Every noise stays in [−1, 1] and uses most of it; Perlin is zero on the lattice; value noise interpolates its lattice values; seeds are deterministic; every noise is continuous; fBm stays in range for any octave count; more octaves add fine detail (measured 0.023 → 0.039); without warp or island the map is plain fBm; the falloff is 0 inside and rises to 1 at the edges; an island sinks to −1 at the border |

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
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Ken Perlin, "Improving Noise" (SIGGRAPH 2002); Stefan Gustavson, "Simplex noise demystified" (2005); Inigo Quilez, "Domain warping": demo 01.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
