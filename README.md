# Firmament

One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Targets KSP Retooled 1.13 on Direct3D 11 and currently needs Deferred. GPL-3.0. Early development, not ready to play.

## Works today
Physical sky and haze, 3D clouds with ground shadows, a sea with depth, planet surface from orbit, physically based
sun and sky light with bounced light and contact shadows, bloom, automatic exposure and film colour.

## Not done
Engine plumes, reentry, grass and rocks, terrain detail, other planets' air seen from afar, cockpit and editor views,
settings screen, automatic quality, DLSS testing, any real performance measurement, testing with other mods.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
