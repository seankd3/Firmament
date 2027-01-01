#!/usr/bin/env bash
# ground.sh <name> <body> <lat> <lon> <height> <hour 0-6 or -> [distance heading pitch] : hovers just above the surface
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/gr_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); CheatOptions.NoCrashDamage = CheatOptions.UnbreakableJoints = true;
var b = FlightGlobals.Bodies.First(x => x.bodyName == "$2"); var v = FlightGlobals.ActiveVessel; double lat = $3, lon = $4; string hr = "$6";
if (hr != "-") for (int i = 0; i < 3; i++) { var s = (Planetarium.fetch.Sun.position - b.position).normalized; double f = double.Parse(hr) / 6 - (((lon - b.GetLongitude(b.position + s * b.Radius)) / 360 + .5) % 1 + 1) % 1; f -= Math.Floor(f); if (f > .998) break; Planetarium.SetUniversalTime(Planetarium.GetUniversalTime() + f * b.solarDayLength); await Wait.RealSeconds(.7); }
FlightGlobals.fetch.SetVesselPosition(b.flightGlobalsIndex, lat, lon, $5, 0, 0, true, false); await Wait.RealSeconds(${SETTLE:-8});
var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.FREE); fc.SetDistanceImmediate(${7:-40}f); fc.camHdg = ${8:-1.2}f; fc.camPitch = ${9:-0.08}f; await Wait.RealSeconds(3);
// On a slope the camera can end up inside the hill, and the land seen from below has a black gap in it. Raise it until it stands clear.
double Over() { var r = (Vector3d)fc.mainCamera.transform.position - b.position; return b.pqsController == null ? 99 : r.magnitude - b.pqsController.GetSurfaceHeight(QuaternionD.Inverse(b.bodyTransform.rotation) * r.normalized); } double first = Over(); for (int i = 0; i < 12 && Over() < ${CLEAR:-1.5}; i++) { fc.camPitch += .08f; await Wait.RealSeconds(.6f); }
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); return "$1 " + v.mainBody.bodyName + " above ground " + v.heightFromTerrain.ToString("0") + " biome " + ScienceUtil.GetExperimentBiome(b, v.latitude, v.longitude) + " " + v.situation + " camera " + Over().ToString("0.0") + " m up" + (first < ${CLEAR:-1.5} ? " (raised from " + first.ToString("0.0") + ")" : "");
X
timeout 90 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/gr_$1.csx
