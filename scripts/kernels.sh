#!/usr/bin/env bash
# kernels.sh : graphics time of each compute step on its own, by repeating it 40 times at the end of a frame.
# Inputs are whatever the last frame left bound, so shapes and sizes are real even if the picture is not.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/kern.csx <<'X'
using System.Reflection;
using UnityEngine.Rendering;
var F = BindingFlags.NonPublic | BindingFlags.Instance; var cam = FlightCamera.fetch.mainCamera; var lv = cam.GetComponents<MonoBehaviour>().First(m => m.GetType().Name == "LocalView"); var asm = lv.GetType().Assembly; var ld = asm.GetType("Firmament.Loader").GetProperty("Instance").GetValue(null); var S = (Dictionary<string, ComputeShader>)ld.GetType().GetField("Shaders").GetValue(ld);
int w = cam.pixelWidth, h = cam.pixelHeight; var res = new List<string>(); var probe = new ComputeBuffer(1, 4); probe.SetData(new int[1]); var one = new int[1]; var sw = new System.Diagnostics.Stopwatch();
var blit = new CommandBuffer(); int a = Shader.PropertyToID("_kA"), b = Shader.PropertyToID("_kB"); blit.GetTemporaryRT(a, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf); blit.GetTemporaryRT(b, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGBHalf); for (int i = 0; i < 20; i++) { blit.Blit(a, b); blit.Blit(b, a); }
double m = 1e9; for (int i = 0; i < 12; i++) { await Tick.EndOfFrame; probe.GetData(one); sw.Restart(); Graphics.ExecuteCommandBuffer(blit); probe.GetData(one); m = Math.Min(m, sw.Elapsed.TotalMilliseconds); } res.Add("one full copy " + (m / 40).ToString("0.000")); blit.Release(); probe.Release();
return w + "x" + h + " ms: " + string.Join(", ", res);
X
timeout 100 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/kern.csx
