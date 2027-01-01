using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Firmament
{
    /// <summary>Renders the air, clouds and final image for the camera that draws the vessel and terrain.</summary>
    public class LocalView : MonoBehaviour
    {
        static readonly HashSet<string> Streaky = new HashSet<string> { "Moho", "Gilly", "Ike", "Dres", "Tylo", "Vall", "Bop", "Pol", "Eeloo" }; // stock ground that smears into stripes and blocks beyond a kilometre or so
        public static float CloudHistory = .9f; const float SunE = 3.0f; const int MaxBlades = 320000;
        static Options O => Options.Now;
        public static float Sharp = 1300; float CloudSteps => Mathf.Lerp(24, 60, O.Quality); float CloudScale => O.Quality > .8f ? .5f : O.Quality > .4f ? .4f : .3f;
        readonly Exhaust fire = new Exhaust(); ComputeBuffer blades, bladeArgs, claims, stones, stoneArgs, trees, treeArgs, forest, forestTag, rest, root; MaterialPropertyBlock farTrees; bool drawSun; Vector3d sunAt; double wrapped = -1; Vector3d rootedAt; CommandBuffer lawn; ComputeShader fx, grass;

        Camera cam;
        CommandBuffer begin, lit, air, shadowCopy; Light sun;
        ComputeShader atm, clouds, comp, light, surf;
        public static float Swell = 6f; public static Vector4 LightP = new Vector4(1f, 1.25f, .9f, .004f); // GI strength, AO power, GI history, night floor
        RenderTexture trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves, depth, lowDepth, airL, airT, skyL, skyT, treeShadow;
        ComputeBuffer ambient, sh;
        BodyModel model; CelestialBody body;
        Matrix4x4 prevVp; Vector3d prevCamBody; QuaternionD prevRot; bool havePrev;
        Vector3 prevCamV; Vector3 ambUp, ambHz, ambDn; int frame; bool reading;

        const int Water = 1 << 4; bool hidWater; MonoBehaviour ssr; bool ssrChecked; double lastUt, altitude; bool packWeather;

        // Cached kernel indices (populated once in Awake).
        int kTrans, kMs, kSkyAmb, kBase, kDetail, kWeather, kWeatherMap, kMarch, kResolve, kAirVol, kAirSky, kCompose;
        int kEnv, kEnvSh, kShade, kDirect, kGi, kGiFilter, kCombine, kWaves, kSurface, kSmoke, kVolumes, kBlend;
        int kBegin, kResetArgs, kPlant, kScatter, kStrew, kSeed, kGrove;

        // Pre-allocated buffers to keep OnPreCull zero-allocation.
        readonly Vector4[] detOrg = new Vector4[3], waveOrg = new Vector4[5], farPos = new Vector4[6], farAir = new Vector4[6], farSun = new Vector4[6];
        readonly RenderTargetIdentifier[] lawnMrt = new RenderTargetIdentifier[4];
        Camera[] camBuf = new Camera[16];
        Action<AsyncGPUReadbackRequest> onAmb;

        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int PSize = Id("_Size"), PLow = Id("_Low"), PZP = Id("_ZP"), PRayO = Id("_RayO"), PRayX = Id("_RayX"), PRayY = Id("_RayY");
        static readonly int PUp = Id("_Up"), PSunDir = Id("_SunDir"), PCamH = Id("_CamH"), PSunE = Id("_SunE"), PFrame = Id("_Frame"), PTime = Id("_Time");
        static readonly int PToBody = Id("_ToBody"), PBodyCam = Id("_BodyCam"), PBodyUp = Id("_BodyUp"), PBodySun = Id("_BodySun"), PAmbUp = Id("_AmbUp"), PAmbHz = Id("_AmbHz");
        static readonly int PR = Id("_R"), PAtmH = Id("_AtmH"), PHasBody = Id("_HasBody"), PRayB = Id("_RayB"), PRayHs = Id("_RayHs"), PMieB = Id("_MieB"), PMieHs = Id("_MieHs"), PMieA = Id("_MieA"), PMieG = Id("_MieG"), POzB = Id("_OzB"), POzC = Id("_OzC"), POzW = Id("_OzW"), PGround = Id("_Ground"), POcean = Id("_Ocean");
        static readonly int PShipR = Id("_ShipR"), PShip = Id("_Ship"), PLightP = Id("_LightP"), PReach = Id("_Reach"), PCalm = Id("_Calm"), PProj = Id("_Proj"), PViewRot = Id("_ViewRot");
        static readonly int PCloudA = Id("_CloudA"), PCloudB = Id("_CloudB"), PCloudTint = Id("_CloudTint"), PCloudOn = Id("_CloudOn"), PWind = Id("_Wind"), PReproj = Id("_Reproj");
        static readonly int PWaterDeep = Id("_WaterDeep"), PWaterAbs = Id("_WaterAbs"), PWaveAmp = Id("_WaveAmp"), PMapWidth = Id("_MapWidth"), PHasMap = Id("_HasMap"), PSunAng = Id("_SunAng");
        static readonly int PDetOrg = Id("_DetOrg"), PDetailOn = Id("_DetailOn"), PPlumeCount = Id("_PlumeCount"), PPuffCount = Id("_PuffCount"), PPlasmaA = Id("_PlasmaA"), PPlasmaB = Id("_PlasmaB"), PPlasmaC = Id("_PlasmaC");
        static readonly int PClock = Id("_Clock"), PSmokeAt = Id("_SmokeAt"), PShimmer = Id("_Shimmer"), PPalms = Id("_Palms"), PClear = Id("_Clear"), PGrassOrg = Id("_GrassOrg"), PDune = Id("_Dune"), PGrassFar = Id("_GrassFar");
        static readonly int PSunVis = Id("_SunVis"), PTreeVP = Id("_TreeVP"), PTreeShadowOn = Id("_TreeShadowOn"), PTreeReach = Id("_TreeReach"), PWaveOrg = Id("_WaveOrg"), PWaveU = Id("_WaveU"), PWaveV = Id("_WaveV");
        static readonly int PFarPos = Id("_FarPos"), PFarAir = Id("_FarAir"), PFarSun = Id("_FarSun"), PFarCount = Id("_FarCount");
        static readonly int PTransLut = Id("_TransLut"), PMsLut = Id("_MsLut"), PBase = Id("_Base"), PDetail = Id("_Detail"), PWeatherTex = Id("_WeatherTex"), PAmbientOut = Id("_AmbientOut");
        static readonly int PG0 = Id("_G0"), PG1 = Id("_G1"), PG2 = Id("_G2"), PDepthTex = Id("_DepthTex"), PLowDepth = Id("_LowDepth"), PLowDepthOut = Id("_LowDepthOut"), PClassTex = Id("_ClassTex");
        static readonly int POut = Id("_Out"), POut3 = Id("_Out3"), POutDist = Id("_OutDist"), PEnvTex = Id("_EnvTex"), PShOut = Id("_ShOut"), PSh = Id("_Sh");
        static readonly int PShadeOut = Id("_ShadeOut"), PShadeTex = Id("_ShadeTex"), PPlanetTex = Id("_PlanetTex"), PPlanetNrm = Id("_PlanetNrm"), PTreeShadow = Id("_TreeShadow"), PSceneZ = Id("_SceneZ");
        static readonly int PS0Out = Id("_S0Out"), PS1Out = Id("_S1Out"), PS2Out = Id("_S2Out"), PS0 = Id("_S0"), PS1 = Id("_S1"), PS2 = Id("_S2");
        static readonly int PPlumes = Id("_Plumes"), PPuffs = Id("_Puffs"), PColor = Id("_Color"), PShadow = Id("_Shadow"), PDirectTex = Id("_DirectTex"), PGiTex = Id("_GiTex"), PGiHist = Id("_GiHist"), PWaveTex = Id("_WaveTex");
        static readonly int PSpotVP = Id("_SpotVP"), PGrassP = Id("_GrassP"), PForest = Id("_Forest"), PForestTag = Id("_ForestTag"), PVerts = Id("_Verts"), PVertsFar = Id("_VertsFar"), PArgs = Id("_Args"), PClaims = Id("_Claims"), PBlades = Id("_Blades");
        static readonly int PStep = Id("_Step"), PSlim = Id("_Slim"), PRest = Id("_Rest"), PRoot = Id("_Root"), PGrassVP = Id("_GrassVP"), PGrassPx = Id("_GrassPx"), PGrassWind = Id("_GrassWind"), PSunVP = Id("_SunVP");
        static readonly int PCloud = Id("_Cloud"), PCloudDist = Id("_CloudDist"), PHistory = Id("_History"), PLowAir = Id("_LowAir"), PAirFar = Id("_AirFar");
        static readonly int PAirLOut = Id("_AirLOut"), PAirTOut = Id("_AirTOut"), PSkyLOut = Id("_SkyLOut"), PSkyTOut = Id("_SkyTOut"), PAirL = Id("_AirL"), PAirT = Id("_AirT"), PSkyL = Id("_SkyL"), PSkyT = Id("_SkyT");
        static readonly int PCity = Id("_City"), PFrayH = Id("_FrayH"), PGNorm = Id("_GNorm"), PShallow = Id("_Shallow"), PVol = Id("_Vol");

        void Awake()
        {
            cam = GetComponent<Camera>();
            var s = Loader.Instance.Shaders; atm = s["atmosphere"]; clouds = s["clouds"]; comp = s["composite"]; light = s["lighting"]; surf = s["surface"]; fx = s["fx"]; grass = s["grass"];
            kTrans = atm.FindKernel("Transmittance"); kMs = atm.FindKernel("MultiScatter"); kSkyAmb = atm.FindKernel("SkyAmbient");
            kBase = clouds.FindKernel("BaseNoise"); kDetail = clouds.FindKernel("DetailNoise"); kWeather = clouds.FindKernel("Weather"); kWeatherMap = clouds.FindKernel("WeatherFromMap"); kMarch = clouds.FindKernel("March"); kResolve = clouds.FindKernel("Resolve");
            kAirVol = comp.FindKernel("AirVolume"); kAirSky = comp.FindKernel("AirSky"); kCompose = comp.FindKernel("Compose");
            kEnv = light.FindKernel("Env"); kEnvSh = light.FindKernel("EnvSh"); kShade = light.FindKernel("Shade"); kDirect = light.FindKernel("Direct"); kGi = light.FindKernel("Gi"); kGiFilter = light.FindKernel("GiFilter"); kCombine = light.FindKernel("Combine");
            kWaves = surf.FindKernel("Waves"); kSurface = surf.FindKernel("Surface");
            kSmoke = fx.FindKernel("SmokePass"); kVolumes = fx.FindKernel("Volumes"); kBlend = fx.FindKernel("Blend");
            kBegin = grass.FindKernel("Begin"); kResetArgs = grass.FindKernel("ResetArgs"); kPlant = grass.FindKernel("Plant"); kScatter = grass.FindKernel("Scatter"); kStrew = grass.FindKernel("Strew"); kSeed = grass.FindKernel("Seed"); kGrove = grass.FindKernel("Grove");
            onAmb = q => { reading = false; if (q.hasError) return; var d = q.GetData<Vector4>(); ambUp = d[0]; ambHz = d[1]; ambDn = d[2]; };
            lawnMrt[0] = BuiltinRenderTextureType.GBuffer0; lawnMrt[1] = BuiltinRenderTextureType.GBuffer1; lawnMrt[2] = BuiltinRenderTextureType.GBuffer2;

            blades = new ComputeBuffer(MaxBlades, 48); bladeArgs = new ComputeBuffer(8, 4, ComputeBufferType.IndirectArguments); bladeArgs.SetData(new uint[] { 15, 0, 0, 0, 3, 0, 0, 0 }); claims = new ComputeBuffer(262144, 4); trees = new ComputeBuffer(16384, 48); forest = new ComputeBuffer(32768, 36); forestTag = new ComputeBuffer(32768, 4); forestTag.SetData(new uint[32768]); treeArgs = new ComputeBuffer(8, 4, ComputeBufferType.IndirectArguments); treeArgs.SetData(new uint[] { 600, 0, 0, 0, 204, 0, 0, 0 }); farTrees = new MaterialPropertyBlock(); farTrees.SetFloat("_TreeFar", 1);
            stones = new ComputeBuffer(40000, 48); root = new ComputeBuffer(262144, 16); rest = new ComputeBuffer(131072, 16); rest.SetData(new Vector4[131072]); root.SetData(new Vector4[262144]); stoneArgs = new ComputeBuffer(4, 4, ComputeBufferType.IndirectArguments); stoneArgs.SetData(new uint[] { 144, 0, 0, 0 }); lawn = new CommandBuffer { name = "Firmament grass" }; cam.AddCommandBuffer(CameraEvent.BeforeLighting, lawn);
            waves = Tex(512, 512, RenderTextureFormat.ARGBHalf, true); waves.wrapMode = TextureWrapMode.Repeat; waves.filterMode = FilterMode.Trilinear; waves.anisoLevel = 8;
            trans = Tex(256, 128, RenderTextureFormat.ARGBHalf); ms = Tex(32, 32, RenderTextureFormat.ARGBHalf);
            weather = Tex(2048, 1024, RenderTextureFormat.ARGB32); weather.wrapModeU = TextureWrapMode.Repeat;
            env = Tex(128, 128, RenderTextureFormat.ARGBHalf, true); sh = new ComputeBuffer(4, 16); sh.SetData(new Vector4[4]);
            airL = Vol(48, 32, 32); airT = Vol(48, 32, 32); skyL = Tex(320, 180, RenderTextureFormat.ARGBHalf); skyT = Tex(320, 180, RenderTextureFormat.ARGBHalf);
            var tsFmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R16) ? RenderTextureFormat.R16 : RenderTextureFormat.RFloat;
            treeShadow = new RenderTexture(2048, 2048, 16, tsFmt, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; treeShadow.Create();
            baseNoise = Vol(128, 128, 128, RenderTextureFormat.ARGB32); detail = Vol(32, 32, 32, RenderTextureFormat.ARGB32);
            Run(clouds, kBase, POut3, baseNoise, 32, 32, 32); Run(clouds, kDetail, POut3, detail, 8, 8, 8); Run(clouds, kWeather, POut, weather, 256, 128, 1);
            ambient = new ComputeBuffer(4, 16); ambient.SetData(new Vector4[4]);
            air = new CommandBuffer { name = "Firmament air" };
            begin = new CommandBuffer { name = "Firmament begin" }; lit = new CommandBuffer { name = "Firmament light" }; shadowCopy = new CommandBuffer { name = "Firmament sun shadow" };
            cam.AddCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.AddCommandBuffer(CameraEvent.AfterLighting, lit);
            cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, air);
        }

        static RenderTexture Tex(int w, int h, RenderTextureFormat f, bool mips = false) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { useMipMap = mips, autoGenerateMips = false, enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static RenderTexture Vol(int x, int y, int z, RenderTextureFormat f = RenderTextureFormat.ARGBHalf) { var t = new RenderTexture(x, y, 0, f, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = z, enableRandomWrite = true, wrapMode = x == z ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static void Run(ComputeShader cs, int k, int nameId, RenderTexture target, int x, int y, int z) { cs.SetTexture(k, nameId, target); cs.Dispatch(k, x, y, z); }

        void SetCommon(ComputeShader cs, Vector4 sz, Vector4 low, Vector4 zp, Vector3 rayO, Vector3 rayX, Vector3 rayY, Vector3 up, Vector3 toSun, float h, Matrix4x4 toBody, Vector3 bodyCam, Vector3 bodyUp, Vector3 bodySun)
        {
            cs.SetVector(PSize, sz); cs.SetVector(PLow, low); cs.SetVector(PZP, zp);
            cs.SetVector(PRayO, rayO); cs.SetVector(PRayX, rayX); cs.SetVector(PRayY, rayY);
            cs.SetVector(PUp, up); cs.SetVector(PSunDir, toSun);
            cs.SetFloat(PCamH, h); cs.SetFloat(PSunE, SunE); cs.SetFloat(PFrame, frame); cs.SetFloat(PTime, Time.time);
            cs.SetMatrix(PToBody, toBody); cs.SetVector(PBodyCam, bodyCam); cs.SetVector(PBodyUp, bodyUp); cs.SetVector(PBodySun, bodySun);
            cs.SetVector(PAmbUp, ambUp); cs.SetVector(PAmbHz, ambHz);
            Bind(cs);
        }

        void OnPreCull()
        {
            frame++;
            var b = FlightGlobals.currentMainBody ?? Planetarium.fetch?.Home;
            if (b != body) SetBody(b);
            if (b == null) return;
            // Our sea replaces the stock one for this camera only, so buoyancy and other views keep working.
            if (b.ocean && (cam.cullingMask & Water) != 0) { cam.cullingMask &= ~Water; hidWater = true; }
            if (!ssrChecked || (ssr == null && frame % 300 == 1))
            {
                ssrChecked = true;
                var comps = GetComponents<MonoBehaviour>();
                for (int i = 0; i < comps.Length; i++) if (comps[i] != null && comps[i].GetType().Name == "ScreenSpaceReflections") { ssr = comps[i]; break; }
            }
            if (ssr != null && ssr.enabled) ssr.enabled = false;
            // Jumps in time or a new light angle make last frame's clouds and bounced light wrong.
            double ut = Planetarium.GetUniversalTime(); if (Math.Abs(ut - lastUt) > 30) havePrev = false; lastUt = ut;
            int nCams = Camera.allCamerasCount; if (nCams > camBuf.Length) camBuf = new Camera[nCams + 4];
            nCams = Camera.GetAllCameras(camBuf);
            for (int i = 0; i < nCams; i++) { var c = camBuf[i]; if (c == cam || c.name == "GalaxyCamera" || c.name == "Camera ScaledSpace") c.allowHDR = true; }

            // At the Space Center body.position lags the scene; the transform is what is actually drawn.
            Vector3d centre = HighLogic.LoadedScene == GameScenes.SPACECENTER ? (Vector3d)b.bodyTransform.position : b.position;
            Vector3d rel = (Vector3d)transform.position - centre; double r = rel.magnitude; Vector3d up = rel / r;
            Vector3d toSun = (Planetarium.fetch.Sun.position - (Vector3d)transform.position).normalized;
            QuaternionD rot = b.bodyTransform.rotation, inv = QuaternionD.Inverse(rot); Vector3d camBody = inv * rel;
            double h = r - b.Radius, sunMu = Vector3d.Dot(up, toSun);
            Vector3 sunCol = model.SunAt(h, sunMu);

            float soft = CloudScale * Mathf.Min(1, Sharp / cam.pixelHeight); // cloud, smoke and bounced light are soft: past this many lines a bigger screen adds cost and nothing to see
            int w = cam.pixelWidth, ht = cam.pixelHeight, lw = Mathf.CeilToInt(w * soft), lh = Mathf.CeilToInt(ht * soft);
            var proj = cam.nonJitteredProjectionMatrix; float tx = 1 / proj.m00, ty = 1 / proj.m11;
            Vector3 f = transform.forward, rx = transform.right * tx, ry = transform.up * ty;
            // Upscalers shift the image by part of a pixel each frame; our rays must shift with it or edges shimmer.
            var jit = cam.projectionMatrix; Vector3 rayO = f + rx * (jit.m02 - proj.m02 - 1) + ry * (jit.m12 - proj.m12 - 1);
            float n = cam.nearClipPlane, fr = cam.farClipPlane;
            Vector4 szV = Size(w, ht), lowV = Size(lw, lh), zpV = new Vector4((fr - n) / (n * fr), 1 / fr);
            Vector3 upF = (Vector3)up, sunF = (Vector3)toSun, bodyCamF = (Vector3)(camBody / r), bodyUpF = (Vector3)(inv * up), bodySunF = (Vector3)(inv * toSun);
            Matrix4x4 toBody = Matrix4x4.Rotate(inv);
            Vector3 rayX2 = rx * 2, rayY2 = ry * 2;
            bool flight = HighLogic.LoadedScene == GameScenes.FLIGHT; if (flight && O.Exhaust) fire.Update(b, centre, rot, transform.position, upF); else fire.Off();
            bool hasFx = fire.PlumeCount + fire.PuffCount > 0 || fire.PlasmaB.w > 0;
            bool cloudsOn = Cover > 0;
            bool needSurf = (body.ocean || planetTex != null) && h > 0.2;
            bool needLawn = h <= 20000 && b.pqsController != null && !Loader.Instance.GroundTaken && (O.Grass || O.Stones || O.Trees);

            SetCommon(light, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            SetCommon(comp, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            if (cloudsOn) SetCommon(clouds, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            if (needSurf) SetCommon(surf, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            if (needLawn) SetCommon(grass, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            if (hasFx) SetCommon(fx, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);
            if (!reading && frame % 8 == 0) SetCommon(atm, szV, lowV, zpV, rayO, rayX2, rayY2, upF, sunF, (float)h, toBody, bodyCamF, bodyUpF, bodySunF);

            { var av = flight ? FlightGlobals.ActiveVessel : null; var rp = av != null ? av.rootPart : null; float far = 0; if (rp != null) { var parts = av.parts; var rpos = rp.transform.position; for (int i = 0; i < parts.Count; i++) far = Mathf.Max(far, (parts[i].transform.position - rpos).magnitude + 4); } light.SetFloat(PShipR, far); if (rp != null) light.SetMatrix(PShip, rp.transform.worldToLocalMatrix * Matrix4x4.Translate(transform.position)); }
            Vector4 projV = new Vector4(proj.m00, proj.m11);
            Vector4 cloudA = new Vector4(model.CloudBottom, model.CloudTop, Cover, model.CloudDensity);
            double wind = Planetarium.GetUniversalTime() * 6 % 11000000; Vector2 windV = new Vector2((float)wind, (float)(wind * .3));
            light.SetVector(PLightP, LightP); light.SetFloat(PReach, 1.6f); light.SetFloat(PCalm, model.Calm); light.SetVector(PProj, projV); light.SetMatrix(PViewRot, Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation)));
            light.SetVector(PCloudTint, model.CloudTint); light.SetVector(PCloudA, cloudA); light.SetVector(PWind, windV);
            if (cloudsOn) { clouds.SetVector(PCloudA, cloudA); clouds.SetVector(PCloudB, new Vector4(CloudSteps, havePrev ? CloudHistory : 0, Veil, 160000)); clouds.SetVector(PCloudTint, model.CloudTint); clouds.SetVector(PWind, windV); }
            if (needSurf) { surf.SetVector(PProj, projV); surf.SetVector(PCloudA, cloudA); surf.SetVector(PWind, windV); surf.SetVector(PWaterDeep, model.WaterDeep); surf.SetVector(PWaterAbs, model.WaterAbs); surf.SetFloat(PWaveAmp, Swell); surf.SetFloat(PMapWidth, planetTex != null ? planetTex.width : 1); WaveOrigin(b, camBody, rot); surf.SetFloat(PHasMap, planetTex != null ? 1 : 0); surf.SetFloat(PTime, Time.time % 3600); }
            // Reproject through the planet-fixed frame so clouds stay put while the vessel and floating origin move.
            Vector3 move = prevRot * (camBody - prevCamBody);
            var world = Matrix4x4.TRS(move, prevRot * inv, Vector3.one); if (cloudsOn) clouds.SetMatrix(PReproj, prevVp * world);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation));
            // Bounced light follows whatever fills the frame: the ground when parked, the vessel once it is moving.
            var v = FlightGlobals.ActiveVessel; bool fast = v != null && v.srfSpeed > 25; Vector3 camV = v != null ? transform.position - v.transform.position : Vector3.zero;
            light.SetMatrix(PReproj, fast ? prevVp * Matrix4x4.Translate(camV - prevCamV) : prevVp * world); prevCamV = camV;
            var gpu = GL.GetGPUProjectionMatrix(cam.projectionMatrix, true) * view;
            prevVp = proj * view; prevRot = rot; prevCamBody = camBody; havePrev = true;
            comp.SetVector(PWaterDeep, model.WaterDeep); comp.SetVector(PWaterAbs, model.WaterAbs);
            light.SetFloat(PMapWidth, planetTex != null ? planetTex.width : 1); light.SetFloat(PHasMap, planetTex == null ? 0 : Streaky.Contains(body.bodyName) ? 1 : .5f);
            comp.SetFloat(PSunAng, (float)(Planetarium.fetch.Sun.Radius / (Planetarium.fetch.Sun.position - (Vector3d)transform.position).magnitude) * .62f);
            detOrg[0] = Tile(camBody, 1.3); detOrg[1] = Tile(camBody, 9.7); detOrg[2] = Tile(camBody, 61);
            light.SetVectorArray(PDetOrg, detOrg); light.SetFloat(PDetailOn, O.GroundDetail && !Loader.Instance.GroundTaken ? 1 : 0);
            Vector4 plasmaB = flight && O.Exhaust ? fire.PlasmaB : Vector4.zero;
            light.SetInt(PPlumeCount, fire.PlumeCount); light.SetInt(PPuffCount, fire.PuffCount); light.SetVector(PPlasmaA, fire.PlasmaA); light.SetVector(PPlasmaB, plasmaB); light.SetVector(PPlasmaC, fire.PlasmaC);
            if (hasFx) { fx.SetInt(PPlumeCount, fire.PlumeCount); fx.SetInt(PPuffCount, fire.PuffCount); fx.SetVector(PPlasmaA, fire.PlasmaA); fx.SetVector(PPlasmaB, plasmaB); fx.SetVector(PPlasmaC, fire.PlasmaC); fx.SetFloat(PClock, Time.time % 600); fx.SetVector(PSmokeAt, fire.SmokeAt); fx.SetFloat(PShimmer, O.Shimmer); }
            // Cells must keep their identity as the camera moves, so the origin wraps far outside the range of the grass.
            const double wrap = 5570.56;
            // Remembered trees and rocks survive the wrap, but not a change of world or a leap to another place on it.
            if (b.flightGlobalsIndex != wrapped || (camBody - rootedAt).magnitude > 1500) { wrapped = b.flightGlobalsIndex; forestTag.SetData(new uint[32768]); rest.SetData(new Vector4[131072]); root.SetData(new Vector4[262144]); } rootedAt = camBody;
            Vector3 cells = new Vector3((float)(camBody.x - Math.Floor(camBody.x / wrap) * wrap), (float)(camBody.y - Math.Floor(camBody.y / wrap) * wrap), (float)(camBody.z - Math.Floor(camBody.z / wrap) * wrap));
            if (needLawn) { Vector3 ksc = b.isHomeWorld && SpaceCenter.Instance != null ? SpaceCenter.Instance.transform.position - transform.position : Vector3.one * 1e7f; grass.SetFloat(PPalms, b.isHomeWorld ? 1 : 0); grass.SetVector(PClear, new Vector4(ksc.x, ksc.y, ksc.z, 2600)); grass.SetVector(PGrassOrg, cells); }
            bool tufts = O.Grass && !Loader.Instance.GroundTaken && b.isHomeWorld && Loader.Instance.Grass != null; light.SetVector(PDune, new Vector4(cells.x, cells.y, cells.z, tufts ? 1 : 0)); light.SetFloat(PGrassFar, O.GrassRange);
            comp.SetFloat(PSunVis, Occluded(toSun) ? 0 : 1);

            // The sun hardly moves between frames, so the map of tree shadows is drawn on every second one and slid along with the camera on the other.
            drawSun = frame % 2 == 0 || !havePrev || (camBody - sunAt).magnitude > 40; if (drawSun) { SunMap(toSun, rel); sunAt = camBody; } light.SetMatrix(PTreeVP, sunVp * Matrix4x4.Translate((Vector3)(rot * (camBody - sunAt)))); light.SetFloat(PTreeShadowOn, O.Trees && !Loader.Instance.GroundTaken && b.atmosphere && b.ocean && h < 20000 && Loader.Instance.Tree != null ? 1 : 0); FarWorlds(b, w);
            BuildLawn(gpu, b, (float)h, w, ht);
            altitude = h; LightScene(b, sunCol, (float)h);
            BuildLight(w, ht, lw, lh, needSurf); BuildAir(w, ht, lw, lh, cloudsOn, hasFx);
        }

        static Vector4 Tile(Vector3d p, double n) => new Vector4((float)(p.x / n - Math.Floor(p.x / n)), (float)(p.y / n - Math.Floor(p.y / n)), (float)(p.z / n - Math.Floor(p.z / n)), 0);
        static Vector4 Size(int w, int h) => new Vector4(w, h, 1f / w, 1f / h);
        static float Gam(float x) => Mathf.Pow(Mathf.Max(x, 0), 1 / 2.2f);
        static Color Gam(Vector3 c) => new Color(Gam(c.x), Gam(c.y), Gam(c.z));

        bool Occluded(Vector3d toSun)
        {
            var bodies = FlightGlobals.Bodies; var sunBody = Planetarium.fetch.Sun; Vector3d pos = transform.position;
            for (int i = 0; i < bodies.Count; i++)
            {
                var o = bodies[i]; if (o == sunBody) continue;
                Vector3d v = o.position - pos; double t = Vector3d.Dot(v, toSun);
                if (t > 0 && (v - toSun * t).sqrMagnitude < o.Radius * o.Radius) return true;
            }
            return false;
        }

        // Objects Unity lights get the same reddened sun and sky colour the air is drawn with.
        void LightScene(CelestialBody b, Vector3 sunCol, float h)
        {
            // We light the G-buffer ourselves; Unity's sun stays barely on so it still renders the shadow map we read.
            var l = Sun.Instance?.sunLight;
            if (l != this.sun) { if (this.sun != null) this.sun.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy); this.sun = l; if (l != null) l.AddCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy); }
            if (l != null) { oldColor = Gam(sunCol); l.color = new Color(.004f, .004f, .004f); l.intensity = 1; }
            GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredReflections, BuiltinShaderMode.Disabled);
            Vector3 a = ambUp * .5f + ambHz * .3f + ambDn * .2f + sunCol * .35f + Vector3.one * .0016f;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Gam(a); RenderSettings.fog = false;
            if (frame % 30 == 1) { FindMaps(b); stock.Hide(b); if (b.isHomeWorld && altitude < 60000) stock.SettlePaint(); }
            if (reading || frame % 8 != 0) return;
            atm.SetBuffer(kSkyAmb, PAmbientOut, ambient); atm.SetTexture(kSkyAmb, PTransLut, trans); atm.SetTexture(kSkyAmb, PMsLut, ms); atm.Dispatch(kSkyAmb, 1, 1, 1);
            reading = true;
            AsyncGPUReadback.Request(ambient, onAmb);
        }

        Color oldColor;
        void OnPostRender()
        {
            if (sun != null) sun.color = oldColor;
            if (hidWater && cam != null) { cam.cullingMask |= Water; hidWater = false; }
            GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredReflections, BuiltinShaderMode.UseCustom);
        }

        Matrix4x4 sunVp;
        // A square of tree shadows around the camera, stepped in whole texels so edges hold still while flying.
        void SunMap(Vector3d sunDir, Vector3d rel)
        {
            Vector3d x = Vector3d.Cross(sunDir, Math.Abs(sunDir.y) < .9 ? Vector3d.up : Vector3d.right).normalized, y = Vector3d.Cross(sunDir, x); double half = altitude < 450 ? 300 : altitude < 1200 ? 700 : 1400, texel = half * 2 / 2048; double sx = Vector3d.Dot(rel, x) % texel, sy = Vector3d.Dot(rel, y) % texel;
            var v = Matrix4x4.identity; v.SetRow(0, new Vector4((float)x.x, (float)x.y, (float)x.z, (float)sx)); v.SetRow(1, new Vector4((float)y.x, (float)y.y, (float)y.z, (float)sy)); v.SetRow(2, new Vector4((float)sunDir.x, (float)sunDir.y, (float)sunDir.z, 0));
            light.SetFloat(PTreeReach, (float)half * 1.4f); sunVp = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-(float)half, (float)half, -(float)half, (float)half, -1500, 1500), true) * v;
        }

        // Other worlds big enough to see get air too, and give up the stock rim while we draw it.
        void FarWorlds(CelestialBody here, int width)
        {
            int n = 0; float px = width * .5f * cam.projectionMatrix.m00; var bodies = FlightGlobals.Bodies; Vector3d camPos = transform.position, sunPos = Planetarium.fetch.Sun.position;
            for (int i = 0; i < bodies.Count && n < 6; i++)
            {
                var o = bodies[i]; if (o == here || !o.atmosphere) continue; Vector3d c = (o.position - camPos) / o.Radius; if (1 / c.magnitude * px < 1.5) continue;
                if (!far.TryGetValue(o, out var m)) far[o] = m = BodyModel.For(o); stock.HideRim(o); Vector3 k = (m.RayB + m.MieB * .6f) * (float)o.Radius; Vector3 s = (sunPos - o.position).normalized;
                farPos[n] = new Vector4((float)c.x, (float)c.y, (float)c.z, (float)(m.RayH / o.Radius)); farAir[n] = k; farSun[n++] = s;
            }
            comp.SetInt(PFarCount, n);
            if (n > 0) { comp.SetVectorArray(PFarPos, farPos); comp.SetVectorArray(PFarAir, farAir); comp.SetVectorArray(PFarSun, farSun); }
        }
        readonly Dictionary<CelestialBody, BodyModel> far = new Dictionary<CelestialBody, BodyModel>();

        /// <summary>The map draws planets without us, so it needs their stock air back.</summary>
        public void MapOpen(bool open) { if (open) stock.Restore(); else body = null; }

        void SetBody(CelestialBody b)
        {
            body = b; havePrev = false; if (b == null) return;
            model = BodyModel.For(b); Bind(atm);
            Run(atm, kTrans, POut, trans, 32, 16, 1);
            atm.SetTexture(kMs, PTransLut, trans); Run(atm, kMs, POut, ms, 4, 4, 1);
            if (model.CloudMap != null || model.CloudFaces != null)
            {
                var flat = model.CloudMap ?? Texture2D.blackTexture; var any = model.CloudFaces?[0] ?? model.CloudMap; clouds.SetTexture(kWeatherMap, "_PackMap", flat); int i = 0; foreach (var nm in new[] { "_FaceXp", "_FaceXn", "_FaceYp", "_FaceYn", "_FaceZp", "_FaceZn" }) clouds.SetTexture(kWeatherMap, nm, model.CloudFaces != null ? model.CloudFaces[i++] : flat);
                clouds.SetFloat("_PackCube", model.CloudFaces != null ? 1 : 0); clouds.SetVector("_PackMask", model.CloudMask); clouds.SetFloat("_PackAlpha", GraphicsFormatUtility.HasAlphaChannel(any.graphicsFormat) ? 1 : 0); Run(clouds, kWeatherMap, POut, weather, 256, 128, 1); packWeather = true;
            }
            else if (packWeather) { Run(clouds, kWeather, POut, weather, 256, 128, 1); packWeather = false; }
            FindMaps(b); stock.Restore(); stock.Hide(b);
        }

        Texture planetTex, planetNrm;

        readonly StockVisuals stock = new StockVisuals();

        // Other mods swap and unload these at any time, so look them up again now and then. Parallax parks the real map
        // under _ColorMap and leaves _MainTex plain white.
        void FindMaps(CelestialBody b)
        {
            planetTex = planetNrm = null;
            var r = b.scaledBody != null ? b.scaledBody.GetComponent<Renderer>() : null; if (r == null) return;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader.name.StartsWith("Scatterer/") || m.shader.name.StartsWith("EVE/")) continue;
                planetTex = m.HasProperty("_ColorMap") ? m.GetTexture("_ColorMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                planetNrm = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null; break;
            }
        }

        // Wave tiles are centimetres across on a planet 600 km wide: find the camera's place in each tile in double.
        void WaveOrigin(CelestialBody b, Vector3d camBody, QuaternionD rot)
        {
            Vector3d n = camBody.normalized, east = Vector3d.Cross(n, Vector3d.up).normalized, north = Vector3d.Cross(east, n);
            double x = Math.Atan2(n.z, n.x) * b.Radius * Math.Sqrt(Math.Max(0, 1 - n.y * n.y)), y = Math.Asin(n.y) * b.Radius;
            waveOrg[0] = Frac2(-x, y, 96); waveOrg[1] = Frac2(y, x, 341); waveOrg[2] = Frac2(-x * .8 - y * .6, -x * .6 + y * .8, 1733); waveOrg[3] = Frac2(-x * .8 + y * .6, x * .6 + y * .8, 16); waveOrg[4] = Frac2(-x * .825 + y * .565, x * .565 + y * .825, 2048);
            surf.SetVectorArray(PWaveOrg, waveOrg);
            surf.SetVector(PWaveU, (Vector3)(rot * east)); surf.SetVector(PWaveV, (Vector3)(rot * north));
        }
        static Vector4 Frac2(double u, double v, double tile) => new Vector4((float)(u / tile - Math.Floor(u / tile)), (float)(v / tile - Math.Floor(v / tile)), 0, 0);

        void Bind(ComputeShader cs)
        {
            cs.SetFloat(PR, (float)model.Radius); cs.SetFloat(PAtmH, Mathf.Max((float)model.AtmH, 1)); cs.SetFloat(PHasBody, model.AtmH > 0 ? 1 : 0);
            cs.SetVector(PRayB, model.AtmH > 0 ? model.RayB : Vector3.zero); cs.SetFloat(PRayHs, model.RayH);
            cs.SetVector(PMieB, model.AtmH > 0 ? model.MieB : Vector3.zero); cs.SetFloat(PMieHs, model.MieH); cs.SetVector(PMieA, model.AtmH > 0 ? model.MieA : Vector3.zero); cs.SetFloat(PMieG, model.MieG);
            cs.SetVector(POzB, model.AtmH > 0 ? model.OzB : Vector3.zero); cs.SetFloat(POzC, model.OzC); cs.SetFloat(POzW, model.OzW); cs.SetVector(PGround, model.Ground); cs.SetFloat(POcean, body.ocean ? 1 : 0);
        }

        static readonly RenderTargetIdentifier SceneDepth = BuiltinRenderTextureType.ResolvedDepth, Target = BuiltinRenderTextureType.CameraTarget;
        static readonly int Src = Id("_FirmSrc"), Dst = Id("_FirmDst"), Cl = Id("_FirmCloud"), Cd = Id("_FirmCloudDist"), Cr = Id("_FirmCloudRes"), Fire = Id("_FirmVol"), FireSmoke = Id("_FirmSmoke"), Class2 = Id("_FirmClassGround");
        static int Groups(int n) => (n + 7) / 8;

        void Temp(CommandBuffer c, int id, int w, int h, RenderTextureFormat f = RenderTextureFormat.ARGBHalf) =>
            c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, f, RenderTextureReadWrite.Linear, 1, true);

        void Luts(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, PTransLut, trans); c.SetComputeTextureParam(cs, k, PMsLut, ms); }

        void Noise(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, PBase, baseNoise); c.SetComputeTextureParam(cs, k, PDetail, detail); c.SetComputeTextureParam(cs, k, PWeatherTex, weather); }

        static readonly int Dir = Id("_FirmDirect"), Gi = Id("_FirmGi"), Gf = Id("_FirmGiF"), Shd = Id("_FirmShade"), S0 = Id("_FirmS0"), S1 = Id("_FirmS1"), S2 = Id("_FirmS2"), Class = Id("_FirmClass");

        void BuildLight(int w, int h, int lw, int lh, bool needSurf)
        {
            if (shadow == null || shadow.width != w || shadow.height != h || giHist == null || giHist.width != lw || giHist.height != lh)
            {
                if (shadow != null) shadow.Release(); shadow = Tex(w, h, RenderTextureFormat.R8);
                if (giHist != null) giHist.Release(); giHist = Tex(lw, lh, RenderTextureFormat.ARGBHalf);
                if (lowDepth != null) lowDepth.Release(); lowDepth = Tex(lw, lh, RenderTextureFormat.RFloat); lowDepth.filterMode = FilterMode.Point;
                shadowCopy.Clear(); shadowCopy.Blit(BuiltinRenderTextureType.CurrentActive, shadow);
            }
            begin.Clear(); begin.SetRenderTarget(shadow); begin.ClearRenderTarget(false, true, Color.white); begin.SetRenderTarget(Target);
            var c = lit; c.Clear();
            if (frame % 4 == 1 || !havePrev) // the sky changes slowly; the shadows and bounces that use it do not wait for it
            {
                Luts(c, light, kEnv); Noise(c, light, kEnv); c.SetComputeTextureParam(light, kEnv, POut, env); c.DispatchCompute(light, kEnv, 16, 16, 1); c.GenerateMips(env);
                c.SetComputeTextureParam(light, kEnvSh, PEnvTex, env); c.SetComputeBufferParam(light, kEnvSh, PShOut, sh); c.DispatchCompute(light, kEnvSh, 1, 1, 1);
            }
            Classify(c, Class, w, h);
            Temp(c, Dir, w, h, RenderTextureFormat.RGB111110Float); /* half the memory; nobody sees it directly */
            c.SetRenderTarget(Dir); // let go of the picture, so it can be read where it lies instead of from a copy
            int qw = (w + 3) / 4, qh = (h + 3) / 4; c.GetTemporaryRT(Shd, qw, qh, 0, FilterMode.Bilinear, RenderTextureFormat.R8, RenderTextureReadWrite.Linear, 1, true);
            c.GetTemporaryRT(S0, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, 1, true);
            c.GetTemporaryRT(S1, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGB2101010, RenderTextureReadWrite.Linear, 1, true);
            c.GetTemporaryRT(S2, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, 1, true);
            GBuf(c, kShade); Noise(c, light, kShade); c.SetComputeVectorParam(light, PLow, Size(qw, qh)); c.SetComputeTextureParam(light, kShade, PShadeOut, Shd); c.DispatchCompute(light, kShade, Groups(qw), Groups(qh), 1); c.SetComputeVectorParam(light, PLow, Size(lw, lh));
            GBuf(c, kDirect); c.SetComputeTextureParam(light, kDirect, PPlanetTex, planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeTextureParam(light, kDirect, PPlanetNrm, planetNrm != null ? planetNrm : Texture2D.grayTexture); c.SetComputeTextureParam(light, kDirect, PShadeTex, Shd); c.SetComputeTextureParam(light, kDirect, PTreeShadow, treeShadow); c.SetComputeTextureParam(light, kDirect, PSceneZ, SceneDepth); c.SetComputeTextureParam(light, kDirect, PS0Out, S0); c.SetComputeTextureParam(light, kDirect, PS1Out, S1); c.SetComputeTextureParam(light, kDirect, PS2Out, S2); Luts(c, light, kDirect); Noise(c, light, kDirect); c.SetComputeBufferParam(light, kDirect, PPlumes, fire.Plumes); c.SetComputeTextureParam(light, kDirect, PColor, Target); c.SetComputeTextureParam(light, kDirect, PShadow, shadow); c.SetComputeTextureParam(light, kDirect, POut, Dir); c.DispatchCompute(light, kDirect, Groups(w), Groups(h), 1);
            c.ReleaseTemporaryRT(Shd);
            Temp(c, Gi, lw, lh);
            GBuf(c, kGi); c.SetComputeTextureParam(light, kGi, PDirectTex, Dir); c.SetComputeTextureParam(light, kGi, PLowDepthOut, lowDepth); c.SetComputeTextureParam(light, kGi, POut, Gi); c.DispatchCompute(light, kGi, Groups(lw), Groups(lh), 1);
            Temp(c, Gf, lw, lh);
            GBuf(c, kGiFilter); c.SetComputeTextureParam(light, kGiFilter, PLowDepth, lowDepth); c.SetComputeTextureParam(light, kGiFilter, PGiTex, Gi); c.SetComputeTextureParam(light, kGiFilter, PGiHist, giHist); c.SetComputeTextureParam(light, kGiFilter, POut, Gf); c.DispatchCompute(light, kGiFilter, Groups(lw), Groups(lh), 1); c.CopyTexture(Gf, giHist);
            c.ReleaseTemporaryRT(Gi);
            Temp(c, Dst, w, h);
            GBuf(c, kCombine); c.SetComputeTextureParam(light, kCombine, PLowDepth, lowDepth); c.SetComputeTextureParam(light, kCombine, PS0, S0); c.SetComputeTextureParam(light, kCombine, PS1, S1); c.SetComputeTextureParam(light, kCombine, PS2, S2); Noise(c, light, kCombine); c.SetComputeTextureParam(light, kCombine, PDirectTex, Dir); c.SetComputeTextureParam(light, kCombine, PGiTex, Gf); c.SetComputeTextureParam(light, kCombine, PEnvTex, env); c.SetComputeBufferParam(light, kCombine, PSh, sh); c.SetComputeTextureParam(light, kCombine, POut, Dst); c.DispatchCompute(light, kCombine, Groups(w), Groups(h), 1);
            c.ReleaseTemporaryRT(S0); c.ReleaseTemporaryRT(S1); c.ReleaseTemporaryRT(S2); c.ReleaseTemporaryRT(Dir); c.ReleaseTemporaryRT(Gf); c.ReleaseTemporaryRT(Class);
            if (needSurf)
            {
                if (body.ocean && frame % (altitude > 8000 ? 32 : 2) == 1) { c.SetComputeTextureParam(surf, kWaves, POut, waves); c.DispatchCompute(surf, kWaves, 64, 64, 1); c.GenerateMips(waves); }
                Temp(c, Src, w, h);
                Luts(c, surf, kSurface); Noise(c, surf, kSurface); c.SetComputeTextureParam(surf, kSurface, PColor, Dst); c.SetComputeTextureParam(surf, kSurface, PWaveTex, waves); c.SetComputeTextureParam(surf, kSurface, PEnvTex, env); c.SetComputeTextureParam(surf, kSurface, PDepthTex, depth);
                c.SetComputeTextureParam(surf, kSurface, PPlanetTex, planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeTextureParam(surf, kSurface, PPlanetNrm, planetNrm != null ? planetNrm : Texture2D.grayTexture); c.SetComputeTextureParam(surf, kSurface, POut, Src); c.DispatchCompute(surf, kSurface, Groups(w), Groups(h), 1);
                c.ReleaseTemporaryRT(Dst); c.Blit(Src, Target); c.ReleaseTemporaryRT(Src);
            }
            else { c.Blit(Dst, Target); c.ReleaseTemporaryRT(Dst); }
        }

        float Veil => Cover > 0 && model.CloudMap == null && model.CloudFaces == null ? model.Ice : 0; // thin ice cloud, only where we make the weather ourselves
        float Cover => O.Clouds ? Mathf.Clamp(model.CloudCover * O.CloudCover, 0, .98f) : 0;
        void Classify(CommandBuffer c, int id, int w, int h)
        {
            c.GetTemporaryRT(id, w, h, 0, FilterMode.Point, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
            c.SetRenderTarget(id, Target); c.ClearRenderTarget(false, true, Color.clear);
            var mask = Loader.Instance.Mask; if (mask != null) for (int i = 0; i < 4; i++) c.DrawProcedural(Matrix4x4.identity, mask, i, MeshTopology.Triangles, 3);
        }

        // Plants grass on the ground just drawn and adds it to the same frame, before anything is lit.
        void BuildLawn(Matrix4x4 vp, CelestialBody b, float alt, int w, int h)
        {
            if (depth == null || depth.width != w || depth.height != h) { if (depth != null) depth.Release(); depth = Tex(w, h, RenderTextureFormat.RFloat); depth.filterMode = FilterMode.Point; lawnMrt[3] = depth; }
            var c = lawn; c.Clear(); c.Blit(SceneDepth, depth);
            var m = Loader.Instance; bool free = !m.GroundTaken, lush = free && O.Grass && m.Grass != null && b.atmosphere, stony = free && O.Stones && m.Stone != null, woods = free && O.Trees && m.Tree != null && b.atmosphere && b.ocean; if (alt > 20000 || !lush && !stony && !woods || b.pqsController == null) return;
            Classify(c, Class2, w, h);
            // Everything that settles on the ground must read it bare: trees choose their places first, stones land next, grass fills in last.
            if (woods) { c.SetComputeMatrixParam(grass, PSpotVP, vp); c.SetComputeVectorParam(grass, PGrassP, new Vector4(1400, 16384, 0, 0)); c.SetComputeBufferParam(grass, kSeed, PForest, forest); c.SetComputeBufferParam(grass, kSeed, PForestTag, forestTag); c.SetComputeTextureParam(grass, kSeed, PG0, BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(grass, kSeed, PG2, BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(grass, kSeed, PDepthTex, depth); c.SetComputeTextureParam(grass, kSeed, PClassTex, Class2); c.DispatchCompute(grass, kSeed, Groups(w / 3), Groups(h / 3), 1); }
            if (stony) Sow(c, kScatter, true, stones, stoneArgs, 144, vp, w, h); if (lush) Sow(c, kPlant, false, blades, bladeArgs, 15, vp, w, h);
            if (woods)
            {
                c.SetComputeIntParam(grass, PVerts, 1140); c.SetComputeIntParam(grass, PVertsFar, 204); c.SetComputeBufferParam(grass, kResetArgs, PArgs, treeArgs); c.DispatchCompute(grass, kResetArgs, 1, 1, 1);
                c.SetComputeVectorParam(grass, PGrassP, new Vector4(1400, 16384, 0, 0)); /* the grass has set its own reach since the trees were placed */ c.SetComputeMatrixParam(grass, PSpotVP, vp); c.SetComputeTextureParam(grass, kGrove, PDepthTex, depth); c.SetComputeBufferParam(grass, kGrove, PForest, forest); c.SetComputeBufferParam(grass, kGrove, PForestTag, forestTag); c.SetComputeBufferParam(grass, kGrove, PArgs, treeArgs); c.SetComputeBufferParam(grass, kGrove, PBlades, trees); c.DispatchCompute(grass, kGrove, 512, 1, 1);
                Draw(c, m.Tree, trees, treeArgs, vp, b); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 0, MeshTopology.Triangles, treeArgs, 16, farTrees);
                if (drawSun) { m.Tree.SetMatrix(PSunVP, sunVp); c.SetRenderTarget(treeShadow); c.ClearRenderTarget(true, true, Color.clear); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 1, MeshTopology.Triangles, treeArgs, 0); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 1, MeshTopology.Triangles, treeArgs, 16, farTrees); }
            }
            // Nearest cover first: what trees and rocks hide is then skipped, not painted and painted over.
            if (stony) Draw(c, m.Stone, stones, stoneArgs, vp, b); if (lush) { Draw(c, m.Grass, blades, bladeArgs, vp, b); c.DrawProceduralIndirect(Matrix4x4.identity, m.Grass, 0, MeshTopology.Triangles, bladeArgs, 16, farTrees); }
            c.ReleaseTemporaryRT(Class2);
            c.SetRenderTarget(Target);
        }

        void Sow(CommandBuffer c, int k, bool isScatter, ComputeBuffer store, ComputeBuffer args, int verts, Matrix4x4 vp, int w, int h)
        {
            c.SetComputeMatrixParam(grass, PSpotVP, vp); c.SetComputeIntParam(grass, PVerts, verts); c.SetComputeIntParam(grass, PVertsFar, isScatter ? 0 : 3); int step = 2; c.SetComputeIntParam(grass, PStep, step); c.SetComputeFloatParam(grass, PSlim, 11); c.SetComputeBufferParam(grass, kBegin, PArgs, args); c.SetComputeBufferParam(grass, kBegin, PClaims, claims); c.DispatchCompute(grass, kBegin, 4096, 1, 1);
            c.SetComputeVectorParam(grass, PGrassP, new Vector4(O.GrassRange, store.count, .2f, Mathf.Lerp(.45f, 1, O.Quality)));
            c.SetComputeBufferParam(grass, k, isScatter ? PRest : PRoot, isScatter ? rest : root); c.SetComputeBufferParam(grass, k, PArgs, args); c.SetComputeBufferParam(grass, k, PClaims, claims); c.SetComputeBufferParam(grass, k, PBlades, store); c.SetComputeTextureParam(grass, k, PG0, BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(grass, k, PG2, BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(grass, k, PDepthTex, depth); c.SetComputeTextureParam(grass, k, PClassTex, Class2);
            c.DispatchCompute(grass, k, Groups((w + 1) / 2), Groups(isScatter ? (h + 1) / 2 : h), 1);
            if (isScatter) { c.SetComputeBufferParam(grass, kStrew, PRest, rest); c.SetComputeTextureParam(grass, kStrew, PDepthTex, depth); c.SetComputeBufferParam(grass, kStrew, PArgs, args); c.SetComputeBufferParam(grass, kStrew, PBlades, store); c.DispatchCompute(grass, kStrew, 1024, 1, 1); }
        }

        void Draw(CommandBuffer c, Material m, ComputeBuffer store, ComputeBuffer args, Matrix4x4 vp, CelestialBody b)
        {
            var side = Vector3.Cross(transform.position - (Vector3)b.position, Vector3.up).normalized; m.SetMatrix(PGrassVP, vp); m.SetFloat(PGrassPx, cam.projectionMatrix.m11 * cam.pixelHeight); m.SetBuffer(PBlades, store); m.SetVector(PGrassWind, new Vector4(side.x, side.y, side.z, Time.time % 600));
            c.SetRenderTarget(lawnMrt, Target);
            c.DrawProceduralIndirect(Matrix4x4.identity, m, 0, MeshTopology.Triangles, args, 0);
        }

        void GBuf(CommandBuffer c, int k)
        {
            c.SetComputeTextureParam(light, k, PG0, BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(light, k, PG1, BuiltinRenderTextureType.GBuffer1); c.SetComputeTextureParam(light, k, PG2, BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(light, k, PDepthTex, depth); c.SetComputeTextureParam(light, k, PClassTex, Class);
        }

        void BuildAir(int w, int h, int lw, int lh, bool on, bool hasFx)
        {
            var c = air; c.Clear();
            if (on)
            {
                if (history == null || history.width != lw || history.height != lh) { if (history != null) history.Release(); history = Tex(lw, lh, RenderTextureFormat.ARGBHalf); clouds.SetVector(PCloudB, new Vector4(CloudSteps, 0, Veil, 160000)); }
                Temp(c, Cl, lw, lh); Temp(c, Cd, lw, lh, RenderTextureFormat.RFloat);
                Luts(c, clouds, kMarch);
                c.SetComputeTextureParam(clouds, kMarch, PBase, baseNoise); c.SetComputeTextureParam(clouds, kMarch, PDetail, detail); c.SetComputeTextureParam(clouds, kMarch, PWeatherTex, weather);
                c.SetComputeTextureParam(clouds, kMarch, PLowDepth, lowDepth); c.SetComputeTextureParam(clouds, kMarch, POut, Cl); c.SetComputeTextureParam(clouds, kMarch, POutDist, Cd);
                c.DispatchCompute(clouds, kMarch, Groups(lw), Groups(lh), 1);
                Temp(c, Cr, lw, lh);
                c.SetComputeTextureParam(clouds, kResolve, PCloud, Cl); c.SetComputeTextureParam(clouds, kResolve, PCloudDist, Cd); c.SetComputeTextureParam(clouds, kResolve, PHistory, history); c.SetComputeTextureParam(clouds, kResolve, POut, Cr);
                c.DispatchCompute(clouds, kResolve, Groups(lw), Groups(lh), 1); c.CopyTexture(Cr, history);
                c.ReleaseTemporaryRT(Cl); c.ReleaseTemporaryRT(Cd);
            }
            Temp(c, Dst, w, h); c.SetRenderTarget(Dst); // let go of Target before Compose reads it
            bool lowAir = model.AtmH > 0 && altitude < model.AtmH * .95; float reach = Mathf.Clamp((float)Math.Sqrt(2 * model.Radius * Math.Max(altitude, 0)) * 2.2f + 40000, 40000, 400000); c.SetComputeFloatParam(comp, PLowAir, lowAir ? 1 : 0); c.SetComputeFloatParam(comp, PAirFar, reach); c.SetComputeFloatParam(comp, PCloudOn, on ? 1 : 0);
            if (lowAir) { Luts(c, comp, kAirVol); c.SetComputeTextureParam(comp, kAirVol, PAirLOut, airL); c.SetComputeTextureParam(comp, kAirVol, PAirTOut, airT); c.DispatchCompute(comp, kAirVol, 6, 4, 1); Luts(c, comp, kAirSky); c.SetComputeTextureParam(comp, kAirSky, PSkyLOut, skyL); c.SetComputeTextureParam(comp, kAirSky, PSkyTOut, skyT); c.DispatchCompute(comp, kAirSky, 40, 23, 1); }
            c.SetComputeTextureParam(comp, kCompose, PWeatherTex, weather); c.SetComputeTextureParam(comp, kCompose, PPlanetTex, planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeFloatParam(comp, PCity, O.CityLights && body.isHomeWorld && planetTex != null ? .085f : 0); c.SetComputeTextureParam(comp, kCompose, PDetail, detail); c.SetComputeFloatParam(comp, PFrayH, on && altitude > model.CloudTop * 3 ? model.CloudTop : 0); c.SetComputeTextureParam(comp, kCompose, PAirL, airL); c.SetComputeTextureParam(comp, kCompose, PAirT, airT); c.SetComputeTextureParam(comp, kCompose, PSkyL, skyL); c.SetComputeTextureParam(comp, kCompose, PSkyT, skyT); Luts(c, comp, kCompose);
            c.SetComputeTextureParam(comp, kCompose, PColor, Target); c.SetComputeTextureParam(comp, kCompose, PCloud, on ? (RenderTargetIdentifier)Cr : Texture2D.blackTexture); c.SetComputeTextureParam(comp, kCompose, PDepthTex, depth); c.SetComputeTextureParam(comp, kCompose, PLowDepth, lowDepth); c.SetComputeTextureParam(comp, kCompose, POut, Dst);
            c.DispatchCompute(comp, kCompose, Groups(w), Groups(h), 1);
            if (on) c.ReleaseTemporaryRT(Cr);
            if (!hasFx) { c.Blit(Dst, Target); c.ReleaseTemporaryRT(Dst); return; }
            int sw = (lw * 2 + 2) / 3, sh2 = (lh * 2 + 2) / 3; Temp(c, FireSmoke, sw, sh2); Luts(c, fx, kSmoke); c.SetComputeTextureParam(fx, kSmoke, PBase, baseNoise); c.SetComputeTextureParam(fx, kSmoke, PDetail, detail); c.SetComputeTextureParam(fx, kSmoke, PDepthTex, depth); c.SetComputeBufferParam(fx, kSmoke, PPlumes, fire.Plumes); c.SetComputeBufferParam(fx, kSmoke, PPuffs, fire.Puffs); c.SetComputeBufferParam(fx, kSmoke, PSh, sh); c.SetComputeTextureParam(fx, kSmoke, POut, FireSmoke); c.DispatchCompute(fx, kSmoke, Groups(sw), Groups(sh2), 1);
            Temp(c, Fire, lw, lh); c.SetComputeTextureParam(fx, kVolumes, PGNorm, BuiltinRenderTextureType.GBuffer2); Luts(c, fx, kVolumes); c.SetComputeTextureParam(fx, kVolumes, PShallow, FireSmoke); c.SetComputeTextureParam(fx, kVolumes, PBase, baseNoise); c.SetComputeTextureParam(fx, kVolumes, PDetail, detail); c.SetComputeTextureParam(fx, kVolumes, PDepthTex, depth); c.SetComputeTextureParam(fx, kVolumes, PLowDepth, lowDepth); c.SetComputeBufferParam(fx, kVolumes, PPlumes, fire.Plumes); c.SetComputeBufferParam(fx, kVolumes, PPuffs, fire.Puffs); c.SetComputeBufferParam(fx, kVolumes, PSh, sh); c.SetComputeTextureParam(fx, kVolumes, POut, Fire); c.DispatchCompute(fx, kVolumes, Groups(lw), Groups(lh), 1);
            c.ReleaseTemporaryRT(FireSmoke);
            Temp(c, Src, w, h);
            c.SetComputeTextureParam(fx, kBlend, PBase, baseNoise); c.SetComputeTextureParam(fx, kBlend, PGNorm, BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(fx, kBlend, PDetail, detail); c.SetComputeBufferParam(fx, kBlend, PPlumes, fire.Plumes); c.SetComputeTextureParam(fx, kBlend, PColor, Dst); c.SetComputeTextureParam(fx, kBlend, PVol, Fire); c.SetComputeTextureParam(fx, kBlend, PDepthTex, depth); c.SetComputeTextureParam(fx, kBlend, PLowDepth, lowDepth); c.SetComputeTextureParam(fx, kBlend, POut, Src); c.DispatchCompute(fx, kBlend, Groups(w), Groups(h), 1);
            c.ReleaseTemporaryRT(Fire); c.ReleaseTemporaryRT(Dst); c.Blit(Src, Target); c.ReleaseTemporaryRT(Src);
        }

        void OnDestroy()
        {
            OnPostRender(); stock.Restore(); if (ssr != null) ssr.enabled = true;
            if (sun != null) sun.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy);
            if (cam != null) { cam.RemoveCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.RemoveCommandBuffer(CameraEvent.BeforeLighting, lawn); cam.RemoveCommandBuffer(CameraEvent.AfterLighting, lit); cam.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, air); }
            foreach (var t in new[] { trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves, depth, lowDepth, airL, airT, skyL, skyT, treeShadow }) if (t != null) t.Release();
            AsyncGPUReadback.WaitAllRequests(); ambient?.Release(); fire.Release(); blades?.Release(); bladeArgs?.Release(); claims?.Release(); stones?.Release(); rest?.Release(); root?.Release(); stoneArgs?.Release(); trees?.Release(); treeArgs?.Release(); forest?.Release(); forestTag?.Release(); lawn?.Release(); sh?.Release(); begin?.Release(); lit?.Release(); shadowCopy?.Release(); air?.Release();
        }
    }
}
