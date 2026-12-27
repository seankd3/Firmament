#!/usr/bin/env bash
# gpucost.sh : milliseconds of GPU time per Firmament stage in the current view. Each stage is repeated within a frame
# until the graphics card dominates, so the slope is meaningful even when the processor is busy.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/cost.csx <<'X'
using UnityEngine.Rendering;
// Time from just before rendering until the card reports it has finished, best of many frames. Other programs can only
// make a sample slower, so the minimum is the honest one; repeating a stage N times isolates its own cost.
QualitySettings.vSyncCount = 0; int cap = Application.targetFrameRate; Application.targetFrameRate = -1; var res = new List<string>();
var probe = new ComputeBuffer(1, 4); probe.SetData(new int[1]); var one = new int[1]; var sw = new System.Diagnostics.Stopwatch();
Func<Task<double>> best = async () => { double m = 1e9; for (int i = 0; i < 18; i++) { await Tick.LateUpdate; probe.GetData(one); sw.Restart(); await Tick.EndOfFrame; probe.GetData(one); m = Math.Min(m, sw.Elapsed.TotalMilliseconds); } return m; };
double all = await best(), sum = 0; const int N = 48;
foreach (var cam in Camera.allCameras) foreach (var (e, n) in new[] { (CameraEvent.BeforeLighting, "grass+stones"), (CameraEvent.AfterLighting, "light+sea"), (CameraEvent.BeforeForwardAlpha, "air+clouds+fx"), (CameraEvent.BeforeImageEffects, "image") }) {
  var b = cam.GetCommandBuffers(e).FirstOrDefault(x => x.name.StartsWith("Firmament")); if (b == null) continue; double a = await best(); for (int i = 0; i < N; i++) cam.AddCommandBuffer(e, b); double c = await best();
  cam.RemoveCommandBuffer(e, b); cam.AddCommandBuffer(e, b); double ms = (c - a) / N; sum += ms; res.Add(n + " " + ms.ToString("0.00")); }
probe.Release(); Application.targetFrameRate = cap; return Screen.width + "x" + Screen.height + " ms: " + string.Join(", ", res) + ", total " + sum.ToString("0.00") + ", whole frame " + all.ToString("0.0");
X
timeout 280 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/cost.csx
