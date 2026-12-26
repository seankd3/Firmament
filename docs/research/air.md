# Air, clouds, water, space: source study

Read 2026-12-26. Text sources only. Nothing was run, built or tested in the game.

**[I]** marks something inferred, not read. Everything else was read at the line given. "Do" is the recommendation for Firmament.

Path prefixes:

| Prefix | Path |
|---|---|
| `F/` | `@ROOT@/` (ours) |
| `SC/` | `F/vendor/Scatterer/scatterer/` (commit 279f957) |
| `SCsh/` | `SC/OldShaders/scattererShaders/Assets/Shaders/` (old 0.0772 shaders, see Licences) |
| `EVE/` | `F/vendor/EnvironmentalVisualEnhancements/` (commit 4ac5793) |
| `RA/` | `F/vendor/study/MangoTechKSP__ReAtmo/Source/ReAtmo/` |
| `RAsh/` | `F/vendor/study/MangoTechKSP__ReAtmo/UnityProject/Assets/ReAtmo/Shaders/` |
| `ST/` | `F/vendor/study/` |

ReAtmo is the most useful repo here. It solves the same problem as Firmament (Hillaire tables, raymarched clouds, analytic planet sphere) and has already hit many of the bugs we have not met yet.

---

## 1. Likely bugs in Firmament today

Each comes from comparing our code with a source that solved the same thing. None has been reproduced in the game yet.

### 1.1 Other planets lose their atmosphere, and the map may lose the Sun
- Ours: `F/src/LocalView.cs:143` hides the stock air of **every** body when the main body is set. `LocalView.cs:154` also switches off the Sun's renderers. We only attach to `Camera 00` (`F/src/Loader.cs:42`) and only draw the current main body (`LocalView.cs:50`).
- Theirs: ReAtmo hides stock air only on a body whose replacement is ready (`RA/Atmosphere/StockSuppressor.cs:122`). It splits the work: the local camera draws the body you are at, the scaled camera draws all the others (`RA/Rendering/PlanetCollector.cs:187`).
- Effect [I]: from the Mun, Kerbin has no air at all. In map view and the tracking station there is no air and possibly no Sun.
- Do: hide per body, only once we can draw that body on that camera. Add a small pass on `Camera ScaledSpace` for every other body, and for all bodies in map view.

### 1.2 Nothing is put back
- Ours: `F/src/LocalView.cs:151-158` changes renderers, sea quads and **shared** materials (`_rimBlend`, `_rimPower`, `_globalDensity`) without saving old values. `OnDestroy` (`:258`) does not undo them. `OnPostRender` (`:133`) writes our computed sun colour back, not the original. `:134` always restores deferred reflections to `UseCustom`, whatever they were before.
- Theirs: ReAtmo records each renderer, ramp texture, flare and light value, then restores it (`RA/Atmosphere/StockSuppressor.cs:19-23`, `:185-201`, `:260-278`). It restores the sun only if the value is still the one it wrote (`:34`), so it does not overwrite another mod.
- Do: one `StockState` object that records before every change and restores on scene end, body change, disable and error. This also makes hot reload and before/after captures reliable.

### 1.3 Space Center: use the transform position, not `CelestialBody.position`
- Theirs: Scatterer uses `parentLocalTransform.position` in SPACECENTER "or get the tsunami bug", and `CelestialBody.position` everywhere else because it is more precise (`SC/Effects/Proland/Ocean/OceanCameraUpdateHook.cs:69-75`).
- Ours: `F/src/LocalView.cs:55` always uses `b.position`, and we do attach in SPACECENTER (`F/src/Loader.cs:40`).
- Do: put body position behind one helper with that scene rule. At KSC, log the difference between the two positions before choosing.

### 1.4 Wave coordinates are too coarse in float
- Ours: `F/shaders/surface.compute:28` computes `float2(atan2, asin) * _R` on the GPU, then divides by 96 m.
- Arithmetic [I]: at KSC's longitude one float step is about 0.07 m on Kerbin, before GPU `atan2` error. A wave texel is 96/512 = 0.19 m. Close to the water this should show as stair-steps or swimming. On a real-size Earth it is ten times worse. Longitude is also not scaled by cos(latitude), so waves stretch towards the poles.
- Theirs:
  - Scatterer builds a tangent frame under the camera in double, carries it from frame to frame and accumulates a double offset, reset past 20 km (`OceanCameraUpdateHook.cs:94-133`).
  - ReAtmo accumulates `surfaceX/Y` as doubles and sends only the remainder modulo 4096 m (`RA/Environment/EnvironmentFeature.cs:62`, `:1006`, `:1014`).
- Do: CPU-side double tangent-plane origin, sent modulo each cascade's tile. The shader adds only small camera-relative metres. Use the same origin for foam, wakes and caustics.

### 1.5 Cloud history has no reset rules
- Ours: history weight is 0.9 whenever `havePrev` is true (`F/src/LocalView.cs:78`). It is only dropped on body change or resize.
- Theirs: ReAtmo reuses history only if all of these hold (`RA/RenderCore/CloudHistory.cs:79-83`): consecutive frames, under 0.5 s of game time passed, camera turned under 8 degrees, zoom log-ratio under 0.32, camera moved under 0.5 km relative to the clouds, sun direction dot over 0.999, sunlight changed under about 2% (`:106-110`), and the same set of optical features. Weight is 0.66 and falls to 0.15 while zooming (`:93`).
- Do: add these tests. Timewarp, quickload, an eclipse starting, zooming and map return are the cases ours will smear.

### 1.6 Wind moves the noise but not the weather, and reprojection ignores it
- Ours: `_Wind` offsets only the noise lookup (`F/shaders/clouds.hlsl:19`). The weather map lookup has no wind (`:11`). `_Reproj` (`F/src/LocalView.cs:83`) uses the planet frame without wind. The value wraps at 11,000 km (`:80`), which jumps the pattern.
- Theirs: ReAtmo treats wind as a **rotation** of the whole layer and puts it in the layer matrix, so reprojection follows it (`RA/RenderCore/WindField.cs:22-35`, `CloudHistory.cs:69-71`). EVE also rotates the layer by wind speed / circumference in double (`EVE/Atmosphere/CloudsPQS.cs:162-181`, `:297-299`).
- Do: a double rotation angle per layer. Apply it to position before both weather and noise. Include it in `_Reproj`.

### 1.7 Kopernicus can swap the planet texture under us
- Theirs: Scatterer waits until `_MainTex` is a real `Texture2D`, then checks every 3 s for it being unloaded, and starts again. Gas giants have no `_MainTex` at all (`SC/Effects/Proland/Atmosphere/SkyNode.cs:958-997`).
- Ours: read once in `SetBody` (`F/src/LocalView.cs:145`).
- Do: re-read the texture when it goes null or changes. Add a gas giant path.

### 1.8 Eclipses are on/off, and only for the Sun's disc
- Ours: `Occluded` returns true or false for the camera only (`F/src/LocalView.cs:101-110`) and is used for the disc. Ground, air, clouds, probes and exposure stay in full daylight.
- Theirs: Scatterer computes soft-sphere shadowing per position for up to 8 casters, and also dims the sun light (`SCsh/EclipseCommon.cginc:19-25`, `:28-49`; CPU copy `SC/Effects/Proland/Atmosphere/Utils/AtmosphereUtils.cs:183-201`; use at `SkyNode.cs:1261-1285`). ReAtmo finds visible Sun area in double, and handles several overlapping bodies properly (`RA/Atmosphere/PlanetLighting.cs:121-156`, `EclipseUnion.cs:76-87`).
- Do: a CPU pre-test finds the bodies that can matter (usually 0 or 1). The shader evaluates a soft eclipse factor inside `SunTrans`'s callers, so the moon's shadow moves across terrain, clouds and air. Skip it entirely when the count is 0.

### 1.9 There is no underwater view
- Ours: `F/shaders/surface.compute:43` returns early at `_CamH <= .2`.
- Theirs: Scatterer compares camera height with the **local wave height**, not sea level (`SC/Effects/Proland/Ocean/OceanNode.cs:226`). It switches air scattering off and water scattering on (`:392-411`), and dims the sun with depth (`:459-474`).
- ReAtmo also switches off KSP's `UnderwaterFog` component for that camera and restores it after (`RA/Rendering/CameraHook.cs:94-107`).
- Do: a separate underwater branch: refraction and total internal reflection at the surface, absorption over distance, sun beams, and stock fog off for the frame.

### 1.10 8-bit noise volumes cause contour lines
- Theirs: ReAtmo found that R8 noise plus a steep density edge gives visible terraces across lit cloud faces, and moved to half float (`RA/RenderCore/VolumeClouds.cs:225-230`).
- Ours: ARGB32 volumes (`F/src/LocalView.cs:44`), followed by steep remaps and a 1.9x gain (`F/shaders/clouds.hlsl:23-32`).
- Do: use ARGBHalf. Cost: 128^3 goes from 8 to 16 MB, 32^3 is nothing.

### 1.11 Waves run on the wrong clock and jump every hour
- Ours: `Time.time % 3600` (`F/src/LocalView.cs:89`).
- Theirs: ReAtmo uses game time modulo 256 s and rounds every wave frequency to a whole number of cycles in 256 s, so the wrap is invisible (`RA/RenderCore/OceanSpectrum.cs:71-72`, `RAsh/Ocean/OceanSpectrum.compute:95`). Scatterer uses game time modulo 100,000 (`SC/Effects/Proland/Ocean/OceanFFTgpu.cs:241`).
- Do: the same rounding. Above low warp, freeze or slow the waves.

---

## 2. More KSP pitfalls they solved

**Hide the stock sea by camera mask.** ReAtmo removes the `Water` layer from the camera's culling mask in `OnPreCull` and puts it back after the render (`RA/Rendering/CameraHook.cs:81-107`). PQS, buoyancy and other cameras are untouched. Ours calls `GetComponentsInChildren<PQ>` every 60 frames (`F/src/LocalView.cs:123`, `:155`), so new quads can appear for up to a second [I], and it allocates. Scatterer instead swaps in an invisible material and repeatedly deactivates the ocean sphere (`SC/Effects/Proland/Ocean/Utils/FakeOceanPQS.cs:15-54`). Do: use the mask.

**Command buffer place.** ReAtmo uses `BeforeForwardAlpha` because it exists in both forward and deferred and comes after everything opaque, including the sea (`RA/Rendering/CameraHook.cs:44-46`). Ours matches.

**The game replaces cameras and flags.** ReAtmo rescans cameras every 0.5 s (`RA/Core/ReAtmoScene.cs:140-143`) and re-asserts depth mode every frame (`CameraHook.cs:71-79`). Singularity notes the scaled camera's depth mode is sometimes switched off by the stock game (`ST/LGhassen__Singularity/Singularity/Singularity/ScaledSceneBufferRenderer.cs:50-51`). Do: `GetAllCameras` into a reused array twice a second. Our per-frame `Camera.allCameras` allocates (`F/src/Loader.cs:41`, `LocalView.cs:53`).

**One failure must not repeat every frame.** ReAtmo catches, clears its buffers, restores state and stays off until the next scene (`CameraHook.cs:140-147`). Do the same, or a null reference in `OnPreCull` leaves the sun at 0.004 brightness [I].

**Local or scaled space.** Scatterer uses `pqsController.isActive` as the switch (`SkyNode.cs:301-317`). Two traps:
- PQS can stay wrongly "active" when a ship loads around another body. They force it false on start (`SkyNode.cs:158-161`). EVE rechecks one tick after a flight scene loads (`EVE/Atmosphere/CloudsPQS.cs:376-389`).
- In map view PQS reads inactive although the ship is on the surface. EVE checks one tick after leaving the map (`CloudsPQS.cs:90-109`). Scatterer keeps water physics on a separate flag (`SkyNode.cs:319-321`).

**The PQS fade.** While terrain fades to the scaled planet, `surfaceMaterial._PlanetOpacity` says how far along it is. Scatterer fades the sea with it (`OceanNode.cs:251-252`) and the air (`SkyNode.cs:534`). Our switch is per pixel on empty depth (`surface.compute:44`). Do: read `_PlanetOpacity` and cross-fade.

**Far depth is imprecise.** Scatterer tried emulated doubles and binary search. The real problem was the interpolated ray, not the depth. The fix was a ray from the inverse projection (`SCsh/Shadows/LongDistanceScreenSpaceShadows.shader:111`, `:124-125`, `:141-176`). Ours already builds rays from the camera axes, which avoids this. Keep it. Reuse the idea for our own long-range shadow lookup.

**Terrain shadows.** `StableFit` is "way more resistant to jittering" (`SC/Scatterer.cs:469`). Defaults: 50 km distance, unified camera (`SC/DataSerialization/MainSettingsReadWrite.cs:156`). PQS must be told to cast and receive (`Scatterer.cs:504-511`). Cascade splits are changed before render and restored after (`SC/Utilities/Camera/TweakShadowCascades.cs:35-43`).

**Sun light timing.** Must be set in `OnPreCull`, "onPreRender is too late" (`SC/Effects/SunlightModulator/SunlightModulatorPreRenderHook.cs:28`). Factors from air, eclipse and water are multiplied into one value and applied once (`SunlightModulator.cs:92-119`). Do: one owner for the sun colour.

**Several suns.** Kopernicus names lights after the star, and `Scaledspace SunLight <name>` for the scaled light (`SC/Effects/Proland/ProlandManager.cs:121-138`). Scatterer supports 4 extra suns, with intensity from the scaled light (`:229-266`). MultiStarRings also uses 4 suns and 8 shadow casters (`ST/jabaworks__MultiStarRings/MultiStarRings/shader.shader:74-106`). Do: make the sun an array of 4 in our constants now, loop over the active count. Changing it later touches every shader.

**Reflection probe.** The stock probe draws scaled and local space together without clearing depth. Scatterer renders galaxy, then scaled, then local with a depth clear between, and re-applies the culling mask each frame "as it gets reset" (`SC/Utilities/Camera/ReflectionProbeFixer.cs:1-3`, `:47-85`). It also raises the probe size, otherwise reflections vanish with a stationary camera (`ReflectionProbeChecker.cs:40-46`). Effects are skipped on `TRReflectionCamera` and `Reflection Probes Camera` (`ScreenSpaceScatteringContainer.cs:72-74`). Do: feed our own sky and cloud map (`Env` kernel) to the stock probe cubemap so forward materials match.

**IVA.** The cockpit is a separate later camera (`InternalCamera`). Scatterer adds and removes AA on it by `GameEvents.OnCameraChange` (`SC/Scatterer.cs:639-682`). KSPRaytracing resets history when IVA appears (`ST/qkuenlin__KSPRaytracing/KSPRaytracing/FsrUpscaler.cs:143`). Ours tone-maps on Camera 00, so the cockpit is drawn over a finished image without our exposure [I]. Do: move the final image pass to the last 3D camera.

**Floating origin.** KSPRaytracing learned that shifts under 100 m happen **every physics frame** above roughly 750 m/s and must not reset history. Only real jumps should (`FsrUpscaler.cs:91-101`). Our cloud reprojection uses body-relative doubles, so it is immune. Any motion-vector upscaler we add needs this rule.

**Particles.** World-space particle systems must be registered with `FloatingOrigin` (`ST/chambem42__WakeSplashEffects/Source/WakeFx.cs:3280`, removed at `:1106`). True velocity is `rb.velocity + Krakensbane.GetFrameVelocity()` (`:1401`).

**Scaled position in double.** Convert with `ScaledSpace.ScaledToLocalSpace` once, subtract body position in double, then narrow (`RA/Core/FrameContext.cs:58-82`). Its "main body" is the nearest by altitude, not `currentMainBody` (`:66-86`). Ours uses the gravity body, so a free camera or a Laythe flyby can pick the wrong one [I].

**Orbital buffers.** Half floats run out: distances above 65,504 km overflow, and low clouds can land behind the ground. ReAtmo switches to full float at orbital range (`RA/RenderCore/VolumeClouds.cs:271-276`).

**Scaled depth is not trustworthy.** It may hold a map marker or another body. ReAtmo accepts it only on the near side and within 5% of the body's radius (`RAsh/Include/PlanetRay.hlsl:87-95`).

**Main menu.** One `Landscape Camera`, bodies on other transforms, own scale factor (`Scatterer.cs:448-454`, `ProlandManager.cs:96-108`).

**Editors.** EditorRealSkyview draws the four KSC cameras into a cubemap to use as the VAB sky. Its notes: only `GalaxyCamera` clears colour, the scaled and galaxy cameras must not be moved, and lazily attached command buffers need one warm-up render first (`ST/KerballOne__EditorRealSkyview/ERSV_Capture.cs:50-57`, `:75-78`, `:116-120`). Do: a cheap editor sky from our `Env` kernel, no capture needed.

**Galaxy brightness.** DistantObject dims stars through `GalaxyCubeControl.maxGalaxyColor`, by the size and angle of bright bodies in view (`ST/MOARdV__DistantObject/Source-Code/DarkenSky.cs:46-87`). Ours applies a fixed curve in the shader (`F/shaders/composite.compute:23`). Real exposure should do this job.

**Render textures get lost** on alt-enter. ReAtmo treats a table as valid only if `IsCreated()` (`RA/RenderCore/AtmosphereLuts.cs:25-32`). Scatterer rebuilds the ocean (`Scatterer.cs:602-615`). Ours never checks. Do: check once per frame, cheap.

---

## 3. Techniques better than ours

### Cloud march
Ours: fixed equal steps (44) over up to 160 km, one 6-tap light cone per step (`F/shaders/clouds.compute:54-76`). ReAtmo, `RAsh/Clouds/VolumeClouds.shader`:
- Step length grows with distance: `near * (1 + t / grow)`, with a floor so the whole path is always covered (`:371-377`, `:463-475`). Our equal steps make 3.6 km jumps on grazing rays.
- When a ray first hits dense cloud, it steps back and spends 12 finer steps across the edge (`:554-567`). This sharpens the visible surface without more total steps.
- The light march stops early by **remaining contribution**, not only by depth (`:606-631`). Two taps normally, a third only for near, half-lit cloud (`:615-625`).
- One extra weather-map tap stands in for distant clouds shading this one (`:660-680`).
- Detail is filtered by both pixel size and step size, so it fades instead of sparkling (`:141-145`, `:523-527`).
- A second sample path for rays that leave the shell and enter it again beyond the horizon (`:284-316`). Ours stops at the first exit.
- Jitter is lower when history cannot be reused, 0.38 against 0.68 (`:384`).

Do: growing steps, second segment, early-out light march, edge refinement. In that order.

### Cloud reprojection
- ReAtmo keeps optical depth-weighted distance and weight per pixel. It rejects history when the stored distance disagrees with the expected one, when opacity changed, or when sideways parallax is large (`:803-829`). Then it clamps to about 28% around the new value.
- Ours clamps to the neighbourhood only (`F/shaders/clouds.compute:77-87`), and takes the **maximum** neighbour distance.
- The aurora mod reprojects both ends of the emitting span and lowers trust as they separate on screen (`ST/HereComesTheBoom69__KSP-Realistic-Volumetric-Aurorae/Unity/Assets/Shaders/AuroraBlit.shader:298-311`). It also drops trust near the screen edge in proportion to motion. Non-GPL licence: idea only.

Do: store distance history, add rejection by distance, opacity and parallax.

### Cloud shape
- ReAtmo weather map holds coverage and convective development, and height profiles differ by family: sheet, cumulus, storm, middle deck, ice (`RAsh/Include/VolumeCloudCommon.hlsl:477-515`).
- EVE's current config format uses named cloud types with height range, density, noise scale and coverage curve, plus flow maps and distance-field maps to skip empty space (`ST/atmosphericbeats__atmosphericbeats_eveconfig_ksrss/GameData/AtmosphericBeats/EVE/clouds.cfg:57-111`, `:318-324`). The renderer itself is closed. This is only its data format.
- Fold and bend large noise lookups to hide the tile repeat (`VolumeCloudCommon.hlsl:528-537`).
- Rain cloud, snow and lightning are extra layers with short repeat cycles (`clouds.cfg:876-1050`).

Do: 4 to 6 cloud types in data, picked by our weather map's second channel. Bake a coarse max-coverage mip from the weather map to skip clear sky.

### God rays
- ReAtmo renders a sun-aligned map of cloud transmittance around the camera: 512 px over 36 to 128 km, 16 to 40 taps (`VolumeClouds.shader:885-916`, `VolumeCloudCommon.hlsl:868-897`, size at `RA/RenderCore/VolumeClouds.cs:122-130`).
- The air march samples it at each step, with extra taps only when the ray crosses many map texels (`RAsh/Atmosphere/AtmosphereComposite.shader:264-282`). Only direct light is blocked; multiple scattering stays.
- The same map serves ground shadows near the camera (`VolumeCloudCommon.hlsl:914-925`).
- Scatterer's old terrain rays tessellate a grid from the shadow map, up to factor 64 (`SCsh/Atmo/Godrays/VolumeDepth.shader:127-146`). Costly. Marching the shadow map in the air pass is simpler [I].

Do: this map. We currently march clouds towards the sun separately for ground light, contact and water, 4 taps each (`F/shaders/lighting.compute:57`, `surface.compute:22`). One map replaces those near the camera and gives god rays.

### Light volumes
EVE's volumetric configs name a `lightVolumeSettings` block (`clouds.cfg:125`, `:663`), empty in these files, and switch per-sample light marching off (`lightMarchSteps = 0`) on thin and dust layers (`:726-727`, `:912-913`). No open source for it was found in the repos read. Do: treat a low-resolution light volume as our own design, later.

### Air
- Our tables match ReAtmo's sizes (256x64 and 32x32, `RA/RenderCore/AtmosphereLuts.cs:12-14`).
- The transmittance table should hold optical depth **without** the planet's shadow. ReAtmo multiplies the shadow at lookup using the real solar disc size (`RAsh/Include/AtmosphereCommon.hlsl:134-163`). Ours bakes a fixed smoothstep of 0.006 (`F/shaders/atmosphere.compute:19`). Kerbol seen from Kerbin has a radius of about 0.0192 (ReAtmo uses that value, `RA/Rendering/PlanetCollector.cs:155`), so our sunset edge is about three times too sharp, and other stars and distances are wrong too.
- Air in front of and behind a cloud is split at the cloud's real depth (`AtmosphereComposite.shader:297-300`). Ours gets the same result for one mean depth by adding the front air back (`F/shaders/clouds.compute:74-76`). Keep ours. It weakens only when two cloud layers sit far apart on one ray [I].
- Sunset lift and flattening of the solar disc: about 34 arcminutes at the horizon for 1 atm, scaled by pressure, one CPU calculation (`RA/RenderCore/SolarRefraction.cs:45-65`). Cheap and visible. Do.

### Water
- Scatterer: 4 FFT cascades of 5488, 392, 28 and 2 m, choppiness 2.3, 2.1, 1.3, 0.9 (`OceanFFTgpu.cs:53-54`). Kerbin default wind 5 m/s, wave age 0.84.
- Foam comes from the Jacobian of the horizontal displacement, filtered by its variance, so whitecaps stay stable at distance (`SCsh/Ocean/OceanWhiteCapsModProj3.shader:293-299`, `SCsh/Ocean/OceanBRDF.cginc:100-102`). Ours uses wave height (`surface.compute`, `foam` line).
- Roughness comes from the slope variance the pixel cannot resolve (`OceanWhiteCapsModProj3.shader:276-289`). Ours does a similar thing with `w` in the wave texture. Good.
- Fresnel for a rough sea: `(1-cos)^(5 e^(-2.69 s)) / (1 + 22.7 s^1.5)` (`OceanBRDF.cginc:33-35`). Published formula, better at the horizon than ours.
- ReAtmo gets away with two small 64x64 cascades (64 m and 8 m) for short waves (`OceanSpectrum.compute:18`), updated at up to 48 Hz (`OceanSpectrum.cs:64`).
- Refraction: reject samples in front of the water and re-read depth (`SCsh/Ocean/OceanUtils.cginc:106-127`). Fade refraction out between 1 and 6 km (`:123`). ReAtmo traces the refracted ray to the bottom or the submerged craft, and uses the real path length (`RAsh/Include/WaterLight.hlsl:125-172`).
- Caustics: two scrolling layers combined with **min**, projected along the sun, blurred by depth, faded in over the first 1.5 m (`SCsh/Ocean/Caustics/CausticsOcclusion.shader:84-103`). They multiply the shadow mask, so they light everything. Switched off above 6 km (`OceanNode.cs:237`). ReAtmo derives them from the actual wave slopes instead (`WaterLight.hlsl:18-47`), which needs no texture and lines up with the waves. Do that.
- Underwater beams: 7 samples with growing spacing, at most 105 m deep (`WaterLight.hlsl:100-115`). Scatterer renders them at quarter width and height (`SC/Effects/Proland/Ocean/Caustics/CausticsLightRaysRenderer.cs:139`).
- Waves and buoyancy: heights for each part come back through async readback, then set `partBuoyancy.waterLevel`. Must also set `splashed` and `wasSplashed`, and drop the splash drag timer, or seaplanes break (`SC/Effects/Proland/Ocean/GPUWaveInteractionHandler.cs:36-41`, `:163-190`). This changes gameplay. Do: visuals only unless Sean asks.

Do, in order: precise coordinates, underwater view, FFT with 3 or 4 cascades and Jacobian foam, wave-driven caustics.

### Sun, flares, night sky
- Scatterer tests the Sun with physics raycasts in both spaces plus the depth buffer, and colours the flare with a 4x4 extinction texture (`SC/Effects/SunFlare/SunFlare.cs:199-228`, `:361`). A raycast gives a hard on/off.
- ReAtmo integrates cloud transmittance over the solar disc into a tiny target (`VolumeClouds.shader:919-995`), so clouds dim the Sun gradually. Do that. Our disc ignores cloud except through the composite, and `_SunVis` is binary.
- ReAtmo resets the stock flare just before **each** camera renders, because the game rewrites it every frame (`StockSuppressor.cs:246-258`). Ours sets it in Camera 00's pre-cull, after the scaled camera has already drawn (`F/src/LocalView.cs:122`) [I].
- Moonlight: strongest reflecting body by albedo, size, distance and phase, with a warm tint in eclipse (`PlanetLighting.cs:58-118`).
- Airglow must be split into the part behind the clouds and the part in front (`ST/Beullig07__RealAirglow/src/RealAirglow/AirglowRenderer.cs:21-24`). Same rule for aurora.

### Rings
- Ring shadow on planet and air: intersect the sun ray with the ring plane, look up the ring texture by radius, multiply (`SCsh/RingCommon.cginc:9-26`). About ten instructions. Do for scaled planets and `SunTrans`.
- Ring data comes from the Kopernicus `Ring` component by reflection: `texture`, `ringMr`, `innerRadius`, `outerRadius`, `tiles`. Inner radius is clamped above the planet surface (`SkyNode.cs:1288-1329`). Tiled or thick rings are not supported there.
- Planet shadow on rings with penumbra from both radii (`ST/jabaworks__MultiStarRings/MultiStarRings/shader.shader:130-225`).

### Black holes and galaxies
Low priority, no stock use. Two useful notes: Singularity updates one cubemap face per frame and skips objects under 1 pixel (`ST/LGhassen__Singularity/Singularity/Singularity/SingularityCenteredCubeMap.cs:78-81`, `:112-123`). GalacticDisk does its camera maths in galaxy units because squaring astronomical positions overflows floats (`ST/Chitak985__GalacticDisk/GalacticDiskDLL/VolumetricDiskRenderer.cs:241-249`).

---

## 4. Speed

| Trick | Numbers | Source |
|---|---|---|
| Default cloud quality | half resolution, 64 view steps, 6 light steps, 12 m near step, 60 fps target | `RA/Clouds/VolumeCloudFeature.cs:114-119` |
| "Efficient" mode | half resolution, at most 52 view and 4 light steps | `RA/RenderCore/CloudStepPlan.cs:68-73` |
| Steps by camera place | 160 inside or beside a deck, 80 to 96 within 9 km, baseline beyond 28 km | `CloudStepPlan.cs:40-61` |
| From orbit | 16 steps, 12 when a cloud system is about a pixel | `VolumeClouds.shader:335-345` |
| Frame-time feedback | drop a level after 0.55 s over 109% of target; recover after 3 s with headroom, 12 s without | `RA/RenderCore/CloudFrameBudget.cs:41-57` |
| Loading stalls | ignore the first two frames over 250 ms | `CloudFrameBudget.cs:25-35` |
| History memory cap | 32 MB, else no history | `CloudHistory.cs:51-53` |
| Volume to shell handover | full volume to 1 body radius up, gone by 1.5 | `CloudStepPlan.cs:28-33` |
| Weather map rebake | at most every 2 s, only after the pattern moved 0.0018 | `RA/RenderCore/VolumeClouds.cs:292-295` |
| Ground shadow | 8 taps | `RA/RenderCore/VolumeClouds.cs:121` |
| Air | 12 steps for sky pass | `AtmosphereComposite.shader:198` |
| Aerial perspective | half width and height, nearest-depth upsample | `SC/.../ScreenSpaceScatteringContainer.cs:204-236`, `SCsh/Atmo/CompositeDownscaledScattering.shader:114-138` |
| EVE volumetric step sizes | base 60 m, max 200 m high cirrus; 300 and 1000 m for fog and rain | `clouds.cfg:723-725`, `:909-911` |
| EVE scaled fade | 40 to 130 km for main decks, 200 to 400 km for weather | `clouds.cfg:527-528`, `:1072-1073` |
| Aurora | quarter scale, detail rebuilt over time | RVA `Release/CHANGELOG.md:205` |
| TAA defaults | spread 0.9, sharpen 0.25, still 0.90, moving 0.55, 8 samples | `SC/Effects/AntiAliasing/TemporalAntiAliasing.cs:12-15`, `:26` |
| TAA on water | history weight x0.35, no motion vectors for waves | `SCsh/AA/CustomTAA.shader:158-165` |

For us:
- Our air pass marches 14 to 24 steps at full resolution for every pixel (`F/shaders/composite.compute:24`). Move sky to a small sky-view table and ground haze to half resolution or a froxel volume. Probably the largest easy saving [I].
- Add the frame-time feedback. Report steps and resolution on screen.
- Set `CloudSteps` from camera height and view angle, not a constant.

---

## 5. Data for the stock bodies

Two independent sources, plus our values. Zenith optical depth is the fair comparison, because it does not depend on the chosen scale height. Order is red, green, blue.

**Units.** Scatterer `m_betaR` and `BETA_MSca` are per **kilometre** and `HR`, `HM` are kilometres (`SkyNode.cs:481-488`). The comment calls HR a "half height" (`SkyNode.cs:20`), but the code uses it as an e-folding scale height (`AtmosphereUtils.cs:37-45`). Optical depth = beta x H (`RA/Importers/ScattererAtmoConverter.cs:40-60`). Scatterer extinction for haze is scattering / 0.9 (`SkyNode.cs:485`).

ReAtmo heights are fractions of atmosphere depth. I converted with stock depths of 70, 90, 50, 200 and 50 km for Kerbin, Eve, Duna, Jool, Laythe [I: from general knowledge, consistent with the round numbers that result]. "Ours" is computed from `F/src/BodyModel.cs:17-45` with the same depths and stock sea-level pressures [I].

### Air

| Body | Source | Rayleigh optical depth | Rayleigh H | Haze optical depth | Haze H | g |
|---|---|---|---|---|---|---|
| Kerbin | ReAtmo `SolarSystem.cfg:554-572` | 0.052, 0.122, 0.276 | 7.35 km | 0.018 | 0.75 km | 0.77 |
| | AVP `Kerbin/atmo.cfg:8-12` | 0.045, 0.105, 0.256 | 3.74 km | 0.0048 | 0.56 km | 0.85 |
| | ours | 0.046, 0.108, 0.265 | 5.81 km | 0.0070 | 1.16 km | 0.80 |
| Eve | ReAtmo `:605-623` | 0.223, 0.114, 0.323 | 9.45 km | 0.39 | 7.4 km | 0.77 |
| | ours | 0.112, 0.056, 0.120 | 7.47 km | 0.136, 0.089, 0.141 | 5.2 km | 0.80 |
| Duna | ReAtmo `:654-672` | 0.014, 0.009, 0.006 | 5.25 km | 0.076 | 4.2 km | 0.77 |
| | AVP `Duna/atmo.cfg:8-12` | 0.224, 0.113, 0.039 | 5.0 km | 0.014, 0.027, 0.027 | 3.0 km | 0.70 |
| | ours | 0.048, 0.037, 0.027 | 4.15 km | 0.066, 0.043, 0.027 | 3.3 km | 0.72 |
| Jool | ReAtmo `:703-721` | 0.055, 0.139, 0.047 | 21 km | 0.115 | 13 km | 0.77 |
| | AVP `Jool/atmo.cfg:8-12` | 0.041, 0.122, 0.034 | 33.75 km | 0.0050 | 4.05 km | 0.85 |
| | ours | 0.083, 0.199, 0.083 | 16.6 km | 0.010, 0.017, 0.007 | 3.3 km | 0.80 |
| Laythe | ReAtmo `:752-770` | 0.040, 0.095, 0.251 | 5.25 km | 0.022 | 0.65 km | 0.77 |
| | AVP `Laythe/atmo.cfg:8-12` | 0.029, 0.068, 0.215 | 3.75 km | 0.102 | 1.0 km | 0.55 |
| | ours | 0.036, 0.084, 0.205 | 4.15 km | 0.0056 | 0.83 km | 0.80 |

AVP path: `ST/themaster402__AstronomersVisualPack/GameData/AstronomersVisualPack/AVP_Scatterer/Planets/`. It has **no Eve air file**. AVP ground reflectance is 0.1 for all.

Reading it:
- Kerbin and Laythe colour is well agreed. Ours is right. Our Kerbin haze is between the two.
- Our Eve air is about half as thick as ReAtmo's, and its haze about a third.
- AVP makes Duna's colour from red "Rayleigh" air. ReAtmo uses dust. Use dust: it gives the correct blue glow around the Sun only if absorption is stronger in blue, which ours already has.
- Our Jool is greener-bright and has almost no haze. Raise haze.

Airglow and aurora hints, ReAtmo `RA/RenderCore/Aurora.cs:26-28`: Kerbin 47 to 105, Jool 145 to 390 (the first two numbers, km altitude band [I]).

### Clouds

| Body | ReAtmo stock profile | EVE BoulderCo `clouds.cfg` | AVP `Stock/Clouds.cfg` | Ours |
|---|---|---|---|---|
| Kerbin | 1.5 to 7.7 km, cover 0.52, wind 9 m/s | 4 km, detail 6 m/s, puffs 2 km | 6.5 km (15), cirrus 7.5 km (100 m/s) | 1.5 to 5.2 km, 0.72 |
| Eve | 10 to 34 km, 0.73, 13 m/s, tint 0.97 0.78 1 | 5 decks 4, 6, 8, 10, 12 km at 90, 80, 70, 60, 50 m/s, colour 80 55 111 | 7.55 and 8.4 km, colour 140 55 155 | 9 to 15 km, 0.75 |
| Duna | 4.8 to 12 km, 0.28, 17 m/s, tint 1 0.80 0.62 | 8 km, 6 m/s detail, 150 grey | 7 km, 35 m/s | none |
| Jool | 8 to 41 km flat, 0.68, 21 m/s, tint 0.74 0.93 0.51 | 4.5 km, 90 m/s, colour 26 43 16 | 6 decks, 45 to 70 km, -130 to 5000 m/s | none |
| Laythe | 1.05 to 7.25 km, 0.52, 25 m/s | 6 km, 6 m/s detail, colour 102 102 153 | 3 km (80) and 4.25 km (50 m/s) | 1.2 to 4.6 km, 0.62 |

EVE `speed` is metres per second at cloud height, turned into rotations by circumference (`CloudsPQS.cs:297-299`). ReAtmo wind is metres per second (`RA/RenderCore/PlanetView.cs:73-74`). Shared ReAtmo values: opacity 0.78, shadow strength 0.39, erosion 0.50. AVP's Kerbin main speed is written `Speed` with a capital (`Clouds.cfg:7`), so it may not load [I].

Volumetric cloud types for a quarter-scale Earth (`clouds.cfg:560-641`): stratus 1.7 to 3.5 km, density 0.04, noise tile 552 m; cumulus 1.7 to 3.5 km, tiles 952 and 1852 m; storm core 1.8 to 7 km, density 0.25, tile 4 km; high sheet 6.1 to 6.8 km, density 0.005 to 0.0125. Density is probably per metre [I]. Ours is 0.055.

Do: put Duna and Jool layers in. Give Eve a thicker, higher deck with more than one level. Add a thin high layer on Kerbin and Laythe; our weather map already bakes a cirrus channel that nothing reads (`F/shaders/clouds.compute:38`, `_CloudB.z` is 0 in `LocalView.cs:78`).

### Water

No Scatterer ocean settings for Kerbin, Eve or Laythe are in these sources. They live in a separate config pack that is not here. What is available:

| Item | Value | Source |
|---|---|---|
| Upwelling colour, default | 0.0039, 0.0156, 0.047 | `OceanNode.cs:53` |
| Underwater colour, default | 0.1, 0.75, 0.8 | `OceanNode.cs:56` |
| Clear depth / dark depth, default | 60 m / 1000 m | `OceanNode.cs:70-73` |
| Refraction | 1.33 | `OceanNode.cs:76` |
| Earth pack: wind, clear, dark | 8 m/s, 10 m, 100 m | `ST/KSP-RO__RSSVE/RSSVE/Configs/Scatterer_Configs/Earth/Earth_Ocean.cfg:7-20` |
| Clear water loss per metre | 0.086, 0.028, 0.017 | `WaterLight.hlsl:2` |
| Fog start, Kerbin and Laythe | 0.117, 0.236, 0.357 | `ST/Galileo88__Better-Looking-Oceans/HighResolution/BLO/Ocean.cfg:31`, `:133` |
| Fog start, Eve | 0.334, 0.301, 0.337 | same, `:82` |
| Sea colour, Eve | 0.704, 0.701, 0.637 | same, `:58` |
| Sea colour, Laythe | 0.384, 0.387, 0.467 | same, `:109` |

Duna and Jool have no sea. Our absorption (0.5, 0.13, 0.085, `F/src/BodyModel.cs:12`) is 4 to 6 times stronger than ReAtmo's clear water. Kerbin's shallows will look murky [I]. Try 0.35, 0.07, 0.04 as a middle value [I].

---

## 6. Licences

Firmament is GPL-3. This is a reading of licence files, not legal advice. "Reuse" means copying code into our GPL-3 repo.

| Repo | Licence file says | Reuse code? |
|---|---|---|
| Scatterer C# | GPL-3 (`F/vendor/Scatterer/license.md:3-4`) | Yes, keep notices |
| Scatterer shaders, `OldShaders` only | GPL, version 0.0772 (`SC/OldShaders/readme.md.txt`). Newer shaders are **compiled only** | Old ones yes. New ones: ideas from their behaviour only, never decompile |
| Proland parts inside it | GPL-3 or later (`OceanNode.cs:5-16`) | Yes, keep header |
| EVE (LGhassen and WazWaz copies) | MIT; DDS loader is GPL (`EVE/README.md:21-28`) | Yes, keep notice. WazWaz copy has no root licence file, use the LGhassen one |
| ReAtmo | **AGPL-3.0-only** (`LICENSE`), plus parts adapted by permission from a CC BY-NC-SA project (`THIRD_PARTY_NOTICES.md`) | GPL-3 section 13 allows combining, but those files stay AGPL and the combined mod carries that term. Do not copy `FlightTrailHistory.cs`. **Recommend ideas only, write our own** |
| Low-End Volumetric Clouds | GPL-3 | Yes, nothing worth taking |
| Cyla | GPL-3 plugin, shaders not public (`License.md`) | C# only |
| Singularity | MIT | Yes |
| RealAirglow | MIT code; **config and docs CC BY-NC-SA** (`LICENSE-DATA.md`) | Code yes, `Earth.cfg` numbers no |
| Realistic Volumetric Aurorae | CC BY-NC-SA 4.0 | No, ideas only |
| Ringworld-Clouds, -Scattering, -Parallax | MIT | Yes |
| GalacticDisk, EditorRealSkyview, WakeSplashEffects, KSPRaytracing | MIT | Yes |
| MultiStarRings, Volumetric-Blackhole-Fx | GPL-3 | Yes |
| StellarEffects | **All rights reserved** | No. Not studied further, on purpose |
| project-kundial | no licence file | No |
| DistantObject | no licence file in the top three folder levels | No, ideas only |
| AVP, RSSVE | CC BY-NC-SA 4.0 | Do not copy files or textures. The table above quotes single values for comparison; choose our own |
| atmosphericbeats EVE config | GPL-3 | Yes, but its textures come from a pack we do not have |
| Better-Looking-Oceans | CC BY-NC-ND (README) | No |

---

## 7. Suggested order

1. Record and restore stock state, per body and per camera (1.1, 1.2, sea by culling mask).
2. Air pass on the scaled camera: other planets, map view, tracking station (1.1).
3. History rules, wind as rotation, half-float noise (1.5, 1.6, 1.10).
4. Sun as an array, soft eclipses, ring shadow in one sun-visibility function (1.8, rings).
5. Growing steps and a sun-aligned cloud map for shadows and god rays (section 3).
6. Precise wave coordinates, underwater view, then FFT sea (1.4, 1.9).
7. Frame-time budget and sky at lower resolution (section 4).

---

## 8. What was not read

Read in full or nearly: Scatterer `Scatterer.cs`, managers, `SkyNode.cs` (parts of lines 671 to 948 skipped), ocean node, hooks, camera utilities, old ocean, eclipse, ring, shadow, TAA and caustics shaders. ReAtmo stock suppression, hooks, cloud history, step plan, budget, wind, ocean spectrum, and the main cloud march.

Read in part:
- EVE: `CloudsPQS`, `Clouds2D`, deferred clouds, shadows and `clouds.cfg`. Not its cloud shaders, city lights or part effects.
- ReAtmo: not storms, contrails, plasma, wind tunnel, lens flare shader, terrain patch, shallow water, UI, importers for EVE, or `FlatClouds.shader`.
- RealAirglow: renderer and architecture. Not the physics or shader.
- Realistic Volumetric Aurorae: reprojection and parts of the renderer. Not its main shader.
- Singularity, GalacticDisk, Ringworld-Clouds and -Scattering, MultiStarRings, project-kundial, EditorRealSkyview, RSSVE, AVP, atmosphericbeats, WakeSplashEffects, KSPRaytracing (one file): selected files only.
- Volumetric-Blackhole-Fx: file list and licence only.

Not read: StellarEffects (rights reserved, file names only), Ringworld-Parallax (scatter, other area), Galileo's Planet Pack, BeyondHome and Gameslinx Planet Overhaul configs (custom planets), ksp-planetshine, NightShift, MinimumAmbientLighting, ksp-wingtip-vortex, Contrails, Kopernicus.

Nothing usable in the folder: Fuji, BLEAK and 1TS-Textures (no cloud or air configs found); KSP-RO ScaledRSS-Textures is an empty folder.
No repo found: Scatterer's stock-planet config pack, which holds the official Kerbin, Eve, Duna, Jool and Laythe air and sea values.
