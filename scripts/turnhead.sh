#!/usr/bin/env bash
# turnhead.sh <name> [degrees-per-frame] : flicker while the camera really turns. Game paused, camera turned on the spot, each frame
# then warped back onto its neighbours (a pure turn can be undone exactly), so only what changes by itself is left.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; mkdir -p run/motion; rm -f run/motion/$1_*; D=${2:-0.15}
cat > run/th.csx <<Y
FlightDriver.SetPause(true); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); var fc = FlightCamera.fetch; var cam = fc.mainCamera; var t = cam.transform; var p = t.position; var r = t.rotation; fc.enabled = false; float scale = Time.timeScale; if (${WIND:-0} == 0) Time.timeScale = 0; float began = Time.time; /* leaves in the wind are movement, not flicker: time must stand still */ var shots = new List<byte[]>(); double fov = cam.fieldOfView;
for (int i = -40; i < 16; i++) { t.position = p; t.rotation = r * Quaternion.Euler(0, i * ${D}f, 0); await Tick.EndOfFrame; if (i < 0) continue; var s = ScreenCapture.CaptureScreenshotAsTexture(); shots.Add(s.EncodeToPNG()); UnityEngine.Object.Destroy(s); }
t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; fc.enabled = true; float passed = Time.time - began; Time.timeScale = scale; FlightDriver.SetPause(false); for (int i = 0; i < shots.Count; i++) System.IO.File.WriteAllBytes(@"Z:$ROOT/run/motion/$1_" + i.ToString("00") + ".png", shots[i]); return "fov " + fov + " scale " + scale + " seconds passed " + passed;
Y
SAID=$(timeout 100 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/th.csx); echo "$1 $SAID"; F=$(grep -o '[0-9.]*' <<<"$SAID" | head -1)
tools/py/bin/python -I - "$1" "$D" "${F:-60}" <<'P'
import sys,glob,numpy as np
from PIL import Image
n,d,fov=sys.argv[1],float(sys.argv[2]),float(sys.argv[3]); a=[np.asarray(Image.open(f).convert('L'),dtype=np.float32) for f in sorted(glob.glob(f'run/motion/{n}_*.png'))]; h,w=a[0].shape; f=h/2/np.tan(np.radians(fov/2))
Y,X=np.mgrid[0:h,0:w].astype(np.float32); x,y=(X-w/2+.5)/f,(Y-h/2+.5)/f
def warp(img,deg):  # what this view would see in a frame turned by deg to the right
    c,s=np.cos(np.radians(deg)),np.sin(np.radians(deg)); xr,zr=c*x-s,s*x+c; u,v=xr/zr*f+w/2-.5,y/zr*f+h/2-.5; i,j=np.clip(np.floor(u).astype(int),0,w-2),np.clip(np.floor(v).astype(int),0,h-2); p,q=np.clip(u-i,0,1),np.clip(v-j,0,1)
    return (img[j,i]*(1-p)+img[j,i+1]*p)*(1-q)+(img[j+1,i]*(1-p)+img[j+1,i+1]*p)*q
raw=np.mean([abs(a[k+1]-a[k]).mean() for k in range(len(a)-1)]); e=np.stack([abs(a[k]-(warp(a[k-1],-d)+warp(a[k+1],d))/2) for k in range(1,len(a)-1)]).mean(0)[:,40:-40]
print(n,'turned: raw change %.1f'%raw,'left after undoing the turn %.2f'%e.mean(),'pixels over 12: %.2f%%'%(100*(e>12).mean()),'| bands top %.2f mid %.2f low %.2f'%tuple(e[k*h//3:(k+1)*h//3].mean() for k in range(3)))
Image.fromarray(np.clip(e*8,0,255).astype(np.uint8)).save(f'run/shots/{n}_turn.png')
P
