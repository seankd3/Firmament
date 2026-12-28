#!/usr/bin/env bash
# arrive.sh <name> <height> <metres-per-frame> [heading] : flies 160 frames fast and low, stops dead, and compares the picture on
# arrival with the same view two seconds later. Differences are plants and rocks that came late. Game paused.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/ar.csx <<Y
FlightDriver.SetPause(true); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); var fc = FlightCamera.fetch; var t = fc.mainCamera.transform; var v = FlightGlobals.ActiveVessel; fc.enabled = false; var up = (Vector3)FlightGlobals.upAxis; var go = Quaternion.AngleAxis(${4:-60}f, up) * Vector3.Cross(up, Vector3.up).normalized; var from = (Vector3)v.CoM + go * 15; float gy = 0; bool first = true; string s = "";
for (int leg = 0; leg < 3; leg++) { for (int i = 0; i <= 160; i++) { var at = from + go * ((leg * 160 + i) * ${3}f); if (Physics.Raycast(at + up * 900, -up, out var hit, 2500, 1 << 15)) { float y = Vector3.Dot(hit.point - from, up); gy = first ? y : Mathf.Max(Mathf.Lerp(gy, y, .1f), y - ${2}f * .5f); first = false; } t.position = at + up * (gy - Vector3.Dot(at - from, up) + ${2}f); t.rotation = Quaternion.LookRotation(go - up * .2f, up); await Tick.EndOfFrame; }
 await Wait.Frames(3); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1_" + leg + "a.png"); await Wait.Frames(120); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1_" + leg + "b.png"); }
t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; fc.enabled = true; FlightDriver.SetPause(false); return "flew " + (480 * ${3}f).ToString("0") + " m";
Y
timeout 150 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/ar.csx
tools/py/bin/python -I - "$1" <<'P'
import sys,numpy as np
from PIL import Image
n=sys.argv[1]; out=[]
for l in range(3):
    a,b=[np.asarray(Image.open(f'run/shots/{n}_{l}{k}.png').convert('L').resize((960,540),Image.BOX),dtype=np.float32) for k in 'ab']; d=abs(a-b); out.append('%.2f%% (mean %.2f)'%(100*(d>14).mean(),d.mean())); Image.fromarray(np.clip(d*6,0,255).astype(np.uint8)).save(f'run/shots/{n}_{l}d.png')
print(n,'picture that arrived late, per stop:',', '.join(out))
P
