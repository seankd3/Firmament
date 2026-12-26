# Lighting, materials, post, parts: source study

Static source reading, 26 December 2026. Nothing here was measured in the running game.
**Read** = in the file cited. **Inferred** = my conclusion or general Unity knowledge, not proven by the sources.

Path shorthand:

- `D/` = `ksp-mod-updates/mods/Deferred` (1.3.5 source; the test install runs **1.3.3**), `DS/` = `D/shaders/DeferredKSPShaders/Assets/Shaders`
- `RT/` = `vendor/KSPRaytracing`, `RTS/` = `RT/shaders/KSPRaytracingShaders/Assets/Shaders`
- `CS/` = `vendor/CinematicShaders`, `TUFX/` = `ksp-mod-updates/mods/TUFX`, `S/` = `vendor/study`
- Firmament files are `src/` and `shaders/`

## 0. Defects this found in Firmament, in order of value

| # | Defect | Fix |
|---|---|---|
| 1 | Diffuse is energy-conserved twice, the first time in gamma space (1.2) | Undo the stored factor, then linearise |
| 2 | Deferred's SSR still adds specular after our lighting (1.5) | Disable its component on our camera |
| 3 | Depth-only pixels (IVA window masks) get lit with a garbage normal (1.4) | Skip pixels where GBuffer2.rgb is 0 |
| 4 | Local lights are summed in gamma space, then linearised as one number (2.2) | Own lighting pass that accumulates linear |
| 5 | Rays ignore projection jitter, and dither is added before the upscaler (3) | Jittered rays, dither last |
| 6 | IVA is drawn after our tonemap, so it is not exposed or tonemapped (2.4) | Tonemap on the final 3D camera |

## 1. Deferred's G-buffer

### 1.1 Channels

| Target | Contents | Proof |
|---|---|---|
| G0.rgb | Diffuse colour, **gamma encoded and already multiplied by (1 - max specular)** | `S/Tantares__Resurfaced/Source/Shaders/UnityPBSLighting.cginc:163,168` (copy of Unity's file); TU does the same: `S/KSPModStewards__TexturesUnlimited/Unity/Assets/CustomShaders/Surface/TU-Include-Lighting.cginc:41-50,106-115` |
| G0.a | Occlusion. 1 for parts, scenery and terrain. Only `KSP/InternalSpace` writes real values. TUFX's ambient-only AO multiplies into it | `DS/Replaced shaders/ReplacementShader.cginc:51,85`; `TUFX/Source/PostProcessing/PostProcessLayer.cs:563-573` |
| G1.rgb | Specular colour. Scale depends on the source shader (1.3) | `DS/Replaced shaders/LegacyToStandard.cginc:21`, `ReplacementShader.cginc:154` |
| G1.a | Smoothness (1 - perceptual roughness) | `LegacyToStandard.cginc:18-19` |
| G2.rgb | World normal * 0.5 + 0.5. **Internal-space** normal on the IVA camera | `DS/Lighting/Internal-DeferredReflections.shader:81-84` |
| G2.a | Unused by Deferred. Unity writes 1 (inferred) | - |
| G3 / camera target | Emissive map + temperature glow + highlight rim, gamma space. Ambient probe is zeroed out | `DS/Replaced shaders/Emission.cginc:5-22`, `ReplacementShader.cginc:105,111-118` |
| G3.a | 1 for real surfaces, 0 for DepthMask. Only used with HDR off | `DS/Lighting/Internal-DeferredShading.shader:3-7,149` |

### 1.2 The diffuse is conserved twice (highest value finding)

- `shaders/lighting.compute:49` does `alb = ToLin(G0)` and then `alb *= 1 - max(f0)`.
- G0 already carries `(1 - max(spec))`, applied to gamma numbers because KSP is a gamma-space project. `ToLin` then raises that factor to 2.2.

Error, computed from the shader constants:

| Surface | Stored spec | Stored factor | After ToLin | Lost diffuse energy, first factor only |
|---|---|---|---|---|
| Part, default `_SpecColor` 0.5 | 0.159 | 0.841 | 0.68 | about 30% |
| Part, white `_SpecColor` | 0.318 | 0.682 | 0.43 | about 53% |
| Terrain and KSC ground (Unity `Standard`, metallic 0) | 0.221 (Unity gamma dielectric constant, inferred) | 0.779 | 0.58 | about 40% |

**Do:** `alb = ToLin(saturate(G0.rgb / max(1 - max3(G1.rgb), 0.05))) * (1 - max3(f0))`. TU's *legacy* path does not pre-multiply (`TU-Include-Lighting.cginc:187-195`); accept that small error. Expect terrain and parts to brighten, so retune exposure and GI strength afterwards.

### 1.3 Specular colour has two incompatible scales

- Legacy parts write `_SpecColor / PI` (`LegacyToStandard.cginc:21`). A default part becomes f0 0.0175 after `ToLin`, below our 0.02 clamp. A fully white one only reaches 0.08. So **no legacy part can ever look like metal** in our BRDF.
- `(Mapped)` shaders write the raw specular map with no division, and smoothness is a constant `_Shininess` (`ReplacementShader.cginc:151-154`).
- Diffuse-only shaders force shininess 0.5, spec 0.5, and smoothness 0.45 when alpha >= 0.99 (`ReplacementShader.cginc:93-99`).
- Terrain is metallic 0, with smoothness from texture alpha, or 0.1 for old projection shaders (`TerrainReplacementShader.cginc:252-272`).
- TU and Resurfaced write true metal/rough values (`TU-Include-Lighting.cginc:41`, `S/Tantares__Resurfaced/Source/Shaders/Standard.shader:86-97`).

No G-buffer channel says which scale a pixel used. **Do:**

1. Now: treat stencil-1 pixels with neutral grey spec at or below 0.32 as legacy dielectrics. Use f0 0.04, or ramp f0 up only where smoothness is high and albedo is neutral. This is a heuristic (inferred).
2. Later: ship our own replacement part shaders through Shabby. They can write true f0, and a flag in the unused G2.a. Deferred is GPL-3, so forking its replacements is allowed.

### 1.4 Stencil classification, and how to read it from compute

| Value (mask 35) | Meaning | Proof |
|---|---|---|
| 1 | Parts and IVA (`KSP/InternalSpace`) | `D/Readme.md` stencil table; `DS/Replaced shaders/Part shaders/InternalSpace.shader:24-29` |
| 2 | Terrain | `Terrain Shaders/PQSMain.shader:77` |
| 3 | KSC buildings, KSC ground, Parallax scatters | `Scenery Shaders/Diffuse.shader:24` |
| 32 | Parallax grass (its normals point up like the ground's) | `D/Readme.md` stencil table |
| 0 | Anything not converted, plus depth masks | inferred |

Only bits 1, 2 and 32 are free, and Deferred warns later Unity versions may only expose 32 (`D/Readme.md`, "Stencil buffer usage"). We are on Unity 6000.7, so **verify all three values once in game**.

**Reading it.** KSPRaytracing does not bind the stencil to compute. It draws a stencil-tested full-screen triangle into an R8 mask with the camera's own depth-stencil bound: `GetTemporaryRT` R8, `SetRenderTarget(mask, CameraTarget)`, clear colour only, `DrawProcedural` (`RT/KSPRaytracing/RaytracingCamera.cs:779-787`; pass state in `RTS/RayInputs.shader:264-292`). **Do:** four such draws (1, 2, 3, 32, ReadMask 35) into one R8 class texture at the start of `lit`. This needs a small pixel shader in our bundle. Then:

- Terrain and grass: no contact shadow against their own normals, higher roughness floor.
- Parts: legacy f0 fix, roughness curve, window detection.
- GI history: reproject parts with the vessel and terrain with the planet, **per pixel**. Today `src/LocalView.cs` picks one or the other for the whole frame by speed (over 25 m/s).

**Pixels with depth but no surface.** `DepthMask` writes depth in the deferred pass with `ColorMask 0` (`DS/Replaced shaders/DepthMask.shader:4-10`). KSPRaytracing hit the same trap with forward objects: a cleared normal decodes to (-1,-1,-1), which wrongly shadowed the whole VAB. Its test is `dot(G2.rgb, 1) > 0.01` (`RTS/RayInputs.shader:98-113`). Our `Direct`, `Gi` and `Combine` only test depth. **Do:** add that test to all three.

### 1.5 What switching Deferred's reflection pass off breaks

We set `DeferredReflections` to Disabled per camera (`src/LocalView.cs:119`, restored at `:134`).

- That pass is the **only** source of ambient in deferred. The G-buffer shaders zero their probe ambient (`ReplacementShader.cginc:111-118`), and the pass adds probe specular, probe ambient and KSP's flat ambient floor (`Internal-DeferredReflections.shader:99-119`). So nothing double counts there, but any effect waiting on `BeforeReflections` or `AfterReflections` may not run (inferred). EVE's wet surfaces and TUFX's AO use `BeforeReflections` (`RaytracingCamera.cs:554-556`, `TUFX PostProcessLayer.cs:248`).
- **SSR survives and doubles our reflections.** On D3D, Deferred attaches `ScreenSpaceReflections` to `Camera 00` (`D/DeferredKSP/Deferred.cs:84-92`), and the test install has it on (`useScreenSpaceReflections = True` in its cfg). It adds probe + SSR specular with `Blend One One` (`DS/SSR/ScreenSpaceReflections.shader:14-16,111-121`) at `BeforeImageEffectsOpaque` (`ScreenSpaceReflections.cs:88`). That is after our `AfterLighting` pass, and in gamma space.
  **Do:** disable the component while we own the camera, and restore it on exit. KSPRaytracing proves this is clean, because the component adds and removes its buffers per render (`RT/KSPRaytracing/DeferredSSR.cs:5-8,39-55`). Search again after scene loads.
- SSR is also what asks for motion vectors (`ScreenSpaceReflections.cs:543`). Once it is off, set `depthTextureMode |= Depth | MotionVectors` ourselves when needed.
- Deferred re-installs its shaders on every scene load (`Deferred.cs:20-22,179-190`). Set state per frame, and save then restore the *previous* mode. `:134` forces `UseCustom` even if Deferred is absent.
- Safer pattern than Disabled: install our own reflections shader over Deferred's **by name**, check every frame, and hand Deferred's back when off (`RT/KSPRaytracing/DeferredLighting.cs:38-63`).

**Ordering to preserve.** Deferred's PQS fade copies the background at `BeforeGBuffer`, and blends it over stencil-2 pixels at `AfterFinalPass` (`DeferredPQSFade.cs:68-76`, `ApplyPQSFade.shader:10-19`). Our lit result must be back in the camera target, gamma encoded, before `AfterFinalPass`. Today it is.

### 1.6 Stock shaders that are not replaced

Replaced list = the `Shader "..."` lines under `DS/Replaced shaders`. Not covered:

- `KSP/Scenery/Emissive/Lightmapper` and `_Specular`: the VAB and SPH interiors. Forward only, no G-buffer (`RTS/SceneryLightmapper.shader:1-5`, `RT/KSPRaytracing/SceneryLightmapper.cs:6-19`). Lightmapped props also lose their G-buffer pass, because Deferred's bundle strips lightmap variants (`SceneryLightmapper.cs:12-13`).
- `KSP/Alpha/Translucent` and `Translucent Specular`: replaced, but still transparent forward (`Part shaders/Alpha.shader:18-28`). Same for `Translucent Additive` (not replaced).
- Decals (`KSP/Scenery/Decal/Blended`, `Multiply`): kept, with Blended moved to queue 2700 to stop VAB fake AO showing through clouds (`Deferred.cs:220-224`).
- Kerbal visors: Unity `Standard (Specular setup)`, transparent (`DeferredLighting.cs:72-76`).
- `KSP/Scenery/Flag`, `Diffuse Detail`, `Alpha/Cutoff Bumped`, legacy Unity diffuse: used by KSC objects (`S/coldrifting__NightShift/NightShift/Data/ShaderInfo.cs`), absent from Deferred's list.
- Editors only: fairings use dissolve or dither instead of alpha (`BumpedSpecularCutoff.shader:1-5`).

Forward opaque objects are drawn **after** our `AfterLighting` pass with Unity lighting. They see the 0.004 sun colour we set, so they go nearly black, propped up only by flat ambient (inferred). **Do:** run Deferred's debug view (Ctrl+Alt+D) at the KSC. Whatever ignores the debug mode is forward. Convert those shaders rather than hacking ambient (`LocalView.cs:120-121`).

## 2. Lights, shadows, probes, cameras

### 2.1 Sun and shadow mask

- Correct hook: `LightEvent.AfterScreenspaceMask` (`RT/KSPRaytracing/ShadowMaskInjector.cs:6-19`). Our `shadowCopy` uses it too.
- Order matters. EVE multiplies cloud shadows and eclipses into the mask there, adding its buffers each frame in `OnPreCull`; Scatterer caustics take the minimum (`ShadowMaskInjector.cs:11-14`). KSPRaytracing must be **first**. We only read, so we must be **last** if those mods are present.
- Compare buffers **by name**. `GetCommandBuffers` returns new wrappers, and comparing references re-added one every frame, giving "thousands of full screen blits" (`ShadowMaskInjector.cs:113-115`).
- The buffer runs for *every* camera that uses the light. Gate it with a global set in `OnPreRender` and cleared after (`:15-16,44-51`). Ours blits for probe and IVA renders too.
- No shadows on the light = no mask, and the event never fires (`:105-110`). Our cleared-white fallback then means "fully lit". Fine for sunlight, wrong if another mod disables shadows inside an interior.
- Deferred removes Unity's shadow distance fade so cloud shadows reach the horizon (`Internal-DeferredShading.shader:57-60`). A forward pass needs the same via `unity_ShadowFadeCenterAndType` (`RaytracingCamera.cs:523-526`).
- Coarse part meshes show facet-shaped shadows at the terminator. KSPRaytracing lifts the ray origin only where the *flat* normal turns from the sun and the normal mismatch is small (`RTS/RayInputs.shader:115-142`, 0.05 m lift at `RaytracingCamera.cs:464`). **Do:** use the same test in `Contact()`; its fixed `z * 0.0012` offset will show facets on rounded tanks.

### 2.2 Local lights

Unity still draws every spot and point light through Deferred's pass into a gamma-space target. We read emission + all lights as one sum and apply `pow 2.2`. Two overlapping 0.5 lights should give twice one light in linear, but we get 4.6 times.

**Do (design, inferred but built from proven parts):**

1. At `BeforeLighting`, convert the camera target (emission) to linear.
2. Install our own `DeferredShading` shader with KSPRaytracing's slot pattern (`DeferredLighting.cs:38-63`). Output linear GGX for point and spot lights, zero for the sun. Unity keeps doing light volumes, cookies and spot shadows.
3. At `AfterLighting`, read the target as linear, add our sun, GI and sky, and write gamma back before `AfterFinalPass`.

The custom shader's zero for the sun also removes the need for the 0.004 colour hack, so forward objects get a real sun again. Only do this on our camera: gate by a global, and behave exactly like Deferred's shader elsewhere.

For off-screen lights in GI: refresh the light list once a second, sort by distance minus range, cap at 128, and sort baked-only editor lights last (`RT/KSPRaytracing/GILights.cs:15-19,50-53,92-106`).

`QualitySettings.pixelLightCount` is raised to at least 64 by Deferred (`Deferred.cs:29`).

### 2.3 Ambient and reflection probe

- Setting `RenderSettings.ambientLight` is global. It leaks into the scaled, IVA and editor cameras. PlanetShine multiplies and adds to it in `LateUpdate` (`S/PapaJoesSoup__ksp-planetshine/PlanetShine/PlanetShine.cs:286-296,321`), and MinimumAmbientLighting sets it too. **Do:** save it before our camera and restore it in `OnPostRender`.
- KSP's own "Ambient Light Boost" slider should still work. KSPRaytracing adds `AMBIENTLIGHT_BOOSTFACTOR * 0.2` to its misses (`RaytracingCamera.cs:137-140`). We ignore it, using a fixed 0.0012 floor.
- Deferred caps the stock probe at 256 px faces and refresh mode 1 for cost (`Deferred.cs:128-151`, `KSCReflectionProbe.cs:51-54`), and forces its box to 1,000,000 m every frame (`Deferred.cs:155-168`). It also adds a KSC probe refreshed every frame, one face at a time (`KSCReflectionProbe.cs:16-18`).
- With our octahedral sky, no opaque surface uses that probe. Only forward glass, visors and IVA do. **Do:** render our sky into a cubemap as well, feed those, and turn probe refresh down. Measure the saving. Use a real probe-style convolution: Deferred dropped KSP's editor cubemaps because their convolution made materials look "way glossier" (`EditorLighting.cs:110-112`).
- Stock probes do not see scaled space, so they have no sky without Scatterer (`RT/KSPRaytracing/SkyCapture.cs:6-11`). Our analytic sky is better there.
- Ground colour in our sky map is one constant per body (`BodyModel.Ground`). PlanetShine's hand-picked bounce colours (`S/PapaJoesSoup__ksp-planetshine/Config/CelestialBodies.cfg`) are a sanity check, but we already bind the planet's scaled texture. **Do:** sample a low mip of that texture below the vessel, so Kerbin's sea and desert bounce differently and modded planets need no table. Add nearby bodies too: planetshine on a Mun orbit comes from Kerbin as well as the Mun, and we only model `currentMainBody`.

### 2.4 Cameras

| Scene | Cameras | Notes |
|---|---|---|
| Flight, KSC | `GalaxyCamera` (-4), `Camera ScaledSpace` (-3), `Camera 01` (-1), `Camera 00` (0) | D3D merges 01 into 00 (`RenderingUtils.cs:49-56`). Depths from `S/KerballOne__EditorRealSkyview/ERSV_Capture.cs:50-57` |
| IVA | `InternalCamera` after `Camera 00` | Deferred switches it on only in `OnCameraChange` (`Deferred.cs:229-255`) |
| VAB, SPH | `sceneryCam` (forward, layer 15) then `Main Camera` (deferred) | `RT/KSPRaytracing/SceneryLightmapper.cs:6-12` |
| Map, tracking station | `Camera ScaledSpace` is the last 3D camera | `RT/KSPRaytracing/FsrUpscaler.cs:203-210` |
| UI | `UIMainCamera` after all 3D | `FsrUpscaler.cs:133` |
| Main menu | Not established from these sources | TUFX uses `Camera.main` |

Layers: 0 parts, 9 atmosphere, 10 scaled, 15 local scenery, 16 kerbals, 17 EVA/editor, 20 internal space, 23 scaled sun (`S/raidernick__Reflection-Plugin-Continued/ReflectiveScript.cs:89-122`; EVA on 17 from `RT/GameData/KSPRaytracing/KSPRaytracing.cfg` `layerMask`).

**IVA**
- It renders in its own space. Rotate normals with `vessel.localToWorld * InternalSpace.localToWorld` (`IVALightingRotation.cs:9-16`). KSPRaytracing uses a per-interior map instead (`RaytracingCamera.cs:420-428`), which is right when the kerbal's part is not the root.
- Its sun is a different light: pick the brightest directional light matching the camera's culling mask, but take the *direction* from the world sun (`RaytracingCamera.cs:623-644`).
- Interiors glow from baked lightmaps through emission. KSPRaytracing keeps 25% of that when its GI is on, because full strength outshines real bounce light (`RaytracingCamera.cs:142-144`, `IVALightmap.cs:6-10,27-48`). Restore the originals: the materials may be shared with prefabs.
- **Tonemapping:** our `post` runs on `Camera 00`, so the cockpit is drawn afterwards with no exposure or AgX. TUFX learned the same: effects belong on the *final* camera, TAA only on the primary one (`TUFX/Source/TexturesUnlimitedFXLoader.cs:515-525,560-566`). **Do:** move bloom, exposure and AgX to whichever 3D camera is last (InternalCamera in IVA, ScaledSpace in map).
- Skip shading behind the cockpit: reuse last frame's IVA coverage eroded by 6 px (`RaytracingCamera.cs:165-177`, `RayInputs.shader:184-201`).

**Editors**
- Deferred fixes lights by object name and moves VAB props to layer 16 (`EditorLighting.cs:45-104`). NightShift lists the light paths per facility level (`S/coldrifting__NightShift/NightShift/Managers/LightManager.cs:40-72`).
- To light the building itself, `Main Camera` must also draw layer 15, and the Lightmapper shader needs a deferred stand-in (`SceneryLightmapper.cs:9-14,54-56`). First step for us: only tonemap, AO and part shading on `Main Camera`, with the building left alone.
- Deferred SMAA runs in editors (`EditorLighting.cs:143-161`).

**Render-thread trap.** KSPRaytracing sets per-camera values *inside* the command buffer. Values set on a material were read later on the render thread, by then holding the next frame's camera, which showed as a shadow flicker (`RaytracingCamera.cs:745-747`). We set `_RayO`, `_Reproj` etc. on the shared ComputeShader object. With one camera that may be safe; with IVA or editor views added, the last writer may win (inferred). **Do:** move them to `cmd.SetCompute*Param`.

### 2.5 How KSPRaytracing injects its lighting

1. A command buffer at `BeforeReflections` makes shadow, GI and reflection textures (`RaytracingCamera.cs:541-552`), kept last at that event so EVE's puddles are already in the G-buffer (`:554-568`).
2. Shadows go through the sun's mask (2.1).
3. GI and reflections go through its replacement reflections pass, gated by per-camera globals cleared at `AfterReflections` (`RTS/DeferredReflections.shader:143-157`, `RaytracingCamera.cs:516-519,854-863`).
4. GGX and EON diffuse go through its replacement lighting pass (`RTS/DeferredShading.shader:69-98`).

Material details worth taking (MIT, so reusable with notice):

- **Roughness curve:** perceptual roughness ^ 1.8 for parts, ^ 1.0 for ground. Reason given: Deferred's conversion leaves most parts too rough, but the Mun was too shiny with the parts' curve (`RaytracingCamera.cs:80-84`, `SmoothnessRemap.cginc:25-52`). **Do:** adopt as tunables, once we have the class mask.
- **Painted windows:** smoothness > 0.8 and albedo luminance < 0.15 becomes a mirror, tested before the curve (`SmoothnessRemap.cginc:10-13,30-36`, `RaytracingCamera.cs:75-79`). About six shader lines.
- **Specular AA:** widen alpha² by `min(2 * variance, 0.04)` from normal derivatives (`DeferredShading.shader:55-67`). Compute has no derivatives, so difference neighbouring G2 texels. Needed if we lower roughness.
- **EON diffuse** instead of our Burley term (`EonDiffuse.cginc:12-52`). Low priority.
- **Emission** = `_EmissiveColor.rgb * _EmissiveColor.a * map`. Ignoring alpha lights up reactors that should be dark (`NativeScene.cs:324-330`).
- Screen-space tracing before hardware rays was **slower** ("the rays it settles are the cheap ones", `RaytracingCamera.cs:201`).

**Compatibility list** (`RT/README.md`, "Mods"): tested together with Deferred, Scatterer, EVE Redux with volumetric clouds, Parallax Continued, TUFX, Kopernicus, ReStock, TexturesUnlimited, Waterfall, Firefly, Conformal Decals, Distant Object, Singularity, Shabby, Kerbal Konstructs and OPM. Special handling exists for Scatterer (ocean, TAA), EVE (jitter, puddles), TUFX (its AA off), TU (its 8-bit editor probe skipped).

## 3. Anti-aliasing and upscaling

### 3.1 Retooled already has all of it. Do not write our own TAA.

From the shipped localisation file and type names in `instances/retooled`. This was metadata only: I did not decompile method bodies or run it.

- Choices: `Off, FXAA, SMAA, TAA, XeSS, DLSS 4, DLSS 4.5, FSR`, plus a render-scale slider that also supersamples (`GameData/Retooled/Localization/en-us/dictionary.cfg`, `#LOC_Retooled_AntiAliasingModes`, `#LOC_Retooled_SupersamplingTip`). The game itself warns to turn off Scatterer and TUFX AA.
- Types: `KSP.Retooled.Rendering.AntiAliasing` with static `StackImage`, `StackJitter`, `FiltersStack`, `RegisterProvider(string, AntiAliasingProvider)`. `KSP.Retooled.Rendering.AA.AntiAliasingProvider` has `RecordAA`, `Jitter`, `RenderSize`, `OutputSize`.
- `StackTarget` redirects the **whole camera stack** into one image. `TemporalInputs` composes motion and depth across cameras (`RecordComposite`, `DepthScales`, `MarksStationary`), which is exactly the scaled/local/IVA problem other mods struggle with (interpretation inferred from names).
- The test install has `ANTI_ALIASING_MODE = 0`, so none of our shots exercise this.

**Do:** make Firmament a good input to it:

1. **Jitter our rays.** We build them from `nonJitteredProjectionMatrix` (`LocalView.cs:62`) while the G-buffer is jittered. EVE had the same mismatch: unjittered clouds among jittered pixels shake when the upscaler un-jitters (`FsrUpscaler.cs:471-476`). Use the jittered matrix, including `m02/m12`, for position and ray setup. Keep the clean one for reprojection.
2. **Dither last.** The +-0.5/255 noise in `composite.compute:63` runs before the upscaler. Skip it when `AntiAliasing.Enabled`.
3. **Motion for clouds, sky and sea.** Unity's vectors are wrong there: for the sea they describe the sea floor. KSPRaytracing rebuilds them, using depth reprojection for the ocean surface and camera rotation only for sky (`RTS/FsrInputs.shader:86-108`). Check whether Retooled lets us write into `TemporalInputs.Motion`.
4. **Sizes** come from the camera (`pixelWidth`), never `Screen.width`. We already do this. History textures must reset when size changes.
5. Tonemapping before the upscaler is acceptable. KSPRaytracing feeds FSR a clamped, display-referred gamma image (`FsrInputs.shader:135-141`).

### 3.2 What KSP cameras need, if we ever do it ourselves

- Jitter from the camera's own `OnPreCull`, added after other components. TUFX's stack resets the projection in its `OnPreCull` (`FsrUpscaler.cs:567-582`).
- Unity's motion vectors are current minus previous, in UV (`FsrUpscaler.cs:432-436`).
- Skip Halton index 0; it destabilises Unity's shadow maps (`TUFX/.../TemporalAntialiasing.cs:105-110`). Eight samples, or 8 * ratio² when upscaling (`FsrUpscaler.cs:427-430`).
- Set `useJitteredProjectionMatrixForTransparentRendering = false` for in-camera TAA (`TemporalAntialiasing.cs:153`). A whole-image upscaler wants the opposite (inferred).
- Never run TAA per camera. Cameras share no motion data, so it smears (`TexturesUnlimitedFXLoader.cs:515-517`).
- Floating origin: reset history only for shifts over 100 m. Above about 750 m/s KSP shifts every physics frame, and resetting each time leaves the image aliased (`FsrUpscaler.cs:91-102`).
- Restore a camera's custom projection, but ignore `m02/m12` when testing for one, or the view drifts (`FsrUpscaler.cs:510-521`).
- Upscaled textures need a mip bias of `log2(render/display) - 1`, applied per texture in the built-in pipeline (`FsrUpscaler.cs:354-397`). Retooled has `UpscaleMipBias` for this.

## 4. Part materials

**Recolouring.** TU blends up to three user colours by an RGB mask, and keeps paint detail as `(luminance - norm) * userColour` (`TU-Include-Functions.cginc:61-85`). It writes a normal G-buffer and stencil 1 (`TU-Metallic.shader:64-69`), so it needs nothing from us except the 1.2 fix. Its subsurface term uses `_LightColor0` in the G-buffer pass (`TU-Include-Lighting.cginc:54-59`). Deferred fills that from the sun's colour at `BeforeGBuffer` (`ForwardRenderingCompatibility.cs:91-99`). **We set that colour to 0.004, so TU's subsurface goes black.** The 2.2 redesign fixes it. LazyPainter is only a UI for TU.

**Resurfaced** needs no work: stencil 1 and standard metal/rough (`Standard.shader:28-33`).

**Windows and glass**
- Detection by material: `_MetallicGlossMap.a`, `_SpecGlossMap.a`, `_SpecMap` luminance, or `_MainTex.a` for legacy specular. It reads back a 64 x 64 copy once per texture, and trusts it only if a modest share is glossy and the range is at least 0.3 (`S/S4mpsa__ksp-real-windows/src/MaterialGlass.cs:7-24,140-172`). Emissive maps outline windows best (`:3-5`). Name lists for glass, not-glass and lamps are at `:77-105`.
- Transparent glass: queue > 2500 with the known translucent shaders, or a name containing glass/window/canopy/visor, excluding additive, flags and decals (`NativeScene.cs:435-455`). Mirror reflectance 0.1 for glass, 0.02 for water (`RaytracingCamera.cs:64,69`).
- Forward glass gets no sky from us. **Do:** after the forward pass, add our environment map times Schlick for those renderers. That is much cheaper than tracing, and it fixes visors and canopies.
- RealWindows costs about 10 to 15% FPS by its own README. Coexist: it composites at `AfterForwardOpaque` and `AfterForwardAlpha` by default, and it clears depth in cut-outs so skies show through (`RW_Composite.shader:46-52`). Our `air` pass must keep reading live depth.
- It also binds the camera target first in its buffer, because CinematicShaders' native GTAO leaves another target bound (`PortalPipeline.cs:227-233`). **Do the same** in ours.

**Decals.** G-buffer decals work with compute lighting for free. Losket blends G0.rgb, keeps occlusion, multiplies G1 down under soot, and leaves the normal and emission alone, at `Geometry+100` (`S/Wylgrif__Losket/.../LosketBurnOverlayDeferred.shader:108-131`). Use this for our own scorch and dust. Soot lowers G1 without rescaling G0, so the 1.2 fix will be slightly off under decals. Conformal Decals redraws the part mesh at queue 2100 to 2400 (`S/S4mpsa__ksp-real-windows/src/DecalStandIns.cs:3-8`); versions from 0.3.0 write the G-buffer (`D/Readme.md`). Its own source was not available.

**Engine light.** EngineLightRelit: one point light per engine at the averaged thrust transform; intensity is a quadratic of max thrust; range is capped at 12 m because larger values lit the ground from orbit; colour (1, 0.88, 0.68); ignores ElectricCharge/Xenon engines; fades at 0.8 per step on throttle cut; the scaled layer is masked out (`S/linuxgurugamer__EngineLightRelit/EngineLightRelit/EngineLightEffect.cs:111-137,240-247,266-276`, and `FixedUpdate` for fade and mask). **Do:** drive it from throttle in our own light list, as a capsule along the plume with inverse-square falloff instead of a 12 m point, so pads light up at night. Clamp by terrain distance, not range.

**Heat glow** (`_TemperatureColor`) and the highlight rim share the emission buffer (`Emission.cginc:20-23`). They cannot be told apart from the G-buffer. Highlight rims will bloom and be metered by auto-exposure. Meter from the sun, sky and albedo, or clamp emission in the meter.

## 5. Performance and memory

Numbers are the authors' claims, not measured here.

| Trick | Number | Source |
|---|---|---|
| Trace GI and reflections at quarter pixel count, plus checkerboard | Default in RT | `RaytracingCamera.cs:155-162` |
| Multi-draw indirect, 25,000 draws on D3D11 | 0.41 ms vs 15 to 24 ms CPU (RTX 3080) | `S/KSP1Retooled__com.saivs.plugin.mdi/README.md` |
| Time-box scene scans across frames | 1 ms per frame | `NativeScene.cs:385,1064-1076` |
| Cap the stock probe | 256 px, refresh mode 1 | `Deferred.cs:134-146` |
| Cache static cabin, redraw crew only | Half the cost of stock "Show Interiors" | `S/S4mpsa__ksp-real-windows/README.md` |
| Temperature gauges, about 500 parts | 0.6% to 0.04% of frame | `S/KSPModdingLibs__KSPCommunityFixes/KSPCommunityFixes/Performance/PartSystemsFastUpdate.cs:33` |
| Multithreaded asset loading | 20 to 40% faster | KSPCF `README.md`, FastLoader |

- **MDI is already in the game** (`Saivs.MDI.Runtime.dll`, `GfxPluginMDI.dll`), useful for our own grass or rocks. On D3D11 it needs NvAPI (NVIDIA); other cards get a slow loop.
- KSPCommunityFixes also ships inside Retooled (1.41.1 in `KSP.log`). Do not re-patch what it covers.
- XeGTAO tricks: shift blue noise by 31 per frame over 256 px (31 is coprime with 256), sample a depth pyramid, and stretch occluder depth by 1.5 for thin parts (`CS/NativePlugin/shaders/GTAO.hlsl:43-60,235-237`). Our bitmask GI reads full-res depth at up to 22% of the screen away. **A depth pyramid is the obvious speed-up there.** Interleaved gradient noise without a spatial offset is our weaker choice.
- Texture memory: Retooled streams textures (`TEXTURE_STREAMING = True`, budget 0.8 in `settings.cfg`). Hold references, not copies, of planet maps, and expect mips to change under us.
- Load large textures with KSPTextureLoader (MIT; bundles, BC7, async, works on Unity 6.7 since 1.0.39). KSPCF adds BC4, BC5, BC6H and BC7 DDS support (`README.md`, BetterDDSSupport). Use BC6H for baked skies and BC5 for normals.
- Never call `UpdateExternalTexture` repeatedly: each call leaks one shader view (`S/Phantomical__KSPTextureLoader/notes/native-texture-ownership.md`, last section; analysed on Unity 2019.4).
- Our own waste: the environment map is re-rendered every frame at 128 x 128 with clouds, though it changes slowly. Update a quarter per frame and measure. `GI` runs at the cloud scale; give it its own setting.
- Retooled has HDR output (`HDR_OUTPUT_ENABLED`, off). Our AgX clamps to 0..1, so HDR displays would get SDR. Later work.

## 6. Post-processing coexistence

- TUFX adds a `PostProcessLayer` to every 3D camera and works at `BeforeImageEffects`, the same event as ours (`PostProcessLayer.cs:248-251`). With both on, the image is tonemapped twice. **Do:** detect the type and either skip our `post` or disable its layer. KSPRaytracing finds it by reflection (`FsrUpscaler.cs:670-694`).
- TUFX's deferred fog covered the VAB; Deferred zeroes fog density to stop it (`EditorLighting.cs:36-37`).
- MSAA must be 0 with HDR bloom, or the image strobes (`TexturesUnlimitedFXLoader.cs:534-538`, `CHANGELOG.md` 1.1.0).
- Set `allowHDR` on `GalaxyCamera` too (`:542-546`). We do.
- Skybox dimming: the stock glare fade is a private field, `GalaxyCubeControl.glareFade` (`CS/Shaders/Starfield/StarfieldCompositor.cs:147-172`). DistantObject dims the sky by bright bodies in view through `maxGalaxyColor` (`S/MOARdV__DistantObject/Source-Code/DarkenSky.cs:58-87`). Our auto-exposure should replace both. With DistantObject installed the stars would be dimmed twice.
- KS3P is Unity's older v1 post stack for KSP. TUFX supersedes it; nothing worth taking.

## 7. Licences

"Reuse" means code may go into GPL-3 Firmament, keeping notices. General reading, not legal advice.

| Repo | Licence file says | Reuse in GPL-3? |
|---|---|---|
| Deferred | GPL-3 (`License.md`) | Yes |
| TexturesUnlimited, Shabby, ksp-real-windows, ksp-seamless, Module-Light-Bulb, TrackingStationAmbientlight, HUDReplacer | GPL-3 | Yes |
| ShineFix | GPL-3, but no source in the repo | Nothing to reuse |
| TUFX own code | GPL-3 or later | Yes |
| TUFX `Source/PostProcessing` | Unity Companion License (`LICENSE.txt`) | **No, ideas only.** Unity's 2.0.0-b4 release is MIT (`instances/retooled/Licenses/PostProcessingStack.txt`) |
| KSPRaytracing own code | MIT | Yes |
| NRD (KSPRaytracing dependency) | NVIDIA RTX SDKs licence | **No** |
| FidelityFX, NVRHI, NRI, Unity built-in shaders | MIT per `RT/Licenses/README.md` | Yes |
| CinematicShaders code | MIT | Yes |
| CinematicShaders star catalogues and font | CC BY-SA 4.0 | As separate data with credit |
| TextureReplacer, TextureReplacerReplaced code | MIT (skins CC BY 4.0) | Yes |
| KSPTextureLoader, MDI plugin, Losket, NightShift, Window, unBlur, EngineLightRelit, EditorRealSkyview, Shaddy, ROHeatshields code | MIT | Yes |
| KSPCommunityFixes | MIT (README; no licence file in our copy) | Yes |
| ksp-planetshine | Apache-2.0 | Yes, GPL-3 only, keep notices |
| MinimumAmbientLightingUpdated | BSD 3-clause | Yes |
| Reflection-Plugin | Unlicense | Yes |
| LazyPainter | CC BY-SA 4.0 | One-way to GPL-3 is allowed by Creative Commons, but treat as ideas |
| Resurfaced | "GPL", no version, no licence file | Ideas only until clarified |
| DistantObject /L | SKL 1.0 or GPL-2.0 (no "or later" seen); older versions CC BY 4.0 | Ideas only |
| MOARdV DistantObject, tatjam KSP-EngineLight, KS3P | None found in our copy | **Ideas only** |
| KSP Retooled | Not checked | Call public types; copy nothing |

## 8. Not read

- **Empty at the end:** Conformal Decals (all three folders: `conformal-decals` (a broken git clone only), `drewcassidy__KSP-Conformal-Decals`, `cineboxandrew__ConformalDecals`), LightsOut, `KSPModStewards__Shabby` (the KSPModdingLibs copy was read), `tom300z__4ksp`.
- **Never appeared:** AdvancedTextures, Procedural-Tiled-Heatshields.
- **No code to read:** ShineFix (docs only).
- **Skimmed or licence only:** LazyPainter, HUDReplacer, ROHeatshields, Module-Light-Bulb, tatjam EngineLight, KS3P, TextureReplacerReplaced, 4ksp_Expanded, SimpleNV, SimpleRepaint, Shaddy, ksp-seamless, DistantObject /L, all TURD/TU config packs, part and texture packs.
- **Partly read:** KSPRaytracing's native plugin and HLSL, its glass path, TUFX effect shaders, CinematicShaders beyond GTAO and the star compositor, RealWindows beyond its pipeline header and glass detection, Losket beyond its deferred decal.
- **Not checked in game:** every claim above, including the Retooled AA behaviour and stencil bits on Unity 6000.7.
- Repos that arrived after about 15:10 were not looked at.
