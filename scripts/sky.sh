#!/usr/bin/env bash
# sky.sh <prefix> <body> <altitude> <sun-angle> <name:yaw-from-sun:pitch> ... : shoots the sky from there with the ship hidden and its fire off
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; P=$1; J=$ROOT/instances/${INST:-retooled}
timeout 20 scripts/ksph run --instance $J -e 'FlightDriver.SetPause(false); FlightCamera.fetch.enabled = true; return 1;' >/dev/null; [ -n "${STAY:-}" ] || { sleep 1; scripts/pad.sh >/dev/null; }
[ -n "${STAY:-}" ] || scripts/world.sh sky_ $2 $3 $4 38 1 .3 | cut -c1-80; shift 4
for v in "$@"; do IFS=: read -r n yaw pit <<< "$v"; cat > run/sky.csx <<X
FlightDriver.SetPause(false); GameEvents.onHideUI.Fire(); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); var fc = FlightCamera.fetch; var vs = FlightGlobals.ActiveVessel;
foreach (var r in vs.GetComponentsInChildren<Renderer>()) r.enabled = false; /* the ship out of the way: this is a picture of the sky */
var up = (Vector3)(vs.GetWorldPos3D() - vs.mainBody.position).normalized; var s = Vector3.ProjectOnPlane((Vector3)(Planetarium.fetch.Sun.position - vs.GetWorldPos3D()), up).normalized; var t = fc.mainCamera.transform; var OT = AppDomain.CurrentDomain.GetAssemblies().Last(x => x.GetName().Name.StartsWith("Firmament")).GetType("Firmament.Options"); OT.GetField("Exhaust").SetValue(OT.GetField("Now").GetValue(null), ${FIRE:-false});
await Wait.RealSeconds(.5f); if (fc.mode != FlightCamera.Modes.FREE) { fc.setMode(FlightCamera.Modes.FREE); await Wait.Frames(4); } fc.SetDistanceImmediate(60f); float hdg = fc.camHdg, pc = -(${pit}f) * Mathf.Deg2Rad; for (int k = 0; k < 4; k++) { fc.camPitch = pc; fc.camHdg = hdg; await Wait.RealSeconds(1.2f); hdg += (${yaw}f - Vector3.SignedAngle(s, Vector3.ProjectOnPlane(t.forward, up), up)) * Mathf.Deg2Rad; pc = Mathf.Clamp(pc + (90 - Vector3.Angle(t.forward, up) - (${pit}f)) * Mathf.Deg2Rad * 1.3f, -1.5f, 1.5f); }
fc.camHdg = hdg; fc.SetDistanceImmediate(60f); await Wait.RealSeconds(1.2f); await Wait.Frames(${FR:-20}); float yaw = Vector3.SignedAngle(s, Vector3.ProjectOnPlane(t.forward, up), up), pit = 90 - Vector3.Angle(t.forward, up);
await Tick.EndOfFrame; var c = ScreenCapture.CaptureScreenshotAsTexture(); System.IO.File.WriteAllBytes(@"Z:$ROOT/run/shots/${P}_$n.png", c.EncodeToPNG()); return "${P}_$n yaw " + yaw.ToString("0") + " pitch " + pit.ToString("0");
X
timeout 90 scripts/ksph run --instance $J run/sky.csx; done
timeout 20 scripts/ksph run --instance $J -e 'var OT = AppDomain.CurrentDomain.GetAssemblies().Last(x => x.GetName().Name.StartsWith("Firmament")).GetType("Firmament.Options"); OT.GetField("Exhaust").SetValue(OT.GetField("Now").GetValue(null), true); return "fire back on";'
