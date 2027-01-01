# Development log

What each build changed, how it was checked and what it cost. The newest builds are further down. The front page is [README.md](../README.md).


One renderer for Kerbal Space Program's light, air, clouds, sea and planets, instead of a stack of separate mods.
Needs KSP Retooled 1.13 on Direct3D 11, Deferred, Shabby and Harmony. GPL-3.0. Current build: 0.9.57.
Install: unzip into the game folder. Settings: Ctrl+Alt+F. Firmament turns itself off beside Scatterer, EVE, TUFX, KS3P, KSPRaytracing, Firefly or Cinematic Shaders.

## Seen working in game
Sky, haze, 3D clouds with ground shadows, sea, planets from orbit (Kerbin, Eve, Jool), the Mun's surface, sun and sky
light with bounces, engine exhaust and launch smoke that light the scene, reentry plasma, ground relief, grass, trees with shadows, stones, air on distant worlds, map view, part
metal and glass, cockpit, hangar and Space Center views, settings window, automatic quality, clean install from zip.


## Cost
Alternating mod on and off within one run (`scripts/snippets/toggle.csx`), 1920x1080, quality 0.75, RTX 2060 Super,
other programs running throughout, 200 frames each way:
- 0.3.1, launch pad, three runs: median 5 to 12 ms more with the mod.
- 0.3.4, runway, four runs: median between 2 ms less and 3 ms more; best frames 2 to 5 ms more. Plants made no clear
  difference. One earlier run on the same view gave 36 ms more and is taken to be interference.
- 0.3.4 at 3840x2160 gave 17 ms more, but that is withdrawn: video memory was full (7 MB free, another program held
  3.5 GB), so buffers sat in main memory. One 4K copy took 7.8 ms there against 0.12 at 1080p and 0.25 at 1440p.
Graphics time of our own stages (`scripts/gpucost.sh`, each repeated 48 times, card otherwise nearly idle), launch pad at
1920x1080: 0.3.5 gave 3.5 to 6.0 ms over six runs, 0.3.6 gave 3.1, 3.9 and 3.9. Light and sea take about half.
4K with free video memory is unmeasured. An idle machine is still needed for firm figures.

0.5.1, card shared with other work, same view before and after: launch smoke filling the screen 34 to 5.5 ms for all our
stages (whole frame 52 to 21), orbit over clouds 6.4 to 4.6. The ice cloud layer cost too little to measure. Compare only
within a pair: the card was about twice as slow as in the quiet figures above.

## Comparison with other mods
Rivals: Scatterer 0.0878, EVE Redux 1.11.7, TUFX 1.1.1, Deferred 1.3.5, Waterfall 0.11 on KSP 1.12.5 (`instances/classic`).
`scripts/both.sh` alternates the two games, vsync off, 1920x1080, three 5-second frame counts per line (2026-12-27).
Firmament 0.4.9 against the rivals, frames per second:

| | launch pad | orbit at 100 km |
|---|---|---|
| ours, round 1 | 90 59 72 / 84 80 76 | 81 61 65 |
| rivals, round 1 | 58 61 70 / 52 51 51 | 41 33 37 |
| ours, round 2 | 41 39 44 / 32 39 39 | 54 51 41 |
| rivals, round 2 | 53 81 78 / 78 69 44 | 44 40 44 |

Orbit went to us both times; the pad was one round each. Other work on the machine moves these numbers a lot. It compares
whole setups, so Retooled's own speed is part of ours. In the rivals' favour: no Parallax, no Scatterer ocean. Against them:
about 25 MB of video memory was free, ours had 127 to 346. An earlier reading of 30 fps for our orbit is withdrawn: the test
script had broken the ship's orbit and the game was logging errors every frame.
Firmament 0.5.0, three rounds later that morning with the machine far busier (load 14 to 24 on 8 threads): launch pad mean
31.5 against 28.0 for the rivals, orbit mean 25.0 against 28.6. Runs of the same game ranged from 8 to 48, so this is a tie
and shows only that a crowded processor hides the difference. Raw output: `docs/race-0.4.9.txt`, `docs/race-0.5.0.txt`.
Firmament 0.5.1, three rounds at load 12 to 19, mean of each round's middle reading, ours against rivals: pad 41.0 and 42.5,
engines lit 45.3 and 45.9, orbit 44.8 and 34.5 (orbit two rounds to one). Raw output: `docs/race-0.5.1.txt`. Pictures of both:
`docs/versus-0.5.3.jpg`, `docs/versus-kerbin.jpg`, `docs/versus-worlds.jpg` (rivals left; the last row of the first is ours alone).
Firmament 0.5.4, three rounds at load 8 to 18, same measure, ours against rivals: pad 95.9 and 77.2 (two rounds of three),
engines lit 84.7 and 58.5 (all three), orbit 61.0 and 54.1 (two of three). Raw output: `docs/race-0.5.4.txt`. Ground level
pictures: `docs/versus-ground.jpg`. Cockpit, parts, night launch: `docs/versus-close-0.5.7.jpg`. Reentry, Jool, Space Center, Tylo: `docs/reentry-jool-0.6.0.jpg`, `docs/versus-0.6.1.jpg`.
A 0.5.6 race at load 19 to 33 is void: both games ran at about 20 frames a second (`docs/race-0.5.6.txt`). `scripts/both.sh`
now waits for a load under 7 before starting each game.
**Best figures so far, 0.5.6, 1920x1080, three alternating rounds, sixteen samples a view.** Compared by the upper quartile,
because other programs can only slow a sample; medians point the same way. Mean over rounds, ours against rivals:

| | upper quartile | median | best sample |
|---|---|---|---|
| launch pad | 95.7 / 70.6 | 74.9 / 65.0 | 127.6 / 102.9 |
| engines lit | 87.1 / 68.6 | 64.9 / 54.9 | 106.5 / 87.0 |
| orbit | 75.9 / 53.9 | 62.1 / 46.5 | 111.4 / 78.5 |

By upper quartile ours won all three launch rounds, two of three on the pad and two of three in orbit. Our third round ran
on a quieter machine (load 6 to 9) than the rivals' (11 to 16). Raw: `docs/race-0.5.6-final.txt`; an earlier three-sample
run is in `docs/race-0.5.6-calm.txt` (orbit 3 of 3, 90.8 / 68.5; pad and launch disturbed).
0.5.8, same measure (upper quartile, mean of three rounds, ours / rivals): pad 107.4 / 71.7 (three of three), engines lit
82.4 / 78.7 (one of three, so level), orbit 70.9 / 59.0 (two of three). Best samples 123 / 97, 104 / 87, 108 / 78. In the
third round, the one where both games had a similar quiet machine (load 6 to 11), ours led all three. Raw:
`docs/race-0.5.8.txt`.
0.6.1, same measure (ours / rivals): engines lit 75.9 / 60.1 (three of three), orbit 75.7 / 57.0 (three of three, the first
by a hair), pad 67.5 / 72.2 (two of three; other programs were on our graphics card in all three pad readings, 22 to 51%
at the median). Raw: `docs/race-0.6.1.txt`.

0.8.0, same measure (ours / rivals): pad 50.5 / 49.7 and engines lit 65.1 / 48.5 (two rounds of three each), orbit 47.1 / 40.4
(two of three), on a crowded machine (load 10 to 18). Raw: `docs/race-0.8.0.txt`.

**All twelve rounds measured this way (0.5.6, 0.5.8, 0.6.1, 0.8.0), ours / rivals:** pad 80.3 / 66.1, engines lit 77.6 / 64.0,
orbit 67.4 / 52.6. Ours took nine rounds of twelve in each. None of them time the woods.

**Firmament 0.8.2, the calmest race so far (load 5 to 9), three rounds, ours / rivals, upper quartile:** pad 123.9 / 97.8,
engines lit 105.8 / 77.6, orbit 107.3 / 49.2. Ours took all nine rounds. The rivals had little free video memory while
another program held 3.5 GB, which may cost them, most of all in orbit. Raw: `docs/race-0.8.2.txt`.
All fifteen rounds with this measure: pad 89.0 / 72.4, engines lit 83.2 / 66.7, orbit 75.4 / 51.9, twelve of fifteen each.

**0.8.5, calm machine (load 4 to 9), ours / rivals, upper quartile:** pad 124.1 / 96.3, engines lit 109.0 / 80.0, orbit
109.3 / 60.2. Ours took all nine rounds again. Free video memory after each game: ours about 490 MB, rivals about 50, so
memory pressure may be holding them back. Raw: `docs/race-0.8.5.txt`.
All eighteen rounds with this measure: pad 94.9 / 76.4, engines lit 87.5 / 68.9, orbit 81.0 / 53.3, fifteen of eighteen each.

**0.8.8, calm machine, ours / rivals, upper quartile:** pad 123.2 / 102.4, engines lit 110.5 / 70.9, orbit 108.5 / 79.1. All
nine rounds ours, for the third time. Raw: `docs/race-0.8.8.txt`.

**0.9.0, calm machine, ours / rivals, upper quartile:** pad 123.1 / 101.9, engines lit 108.4 / 84.8, orbit 106.9 / 79.5, all
nine rounds ours. Raw: `docs/race-0.9.0.txt`. The four calm races together (0.8.2, 0.8.5, 0.8.8, 0.9.0; twelve rounds a place): pad
123.6 / 99.6, engines lit 108.4 / 78.3, orbit 108.0 / 67.0, all thirty-six rounds ours.

**0.9.2, calm machine (load 4 to 8), ours / rivals, upper quartile:** pad 122.8 / 93.5, engines lit 110.2 / 76.4, orbit 109.1 / 79.0,
all nine rounds ours. Woods: hills 98.2 / 93.0 (two of three; one rival round of 76.7 pulls theirs down, the others were 105.4 and 97.0),
highland 95.4 / 95.0 (two of three). So the woods are level again, with about a third more trees than in 0.8.7, which led there. Raw:
`docs/race-0.9.2.txt`, `docs/race-woods-0.9.2.txt`.

**0.9.3:** trees beyond 170 m use a third of the triangles: plants and stones 1.34 to 0.99 ms at one woods spot, 1.75 to 1.50 at the
other, the picture the same by eye. Trees found late, as when a hill is cleared, now grow in over about half a second; on the glide
that showed five sudden changes among far trees there are none.
Woods race, load 4 to 7, ours / rivals: hills 100.0 / 99.1 (one round of three), highland 98.8 / 95.3 (three of three). Ours gained 2 to 3
frames on 0.9.2; ahead on the highland, level on the hills. Raw: `docs/race-woods-0.9.3.txt`.

**0.9.4:** flowers fan out from one root and droop, ferns stand as a vase (`docs/versus-parallax-flowers-0.9.4.jpg`). Contact shadows are
skipped where a tree already shades the ground: lighting 2.37 to 2.29 ms at the hills spot. Not raced.

**0.9.5:** pines close up carry single tapering needles of uneven length (`docs/pine-close-0.9.5.png`), bells are shaded as cups, ferns are a
deeper green. Same camera, place and hour as Parallax: `docs/versus-parallax-matched-0.9.5.jpg`. Not raced.

**0.9.6:** straw-coloured grassland is brought to a living green, on the land, the blades and the space centre's lawns alike, fading out
between 3 and 16 km so it still meets the view from orbit. Flower fields side by side, same camera and hour but different places:
`docs/versus-parallax-flowers-0.9.6.jpg`.

**0.9.6 raced, calm machine (load 4 to 10), ours / rivals, upper quartile:** pad 124.7 / 104.4, engines lit 108.8 / 85.5, orbit 109.5 / 89.8,
all nine rounds ours. This is the rivals' best orbit average so far (49 to 80 before), so earlier orbit leads overstated the gap. Woods: hills 99.9 / 84.1
(two of three), highland 97.9 / 81.9 (three of three), but three of the six rival readings were disturbed (55 to 76); in the other three
the sides are within 1 to 4. Raw: `docs/race-0.9.6.txt`, `docs/race-woods-0.9.6.txt`.

**0.9.7:** flower spikes always face the camera and are shaded as rounded columns with two layers of bells, where flat strips had often
been seen edge on; ferns larger. No measurable cost. `docs/versus-parallax-flowers-0.9.7.jpg` (different light and place). Trimming ground
relief beyond 900 m was tried for speed and saved nothing. Not raced.

**0.9.8:** each flower spike has its own wandering whorls, bell sizes and gaps; fern fronds are lanceolate with lobed leaflets, young ones
upright and old ones laid out (`docs/flowers-0.9.8.png`, `docs/ferns-0.9.8.png`). Contact shadows are skipped on ground hidden by
grass: lighting 2.31 to 2.12 ms at the hills spot, 1.67 to 1.62 at the highland one. Skipping far trees in the shadow map saved nothing.
Woods race, load 4 to 8, ours / rivals: hills 101.9 / 99.1 (two of three), highland 97.6 / 89.9 (three of three). Raw:
`docs/race-woods-0.9.8.txt`. The five woods races since 0.8.7 together, fifteen rounds a place, medians: hills 100.3 / 96.7, highland
97.5 / 93.0. A small lead of 4 to 5%, by medians because some rival rounds were disturbed.

**0.9.9:** tree shadows have smooth edges (samples are weighted by position; no measurable cost). Reentry burns orange with tumbling,
grit-free flames, hides what is behind it, and heats the faces that meet the air: `docs/versus-reentry-0.9.9.jpg`. Space Center by day:
`docs/versus-ksc-day-0.9.9.jpg`. Plants: `docs/versus-parallax-flowers-0.9.9.jpg` (closer and in brighter light than theirs). Not raced.
The shader build now refuses code hidden behind a // comment, a slip that had stopped several builds.

**0.9.10:** reentry fire is worked out on the coarse grid that smoke uses, with only the hull's glow at full sharpness: air, clouds and
effects 2.57 to 1.75 ms in one matching view. By day it is hotter and stops the blue behind it, so it stays orange over the sea
(`docs/reentry-day-0.9.10.png`). The sun's glint seen from high up no longer shows the wave tiles as a grid.

**0.9.10 raced, calm machine (load 4 to 10), ours / rivals, upper quartile:** pad 124.9 / 105.7, engines lit 109.8 / 87.4, orbit
110.1 / 78.6, reentry at 45 km 106.7 / 75.7. All twelve rounds ours. Reentry was raced looking up at space, the same view for both
(`docs/versus-reentry-race-0.9.10.jpg`); looking down at the planet costs us about 2 ms more and was not raced. The rivals' orbit
swung from 56 to 98. Raw: `docs/race-0.9.10.txt`.

**0.9.11:** the map of tree shadows is redrawn every second frame and slid with the camera between; bounce light takes one slice on
leaves and grass. All our stages: hills spot 4.71 to 4.54 ms, highland 3.88 to 3.60. Reentry flames are smoothed, so the grain in their
tails is gone (`docs/reentry-0.9.11.png`).

**0.9.11 raced, calm machine (load 3 to 10), ours / rivals, upper quartile, all twenty-one rounds ours:** pad 124.4 / 107.2, engines lit
109.0 / 87.5, orbit 108.9 / 92.9, reentry looking up 110.3 / 75.3, reentry looking down 89.8 / 60.7, woods hills 104.4 / 96.8, highland
100.2 / 93.3. The woods lead is now 7 to 8%. Looking down, the rivals' fire is still the brighter
(`docs/versus-reentry-down-0.9.11.jpg`). Raw: `docs/race-0.9.11.txt`, `docs/race-woods-0.9.11.txt`.

**0.9.12:** reentry fire wraps the ship's flanks as well as the faces that meet the air, and burns harder when the sunlit planet is behind
it (`docs/versus-reentry-down-0.9.12.jpg`, `docs/reentry-night-0.9.12.png`). No fire at Mach 1.2 or 2.8 low down. Not raced. Upper
quartile on its own at 45 km: looking up 109 and 120, looking down 80 and 81. 0.9.11 averaged 89.8 looking down, but over desert, not
cloud and sea, so how much of that is the fire is not known.
Settled since, on one frozen view: all our stages take 6.3 ms with the 0.9.12 fire, 6.2 with the 0.9.11 one, 5.7 with none.

**0.9.13:** the lookup table for air is used up to 95% of the atmosphere's height, not 45%: 5.99 to 5.47 ms at 45 km, 5.95 to 5.39 at
60 km. Mean difference between the pictures 0.2 to 0.5% on Kerbin, Eve, Duna, Laythe and Jool.
Raced, load 4 to 9, ours / rivals, upper quartile, all fifteen rounds ours: pad 126.6 / 108.4, engines lit 110.7 / 87.8, orbit 110.2 / 97.2,
reentry looking up 118.7 / 76.4, looking down 96.9 / 58.7. The rivals' steadiest and best orbit so far, so 13% is the figure to trust
there. Raw: `docs/race-0.9.13.txt`.

**0.9.14:** seen at Parallax's own distance, height and hour, our flowers had been small and evenly scattered. They now stand taller and
wider in drifts two or three metres across, ferns are half as large again, meadow grass is taller:
`docs/versus-parallax-matched-0.9.14.jpg` (another place on Kerbin). Ferns and flowers remember where they settled, so fronds no longer
jump when their roots are off screen: turning flicker 0.41 to 0.00%. All our stages 3.6 ms at the highland spot. Not raced.

**0.9.15:** wild grass grows in tussocks that differ in height and shade, some gone to straw, over ground darkened between the stems; the
space centre's lawns stay mown. `docs/meadow-0.9.15.png`, `docs/versus-parallax-matched-0.9.15.jpg`. No measurable cost, turning flicker 0.00%.
Raced, load 4 to 9, ours / rivals, upper quartile: pad 125.3 / 110.3, engines lit 110.3 / 77.0, orbit 109.0 / 65.0, reentry looking up
118.5 / 69.4, looking down 96.3 / 53.2, all fifteen ours. The rivals ran below their usual there (orbit 97 and engines 88 in the 0.9.13
race), so the leads of that race are the fairer ones. Woods: hills 101.6 / 96.9, highland 96.6 / 93.7, two of three each, against
104.4 and 100.2 for ours in 0.9.11: the bigger plants cost 3 to 4 frames and the woods are close to level again.
Raw: `docs/race-0.9.15.txt`, `docs/race-woods-0.9.15.txt`.

**0.9.16:** distant grass is thinned faster and widened to match. Hills spot, frozen view: 173 504 blades to 80 739, plants 1.34 to 1.23 ms,
104.9 to 108.8 frames a second. Highland spot: no change (94.5 and 94.1); all our stages take 3.5 of its 13 ms, so the plants do not set
its speed.
Woods race, ours / rivals: hills 105.4 / 97.1 (3 of three), highland 98.7 / 94.3 (3 of three). Raw: `docs/race-woods-0.9.16.txt`.
Hills before and after: `docs/grass-before-after-0.9.16.jpg`.

**0.9.17:** needles and twigs thinner than a pixel merge into a solid sprig, so branches beside the camera no longer break into dots
(`docs/branches-before-after-0.9.17.jpg`); grass blades are folded, veined and dry at the tip. Matched view:
`docs/versus-parallax-matched-0.9.17.jpg`. No measurable cost. Not raced.

**0.9.18:** flower spikes are shorter, thicker and curl over; ferns a fresher green; grass is held under about 0.85 m, since 0.9.15 to 0.9.17
could grow it past two metres and bury the flowers; pine cards fold away sooner when edge on. `docs/flowers-0.9.18.png`,
`docs/versus-parallax-matched-0.9.18.jpg`. No measurable cost. Not raced.

**0.9.19:** fern fronds carry half as many leaflets again, narrow and cut into rounded teeth; flower bells have five petals. Detail fades out
where a pixel cannot show it. `docs/ferns-before-after-0.9.19.jpg`. No measurable cost, turning flicker 0.00%.
Raced, ours / rivals, upper quartile, rounds won: reentry looking up 64.5 / 52.5 (2 of 3), reentry looking down 59.2 / 43.7 (3 of 3), engines lit 81.2 / 69.4 (2 of 3), orbit 77.0 / 61.4 (3 of 3), pad 85.0 / 81.0 (2 of 3), highland 91.1 / 66.8 (3 of 3), hills 83.9 / 73.6 (3 of 3).
Raw: `docs/race-0.9.19.txt`, `docs/race-woods-0.9.19.txt`.
The machine was busy (load 8 to 15, against 3 to 10 in the calm races) and slowed both games, so these figures do not show what 0.9.19
costs; the calm races of 0.9.13, 0.9.15 and 0.9.16 remain the ones to trust.

**0.9.20:** the hottest reentry fire is gold where it had washed out to peach (`docs/versus-reentry-down-0.9.20.jpg`, same place and hour as the
rivals'). 0.9.19's petal gaps had dulled the flowers at a distance; they now close up where a pixel cannot show them
(`docs/versus-parallax-matched-0.9.20.jpg`). Turning flicker 0.00%. Not raced: the machine was busy. Cost compared since, game paused, shaders swapped in place, twice each: plants and stones 0.76 to
0.85 ms from further back and 1.25 to 1.36 close in, for 0.9.19 and 0.9.20 alike.

**0.9.21:** flower spikes differ a little in hue and brightness, with green buds at the tip and faded bells at the base:
`docs/flowers-0.9.21.png`, `docs/versus-parallax-matched-0.9.21.jpg`. Cost within 0.05 ms of 0.9.20, turning flicker checked. Not raced.

**0.9.22:** fern leaflets have matching rounded lobes with narrow cuts, where offset teeth had made them look like wavy ribbons at point-blank
range: `docs/ferns-close-before-after-0.9.22.jpg` (same ferns, game paused). Matched view: `docs/versus-parallax-matched-0.9.22.jpg`. Not raced.

**0.9.23:** a fresh sweep against the free rivals' saved views found two gaps. (1) They have city lights (EVE's pack) and we had none: Kerbin's
night side now carries our own procedural towns, on land only, faded out close to the ground, with a switch in the settings
(`docs/city-lights-0.9.23.png`, `docs/versus-city-lights-0.9.23.jpg`). 0.62 ms over the dark side at 100 km, game paused, on and off twice.
(2) The cockpit's soft shadows had been off since 0.9.11: its light pass lacked an input added there, and the later log checks never
entered the cockpit. Repaired. Also: clouds fade out at nightfall instead of ending at a straight line; ferns are larger, sparser,
dark at the heart and light at the tips (`docs/versus-parallax-matched-0.9.23.jpg`). Not raced.

**0.9.24:** city lights 0.62 to 0.14 ms: the towns' places are kept in the weather map's spare channel and looked up (skipping work with
branches had made them slower, 3.27 to 3.45 ms for the whole stage). Launch flames are longer, wider and brighter from afar, the one
view of the second sweep where the rivals looked bolder: `docs/versus-launch-0.9.24.jpg`; the rest, shot just before this build:
`docs/versus-sweep-0.9.24.jpg`. Turning flicker 0.08% in the woods. Not raced.

**0.9.25:** launch flames dim as the camera nears, so shock beads and orange edges show instead of clipping to white
(`docs/flames-close-before-after-0.9.25.jpg`). A clear daytime sky is a deeper blue; dusk, Eve and Duna looked unaffected
(`docs/versus-day-sky-0.9.25.jpg`). Turning flicker 0.03% in the woods. Not raced.

**0.9.26, the sea and the noon sky.** Wave slopes had been mirrored north to south, and two of the turned wave layers did not turn
their slopes back, so light fell on waves that were not there and the sea looked flat and smeared. Fixed; the 0.9.10 distance fade was
not the main cause, as an earlier note guessed. Waves are taller, ripples show close by, shallow views are sampled along the
pixel's footprint, and swells bend the small tile so its copies no longer line up from the air (faint rows remain in the glint far off at 1.5 km up).
Open-water foam is gone: it repeated as blobs. Noon horizon and far haze lost their mauve tint on worlds with blue air. High
cloud is whiter, palm trunks greyer. Installed copy: our stages 3.83 ms on the pad (3.62 in 0.9.25, busy PC both times), 4.69 ms on
Eve's sea, turning flicker 0.00% at both, clean log including the cockpit. Not raced. `docs/seas-0.9.26.jpg`,
`docs/versus-day-sky-0.9.26.jpg` (rivals left).

**0.9.27, foam, glint and greenery.** Whitecaps are back, each placed by its own dice so nothing repeats: they form along crests, spread
back and fade. The rows in the far glint are gone (wave roughness repeated after the pattern had been faded). Ferns: half of each
leaflet no longer turns black in low sun, natural greens, a few dead fronds. Pines were painted nearly black and are lighter; bark is
less orange. Installed copy: our stages 3.82 ms pad, 3.92 ms woods, 4.78 ms Eve's sea; turning flicker 0.01% woods, 0.00% Eve; clean log
including the cockpit. The rivals' Eve sea picture was retaken: `docs/versus-eve-sea-0.9.27.jpg` (rivals left). `docs/meadow-0.9.27.png`.

**0.9.27 race, 2026-12-28, 1080p, load 3 to 9, three rounds taking turns.** Upper quartile fps, ours / free rivals, mean of rounds: pad
124.5 / 106.1, engines lit 109.5 / 82.9, orbit 108.9 / 56.2, reentry looking up 114.7 / 75.8, down 94.1 / 57.8. Ours ahead in 15 of 15
pairs. The rivals' orbit result is not to be trusted: 43.8, 42.4, 82.3 here against 97.2 in the calm 0.9.13 race, probably video memory running
out (only 8 to 151 MB was left with them running). Same caveats as before: part of our speed is Retooled's, llama-server held 3.5 GB.

**0.9.28, broadleaf trees.** Uneven boughs, ragged crowns, whole leaves fanning outward from each twig (a leaf is kept or dropped whole, never
cut), pine trunks to the very top. Installed copy: woods 4.20 ms (3.92 in 0.9.27), turning flicker 0.00%, clean log including the cockpit.
Woods race of 0.9.27 (three rounds, ours / rivals, upper quartile): hills 105.7 / 96.2, highland 96.6 / 94.3, ahead in 5 of 6 pairs.
`docs/woods-0.9.28.png`, and an unmatched look beside older Parallax pictures, `docs/versus-parallax-0.9.27.jpg`.

**0.9.28 woods race**, three rounds, ours / rivals: hills 105.5 / 81.1 (rivals 95.8, 62.9, 84.7, so their mean is dragged down by a bad
round), highland 96.7 / 93.7. Ahead in 5 of 6 pairs, highland is close to a tie. The new trees cost no measurable frame rate (0.9.27: 105.7, 96.6).

**0.9.29, steadier while moving, a little cheaper.** Found with `glide.sh` and `blinks.py` at 2.5 m: flowers and ferns vanished once their root
slid under the edge of the screen (the ground is now carried a little past each edge), and daisies were dealt again as grass cells
changed size (now fixed to the planet and remembered). Trees that must be taken back shrink instead of blinking out, and a tree hides
when the camera is inside its trunk. Whitecaps fade fully before their cell deals again. Glides: sea at 6 m and 40 m 0 spots lost, woods
at 22 m 1; at 2.5 m what is left on the crops looked at is close branches and grass sweeping past. Three full-screen copies are gone: about 0.2 ms.
Tried and dropped: single-triangle distant grass (0.86 to 0.93 ms, no gain). Installed copy: pad 3.70 ms, clean log including the cockpit.
`docs/versus-parallax-matched-0.9.29.jpg`: Parallax left, ours right, same spots and hours, headings differ.

**0.9.29 woods race**, three rounds, ours / rivals: hills 105.0 / 86.0 (rivals 92.8, 74.8, 90.3), highland 98.2 / 79.1 (rivals 48.2, 97.1,
92.1: the first is a bad round, the other two average 94.6). Ahead in 6 of 6 pairs; in undisturbed rounds the highland lead is only a few
frames. Ours on the highland went 96.7 to 98.2 from 0.9.28, within what rounds vary by.

**0.9.30, palms and lupins.** Beside the saved Parallax pictures of the same spots (0.9.29): Duna, Mun and Minmus preferred ours by eye (Parallax's
Minmus ground was smeared, so its install may be at fault), the shore preferred theirs. Palms rebuilt: sixteen fronds from upright to
hanging, narrow leaflets of uneven length, some brown, taller and thinner trunks (`docs/versus-parallax-shore-0.9.30.jpg`). Flower spikes are slimmer
and stand up instead of sprawling (`docs/lupins-0.9.30.jpg`). Shore 4.13 ms, turning flicker 0.06% there, clean log including the cockpit.

**0.9.30 race, 2026-12-28, 1080p**, taking turns, upper quartile fps, ours / free rivals. Three rounds: pad 126.3 / 108.4, engines lit
110.7 / 77.2, orbit 111.6 / 68.9 (rivals 96.5, 52.5, 57.8; the first is the fair one), reentry up 120.7 / 75.4, down 99.3 / 62.8. Two rounds in the
woods: hills 105.8 / 90.0 (rivals 74.3 and 105.8, so a tie in the clean round), highland 99.6 / 97.5. Ours ahead in 18 of 19 pairs. 41 to 46 MB of
video memory was left with the rivals running, 186 with ours; llama-server held about 3.5 GB throughout. Woods remain close to level.

**0.9.31, cheaper woods, steadier passing through.** Measured by switching orders and settings back and forth in one frozen scene (`run/ab.csx`,
repeats to 0.01 ms): trees and rocks drawn before grass 0.32 ms, looking for blades on a checkerboard of pixels about 0.25, single-triangle
blades past about 11 m 0.12 to 0.19. Together 10.25 to about 9.6 ms a frame there. The 0.9.29 note that single triangles gain nothing came from
a noisier test and was wrong. About 0.1 is spent again on flowers near the edge of the screen, which could still vanish. A tree we pass through folds
its foliage back over the last metre and keeps its shadow; both used to go in one frame. Plants are decided at their own cell, not at the pixel that found it.
A first package of 0.9.31 had no trees at all (code after a `//` comment again); caught in the pictures, never committed. The shader
build now refuses any comment after code that ends in `;` or `}`. Installed copy: pad 3.95 ms, turning flicker 0.00% in the woods, clean log.

**0.9.31 woods race**, four rounds, ours / rivals, upper quartile fps: hills 107.8 / 97.1 (rivals 108.2, 79.6, 101.0, 99.6), highland 102.8 / 93.7
(rivals 98.4, 92.7, 92.4, 91.1). Ahead in 8 of 8 pairs. Best round against best round: hills 111.8 / 108.2, highland 103.9 / 98.4. Ours on the
highland was 99.6 in 0.9.30. Same caveats: 1080p, llama-server holding about 3.5 GB of video memory.

**0.9.32, beach grass and trees that stay put.** Dune grass stood on a square 34 cm grid; it now grows in round uneven clumps that thicken into cover
away from the water (`docs/versus-parallax-shore-0.9.32.jpg`: Parallax left, ours right, headings differ). Far palms popped in at full size: logging every
tree frame by frame (`scripts/snippets/TreeJumps.csx`) showed sound trees on hilltops being condemned again and again, because the pixel at their root can
show another hill far behind, and half-grown ones snapped to full size before shrinking. Both fixed: 131, 0 to 179 events a glide before, 0 on six glides after.
Far trunks keep about a pixel of width, so crowns no longer float. Pad 3.89 ms, turning flicker 0.00%, clean log including the cockpit.

**0.9.32 race, 2026-12-28, 1080p**, taking turns, upper quartile fps, ours / free rivals. Three rounds: pad 120.8 / 102.7, engines lit 105.8 / 81.1,
orbit 108.4 / 54.7 (rivals 44.4, 64.4, 55.3, against 97 in calm races, so do not trust that gap), reentry up 107.1 / 70.1, down 93.7 / 50.7. Two rounds: hills
105.5 / 87.3 (rivals 99.6, 75.0), highland 103.5 / 92.0. Ours ahead in 19 of 19 pairs. On the pad both sides were about 5 fps below the 0.9.30 race,
so the machine was busier; our own cost there is 3.89 ms. llama-server held about 3.5 GB throughout.

**0.9.33, full grass behind the beach.** Dune grass closes into long, broad cover a few metres above the water and still thins toward it
(`docs/versus-parallax-shore-0.9.33.jpg`: Parallax left, ours right, headings differ). Same frozen beach view, old and new by turns: about 0.2 to 0.4 ms a
frame more (10.3 to between 10.55 and 10.8). `gpucost.sh` misjudges the grass stage: it repeats the draw behind blades already there; use `scripts/snippets/SwitchOff.csx`, which switches
features off. Known: at eye level, blades at the very bottom of the screen go when their roots leave the picture. Turning flicker 0.03% on the beach, clean log.

**0.9.33 beach and hills race**, three rounds, ours / rivals: beach 99.0, 103.1, 103.5 / 101.2, 43.4, 34.2; hills 110.1, 107.8, 109.6 / 99.8, 72.0, 77.1.
Ahead in 5 of 6 pairs. The rivals' second and third rounds collapsed (video memory is the likely reason, not checked), so on the beach only the first round is a
fair pair, and there they were 2 fps ahead: call the beach level. Hills best round against best round 110.1 / 99.8.

**0.9.34, grass to the edge of the screen.** Blades whose roots are just below the picture are planted too, so no bare strip runs along the bottom and none
vanish there while moving (`docs/bottom-edge-0.9.34.jpg`: without above, with below; same build, live switch). Cost 0.07 ms on the beach. To pay for it, only the
pixel that wins a cell asks where dunes and drifts lie, and most flower cells are refused before that question. The frozen beach view read 10.3 to 10.4 ms against
10.6 to 10.7 for 0.9.33, but leftover test rockets differed between those runs, so treat the gain as likely, not measured. Tried and dropped: lighter far palms
(0.04 ms, no gain). Pad 3.62 ms, turning flicker 0.12% on the beach (0.03% in 0.9.33), clean log including the cockpit.

**0.9.34 beach and highland race**, four rounds, ours / rivals, upper quartile fps: beach 106.0, 105.0, 106.5, 106.5 / 91.3, 98.5, 95.1, 98.1 (mean 106.0 / 95.8);
highland 101.3, 95.3, 101.9, 102.0 / 89.9, 90.9, 91.1, 88.1 (mean 100.1 / 90.0). Ahead in 8 of 8 pairs, no collapsed rounds. Our slowest beach round is
above the rivals' best there in any race so far (101.2). Same caveats: 1080p, llama-server holding about 3.5 GB of video memory.

**0.9.35, worlds from space.** Same views as the saved rival pictures. Ship close-ups needed nothing. From orbit: seas were a flat pastel (space views are now
exposed a fifth lower and the haze over the sunlit middle of a world is held back), thick cloud was plain white (now shaded by its own lumps), Tylo had black
scabs (steep map slopes in low sun; by day no slope goes fully black now), planet maps are filtered in curves so craters are less square. The Mun is still
softer than the rivals' there: the map holds no more, and the game's own terrain streaks badly on Tylo. `docs/versus-worlds-0.9.35.jpg` (rivals left; place and
ship heading differ), `docs/kerbin-orbit-0.9.34-0.9.35.jpg` (other places on Kerbin). Also fixed: since 0.9.26 the noon tint switched off in one step at about 66.5 km; it now fades out by 49 km.
Close beach view, turning flicker 0.06 to 0.10% (0.12 in 0.9.34): a few blades at the bottom edge still shift, their ground is estimated. The usual beach
view reads 0.00 to 0.03%. Using true distance for blade size did not help and was dropped. Pad 3.83 ms, reentry 2.98 ms, clean log including the cockpit.

**0.9.35 race, 2026-12-28, 1080p**, three rounds taking turns, ours / rivals, upper quartile fps: pad 123.4 / 101.1, engines lit 108.2 / 85.2, orbit 109.3 / 55.0,
reentry up 111.0 / 66.5, down 93.9 / 48.6. Ahead in 15 of 15 pairs. Load was 7 to 16, much of it disk waiting (processor 66 to 69% idle when sampled at the
start), above the usual limit of 8. Ours barely moved between rounds; the rivals ran below their calm figures (orbit 97, reentry 69 to 80 and 53 to 67), so these
gaps are wider than in quiet races. 12 to 156 MB of video memory was left with the rivals running, about 170 with ours.

**0.9.36, craters from orbit, steadier beach edge.** Airless worlds get small craters with bowls and rims, fixed to the ground, seen from about 9 km out and
fully from 30; they are drawn, not terrain, and fade as you near. The 0.9.35 note that the Mun's map was the limit was wrong: only Tylo used the map near the ground,
the rest kept the game's own terrain and none of our detail. Terrain slopes and colour are still kept there; the craters and hills are now added. The far-planet
path uses the same code (`shaders/ground.hlsl`). Seen on the Mun (15, 25, 40, 65 km and the sunset line), Tylo, Minmus, Moho, Dres: `docs/versus-mun-0.9.36.jpg`
(rivals left), `docs/mun-sunset-line-0.9.36.png`. Known: Dres shows faint blocky streaks from the game's own ground, as Tylo did. Blades planted past the screen edge take the
slope of the ground round about: close beach view 0.01 to 0.02% turning flicker (0.06 to 0.10 before). Mun orbit turning flicker 0.47%, 0.56% before the
craters. Pad 3.43 ms, Mun orbit 2.25 ms, clean log including the cockpit. Not raced.

**0.9.37, new weather.** The home world's weather map now has hurricanes near the equator, broad spiral storms farther out, long fronts and
sheets of low broken cloud. Clouds grow to different heights (the layer now reaches 7.8 km, was 5.2), so tops catch the sun and valleys fall into blue shade, and high ice
cloud is thinner from space. Laythe and Eve share the weather. Dres uses its planet map like Tylo, which removes its streaks. Installed copy: version confirmed, clean log,
turning flicker 0.00% at the pad and in orbit, 0.29% above a storm. Cost on a busy PC: clouds at the pad about 1.1 to 1.45 ms against 0.95 to 1.2 before; orbit too noisy to call. Not raced.
`docs/hurricane-0.9.37.png` (test build), `docs/pad-0.9.37.png`, `docs/orbit-clouds-0.9.36-0.9.37.jpg` (different places, old left, test build right). Known: high ice cloud still looks woolly from orbit and blotchy from just below.
A Parallax speed race was tried on 2026-12-29 and gave up: the PC stayed too busy.
`scripts/sky.sh` aims a camera at the sky; `scripts/snippets/OverStorm.csx` parks above a hurricane.

**0.9.38 and 0.9.39, fire, smoke, hulls and woods.** Reentry has a thin glowing shock ahead of the ship and a ragged wake that closes in behind it, and the hull shows through its own fire. Launch smoke is
denser, shaded by the sun and by its own folds. Hull panels are slightly uneven, metal is brushed. High ice cloud is combed into threads. Around the Space Center woods stand in groves, clear of the runway, pad and buildings,
and tree shade reaches farther when seen from higher up. The Space Center's painted contact shadows are hidden (they shone through smoke; ours are worked out from the scene) and its lamps are now covered by smoke and haze.
Installed 0.9.39 checked in full (version, clean log, cockpit, pad, launch, reentry, woods, Space Center); 0.9.38 likewise: clean log, turning flicker 0.00% at the pad, 0.95% in orbit (nearly all stars, a little on some clouds). GPU cost on a busy PC: launch 5 to 6 ms, reentry about 4.3 ms; the old version was not measured in the same scenes.
`docs/reentry-0.9.38.png`, `docs/launch-0.9.38.png`, `docs/space-center-0.9.39.png` (all test builds). `scripts/sky.sh` switches our fire off for its pictures and back on after; before that fix it left it off and the next reentry pictures showed the game's own.

**0.9.40, craters all the way down, finer trees.** Airless worlds get small craters at every size from 1.3 km cells down to 37 m, seen from about 100 m up to orbit; before, the ground between 1.5 and 9 km had none. They are drawn, not terrain,
and each size fades before you are close enough to tell. Spruces are darker, shaded within and finer twigged; broad leaves are smaller and in three layers. Wood view 3.8 ms, turning flicker 0.00%; Mun 0.45%.
`docs/highland-0.9.40.png`, `docs/mun-descent-0.9.40.png` (test build). Known: stones can hang in the air for a moment after a jump to a new place, until the ground there has loaded.

**0.9.41, moons without stripes.** The game's own ground on Moho, Gilly, Ike, Dres, Tylo, Vall, Bop, Pol and Eeloo smears into stripes, blocks and seams beyond a kilometre or so, so their planet map takes over between 0.9 and 3.5 km.
Only the Mun and Minmus keep the game's ground up to 9 km. This corrects 0.9.37, which called Dres fixed: that was true from orbit only. `docs/moons-before-after-0.9.41.jpg` (Vall and Pol, before left).
0.9.40 and 0.9.41 were checked as installed: clean log, flicker 0.00% in the woods and 0.17 to 0.19% at the Mun (mostly stars).

**0.9.42, craters with depth.** Checked as installed (version, clean log, cockpit, pad, launch, Mun, Vall, Minmus). The drawn craters are now bowls to the eye: the view ray is followed down into each, so far walls rise and near rims hide the floor, and a low sun leaves the floor in shade. The terrain itself stays flat for landing legs.
Ground steady while turning near the Mun (0.13 to 0.40%, stars). Launch smoke takes 26 steps instead of 36: 4.40 to 3.93 ms best for air, clouds and effects, settings taking turns in one scene (`scripts/snippets/ShaderTurns.csx`). Fewer steps in the
reentry fire saved nothing measurable, and skipping clear air in the smoke did not either, so neither was kept. High ice cloud checked from just below: threads, not blotches. `docs/mun-bowls-0.9.42.png`, `docs/ice-cloud-0.9.42.png` (test build).

**0.9.43, lighter at 4K.** Checked as installed (version, clean log, cockpit, pad, launch and Mun at 4K, woods; turning flicker 0.00%). Clouds, smoke and bounced light stop growing past 1300 lines (`LocalView.Sharp`). At 3840x2160, settings taking turns three times each on a busy PC, our mean GPU cost went from 12.2 to 10.3 ms on the pad and from 21.0 to 16.4 ms with
engines lit, with no difference I could see side by side. 1080p is unchanged. Raw: `docs/race-4k-soft-0.9.43.txt` (its two hill views had not finished loading: ignore them).

**0.9.44, no slices in low clouds.** Checked as installed (version, clean log, cockpit, pad, launch, woods, sea; turning flicker 0.00%). Looking level at big clouds, strides of nearly a kilometre could cut them into stripes (seen once, at 4K, in `run/shots/s4_h9999.png`; I could not bring that exact cloud back to prove it gone). The march now steps
back when it meets a cloud and takes its face in steps of 110 m or 1.3% of the distance, growing behind it, and spreads its looks towards the sun. Costs about 0.2 ms at the pad (best 2.09/2.38/2.10 against 1.99/2.07/1.88). `docs/under-cloud-0.9.44.png`.

**0.9.45, weathered slopes and lightning.** Checked as installed (version, clean log, cockpit, pad, launch, hills, Duna, Mun, Eve; turning flicker 0.00%). Slopes on worlds with air get gullies that run downhill and branch (`Gullies` in `shaders/ground.hlsl`, after the idea of Rune Skovbo Johansen's erosion filter, written afresh). Shading only: outlines against the sky are still the game's.
GPU cost over mountains 4.02 ms with ground detail against 3.87 without, on a busy PC, so within the noise. Tall storm clouds flicker from inside at night. Spruce boughs are ragged and their twigs uneven. `docs/gullies-before-after-0.9.45.jpg` (test build).
0.9.44 in motion: after flying 3.8 km at 8 m a frame over woods, 0.6 to 1.5% of the picture was still arriving at each stop; over the Mun 0.1 to 1.3%. `scripts/dusk.sh` runs the sun down and looks for jumps in brightness.

**0.9.44 beside Parallax** (stock settings, with the free rivals): `docs/versus-parallax-0.9.44.jpg`, ours left. By eye ours ahead on the Mun, launch and reentry fire; Parallax ahead on flowers and grass blades close up, rock texture on the Mun, and
sharpness of ground and cloud during reentry, where ours smears. Edge smoothing is not the cause: the smear is the same with it off. The two sets' exposures differ (theirs came out dark). Their launch pad clouds were blown out to plain white in our copy, a fault of this install, so the pad views are left out and prove nothing.

**0.9.46, sharp clouds in fast flight, rubble on the moons.** Checked as installed (version, clean log, cockpit, pad, reentry, orbit, Mun, Vall, Tylo near the ground, Dres; turning flicker 0.00% at the pad, 0.06% in reentry, 0.33% in orbit, mostly stars). Clouds went soft during reentry for two reasons: their fine detail faded from 22 km out (now from 50 km), and the blend with earlier frames was looked up with a plain filter, which softens a little more each frame
when the ship moves fast (now a Catmull-Rom lookup, trusted less while things move). Detail farther out costs nothing measurable (best 4.97/4.84/5.57 ms against 5.07/5.04/5.22). Airless ground has broken rock between the craters at two finer sizes. Streaky worlds now switch to their planet map between 350 m and 1.5 km: Tylo still showed stripes at 1 to 3 km. That exact view was not retaken after the change. `docs/reentry-clouds-0.9.46.png`, `docs/mun-rubble-0.9.46.png`.

**0.9.47, meadows up close.** Checked as installed (version, clean log, cockpit, pad, launch, meadow; turning flicker 0.14% among flowers, 0.00% elsewhere). Grass blades are broader; flower spikes are fewer, thicker and rounder, with larger bells that shade each other. Storm lightning is brighter but still all but invisible: only about 3% of the world's cloud counted as storm (fixed after this build). Tylo is clean at 5 and 7.5 km (test build). The sunset "jumps" of `scripts/dusk.sh` were clouds
passing the horizon: seen frame by frame, sky and clouds go from gold to red to dark without a step (`docs/sunset-0.9.46.png`). Two Parallax hill pictures (`run/shots/par44_gt_hills*.png`) were overwritten by ours; the side-by-side in `docs/versus-parallax-0.9.44.jpg` was made before that.

**0.9.48, storms that flash.** Lightning now looks at the weather where it strikes, in 15 km cells, so real storms light up: a white-violet heart whose light soaks out through the cloud, gone in a fraction of a second. Night side only. Red daisies no longer glow.
Checked as installed (version, clean log, cockpit, pad, highland meadow, night hurricane from three sides; turning flicker 0.00% in the meadow, 0.19% over the night side). Orbit over night storms 5.3 ms on a busy PC. `docs/night-storms-0.9.48.png`. `scripts/snippets/Flashes.csx` watches a view and keeps the moments that brightened most.

**0.9.49 and 0.9.50, pines with body, real coasts from high up.** Each bough of a near conifer is crossed by a second, narrower one, so it has thickness from any side. On ocean worlds ground beyond 12 to 32 km takes its colour from the planet map with noise-frayed edges: the game paints distant
beaches in blobs kilometres wide, which I had taken for blurred clouds (they stayed with clouds switched off). So 0.9.46 fixed the clouds only; this fixes the ground. Haze seen looking down eases off from 21 km up instead of at the top of the air. `docs/coasts-before-after-0.9.50.jpg`, `docs/pine-wood-0.9.50.png`.
0.9.50 checked as installed (version, clean log, cockpit, pad, reentry, 66/72/100 km, Laythe, woods; turning flicker 0.00% in the woods, 0.08% in reentry). One hill picture showed the sea where the ground should be: the camera was under the slope. In six more visits (`run/t53.out`, `run/t54.out`) water showed only when the camera measured 0.4 to 3.7 m below ground, as the test ship slid downhill; ground is not drawn from beneath. Whether the plain game lets its camera sink the same way was not tested.
A test camera moved by hand leaves the game's distant-sky camera behind and can show a white band in the sky; the game's own camera does not. The toned-down red daisies were not caught close up.

**0.9.51, crisper land from high up, rock on the Mun.** Land beyond about 12 km has dark woods and pale open patches with crisp edges, finer hills and bare rock on steep slopes (`docs/reentry-land-0.9.51.jpg`,
`docs/mountains-0.9.51.jpg`). The Mun gains fields of broken rock; bumps no longer turn black on sunlit slopes, though a little grit is left at shadow edges (`docs/mun-0.9.51.jpg`). Lighting skips work on open ground and far land: eight rounds in turns,
median of best readings, new / old: far land 3.73 / 3.99 ms, Mun 6.02 / 6.44, woods 3.56 / 3.71, pad 4.12 / 4.02. By quarter readings the gap is 1 to 4%, and the pad is 7% slower, all on a busy PC, so call it no clear gain. Raw: `docs/light-turns-0.9.51.txt`.
Checked as installed: version, clean log, cockpit, pad (4.93 ms for all our stages), Mun, reentry; turning flicker 0.27% over the Mun, 0.30% in orbit. The woods view landed under a hill and was not checked in the installed copy; the same lighting was seen there in the test build. Not raced.

**0.9.52, no more streaks on the ground, finer far ridges.** The game places ground textures by a running sum of every shift of the world's origin; once it is large the card cannot hold it finely and the ground turns to streaks or a weave (seen on Duna and the Mun in
earlier pictures here, and on Duna with Parallax). `src/SteadyGround.cs` starts the sum again in space, high up or on arrival, and at 250 km at the latest. Same spot after: `docs/duna-0.9.52.jpg`. `src/FineLand.cs` has the game keep each size of ground square out to twice the distance, which
clears the saw teeth from far crater rims (`docs/mun-rims-before-after-0.9.52.jpg`). About three times the squares. Quarter readings, off to on: in the calmest round -0.6 to +0.6 ms, in a busy one +2 to +8, so it runs only while quality stands at full, and has a switch. Flying at 700 m/s showed no cost beyond the noise.
Raw: `docs/fine-land-0.9.52.txt`. Shadow edges on airless worlds fade instead of breaking into grit; slabs on Duna have uneven beds. Checked as installed: version, clean log, cockpit, pad (4.85 ms for all our stages), launch, woods, flight, seven other worlds, turning flicker 0.00%. Beside Parallax with the free rivals
(left): `docs/versus-parallax-0.9.52.jpg`, three views; that game closed by itself before the rest. Known: a few stones hang in the air at one spot in the woods, in 0.9.51 too. Not raced.

**0.9.53, nothing hangs in the air.** Stones keep the place they settled at, and when the game redrew a hill at another height some were left in the sky. A stone now goes if the spot under it can be seen, as trees already did; a tree high above the ground goes at once instead of shrinking away.
Seven arrivals in the woods, photographed one to six seconds after, showed none. Checked as installed: version, clean log, cockpit, pad (5.58 ms for all our stages, busy PC), launch, woods, Mun, Duna, reentry; turning flicker 0.31% in reentry. `docs/woods-0.9.53.jpg`, `docs/mun-ground-0.9.53.jpg`. Not raced.

**0.9.54, a whole round beside Parallax, and what it showed.** `docs/versus-parallax-0.9.54.jpg` (Parallax with the free rivals left): reentry, launch, hills, beach, Duna, the Mun, Minmus, Laythe's sea. Be fair to the left side: the tests jump between worlds, which brings on its ground streaks (see 0.9.52; an
ordinary short flight would not), the holes in Laythe's sky and the box on its sea may come from this setup, headings differ in places, and its game did not last a round here, so it was taken in parts (`PARTS` in `scripts/looks.sh`). By eye ours leads in most; it was sharper along shores from high up and kept more shape in white hulls.
Since then: shores change over half a texel of the map with a finer fray (`docs/shores-0.9.54.jpg`), and white paint is a little less white, a small gain. Its clouds over that stretch of Kerbin are still bolder than ours. Checked as installed: version, clean log, cockpit, pad (4.78 ms for all our stages), launch, woods, Duna, reentry,
turning flicker 0.08%. The Mun shot came out from under a slope; the same view was right in the test build. Not raced.

**0.9.55, bolder high cloud from above.** Ice cloud seen from high up was a grey gauze; it now has solid white hearts with clear lanes between (`docs/versus-reentry-0.9.55.jpg`, Parallax with the free rivals left; `docs/orbit-0.9.55.jpg`). The sky from the ground is unchanged. Checked as installed: version, clean log, cockpit,
pad (5.51 ms for all our stages, busy PC), launch, woods, the Mun's ground (`docs/mun-ground-0.9.55.jpg`), reentry; turning flicker 0.08%. Not raced.

**0.9.56, more cloud, and a way out of the black screen.** Fields of heaped cloud lie over land and sea that were bare (`docs/versus-reentry-0.9.56.jpg`, Parallax with the free rivals left; `docs/orbit-0.9.56.jpg`, `docs/laythe-orbit-0.9.56.jpg`); the sky over the space centre stays fair. High cloud seen from just above it is mist one sees through, no longer a painted floor.
Flying at 250 to 2200 m/s, a frame in motion and the same view at rest look alike. Twice in testing the picture went wholly black in orbit. It did not come back in 72 rounds of the same steps, nor in 64 more, with this mod on and off. Setting the flight camera's distance to no number gives the same black picture and the same stream of errors, and the game stays that way;
the planets are lost with it, even after the scene loads again. What starts it is not known. `src/SoundCamera.cs` notices, puts the last good view back and the worlds in their places, and says so in the log. Broken on purpose in five ways, it recovered each time, with every world in its place and the ship no warmer. Checked as installed: version, clean log in play (one error from the game's own windows at exit), cockpit, pad
(3.29 ms for all our stages), launch, woods, orbits of Kerbin, Laythe and Eve, reentry, turning flicker 0.45%. Not raced.

**A black gap across the Mun in one 0.9.56 picture.** It is the test camera, not the mod. Six visits with the camera's height measured: five stood 4.5 to 12 m above the land and were clean; one was 4.7 m under it and showed the gap, which went when the camera was lifted to 6 m (`docs/camera-under-ground-0.9.56.jpg`). `scripts/ground.sh` now raises a camera that ends up in a hill and prints its height.
Retaken in the installed copy: `docs/mun-ground-0.9.56.jpg`. All ground views again beside Parallax with the free rivals (left): `docs/versus-parallax-ground-0.9.56.jpg`, no gaps; the left side's streaks come partly from how the tests jump about (see 0.9.54), its dark Laythe sea perhaps from this setup.

**0.9.57, hills and beach.** Pine boughs are ragged, with sky showing through, and no longer glow green when the sun is behind them (`docs/hills-0.9.57.jpg`). Dune grass used to stop along a straight line; it now thins out in tufts, and the same drifts are painted on the sand beyond the last blade (`docs/beach-0.9.57.jpg`, a test build with the older trunks). Sand has faint wind ripples. Palm trunks are
greyer, with worn rings. Beside Parallax with the free rivals (left): `docs/versus-parallax-hills-beach-0.9.57.jpg`; headings differ. Still weaker: a palm trunk right at the lens looks blocky, and the other side's sand ripples and flowers are bolder. Checked as installed: version, clean log, pad, hills, beach (5.22 ms for all our stages there, busy PC), turning flicker 0.00%; the package before it, the same but for the trunks' bark, also passed launch, cockpit,
woods, the Mun, Duna, Minmus, orbits and reentry. In one test run turning flicker in the woods read 4.0%; four later readings there and on the beach gave 0.00 to 0.03%, cause not found. One test game closed by itself while loading a save. Not raced.

**0.9.58, steadier woods and a broad GPU/CPU speed pass.** Trees only adjust height from the ground at their own base (709 bobbing trees in one woodland down to 29, 0 in three other woodlands; `scripts/snippets/TreeBob.csx`), beach sand ripples wind, lupins are bolder, and close palm trunks show worn bark. Speed pass across every stage: read-before-atomic in `Claim` (grass 1.98 to 0.22 ms on hills), 2x2 cycling `Scatter` and 1-thread `ResetArgs` for `Grove` (stones 1.15 to ~0.00 ms on hills), backface culling and branched `Plate`/`Lump` on stones, parallel `groupshared` reductions for `ExposureKernel` (0.135 to 0.038 ms), `EnvSh`, `SkyAmbient` and `Waves` (0.363 to 0.085 ms), shared low-res linear depth (`lowDepth`) with `GatherRed` and 12x12 `groupshared` `GiFilter`, 32-bit `RGB111110Float` bloom with 4-tap bilinear upsample, `ARGB32` for `[0,1]` noise/weather volumes and `R16` tree shadows, explicit temporary RT releases, fast `WeatherUv` trig, airless `Scatter` and Mun map early-outs, and cached zero-GC C# uniforms and kernel IDs. Same-session `gpucost.sh` before / after at 1080p Quality 1.0: hills 11.11 / 4.80 ms (whole frame 19.7 / 13.3), shore 8.53 / 4.53, Kerbin orbit 6.75 / 4.61, Mun 6 km 4.27 / 3.36, pad 5.72 / 4.91; turning flicker 0.03% hills, 0.38% Mun. Checked as installed: version 0.9.58, clean log, pad (3.69 ms for all our stages, 10.0 ms whole frame), hills (4.81 ms, 12.5 ms whole frame), cockpit. Not raced.

**Flicker with the camera turning** (`scripts/turnhead.sh`, 0.8.8, game paused, 0.15 degrees a frame, turn undone before
comparing): share of pixels changing visibly by themselves is 0.06% in the woods, 0.33% on the Mun (mostly stars; 0.27% without
our rocks) and 0.15% on Duna (0.08% there with the mod off). "Pan" figures taken between 0.7.0 and 0.8.6 with
`motion.sh` on a paused game are void: pausing also held the camera still. Wind is not covered.

**Popping while travelling** (`scripts/glide.sh`, `scripts/blinks.py`): 0.8.8 and earlier made whole rocks vanish for single
frames on the Mun and Duna, because each rock had to be found again every frame. From 0.8.9 rocks are remembered, as trees are.
Spots that could not be found again in the next frame, same check, before and after: Mun 22 to 1, Duna 226 to 14 on the harder
route and 4 to 0 on the other. What is left on the ones looked at is large rocks sweeping past close by. Woods: none, at 22 m and at 2.5 m.
Those checks cover a few metres of slow travel, game paused.

**Fast, low flight** (`scripts/arrive.sh`: 160 frames at 2 m a frame, stop, compare with two seconds later; game paused): 0.4 to
0.7% of the picture differs over the woods in 0.8.9 and 0.5 to 1.0% on another run of 0.9.0, against 0.03% with plants off; 0.2 to
0.5% on the Mun against 0.1% without rocks. Seen: edges sharpening, and a few far trees on the skyline filling in late. 0.9.0 also removes a straight line across the lawn where
grass changed detail. The terrain was already loaded there.

**Real flight over fresh ground** (`scripts/fastflight.sh`): 4.2 km in 14 s at 300 m/s, about 50 m up, unpaused. At the instant of
stopping the forest was in place; three seconds later 0.9% of the picture differed (measured just before 0.9.1). One route, one
speed. 0.9.1 also looks for trees at a different pixel in nine each frame and eases trees onto refined ground; the arrival test
does not show a clear gain from that (0.6 to 1.5%).

**0.9.2 corrects two older faults.** (1) Every plant and rock was re-rolled whenever the camera crossed a grid line, one every 5570 m
along each axis: 30% of the picture changed in one frame (`docs/border-before-after-0.9.2.jpg`). Now a crossing changes no more than
the frames after it (5.4% each; `scripts/border.sh`). (2) Trees shared 8192 fixed places and a clash left one out: at one spot 2654
trees became 3598. Cost about the same. Flights with 0.9.2: Kerbin 300 and 600 m/s, Duna 300 m/s, forest and rocks in place on
arrival. The Mun flight at 300 m/s, about 100 m up, was redone with a higher start: rocks in place. The crossing was then checked on the
Mun (16.8% against 16.5 to 16.7% for the next frames, all of it motion) and Duna (8.0% against 8.1 to 8.3%): same rocks both sides.

**Woods, 0.8.2, calm machine (load 5 to 9), three rounds, ours / rivals:** hills 95.4 / 98.0 (rivals two rounds of three),
highland 97.0 / 87.9 (ours three of three, though one rival round was disturbed; the other two were 95.8 and 93.9). Level,
while ours draws a forest and theirs mostly bare ground: `docs/versus-woods-0.8.2.jpg`. Raw: `docs/race-woods-0.8.2.txt`.
0.8.6, same places, load 5 to 7: hills 95.0 / 89.1, highland 94.8 / 89.8, ours ahead in five of six. Still level in truth: the
gap comes from one slow rival round (70.9 and 81.5); in the other two the sides are within 1 to 7. Raw: `docs/race-woods-0.8.6.txt`.
0.8.7, same places, load 6 to 8: hills 100.6 / 92.9, highland 97.1 / 87.7, ours ahead in all six, a modest lead (the rivals
have touched 103 to 105 on the hills in earlier races). Raw: `docs/race-woods-0.8.7.txt`. Contact shadows had cost 1.0 ms
there, more than the trees; they now stop at 260 m and look up less.
The paid volumetric clouds have not been raced, nor 4K against anyone. 0.9.42 alone at 3840x2160 on a busy PC (load about 32): our GPU cost 11.5 to 12.3 ms on the pad, 17.6 ms with engines lit (1080p: 4.5 and 5.2), 24.6 fps upper quartile, 5.9 GB of video memory used by everything on the card. Lighting is the largest part (6.8 to 8.6 ms).
0.9.41 against Parallax (its stock settings, with the free rivals) and the free rivals alone, llama-server off, two rounds of three on a very busy PC (load 15 to 38). Upper quartile fps, ours / Parallax / free: hills 61.3 / 11.2 / 51.4 and
75.2 / 22.3 / 8.1, beach 56.7 / 12.8 / 54.7 and 35.8 / 31.3 / 24.3, highland 48.4 / 18.7 / 11.5 and 63.9 / 40.9 / 5.0. Ours was ahead in all six, but the free set alone swung from 51 to 8 in one spot, the PC was usually busier in the
rivals' turns, and in two of the last three stops the rival ship was still in the air. So this says who was ahead, not by how much. Stopped before round three. Raw: `docs/race-parallax-0.9.41.txt`.
0.9.50, 2026-12-30, same three spots, upper quartile fps at 1080p. Each set's quietest round only, so NOT side by side in time: ours (round 3, load about 6) hills 100.7, beach 104.5, highland 93.6; Parallax with the free rivals (round 2, load 7.5) 66.3, 76.4, 56.9;
free rivals alone (round 2, load 9) 100.5, 103.1, 90.3. Reading: well ahead of Parallax, level with the free rivals without it, whose ground there is mostly bare. In rounds 1 and 2 the PC was busy for some sets and not others (in round 2 the free rivals beat ours in all three spots, 100.5 / 103.1 / 90.3
against 53.7 / 80.3 / 76.1); round 3 for Parallax was ruined by another job (load 67) and is not counted; the free rivals' third turn was never run. Part of our speed is Retooled's. Raw: `docs/race-parallax-0.9.50.txt`. `scripts/woodrace.sh` now repeats a measurement when the PC gets busy during it.
Parallax has been compared by picture only (`docs/versus-parallax-0.7.0.jpg`, 0.7.0): it filled the card's free memory, so its speed here
would be unfair to it. Judged by eye on 0.8.4 (`docs/versus-parallax-0.8.4.jpg`): ours ahead on
Duna, the Mun and Minmus. On Kerbin (`docs/versus-parallax-plants-0.8.8.jpg`) 0.8.8 matches it for amount of plants
and palms; Parallax's individual models are still finer.

Setup notes: Scatterer's ocean faults the NVIDIA driver on this machine (Xid 13) on both KSP versions; with
`useOceanShaders = False` it runs. KSPCommunityFixes waits for a first-run answer, which looks like a hang when unattended.

## Planet packs
Scatterer atmosphere settings load. EVE layers give clouds height, colour and map where Firmament has none of its own.
Six-sided and flat maps are both checked on Duna.

## Waterfall
Where a part has a Waterfall design, its live colours and length steer our flame, and its own layers are hidden. Checked
with Stock Waterfall Effects on one rocket. Widening is followed too. Shock cones and heat shimmer are our own, not the design's.

## Motion and edges
Players who never chose edge smoothing get Retooled's TAA (`src/Smoothing.cs`). `scripts/motion.sh` on the lawn, whole
picture, camera still: 1.12 before, 0.16 after (mean change out of 255). Turning slowly, pixels changing by more than 12:
10.9% before, 0.14% after. DLSS at 67% of 1080p drew dark dashes on the horizon and thin poles, and does so with Firmament off too, so the fault
is in Retooled or DLSS. It is not the default; at 50% of 4K none were noticed.

## Written, not checked
Standing down on Parallax ground.

## Not started
Running beside other visual mods.

## Known faults
Bands on Bop's ground are also there with Firmament off, at the same spot; Pol's look the same but were not compared.
All 13 worlds besides Kerbin, the Mun and Jool were visited at the surface in 0.3.7 without errors (`docs/worlds.png`).
Four errors from KSP's own terrain code while teleporting between worlds in tests; cause not established.

## Develop
- `tools/build_shaders.py` compiles HLSL and writes Unity bundles without the Unity editor.
- `scripts/up.sh` waits for 14 GB of free memory, then boots a separate test copy on a hidden display; `scripts/reload.sh` swaps new code into it live.
- `scripts/view.sh <name> <hour> pad 0 0` saves a shot to `run/shots`.
- Never enable or disable a camera while a frame is being drawn: Retooled's edge smoothing follows the camera stack, and the
  whole flight view disappears. Change its culling mask instead (`src/Exhaust.cs`, StockEntry).
- `docs/research/` holds findings from about 230 KSP graphics repositories, with licences.
