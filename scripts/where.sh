#!/usr/bin/env bash
# where.sh : removes one part of the renderer at a time and reports how much faster the frame gets
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/where.csx <<'X'
using UnityEngine.Rendering;
// Every variant gets a few frames in turn, over many rounds, so whatever else uses the card slows all of them alike.
QualitySettings.vSyncCount = 0; int cap = Application.targetFrameRate; Application.targetFrameRate = -1; var probe = new ComputeBuffer(1, 4); probe.SetData(new int[1]); var one = new int[1]; var sw = new System.Diagnostics.Stopwatch();
var evs = new[] { CameraEvent.BeforeGBuffer, CameraEvent.BeforeLighting, CameraEvent.AfterLighting, CameraEvent.BeforeForwardAlpha, CameraEvent.BeforeImageEffects }; var all = new List<(Camera c, CameraEvent e, CommandBuffer b)>();
foreach (var cam in Camera.allCameras) foreach (var e in evs) foreach (var b in cam.GetCommandBuffers(e).Where(x => x.name.StartsWith("Firmament"))) all.Add((cam, e, b));
var names = new List<string> { "full" }; names.AddRange(all.Select(x => x.b.name.Substring(10))); names.Add("everything"); var t = names.Select(_ => new List<double>()).ToArray();
Action<int, bool> set = (v, on) => { for (int i = 0; i < all.Count; i++) if (v == names.Count - 1 || i == v - 1) { var x = all[i]; if (on) x.c.AddCommandBuffer(x.e, x.b); else x.c.RemoveCommandBuffer(x.e, x.b); } };
for (int r = 0; r < 9; r++) for (int v = 0; v < names.Count; v++) { set(v, false); for (int i = 0; i < 4; i++) { await Tick.LateUpdate; probe.GetData(one); sw.Restart(); await Tick.EndOfFrame; probe.GetData(one); if (i > 1) t[v].Add(sw.Elapsed.TotalMilliseconds); } set(v, true); }
Func<int, double, double> q = (v, p) => { t[v].Sort(); return t[v][(int)(t[v].Count * p)]; }; var res = names.Select((n, v) => v == 0 ? "full " + q(0, .1).ToString("0.0") + "/" + q(0, .3).ToString("0.0") : n + " costs " + (q(0, .1) - q(v, .1)).ToString("0.0") + "/" + (q(0, .3) - q(v, .3)).ToString("0.0"));
probe.Release(); Application.targetFrameRate = cap; return Screen.width + "x" + Screen.height + " ms at 10%/30% | " + string.Join(" | ", res);
X
timeout 170 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/where.csx
