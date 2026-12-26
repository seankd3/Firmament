# Effects, and a sweep of every studied repo

Read 2026-12-26. Text sources only. Nothing was run, built or tested in the game.

**[I]** marks something inferred, not read. Everything else was read at the line given. "Do" is the recommendation for Firmament.

Path prefixes (all under `@ROOT@/`):

| Prefix | Path |
|---|---|
| `F/` | our own `src/` and `shaders/` |
| `WF/` | `vendor/study/post-kerbin-mining-corporation__Waterfall/Source/Waterfall/` |
| `WFsh/` | `vendor/study/post-kerbin-mining-corporation__Waterfall/Source/ShaderLab/` |
| `FF/` | `vendor/study/M1rageDev__Firefly/Source/Firefly/` |
| `FFsh/` | `vendor/study/M1rageDev__Firefly/Unity/Assets/Firefly/Shaders/` |
| `SS/` | `vendor/study/sarbian__SmokeScreen/` |
| `VX/` | `vendor/study/warnix91__Volumetric-Explosion-FX/` |
| `WK/` | `vendor/study/chambem42__WakeSplashEffects/` |
| `PK/` | `vendor/study/PogKai__ksp-wingtip-vortex/Source/` |
| `KX/` | `vendor/study/bimo1d__KerbalFX/` |
| `BN/` | `vendor/study/CRsquared64__BDNukes/` |
| `ST/` | `vendor/study/` |

## 0. What should change in our plan

1. **Bridge Waterfall, do not replace its logic.** Let Waterfall run its controllers and curves. Each frame read the final numbers from its materials, hide its meshes with `forceRenderingOff`, and march our own plume. One shader, `Additive (Dynamic)`, covers 73% of all plume materials in the study.
2. **Port two MIT mods instead of inventing.** Volumetric Explosion FX gives explosions, smoke lighting, smoke shadows and ground finding. WakeSplashEffects gives a real wake simulation for our sea. Both licences allow use in GPL-3 code.
3. **Rebuild Firefly's entry effect as one volume.** Its inputs and its depth-from-the-wind trick are good. Its geometry shader approach is what costs so much. The code is GPL-3, so we may reuse it.
4. **Draw smoke particles as a volume.** SmokeScreen, RealPlume and stock smoke all end as Unity particles we can read.
5. **One shared "effect volume" pass.** Plumes, entry, smoke, blasts and splashes should march in a single pass before transparents, so they shade each other, get air and clouds over them, and light the scene. Every mod here built its own pass, and they overlap badly.

---

## 1. Waterfall

### 1.1 How the engine state is found

| Need | How | Proof |
|---|---|---|
| Which engine | `ModuleEngines` on the same part whose `engineID` matches, else the first one | `WF/EffectControllers/ThrottleController.cs:32-36` |
| Throttle | `isOperational ? currentThrottle : 0`, then moved by `responseRateUp/Down` per second | `ThrottleController.cs:56-61` |
| Real thrust share | `fuelFlowGui / maxFuelFlow / ratioSum * mixtureDensity * multIsp` | `ThrustController.cs:52-56` |
| Air | `part.atmDensity ^ 0.5128`. The exponent is a setting that RO changes | `AtmosphereDensityController.cs:26`, `WF/Settings.cs:13` |
| Mach | `vessel.mach` | `MachController.cs:23` |
| RCS | `thrustForces[i] / thrusterPower`, one value per nozzle | `RCSController.cs:58-67` |
| Ignition, flameout | Watches `EngineIgnited` and `flameout`, plays a curve on the change | `EngineEventController.cs:25-29,81-111` |
| Gimbal | `actuationLocal / gimbalRange` | `GimbalController.cs:29-31` |
| Anything else | Reads any named field or method by reflection | `CustomPullController.cs:125-149` |
| Nozzle | `part.FindModelTransforms(parentName)`. Inactive transforms are skipped, since part variants switch them off | `WF/Effects/WaterfallEffect.cs:212-231` |

Two traps if we read engines ourselves:

- One engine can have several nozzles with uneven shares. Use `thrustTransforms` with `thrustTransformMultipliers` (`ST/Wylgrif__Losket/Source/Losket/LosketPlumeField.cs:102`). KerbalFX had this bug: every nozzle got the full effect (`KX/CHANGELOG.md:35`).
- Old configs have no `version` value. Waterfall then multiplies their response rates by how many modifiers use the controller (`WF/Modules/ModuleWaterfallFX.cs:610-612,628-636`, `ThrottleController.cs:68-75`). A second reader of the same config would run these plumes at the wrong speed.

### 1.2 How stock effects are switched off

Waterfall itself does not touch stock effects. The config packs do it with ModuleManager patches: delete the `fx_*` lines, delete `EFFECTS`, and add an `EFFECTS` block that only has sound (`ST/KnightofStJohn__StockWaterfallEffects/Engine Configurations/Swivel.cfg:3-59`, `ST/post-kerbin-mining-corporation__WaterfallRestock/GameData/WaterfallRestock/Patches/RestockPlus/RestockPlusCherenkov.cfg:5-56`). RealPlume keeps a list of the old stock names (`ST/KSP-RO__RealPlume/GameData/RealPlume/000_Generic_Plumes/000_EFFECTS_Remover.cfg:18-46`).

**Do:** never delete `EFFECTS`. It also carries sound. For engines with no Waterfall config, hide only the stock renderers and lights.

### 1.3 What a template says

`EFFECTTEMPLATE` has a `templateName` and many `EFFECT`s. A part's `ModuleWaterfallFX` has controllers and `TEMPLATE` nodes with `templateName`, `overrideParentTransform`, `position`, `rotation`, `scale`.

Each `EFFECT` is one layer of the plume (`WF/Effects/WaterfallEffect.cs:100-183`):

- `parentName`: the nozzle transform.
- `MODEL`: a `.mu` path with offset, rotation and scale (`WaterfallModel.cs:70-96`), then `MATERIAL` (shader name, `TEXTURE`, `COLOR`, `FLOAT`), `LIGHT`, `PARTICLE`.
- Modifiers: `FLOATMODIFIER`, `COLORMODIFIER`, `SCALEMODIFIER`, `POSITIONMODIFIER`, `ROTATIONMODIFIER`, `UVOFFSETMODIFIER`, light and particle versions (`WF/WaterfallConstants.cs:27-39`). Each maps one controller through a curve onto one value, and is combined by `REPLACE`, `ADD`, `SUBTRACT` or `MULTIPLY` (`EffectModifier.cs:8-14`, `EffectIntegrator.cs:91-124`).

Final transform = nozzle, then template offset, then model offset, then scale modifiers. We get all of that for free from the renderer's `localToWorldMatrix`.

### 1.4 What the packs really use

Counted over every `.cfg` in the study.

| Shader in `MATERIAL` | Uses |
|---|---:|
| `Waterfall/Additive (Dynamic)` | 1114 |
| `Waterfall/Additive Directional` | 150 |
| `Waterfall/Distortion (Dynamic)` | 93 |
| `Waterfall/Additive (Volumetric)` | 70 |
| `Waterfall/Billboard (Additive Directional)` | 31 |
| `Waterfall/Additive` | 28 |
| `Waterfall/Additive Cones (Volumetric)` | 11 |
| `Waterfall/Billboard (Additive)` | 8 |
| `Waterfall/Additive Echo (Dynamic)` | 6 |
| Procedural Particles, Alpha (Dynamic), Alpha Directional | 5 each |
| **Total** | **1526** |

Dynamic plus the two Volumetric shaders is 78%. Adding Distortion gives 84%. Models: `fx-cylinder` 1221, `fx-point-light` 109, `fx-volumetric-simple` 71, `fx-simple-shock-1` 57.

In the main three repos the curves are driven by air density (3298 modifiers), throttle (2090), random (219 plus many private names), Mach (80), light (72) and RCS (50).

### 1.5 What the numbers mean as a volume

This is the meaning of the config values, in our words. The shaders are CC-BY-NC-SA. Do not port their code. Write our own field and tune it by eye against them.

**Additive (Dynamic)** (`WFsh/Additive Dynamic.shader:115-134,163-182`). A shell swept along `_PlumeDir`. Let `s` be distance along the plume in model units.

- Radius grows from the base mesh by `_ExpandOffset + _ExpandLinear*s + _ExpandSquare*s² + _ExpandBounded*(1 - e^(-3s))`.
- `_Falloff` and `_FalloffStart`: brightness along the length. `_FadeIn`, `_FadeOut`: soft ends.
- `_Fresnel`: how fast it dims toward the edge. `_FresnelInvert`: how hollow the centre looks. As a volume, the first is a soft radial profile and the second a shell profile. **[I]**
- `_StartTint` to `_EndTint` along the length, bent by `_TintFalloff`.
- `_Noise` with `_TileX/Y`, `_SpeedX/Y`, `_Seed`: scrolling texture, weaker at the throat.
- `_Symmetry`, `_SymmetryStrength`: lobes around the axis, for clustered nozzles.
- `_Brightness`: the master value.

**Additive (Volumetric)** (`WFsh/Additive Volumetric.shader:117-131,217-345`). A solid of revolution from `y = 0` to `y = -1`. Radius squared is a quadratic in `y`, set by `_ExpandLinear` and `_ExpandSquare`. It solves the ray against it exactly, takes 4 weighted samples between entry and exit, and shortens the path at the depth buffer. That gives a good volume for 4 samples.

**Additive Cones** (`WFsh/Additive Cones Volumetric.shader:115-147,155-172`). The same idea with shock diamonds: up to 12 cells, first cell length `_ExitLength`, spacing `_ConeLength`, growth `_Stretch`, bulge `_ConeExpansion`, fading by `_ConeFade`.

**Distortion**: a refraction layer. Give it to our post step as a small offset buffer.

### 1.6 The bridge

**Claim:** Waterfall's final values sit on plain Unity materials after `LateUpdate` (`ModuleWaterfallFX.cs:237-289`), are written by property name (`EffectFloatIntegrator.cs:99-102`), and visibility is `renderer.enabled` (`EffectFloatIntegrator.cs:72-79`). Other mods already push their own values into Waterfall's controllers from outside (`ST/AAA-driver-Yang__JetForge/KSP/Source/FX/JetForgeWaterfall.Reflect.cs:116-160`), so only the final materials are the truth.

**Do**, in our `OnPreCull`:

1. Collect renderers whose shader name starts with `Waterfall/`. Refresh the list on part count change, on `ModuleWaterfallFX` reinit (a B9PartSwitch can rebuild effects in flight, `ModuleWaterfallFX.cs:337-339`) and every half second.
2. Set `forceRenderingOff = true`. Never touch `enabled`: Waterfall owns it and skips the layer's other modifiers when it is off.
3. For each enabled renderer copy the matrix and about 20 floats into a structured buffer. Cache property IDs. Skip `_Brightness` under 0.005, the mod's own cut-off (`WF/Settings.cs:14`).
4. Group layers by nozzle and march the group once. A stock engine has several layers in the same space, so one march replaces several overlapping passes.
5. Leave any shader we do not know alone, and still visible. That makes the bridge safe with new templates.
6. Restore `forceRenderingOff` when we shut down.

**Colour:** the originals add into a gamma-space target, and we read that target as `pow(c, 2.2)` (`F/shaders/common.hlsl:24`). Over a dark background their value `e` is therefore a linear `e^2.2` today. Use `(tint * brightness)^2.2` as the starting emission or plumes will look washed out. **[I]** HDR is on, so `_ClipBrightness` is 50, not 1 (`WaterfallEffect.cs:448-458`).

**Why a volume beats their pass:** their layers draw after our air pass, so distant plumes get no haze and no cloud cover (`F/src/LocalView.cs:39-40`). They also cannot be shadowed, and add up without limit.

### 1.7 Lighting the surroundings

- Waterfall makes plain Unity point or spot lights from `LIGHT` nodes, with intensity, range and colour curves (`WF/Effects/WaterfallLight.cs:47-83`). There are 109 light models in the packs.
- `COLORLIGHTMODIFIER` can copy light colour onto a plume layer.
- EngineLightRelit adds one shadowless point light per engine at the mean nozzle position (`ST/linuxgurugamer__EngineLightRelit/EngineLightRelit/EngineLightEffect.cs:212-230,452-459`). Power is a quadratic of max thrust (`:427-429`). It fades sudden throttle cuts because the exhaust is still there (`:545-548`). Range was cut from 40 to 20 because low orbit lit the ground (`:434-437`).
- BDNukes lights the world in one additive full-screen pass from depth, for 4 fireballs, and does not use depth normals because far terrain turns into steps (`BN/unity/Assets/Shaders/BDNukesFireLight.shader:1-5,69-71`). We have real normals in the G-buffer.

**Do:** treat a plume as a line light: 3 to 4 points along its axis, each with the emission summed over its part of the plume. Add them in `Direct` beside the sun with our own BRDF. Cull by screen tile. When we do this for an engine, turn off its Waterfall or Relit light so it is not counted twice. Keep the fade on throttle cut.

---

## 2. SmokeScreen, RealPlume and stock particles

**Inputs** (`SS/ModelMultiShurikenPersistFX.cs:428-479`): engine power, `atmDensity ^ atmDensityExp`, `machNumber`, part and outside temperature, time. Curves for each are multiplied together, or added for the additive ones (`SS/MultiInputCurve.cs:186-204`). RealPlume sets the exponent to 0.5128 for stock, 0.714 for 64k and 1 for RSS (`ST/KSP-RO__RealPlume/GameData/RealPlume/GlobalSettings.cfg:1-12`). That is the same 0.5128 as Waterfall, so stock-scale air density has an agreed convention.

A `PLUME` node only picks a template and scales it. The generic template builds the real `EFFECTS` (`.../000_Generic_Plumes/Kerolox_LowerAlt.cfg:5-41`). By the time the game runs there is nothing to parse: only `ParticleSystem`s.

**Smoke physics worth keeping** (`SS/PersistentKSPShurikenEmitter.cs`):

- Buoyancy from mixing: a puff starts at density 0.6, and all volume it gains is outside air (`:783-794`). Drag is added after (`:797`).
- On hitting ground it loses normal speed and spreads sideways in a random direction (`:819-831`). This is the cheap way to get launch smoke rolling out.
- Only a quarter of the particles do physics and rays each frame (`:163,684,693-696`).
- Hitting the pad: the real pad grate is one flat collider. SmokeScreen spots "Launch Pad Grate" and adds its own flame-trench colliders below it (`:817-839`, `SS/SmokeScreenUtil.cs:71-117`). Without this, smoke never enters the trench.
- Trail gaps at speed: new particles are spread back along the emitter's path in the frame (`:639-643`, and `Decluster` at `:332-340`).

**Costs:** a global cap of 8000 particles (`SS/SmokeScreenConfig.cs:37`), then random culling. All of it is one C# loop per particle, and each physics particle asks the game for pressure and temperature (`:787`).

**Do:**

1. Read live smoke with `ParticleSystem.GetParticles` into a buffer of position, size, alpha and colour, at most 8000 entries.
2. In compute, splat them into a camera-aligned froxel volume or per-tile lists, and march with sun shadow and sky light. The mod keeps doing the motion.
3. Pick systems by blend mode: alpha-blended ones are smoke, additive ones are flame. Hide with `forceRenderingOff`. Leave the rest. **[I]**
4. For engines with no smoke mod, use our own: a compute particle step with the buoyancy and spread rules above, and the G-buffer depth plus a small top-down height map in place of physics rays. SmokeScreen is BSD-2, so its code may be reused with its notice.

---

## 3. Entry plasma: Firefly

### 3.1 How it works

- **Wind camera.** An orthographic Unity camera sits up-wind of the craft and renders layer 0 into a 512 depth texture (`FF/AtmoFxModule.cs:216-226,1091-1099`). What it sees is what the airflow hits. **No custom shader is needed**: a plain camera with a depth target. It runs per loaded vessel.
- **Envelope.** The craft's own meshes, scaled by about 1.05, drawn again by command buffer after transparents (`:289-336,468-473`, `:276`). Parts can carry their own `atmofx_envelope` mesh (`:407-430`).
- **Three passes per renderer** (`FFsh/FireflyShader.shader:30-90`): glow, trails, bow shock.
- **Trails** come from a geometry shader. Each vertex on the lit rim emits a ribbon bent back along the flow (`FFsh/EffectPasses/MainPass.cginc:114-283`), then a second "wrap" layer.
- **Particles** for sparks, chunks and smoke, placed over the craft's bounds (`AtmoFxModule.cs:623-661`).

### 3.2 Inputs

- `FXLogic` object, `AerodynamicsFX` component (`AtmoFxModule.cs:131-145`). `FxScalar` is strength. `state` runs from 0 (Mach vapour) to 1 (entry fire).
- Strength = `(FxScalar + offset) * lerp(0.13, 1, state) + min(q_kPa * 10, 0.2) * state`, capped at 1, times 2800, times the body's multiplier (`:1032-1064`, `FF/SettingsManager.cs:30`).
- It is smoothed over time (`:1052-1055`).
- Thresholds: trails start at 50 (`MainPass.cginc:117`), bow shock at 1000 (`BowshockPass.cginc:79`), particles at 1800 (`GameData/Firefly/Configs/Default.cfg:14`), full scale 4000.
- Direction is `srf_velocity` (`:1006-1009`).

ReentryParticleEffect uses the same component: `FxScalar * state` with a threshold (`ST/pizzaoverhead__ReentryParticleEffect/ReentryParticleEffect/ReentryParticleEffect.cs:78`).

### 3.3 Stock effects

There is no hook that disables them. Firefly asks the player to set `GameSettings.AERO_FX_QUALITY = 0` (`FF/GUI/StockEffectsWindow.cs:32`, `FF/EventManager.cs:48-57`). The component keeps computing its numbers at quality 0, which is what makes this work. **[I]** from Firefly depending on both.

### 3.4 Cost

- Each airstream lookup is 25 texture reads (`FFsh/CommonFunctions.cginc:39-52`). The trail pass does 3 per triangle, plus one for each ribbon it emits (`MainPass.cginc:123-127,266-267`). That is 75 to 150 reads per triangle of every mesh on the craft, before any pixel is drawn.
- Ribbon count follows mesh density, so detailed parts get denser fire. The shader has edge-length fixes for this (`:168-173`).
- An optimisation that skipped the wrap layer had to be removed because it broke Linux with Proton on AMD cards (`:289-296`). Geometry shaders with changing output are risky on exactly our setup.
- Command buffers are rebuilt on every part count change (`AtmoFxModule.cs:722-727`).

### 3.5 Do

1. Keep the wind camera. It gives a height map of the windward side for the price of one depth render. Restrict its layers and turn it off below the threshold.
2. In compute, from that depth: a mask of the craft's outline in the wind, and a jump-flood distance field around it.
3. March one box in wind space, about 2 craft lengths ahead to 20 behind. Bow shock: a thin layer standing off the height map, thicker over blunt areas. Trail: a shell that starts at the outline edge and widens downstream. Noise scrolls with the flow.
4. Colour from temperature, using Firefly's body colours as the tint. `ATMOFX_BODY` is a flat list of numbers (`GameData/Firefly/Configs/Default.cfg:1-34`), and Firefly ships 33 body files including RSS, OPM and Kcalbeloh. Read them if present.
5. It lights the craft: use the shock layer as a light in `Direct`.
6. One vessel in full. Others get a coarser march.
7. Use its override interface for testing without flying an entry (`AtmoFxModule.cs:110-128`).

Firefly keeps working with us today: it draws after transparents and before our final pass. **[I]**

---

## 4. Vapour and contrails

- **Physics of vapour.** The wing vapour mod turns a pressure drop into water per cubic metre: cool the air along the dry path, then solve for how much condenses. It bakes 128 values into a small table once per air state (`PK/Aeronautic/MoistCondensation.cs:20-74`). Extinction is `3 * water / (2 * 1000 * drop radius)` (`:77-80`). The same table would drive our Mach cones and wing vapour from real humidity.
- **March.** Its field function returns distance to the nearest vapour, so empty space is one jump (`PK/Shaders/WingVaporField.cginc:797-801`). Steps are never smaller than 0.0015 of the distance, about a pixel (`:795`, `:17`). Sun shade uses 3 samples at 0.4, 1.4 and 4 m (`:826-839`). Stop at 1% light left (`:857`).
- **Resolution.** Half size unless a thin rope is on screen, then full size (`PK/AeronauticUnity/VaporVolumePass.cs:53-58`).
- **Load source.** Stock lift from `ModuleLiftingSurface.liftForce`, or FAR's force by reflection (`PK/WingVapor/AeroState.cs:363-364,302-309`).
- **Mach cones** exist as a Waterfall volume on an added part (`ST/huj31415__VolumetricVaporCones/GameData/VolumetricVaporCones/waterfall-vc.cfg:6-60`, Mach controller in `parts.cfg:17-38`). We can draw them for any craft from `vessel.mach` and air density, with no part.
- **Contrails.** Points are stored in a frame fixed to the planet, in doubles (`ST/AMAYORI-git__Contrails/Contrails-src/src/Contrails.cs:123-145`). Only air-breathing engines count: an `IntakeAir` propellant (`:329-336`). Altitude band 8 to 13 km (`:32-33`). The shadow is placed by stepping to the terrain 3 times along the sun ray (`:204-209`).

**Double tone mapping.** PogKai's shader applies its own AgX and gamma, because "KSP's frame has neither" (`WingVaporField.cginc:863-868`). It adds its buffer to the same camera event as our final pass, but later, so it lands on our finished image. **[I]** That looks right by luck and gets no bloom. Do not reorder that event without checking this mod.

**Licence trap.** The current mod is CC-BY-NC-SA. Its field shader says it is ported from `Romainlg29/aeronautic`, MIT (`WingVaporField.cginc:1-4`), and mod versions up to 1.2.0 are MIT (`license.md`). Take code from the MIT upstream only.

---

## 5. Explosions and smoke: Volumetric Explosion FX (MIT)

The strongest source in this set. We can port its shader code directly.

**Stock blast hiding** (`VX/Source/Ksp/StockVisualFilter.cs`): reads the private `FXMonger.explosionObjects` list (`:23-24`), hides renderers with `forceRenderingOff` and lights with `enabled` (`:107-129`), and puts back only what it changed (`:164-172`). Stock spawns the blast before the mod knows whose it is, so it hides first and gives it back after 0.35 s if unclaimed (`:12-13,130-146`). KerbalFX instead blocks `FXMonger.Explode` with Harmony (`KX/BlastFX/PluginSource/KerbalFX_BlastFX_HarmonyPatches.cs:8-19`), which may also drop the sound. **[I]** Use the first way.

**Events:** `onPartWillDie`, `onPartDie`, `onCrash`, `onCrashSplashdown`, `onFloatingOriginShift`, `OnKSCStructureCollapsing` (`VX/Source/Ksp/FlightController.cs:66-68`). Read the part at `onPartWillDie`, while its fuel is still known.

**Look from contents** (`VX/Source/Core/VisualEnergy.cs:37-95`, `Chemistry.cs:19-41`): fuel, oxidiser and solid mass give size and soot. Hydrogen is pale and nearly clear, solids are white, nitrogen tetroxide is red-brown. The same table would colour plumes and smoke trails.

**The fire:** baked fluid runs, 24 frames of about 56 x 70 x 56 cells in one 3D texture (`VX/RenderAssets/Assets/Shaders/HeroVolume.shader:46-47`), four ground shapes and two air shapes (`VX/Source/Core/FireSim.cs:29-31,52-53`). The baked textures and the baking script are not in the study copy, so check the repo and its licence for them.

**March details worth taking** (`HeroVolume.shader`):

- When a step first lands in gas, 2 halving steps find the edge, so billows stay sharp (`:929-945`).
- Sun depth is refreshed every second step only (`:958-968`).
- Two extra scattering orders lift the shadows, stronger for pale smoke, weaker for soot (`:984-991`).
- Fires, lamps and lightning light the smoke from inside with their own shadow term (`:872-888,1008-1018`).
- Bounce from sunlit ground onto the underside (`:995-998`).

**Smoke shadows** (`SmokeShadow.shader:99-159`): from each ground pixel, 16 steps toward the sun through the gas. Limited to a circle, never fully black. We can do this in `Direct` beside the cloud shadow.

**Budgets:** 16 volumes and 48 steps on Ultra, 4 and 24 on Low (`VX/Source/Core/FxSettings.cs:22,48-51`). Setting up one blast costs 1 to 3 ms, so it stops at 6 ms per frame (`FlightController.cs:263`).

**Problem with us:** it marches before transparents, at the same event as our air pass, and composites after them (`VX/Source/Unity/LowResVolumes.cs:52`). Its colours are made for stock's 0 to 1 range, so our `pow 2.2` and exposure will change them. **[I]** Port it rather than tune around it.

---

## 6. Ground: height, type, dust

### 6.1 Finding the ground

`VX/Source/Ksp/SnapshotReader.cs:42-117,152-158` is the version to copy (MIT):

- Mask: layers 15 and 30 plus `TerrainColliders` and `Local Scenery`.
- Skip anything under a `Part`.
- A hit is ground if it is a `PQ`, `PQSCity`, `PQSCity2` or `DestructibleBuilding`. Otherwise only if it is within 3 m of `body.TerrainAltitude`.
- That last rule matters because **Parallax gives trees and rocks colliders**: without it blasts sat on tree tops.
- Fast parts are already under the surface when they die (650 m/s is 13 m per physics step). Terrain colliders are one-sided, so look again from 60 m above.
- Asking the terrain height for every tree hit took 100 ms in a forest. Cache what each collider is for the frame.

KerbalFX also rejects any hit with a rigidbody and any slope steeper than `dot 0.30` (`KX/ImpactPuffs/PluginSource/KerbalFX_ImpactPuffs_Emitter_Ground.cs:108-135`).

### 6.2 Ground colour and type

| Way | Good | Bad | Proof |
|---|---|---|---|
| Vertex colour of the terrain triangle hit | True local colour | Copies whole arrays. KSC lawns stalled 84 ms, so meshes over 20000 vertices are skipped | `SnapshotReader.cs:121-151` |
| Biome map colour | Cheap, everywhere | It is a map key colour, not a ground colour | `KX/Core/PluginSource/KerbalFX_SurfaceColor.cs:45-85` |
| Biome name in a hand table | Good on stock bodies | Needs a table. `BodyDust` appears in the 3 CollisionFX forks only | `ST/pizzaoverhead__CollisionFX/CollisionFX/ColourManager.cs:36-119` |
| Collider name | Tells runway and pad from soil | Names differ with mods | `KerbalFX_ImpactPuffs_Emitter_Ground.cs:176-184` |

Type from colour: pale grey is snow, green is grass, warm and light is sand (`VX/Source/Core/Chemistry.cs:56-64`). Lifted dust is paler than the ground, and grass lifts soil colour, not green (`:65-80`).

**Do:** read the ground colour from our own G-buffer albedo under the plume. It is free, exact, and works on every planet pack. Average a patch in compute and fall back to the scaled-space map we already hold (`F/src/LocalView.cs`, `planetTex`) when it is off screen. No mod here could do this.

### 6.3 Plume on ground

KerbalFX (public domain) casts one ray along the thrust axis. Range is 10 m at low thrust and 28 m at high (`KX/ImpactPuffs/PluginSource/KerbalFX_ImpactPuffs_Config.cs:192-197`). Strength scales as thrust over 180 kN to the power 0.6, limited to 0.35 to 3.8. It skips the launch site: Kerbin, below 3500 m, in a small latitude and longitude box (`..._Emitter_Ground.cs:186-207`). Its "volumetric" dust is 3 layers of up to 16000 particles each (`..._Volumetric.cs:35,48-50`). Several engines push the dust into petals (`:107-108,249-251`).

Losket (MIT) has a tidy plume cone: nozzle radius `0.15 + 0.02 * sqrt(kN)`, length `2 * sqrt(kN)` up to 40 m, and half angle from 30 degrees in vacuum to 10 at sea level (`ST/Wylgrif__Losket/Source/Losket/LosketPlumeModel.cs:46-64`). Use it for engines with no plume config, and to decide what the exhaust hits.

Stock has its own ground effect, `ModuleSurfaceFX`, with `maxDistance`, `falloff` and `thrustTransformName` (`ST/EStreetRockets__EStreet-Rocket3x/GameData/EStreet_Rocket3x/Parts/estreet_rocket3x_delphin.cfg:107-112`). 22 repos set it, 131 times.

**Do:** drive our dust from `ModuleSurfaceFX` where it exists, since part makers already tuned the range, and hide the stock particles. Model dust as a low ring volume: radius grows with time, height is small, density falls with radius, and it lifts at the edge. In vacuum it must be thin, fast rays with no billows.

### 6.4 Water: WakeSplashEffects (MIT)

- **Where the craft meets water:** collider boxes cut at `vessel.waterOffset + partBuoyancy.waterLevel` (`WK/Source/WakeFx.cs:643`), then grouped into hulls.
- **Waves:** a height field that every hull and splash writes into (`WK/Source/WaveSim.cs:7-16`). 160 m square, 512 cells (`WK/Source/WakeSettings.cs:105-106`), so 0.31 m per cell. Fixed 60 Hz, at most 4 steps a frame (`WaveSim.cs:274,292`).
- The 13 x 13 filter is fitted at start so waves have true deep-water speed, and any growing wave is damped (`WaveSim.cs:75-149`).
- The square follows the camera in whole cells once it drifts 15%, so nothing blurs (`:241-257`).
- Fast craft over 10 m/s use a Kelvin wake formula, because the wake is longer than the square (`WakeSettings.cs:111`).
- Foam grows where slope passes 0.5 and fades in 2 s (`:109-110`).
- **It hooks Scatterer's ocean with Harmony** (`WK/Source/ScattererHook.cs:36-39,54-67`). With our sea there is nothing to hook, so its foam falls back to plain particles.

**Do:** port the simulation to compute and add its height and slope to our wave texture in `surface.compute`. 169 reads for 262144 cells is 44 million reads a step. Use groupshared memory, or 256 cells, or run it only when a hull is wet. Publish our water height so other mods can read it.

**Splashes:** VX draws them as one volume: crown, thinning sheet, mist and foam patch, sized by gravity and energy (`VX/Source/Core/WaterSplash.cs:4-60`). It removed the central jet because it looked like a water spout. No fire below 3 m depth, a white dome instead (`Chemistry.cs:12-18`).

---

## 7. Speed, with numbers

| Finding | Number | Proof |
|---|---|---|
| Dense cloud march cost | about 60 ms per million low-res pixels at 96 steps | `BN/src/NukeVolumetric.cs:201` |
| Their fix: a pixel budget by screen box | 0.15 million pixels, about 9 ms. Divisor rises 1 to 4 | `NukeVolumetric.cs:201-223` |
| Close-up clouds can be coarser than far ones | same place | `NukeVolumetric.cs:195-197` |
| 100000 debris pieces from one GPU buffer | 0.03 ms CPU a frame, against 37.1 ms frames before | `BN/docs/BAKED-DEBRIS.md:11,22` |
| Re-measuring a wing on a worker thread | 95 ms down to 5 ms on the main thread | `ST/PogKai__ksp-wingtip-vortex/CHANGELOG.md:110` |
| Shape for 4 samples instead of a march | exact entry and exit, 4 weighted points | `WFsh/Additive Volumetric.shader:326-329` |
| Skip sleeping effects | one bit per controller, no work if none changed | `ModuleWaterfallFX.cs:250-286`, `EffectIntegrator.cs:77-80` |
| Steps packed near the source on long smoke | same count, less grain down the axis | `ST/ThreeMACH__RescueSmoke/ShaderSource/V5VolumetricRaymarch.shader:480-482` |
| Never `velocity * time` for flow noise | add up an offset each frame, or it runs backward when wind drops | same file, `:44-46` |
| Particle drift costs | KSP asks per particle for pressure and temperature | `SS/PersistentKSPShurikenEmitter.cs:787` |

**Do for the shared pass:** compute a screen box per effect on the CPU. Dispatch indirect over tiles that have any effect. Set one pixel budget for all effects together, not one per effect. Half resolution by default, full resolution for thin near things like RCS jets. Upsample with depth weights, as `CloudAt` already does.

Clear plumes are cheap: they need no shadow march, so 8 to 12 samples inside exact cone bounds is enough. **[I]**

---

## 8. Clashes with our own code

1. **Mods look for EVE by name.** Contrails reflects into `Atmosphere.CloudsObject` (`Contrails.cs:226-253`). BDNukes and VX hide blasts behind EVE's deck (`BN/unity/Assets/Shaders/BDNukesCloudCommonV2.cginc:66-80`, `VX/docs/COMPATIBILITY.md`). With our clouds they find nothing and draw through them. Publish a small static API: cloud bottom, top and coverage at a point, sun colour, water height, and a call to register a volume.
2. **The dimmed sun.** We set the sun light to 0.004 from `OnPreCull` to `OnPostRender` (`F/src/LocalView.cs:118,133`). BDNukes reads `sunLight.color` and scales by its largest channel, so it survives (`BN/src/NukeCinematic.cs:2030-2040`). Any forward-lit effect drawn in that window goes black. **[I]** The fix is in `lighting.md` 2.2.
3. **Additive effects in a gamma target.** Every additive effect here is summed in gamma and then raised to 2.2 by us. Two overlapping flames of 0.5 give 1.0, not 0.44. Bridged volumes remove most of this.
4. **Effects after the air pass** get no haze: Waterfall, Firefly, all particles. Same fix.
5. **Raymarching mods will overlap.** VX, BDNukes, RescueSmoke and PogKai each composite on their own, with no order between them.

---

## 9. Which config formats matter

Repos in the study whose `.cfg` files contain the node, out of 229. Second number leaves out the repo that defines the format and its forks. The search strips ModuleManager prefixes. The 44 partial downloads mean these are minimums.

| Format | Repos | Without its own | Do |
|---|---:|---:|---|
| `ModuleWaterfallFX` | 38 | 38 | **Bridge.** Highest reach by far |
| `EFFECTTEMPLATE` | 21 | 20 | Comes with the bridge |
| `MODEL_MULTI_PARTICLE` (stock) | 28 | 28 | Particle volume, later |
| `ModuleSurfaceFX` (stock) | 22 | 22 | Read range, hide particles |
| `KSP_TEXTURE_SET` (TexturesUnlimited) | 20 | 19 | Do not read. Keep its shaders in the G-buffer |
| `EVE_CLOUDS` | 13 | 11 | Read coverage maps, heights, speed, tint |
| `Scatterer_atmosphere` | 10 | 10 | Read |
| `Scatterer_planetsList` | 10 | 10 | Read, to know which bodies |
| `TUFX_PROFILE` | 10 | 9 | Ignore. We own the grade |
| `Scatterer_ocean` | 8 | 8 | Read colours |
| `EVE_TEXTURE_CONFIG` | 8 | 6 | Needed to load EVE maps |
| `PLUME` (RealPlume) | 8 | 7 | Nothing. It becomes particles |
| `EVE_CITY_LIGHTS` | 7 | 5 | Read |
| `EVE_SHADOWS` | 6 | 4 | Skip, ours are physical |
| Waterfall `LIGHT` | 6 | 5 | Comes with the bridge |
| `MODEL_MULTI_SHURIKEN_PERSIST` | 4 | 4 | Particle volume |
| `PlanetshineCelestialBody` | 4 | 3 | Skip |
| `EngineLightEffect` | 4 | 3 | Turn off when we light the plume |
| `KS3P` | 3 | 3 | Ignore |
| `layerRaymarchedVolume`, `...V5` | 3 | 3 | Paid EVE format. Optional |
| `ParallaxScatters`, `Parallax` (old names) | 2 | 2 | Nothing. Parallax draws itself |
| `ParallaxTerrain` | 1 | 0 | Nothing. Parallax-Continued is a partial download |
| `Singularity_object` | 2 | 2 | See air.md |
| `ATMOFX_BODY` (Firefly) | 1 | 0 | Read. Firefly ships the planet packs' files itself |
| `BodyDust` (CollisionFX) | 3 | 0 | Skip |

`ModuleWaterfallFX` appears 1388 times in those 38 repos. The 3 repos using `ROWaterfall` add a Realism Overhaul wrapper that ends in the same module. **[I]**

In short: **EVE and Scatterer readers make the planet packs work. The Waterfall bridge makes the part packs work.** Nothing else comes close.

---

## 10. Licences

GPL-3 code may take code from MIT, BSD, CC0, Unlicense, Apache-2, LGPL and GPL-3. It may not take from CC-BY-NC, CC-BY-ND, "all rights reserved", or a repo with no licence. From those, learn ideas and read user-installed config files at run time, but ship none of their files. This is a plain reading, not legal advice.

| Repo | Licence file says | Code into GPL-3? |
|---|---|---|
| Firefly | "All model and texture assets ... All Rights Reserved. The rest is under GPL 3.0" | **Yes**, code and shaders. Not textures or prefabs |
| Waterfall | CC-BY-NC-SA 4.0 (`LICENSE.md`) | **No.** Ideas and format only |
| WaterfallRestock | MIT (README, no licence file) | Yes |
| StockWaterfallEffects | none found | No. Read from the player's install |
| SmokeScreen | BSD 2-clause | Yes, keep the notice |
| RealPlume | CC-BY-NC-SA 4.0. Particle sets vary (BY-SA, BY-NC, BY-NC-SA) | No |
| RealPlume-StockConfigs | none found | No |
| KerbalFX | Unlicense | Yes |
| CollisionFX, -Updated, -ReUpdated | GPL-2 text, no "or later" seen | Ask first. GPL-2 only cannot mix with GPL-3 |
| Contrails | MIT | Yes |
| VaporVent | MIT | Yes |
| ksp-wingtip-vortex | CC-BY-NC-SA 4.0 now, MIT up to 1.2.0 | No. Use the MIT upstream `aeronautic` |
| Volumetric-Explosion-FX | MIT. `CREDITS.md` includes shaders and procedural assets | **Yes** |
| WakeSplashEffects | MIT | **Yes** |
| DestructionEffects | CC0 | Yes |
| JetForge | MIT code. Sounds are NC | Code yes |
| ReentryParticleEffect, -Renewed | GPL-2 text, no "or later" seen | Ask first |
| PlanetfallEffects | none found | No |
| BDNukes | MIT | Yes |
| RescueSmoke | MIT | Yes |
| ManuverTrails | MIT | Yes |
| KSP-Tethers | MIT | Yes |
| VolumetricVaporCones | MIT config, but it uses Waterfall's shader and mesh | Config yes |
| EngineLightRelit | MIT | Yes |
| Losket | MIT | Yes |
| ReAtmo | AGPL-3 | Can be combined, but the network clause then covers that part. Avoid copying |

---

## 11. Order of work

1. Shared effect pass with a registered list of bounded volumes, tile culling and one pixel budget.
2. Waterfall bridge for `Additive (Dynamic)` and the two volumetric shaders. Test with StockWaterfallEffects, then RCS.
3. Plume line lights in `Direct`.
4. Ground dust from G-buffer colour, and launch smoke with the buoyancy and spread rules.
5. Explosions ported from VX, with stock hiding.
6. Entry volume.
7. Wake simulation in the sea.
8. Particle volume for SmokeScreen and stock smoke.
9. Vapour cones and wing vapour from the moist-air table.
10. Distortion, contrails, rain and snow.

## 12. Not read

- Any texture, mesh, prefab or DLL. So the exact shape of Waterfall's `.mu` meshes, and stock `FXMonger`, `AerodynamicsFX` and `ModuleSurfaceFX` internals, are known only through the mods that use them.
- Waterfall: the editor UI, and the Directional, Echo, Billboard, Distortion and Procedural Particle shaders beyond their names. The particle classes were only seen in lists.
- Firefly: GUI, config parser, particle shader, FireflyAPI (a separate repo).
- VX: the nuke and splash shaders, debris, scorch, and the first 820 lines of `HeroVolume.shader` past its properties.
- BDNukes: only the cloud uniforms, fire light and compositor budget. Not the 3200-line controller or the strike code.
- PogKai: the airframe measuring and trail physics. KerbalFX: RoverDust, AeroFX and most of BlastFX.
- WakeSplashEffects: `WakeFx.cs` (3700 lines) only around the waterline test, and `OceanFoam.shader` only by comments.
- KSP-Tethers, JetForge, PlanetfallEffects, DestructionEffects, VaporVent and ManuverTrails: skimmed. They hold little for a renderer. PlanetfallEffects ships no source.
- Repos in the appendix that are not cited above: counted and classified by script. Their one-line entries come from README openings and config node names, not from their code.

---

## Appendix: every directory in `vendor/study`

229 directories. 44 have no `.done` file and are **partial**: their counts and licence are only what was downloaded. "Files" is C# / shader / config counts. A licence without "(README)" comes from a licence file, matched by script, with the cited repos checked by hand. **[I]** means there was no README, so the purpose is judged from names and config nodes.

| Directory | Copy | Files | What it does | Depends on | Licence | Support or learn |
|---|---|---|---|---|---|---|
| AAA-driver-Yang/JetForge | full | 173/0/9 | Parametric jet engines; plumes driven through Waterfall | Waterfall (soft, reflection) | MIT code, NC sounds | Shows a second mod can drive Waterfall controllers from outside. Bridge must read final materials, not re-evaluate |
| adamhuston/kerbalspacenecoarc | full | 4/0/0 | Replaces kerbal heads | none | MIT | None |
| Adiri-KSP/Avalanche-Plumes | **partial** | 0/0/180 | Solid booster plumes and smoke [I] | Waterfall, SmokeScreen, RealPlume | CC-BY-NC | Support through the Waterfall bridge |
| Adiri-KSP/Pasiphae-Launch-Systems | full | 0/0/26 | Ariane 6 parts | Waterfall, B9PS, Shabby | none found | Uses SHABBY_MATERIAL_REPLACE, keep Shabby working |
| adouis-srpn/CLEP_Pack | **partial** | 0/0/43 | Chinese lunar craft [I] | Waterfall | none in the part we have | Waterfall bridge test |
| adouis-srpn/RCAS_Pack | **partial** | 0/0/68 | Chinese rocket parts | Waterfall | CC-BY-NC-SA (README) | Waterfall bridge test |
| Aeurias/CINE-TUFX | full | 0/0/1 | Colour grade profile | TUFX | MIT | Profile format only |
| AMAYORI-git/Contrails | full | 2/0/2 | High-altitude contrails, with shadows on ground and EVE clouds | none (EVE soft) | MIT | Body-fixed trail points; EVE coverage by reflection |
| AnisDjerrab/Scatterer-OPM | full | 0/0/14 | Scatterer air for Outer Planets | Scatterer, OPM | unrecognised file | Good test set for a Scatterer_atmosphere reader |
| Armo00/KIU-Pack | **partial** | 21/0/41 | Engine and rocket parts | Waterfall | none in the part we have | Waterfall bridge test |
| aspctt/BLEAK | full | 0/0/1 | Three grades | TUFX | GPL-3 | None |
| aspctt/OCCULT | full | 0/0/22 | Optional patches | ModuleManager | GPL-3 | None |
| Astronants/Decalc-o-Mania | full | 5/0/45 | Decal parts [I] | decal parts (configs) | CC-BY-4 | Decals must land in the G-buffer |
| AstroWell/Fuji | full | 0/0/25 | Spacecraft parts | Waterfall | CC-BY-NC-ND (README) | Waterfall bridge test |
| AstroWell/Knes | **partial** | 0/0/49 | European rocket parts [I] | Waterfall | none in the part we have | Waterfall bridge test |
| AstroWell/Luciole | **partial** | 0/0/47 | Small rocket parts | Waterfall, PlumeParty | none in the part we have | Waterfall bridge test |
| atmosphericbeats/atmosphericbeats_eveconfig_ksrss | full | 0/0/12 | Volumetric clouds for KSRSS | EVE volumetrics, Scatterer | GPL-3 | Free licensed (GPL-3) example of layerRaymarchedVolume |
| AtomikkuSan/SMK-Centaur | full | 0/0/6 | One engine | Waterfall | MIT | None |
| awcsorensen/KerbalFoundriesExpansion | full | 0/0/43 | Landing gear and tracks | Kerbal Foundries, TexturesUnlimited | CC-BY-NC-SA | Wheel dust test |
| Bellabong/Barking-Owl-Bureau | full | 0/0/15 | PBR recolours for Bluedog; TUFX and KS3P profiles | TexturesUnlimited, TUFX | CC-BY-NC-SA | README tunes bloom for SSAO setups; our grade makes its profile redundant |
| benjee10/Benjee10_Suits | full | 13/0/11 | Suits [I] | stock suit picker | none found | None |
| benjee10/HabTech2 | **partial** | 0/0/104 | Station parts [I] | B9PS | none in the part we have | None |
| Beullig07/RealAirglow | full | 12/3/1 | Physical nightglow layer around Earth | RSS | MIT code, CC-BY-NC-SA data | Code MIT, data CC-BY-NC-SA. Airglow layer idea for our night sky |
| bimo1d/KerbalFX | full | 43/0/13 | Rover dust, plume-ground puffs, ribbons, staging and vacuum blasts | KSPBurst, Harmony | Unlicense | Public domain. Ground colour, launch-site exclusion, stock blast hook |
| BobKermanIndustries/BDB-Extension-RL-10E-1 | full | 0/0/2 | One engine | Bluedog, Waterfall | none found | None |
| BobKermanIndustries/Star-Strider | full | 0/0/41 | Crew spacecraft parts | Waterfall, SmokeScreen | CC-BY-NC-SA | Uses both plume systems on one craft: test for double drawing |
| caerfinon/Caerfinon-Suits | full | 0/0/2 | Suits | stock suit picker | MIT | None |
| cake-pie/unBlur | full | 2/0/0 | Stops UI texture mipmaps | none | MIT | None |
| Caliperstorm/KSP-patches | full | 0/0/31 | Assorted patches, some engine effects | PatchManager | GPL-3 | None |
| Casey-wacey/Krakens-Kreations | full | 3/0/2 | Creature encounters plus a TUFX profile | TUFX | MIT | None |
| chambem42/WakeSplashEffects | full | 15/9/1 | Wakes, foam, spray, splashes | Harmony, Scatterer soft | MIT | MIT wave sim, port to our sea |
| CharonSSS/AdvancedPQSTools | full | 39/12/1 | Terrain and scaled-space shaders for planet makers | Kopernicus | MIT | Own terrain shaders write the G-buffer or not: check |
| CharonSSS/RSS-Origin | **partial** | 0/0/32 | Real Solar System terrain configs [I] | Kopernicus, RSS | none in the part we have | Terrain test set |
| Chickenhunt/RealShipIcons | full | 12/0/2 | Renders craft photos for map icons | none | MIT | Renders craft with an extra camera: our per-camera hooks must ignore it |
| Chitak985/GalacticDisk | full | 136/20/0 | Galaxy disks and volumetric rings in scaled space | none | MIT | Scaled-space volume, see air.md |
| cineboxandrew/ConformalDecals | **partial** | 0/0/0 | Projected decals [I] | Shabby | none in the part we have | Partly downloaded |
| cmdrads/ImprovedSeaDragon | full | 0/0/7 | Sea Dragon rocket | Waterfall | none found | Underwater ignition test |
| cmdrads/kspEcoRocket | full | 0/0/12 | Steam rocket | Waterfall | GPL-3 | Steam plume and Waterfall LIGHT node test |
| coldrifting/NightShift | full | 19/9/0 | Day and night in editors | none | MIT | Editor light changes |
| conformal-decals | **partial** | 0/0/0 | Projected decals [I] | Shabby | none in the part we have | Partly downloaded duplicate |
| CritZitGaming/KSP-Tethers | full | 35/0/3 | Simulated rope and cable meshes | ModuleManager | MIT | Rope drawn as ordinary lit meshes; nothing to replace |
| CRsquared64/BDNukes | full | 115/14/48 | Raymarched mushroom clouds, shadows, fire light, craters | BDArmory | MIT | Coverage budget with measured GPU cost, cloud-deck occlusion, baked fluid sim playback |
| cydonian-monk/KSP-DiRT | full | 4/0/1 | Texture replacement | none | MIT text (README) | None |
| dangaffa/RSMP | **partial** | 0/0/191 | Solid booster plumes | Waterfall, SmokeScreen | none in the part we have | Dense smoke trail test |
| defoma/SimpleScramjets | full | 0/0/11 | Scramjet engines | Waterfall | MIT | Mach-driven plume test |
| DGerry83/CinematicShaders | full | 87/23/0 | GTAO and star field | none | MIT | Overlaps our AO, detect and warn |
| DIYLabsED/ksp-iso-7010-decals | full | 0/0/0 | Sign decals as flags | Conformal Decals | none found | None |
| drewcassidy/KSP-Conformal-Decals | **partial** | 0/0/0 | Projected decals [I] | Shabby | none in the part we have | Partly downloaded; decals must land in the G-buffer |
| ducakar/TextureReplacer | full | 20/2/2 | Suits, skybox, reflections | none | MIT | Keep custom skyboxes |
| efcerwinka/paletteKSP | full | 0/0/1 | Grades | TUFX | CC-BY-NC-SA | None |
| ehemaliger56-debug/PeelNStikThermal | full | 2/0/12 | Decal heat shields | Conformal Decals | ARR | None |
| EStreetRockets/Asbury-Western-Stars-Industries | full | 0/0/92 | Kistler K-1 parts | Waterfall, B9PS | CC-BY-NC-SA, LGPL | Waterfall bridge test |
| EStreetRockets/Eisenhower-Astronautics | **partial** | 0/0/57 | Rocket parts | Waterfall, B9PS | CC-BY-NC-SA, LGPL | Waterfall bridge test |
| EStreetRockets/EStreet-Rocket3x | full | 0/0/11 | Astra-like rocket | Waterfall | LGPL | Clear ModuleSurfaceFX example |
| EStreetRockets/RocketMotorMenagerie | full | 0/0/71 | Twelve engines | Waterfall | CC-BY-NC-SA, LGPL | Waterfall bridge test |
| extraext/EnhancedDynamics | full | 2/0/1 | Camera inertia | none | CC-BY-NC-ND | Camera moves after LateUpdate: read the matrix in PreCull as we do |
| FirstPersonKSP/KSA-IVA-Upgrade | **partial** | 0/0/25 | Cockpit interiors [I] | IVA prop mods | none in the part we have | IVA camera test |
| Galileo88/Better-Looking-Oceans | full | 0/0/3 | Stock ocean textures | Kopernicus | CC-BY-NC-ND (README) | Replaced by our sea |
| Galileo88/Community-Terrain-Texture-Pack | full | 0/0/0 | Terrain textures | Kopernicus | CC-BY-NC-SA (README) | None |
| Galileo88/Galileos-Planet-Pack | **partial** | 1/0/71 | Whole new solar system [I] | Kopernicus, Scatterer, KS3P, PlanetShine | none in the part we have | Important non-stock system test |
| Galileo88/Stock-Visual-Terrain | full | 0/0/19 | Terrain textures for stock planets | Kopernicus | CC-BY-NC-ND (README) | Terrain test |
| Galileo88/StockVisualEnhancements | full | 0/0/20 | Clouds and air for stock planets | EVE, Scatterer | CC-BY-NC-ND (README) | Reference for reading EVE_CLOUDS and Scatterer nodes |
| Gameslinx/BeyondHomePlanetMod | **partial** | 1/0/67 | Planet pack [I] | Kopernicus, EVE | ARR | EVE reader test |
| Gameslinx/Gameslinx-Planet-Overhaul | **partial** | 0/0/37 | Stock planet overhaul [I] | Kopernicus, EVE | none in the part we have | EVE reader test |
| Gameslinx/Parallax-Continued | **partial** | 0/0/18 | Tessellated terrain and scatters [I] | Kopernicus | none in the part we have | Covered in lighting.md. Scatter colliders break ground rays |
| Gameslinx/Tessellation | **partial** | 15/0/2 | Older Parallax [I] | none | CC-BY-NC-ND | Superseded |
| garyblu71mods/SimpleNV | **partial** | 116/22/0 | Night vision | TUFX/own shader | GPL-3 | Runs on the final image: order with our post |
| GER-Space/AdvancedTextures | full | 5/0/0 | Atlas and grass-colour texture shaders for statics | Kerbal Konstructs | MIT (README) | Static scenery shader variants |
| gyxx-xc/BetterRCS_RO | full | 0/0/1 | RCS plumes for RO | Waterfall | MIT | RCS bridge test |
| HaArLiNsH/TextureReplacerReplaced | full | 20/2/1 | Suit, head, skybox and reflection replacement | none | none found | Has its own reflection probes: overlap |
| HaArLiNsH/TRR_Guide | full | 0/0/1 | Example suit textures | TextureReplacerReplaced | MIT text (README) | None |
| HaArLiNsH/TRR_MyTextureMod | full | 0/0/1 | Empty texture folder template | TextureReplacerReplaced | MIT text (README) | None |
| Halbann/KerbalPowerPlants | full | 15/0/26 | Jet and prop engines | Waterfall | MIT | Uses per-nozzle thrust multipliers correctly |
| Halbann/LazyPainter | full | 37/0/0 | Bulk recolour window | TexturesUnlimited | CC-BY-SA | None |
| Halbann/Window | full | 5/0/0 | Field of view control | none | MIT | FOV can change at any time: history reset on projection change |
| HereComesTheBoom69/KSP-Realistic-Volumetric-Aurorae | full | 21/2/11 | Raymarched aurora, reduced resolution | EVE configs (V5 nodes) | CC-BY-NC-SA | Ideas only (NC). Aurora belongs in our air pass |
| hkha-4/Low-End-Volumetric-Clouds-Mod-Official-Continue | full | 2/1/0 | Cheap volumetric clouds | none | GPL-3 | Covered in air.md |
| huj31415/VolumetricVaporCones | full | 0/0/2 | Transonic vapour cone from a Waterfall volume | Waterfall | MIT | Mach-driven template. We can draw it without a part |
| Icecovery/CustomParachuteMessage | full | 2/2/2 | Text printed on parachutes | own shader | MIT | Parachute material not replaced by Deferred: check |
| Icecovery/Shaddy | full | 0/28/7 | Shader collection for parts | Shabby | MIT | Forward shaders that miss the G-buffer |
| IsaQuest/BlueMoonKSP | full | 0/0/8 | Moon lander parts | Waterfall, B9PS | CC-BY-NC-SA | Vacuum plume and dust test |
| jabaworks/MultiStarRings | full | 6/1/1 | Ring lighting for several stars | Kopernicus | GPL-3 | See air.md rings |
| JadeOfMaar/ImpulseParty | full | 0/0/46 | Sci-fi engines | Waterfall, Blueshift | CC-BY-NC-ND | Waterfall bridge test |
| JadeOfMaar/PlumeParty | full | 0/0/13 | Particle models and textures for plumes | stock emitters | CC-BY-NC-SA | Particle path test |
| jamespglaze/BetterKerbol | full | 0/0/7 | Sun textures and corona | Kopernicus, Scatterer | CC-BY-NC-ND | Light curves only |
| javapythonsean-rgb/KerbalUI | full | 1/0/1 | Blue UI theme | HUDReplacer | GPL-3 | None |
| javapythonsean-rgb/ManuverTrails | full | 1/0/0 | Wingtip trails from g-force | none | MIT | MIT fork of the early Wingtip Vortex |
| JcoolTheShipBuilder/Estrela-Dobre | full | 0/0/0 | Unclear (no text files) [I] | unknown | none found | Nothing readable |
| jcyuan06/Kcalbeloh-System | **partial** | 0/0/166 | Black hole planet pack | Kopernicus, EVE, Scatterer, Parallax, Singularity | CC-BY-NC-ND | Widest format mix in one pack: best single reader test |
| Jiraiyah/Module-Light-Bulb | full | 2/0/1 | Light part module [I] | none | GPL-3 | Unity spot and point lights |
| jongshh/JSIA-Vision | full | 0/0/1 | Grade | TUFX | MIT | None |
| jrodrigv/DestructionEffects | full | 7/0/1 | Flames at broken joints | none | CC0 | CC0. Uses the joint-break event |
| judicator/SimpleRepaint | full | 0/0/21 | Part colour variants | stock variants | CC-BY-4 (README) | None |
| JustDark2/Kates-Greebles | full | 0/0/2 | Detail parts | B9PS | CC-BY-NC-SA | None |
| KerballOne/EditorRealSkyview | full | 6/0/1 | Real sky outside the editor buildings | none | MIT | Editor scene needs our air too |
| KerbalMissile/RP-1-Full-Thrust | full | 2/0/68 | RP-1 additions | RP-1, Waterfall | BSD-2 | ROWaterfall nodes are a wrapper over Waterfall |
| KerbalMissile/StellarEffects | full | 31/7/0 | Volumetric black hole, star and planet effects | none | ARR | All rights reserved: ideas only |
| KerbalPowers/KP-Dynamics | full | 6/0/32 | Ships and submarines | Waterfall | GPL-3 | Splashed-thrust module: engines under water |
| KerbalPowers/TURD-BDArmory | full | 0/0/21 | Paint masks | TexturesUnlimited | none found | None |
| KerbalPowers/TURD-KerbalFoundries | full | 0/0/1 | Paint masks | TexturesUnlimited | none found | None |
| KerbalPowers/TURD-MH-BG | full | 0/0/6 | Paint masks [I] | TexturesUnlimited | CC-BY-NC-SA | None |
| KerbalPowers/TURD-OPT | full | 0/0/2 | Paint masks [I] | TexturesUnlimited | CC0 | None |
| KerbalPowers/TURD-StockRecolour | full | 0/0/6 | Paint masks for stock parts [I] | TexturesUnlimited | CC0 | Recolour test |
| Kerbas-ad-astra/Stock-Revamp | full | 0/0/29 | Stock part remodels | none | CC-BY-4 | Legacy effects on engines |
| KerboKatz/SmallUtilities | full | 37/0/2 | Small tools incl. frame limiter | none | ARR | None |
| KnightofStJohn/StockWaterfallEffects | full | 0/0/110 | Waterfall plumes for every stock engine | Waterfall | none found | First bridge target: most players see this |
| Kopernicus/Kopernicus | full | 1113/83/14 | Planet system loader | none | LGPL | Covered in air.md |
| Kramken/1TS-Textures | full | 0/0/0 | Cloud textures | EVE volumetrics | none found | None |
| KSP-RO/CanaveralPads | full | 0/0/36 | Launch pads for Cape Canaveral | Kerbal Konstructs | CC-BY-NC-SA (README) | Pads are colliders without PQSCity names: ground kind test |
| KSP-RO/RealPlume | full | 0/0/92 | Particle plume templates | SmokeScreen | CC-BY-NC-SA | Particle bridge test |
| KSP-RO/RealPlume-StockConfigs | full | 0/0/600 | Plume choices for about 600 part files | RealPlume | none found | PLUME nodes only pick a template |
| KSP-RO/ROCapsules | **partial** | 0/0/4 | Capsule parts [I] | Realism Overhaul | none in the part we have | None |
| KSP-RO/ROEngines | **partial** | 0/0/1 | Engine parts [I] | Realism Overhaul | none in the part we have | Plume test in RO scale |
| KSP-RO/ROHeatshields | full | 4/0/7 | Resizable heat shields | TexturesUnlimited | MIT | Entry glow test |
| KSP-RO/ROLoadingImages | full | 2/0/0 | Loading screens | none | CC-BY-NC-SA | None |
| KSP-RO/ROSolar | full | 0/0/19 | Solar panels | Realism Overhaul | none found | None |
| KSP-RO/ROTanks | **partial** | 0/0/0 | Tank parts [I] | TexturesUnlimited | none in the part we have | None |
| KSP-RO/RP-0 | **partial** | 0/0/354 | Career mod for RO [I] | Realism Overhaul | none in the part we have | None |
| KSP-RO/RP-1-ExpressInstall-Graphics | full | 0/0/3 | CKAN stub listing RSS graphics mods | many | none found | The list shows what RO players run together |
| KSP-RO/RSS-CanaveralHD | full | 0/0/3 | High-resolution cape terrain | RSS, Kopernicus | CC-BY-NC-SA (README) | None |
| KSP-RO/RSS-Textures | **partial** | 0/0/0 | Planet textures [I] | RSS | none in the part we have | None |
| KSP-RO/RSSVE | full | 0/0/25 | Clouds and air for RSS | EVE, Scatterer, TUFX | CC-BY-NC-SA | Earth-size reader test |
| KSP-RO/ScaledRSS-Textures | **partial** | 0/0/0 | Planet textures [I] | RSS | none in the part we have | None |
| KSP1Retooled/com.saivs.plugin.mdi | full | 9/4/0 | Multi-draw-indirect plugin for Unity | native plugin | MIT | Batching route, see lighting.md |
| KSPModdingLibs/KSPCommunityFixes | full | 177/0/12 | Bug and speed fixes | Harmony | none found | Patches stock effects and rendering paths: assume present |
| KSPModdingLibs/Shabby | full | 7/0/0 | Shader loader and material replacer | Harmony | GPL-3 text | Loads before us |
| KSPModStewards/HUDReplacer | full | 49/0/2 | UI texture replacement | Harmony | GPL-3 | UI only |
| KSPModStewards/KSPCommunityFixes | **partial** | 0/0/0 | Bug and speed fixes [I] | Harmony | none in the part we have | Partly downloaded; full copy below |
| KSPModStewards/Shabby | **partial** | 0/0/0 | Shader loader and material replacer [I] | none | none in the part we have | Partly downloaded; full copy below |
| KSPModStewards/TexturesUnlimited | full | 61/44/10 | PBR part shaders and recolouring [I] | none | GPL-3 | 20 repos write KSP_TEXTURE_SET. Must stay working |
| KSPModStewards/TUFX | full | 103/68/4 | Unity post stack for KSP | none | GPL-3 | Covered in lighting.md |
| Lau-Fi/PlanetfallEffects | full | 0/0/0 | Rain and snow by body and biome | own DLL (source absent) | none found | PFE_PRECIPITATION format is simple and worth reading later |
| leatherneck6017/ReentryParticleEffectRenewed | full | 3/0/0 | Turns on unused stock entry particles | none | GPL-2 | Same inputs as Firefly |
| levitato5594/CatEarNavballFrame | full | 0/0/1 | Navball frame | HUDReplacer | GPL-3 | None |
| LGhassen/Cyla | full | 4/0/0 | Air inside cylinders | Scatterer | GPL-3 | Niche |
| LGhassen/Deferred | full | 17/69/0 | Deferred rendering | none | GPL-3 | Covered in lighting.md |
| LGhassen/EnvironmentalVisualEnhancements | full | 61/24/10 | 2D and volume clouds | none | MIT | Covered in air.md |
| LGhassen/Scatterer | **partial** | 339/65/0 | Air, sea, god rays | none | GPL-3 | Covered in air.md |
| LGhassen/Singularity | full | 12/5/0 | Black holes | none | MIT | Covered in air.md |
| likeproblem/RestockRecolour | full | 0/0/9 | Paint masks for ReStock | TexturesUnlimited | CC-BY-NC-SA | None |
| LilBread402/SSAUCE | full | 0/0/19 | Orion-like craft parts | Waterfall, B9PS | ARR (README) | Waterfall bridge test |
| linuxgurugamer/4ksp_Expanded | full | 13/0/1 | UI scaling | none | MIT | None |
| linuxgurugamer/CommunityTraitIcons | full | 6/0/1 | Crew icons | none | MIT | None |
| linuxgurugamer/EngineLightRelit | full | 8/0/4 | Point light on every engine | none | MIT | Turn off for engines we light |
| linuxgurugamer/MinimumAmbientLightingUpdated | full | 6/0/0 | Raises ambient light [I] | none | BSD-2 | Writes RenderSettings ambient, conflicts with ours |
| linuxgurugamer/NavBallTextureChanger | full | 9/0/10 | Navball textures | none | MIT | None |
| linuxgurugamer/NEBULA_Decals | full | 0/0/8 | Decal parts | decal parts (configs) | CC-BY-NC-SA | None |
| linuxgurugamer/VaporVent | full | 4/0/12 | Tank venting on the pad | none | MIT | Venting trigger idea; needs a part |
| LittleBitMoreKSP/NGC-5679-Skybox | full | 0/0/0 | Sky texture | TextureReplacer | CC-BY-NC-SA | We must keep custom skyboxes |
| lukeburton00/Magpie-Mods-Remodded | **partial** | 0/0/540 | Rescaled stock parts | SmokeScreen, RealPlume | GPL-3 | Particle bridge test |
| M1rageDev/Firefly | full | 23/6/44 | Entry plasma from geometry shaders | FireflyAPI | GPL-3 code, ARR models and textures | Reuse config, inputs and airstream depth idea (GPL-3) |
| MangoTechKSP/ReAtmo | full | 163/39/1 | Full air, cloud, weather and plume-wind renderer | none | AGPL-3 | AGPL-3. Best comparison project; EngineWind blows clouds with engines |
| mhoram-kerbin/TrackingStationAmbientlight | full | 2/0/1 | Ambient in tracking station | none | GPL-3 | Conflicts with our ambient there |
| MOARdV/DistantObject | full | 8/0/6 | Far craft and planets as flares, sky dimming [I] | none | none found | Sky dimming conflicts with our exposure |
| murolem/ksp-mod-thicker-trajectory-lines | full | 19/0/0 | Thicker orbit lines | none | MIT | Map lines must draw after our post |
| net-lisias-ksp/DistantObject | full | 39/0/7 | Far craft and planets as flares | none | ?, GPL-2 | Sky dimming conflicts with our exposure |
| NickDeVeau/Kerbal-Proportions | full | 1/0/1 | Kerbal rig editor | none | MIT | None |
| nolifejordan/BREAD | full | 0/0/16 | Vulcan rocket parts | Waterfall, Bluedog | none found | Waterfall bridge test |
| Notallyourway1/project-kundial | full | 20/0/3 | Giant bomb part with cloud add-on | EVE V5 volumetrics | none found | Uses paid-EVE V5 nodes |
| OneSaltyPringle/OPM-Parallax | full | 0/0/14 | Parallax terrain for OPM | Parallax, OPM | CC0 | Old Parallax node names |
| Oxygen5305/Oxygen5305-s-TUFX | full | 0/0/0 | Retro grade | TUFX | none found | Not a .cfg in the study copy |
| PapaJoesSoup/ksp-planetshine | full | 9/0/4 | Planet bounce light | none | Apache-2 | Turn off when ours is on; body colour data useful |
| Phantomical/BurstPQS | full | 169/1/3 | Fast terrain generation | KSPBurst | MIT | Terrain rebuild timing changes |
| Phantomical/CinematicShaders | full | 19/7/0 | GTAO and star field | none | MIT | Newer line of the DGerry83 mod |
| Phantomical/KSPTextureLoader | full | 228/0/1 | Fast async textures | none | MIT | Useful for our own texture loads |
| pizzaoverhead/CollisionFX | full | 5/0/2 | Sparks, dust and light from scraping | none | GPL-2 | Original of three forks |
| pizzaoverhead/ReentryParticleEffect | full | 3/0/0 | Turns on unused stock entry particles | none | GPL-2 | Same inputs as Firefly |
| pkmniako/Kopernicus_VertexColorMapEmissive | **partial** | 0/0/0 | Glowing terrain by map [I] | Kopernicus | none in the part we have | Emission must reach our lighting |
| pkmniako/Kopernicus_VertexMitchellNetravaliHeightMap | full | 5/0/0 | Smoother height maps | Kopernicus | MIT | None |
| PogKai/ksp-wingtip-vortex | full | 32/4/0 | Raymarched wing vapour, tip vortices, contrails | none | CC-BY-NC-SA 4.0 (1.2.0 and older MIT) | Moist-air table and distance-bounded march; go to its MIT upstream |
| Polsct/MarsScienceLab | full | 43/0/61 | Curiosity landing system | Waterfall | MIT | Powered-descent dust and plume test |
| Poodmund/PoodsOPMVO | full | 0/0/12 | Clouds and air for OPM | EVE, Scatterer | ARR | Reader test |
| PorktoberRevolution/ReStocked | **partial** | 0/0/0 | Remade stock parts [I] | none | ARR, CC-BY-NC-SA | Very common. Part materials test |
| post-kerbin-mining-corporation/NearFutureSpacecraft | **partial** | 0/0/47 | Capsules and engines [I] | B9PS | none in the part we have | None |
| post-kerbin-mining-corporation/Waterfall | full | 120/13/64 | Mesh and shader plume framework | ModuleManager | CC-BY-NC-SA | Section 1. Read formats, copy nothing (NC) |
| post-kerbin-mining-corporation/WaterfallRestock | full | 0/0/41 | Plumes for ReStock engines | Waterfall, ReStock | MIT (README) | Second bridge target |
| qkuenlin/KSPRaytracing | full | 24/25/1 | Hardware ray tracing | native plugin | MIT | Covered in lighting.md |
| QuantumsHevy/OverkillPlumes | full | 0/0/21 | Exotic plumes | Waterfall | GPL-3 (README) | Stress test of the bridge |
| Quest-in/Big-Blue-Refilled | **partial** | 0/0/2 | Parts [I] | Bluedog | none in the part we have | None |
| R-T-B/Kopernicus-Expansion | **partial** | 0/0/0 | Extra planet features [I] | Kopernicus | none in the part we have | Partly downloaded |
| raidernick/Reflection-Plugin-Continued | full | 3/10/0 | Reflective parts | none | Unlicense | Old; superseded |
| Real-Gecko/LightsOut | **partial** | 0/0/0 | Editor day and night [I] | none | none in the part we have | Partly downloaded |
| RepAuto/YAKEKOGE_AddBurnColor- | full | 0/0/2 | Burn colour by giving parts ablator | stock ModuleAblator | MIT | Char comes from the stock burn colour property |
| rockmeowstar/KSP_ShineFix | **partial** | 0/0/0 | Panel and window reflections | none | GPL-3 | Partly downloaded |
| S4mpsa/ksp-real-windows | full | 17/7/1 | Interiors seen through windows | none | GPL-3 | Extra cameras and stencil: test |
| S4mpsa/ksp-seamless | full | 29/0/4 | Camera moves instead of loading screens | none | GPL-3 | Scene-change hooks: history reset test |
| sarbian/DDSLoader | full | 3/0/1 | Texture loader, now in stock [I] | none | MIT | Obsolete |
| sarbian/SmokeScreen | full | 12/0/1 | Particle plumes with curves and collisions | none | BSD-2 | Section 2. BSD |
| Shamrockinator/Space-X-Suits | full | 0/0/1 | Suit textures | stock suit picker | MIT | None |
| SlimJimDodger/CollisionFX-Updated | full | 8/0/4 | Sparks, dust and light from scraping | none | GPL-2 | Dust colour table by biome |
| SPACEMAN9813/Spaceman-s-Global-Flags | full | 0/0/0 | Flags | Conformal Decals | none found | None |
| SpaceODY/PRVE | full | 0/0/27 | Clouds and air for RSS | EVE, Scatterer, KS3P, TUFX | CC-BY-NC-SA | Reader test |
| Spartwo/SierraWork | full | 0/0/55 | Paint configs and some plumes | TexturesUnlimited, Waterfall | CC-BY-SA (README) | None |
| sswelm/KSP-Interstellar-Extended | **partial** | 181/0/1053 | Far-future engines | SmokeScreen, Waterfall | top file unrecognised, bundled mods vary | Large particle user |
| StollD/KopernicusExpansion-Continued | full | 56/5/0 | Footprints, comet tails, wormholes, procedural planets | Kopernicus | GPL-3 | Comet tail as a volume idea |
| Sushutt/ScaledDecorator | full | 1/0/0 | Loads particles and models into scaled space | none | GPL-3 | Third-party scaled-space content must survive |
| Sushutt/Sushuts-Main-Menu-Mod | full | 2/0/0 | Main menu scene [I] | none | MIT | None |
| Tantares/Resurfaced | full | 38/10/10 | PBR part shaders | Shabby | GPL, version not stated (README) | Check its shaders write the G-buffer |
| tatjam/KSP-EngineLight | full | 5/0/0 | Older engine light [I] | none | none found | Superseded by Relit |
| themaster402/AstronomersVisualPack | full | 0/0/33 | Clouds and air for stock | EVE, Scatterer, TUFX | CC-BY-NC-SA | Very common. Reader test |
| TheWhiteGuardian/KS3P | full | 19/0/0 | Older post stack [I] | none | none found | KS3P nodes are legacy: ignore |
| TheWhiteGuardian/Unofficial_INSTANTIATOR | full | 2/1/0 | Scaled-space prefabs | Kopernicus | none found | None |
| ThreeMACH/RescueSmoke | full | 14/3/4 | Raymarched distress smoke | none | MIT | Capsule-chain smoke with non-uniform steps |
| timduebi/Procedural-Tiled-Heatshields | **partial** | 0/0/14 | Ablative tile decals | own shader | MIT | Entry char test |
| tom300z/4ksp | **partial** | 0/0/0 | UI scaling [I] | none | none in the part we have | Partly downloaded |
| toren-clarkson/Ringworld-Clouds-KSP | full | 4/13/1 | Clouds in a cylinder world | Ringworld, Harmony | MIT | Assumes no sphere: we should skip bodies we cannot model |
| toren-clarkson/Ringworld-Parallax | full | 9/1/1 | Scatters in a cylinder world | Parallax, Ringworld | MIT | Same |
| toren-clarkson/Ringworld-Scattering-KSP | full | 7/8/0 | Water and air in a cylinder world | Ringworld, Harmony | MIT | Same |
| tryingtothinkagain/Control-Forces-Lab | full | 6/0/0 | Torque drawing in the editor | none | MIT | None |
| tsingshitao-nuke/TURD-greenstone-s-configs | full | 0/0/11 | Paint masks | TexturesUnlimited | none found | None |
| tsingshitao-nuke/VABOrganizer-tsingshitao | full | 1/0/169 | Editor sorting, carries many plume configs | VABOrganizer | none found | Counts inflate Waterfall and PLUME totals by one repo |
| UmbraSpaceIndustries/USITools | full | 123/0/10 | Shared parts library | none | ARR | Not graphics |
| UncleMateo/ProjectFelota | full | 0/0/0 | Unclear (no text files) [I] | unknown | none found | Nothing readable |
| Vihaan2012-cmyk/Volumetric-Blackhole-Fx | full | 161/11/7 | Raymarched black holes | Kopernicus | GPL-3 | Covered in air.md |
| VoidCosmo/CollisionFX-ReUpdated | full | 18/0/8 | Collision sparks and dust | none | GPL-2 | Same code line as the other two |
| warnix91/Volumetric-Explosion-FX | full | 79/20/10 | Raymarched explosions, splashes, shadows, debris | none | MIT | MIT. Best code to port, section 5 |
| WazWaz/EnvironmentalVisualEnhancements | **partial** | 20/17/3 | Older EVE fork [I] | none | MIT | Same config format |
| Wylgrif/Losket | full | 28/5/7 | Scorch, soot and dust that stay on craft | none | MIT | Plume cone model by thrust and pressure, soot masks (MIT) |
| xXBuildersXx/LaunchersPack_B5_Textures | **partial** | 0/0/0 | Textures [I] | parts pack | none in the part we have | None |
| Y3mo/PartOverhaulsSETI | full | 0/0/16 | Configs for remade engines | PartOverhauls | CC-BY-NC | None |
| yobeefjerkyYBJ/BetterRCS_KSP | full | 0/0/9 | RCS plumes | Waterfall | none found | RCS bridge test |
| zapSNH/ZTheme | full | 9/0/3 | Dark UI theme | HUDReplacer | GPL-3 | None |
| Zarbon44/Intercolor | **partial** | 0/0/7 | Unclear, configs only [I] | unknown | none in the part we have | Partly downloaded |
| ZZetho/TU_ExtraDockingPorts | full | 0/0/3 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
| ZZetho/TU_MissingHistory | full | 0/0/3 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
| ZZetho/TU_NearFutureAero | full | 0/0/3 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
| ZZetho/TU_NearFutureLaunchVehicles | full | 0/0/3 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
| ZZetho/TU_NearFuturePropulsion | full | 0/0/3 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
| ZZetho/TU_NearFutureSpacecraft | full | 0/0/5 | Paint masks | TexturesUnlimited | CC-BY-NC-SA | None |
