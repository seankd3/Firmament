using UnityEngine;
using UnityEngine.Rendering;

namespace Firmament
{
    /// <summary>Soft shadow and bounced light for the cockpit interior, on the camera that draws it.</summary>
    public class Cabin : MonoBehaviour
    {
        Camera cam; CommandBuffer buffer; ComputeShader light; RenderTexture depth, lowDepth, history; Matrix4x4 prevVp; Vector3 prevPos; bool havePrev; int frame;
        int kIn, kGi, kFilter, kOut;
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int Src = Id("_FirmCabSrc"), Lin = Id("_FirmCabLin"), Gi = Id("_FirmCabGi"), Gf = Id("_FirmCabGf"), Dst = Id("_FirmCabDst");
        static readonly int PSize = Id("_Size"), PLow = Id("_Low"), PZP = Id("_ZP"), PFrame = Id("_Frame"), PReach = Id("_Reach"), PRayO = Id("_RayO"), PRayX = Id("_RayX"), PRayY = Id("_RayY"), PProj = Id("_Proj"), PViewRot = Id("_ViewRot"), PLightP = Id("_LightP"), PReproj = Id("_Reproj");
        static readonly int PDepthTex = Id("_DepthTex"), PLowDepth = Id("_LowDepth"), PLowDepthOut = Id("_LowDepthOut"), PG0 = Id("_G0"), PG2 = Id("_G2"), PClassTex = Id("_ClassTex"), PColor = Id("_Color"), POut = Id("_Out"), PDirectTex = Id("_DirectTex"), PGiTex = Id("_GiTex"), PGiHist = Id("_GiHist");
        static int Groups(int n) => (n + 7) / 8;
        static Vector4 Size(int w, int h) => new Vector4(w, h, 1f / w, 1f / h);
        static void Temp(CommandBuffer c, int id, int w, int h) => c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, 1, true);
        static RenderTexture Tex(int w, int h, RenderTextureFormat f) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = f == RenderTextureFormat.RFloat ? FilterMode.Point : FilterMode.Bilinear }; t.Create(); return t; }

        void Awake()
        {
            cam = GetComponent<Camera>(); light = Instantiate(Loader.Instance.Shaders["lighting"]);
            kIn = light.FindKernel("CabinIn"); kGi = light.FindKernel("Gi"); kFilter = light.FindKernel("GiFilter"); kOut = light.FindKernel("CabinOut");
            buffer = new CommandBuffer { name = "Firmament cabin" }; cam.AddCommandBuffer(CameraEvent.AfterLighting, buffer);
        }
        void OnEnable() => havePrev = false;

        void OnPreCull()
        {
            int w = cam.pixelWidth, h = cam.pixelHeight, lw = (w * 2 + 4) / 5, lh = (h * 2 + 4) / 5; frame++;
            if (depth == null || depth.width != w || depth.height != h) { Drop(); depth = Tex(w, h, RenderTextureFormat.RFloat); lowDepth = Tex(lw, lh, RenderTextureFormat.RFloat); history = Tex(lw, lh, RenderTextureFormat.ARGBHalf); havePrev = false; }
            var proj = cam.nonJitteredProjectionMatrix; Vector3 rx = transform.right / proj.m00, ry = transform.up / proj.m11; var jit = cam.projectionMatrix; float n = cam.nearClipPlane, f = cam.farClipPlane;
            light.SetVector(PSize, Size(w, h)); light.SetVector(PLow, Size(lw, lh)); light.SetVector(PZP, new Vector4((f - n) / (n * f), 1 / f)); light.SetFloat(PFrame, frame); light.SetFloat(PReach, .3f);
            light.SetVector(PRayO, transform.forward + rx * (jit.m02 - proj.m02 - 1) + ry * (jit.m12 - proj.m12 - 1)); light.SetVector(PRayX, rx * 2); light.SetVector(PRayY, ry * 2);
            light.SetVector(PProj, new Vector4(proj.m00, proj.m11)); light.SetMatrix(PViewRot, Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation))); light.SetVector(PLightP, new Vector4(1, 1, havePrev ? .9f : 0, 0));
            // The interior stands still in its own space, so only the head's movement has to be undone.
            light.SetMatrix(PReproj, prevVp * Matrix4x4.Translate(transform.position - prevPos));
            prevVp = proj * Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation)); prevPos = transform.position; havePrev = true; Build(w, h, lw, lh);
        }

        void Build(int w, int h, int lw, int lh)
        {
            var c = buffer; c.Clear(); c.Blit(BuiltinRenderTextureType.ResolvedDepth, depth); Temp(c, Src, w, h); Temp(c, Lin, w, h); c.Blit(BuiltinRenderTextureType.CameraTarget, Src);
            Bind(c, kIn); c.SetComputeTextureParam(light, kIn, PColor, Src); c.SetComputeTextureParam(light, kIn, POut, Lin); c.DispatchCompute(light, kIn, Groups(w), Groups(h), 1);
            Temp(c, Gi, lw, lh);
            Bind(c, kGi); c.SetComputeTextureParam(light, kGi, PDirectTex, Lin); c.SetComputeTextureParam(light, kGi, PLowDepthOut, lowDepth); c.SetComputeTextureParam(light, kGi, POut, Gi); c.DispatchCompute(light, kGi, Groups(lw), Groups(lh), 1);
            c.ReleaseTemporaryRT(Lin);
            Temp(c, Gf, lw, lh);
            Bind(c, kFilter); c.SetComputeTextureParam(light, kFilter, PLowDepth, lowDepth); c.SetComputeTextureParam(light, kFilter, PGiTex, Gi); c.SetComputeTextureParam(light, kFilter, PGiHist, history); c.SetComputeTextureParam(light, kFilter, POut, Gf); c.DispatchCompute(light, kFilter, Groups(lw), Groups(lh), 1); c.CopyTexture(Gf, history);
            c.ReleaseTemporaryRT(Gi);
            Temp(c, Dst, w, h);
            Bind(c, kOut); c.SetComputeTextureParam(light, kOut, PLowDepth, lowDepth); c.SetComputeTextureParam(light, kOut, PColor, Src); c.SetComputeTextureParam(light, kOut, PGiTex, Gf); c.SetComputeTextureParam(light, kOut, POut, Dst); c.DispatchCompute(light, kOut, Groups(w), Groups(h), 1);
            c.ReleaseTemporaryRT(Src); c.ReleaseTemporaryRT(Gf); c.Blit(Dst, BuiltinRenderTextureType.CameraTarget); c.ReleaseTemporaryRT(Dst);
        }
        void Bind(CommandBuffer c, int k)
        {
            c.SetComputeTextureParam(light, k, PDepthTex, depth);
            c.SetComputeTextureParam(light, k, PG0, BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(light, k, PG2, BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(light, k, PClassTex, Texture2D.blackTexture); /* no leaves in here, but an unset input stops the whole step */
        }

        void Drop() { if (depth != null) depth.Release(); if (lowDepth != null) lowDepth.Release(); if (history != null) history.Release(); }
        void OnDestroy() { if (cam != null) cam.RemoveCommandBuffer(CameraEvent.AfterLighting, buffer); buffer?.Release(); Drop(); if (light != null) Destroy(light); }
    }
}
