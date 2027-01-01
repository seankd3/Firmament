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
        ComputeShader atm, clouds, comp, light, surf; ComputeShader[] all;
        public static float Swell = 6f; public static Vector4 LightP = new Vector4(1f, 1.25f, .9f, .004f); // GI strength, AO power, GI history, night floor
        RenderTexture trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves, depth, airL, airT, skyL, skyT, treeShadow;
        ComputeBuffer ambient, sh;
        BodyModel model; CelestialBody body;
        Matrix4x4 prevVp; Vector3d prevCamBody; QuaternionD prevRot; bool havePrev;
        Vector3 prevCamV; Vector3 ambUp, ambHz, ambDn; int frame; bool reading;
        const int Mips = 7;

        const int Water = 1 << 4; bool hidWater; MonoBehaviour ssr; double lastUt, altitude; bool packWeather;

        void Awake()
        {
            cam = GetComponent<Camera>();
            var s = Loader.Instance.Shaders; atm = s["atmosphere"]; clouds = s["clouds"]; comp = s["composite"]; light = s["lighting"]; surf = s["surface"]; fx = s["fx"]; grass = s["grass"]; all = new[] { atm, clouds, comp, light, surf, fx, grass };
            blades = new ComputeBuffer(MaxBlades, 48); bladeArgs = new ComputeBuffer(8, 4, ComputeBufferType.IndirectArguments); bladeArgs.SetData(new uint[] { 15, 0, 0, 0, 3, 0, 0, 0 }); claims = new ComputeBuffer(262144, 4); trees = new ComputeBuffer(16384, 48); forest = new ComputeBuffer(32768, 36); forestTag = new ComputeBuffer(32768, 4); forestTag.SetData(new uint[32768]); treeArgs = new ComputeBuffer(8, 4, ComputeBufferType.IndirectArguments); treeArgs.SetData(new uint[] { 600, 0, 0, 0, 204, 0, 0, 0 }); farTrees = new MaterialPropertyBlock(); farTrees.SetFloat("_TreeFar", 1);
            stones = new ComputeBuffer(40000, 48); root = new ComputeBuffer(262144, 16); rest = new ComputeBuffer(131072, 16); rest.SetData(new Vector4[131072]); root.SetData(new Vector4[262144]); stoneArgs = new ComputeBuffer(4, 4, ComputeBufferType.IndirectArguments); stoneArgs.SetData(new uint[] { 144, 0, 0, 0 }); lawn = new CommandBuffer { name = "Firmament grass" }; cam.AddCommandBuffer(CameraEvent.BeforeLighting, lawn);
            waves = Tex(512, 512, RenderTextureFormat.ARGBHalf, true); waves.wrapMode = TextureWrapMode.Repeat; waves.filterMode = FilterMode.Trilinear; waves.anisoLevel = 8;
            trans = Tex(256, 128, RenderTextureFormat.ARGBHalf); ms = Tex(32, 32, RenderTextureFormat.ARGBHalf);
            weather = Tex(2048, 1024, RenderTextureFormat.ARGBHalf); weather.wrapModeU = TextureWrapMode.Repeat;
            env = Tex(128, 128, RenderTextureFormat.ARGBHalf, true); sh = new ComputeBuffer(4, 16); sh.SetData(new Vector4[4]);
            airL = Vol(48, 32, 32); airT = Vol(48, 32, 32); skyL = Tex(320, 180, RenderTextureFormat.ARGBHalf); skyT = Tex(320, 180, RenderTextureFormat.ARGBHalf);
            treeShadow = new RenderTexture(2048, 2048, 16, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; treeShadow.Create();
            baseNoise = Vol(128); detail = Vol(32);
            Run(clouds, "BaseNoise", "_Out3", baseNoise, 32, 32, 32); Run(clouds, "DetailNoise", "_Out3", detail, 8, 8, 8); Run(clouds, "Weather", "_Out", weather, 256, 128, 1);
            ambient = new ComputeBuffer(4, 16); ambient.SetData(new Vector4[4]);
            air = new CommandBuffer { name = "Firmament air" };
            begin = new CommandBuffer { name = "Firmament begin" }; lit = new CommandBuffer { name = "Firmament light" }; shadowCopy = new CommandBuffer { name = "Firmament sun shadow" };
            cam.AddCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.AddCommandBuffer(CameraEvent.AfterLighting, lit);
            cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, air);
        }

        static RenderTexture Tex(int w, int h, RenderTextureFormat f, bool mips = false) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { useMipMap = mips, autoGenerateMips = false, enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static RenderTexture Vol(int n) => Vol(n, n, n);
        static RenderTexture Vol(int x, int y, int z) { var t = new RenderTexture(x, y, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = z, enableRandomWrite = true, wrapMode = x == z ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static void Run(ComputeShader cs, string kernel, string name, RenderTexture target, int x, int y, int z) { int k = cs.FindKernel(kernel); cs.SetTexture(k, name, target); cs.Dispatch(k, x, y, z); }

        void OnPreCull()
        {
            frame++;
            var b = FlightGlobals.currentMainBody ?? Planetarium.fetch?.Home;
            if (b != body) SetBody(b);
            if (b == null) return;
            // Our sea replaces the stock one for this camera only, so buoyancy and other views keep working.
            if (b.ocean && (cam.cullingMask & Water) != 0) { cam.cullingMask &= ~Water; hidWater = true; }
            if (ssr == null && frame % 60 == 1) ssr = GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "ScreenSpaceReflections"); if (ssr != null && ssr.enabled) ssr.enabled = false;
            // Jumps in time or a new light angle make last frame's clouds and bounced light wrong.
            double ut = Planetarium.GetUniversalTime(); if (Math.Abs(ut - lastUt) > 30) havePrev = false; lastUt = ut;
            foreach (var c in Camera.allCameras) if (c.name == "GalaxyCamera" || c.name == "Camera ScaledSpace" || c == cam) c.allowHDR = true;

            // At the Space Center body.position lags the scene; the transform is what is actually drawn.
            Vector3d centre = HighLogic.LoadedScene == GameScenes.SPACECENTER ? (Vector3d)b.bodyTransform.position : b.position;
            Vector3d rel = (Vector3d)transform.position - centre; double r = rel.magnitude; Vector3d up = rel / r;
            Vector3d toSun = (Planetarium.fetch.Sun.position - (Vector3d)transform.position).normalized;
            QuaternionD rot = b.bodyTransform.rotation, inv = QuaternionD.Inverse(rot); Vector3d camBody = inv * rel;
            double h = r - b.Radius, sunMu = Vector3d.Dot(up, toSun);
            Vector3 sun = model.SunAt(h, sunMu);

            float soft = CloudScale * Mathf.Min(1, Sharp / cam.pixelHeight); // cloud, smoke and bounced light are soft: past this many lines a bigger screen adds cost and nothing to see
            int w = cam.pixelWidth, ht = cam.pixelHeight, lw = Mathf.CeilToInt(w * soft), lh = Mathf.CeilToInt(ht * soft);
            var proj = cam.nonJitteredProjectionMatrix; float tx = 1 / proj.m00, ty = 1 / proj.m11;
            Vector3 f = transform.forward, rx = transform.right * tx, ry = transform.up * ty;
            // Upscalers shift the image by part of a pixel each frame; our rays must shift with it or edges shimmer.
            var jit = cam.projectionMatrix; Vector3 rayO = f + rx * (jit.m02 - proj.m02 - 1) + ry * (jit.m12 - proj.m12 - 1);
            float n = cam.nearClipPlane, fr = cam.farClipPlane;
            foreach (var cs in all)
            {
                cs.SetVector("_Size", Size(w, ht)); cs.SetVector("_Low", Size(lw, lh));
                cs.SetVector("_ZP", new Vector4((fr - n) / (n * fr), 1 / fr));
                cs.SetVector("_RayO", rayO); cs.SetVector("_RayX", rx * 2); cs.SetVector("_RayY", ry * 2);
                cs.SetVector("_Up", (Vector3)up); cs.SetVector("_SunDir", (Vector3)toSun);
                cs.SetFloat("_CamH", (float)h); cs.SetFloat("_SunE", SunE); cs.SetFloat("_Frame", frame); cs.SetFloat("_Time", Time.time);
                cs.SetMatrix("_ToBody", Matrix4x4.Rotate(inv)); cs.SetVector("_BodyCam", (Vector3)(camBody / r));
                cs.SetVector("_AmbUp", ambUp); cs.SetVector("_AmbHz", ambHz);
                Bind(cs);
            }
            { var av = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null; var rp = av != null ? av.rootPart : null; float far = 0; if (rp != null) foreach (var p in av.parts) far = Mathf.Max(far, (p.transform.position - rp.transform.position).magnitude + 4); light.SetFloat("_ShipR", far); if (rp != null) light.SetMatrix("_Ship", rp.transform.worldToLocalMatrix * Matrix4x4.Translate(transform.position)); }
            light.SetVector("_LightP", LightP); light.SetFloat("_Reach", 1.6f); light.SetFloat("_Calm", model.Calm); foreach (var cs in new[] { light, surf }) cs.SetVector("_Proj", new Vector4(proj.m00, proj.m11)); light.SetMatrix("_ViewRot", Matrix4x4.Scale(new Vector3(1, 1, 1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation)));
            clouds.SetVector("_CloudA", new Vector4(model.CloudBottom, model.CloudTop, Cover, model.CloudDensity));
            clouds.SetVector("_CloudB", new Vector4(CloudSteps, havePrev ? CloudHistory : 0, Veil, 160000)); clouds.SetVector("_CloudTint", model.CloudTint); light.SetVector("_CloudTint", model.CloudTint);
            foreach (var cs in new[] { light, surf }) cs.SetVector("_CloudA", new Vector4(model.CloudBottom, model.CloudTop, Cover, model.CloudDensity));
            double wind = Planetarium.GetUniversalTime() * 6 % 11000000; foreach (var cs in new[] { clouds, light, surf }) cs.SetVector("_Wind", new Vector2((float)wind, (float)(wind * .3)));
            // Reproject through the planet-fixed frame so clouds stay put while the vessel and floating origin move.
            Vector3 move = prevRot * (camBody - prevCamBody);
            var world = Matrix4x4.TRS(move, prevRot * inv, Vector3.one); clouds.SetMatrix("_Reproj", prevVp * world);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation));
            // Bounced light follows whatever fills the frame: the ground when parked, the vessel once it is moving.
            var v = FlightGlobals.ActiveVessel; bool fast = v != null && v.srfSpeed > 25; Vector3 camV = v != null ? transform.position - v.transform.position : Vector3.zero;
            light.SetMatrix("_Reproj", fast ? prevVp * Matrix4x4.Translate(camV - prevCamV) : prevVp * world); prevCamV = camV;
            var gpu = GL.GetGPUProjectionMatrix(cam.projectionMatrix, true) * view;
            prevVp = proj * view; prevRot = rot; prevCamBody = camBody; havePrev = true;
            foreach (var cs in new[] { surf, comp }) { cs.SetVector("_WaterDeep", model.WaterDeep); cs.SetVector("_WaterAbs", model.WaterAbs); } surf.SetFloat("_WaveAmp", Swell); surf.SetFloat("_MapWidth", planetTex != null ? planetTex.width : 1); light.SetFloat("_MapWidth", planetTex != null ? planetTex.width : 1); WaveOrigin(b, camBody, rot, (Vector3)up); surf.SetFloat("_HasMap", planetTex != null ? 1 : 0); light.SetFloat("_HasMap", planetTex == null ? 0 : Streaky.Contains(body.bodyName) ? 1 : .5f); /* half: keep the terrain, add only the small craters and hills */ /* the stock worlds whose ground is streaky from orbit; elsewhere the terrain is sharper than the map */ surf.SetFloat("_Time", Time.time % 3600);
            comp.SetFloat("_SunAng", (float)(Planetarium.fetch.Sun.Radius / (Planetarium.fetch.Sun.position - (Vector3d)transform.position).magnitude) * .62f);
                        Vector4 Tile(double n) => new Vector4((float)(camBody.x / n - Math.Floor(camBody.x / n)), (float)(camBody.y / n - Math.Floor(camBody.y / n)), (float)(camBody.z / n - Math.Floor(camBody.z / n)), 0);
            light.SetVectorArray("_DetOrg", new[] { Tile(1.3), Tile(9.7), Tile(61) }); light.SetFloat("_DetailOn", O.GroundDetail && !Loader.Instance.GroundTaken ? 1 : 0);
            bool flight = HighLogic.LoadedScene == GameScenes.FLIGHT; if (flight && O.Exhaust) fire.Update(b, centre, rot, transform.position, (Vector3)up); else fire.Off();
            foreach (var cs in new[] { light, fx }) { cs.SetInt("_PlumeCount", fire.PlumeCount); cs.SetInt("_PuffCount", fire.PuffCount); cs.SetVector("_PlasmaA", fire.PlasmaA); cs.SetVector("_PlasmaB", flight && O.Exhaust ? fire.PlasmaB : Vector4.zero); cs.SetVector("_PlasmaC", fire.PlasmaC); } fx.SetFloat("_Clock", Time.time % 600); fx.SetVector("_SmokeAt", fire.SmokeAt); fx.SetFloat("_Shimmer", O.Shimmer);
            // Cells must keep their identity as the camera moves, so the origin wraps far outside the range of the grass.
            const double wrap = 5570.56;
            // Remembered trees and rocks survive the wrap, but not a change of world or a leap to another place on it.
            if (b.flightGlobalsIndex != wrapped || (camBody - rootedAt).magnitude > 1500) { wrapped = b.flightGlobalsIndex; forestTag.SetData(new uint[32768]); rest.SetData(new Vector4[131072]); root.SetData(new Vector4[262144]); } rootedAt = camBody;
            Vector3 ksc = b.isHomeWorld && SpaceCenter.Instance != null ? SpaceCenter.Instance.transform.position - transform.position : Vector3.one * 1e7f; grass.SetFloat("_Palms", b.isHomeWorld ? 1 : 0); grass.SetVector("_Clear", new Vector4(ksc.x, ksc.y, ksc.z, 2600));
            Vector3 cells = new Vector3((float)(camBody.x - Math.Floor(camBody.x / wrap) * wrap), (float)(camBody.y - Math.Floor(camBody.y / wrap) * wrap), (float)(camBody.z - Math.Floor(camBody.z / wrap) * wrap)); grass.SetVector("_GrassOrg", cells); bool tufts = O.Grass && !Loader.Instance.GroundTaken && b.isHomeWorld && Loader.Instance.Grass != null; light.SetVector("_Dune", new Vector4(cells.x, cells.y, cells.z, tufts ? 1 : 0)); light.SetFloat("_GrassFar", O.GrassRange);
             comp.SetFloat("_SunVis", Occluded(toSun) ? 0 : 1);

            // The sun hardly moves between frames, so the map of tree shadows is drawn on every second one and slid along with the camera on the other.
            drawSun = frame % 2 == 0 || !havePrev || (camBody - sunAt).magnitude > 40; if (drawSun) { SunMap(toSun, rel); sunAt = camBody; } light.SetMatrix("_TreeVP", sunVp * Matrix4x4.Translate((Vector3)(rot * (camBody - sunAt)))); light.SetFloat("_TreeShadowOn", O.Trees && !Loader.Instance.GroundTaken && b.atmosphere && b.ocean && h < 20000 && Loader.Instance.Tree != null ? 1 : 0); FarWorlds(b, w);
            BuildLawn(gpu, b, (float)h, w, ht);
            altitude = h; LightScene(b, sun, (float)h);
            BuildLight(w, ht, lw, lh); BuildAir(w, ht, lw, lh);
        }

        static Vector4 Size(int w, int h) => new Vector4(w, h, 1f / w, 1f / h);
        static float Gam(float x) => Mathf.Pow(Mathf.Max(x, 0), 1 / 2.2f);
        static Color Gam(Vector3 c) => new Color(Gam(c.x), Gam(c.y), Gam(c.z));

        bool Occluded(Vector3d toSun)
        {
            foreach (var o in FlightGlobals.Bodies)
            {
                if (o == Planetarium.fetch.Sun) continue;
                Vector3d v = o.position - (Vector3d)transform.position; double t = Vector3d.Dot(v, toSun);
                if (t > 0 && (v - toSun * t).sqrMagnitude < o.Radius * o.Radius) return true;
            }
            return false;
        }

        // Objects Unity lights get the same reddened sun and sky colour the air is drawn with.
        void LightScene(CelestialBody b, Vector3 sun, float h)
        {
            // We light the G-buffer ourselves; Unity's sun stays barely on so it still renders the shadow map we read.
            var l = Sun.Instance?.sunLight;
            if (l != this.sun) { if (this.sun != null) this.sun.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy); this.sun = l; if (l != null) l.AddCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy); }
            if (l != null) { oldColor = Gam(sun); l.color = new Color(.004f, .004f, .004f); l.intensity = 1; }
            GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredReflections, BuiltinShaderMode.Disabled);
            Vector3 a = ambUp * .5f + ambHz * .3f + ambDn * .2f + sun * .35f * Mathf.Clamp01(1) + Vector3.one * .0016f;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Gam(a); RenderSettings.fog = false;
                        if (frame % 30 == 1) { FindMaps(b); stock.Hide(b); if (b.isHomeWorld && altitude < 60000) stock.SettlePaint(); }
            if (reading || frame % 8 != 0) return;
            int k = atm.FindKernel("SkyAmbient"); atm.SetBuffer(k, "_AmbientOut", ambient); atm.SetTexture(k, "_TransLut", trans); atm.SetTexture(k, "_MsLut", ms); atm.Dispatch(k, 1, 1, 1);
            reading = true;
            AsyncGPUReadback.Request(ambient, q => { reading = false; if (q.hasError) return; var d = q.GetData<Vector4>(); ambUp = d[0]; ambHz = d[1]; ambDn = d[2]; });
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
        void SunMap(Vector3d sun, Vector3d rel)
        {
            Vector3d x = Vector3d.Cross(sun, Math.Abs(sun.y) < .9 ? Vector3d.up : Vector3d.right).normalized, y = Vector3d.Cross(sun, x); double half = altitude < 450 ? 300 : altitude < 1200 ? 700 : 1400 /* looking down from higher up, the woods are farther off and still need shade beneath them */, texel = half * 2 / 2048; double sx = Vector3d.Dot(rel, x) % texel, sy = Vector3d.Dot(rel, y) % texel;
            var v = Matrix4x4.identity; v.SetRow(0, new Vector4((float)x.x, (float)x.y, (float)x.z, (float)sx)); v.SetRow(1, new Vector4((float)y.x, (float)y.y, (float)y.z, (float)sy)); v.SetRow(2, new Vector4((float)sun.x, (float)sun.y, (float)sun.z, 0));
            light.SetFloat("_TreeReach", (float)half * 1.4f); sunVp = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-(float)half, (float)half, -(float)half, (float)half, -1500, 1500), true) * v;
        }

        // Other worlds big enough to see get air too, and give up the stock rim while we draw it.
        void FarWorlds(CelestialBody here, int width)
        {
            var pos = new Vector4[6]; var airs = new Vector4[6]; var suns = new Vector4[6]; int n = 0; float px = width * .5f * cam.projectionMatrix.m00;
            foreach (var o in FlightGlobals.Bodies)
            {
                if (o == here || !o.atmosphere || n == 6) continue; Vector3d c = (o.position - (Vector3d)transform.position) / o.Radius; if (1 / c.magnitude * px < 1.5) continue;
                if (!far.TryGetValue(o, out var m)) far[o] = m = BodyModel.For(o); stock.HideRim(o); Vector3 k = (m.RayB + m.MieB * .6f) * (float)o.Radius; Vector3 s = ((Planetarium.fetch.Sun.position - o.position).normalized);
                pos[n] = new Vector4((float)c.x, (float)c.y, (float)c.z, (float)(m.RayH / o.Radius)); airs[n] = k; suns[n++] = s;
            }
            comp.SetVectorArray("_FarPos", pos); comp.SetVectorArray("_FarAir", airs); comp.SetVectorArray("_FarSun", suns); comp.SetInt("_FarCount", n);
        }
        readonly System.Collections.Generic.Dictionary<CelestialBody, BodyModel> far = new System.Collections.Generic.Dictionary<CelestialBody, BodyModel>();

        /// <summary>The map draws planets without us, so it needs their stock air back.</summary>
        public void MapOpen(bool open) { if (open) stock.Restore(); else body = null; }

        void SetBody(CelestialBody b)
        {
            body = b; havePrev = false; if (b == null) return;
            model = BodyModel.For(b); Bind(atm);
            Run(atm, "Transmittance", "_Out", trans, 32, 16, 1);
            int k = atm.FindKernel("MultiScatter"); atm.SetTexture(k, "_TransLut", trans); Run(atm, "MultiScatter", "_Out", ms, 4, 4, 1);
            if (model.CloudMap != null || model.CloudFaces != null)
            {
                int w = clouds.FindKernel("WeatherFromMap"); var flat = model.CloudMap ?? Texture2D.blackTexture; var any = model.CloudFaces?[0] ?? model.CloudMap; clouds.SetTexture(w, "_PackMap", flat); int i = 0; foreach (var n in new[] { "_FaceXp", "_FaceXn", "_FaceYp", "_FaceYn", "_FaceZp", "_FaceZn" }) clouds.SetTexture(w, n, model.CloudFaces != null ? model.CloudFaces[i++] : flat);
                clouds.SetFloat("_PackCube", model.CloudFaces != null ? 1 : 0); clouds.SetVector("_PackMask", model.CloudMask); clouds.SetFloat("_PackAlpha", GraphicsFormatUtility.HasAlphaChannel(any.graphicsFormat) ? 1 : 0); Run(clouds, "WeatherFromMap", "_Out", weather, 256, 128, 1); packWeather = true; }
            else if (packWeather) { Run(clouds, "Weather", "_Out", weather, 256, 128, 1); packWeather = false; }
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
        void WaveOrigin(CelestialBody b, Vector3d camBody, QuaternionD rot, Vector3 up)
        {
            Vector3d n = camBody.normalized, east = Vector3d.Cross(n, Vector3d.up).normalized, north = Vector3d.Cross(east, n);
            double x = Math.Atan2(n.z, n.x) * b.Radius * Math.Sqrt(Math.Max(0, 1 - n.y * n.y)), y = Math.Asin(n.y) * b.Radius;
            Vector4 F(double u, double v, double tile) => new Vector4((float)(u / tile - Math.Floor(u / tile)), (float)(v / tile - Math.Floor(v / tile)), 0, 0);
            surf.SetVectorArray("_WaveOrg", new[] { F(-x, y, 96), F(y, x, 341), F(-x * .8 - y * .6, -x * .6 + y * .8, 1733), F(-x * .8 + y * .6, x * .6 + y * .8, 16), F(-x * .825 + y * .565, x * .565 + y * .825, 2048) });
            surf.SetVector("_WaveU", (Vector3)(rot * east)); surf.SetVector("_WaveV", (Vector3)(rot * north));
        }

        void Bind(ComputeShader cs)
        {
            cs.SetFloat("_R", (float)model.Radius); cs.SetFloat("_AtmH", Mathf.Max((float)model.AtmH, 1)); cs.SetFloat("_HasBody", model.AtmH > 0 ? 1 : 0);
            cs.SetVector("_RayB", model.AtmH > 0 ? model.RayB : Vector3.zero); cs.SetFloat("_RayHs", model.RayH);
            cs.SetVector("_MieB", model.AtmH > 0 ? model.MieB : Vector3.zero); cs.SetFloat("_MieHs", model.MieH); cs.SetVector("_MieA", model.AtmH > 0 ? model.MieA : Vector3.zero); cs.SetFloat("_MieG", model.MieG);
            cs.SetVector("_OzB", model.AtmH > 0 ? model.OzB : Vector3.zero); cs.SetFloat("_OzC", model.OzC); cs.SetFloat("_OzW", model.OzW); cs.SetVector("_Ground", model.Ground); cs.SetFloat("_Ocean", body.ocean ? 1 : 0);
        }

        static readonly RenderTargetIdentifier SceneDepth = BuiltinRenderTextureType.ResolvedDepth, Target = BuiltinRenderTextureType.CameraTarget;
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int Src = Id("_FirmSrc"), Dst = Id("_FirmDst"), Cl = Id("_FirmCloud"), Cd = Id("_FirmCloudDist"), Cr = Id("_FirmCloudRes"), Fire = Id("_FirmVol"), FireSmoke = Id("_FirmSmoke"), Class2 = Id("_FirmClassGround");
        static int Groups(int n) => (n + 7) / 8;

        void Temp(CommandBuffer c, int id, int w, int h, RenderTextureFormat f = RenderTextureFormat.ARGBHalf) =>
            c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, f, RenderTextureReadWrite.Linear, 1, true);

        void Luts(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, "_TransLut", trans); c.SetComputeTextureParam(cs, k, "_MsLut", ms); }

        void Noise(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, "_Base", baseNoise); c.SetComputeTextureParam(cs, k, "_Detail", detail); c.SetComputeTextureParam(cs, k, "_WeatherTex", weather); }

        static readonly int Dir = Id("_FirmDirect"), Gi = Id("_FirmGi"), Gf = Id("_FirmGiF"), Shd = Id("_FirmShade"), S0 = Id("_FirmS0"), S1 = Id("_FirmS1"), S2 = Id("_FirmS2"), Class = Id("_FirmClass");

        void BuildLight(int w, int h, int lw, int lh)
        {
            if (shadow == null || shadow.width != w || shadow.height != h || giHist.width != lw || giHist.height != lh)
            {
                if (shadow != null) shadow.Release(); shadow = Tex(w, h, RenderTextureFormat.R8);
                if (giHist != null) giHist.Release(); giHist = Tex(lw, lh, RenderTextureFormat.ARGBHalf);
                shadowCopy.Clear(); shadowCopy.Blit(BuiltinRenderTextureType.CurrentActive, shadow);
            }
            begin.Clear(); begin.SetRenderTarget(shadow); begin.ClearRenderTarget(false, true, Color.white); begin.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            var c = lit; c.Clear(); Temp(c, Src, w, h); Temp(c, Dir, w, h, RenderTextureFormat.RGB111110Float); /* half the memory; nobody sees it directly */ Temp(c, Gi, lw, lh); Temp(c, Gf, lw, lh); Temp(c, Dst, w, h);
            int k;
            if (frame % 4 == 1 || !havePrev) // the sky changes slowly; the shadows and bounces that use it do not wait for it
            {
            k = light.FindKernel("Env"); Luts(c, light, k); Noise(c, light, k); c.SetComputeTextureParam(light, k, "_Out", env); c.DispatchCompute(light, k, 16, 16, 1); c.GenerateMips(env);
            k = light.FindKernel("EnvSh"); c.SetComputeTextureParam(light, k, "_EnvTex", env); c.SetComputeBufferParam(light, k, "_ShOut", sh); c.DispatchCompute(light, k, 1, 1, 1);
            }
            Classify(c, Class, w, h);
            c.SetRenderTarget(Dir); // let go of the picture, so it can be read where it lies instead of from a copy
            int qw = (w + 3) / 4, qh = (h + 3) / 4; c.GetTemporaryRT(Shd, qw, qh, 0, FilterMode.Bilinear, RenderTextureFormat.R8, RenderTextureReadWrite.Linear, 1, true);
            foreach (int id in new[] { S0, S1, S2 }) c.GetTemporaryRT(id, w, h, 0, FilterMode.Point, id == S1 ? RenderTextureFormat.ARGB2101010 : RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, 1, true);
            k = GBuf(c, "Shade"); Noise(c, light, k); c.SetComputeVectorParam(light, "_Low", Size(qw, qh)); c.SetComputeTextureParam(light, k, "_ShadeOut", Shd); c.DispatchCompute(light, k, Groups(qw), Groups(qh), 1); c.SetComputeVectorParam(light, "_Low", Size(lw, lh));
            k = GBuf(c, "Direct"); c.SetComputeTextureParam(light, k, "_PlanetTex", planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeTextureParam(light, k, "_PlanetNrm", planetNrm != null ? planetNrm : Texture2D.grayTexture); c.SetComputeTextureParam(light, k, "_ShadeTex", Shd); c.SetComputeTextureParam(light, k, "_TreeShadow", treeShadow); c.SetComputeTextureParam(light, k, "_SceneZ", SceneDepth); c.SetComputeTextureParam(light, k, "_S0Out", S0); c.SetComputeTextureParam(light, k, "_S1Out", S1); c.SetComputeTextureParam(light, k, "_S2Out", S2); Luts(c, light, k); Noise(c, light, k); c.SetComputeBufferParam(light, k, "_Plumes", fire.Plumes); c.SetComputeTextureParam(light, k, "_Color", Target); c.SetComputeTextureParam(light, k, "_Shadow", shadow); c.SetComputeTextureParam(light, k, "_Out", Dir); c.DispatchCompute(light, k, Groups(w), Groups(h), 1);
            k = GBuf(c, "Gi"); c.SetComputeTextureParam(light, k, "_DirectTex", Dir); c.SetComputeTextureParam(light, k, "_Out", Gi); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1);
            k = GBuf(c, "GiFilter"); c.SetComputeTextureParam(light, k, "_GiTex", Gi); c.SetComputeTextureParam(light, k, "_GiHist", giHist); c.SetComputeTextureParam(light, k, "_Out", Gf); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1); c.CopyTexture(Gf, giHist);
            k = GBuf(c, "Combine"); c.SetComputeTextureParam(light, k, "_S0", S0); c.SetComputeTextureParam(light, k, "_S1", S1); c.SetComputeTextureParam(light, k, "_S2", S2); Noise(c, light, k); c.SetComputeTextureParam(light, k, "_DirectTex", Dir); c.SetComputeTextureParam(light, k, "_GiTex", Gf); c.SetComputeTextureParam(light, k, "_EnvTex", env); c.SetComputeBufferParam(light, k, "_Sh", sh); c.SetComputeTextureParam(light, k, "_Out", Dst); c.DispatchCompute(light, k, Groups(w), Groups(h), 1);
            if (body.ocean && frame % (altitude > 8000 ? 32 : 2) == 1) { k = surf.FindKernel("Waves"); c.SetComputeTextureParam(surf, k, "_Out", waves); c.DispatchCompute(surf, k, 64, 64, 1); c.GenerateMips(waves); }
            k = surf.FindKernel("Surface"); Luts(c, surf, k); Noise(c, surf, k); c.SetComputeTextureParam(surf, k, "_Color", Dst); c.SetComputeTextureParam(surf, k, "_WaveTex", waves); c.SetComputeTextureParam(surf, k, "_EnvTex", env); c.SetComputeTextureParam(surf, k, "_DepthTex", depth);
            c.SetComputeTextureParam(surf, k, "_PlanetTex", planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeTextureParam(surf, k, "_PlanetNrm", planetNrm != null ? planetNrm : Texture2D.grayTexture); c.SetComputeTextureParam(surf, k, "_Out", Src); c.DispatchCompute(surf, k, Groups(w), Groups(h), 1);
            c.Blit(Src, Target);
        }

        float Veil => Cover > 0 && model.CloudMap == null && model.CloudFaces == null ? model.Ice : 0; // thin ice cloud, only where we make the weather ourselves
        float Cover => O.Clouds ? Mathf.Clamp(model.CloudCover * O.CloudCover, 0, .98f) : 0;
        void Classify(CommandBuffer c, int id, int w, int h)
        {
            c.GetTemporaryRT(id, w, h, 0, FilterMode.Point, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
            c.SetRenderTarget(id, BuiltinRenderTextureType.CameraTarget); c.ClearRenderTarget(false, true, Color.clear);
            var mask = Loader.Instance.Mask; if (mask != null) for (int i = 0; i < 4; i++) c.DrawProcedural(Matrix4x4.identity, mask, i, MeshTopology.Triangles, 3);
        }

        // Plants grass on the ground just drawn and adds it to the same frame, before anything is lit.
        void BuildLawn(Matrix4x4 vp, CelestialBody b, float alt, int w, int h)
        {
            if (depth == null || depth.width != w || depth.height != h) { if (depth != null) depth.Release(); depth = Tex(w, h, RenderTextureFormat.RFloat); depth.filterMode = FilterMode.Point; }
            var c = lawn; c.Clear(); c.Blit(SceneDepth, depth);
            var m = Loader.Instance; bool free = !m.GroundTaken, lush = free && O.Grass && m.Grass != null && b.atmosphere, stony = free && O.Stones && m.Stone != null, woods = free && O.Trees && m.Tree != null && b.atmosphere && b.ocean; if (alt > 20000 || !lush && !stony && !woods || b.pqsController == null) return;
            Classify(c, Class2, w, h); 
            // Everything that settles on the ground must read it bare: trees choose their places first, stones land next, grass fills in last.
            if (woods) { int k = grass.FindKernel("Seed"); c.SetComputeVectorParam(grass, "_GrassP", new Vector4(1400, 16384, 0, 0)); c.SetComputeBufferParam(grass, k, "_Forest", forest); c.SetComputeBufferParam(grass, k, "_ForestTag", forestTag); c.SetComputeTextureParam(grass, k, "_G0", BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(grass, k, "_G2", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(grass, k, "_DepthTex", depth); c.SetComputeTextureParam(grass, k, "_ClassTex", Class2); c.DispatchCompute(grass, k, Groups(w / 3), Groups(h / 3), 1); }
            if (stony) Sow(c, "Scatter", stones, stoneArgs, 144, vp, w, h); if (lush) Sow(c, "Plant", blades, bladeArgs, 15, vp, w, h);
            if (woods)
            {
                int k = grass.FindKernel("Begin"); c.SetComputeIntParam(grass, "_Verts", 1140); c.SetComputeIntParam(grass, "_VertsFar", 204); c.SetComputeBufferParam(grass, k, "_Args", treeArgs); c.SetComputeBufferParam(grass, k, "_Claims", claims); c.DispatchCompute(grass, k, 4096, 1, 1);
                k = grass.FindKernel("Grove"); c.SetComputeVectorParam(grass, "_GrassP", new Vector4(1400, 16384, 0, 0)); /* the grass has set its own reach since the trees were placed */ c.SetComputeMatrixParam(grass, "_SpotVP", vp); c.SetComputeTextureParam(grass, k, "_DepthTex", depth); c.SetComputeBufferParam(grass, k, "_Forest", forest); c.SetComputeBufferParam(grass, k, "_ForestTag", forestTag); c.SetComputeBufferParam(grass, k, "_Args", treeArgs); c.SetComputeBufferParam(grass, k, "_Blades", trees); c.DispatchCompute(grass, k, 512, 1, 1);
                Draw(c, m.Tree, trees, treeArgs, vp, b); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 0, MeshTopology.Triangles, treeArgs, 16, farTrees);
                if (drawSun) { m.Tree.SetMatrix("_SunVP", sunVp); c.SetRenderTarget(treeShadow); c.ClearRenderTarget(true, true, Color.clear); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 1, MeshTopology.Triangles, treeArgs, 0); c.DrawProceduralIndirect(Matrix4x4.identity, m.Tree, 1, MeshTopology.Triangles, treeArgs, 16, farTrees); }
            }
            // Nearest cover first: what trees and rocks hide is then skipped, not painted and painted over.
            if (stony) Draw(c, m.Stone, stones, stoneArgs, vp, b); if (lush) { Draw(c, m.Grass, blades, bladeArgs, vp, b); c.DrawProceduralIndirect(Matrix4x4.identity, m.Grass, 0, MeshTopology.Triangles, bladeArgs, 16, farTrees); }
            c.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        }

        void Sow(CommandBuffer c, string kernel, ComputeBuffer store, ComputeBuffer args, int verts, Matrix4x4 vp, int w, int h)
        {
            int k = grass.FindKernel("Begin"); c.SetComputeMatrixParam(grass, "_SpotVP", vp); c.SetComputeIntParam(grass, "_Verts", verts); c.SetComputeIntParam(grass, "_VertsFar", kernel == "Plant" ? 3 : 0); int step = kernel == "Plant" ? 2 : 1; c.SetComputeIntParam(grass, "_Step", step); c.SetComputeFloatParam(grass, "_Slim", 11); c.SetComputeBufferParam(grass, k, "_Args", args); c.SetComputeBufferParam(grass, k, "_Claims", claims); c.DispatchCompute(grass, k, 4096, 1, 1);
            c.SetComputeVectorParam(grass, "_GrassP", new Vector4(O.GrassRange, store.count, .2f, Mathf.Lerp(.45f, 1, O.Quality)));
            k = grass.FindKernel(kernel); if (kernel == "Scatter") c.SetComputeBufferParam(grass, k, "_Rest", rest); else c.SetComputeBufferParam(grass, k, "_Root", root); c.SetComputeBufferParam(grass, k, "_Args", args); c.SetComputeBufferParam(grass, k, "_Claims", claims); c.SetComputeBufferParam(grass, k, "_Blades", store); c.SetComputeTextureParam(grass, k, "_G0", BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(grass, k, "_G2", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(grass, k, "_DepthTex", depth); c.SetComputeTextureParam(grass, k, "_ClassTex", Class2); c.DispatchCompute(grass, k, Groups((w + step - 1) / step), Groups(h), 1);
            if (kernel == "Scatter") { k = grass.FindKernel("Strew"); c.SetComputeBufferParam(grass, k, "_Rest", rest); c.SetComputeTextureParam(grass, k, "_DepthTex", depth); c.SetComputeBufferParam(grass, k, "_Args", args); c.SetComputeBufferParam(grass, k, "_Blades", store); c.DispatchCompute(grass, k, 1024, 1, 1); }
        }

        void Draw(CommandBuffer c, Material m, ComputeBuffer store, ComputeBuffer args, Matrix4x4 vp, CelestialBody b)
        {
            var side = Vector3.Cross(transform.position - (Vector3)b.position, Vector3.up).normalized; m.SetMatrix("_GrassVP", vp); m.SetFloat("_GrassPx", cam.projectionMatrix.m11 * cam.pixelHeight); m.SetBuffer("_Blades", store); m.SetVector("_GrassWind", new Vector4(side.x, side.y, side.z, Time.time % 600));
            c.SetRenderTarget(new RenderTargetIdentifier[] { BuiltinRenderTextureType.GBuffer0, BuiltinRenderTextureType.GBuffer1, BuiltinRenderTextureType.GBuffer2, depth }, BuiltinRenderTextureType.CameraTarget);
            c.DrawProceduralIndirect(Matrix4x4.identity, m, 0, MeshTopology.Triangles, args, 0);
        }

        int GBuf(CommandBuffer c, string kernel)
        {
            int k = light.FindKernel(kernel);
            c.SetComputeTextureParam(light, k, "_G0", BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(light, k, "_G1", BuiltinRenderTextureType.GBuffer1); c.SetComputeTextureParam(light, k, "_G2", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(light, k, "_DepthTex", depth); c.SetComputeTextureParam(light, k, "_ClassTex", Class);
            return k;
        }

        void BuildAir(int w, int h, int lw, int lh)
        {
            var c = air; c.Clear(); Temp(c, Src, w, h); Temp(c, Dst, w, h); Temp(c, Cr, lw, lh);
            bool on = Cover > 0;
            if (history == null || history.width != lw || history.height != lh) { if (history != null) history.Release(); history = Tex(lw, lh, RenderTextureFormat.ARGBHalf); clouds.SetVector("_CloudB", new Vector4(CloudSteps, 0, Veil, 160000)); }
            if (on)
            {
                Temp(c, Cl, lw, lh); Temp(c, Cd, lw, lh, RenderTextureFormat.RFloat);
                int k = clouds.FindKernel("March"); Luts(c, clouds, k);
                c.SetComputeTextureParam(clouds, k, "_Base", baseNoise); c.SetComputeTextureParam(clouds, k, "_Detail", detail); c.SetComputeTextureParam(clouds, k, "_WeatherTex", weather);
                c.SetComputeTextureParam(clouds, k, "_DepthTex", depth); c.SetComputeTextureParam(clouds, k, "_Out", Cl); c.SetComputeTextureParam(clouds, k, "_OutDist", Cd);
                c.DispatchCompute(clouds, k, Groups(lw), Groups(lh), 1);
                k = clouds.FindKernel("Resolve"); c.SetComputeTextureParam(clouds, k, "_Cloud", Cl); c.SetComputeTextureParam(clouds, k, "_CloudDist", Cd); c.SetComputeTextureParam(clouds, k, "_History", history); c.SetComputeTextureParam(clouds, k, "_Out", Cr);
                c.DispatchCompute(clouds, k, Groups(lw), Groups(lh), 1); c.CopyTexture(Cr, history);
            }
            else { c.SetRenderTarget(Cr); c.ClearRenderTarget(false, true, new Color(0, 0, 0, 1)); }
            c.SetRenderTarget(Cr);
            bool lowAir = model.AtmH > 0 && altitude < model.AtmH * .95; float reach = Mathf.Clamp((float)Math.Sqrt(2 * model.Radius * Math.Max(altitude, 0)) * 2.2f + 40000, 40000, 400000); c.SetComputeFloatParam(comp, "_LowAir", lowAir ? 1 : 0); c.SetComputeFloatParam(comp, "_AirFar", reach); int q;
            if (lowAir) { q = comp.FindKernel("AirVolume"); Luts(c, comp, q); c.SetComputeTextureParam(comp, q, "_AirLOut", airL); c.SetComputeTextureParam(comp, q, "_AirTOut", airT); c.DispatchCompute(comp, q, 6, 4, 1); q = comp.FindKernel("AirSky"); Luts(c, comp, q); c.SetComputeTextureParam(comp, q, "_SkyLOut", skyL); c.SetComputeTextureParam(comp, q, "_SkyTOut", skyT); c.DispatchCompute(comp, q, 40, 23, 1); }
            q = comp.FindKernel("Compose"); c.SetComputeTextureParam(comp, q, "_WeatherTex", weather); c.SetComputeTextureParam(comp, q, "_PlanetTex", planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeFloatParam(comp, "_City", O.CityLights && body.isHomeWorld && planetTex != null ? .085f : 0); c.SetComputeTextureParam(comp, q, "_Detail", detail); c.SetComputeFloatParam(comp, "_FrayH", on && altitude > model.CloudTop * 3 ? model.CloudTop : 0); c.SetComputeTextureParam(comp, q, "_AirL", airL); c.SetComputeTextureParam(comp, q, "_AirT", airT); c.SetComputeTextureParam(comp, q, "_SkyL", skyL); c.SetComputeTextureParam(comp, q, "_SkyT", skyT); Luts(c, comp, q);
            c.SetComputeTextureParam(comp, q, "_Color", Target); c.SetComputeTextureParam(comp, q, "_Cloud", Cr); c.SetComputeTextureParam(comp, q, "_DepthTex", depth); c.SetComputeTextureParam(comp, q, "_Out", Dst);
            c.DispatchCompute(comp, q, Groups(w), Groups(h), 1);
            if (fire.PlumeCount + fire.PuffCount == 0 && fire.PlasmaB.w <= 0) { c.Blit(Dst, Target); return; }
            int sw = (lw * 2 + 2) / 3, sh2 = (lh * 2 + 2) / 3; Temp(c, FireSmoke, sw, sh2); q = fx.FindKernel("SmokePass"); Luts(c, fx, q); c.SetComputeTextureParam(fx, q, "_Base", baseNoise); c.SetComputeTextureParam(fx, q, "_Detail", detail); c.SetComputeTextureParam(fx, q, "_DepthTex", depth); c.SetComputeBufferParam(fx, q, "_Plumes", fire.Plumes); c.SetComputeBufferParam(fx, q, "_Puffs", fire.Puffs); c.SetComputeBufferParam(fx, q, "_Sh", sh); c.SetComputeTextureParam(fx, q, "_Out", FireSmoke); c.DispatchCompute(fx, q, Groups(sw), Groups(sh2), 1);
            Temp(c, Fire, lw, lh); q = fx.FindKernel("Volumes"); c.SetComputeTextureParam(fx, q, "_GNorm", BuiltinRenderTextureType.GBuffer2); Luts(c, fx, q); c.SetComputeTextureParam(fx, q, "_Shallow", FireSmoke); c.SetComputeTextureParam(fx, q, "_Base", baseNoise); c.SetComputeTextureParam(fx, q, "_Detail", detail); c.SetComputeTextureParam(fx, q, "_DepthTex", depth); c.SetComputeBufferParam(fx, q, "_Plumes", fire.Plumes); c.SetComputeBufferParam(fx, q, "_Puffs", fire.Puffs); c.SetComputeBufferParam(fx, q, "_Sh", sh); c.SetComputeTextureParam(fx, q, "_Out", Fire); c.DispatchCompute(fx, q, Groups(lw), Groups(lh), 1);
            q = fx.FindKernel("Blend"); c.SetComputeTextureParam(fx, q, "_Base", baseNoise); c.SetComputeTextureParam(fx, q, "_GNorm", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(fx, q, "_Detail", detail); c.SetComputeBufferParam(fx, q, "_Plumes", fire.Plumes); c.SetComputeTextureParam(fx, q, "_Color", Dst); c.SetComputeTextureParam(fx, q, "_Vol", Fire); c.SetComputeTextureParam(fx, q, "_DepthTex", depth); c.SetComputeTextureParam(fx, q, "_Out", Src); c.DispatchCompute(fx, q, Groups(w), Groups(h), 1); c.Blit(Src, Target);
        }

        void OnDestroy()
        {
            OnPostRender(); stock.Restore(); if (ssr != null) ssr.enabled = true;
            if (sun != null) sun.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy);
            if (cam != null) { cam.RemoveCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.RemoveCommandBuffer(CameraEvent.BeforeLighting, lawn); cam.RemoveCommandBuffer(CameraEvent.AfterLighting, lit); cam.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, air); }
            foreach (var t in new[] { trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves, depth, airL, airT, skyL, skyT, treeShadow }) if (t != null) t.Release();
            AsyncGPUReadback.WaitAllRequests(); ambient?.Release(); fire.Release(); blades?.Release(); bladeArgs?.Release(); claims?.Release(); stones?.Release(); rest?.Release(); root?.Release(); stoneArgs?.Release(); trees?.Release(); treeArgs?.Release(); forest?.Release(); forestTag?.Release(); lawn?.Release(); sh?.Release(); begin?.Release(); lit?.Release(); shadowCopy?.Release(); air?.Release();
        }
    }
}
