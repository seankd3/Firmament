# Firmament

One graphics mod for Kerbal Space Program that draws the light, air, clouds, sea, ground, plants, engine fire and reentry together, instead of a stack of separate mods.

![Launch](docs/launch-0.9.42.png)

| | |
|---|---|
| ![Meadow](docs/meadow-0.9.47.png) | ![Reentry](docs/reentry-clouds-0.9.46.png) |
| ![Mun](docs/mun-bowls-0.9.42.png) | ![Hurricane](docs/hurricane-0.9.37.png) |

All pictures are taken in the game.

## Status

In active development. The last checked build is 0.9.52; newer commits may hold work in progress. There is no download yet, so for now it has to be built from source.

It has been tested on one computer: an RTX 2060 Super with an i7-6700K, running the game through Proton on Linux. Other setups are untested.

## What it does

- **Air and sky:** haze, sunsets and air on every world that has any.
- **Clouds:** 3D clouds with weather fronts, hurricanes and lightning, and shadows on the ground.
- **Light:** sunlight and sky light with bounces, and engine fire that lights what is around it.
- **Ground:** craters, gullies, rubble and stones, matched to each world.
- **Plants:** grass, flowers, ferns and trees that cast shadows.
- **Sea:** waves, whitecaps and sun glint.
- **Flight:** engine exhaust, launch smoke and reentry fire.
- **Ships:** metal, glass, cockpit and hangar lighting.

## Needs

- KSP Retooled 1.13, on Direct3D 11
- Deferred, Shabby and Harmony

Firmament turns itself off beside Scatterer, EVE, TUFX, KS3P, KSPRaytracing, Firefly or Cinematic Shaders, because they draw the same things. In flight, Ctrl+Alt+F opens its settings.

## Known limits

- Mountain outlines are still the game's own shapes, drawn finer when there is speed to spare.
- Now and then a stone hangs in the air in the woods.
- Running beside other visual mods is not supported.
- Running on top of Parallax's ground is untested.

## Speed

Speed tests against other graphics mods, including the rounds we lost and the ones spoiled by a busy computer, are in the [development log](docs/log.md), with raw results in `docs/race-*.txt`.

## Build

The scripts expect Linux, Wine, the .NET SDK, a Python environment in `tools/py` with UnityPy, and your own copy of the game in `instances/retooled`. No game files are included here. `d3dcompiler_47.dll` and the small compiler built from `tools/hlslc/hlslc.c` go in `tools/hlslc`.

- `scripts/package.sh` builds the shaders and plugin, then packs the mod into `dist/`.
- `scripts/up.sh` starts a test copy of the game on a hidden display, and `scripts/reload.sh` loads new code into it while it runs.
- `docs/research/` holds notes from studying about 230 KSP graphics repositories, with their licences.

## Credits

- The two files `tools/template*.bundle` are emptied asset bundles from [Scatterer](https://github.com/LGhassen/Scatterer) and [Deferred](https://github.com/LGhassen/Deferred), by Ghassen Lahmar, GPL-3.0. They serve only as containers for our own shaders.
- The gullies follow the idea of Rune Skovbo Johansen's erosion filter, written afresh.
- The game is by Squad and is not part of this project. Firmament is unofficial.

## Licence

[GPL-3.0](LICENSE)
