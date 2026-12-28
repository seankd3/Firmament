#!/usr/bin/env bash
# glide.sh <name> <height> <metres-per-frame> : popping while the camera travels forward over the ground. Game paused. Small blocks
# of each frame are searched for in the next one; what cannot be found again has appeared, vanished or changed.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; mkdir -p run/motion; rm -f run/motion/$1_*
cat > run/gl.csx <<Y
FlightDriver.SetPause(true); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); var fc = FlightCamera.fetch; var t = fc.mainCamera.transform; var v = FlightGlobals.ActiveVessel; fc.enabled = false; var up = (Vector3)FlightGlobals.upAxis; var go = Quaternion.AngleAxis(${4:-60}f, up) * Vector3.Cross(up, Vector3.up).normalized; var from = (Vector3)v.CoM + go * 15; var shots = new List<byte[]>(); float gy = 0; bool first = true;
for (int i = -90; i < 24; i++) { var at = from + go * ((i + 90) * ${3}f); if (Physics.Raycast(at + up * 300, -up, out var hit, 900, 1 << 15)) { float y = Mathf.Max(Vector3.Dot(hit.point - from, up), v.mainBody.ocean ? -(float)v.altitude : -1e9f); /* over water, keep above the water */ gy = first ? y : Mathf.Lerp(gy, y, .1f); first = false; } t.position = at + up * (gy - Vector3.Dot(at - from, up) + ${2}f); t.rotation = Quaternion.LookRotation(go - up * .22f, up); await Tick.EndOfFrame; if (i < 0) continue; var s = ScreenCapture.CaptureScreenshotAsTexture(); shots.Add(s.EncodeToPNG()); UnityEngine.Object.Destroy(s); }
t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; fc.enabled = true; FlightDriver.SetPause(false); for (int i = 0; i < shots.Count; i++) System.IO.File.WriteAllBytes(@"Z:$ROOT/run/motion/$1_" + i.ToString("00") + ".png", shots[i]); return "ok";
Y
timeout 120 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/gl.csx
tools/py/bin/python -I - "$1" <<'P'
import sys,glob,numpy as np
from PIL import Image
n=sys.argv[1]; a=[np.asarray(Image.open(f).convert('L').resize((960,540),Image.BOX),dtype=np.float32) for f in sorted(glob.glob(f'run/motion/{n}_*.png'))]; B=12; H,W=540//B*B,960//B*B; tot=[]; worst=np.zeros((H//B,W//B))
def cost(p,q):
    best=np.full((H//B,W//B),1e9,np.float32)
    for dy in range(-7,8):
        for dx in range(-9,10):
            d=np.abs(p-np.roll(q,(dy,dx),(0,1)))[:H,:W].reshape(H//B,B,W//B,B).mean((1,3)); np.minimum(best,d,out=best)
    return best
for p,q in zip(a[:-1:2],a[1::2]): c=np.minimum(cost(p,q),1e3); c[:1]=c[-2:]=0; c[:,:1]=c[:,-1:]=0; tot.append(c); worst=np.maximum(worst,c)
t=np.stack(tot); print(n,'raw change %.1f'%np.mean([abs(x-y).mean() for x,y in zip(a,a[1:])]),'unmatched mean %.2f'%t.mean(),'blocks over 10: %.2f%% per step'%(100*(t>10).mean()),'over 20: %.2f%%'%(100*(t>20).mean()))
Image.fromarray(np.clip(worst*8,0,255).astype(np.uint8)).resize((960,540),0).save(f'run/shots/{n}_glide.png')
P
