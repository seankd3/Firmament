using UnityEngine;
using UnityEngine.Rendering;

namespace Firmament
{
    /// <summary>Soft shadow and bounced light for the cockpit interior, on the camera that draws it.</summary>
    public class Cabin : MonoBehaviour
    {
        Camera cam; CommandBuffer buffer; ComputeShader light; RenderTexture depth, history; Matrix4x4 prevVp; Vector3 prevPos; bool havePrev; int frame;
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int Src = Id("_FirmCabSrc"), Lin = Id("_FirmCabLin"), Gi = Id("_FirmCabGi"), Gf = Id("_FirmCabGf"), Dst = Id("_FirmCabDst");
        static int Groups(int n) => (n + 7) / 8;
        static Vector4 Size(int w, int h) => new Vector4(w, h, 1f / w, 1f / h);
        static void Temp(CommandBuffer c, int id, int w, int h) => c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, 1, true);
        static RenderTexture Tex(int w, int h, RenderTextureFormat f) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = f == RenderTextureFormat.RFloat ? FilterMode.Point : FilterMode.Bilinear }; t.Create(); return t; }

        void Awake() { cam = GetComponent<Camera>(); light = Instantiate(Loader.Instance.Shaders["lighting"]); buffer = new CommandBuffer { name = "Firmament cabin" }; cam.AddCommandBuffer(CameraEvent.AfterLighting, buffer); }
        void OnEnable() => havePrev = false;

        void OnPreCull()
        {
            int w = cam.pixelWidth, h = cam.pixelHeight, lw = (w * 2 + 4) / 5, lh = (h * 2 + 4) / 5; frame++;
            if (depth == null || depth.width != w || depth.height != h) { Drop(); depth = Tex(w, h, RenderTextureFormat.RFloat); history = Tex(lw, lh, RenderTextureFormat.ARGBHalf); havePrev = false; }
            var proj = cam.nonJitteredProjectionMatrix; Vector3 rx = transform.right / proj.m00, ry = transform.up / proj.m11; var jit = cam.projectionMatrix; float n = cam.nearClipPlane, f = cam.farClipPlane;
            light.SetVector("_Size", Size(w, h)); light.SetVector("_Low", Size(lw, lh)); light.SetVector("_ZP", new Vector4((f - n) / (n * f), 1 / f)); light.SetFloat("_Frame", frame); light.SetFloat("_Reach", .3f);
            light.SetVector("_RayO", transform.forward + rx * (jit.m02 - proj.m02 - 1) + ry * (jit.m12 - proj.m12 - 1)); light.SetVector("_RayX", rx * 2); light.SetVector("_RayY", ry * 2);
            light.SetVector("_Proj", new Vector4(proj.m00, proj.m11)); light.SetMatrix("_ViewRot", Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation))); light.SetVector("_LightP", new Vector4(1, 1, havePrev ? .9f : 0, 0));
            // The interior stands still in its own space, so only the head's movement has to be undone.
            light.SetMatrix("_Reproj", prevVp * Matrix4x4.Translate(transform.position - prevPos));
            prevVp = proj * Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Rotate(Quaternion.Inverse(transform.rotation)); prevPos = transform.position; havePrev = true; Build(w, h, lw, lh);
        }

        void Build(int w, int h, int lw, int lh)
        {
            var c = buffer; c.Clear(); c.Blit(BuiltinRenderTextureType.ResolvedDepth, depth); Temp(c, Src, w, h); Temp(c, Lin, w, h); Temp(c, Gi, lw, lh); Temp(c, Gf, lw, lh); Temp(c, Dst, w, h); c.Blit(BuiltinRenderTextureType.CameraTarget, Src);
            int k = Kernel(c, "CabinIn"); c.SetComputeTextureParam(light, k, "_Color", Src); c.SetComputeTextureParam(light, k, "_Out", Lin); c.DispatchCompute(light, k, Groups(w), Groups(h), 1);
            k = Kernel(c, "Gi"); c.SetComputeTextureParam(light, k, "_DirectTex", Lin); c.SetComputeTextureParam(light, k, "_Out", Gi); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1);
            k = Kernel(c, "GiFilter"); c.SetComputeTextureParam(light, k, "_GiTex", Gi); c.SetComputeTextureParam(light, k, "_GiHist", history); c.SetComputeTextureParam(light, k, "_Out", Gf); c.DispatchCompute(light, k, Groups(lw), Groups(lh), 1); c.CopyTexture(Gf, history);
            k = Kernel(c, "CabinOut"); c.SetComputeTextureParam(light, k, "_Color", Src); c.SetComputeTextureParam(light, k, "_GiTex", Gf); c.SetComputeTextureParam(light, k, "_Out", Dst); c.DispatchCompute(light, k, Groups(w), Groups(h), 1); c.Blit(Dst, BuiltinRenderTextureType.CameraTarget);
        }
        int Kernel(CommandBuffer c, string name)
        {
            int k = light.FindKernel(name); c.SetComputeTextureParam(light, k, "_DepthTex", depth);
            c.SetComputeTextureParam(light, k, "_G0", BuiltinRenderTextureType.GBuffer0); c.SetComputeTextureParam(light, k, "_G2", BuiltinRenderTextureType.GBuffer2); c.SetComputeTextureParam(light, k, "_ClassTex", Texture2D.blackTexture); /* no leaves in here, but an unset input stops the whole step */ return k;
        }

        void Drop() { if (depth != null) depth.Release(); if (history != null) history.Release(); }
        void OnDestroy() { if (cam != null) cam.RemoveCommandBuffer(CameraEvent.AfterLighting, buffer); buffer?.Release(); Drop(); if (light != null) Destroy(light); }
    }
}
