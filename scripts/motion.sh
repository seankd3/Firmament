#!/usr/bin/env bash
# On a paused game the heading below has no effect: use turnhead.sh to test a turning camera.
# motion.sh <name> [degrees-per-frame] : 16 consecutive frames, still or panning, then a flicker report.
# Still view: per-pixel spread over time shows shimmer. Heat map saved as run/shots/<name>_flicker.png.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; mkdir -p run/motion; rm -f run/motion/$1_*
cat > run/mo_$1.csx <<X
Time.captureFramerate = 30; var fc = FlightCamera.fetch; var shots = new List<byte[]>(); await Wait.Frames(60); int W = Screen.width / 2, H = Screen.height / 2;
for (int i = 0; i < 16; i++) { fc.camHdg += ${2:-0}f * .0174533f; await Tick.EndOfFrame; var t = ScreenCapture.CaptureScreenshotAsTexture(); shots.Add(t.EncodeToPNG()); UnityEngine.Object.Destroy(t); }
Time.captureFramerate = 0; for (int i = 0; i < shots.Count; i++) System.IO.File.WriteAllBytes(@"Z:$ROOT/run/motion/$1_" + i.ToString("00") + ".png", shots[i]); return shots.Count + " frames";
X
timeout 100 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/mo_$1.csx
tools/py/bin/python -I - "$1" "${2:-0}" <<'P'
import sys,glob,numpy as np
from PIL import Image
n,pan=sys.argv[1],float(sys.argv[2]); a=np.stack([np.asarray(Image.open(f).convert('L'),dtype=np.float32) for f in sorted(glob.glob(f'run/motion/{n}_*.png'))])
d2=np.abs(a[2:]-2*a[1:-1]+a[:-2]).mean(0)  # change that reverses: smooth motion mostly cancels, flicker does not
h=a.shape[1]; print(n,'mean flicker %.2f'%d2.mean(),'pixels over 12: %.2f%%'%(100*(d2>12).mean()),'sky %.2f mid %.2f ground %.2f'%(d2[:h//3].mean(),d2[h//3:2*h//3].mean(),d2[2*h//3:].mean()))
Image.fromarray(np.clip(d2*8,0,255).astype(np.uint8)).save(f'run/shots/{n}_flicker.png')
P
