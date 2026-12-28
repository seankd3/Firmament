#!/usr/bin/env bash
# border.sh <name> : glides across the invisible line where the plant grid's origin jumps, and compares the frame before with the one after
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/bo.csx <<Y
FlightDriver.SetPause(true); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); const double W = 5570.56; var fc = FlightCamera.fetch; var t = fc.mainCamera.transform; var v = FlightGlobals.ActiveVessel; var b = v.mainBody; fc.enabled = false; var up = (Vector3)FlightGlobals.upAxis; var inv = QuaternionD.Inverse(b.bodyTransform.rotation);
Vector3d B(Vector3 w) => inv * ((Vector3d)w - b.position); int Cell(Vector3 w) { var q = B(w); return (int)Math.Floor(q.x / W) * 7919 + (int)Math.Floor(q.y / W) * 104729 + (int)Math.Floor(q.z / W); }
float G(Vector3 w) => Physics.Raycast(w + up * 1500, -up, out var hit, 4000, 1 << 15) ? Vector3.Dot(hit.point - w, up) : 0; var p0 = (Vector3)v.CoM; float best = 1e9f; Vector3 dir = default; int c0 = Cell(p0 + up * 25);
for (int a = 0; a < 360; a += 5) { var go = Quaternion.AngleAxis(a, up) * Vector3.Cross(up, Vector3.up).normalized; for (float s = 20; s < 5000 && s < best; s += 4) { var w = p0 + go * s; if (Cell(w + up * (G(w) + ${2:-25})) != c0) { best = s; dir = go; break; } } } if (best > 1e8f) { fc.enabled = true; FlightDriver.SetPause(false); return "no border near"; }
var from = p0 + dir * (best - 60); float y0 = G(from) + ${2:-25}; int n = 0, last = 0; bool crossed = false; var shots = new List<byte[]>(); var ids = new List<int>(); byte[] prev = null;
for (int i = 0; i < 400; i++) { t.position = from + dir * (i * .3f) + up * y0; t.rotation = Quaternion.LookRotation(dir - up * .25f, up); int c = Cell(t.position); await Tick.EndOfFrame; var s = ScreenCapture.CaptureScreenshotAsTexture(); var png = s.EncodeToJPG(95); UnityEngine.Object.Destroy(s); if (i > 40 && c != last && !crossed) { crossed = true; shots.Add(prev); shots.Add(png); n = i; } else if (crossed) { shots.Add(png); if (shots.Count > 4) break; } prev = png; last = c; }
t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; fc.enabled = true; FlightDriver.SetPause(false); for (int i = 0; i < shots.Count; i++) System.IO.File.WriteAllBytes(@"Z:$ROOT/run/shots/$1_x" + i + ".jpg", shots[i]); return "border at " + best.ToString("0") + " m, crossed on frame " + n + ", " + shots.Count + " pictures";
Y
timeout 170 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/bo.csx
tools/py/bin/python -I - "$1" <<'P'
import sys,numpy as np
from PIL import Image
n=sys.argv[1]; a=[np.asarray(Image.open(f'run/shots/{n}_x{i}.jpg').convert('L').resize((960,540),Image.BOX),dtype=np.float32) for i in range(5)]
print(n,'share of picture that changes, frame by frame (the first step crosses the border):',' '.join('%.2f%%'%(100*(abs(p-q)>14).mean()) for p,q in zip(a,a[1:])))
P
