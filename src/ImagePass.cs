using UnityEngine;
using UnityEngine.Rendering;

namespace Firmament
{
    /// <summary>Glow, exposure and film colour. Runs once, on whichever camera draws the last 3D layer of the view.</summary>
    public class ImagePass : MonoBehaviour
    {
        Camera cam; CommandBuffer buffer; ComputeShader comp; ComputeBuffer exposure; int frame;
        static ImagePass current;
        const int Mips = 7;
        static readonly RenderTargetIdentifier Target = BuiltinRenderTextureType.CameraTarget;
        static int Id(string s) => Shader.PropertyToID(s);
        static readonly int Dst = Id("_FirmImgDst");
        static int Groups(int n) => (n + 7) / 8;
        static Vector4 Size(int w, int h) => new Vector4(w, h, 1f / w, 1f / h);
        static void Temp(CommandBuffer c, int id, int w, int h) => c.GetTemporaryRT(id, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, 1, true);

        /// <summary>Moves the pass to the given camera, or turns it off with null.</summary>
        public static void Assign(Camera target)
        {
            // Runs every frame, so it must not search the scene: there is only ever one pass, and this is it.
            if (current != null && current.cam == target) return;
            if (current != null) DestroyImmediate(current);
            current = target != null ? target.gameObject.AddComponent<ImagePass>() : null;
        }

        void Awake()
        {
            cam = GetComponent<Camera>(); comp = Instantiate(Loader.Instance.Shaders["composite"]);
            exposure = new ComputeBuffer(1, 4); exposure.SetData(new float[] { 1 }); buffer = new CommandBuffer { name = "Firmament image" }; cam.AddCommandBuffer(CameraEvent.BeforeImageEffects, buffer);
        }

        void OnPreCull()
        {
            var o = Options.Now; cam.allowHDR = true;
            comp.SetVector("_Grade", new Vector4(o.Exposure, o.Bloom, o.Vignette, o.Saturation)); comp.SetFloat("_Dt", Mathf.Min(Time.unscaledDeltaTime, .25f)); comp.SetFloat("_Frame", frame++); var ship = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null; comp.SetFloat("_Space", ship != null && ship.atmDensity < .01 && ship.altitude > 0 ? 1 : 0); // deep water and night are dark too, and need their eyes open
            comp.SetVector("_Size", Size(cam.pixelWidth, cam.pixelHeight)); Build(cam.pixelWidth, cam.pixelHeight);
        }

        static readonly int[] Down = Ids("_FirmDn"), Up = Ids("_FirmUp");
        static int[] Ids(string s) { var a = new int[Mips]; for (int i = 0; i < Mips; i++) a[i] = Id(s + i); return a; }

        void Build(int w, int h)
        {
            var c = buffer; c.Clear(); c.GetTemporaryRT(Dst, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, 1, true); /* finished and dithered: eight bits hold it */ c.SetRenderTarget(Dst); /* let go of the picture, so it can be read where it lies */
            int k = comp.FindKernel("ExposureKernel"); c.SetComputeTextureParam(comp, k, "_Color", Target); c.SetComputeBufferParam(comp, k, "_Exposure", exposure); c.DispatchCompute(comp, k, 1, 1, 1);
            int d = comp.FindKernel("BloomDown"), u = comp.FindKernel("BloomUp"); var sz = new Vector2Int[Mips];
            for (int i = 0; i < Mips; i++)
            {
                sz[i] = new Vector2Int(Mathf.Max(1, w >> (i + 1)), Mathf.Max(1, h >> (i + 1))); Temp(c, Down[i], sz[i].x, sz[i].y);
                c.SetComputeFloatParam(comp, "_FirstMip", i == 0 ? 1 : 0); c.SetComputeVectorParam(comp, "_Low", Size(sz[i].x, sz[i].y)); c.SetComputeVectorParam(comp, "_SrcSize", i == 0 ? Size(w, h) : Size(sz[i - 1].x, sz[i - 1].y));
                c.SetComputeTextureParam(comp, d, "_Src", i == 0 ? Target : (RenderTargetIdentifier)Down[i - 1]); c.SetComputeTextureParam(comp, d, "_Out", Down[i]); c.DispatchCompute(comp, d, Groups(sz[i].x), Groups(sz[i].y), 1);
            }
            int last = Down[Mips - 1];
            for (int i = Mips - 2; i >= 0; i--)
            {
                Temp(c, Up[i], sz[i].x, sz[i].y); c.SetComputeVectorParam(comp, "_Low", Size(sz[i].x, sz[i].y)); c.SetComputeVectorParam(comp, "_SrcSize", Size(sz[i + 1].x, sz[i + 1].y));
                c.SetComputeTextureParam(comp, u, "_Src", last); c.SetComputeTextureParam(comp, u, "_Bloom", Down[i]); c.SetComputeTextureParam(comp, u, "_Out", Up[i]); c.DispatchCompute(comp, u, Groups(sz[i].x), Groups(sz[i].y), 1); last = Up[i];
            }
            k = comp.FindKernel("Final"); c.SetComputeTextureParam(comp, k, "_Color", Target); c.SetComputeTextureParam(comp, k, "_Bloom", last); c.SetComputeBufferParam(comp, k, "_Exposure", exposure); c.SetComputeTextureParam(comp, k, "_Out", Dst);
            c.DispatchCompute(comp, k, Groups(w), Groups(h), 1); c.Blit(Dst, Target);
        }

        void OnDestroy() { if (cam != null) cam.RemoveCommandBuffer(CameraEvent.BeforeImageEffects, buffer); buffer?.Release(); exposure?.Release(); if (comp != null) Destroy(comp); }
    }
}
