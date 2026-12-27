# Firmament

One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Needs KSP Retooled 1.13 on Direct3D 11, Deferred, Shabby and Harmony. GPL-3.0. First playable build: 0.1.0.
Install: unzip into the game folder. Settings: Ctrl+Alt+F. Do not combine with Scatterer, EVE, TUFX, Parallax or Firefly yet.

## Seen working in game
Sky, haze, 3D clouds with ground shadows, sea, planets from orbit (Kerbin, Eve, Jool), the Mun's surface, sun and sky
light with bounces, engine exhaust and launch smoke that light the scene, reentry plasma, ground relief, grass, part
metal and glass, cockpit, hangar and Space Center views, settings window, automatic quality, clean install from zip.

## Cost
About 9 to 10 ms of GPU time per frame at 1920x1080 on an RTX 2060 Super, quality 0.75, on the launch pad
(`scripts/gpucost.sh`, five runs, 9.07 to 9.98). Measured on a busy machine, so single stages vary by a few ms.
Not yet compared with other mods, and not measured at 4K.

## Written, not checked
Stones up close, sky colour for planet packs, hiding Waterfall plumes.

## Not started
Trees, EVE and Scatterer configs, Waterfall templates, DLSS, running beside other visual mods, air on distant planets.

## Known faults
Four errors from KSP's own terrain code while teleporting between worlds in tests; cause not established.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` waits for 14 GB of free memory, then boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
