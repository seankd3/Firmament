#!/usr/bin/env bash
# gpucost.sh : milliseconds of GPU time per Firmament stage in the current view. Each stage is repeated within a frame
# until the graphics card dominates, so the slope is meaningful even when the processor is busy.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/cost.csx <<'X'
using UnityEngine.Rendering;
var cam = FlightCamera.fetch.mainCamera; QualitySettings.vSyncCount = 0; int cap = Application.targetFrameRate; Application.targetFrameRate = -1; var res = new List<string>();
var probe = new ComputeBuffer(1, 4); var one = new int[1];
Func<Task<float>> med = async () => { var t = new List<float>(); await Wait.Frames(3); for (int i = 0; i < 9; i++) { await Wait.Frames(1); t.Add(Time.unscaledDeltaTime); } t.Sort(); return t[2] * 1000; };
foreach (var (e, n) in new[] { (CameraEvent.BeforeLighting, "grass"), (CameraEvent.AfterLighting, "light+sea"), (CameraEvent.BeforeForwardAlpha, "air+clouds+fx"), (CameraEvent.BeforeImageEffects, "image") }) {
  var b = cam.GetCommandBuffers(e).FirstOrDefault(x => x.name.StartsWith("Firmament")); if (b == null) continue; int N = 12;
  float a = await med(); for (int i = 0; i < N; i++) cam.AddCommandBuffer(e, b); float c = await med(); for (int i = 0; i < N; i++) cam.AddCommandBuffer(e, b); float d = await med();
  cam.RemoveCommandBuffer(e, b); cam.AddCommandBuffer(e, b); res.Add(n + " " + ((d - c) / N).ToString("0.00") + " ms (frame " + a.ToString("0") + "/" + c.ToString("0") + "/" + d.ToString("0") + ")"); }
probe.Release(); Application.targetFrameRate = cap; return Screen.width + "x" + Screen.height + " | " + string.Join(" | ", res);
X
timeout 200 scripts/ksph run --instance $ROOT/instances/retooled run/cost.csx
