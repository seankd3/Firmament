# Firmament

One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Targets KSP Retooled 1.13 on Direct3D 11 and currently needs Deferred. GPL-3.0. Early development, not ready to play.

## Seen working in game
Physical sky and haze, 3D clouds with ground shadows, a sea with depth, planet surface from orbit, physically based
sun and sky light with bounced light and contact shadows, bloom, automatic exposure, film colour, raymarched engine
exhaust that lights its surroundings, launch smoke, ground relief, early grass (still specked with dark blades).

## Written and compiling, never run in game
Reentry plasma, the settings window (Ctrl+Alt+F), automatic quality, the latest grass colour, cockpit and hangar image
pass, part metal/paint/glass, stones, airless ground, hiding Waterfall plumes.

## Not started
Trees, reading EVE and Scatterer configs, drawing Waterfall templates, other planets checked, DLSS checked, tests with
other mods. GPU cost is unmeasured: `scripts/gpucost.sh` gave nonsense on a loaded machine and needs a quiet one.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` waits for 14 GB of free memory, then boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
