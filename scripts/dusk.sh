#!/usr/bin/env bash
# dusk.sh <name> [first-hour last-hour frames] : holds one view and runs the sun down, saving a frame at each step, then looks for a
# brightness that jumps instead of gliding: a light, a sky or a piece of ground that switches over in one step.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; N=${4:-24}; rm -f run/motion/$1_*; mkdir -p run/motion
cat > run/dusk.csx <<X
var b = FlightGlobals.currentMainBody; var v = FlightGlobals.ActiveVessel; double day = b.solarDayLength; foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire();
Func<double> hour = () => { var s = (Planetarium.fetch.Sun.position - b.position).normalized; return ((v.longitude - b.GetLongitude(b.position + s * b.Radius)) / 360 + .5) % 1 * 6; };
for (int i = 0; i < $N; i++) { double want = ${2:-4.2} + (${3:-5.0} - ${2:-4.2}) * i / ($N - 1); for (int k = 0; k < 2; k++) { double f = want / 6 - hour() / 6; f -= Math.Floor(f); if (f > .9995) break; Planetarium.SetUniversalTime(Planetarium.GetUniversalTime() + f * day); await Wait.RealSeconds(.25f); } await Wait.RealSeconds(1.2f); await Tick.EndOfFrame; var t = ScreenCapture.CaptureScreenshotAsTexture(); System.IO.File.WriteAllBytes(@"Z:$ROOT/run/motion/$1_" + i.ToString("00") + ".png", t.EncodeToPNG()); UnityEngine.Object.Destroy(t); }
return "dusk to " + hour().ToString("0.00");
X
timeout 280 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/dusk.csx
tools/py/bin/python -I - "$1" <<'P'
import sys,glob,numpy as np
from PIL import Image
n=sys.argv[1]; a=np.stack([np.asarray(Image.open(f).convert('L').resize((48,27),Image.BOX),dtype=np.float32) for f in sorted(glob.glob(f'run/motion/{n}_*.png'))])
d=np.diff(a,axis=0); jump=np.abs(d[1:-1]-(d[:-2]+d[2:])/2); jump[:,:14]=0 # the sky's clouds move between steps; judge the ground, and the sky only by its darkest tenth
sky=np.percentile(a[:,:12].reshape(len(a),-1),10,axis=1); print(n,'clear sky',' '.join('%.0f'%v for v in sky)); i,y,x=np.unravel_index(jump.argmax(),jump.shape)
print(n,'mean brightness',' '.join('%.0f'%m for m in a.mean((1,2))[::3]),'| largest jump %.1f of 255 at step %d, column %d%% row %d%%'%(jump.max(),i+1,x*100//48,y*100//27),'| blocks jumping over 8: %d'%(jump>8).sum())
P
