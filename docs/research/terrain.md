# Terrain, scatters and planet surfaces: findings for Firmament

Read-only source study. Nothing here was run in game. Every claim carries a file and line, or is marked **[I]** for inferred or **[A]** for arithmetic from cited values. One thing was actually executed: the shader-blob round trip in section 3.

Path shorthands, all under `vendor/`:

- `PX` = `Parallax-Continued`, `PXm` = `PX/Mod Source/Parallax`, `PXs` = `PX/Assets/Shaders`
- `S` = `study`, `BP` = `S/Phantomical__BurstPQS/src/BurstPQS`, `KOP` = `S/Kopernicus__Kopernicus/src/Kopernicus`
- `D` = `S/LGhassen__Deferred`, `DS` = `D/shaders/DeferredKSPShaders/Assets/Shaders`, `DT` = `DS/Replaced shaders/Terrain Shaders`
- `RT` = `KSPRaytracing/KSPRaytracing`, `CF` = `S/KSPModdingLibs__KSPCommunityFixes/KSPCommunityFixes`

Parallax is All Rights Reserved. Its sections describe behaviour and ideas only. No code, config or asset from it may enter our repo.

## 0. Do these first: likely bugs in what we ship now

| # | Problem | Fix |
|---|---|---|
| 1 | Hiding the sea can leave land quads invisible | Mask the camera, not the quads (1.6) |
| 2 | Planet map is read once, and Kopernicus loads and unloads it | Re-read every frame (4.1) |
| 3 | With Parallax, `_MainTex` is a white dummy or missing | Read `_ColorMap`, `_BumpMap`, `_HeightMap` (4.2) |
| 4 | Sea mask is the colour map's alpha, which is gloss | Use real height (4.3) |
| 5 | The PQS fade blends to the stock planet, not ours | Do the fade ourselves (1.5) |

## 1. How the terrain behaves

### 1.1 The mesh is coarse: detail has to come from us

- A quad has 15 x 15 vertices, 14 x 14 cells, 392 triangles. Corners are 0, 14, 210, 224 (`PXm/PQS Mods/ScatterSystemQuadData.cs:216-219`; grid use in `PXs/Scatters/TerrainScatters.compute:85-105`).
- Quad width is about `(2 pi R / 4) / 2^level` (`PXm/PQS Mods/TerrainShaderQuadData.cs:75`). It is approximate, because the cube-to-sphere mapping squeezes quads near cube corners.
- [A] Mun with Parallax's `maxLevel = 10` (`PX/Assets/Parallax_StockTerrainTextures/_Configs/IncreaseSubdivisionCount.cfg`, Mun block): 200 km radius gives 307 m quads and 22 m between vertices.
- `maxLevel` depends on the player's terrain preset per sphere (`PQSCache.PresetList.GetPreset(name)`, `S/CharonSSS__AdvancedPQSTools/Source/Harmony/StockPQS.cs:45-55`). `KOP/Patches/GameSettings_WriteCfg.cs:34-46` writes one preset with Kerbin 8 and Mun 7.

**Do.** Never assume a level. Read `pqs.maxLevel`. Any look below about 20 m must come from our own detail maps.

### 1.2 Events, and which one is safe

| Need | Hook | Trap |
|---|---|---|
| Quad geometry exists | `PQSMod.OnQuadBuilt(PQ)` | Normals are not final |
| Normals final | `PQSMod.OnQuadUpdateNormals(PQ)` | Fires again whenever a neighbour changes level |
| Per-vertex map UV, scatter permission | `PQSMod.OnVertexBuild(VertexBuildData)`: `vertIndex, u, v, allowScatter` | One quad at a time |
| Quad going away | `PQSMod.OnQuadDestroy(PQ)` | The object goes back to a pool |
| Quad shown or hidden | `PQ.onVisible`, `PQ.onInvisible` | Fires for LOD parents too |
| Before a sphere builds | Patch `PQS.UpdateQuadsInit` | No stock event fires between body change and build |

Evidence: `PXm/PQS Mods/ParallaxPQSMod.cs:62-109`; `PXm/Harmony Patches/QuadVisibilityPatch.cs:27-85`; `PXm/EventHandler.cs:28-29`; `PXm/Harmony Patches/PQSStartPatch.cs:6-12`.

- **Do not read normals at build time.** Parallax waits for `quad.isQueuedForNormalUpdate` to clear before it copies a mesh (`TerrainShaderQuadData.cs:111-114`). Its changelog blames early use for visible seams (`PX/Changelog:112`).
- BurstPQS finishes builds later in the frame, then calls `QueueForNormalUpdate` (`BP/BatchPQS.cs:625-645`). `quad.mesh` can be empty for a while (`BP/BatchPQS.cs:684-691`).
- BurstPQS also subdivides around the camera and every loaded vessel, not only the active one (`BP/BatchPQS.cs:878-931`). Do not assume detail is centred on the craft.
- Quads near the vessel may not use `quad.mesh` for drawing. Parallax gives the mesh filter a separate mesh, because PQS keeps writing to `quad.mesh` and the collider shares it (`TerrainShaderQuadData.cs:123-138`).

**Do.** Work from the G-buffer for shading and touch no quads. If we later need quad data (scatters), subscribe through one `PQSMod` with a very high `order`, build on the normals event, and key everything by `PQ` plus a generation number.

### 1.3 Precision

- Planet-sized floats step by 0.06 m at 600 km and 0.5 m at 6,000 km [A]. Parallax's altitude is `length(worldPos - origin) - radius` in float (`PXs/Terrain/ParallaxUtils.cginc:159`), so its blends step by that amount.
- The PQS transform's own world position is rounded at planet scale. BurstPQS starts from `body.position` and `body.rotation` (doubles) instead (`BP/BatchPQS.cs:120-137`), after checking they agree with the transform (`:145-158`). At the Space Center prefer the transform (`air.md` 1.3). BurstPQS also ignores `lossyScale`, whose rounding alone is metres (`:160-162`).
- `quad.PrecisePosition` is a double position, but stock updates it only for quads in `LocalSpacePQStorage`, which are max-level quads (`BP/BatchPQS.cs:202-210`, `:279-281`, `:467-468`).
- Seamless found `PQS.GetRelativePosition` uses a cached rotation and read terrain 1,030 m wrong at the Space Center. It uses `body.TerrainAltitude(lat, lon, true)` (`S/S4mpsa__ksp-seamless/src/TerrainFloor.cs:26-29`).
- Stock leaves gaps of a few centimetres along cube-face edges (`BP/Patches/PQ_Patch.cs:14-17`). A depth-based effect will see them as cracks.

**Texture coordinates.** The stock answer to the floating origin is `FloatingOrigin.TerrainShaderOffset`, a running total of shifts (`CF/Performance/FloatingOriginPerf.cs:261`). Parallax casts it to float every frame (`PXm/RuntimeOperations.cs:146`), then adds it to world position and multiplies by tiling (`PXs/Includes/BiplanarFunctions.cginc:78-79`). As the total grows, precision falls [I].

**Do.** Do not use that offset. We already know the camera in the body frame as doubles (`src/LocalView.cs`, `camBody`). For each tile size `T`:

1. On the CPU, compute `offset = camBody - floor(camBody / T) * T` in double, and pass it as a float3.
2. In the shader, rotate the camera-relative hit by `_ToBody`, add `offset`, divide by `T`.

This is exact to under a millimetre near the camera, does not drift, and stays fixed to the planet when the frame rotates [I]. Tile sizes must be fixed. If levels double, use powers of two of one base so every level wraps cleanly.

### 1.4 What stock and Deferred terrain shading already gives us

- Per-vertex inputs: colour in `v.color.rgb`; 0 to 1 relative altitude in `v.color.a` (from `PQSMod_AltitudeAlpha`); slope as a dot product in `texcoord1.y` (from `UVPlanetRelativePosition`); atlas indices and strengths packed in `texcoord2` and unsafe to interpolate before unpacking (`DT/TerrainReplacementShader.cginc:53-70`).
- Stock zoom: two tiling levels chosen by log distance and blended (`:114-157`).
- Albedo in the G-buffer is already vertex colour times texture, about 80% strength (`:250-253`). Smoothness is texture alpha, or 0.1 for old shaders (`:256-263`). Occlusion is always 1 and metallic 0 (`:273-274`).
- Deferred's older projection shaders write no normal map at all (`:267-268`).

**Do.** Treat G-buffer albedo as the authority on colour. Our detail must be a high-pass that averages to 1, or bodies change hue. Put cavity occlusion into our own value, since the terrain channel carries none.

### 1.5 The fade to scaled space

- `ScaledSpaceFader` works from `pqsController.visibleAltitude`: below `fadeStart` the scaled planet's renderer is off, above `fadeEnd` opacity is 1, linear between (`KOP/Components/SharedScaledSpaceFader.cs:47-70`). The scaled material's property is `_Opacity` (`KOP/Configuration/ScaledVersionLoader.cs:279-281`).
- Terrain uses the opposite value, `surfaceMaterial._PlanetOpacity`. Deferred reads it and blends a pre-G-buffer copy of the picture over stencil-2 pixels at `AfterFinalPass` (`D/DeferredKSP/Utils/DeferredPQSFade.cs:42-76`; `DS/PQSFade/ApplyPQSFade.shader:11-17`).
- The terrain side has its own numbers: `PQSMod_CelestialBodyTransform.planetFade.fadeStart/fadeEnd` and `deactivateAltitude`. Kopernicus defaults to 100 to 110 km (`KOP/Configuration/PQSLoader.cs:100-125`, `:251-252`).
- Packs vary by a factor of 25 or more: Kcalbeloh's Tot fades at 3.5 to 4.5 km, Suluco at 55 to 100 km (`S/jcyuan06__Kcalbeloh-System/GameData/KcalbelohSystem/Configs/Tot.cfg:88-106`, `Suluco.cfg:184-338`).

**Problem for us [I].** That background copy holds the **stock** planet drawn by the scaled camera. Beyond the terrain edge we draw **our own** planet (`shaders/surface.compute`, `z <= 0`). So in the fade band, terrain pixels dissolve towards one planet while the pixels next to them show another.

**Do.** Take over the fade: in `Surface`, for terrain pixels, blend our lit terrain with our own map shading by `_PlanetOpacity`, then stop Deferred's pass by disabling its `DeferredPQSFade` component on our camera. Take every altitude from the fields above. Never hard-code one.

### 1.6 Oceans are separate spheres, and we hide them unsafely

- An ocean is a child `PQS` named `<Body>Ocean`, with `parentSphere` set and radius equal to the body's (`KOP/Configuration/OceanLoader.cs:252-256`, `:342-346`). Its quads are on layer 4, Water (`RT/SceneSources.cs:15`).
- Sea colour from orbit is `pqs.mapOceanColor`, with `mapOcean` and `mapOceanHeight` (`OceanLoader.cs:69-86`). Use these before a guessed colour.
- PQ objects are **pooled**: `PQS.AssignQuad` takes them from a `PQSCache`, and destroyed quads return to it (`BP/BatchPQS.cs:345-360`, `:407-437`).

**Bug [I].** `src/LocalView.cs:155` sets `forceRenderingOff = true` on ocean quads once a second (`:123`). Nothing sets it back. If the pool is shared between spheres, a reused quad can appear as **missing land**. New sea quads can also show for up to a second.

**Do.** Remove that loop. Clear layer 4 from the camera's culling mask in `OnPreCull` and restore it after the render, as `air.md` already recommends. Reset the flag on every live PQ once at start, and again in `OnDestroy`, so a hot reload cleans up.

### 1.7 KSC ground is not terrain

- It is ordinary meshes whose shader name contains `Ground KSC`. Properties: `_NearGrassTexture`, `_FarGrassTexture`, `_GrassColor`, `_TarmacTexture`, `_BlendMaskTexture` (`KOP/Components/KSC.cs:319-380`). Deferred marks it stencil 3, scenery (`DS/Replaced shaders/Scenery Shaders/DiffuseKSCGround.shader:25-27`).
- The blend mask uses the **second** UV set, white for tarmac and black for grass (`D/DeferredKSP/Utils/KSCModelNormalsFixer.cs:83-99`). Some meshes have only the first set (`PXm/Structures/StructureGroundTerrain.cs:278`).
- Mesh skirts slope into the ground, so shading breaks at the joins. Deferred recomputes normals and bends tarmac upward; Parallax disables that fix and wants plain upward skirt normals (`PXm/Harmony Patches/DeferredKSCNormalsPatch.cs:7-33`; `StructureGroundTerrain.cs:388-423`).
- Building upgrades and Kerbal Konstructs create renderers after start (`StructureGroundTerrain.cs:38-40`, `:198-204`).
- Structure grass has no PQS vertex colour. Parallax evaluates the terrain colour at the site once and gives it to all tiles of that structure (`:367-386`, `:554-580`).

- With Parallax, KSC ground is replaced and marked stencil **2**, tarmac included (`PXs/Terrain/KSCTerrain.shader:365-367`). Terrain itself also stays 2 (`PXs/Terrain/Parallax.shader:616-618`).

**Do.** In a G-buffer pass KSC grass cannot be told from concrete by stencil. Use stencil 3 plus green-dominant albedo, upward normal and height near the pad [I], or draw those renderers into a small mask once we have a raster shader (3.4). Without this, detailed terrain will stop dead at the KSC edge.

### 1.8 Stock and Kopernicus scatters

- Stock scatters are per quad, from `PQSLandControl.scatters`. Kopernicus replaces them with `ModularScatter` and merges meshes per quad (`KOP/Components/ModularScatter/ModularScatter.cs:83-88`, `:205-241`).
- Stock placement had a longitude range bug: `sx` runs from -0.25 to 0.75 (`CF/BugFixes/ScatterDistribution.cs:39-48`).
- Bilinear map reads wrap wrongly at the poles in stock, and KSPCF's fix changes polar terrain on every stock body (`CF/BugFixes/MapSOCorrectWrapping.cs:18-25`). Never bake a height map with our own sampler and expect it to match the real ground at the poles.

## 2. Parallax Continued's design (ideas only)

### 2.1 Terrain material

- **Inputs:** three altitude layers plus one for steep ground, chosen by two altitude bands and a slope curve (`PXs/Terrain/ParallaxUtils.cginc:129-161`).
- **Two-plane mapping, not three.** It uses the two strongest axes with sharpened weights (`PXs/Includes/BiplanarFunctions.cginc:88-111`). That saves a third of the fetches.
- **Distance zoom.** Tiling doubles with log2 of distance and two levels are blended, which hides repetition at all ranges (`:68-80`).
- **Gradients.** It derives mip gradients from world position, not from the zoomed coordinate, because the zoom jump leaves a one-pixel seam (`:45-49`). We have the same hazard in compute.
- **Height blending.** Layers interlock by their height maps rather than cross-fading. The transition softens with distance (`ParallaxUtils.cginc:164-181`).
- **Influence map.** Each layer says how much of its own colour to keep and how much to take from the PQS vertex colour, scaled by texture brightness (`:210-215`). This is what keeps a tiled texture looking like *that* planet.
- **Per-quad variants.** A quad within one altitude band uses a shader with only that layer (`TerrainShaderQuadData.cs:140-195`).

Cost [A]: the author counts 16 samples for four layers of colour and normal (`PXs/Terrain/Parallax.shader:236-239`), but each call fetches two planes at two zoom levels. The full variant is about 32 anisotropic fetches, plus 4 each for displacement, influence and occlusion: roughly 44 to 48 per pixel. The single-layer variant needs about half.

### 2.2 Displacement

1. CPU jobs subdivide max-level quads near the camera, up to 6 or 7 levels deep, because hardware tessellation stops at 64 and PQS triangles are tens of metres wide.
2. The hull shader tessellates to about 4 pixels per edge, only within 30 m (`PXm/Tools/Common.cs:109-111`), with patch frustum and back-face culling (`ParallaxUtils.cginc:21-72`).
3. The displaced surface fades to flat at that range (`:114-121`).

Limits it worked around: it re-runs only when the camera moves 0.25 m or turns by about 1 degree (`PXm/Advanced Subdivision/JobifiedSubdivision.cs:18-20`, `:214-231`); vertex welding is single-threaded and is the slowest part (`JobDefinitions.cs:73-76`); it uploads with fixed-capacity vertex buffers (`:337-346`).

**Lesson.** Real displacement was needed only within 30 m, and only 0.2 to 0.3 units of scale. Colliders do not follow it. A shading-only trick covers almost all of what players see from a craft or on EVA, except silhouettes.

### 2.3 Scatter pipeline

**Distribute, once per quad per scatter type:**
- Candidates come from a grid shared by the whole cube face, not from the quad's own triangles. The seed is face plus global cell plus index, hashed with PCG4D (`TerrainScatters.compute:221-262`; grid origin in `ScatterSystemQuadData.cs:156-170`).
- So a tree stays put when a quad changes level. This is the most valuable idea in the system.
- Rejects by biome, slope, altitude band, noise, and terrain too curved for the object to sit on (`:115-139`, `:198-204`).
- Biome lookup is an R8 index map plus a 64-bit mask, bilinear by hand (`:52-74`; `PXm/Scatter System/ScatterManager.cs:122-138`). Cheap and worth learning from.
- Cube-face density is corrected analytically (`:195-196`).

**Evaluate, every frame:** one indirect dispatch per visible quad per scatter type. It culls by range and six planes, thins the last 20% of range at random, chooses one of three LODs and appends a 64-byte matrix (`:277-366`; loop at `ScatterManager.cs:203-232`).

**Draw:** three `DrawMeshInstancedIndirect` calls per type (`PXm/Scatter System/ScatterRenderer.cs:387-398`).

**Colour:** instances carry the ground colour in the unused matrix row (`PXs/Scatters/ScatterUtils.cginc:8-12`), so grass matches the soil.

Where it is expensive, and what we would do instead:

| Parallax | Number | Ours |
|---|---|---|
| Position record | 32 bytes (`PXm/PQS Mods/ScatterStructs.cs:18-20`) | 8 bytes: cell-local position, yaw, scale seed |
| Buffer sized for the worst case | Kerbin grass: 550 x 392 = up to 215,600 slots, 6.9 MB per quad [A] (`ScatterData.cs:72-86`; `Kerbin.cfg:72`) | Count first, then sub-allocate from one arena |
| Separate dispatch per quad per type | Scales with quads times types | One dispatch over all cells, cell table in a buffer |
| World bounds 50 km around the origin | Unity can never cull it (`ScatterRenderer.cs:321`) | Bounds from live cells |
| Every LOD casts shadows | Grass joins each cascade (`:396-398`) [I] | No grass in shadow maps; contact shadows and a ground darkening term |
| Append count can exceed the buffer | `CopyCount` passes the raw count to the draw (`:390-392`) | Clamp the count, as Ringworld does (`S/toren-clarkson__Ringworld-Parallax/tools/VisualShaders/Assets/Shaders/RingScatter.compute:38-46`) |
| No occlusion culling | Hills do not hide trees | Test against last frame's depth pyramid |

Default caps show the scale: Kerbin grass draws 750, 1,000 and 15,000 instances for its three LODs, range 320 m, first swap at 6.4 m (`Kerbin.cfg:19-21`, `:71`, `:91`; LOD values are stored as metres in config).

### 2.4 Wind, lighting, collision

- Wind is a scrolling texture sampled per vertex on three planes, 12 fetches with its hand-made smoothing, and the sway grows with height (`PXs/Scatters/InstancingShaders/ParallaxScatterUtils.cginc:23-52`, `:78-110`). We should use one analytic gust field shared with clouds and water, and rotor wash as an extra source.
- Grass normals point mostly up. Back faces flip only the horizontal part (`:113-121`). Lighting then matches the ground, which removes most shimmer.
- Transmission goes into the emission target in the deferred pass, scaled down at night (`PXs/Scatters/InstancingShaders/InstancedSolid.shader:528-531`). It is **not** shadowed properly there. We light everything ourselves, so we can carry a "thin" flag instead.
- Scatter pixels use stencil 32 (`InstancedSolid.shader:410-415`). Our terrain pass must treat 32 as "do not add rock detail here".
- Collision reads positions back to the CPU asynchronously, once per quad, then toggles pooled colliders near vessels in Burst jobs (`PXm/PQS Mods/ScatterData.cs:259-316`, `:365-396`; `PXm/Collision System/CollisionManager.cs:304-380`). It captures vessel and quad positions in the same frame, so an origin shift cannot mix frames (`:29-30`). It also guards every readback with a generation number (`ScatterData.cs:286-291`). Copy both habits.
- Look-ahead is capped at 125 m (`CollisionManager.cs:269-273`).

### 2.5 Scaled planets

- Displaces the scaled mesh by a height map, then layers the terrain textures over colour and normal maps.
- **Self-shadowing from orbit:** march the height map towards each sun and compare the ray's clearance angle with the sun's size, which gives a true penumbra. 48 steps, at most 2 stars by default (`PXs/Scaled/Raymarched Shadows/RaymarchedShadows.shader:171-213`; `PXm/Tools/Common.cs:161-162`). It samples with a plain linear sampler because anisotropic filtering cost 16 times more (`:97-98`).
- Height map alone is not enough: it needs `minTerrainAltitude` and `maxTerrainAltitude` per body from config.

**Do.** This one is pure compute for us. With a height map we can add long mountain shadows at the terminator, soft with the real sun size, in `Surface`. It is the largest gain available from orbit. The technique is published (Quilez, linked in the shader); write our own.

## 3. Compute or raster?

### 3.1 What compute on the G-buffer can do

| Effect | Verdict |
|---|---|
| Triplanar or biplanar detail: albedo, normal, roughness, cavity | Yes, fully |
| Rock, gravel and dust picked by slope, altitude, biome | Yes, with a height or biome map bound |
| Height-aware blending between layers | Yes |
| Parallax occlusion (march inside the surface) | Yes: only shading moves, silhouettes stay flat |
| Self-shadowing of that relief | Yes, same march towards the sun |
| Screen-space displacement (pixels gather from displaced neighbours) | Partly: silhouettes improve, holes appear at edges [I] |
| Mountain shadows, orbit relief | Yes, from the height map |
| Snow, wetness, engine scorch, rotor dust tint | Yes |
| Grass, trees, rocks that cover the sky | Needs geometry |
| Displacement seen in Unity's shadow map | Needs raster |
| Craft partly behind a rock we invented | Needs depth we can write |

### 3.2 How to fit it into our renderer

1. **Do not write the G-buffer back at first.** Add a `Detail` kernel before `Direct` that reads the three targets and writes our own copies. Point `GBuf()` (`src/LocalView.cs:205`) at the copies. Every pass of ours then sees detail, with no resolve cost.
2. Blit back only if we want Unity's own point lights and Deferred's reflections to see it. Unity's G-buffer targets have no unordered access, so it must be a blit [I].
3. **Mask to terrain.** Stencil 2 is terrain, 32 is Parallax plants (`DT/PQSTriplanarZoomRotation.shader:74-79`). Reading the stencil is covered in `lighting.md` 1.4.
4. **Separate geometric normal from shaded normal.** Layer choice and projection weights need the smooth terrain normal, but G2 is already normal-mapped. Rebuild it from depth using the best of the neighbours on each side, and beyond a few hundred metres use the planet-up vector blended with a blurred G2 [I].
5. **Compute has no `ddx`.** Get the pixel footprint analytically: distance times pixel angle, stretched by `1 / dot(normal, view)` along the view direction. Feed `SampleGrad`. This is also cleaner at edges than quad derivatives.
6. **Fade each octave out** when its tile falls under about 2 pixels, and move the lost normal variance into roughness, as `Water` already does.
7. **Budget [I].** One biplanar layer at two zoom levels is 4 fetches per map. Pack colour-variation, height and roughness in one texture and the normal in another: 8 fetches for one layer, 16 where two blend. That is a third of Parallax's full variant. March relief only within about 40 m, 8 to 16 steps plus a refinement.
8. **Skip Parallax bodies**, where the ground already carries this detail. Check the quad's shader name or the presence of `ParallaxTerrain` config for the body.

Textures: generate our own rock, regolith, sand, ice and soil tiles in compute at start, like the cloud noise. No licence questions, no download, and exact tiling.

### 3.3 The Shader object format is fully understood

I parsed all 53 shaders in Deferred's two installed bundles (`GameData/zzz_Deferred/Shaders/deferredshaders` and `replacementshaders.shab`). A throwaway script (`/tmp/ksp-research/terr_rt.py`) split every D3D11 program into fields and rebuilt it. **2,117 of 2,117 came back byte for byte identical**, and constant buffer sizes and slots matched `m_ParsedForm` for all 2,146 references. The bundles are Unity 2019.4.18f1, file version 21, with type trees, so UnityPy can write them.

**Object fields:** `m_ParsedForm`, `platforms`, `offsets`, `compressedLengths`, `decompressedLengths` (each a list per platform holding one list), `compressedBlob` (LZ4 block per platform), `m_Dependencies`, `m_NonModifiableTextures`, `m_ShaderIsBaked` = true. The object's own `m_Name` is empty; the real name is in the parsed form. Platform 4 is D3D11 and 15 is OpenGL. We need only 4.

**`m_ParsedForm`:** `m_PropInfo.m_Props`, `m_SubShaders[]`, `m_Name`, `m_FallbackName`, `m_CustomEditorName`, `m_Dependencies`.

**Each pass:**
- `m_NameIndices`: a table of every string used, as (name, number) pairs. Everything else refers to names by number.
- `m_State`: eight `rtBlend` blocks (blend factors, ops, `colMask` 15), `zTest` (4 = LEqual, 8 = Always), `zWrite`, `culling` (0 off, 2 back), offsets, `stencilRef`, `stencilReadMask`, `stencilWriteMask`, `stencilOp` plus front and back copies (`comp` 8 = Always, 3 = Equal; `pass` 2 = Replace), `gpuProgramID`, `m_Tags`. Every number is `{val, name}`, with name `<noninit>` for a constant. Putting a property name there should make it material-driven [I].
- `m_ProgramMask` = 6 for vertex plus fragment.
- `progVertex`, `progFragment`, `progGeometry`, `progHull`, `progDomain`, `progRayTracing`, each with `m_SubPrograms`.
- A deferred pass is an ordinary pass tagged `LIGHTMODE` = `DEFERRED`.

**Each sub-program:** `m_BlobIndex`, `m_GpuProgramType` (15 = vertex SM4, 17 = pixel SM4; UnityPy's enum lists the SM5, hull and domain types), `m_ShaderHardwareTier` 3, `m_ShaderRequirements`, `m_Channels` (mesh attribute to input slot), keyword indices, `m_ConstantBuffers` (name, size, matrix and vector members with offsets), `m_ConstantBufferBindings`, `m_TextureParams` (name, slot, sampler slot, dimension), buffer and UAV lists.

**Blob, D3D11:** little-endian, strings are length-prefixed and padded to 4.

```
u32 count; count x { u32 offset, u32 length, u32 segment = 0 }
entry: i32 201806140, i32 programType, i32 stats[4]
       i32 nKeywords, strings; i32 nLocalKeywords, strings
       i32 codeLength; code; pad to 4
       i32 sourceMap; i32 nChannels, { source, target }
       i32 nGroups; loose group = 4 zero ints;
         then per cbuffer: name, i32 size,
              i32 nParams { name, type, rows, cols, isMatrix, arraySize, offset },
              i32 nStructs { name, 3 ints, params }
       i32 nBindings { name, kind, slot, ... }
code:  6 bytes { 1, textures, cbuffers, samplers, 0, 0 } then plain DXBC
```

Bindings: kind 1 is a constant buffer, followed by one extra int. Kind 0 is a texture, followed by sampler slot (-1 for none) and dimension times two (4 = 2D, 6 = 3D, 8 = cube, 10 = 2D array). The last two code header bytes were zero in every sample; I expect a UAV count, and did not see one. Shipped DXBC holds only `ISGN`, `OSGN`, `SHDR`, so strip `RDEF` to be safe.

UnityPy's `ShaderConverter.py:543-605` confirms the index table and header, but skips everything after the code. It is a reader for display, not a writer.

### 3.4 Verdict: hand-authoring is realistic

We already have the hard parts: a compiler that takes any profile (`tools/hlslc/hlslc.c`, third argument) and a reflection reader (`tools/build_shaders.py`, `reflect`). What is missing is a `pack_shader()` of perhaps 150 lines [I].

**Order of work:**
1. **Full-screen triangle**, no mesh input (`SV_VertexID`), one texture, no keywords. Load it, check `shader.isSupported`, blit. This proves the path on Unity 6000.7.
2. **The same with stencil and `SV_Depth` and multiple targets.** This gives stencil masks without borrowing another mod's shader. It also unlocks step 3.
3. **Compute-drawn geometry.** Compute cannot write a D3D11 depth buffer. With step 2 it can rasterise small things (grass blades, pebbles) into its own depth and G-buffer images, which one full-screen pass then merges with real depth.
4. **Instanced deferred pass** for trees and rocks: `DrawMeshInstancedIndirect` with a structured buffer, plus a `ShadowCaster` pass. No surface-shader variants, no lightmaps, no keywords.
5. Tessellated terrain only if parallax occlusion proves insufficient. It needs hull and domain programs and a replacement for every quad's material, and it fights Parallax.

**Risks:**
- We target the 2019.4 layout and rely on Unity 6000.7 upgrading it, as it evidently does for Deferred's bundles in this install. Do not hand-write the Unity 6 layout; its programs are split and stored differently [I].
- Unity logs nothing useful for a bad blob. Keep the round-trip test in `tools/` and check our own output with it.
- Variants with `UNITY_HDR_ON` and stereo only matter if we write the emission target. Avoid that target.
- Use a separate bundle with a 2019.4 type tree. Our current template is 2019.2.2f1, file version 20.
- Take only the type tree (field names) from a sample. Do not copy Deferred's compiled programs unless we want its GPL-3 notice, which we could carry.

`KSP-Retooled` multi-draw plugin: 0.41 ms against 15 to 24 ms for 25,000 draws on D3D11 (`S/KSP1Retooled__com.saivs.plugin.mdi/README.md`, Performance). It works through NVIDIA's driver API there and falls back to a loop on AMD. We need tens of draws, not thousands. Merge meshes into one buffer and use a few indirect draws. **Do not add it.**

## 4. Are planet maps reachable at runtime?

**Yes, all of them, but on their terms.**

### 4.1 Colour and normal, Kopernicus

- They live on `body.scaledBody`'s shared material as `_MainTex` and `_BumpMap`, and are loaded by `ScaledSpaceOnDemand` when the renderer becomes visible (`KOP/OnDemand/ScaledSpaceOnDemand.cs:107-117`).
- They unload 10 seconds after it becomes invisible (`:121-129`; `KOP/OnDemand/OnDemandStorage.cs:63`). Loading is asynchronous (`:158-205`).
- **When you are low over a body its scaled renderer is off** (1.5), so its maps can unload just when we want them [I].
- To force them: `LoadTexturesAsync()`, then wait for `isLoaded` (`:139-156`). `LoadTextures()` is synchronous and stutters. The paths are in `Entries`, so we can also hold our own handle: `KSPTextureLoader.TextureLoader.LoadTexture<Texture2D>(path, options)`, reference counted.

**Ours is wrong today.** `SetBody` (`src/LocalView.cs:138-146`) reads both once, when the body changes. Null then means no planet all session. Unloaded later means a destroyed texture.

**Do.** Resolve maps each frame through a small `PlanetMaps` class: ask for the load, hold a handle for the current body, and use `HasMap = 0` until ready.

### 4.2 Parallax changes the names

- It destroys Kopernicus's loader component and swaps the material (`PXm/Scaled System/ScaledManager.cs:50-70`).
- `_MainTex` becomes a plain white texture (`PXm/Tools/Common.cs:695-696`). Real maps are `_ColorMap`, `_BumpMap` and `_HeightMap`, with `_MinRadialAltitude` and `_MaxRadialAltitude` in scaled units (`:636-637`, `:847`).
- It loads above 3 pixels on screen and never unloads the current body in flight (`PXm/Scaled System/ScaledComponent.cs:25-30`, `:66`). It unloads everything on leaving flight, and nothing loads them at the Space Center (`S/S4mpsa__ksp-seamless/src/ParallaxScaled.cs:10-19`).
- EVE and Scatterer add materials to the same renderer. Pick the first whose name contains neither `Scatterer/` nor `Eve/` (`ScaledManager.cs:79-87`).

**Do.** Look for `_ColorMap` first, then `_MainTex`. With today's code, Parallax users see a white planet beyond the terrain, on bodies using its full scaled shader, which declares `_MainTex` (`PXs/Scaled/ParallaxScaled.shader:101`). Its baked shader does not declare it, so there we get no planet at all [I].

### 4.3 Decoding traps

- **Alpha is gloss, not water** (`KOP/Components/MaterialWrapper/ScaledPlanetSimple.cs:37`). `surface.compute:52` reads it as sea. A pack that ships DXT1 has alpha 1 everywhere, so a body with an ocean would become all sea [I]. Use height below `mapOceanHeight` instead.
- **Normal maps come in two layouts.** We read `.a` and `.g`, which is DXT5nm (`surface.compute:51`). Packs may use BC5, where alpha is 1 (the exporter offers both: `BP/Tools/TextureExporter.cs:38-43`). Use `x = r * a`, which handles both, and give missing maps a true flat normal instead of `grayTexture`.
- `surface.compute:50` assumes an 8,192-pixel map for its mip choice. Read the real size.
- Our longitude formula agrees with Parallax's independent one (`PXs/Scaled/ScaledDisplacementUtils.cginc:65-83`). Good.
- Sampling an equirectangular map with a computed LOD avoids the date-line seam. Keep explicit LOD.

### 4.4 Height

Three sources, best first:

1. **Ask the terrain itself.** Fill `PQS.VertexBuildData` with a direction and `vertHeight = radius`, then call `pqs.Mod_OnVertexBuildHeight` and each mod's `OnVertexBuild`. It returns true height and colour for any body, with every mod's noise and decals included. Seen working in `PXm/Structures/StructureGroundTerrain.cs:554-580` and `BP/Jobs/TextureExportBlockJob.cs:78-111`.
   - Main thread only without BurstPQS. Set `pqs.isBuildingMaps`, supply a dummy `PQ`, and restore afterwards (`BP/Tools/TextureExporter.cs:236-260`, `:337-368`).
   - Third-party mods may throw. Catch and fall back to flat.
   - It loads the body's maps. `StructureGroundTerrain.cs:54-56` limits itself to the current body for that reason.
2. **Parallax's `_HeightMap`** when installed: free.
3. **`MapSO` on `PQSMod_VertexHeightMap.heightMap`.** With Kopernicus it is a CPU-side `KopernicusMapSO` (`KOP/Components/KopernicusMapSO.cs:41-59`). Unloaded maps return 0 or black unless auto-load is on (`KOP/OnDemand/MapSODemand.cs:181-207`), then load in the middle of your call. It also misses procedural noise, so it is not the real ground. Avoid.

**Do.** Bake our own per-body cubemap once with source 1: 6 faces of 512 with R16 height and RGBA colour, a few milliseconds per frame during flight, cached on disk under a hash of the body's config. A cubemap has no pole pinch, and `Texture2DArray` or cube both bind to compute. [A] 6 x 512 x 512 is 1.6 million evaluations; the BurstPQS path or a lower first pass will be needed to finish quickly. Start with 128 per face and refine.

That single map gives: a sea mask, orbit relief and shadows (2.5), altitude and slope for detail layers, ambient occlusion in valleys, a ground colour for bounced light instead of the constant `BodyModel.Ground`, and the terrain height under clouds.

### 4.5 Biomes

`body.BiomeMap` is a `CBAttributeMapSO` with `Attributes[]` (name, colour). Kopernicus keeps one index byte per pixel in `_data`; stock needs a nearest-colour match (`PXm/Scatter System/ScatterManager.cs:140-174`). Up to 64 biomes were enough for Parallax. Upload as R8, point filtered.

## 5. Suggested build order

1. Fix the five problems in section 0.
2. `PlanetMaps`: holds colour, normal and height per body, with Parallax and Kopernicus paths.
3. Bake the height and colour cubemap. Add terminator shadows and a true sea mask from orbit.
4. `Detail` kernel: one biplanar layer, body-fixed coordinates, terrain only, faded by pixel footprint. Then slope and altitude layers, then relief marching.
5. `pack_shader()` and a full-screen test shader. Then stencil and depth output.
6. Ground clutter: small rocks first on the Mun, using a cube-face cell grid, one arena, one dispatch.
7. Grass last. It costs the most and Parallax already does it well. Offer ours only when Parallax is absent.

## 6. Smaller findings

- **Scorch marks and footprints.** Kopernicus Expansion caps footprints at 1,024 separate objects (`S/StollD__KopernicusExpansion-Continued/src/KEX-EVAFootprints/FootprintSpawner.cs:58-70`). A body-fixed decal list in our detail pass would be cheaper and would persist.
- **16-bit height.** Its `VertexHeightMap16` packs height into the green and alpha bytes (`src/KEX-VertexHeightMap16/plugin/PQSMod_VertexHeightMap16.cs:16-19`). Another reason never to interpret a pack's height texture ourselves.
- **Height filter.** Mitchell-Netravali (B=1, C=0) removes the stair steps of bilinear height maps (`S/pkmniako__Kopernicus_VertexMitchellNetravaliHeightMap`). Use it when sampling our baked height for normals.
- **Airless body lighting.** Full Hapke, including the brightening at opposition, is laid out in `S/CharonSSS__AdvancedPQSTools/Shaders/Hapke/HapkeScaledFunctions.cginc`. Parallax approximates it with one power on N.L (`PXs/Includes/ParallaxGlobalFunctions.cginc:152-153`). For us: add a Lunar-Lambert or fitted Hapke diffuse to stencil-2 pixels on bodies without air. The Moon looking flat at full phase is the point.
- **Extra scaled objects.** ScaledDecorator parents prefabs to `scaledBody` on layer 10 (`S/Sushutt__ScaledDecorator/AssetLoader.cs:104-106`, `:142-157`). Our planet pass must not paint over them: test scaled depth.
- **Sharing with Parallax.** KSPRaytracing reads Parallax's scatter buffers by reflection, with field names listed at `RT/NativeScene.Parallax.cs:101-112`, and notes a rotation change between versions (`:116-120`). It works but is brittle. We need it only for effects like wind from engines.
- **Hidden quads.** A quad whose material shader is `Custom/DiscardAll` was hidden by an older Parallax and drawn by a child copy (`RT/SceneSources.cs:38-40`, `:121-124`).

## 7. Licences

Firmament is GPL-3.

| Source | Licence, from its files | Reuse in GPL-3 |
|---|---|---|
| Parallax Continued | All Rights Reserved (`PX/README.md:78`) | **No. Ideas only** |
| Old Parallax (`Gameslinx__Tessellation`) | CC BY-NC-ND 4.0 | **No. Ideas only** |
| Kopernicus | LGPL-3 | Yes, with notices |
| Kopernicus Expansion | GPL-3 | Yes, with notices |
| Deferred | GPL-3 | Yes, with notices |
| ScaledDecorator, Seamless | GPL-3 | Yes, with notices |
| BurstPQS, KSPTextureLoader | MIT | Yes, keep the notice |
| KSPRaytracing | MIT | Yes, keep the notice |
| Mitchell-Netravali height map | MIT | Yes, keep the notice |
| Multi-draw plugin | MIT | Yes, but see 3.4 |
| Ringworld-Parallax | MIT; states its evaluator is original | Yes, keep the notice |
| KSP-DiRT | MIT text in README and headers | Yes, keep the notice |
| AdvancedTextures | README says MIT, no licence file | Yes with care |
| AdvancedPQSTools | Only `LICENSE-Niako` (MIT), covering Niako's part | Niako's part only. Its `Shaders/` holds Parallax-named files: **do not reuse** |
| KSPCommunityFixes | MIT (README, License section) | Yes, keep the notice |
| OPM-Parallax configs | CC0 | Yes |
| Stock Visual Terrain | CC BY-NC-ND | No |
| Community Terrain Texture Pack | CC BY-NC-SA 4.0 | No: non-commercial terms conflict with GPL |
| RSS-CanaveralHD | CC BY-NC-SA 4.0 | No |
| Galileo's Planet Pack, Beyond Home, GPO, Kcalbeloh, RSS-Origin | No clear licence seen in these copies | Facts only |

Reading a pack's textures from the player's own install at runtime is normal use. Shipping them is not.

## 8. What was and was not read

**Read closely:** Parallax's terrain, scatter, subdivision, scaled and structure code and shaders; BurstPQS build and placement code; Kopernicus on-demand, scaled fade and map classes; Deferred's terrain shader and PQS fade; UnityPy's shader converter; both Deferred bundles.

**Skimmed or partly read:** Parallax GUI, legacy loaders, main menu, skybox and texture exporter, the baked scaled shader; Kopernicus's other loaders and its bundled `ShadowMan`; AdvancedPQSTools' tile sets and decals; Kopernicus Expansion beyond footprints and 16-bit height; Ringworld-Parallax beyond placement and culling; the old Tessellation repo (file list and licence); KSPRaytracing's terrain and scatter files; planet pack configs (fade altitudes and map paths only).

**Not read:**
- Empty here: `R-T-B__Kopernicus-Expansion`, `pkmniako__Kopernicus_VertexColorMapEmissive`, `KSP-RO__RSS-Textures`, `KSP-RO__ScaledRSS-Textures`, `UncleMateo__ProjectFelota`.
- `Gameslinx__Parallax-Continued` in `study` holds only configs. The full copy is `vendor/Parallax-Continued`.
- `study_partial` and `study_partial2`: assumed to be older copies.
- `KSPModStewards__KSPCommunityFixes`: not compared with the other copy.
- KSP's own assemblies. Stock behaviour here is second-hand, from mods that patch it.

**Not checked in game:** everything above, above all the pooled sea quads (1.6), the white Parallax map (4.2), and loading a hand-made shader on Unity 6000.7 (3.4).
