# Firmament

One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Needs KSP Retooled 1.13 on Direct3D 11, Deferred, Shabby and Harmony. GPL-3.0. Current build: 0.3.4.
Install: unzip into the game folder. Settings: Ctrl+Alt+F. Firmament turns itself off beside Scatterer, EVE, TUFX, KS3P, KSPRaytracing, Firefly or Cinematic Shaders.

## Seen working in game
Sky, haze, 3D clouds with ground shadows, sea, planets from orbit (Kerbin, Eve, Jool), the Mun's surface, sun and sky
light with bounces, engine exhaust and launch smoke that light the scene, reentry plasma, ground relief, grass, trees with shadows, stones, air on distant worlds, map view, part
metal and glass, cockpit, hangar and Space Center views, settings window, automatic quality, clean install from zip.

DLSS at half resolution on a 4K screen (Retooled's own setting), sharper than native 4K without it.

## Cost
Alternating mod on and off within one run (`scripts/snippets/toggle.csx`), 1920x1080, quality 0.75, RTX 2060 Super,
other programs running throughout, 200 frames each way:
- 0.3.1, launch pad, three runs: median 5 to 12 ms more with the mod.
- 0.3.4, runway, four runs: median between 2 ms less and 3 ms more; best frames 2 to 5 ms more. Plants made no clear
  difference. One earlier run on the same view gave 36 ms more and is taken to be interference.
- 0.3.4, runway at 3840x2160, one run only: median 17 ms more, best frames 23 ms more.
An idle machine is still needed for firm figures.

## Comparison with other mods: not done
- Scatterer 0.0878 on Retooled makes the NVIDIA driver fault (Xid 13) even with Firmament off.
- The installed premium clouds with that Scatterer draw a solid magenta screen on both Retooled and KSP 1.12.5.
- A clean free stack from CKAN on KSP 1.12.5 (`instances/classic`) crashed while loading; cause unknown.

## Planet packs
Scatterer atmosphere settings load. EVE layers give clouds height, colour and map where Firmament has none of its own.
Six-sided maps are checked on Duna; flat maps follow the same rules but have not been seen in game.

## Motion
`scripts/motion.sh` measures flicker. Camera still, mean change out of 255: orbit 0.6, pad 1, lawn 1.5 (ground part),
forest 3.5. Thin grass still shimmers while turning.

## Written, not checked
Standing down on Parallax ground, hiding Waterfall plumes.

## Not started
Waterfall templates, running beside other visual mods.

## Known faults
Four errors from KSP's own terrain code while teleporting between worlds in tests; cause not established.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` waits for 14 GB of free memory, then boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
