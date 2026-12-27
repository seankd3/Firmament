#!/usr/bin/env bash
# frame.sh <label> [width height] : time from before rendering until the graphics card is done, over 70 frames
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/frame.csx <<X
if (${2:-1920} != Screen.width) { Screen.SetResolution(${2:-1920}, ${3:-1080}, false); await Wait.RealSeconds(4); }
QualitySettings.vSyncCount = 0; int cap = Application.targetFrameRate; Application.targetFrameRate = -1; await Wait.RealSeconds(2);
var probe = new ComputeBuffer(1, 4); probe.SetData(new int[1]); var one = new int[1]; var sw = new System.Diagnostics.Stopwatch(); var t = new List<double>();
for (int i = 0; i < 200; i++) { await Tick.LateUpdate; probe.GetData(one); sw.Restart(); await Tick.EndOfFrame; probe.GetData(one); t.Add(sw.Elapsed.TotalMilliseconds); }
t.Sort(); probe.Release(); Application.targetFrameRate = cap; await Screenshot.Capture(@"Z:$ROOT/run/shots/fr_$1.png");
return "$1 " + Screen.width + "x" + Screen.height + " best " + t[0].ToString("0.0") + " tenth " + t[20].ToString("0.0") + " median " + t[100].ToString("0.0") + " ms, video memory " + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576) + " MB";
X
timeout 90 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/frame.csx
