# Firmament

One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Needs KSP Retooled 1.13 on Direct3D 11, Deferred, Shabby and Harmony. GPL-3.0. Current build: 0.3.0.
Install: unzip into the game folder. Settings: Ctrl+Alt+F. Do not combine with Scatterer, EVE, TUFX, Parallax or Firefly yet.

## Seen working in game
Sky, haze, 3D clouds with ground shadows, sea, planets from orbit (Kerbin, Eve, Jool), the Mun's surface, sun and sky
light with bounces, engine exhaust and launch smoke that light the scene, reentry plasma, ground relief, grass, trees with shadows, stones, air on distant worlds, map view, part
metal and glass, cockpit, hangar and Space Center views, settings window, automatic quality, clean install from zip.

DLSS at half resolution on a 4K screen (Retooled's own setting), sharper than native 4K without it.

## Cost: not established
An earlier note claimed 9 to 10 ms per frame at 1080p. That came from `scripts/gpucost.sh`, which repeats stages and
misses part of the cost. Whole-frame timing gave 41 ms with Firmament and 18 ms without at 1080p, and 79 against 33 at
4K (`scripts/frame.sh`, best of 70 frames), but another program was using most of the card and repeats varied by half
or more. Treat it as "costs more than 10 ms, amount unknown". Measure again on an idle card with `scripts/where.sh` and
`scripts/frame.sh`. `instances/rival` holds Scatterer, EVE volumetric clouds, Parallax, TUFX and Waterfall for a comparison
that has not been run.

After the 0.2.0 clean-up, alternating runs under the same load gave 44 to 46 ms with and 23 to 27 ms without at 1080p.

The comparison must wait for a free card for a second reason: the rival stack needs several GB of video memory, and
starting it beside a running compute job could make that job fail.

## Written, not checked
Sky colour for planet packs, hiding Waterfall plumes.

## Not started
EVE and Scatterer configs, Waterfall templates, running beside other visual mods.

## Known faults
Four errors from KSP's own terrain code while teleporting between worlds in tests; cause not established.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` waits for 14 GB of free memory, then boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
