using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Firmament
{
    /// <summary>Renders the air, clouds and final image for the camera that draws the vessel and terrain.</summary>
    public class LocalView : MonoBehaviour
    {
        public static Vector4 Grade = new Vector4(1f, .06f, .55f, 1.12f); // exposure bias, bloom, vignette, saturation
        public static float CloudSteps = 44, CloudHistory = .9f, SunE = 3.0f, CloudScale = .5f;
        public static bool DrawClouds = true;

        Camera cam;
        CommandBuffer begin, lit, air, post, shadowCopy; Light sun;
        ComputeShader atm, clouds, comp, light, surf; ComputeShader[] all;
        public static Vector4 LightP = new Vector4(1f, 1.25f, .9f, .004f); // GI strength, AO power, GI history, night floor
        RenderTexture trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves;
        ComputeBuffer exposure, ambient, sh;
        BodyModel model; CelestialBody body;
        Matrix4x4 prevVp; Vector3d prevCamBody; QuaternionD prevRot; bool havePrev;
        Vector3 prevCamV; Vector3 ambUp, ambHz, ambDn; int frame; bool reading;
        const int Mips = 7;

        const int Water = 1 << 4; bool hidWater; MonoBehaviour ssr; double lastUt;

        void Awake()
        {
            cam = GetComponent<Camera>();
            var s = Loader.Instance.Shaders; atm = s["atmosphere"]; clouds = s["clouds"]; comp = s["composite"]; light = s["lighting"]; surf = s["surface"]; all = new[] { atm, clouds, comp, light, surf };
            waves = Tex(512, 512, RenderTextureFormat.ARGBHalf, true); waves.wrapMode = TextureWrapMode.Repeat; waves.filterMode = FilterMode.Trilinear;
            trans = Tex(256, 128, RenderTextureFormat.ARGBHalf); ms = Tex(32, 32, RenderTextureFormat.ARGBHalf);
            weather = Tex(2048, 1024, RenderTextureFormat.ARGBHalf); weather.wrapModeU = TextureWrapMode.Repeat;
            env = Tex(128, 128, RenderTextureFormat.ARGBHalf, true); sh = new ComputeBuffer(4, 16); sh.SetData(new Vector4[4]);
            baseNoise = Vol(128); detail = Vol(32);
            Run(clouds, "BaseNoise", "_Out3", baseNoise, 32, 32, 32); Run(clouds, "DetailNoise", "_Out3", detail, 8, 8, 8); Run(clouds, "Weather", "_Out", weather, 256, 128, 1);
            exposure = new ComputeBuffer(1, 4); exposure.SetData(new float[] { 1 });
            ambient = new ComputeBuffer(4, 16); ambient.SetData(new Vector4[4]);
            air = new CommandBuffer { name = "Firmament air" }; post = new CommandBuffer { name = "Firmament image" };
            begin = new CommandBuffer { name = "Firmament begin" }; lit = new CommandBuffer { name = "Firmament light" }; shadowCopy = new CommandBuffer { name = "Firmament sun shadow" };
            cam.AddCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.AddCommandBuffer(CameraEvent.AfterLighting, lit);
            cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, air); cam.AddCommandBuffer(CameraEvent.BeforeImageEffects, post);
        }

        static RenderTexture Tex(int w, int h, RenderTextureFormat f, bool mips = false) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { useMipMap = mips, autoGenerateMips = false, enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static RenderTexture Vol(int n) { var t = new RenderTexture(n, n, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = n, enableRandomWrite = true, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; t.Create(); return t; }
        static void Run(ComputeShader cs, string kernel, string name, RenderTexture target, int x, int y, int z) { int k = cs.FindKernel(kernel); cs.SetTexture(k, name, target); cs.Dispatch(k, x, y, z); }

        void OnPreCull()
        {
            frame++;
            var b = FlightGlobals.currentMainBody ?? Planetarium.fetch?.Home;
            if (b != body) SetBody(b);
            if (b == null) return;
            // Our sea replaces the stock one for this camera only, so buoyancy and other views keep working.
            if (b.ocean && (cam.cullingMask & Water) != 0) { cam.cullingMask &= ~Water; hidWater = true; }
            if (ssr == null) ssr = GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "ScreenSpaceReflections"); if (ssr != null && ssr.enabled) ssr.enabled = false;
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

            int w = cam.pixelWidth, ht = cam.pixelHeight, lw = Mathf.CeilToInt(w * CloudScale), lh = Mathf.CeilToInt(ht * CloudScale);
            var proj = cam.nonJitteredProjectionMatrix; float tx = 1 / proj.m00, ty = 1 / proj.m11;
            Vector3 f = transform.forward, rx = transform.right * tx, ry = transform.up * ty;
            float n = cam.nearClipPlane, fr = cam.farClipPlane;
            foreach (var cs in all)
            {
                cs.SetVector("_Size", Size(w, ht)); cs.SetVector("_Low", Size(lw, lh));
                cs.SetVector("_ZP", new Vector4((fr - n) / (n * fr), 1 / fr));
                cs.SetVector("_RayO", f - rx - ry); cs.SetVector("_RayX", rx * 2); cs.SetVector("_RayY", ry * 2);
                cs.SetVector("_Up", (Vector3)up); cs.SetVector("_SunDir", (Vector3)toSun);
                cs.SetFloat("_CamH", (float)h); cs.SetFloat("_SunE", SunE); cs.SetFloat("_Frame", frame); cs.SetFloat("_Time", Time.time);
                cs.SetMatrix("_ToBody", Matrix4x4.Rotate(inv)); cs.SetVector("_BodyCam", (Vector3)(camBody / r));
                cs.SetVector("_AmbUp", ambUp); cs.SetVector("_AmbHz", ambHz);
                Bind(cs);
            }
            light.SetVector("_LightP", LightP); foreach (var cs in new[] { light, surf }) cs.SetVector("_Proj", new Vector4(proj.m00, proj.m11)); light.SetMatrix("_ViewRot", Matrix4x4.Scale(new Vector3(1, 1, 1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation)));
            clouds.SetVector("_CloudA", new Vector4(model.CloudBottom, model.CloudTop, model.CloudCover, model.CloudDensity));
            clouds.SetVector("_CloudB", new Vector4(CloudSteps, havePrev ? CloudHistory : 0, 0, 160000)); clouds.SetVector("_CloudTint", model.CloudTint);
            foreach (var cs in new[] { light, surf }) cs.SetVector("_CloudA", new Vector4(model.CloudBottom, model.CloudTop, model.CloudCover, model.CloudDensity));
            double wind = Planetarium.GetUniversalTime() * 6 % 11000000; foreach (var cs in new[] { clouds, light, surf }) cs.SetVector("_Wind", new Vector2((float)wind, (float)(wind * .3)));
            // Reproject through the planet-fixed frame so clouds stay put while the vessel and floating origin move.
            Vector3 move = prevRot * (camBody - prevCamBody);
            var world = Matrix4x4.TRS(move, prevRot * inv, Vector3.one); clouds.SetMatrix("_Reproj", prevVp * world);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation));
            // Bounced light follows whatever fills the frame: the ground when parked, the vessel once it is moving.
            var v = FlightGlobals.ActiveVessel; bool fast = v != null && v.srfSpeed > 25; Vector3 camV = v != null ? transform.position - v.transform.position : Vector3.zero;
            light.SetMatrix("_Reproj", fast ? prevVp * Matrix4x4.Translate(camV - prevCamV) : prevVp * world); prevCamV = camV;
            prevVp = proj * view; prevRot = rot; prevCamBody = camBody; havePrev = true;
            surf.SetVector("_WaterDeep", model.WaterDeep); surf.SetVector("_WaterAbs", model.WaterAbs); surf.SetFloat("_WaveAmp", 1); surf.SetFloat("_MapWidth", planetTex != null ? planetTex.width : 1); WaveOrigin(b, camBody, rot, (Vector3)up); surf.SetFloat("_HasMap", planetTex != null ? 1 : 0); surf.SetFloat("_Time", Time.time % 3600);
            comp.SetFloat("_SunAng", (float)(Planetarium.fetch.Sun.Radius / (Planetarium.fetch.Sun.position - (Vector3d)transform.position).magnitude) * .62f);
            comp.SetVector("_Grade", Grade); comp.SetFloat("_Dt", Mathf.Min(Time.unscaledDeltaTime, .25f)); comp.SetFloat("_SunVis", Occluded(toSun) ? 0 : 1);

            LightScene(b, sun, (float)h);
            BuildLight(w, ht, lw, lh); BuildAir(w, ht, lw, lh); BuildPost(w, ht);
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
                        if (frame % 30 == 1) { FindMaps(b); stock.Hide(b); }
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

        void SetBody(CelestialBody b)
        {
            body = b; havePrev = false; if (b == null) return;
            model = BodyModel.For(b); Bind(atm);
            Run(atm, "Transmittance", "_Out", trans, 32, 16, 1);
            int k = atm.FindKernel("MultiScatter"); atm.SetTexture(k, "_TransLut", trans); Run(atm, "MultiScatter", "_Out", ms, 4, 4, 1);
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
            surf.SetVectorArray("_WaveOrg", new[] { F(-x, y, 96), F(y, x, 341), F(-x * .8 - y * .6, -x * .6 + y * .8, 1733) });
            surf.SetVector("_WaveU", (Vector3)(rot * east)); surf.SetVector("_WaveV", (Vector3)(rot * north));
        }

        void Bind(ComputeShader cs)
        {
            cs.SetFloat("_R", (float)model.Radius); cs.SetFloat("_AtmH", Mathf.Max((float)model.AtmH, 1)); cs.SetFloat("_HasBody", model.AtmH > 0 ? 1 : 0);
            cs.SetVector("_RayB", model.AtmH > 0 ? model.RayB : Vector3.zero); cs.SetFloat("_RayHs", model.RayH);
            cs.SetVector("_MieB", model.AtmH > 0 ? model.MieB : Vector3.zero); cs.SetFloat("_MieHs", model.MieH); cs.SetVector("_MieA", model.AtmH > 0 ? model.MieA : Vector3.zero); cs.SetFloat("_MieG", model.MieG);
            cs.SetVector("_OzB", model.AtmH > 0 ? model.OzB : Vector3.zero); cs.SetFloat("_OzC", model.OzC); cs.SetFloat("_OzW", model.OzW); cs.SetVector("_Ground", model.Ground); cs.SetFloat("_Ocean", body.ocean ? 1 : 0);
        }

        static readonly RenderTargetIdentifier Depth = BuiltinRenderTextureType.ResolvedDepth, Target = BuiltinRenderTextureType.CameraTarget;
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int Src = Id("_FirmSrc"), Dst = Id("_FirmDst"), Cl = Id("_FirmCloud"), Cd = Id("_FirmCloudDist"), Cr = Id("_FirmCloudRes");
        static int Groups(int n) => (n + 7) / 8;

        void Temp(CommandBuffer c, int id, int w, int h, RenderTextureFormat f = RenderTextureFormat.ARGBHalf) =>
            c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, f, RenderTextureReadWrite.Linear, 1, true);

        void Luts(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, "_TransLut", trans); c.SetComputeTextureParam(cs, k, "_MsLut", ms); }

        void Noise(CommandBuffer c, ComputeShader cs, int k) { c.SetComputeTextureParam(cs, k, "_Base", baseNoise); c.SetComputeTextureParam(cs, k, "_Detail", detail); c.SetComputeTextureParam(cs, k, "_WeatherTex", weather); }

        static readonly int Dir = Id("_FirmDirect"), Gi = Id("_FirmGi"), Gf = Id("_FirmGiF"), Class = Id("_FirmClass");

        void BuildLight(int w, int h, int lw, int lh)
        {
            if (shadow == null || shadow.width != w || shadow.height != h)
            {
                if (shadow != null) shadow.Release(); shadow = Tex(w, h, RenderTextureFormat.R8);
                if (giHist != null) giHist.Release(); giHist = Tex(lw, lh, RenderTextureFormat.ARGBHalf);
                shadowCopy.Clear(); shadowCopy.Blit(BuiltinRenderTextureType.CurrentActive, shadow);
            }
            begin.Clear(); begin.SetRenderTarget(shadow); begin.ClearRenderTarget(false, true, Color.white); begin.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            var c = lit; c.Clear(); Temp(c, Src, w, h); Temp(c, Dir, w, h); Temp(c, Gi, lw, lh); Temp(c, Gf, lw, lh); Temp(c, Dst, w, h);
            int k = light.FindKernel("Env"); Luts(c, light, k); Noise(c, light, k); c.SetComputeTextureParam(light, k, "_Out", env); c.DispatchCompute(light, k, 16, 16, 1); c.GenerateMips(env);
            k = light.FindKernel("EnvSh"); c.SetComputeTextureParam(light, k, "_EnvTex", env); c.SetComputeBufferParam(light, k, "_ShOut", sh); c.DispatchCompute(light, k, 1, 1, 1);
            c.GetTemporaryRT(Class, w, h, 0, FilterMode.Point, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
            c.SetRenderTarget(Class, BuiltinRenderTextureType.CameraTarget); c.ClearRenderTarget(false, true, Color.clear);
            var mask = Loader.Instance.Mask; if (mask != null) for (int i = 0; i < 4; i++) c.DrawProcedural(Matrix4x4.identity, mask, i, MeshTopology.Triangles, 3);
            c.Blit(Target, Src);
            k = GBuf(c, "Direct"); Luts(c, light, k); Noise(c, light, k); c.SetComputeTextureParam(light, k, "_Color", Src); c.SetComputeTextureParam(light, k, "_Shadow", shadow); c.SetComputeTextureParam(light, k, "_Out", Dir); c.DispatchCompute(light, k, Groups(w), Groups(h), 1);
            k = GBuf(c, "Gi"); c.SetComputeTextureParam(light, k, "_DirectTex", Dir); c.SetComputeTextureParam(light, k, "_Out", Gi); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1);
            k = GBuf(c, "GiFilter"); c.SetComputeTextureParam(light, k, "_GiTex", Gi); c.SetComputeTextureParam(light, k, "_GiHist", giHist); c.SetComputeTextureParam(light, k, "_Out", Gf); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1); c.CopyTexture(Gf, giHist);
            k = GBuf(c, "Combine"); c.SetComputeTextureParam(light, k, "_DirectTex", Dir); c.SetComputeTextureParam(light, k, "_GiTex", Gf); c.SetComputeTextureParam(light, k, "_EnvTex", env); c.SetComputeBufferParam(light, k, "_Sh", sh); c.SetComputeTextureParam(light, k, "_Out", Dst); c.DispatchCompute(light, k, Groups(w), Groups(h), 1);
            k = surf.FindKernel("Waves"); c.SetComputeTextureParam(surf, k, "_Out", waves); c.DispatchCompute(surf, k, 64, 64, 1); c.GenerateMips(waves);
            k = surf.FindKernel("Surface"); Luts(c, surf, k); Noise(c, surf, k); c.SetComputeTextureParam(surf, k, "_Color", Dst); c.SetComputeTextureParam(surf, k, "_WaveTex", waves); c.SetComputeTextureParam(surf, k, "_EnvTex", env); c.SetComputeTextureParam(surf, k, "_DepthTex", Depth);
            c.SetComputeTextureParam(surf, k, "_PlanetTex", planetTex != null ? planetTex : Texture2D.blackTexture); c.SetComputeTextureParam(surf, k, "_PlanetNrm", planetNrm != null ? planetNrm : Texture2D.grayTexture); c.SetComputeTextureParam(surf, k, "_Out", Src); c.DispatchCompute(surf, k, Groups(w), Groups(h), 1);
            c.Blit(Src, Target);
        }

        int GBuf(CommandBuffer c, string kernel)
        {
            int k = light.FindKernel(kernel);
            c.SetComputeTextureParam(light, k, "_G0", BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(light, k, "_G1", BuiltinRenderTextureType.GBuffer1); c.SetComputeTextureParam(light, k, "_G2", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(light, k, "_DepthTex", Depth); c.SetComputeTextureParam(light, k, "_ClassTex", Class);
            return k;
        }

        void BuildAir(int w, int h, int lw, int lh)
        {
            var c = air; c.Clear(); Temp(c, Src, w, h); Temp(c, Dst, w, h); Temp(c, Cr, lw, lh);
            bool on = DrawClouds && model.CloudCover > 0;
            if (history == null || history.width != lw || history.height != lh) { if (history != null) history.Release(); history = Tex(lw, lh, RenderTextureFormat.ARGBHalf); clouds.SetVector("_CloudB", new Vector4(CloudSteps, 0, 0, 160000)); }
            if (on)
            {
                Temp(c, Cl, lw, lh); Temp(c, Cd, lw, lh, RenderTextureFormat.RFloat);
                int k = clouds.FindKernel("March"); Luts(c, clouds, k);
                c.SetComputeTextureParam(clouds, k, "_Base", baseNoise); c.SetComputeTextureParam(clouds, k, "_Detail", detail); c.SetComputeTextureParam(clouds, k, "_WeatherTex", weather);
                c.SetComputeTextureParam(clouds, k, "_DepthTex", Depth); c.SetComputeTextureParam(clouds, k, "_Out", Cl); c.SetComputeTextureParam(clouds, k, "_OutDist", Cd);
                c.DispatchCompute(clouds, k, Groups(lw), Groups(lh), 1);
                k = clouds.FindKernel("Resolve"); c.SetComputeTextureParam(clouds, k, "_Cloud", Cl); c.SetComputeTextureParam(clouds, k, "_CloudDist", Cd); c.SetComputeTextureParam(clouds, k, "_History", history); c.SetComputeTextureParam(clouds, k, "_Out", Cr);
                c.DispatchCompute(clouds, k, Groups(lw), Groups(lh), 1); c.CopyTexture(Cr, history);
            }
            else { c.SetRenderTarget(Cr); c.ClearRenderTarget(false, true, new Color(0, 0, 0, 1)); }
            c.Blit(Target, Src);
            int q = comp.FindKernel("Compose"); Luts(c, comp, q);
            c.SetComputeTextureParam(comp, q, "_Color", Src); c.SetComputeTextureParam(comp, q, "_Cloud", Cr); c.SetComputeTextureParam(comp, q, "_DepthTex", Depth); c.SetComputeTextureParam(comp, q, "_Out", Dst);
            c.DispatchCompute(comp, q, Groups(w), Groups(h), 1); c.Blit(Dst, Target);
        }

        static readonly int[] Down = Ids("_FirmDn"), Up = Ids("_FirmUp");
        static int[] Ids(string s) { var a = new int[Mips]; for (int i = 0; i < Mips; i++) a[i] = Id(s + i); return a; }

        void BuildPost(int w, int h)
        {
            var c = post; c.Clear(); Temp(c, Src, w, h); Temp(c, Dst, w, h); c.Blit(Target, Src);
            int k = comp.FindKernel("ExposureKernel"); c.SetComputeTextureParam(comp, k, "_Color", Src); c.SetComputeBufferParam(comp, k, "_Exposure", exposure); c.DispatchCompute(comp, k, 1, 1, 1);
            int d = comp.FindKernel("BloomDown"), u = comp.FindKernel("BloomUp"); var sz = new Vector2Int[Mips];
            for (int i = 0; i < Mips; i++)
            {
                sz[i] = new Vector2Int(Mathf.Max(1, w >> (i + 1)), Mathf.Max(1, h >> (i + 1))); Temp(c, Down[i], sz[i].x, sz[i].y);
                c.SetComputeFloatParam(comp, "_FirstMip", i == 0 ? 1 : 0); c.SetComputeVectorParam(comp, "_Low", Size(sz[i].x, sz[i].y)); c.SetComputeVectorParam(comp, "_SrcSize", i == 0 ? Size(w, h) : Size(sz[i - 1].x, sz[i - 1].y));
                c.SetComputeTextureParam(comp, d, "_Src", i == 0 ? Src : Down[i - 1]); c.SetComputeTextureParam(comp, d, "_Out", Down[i]); c.DispatchCompute(comp, d, Groups(sz[i].x), Groups(sz[i].y), 1);
            }
            int last = Down[Mips - 1];
            for (int i = Mips - 2; i >= 0; i--)
            {
                Temp(c, Up[i], sz[i].x, sz[i].y); c.SetComputeVectorParam(comp, "_Low", Size(sz[i].x, sz[i].y)); c.SetComputeVectorParam(comp, "_SrcSize", Size(sz[i + 1].x, sz[i + 1].y));
                c.SetComputeTextureParam(comp, u, "_Src", last); c.SetComputeTextureParam(comp, u, "_Bloom", Down[i]); c.SetComputeTextureParam(comp, u, "_Out", Up[i]); c.DispatchCompute(comp, u, Groups(sz[i].x), Groups(sz[i].y), 1); last = Up[i];
            }
            k = comp.FindKernel("Final"); c.SetComputeTextureParam(comp, k, "_Color", Src); c.SetComputeTextureParam(comp, k, "_Bloom", last); c.SetComputeBufferParam(comp, k, "_Exposure", exposure); c.SetComputeTextureParam(comp, k, "_Out", Dst);
            c.DispatchCompute(comp, k, Groups(w), Groups(h), 1); c.Blit(Dst, Target);
        }

        void OnDestroy()
        {
            OnPostRender(); stock.Restore(); if (ssr != null) ssr.enabled = true;
            if (sun != null) sun.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shadowCopy);
            if (cam != null) { cam.RemoveCommandBuffer(CameraEvent.BeforeGBuffer, begin); cam.RemoveCommandBuffer(CameraEvent.AfterLighting, lit); cam.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, air); cam.RemoveCommandBuffer(CameraEvent.BeforeImageEffects, post); }
            foreach (var t in new[] { trans, ms, baseNoise, detail, weather, history, shadow, env, giHist, waves }) if (t != null) t.Release();
            AsyncGPUReadback.WaitAllRequests(); exposure?.Release(); ambient?.Release(); sh?.Release(); begin?.Release(); lit?.Release(); shadowCopy?.Release(); air?.Release(); post?.Release();
        }
    }
}
