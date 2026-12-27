#!/usr/bin/env bash
# world.sh <name> <body> <altitude> <sun-angle-deg> [distance heading pitch] : low orbit of any body, that far from noon
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/w_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); CheatOptions.IgnoreMaxTemperature = CheatOptions.UnbreakableJoints = CheatOptions.NoCrashDamage = true;
var b = FlightGlobals.Bodies.First(x => x.bodyName == "$2"); var v = FlightGlobals.ActiveVessel; double r = b.Radius + $3; if ($3 < 0) r = b.Radius; OrbitPhysicsManager.HoldVesselUnpack(9999); v.GoOnRails(); v.Landed = v.Splashed = false;
FlightGlobals.fetch.SetShipOrbit(b.flightGlobalsIndex, 0, r, 0, 0, 0, 0, Planetarium.GetUniversalTime()); await Wait.RealSeconds(4);
Func<double> ang = () => { var u = (v.GetWorldPos3D() - b.position).normalized; var s = (Planetarium.fetch.Sun.position - b.position).normalized; var n = v.orbit.GetOrbitNormal().xzy.normalized; return Math.Atan2(Vector3d.Dot(Vector3d.Cross(s, u), n), Vector3d.Dot(s, u)) * 57.29578; };
double a0 = ang(); double step = 30; v.orbit.LAN += step; v.orbit.Init(); v.orbit.UpdateFromUT(Planetarium.GetUniversalTime()); v.orbitDriver.updateFromParameters(); await Wait.RealSeconds(1); double a1 = ang(); double sg = Math.Sign(Math.IEEERemainder(a1 - a0, 360));
v.orbit.LAN += sg * Math.IEEERemainder($4 - a1, 360); v.orbit.Init(); v.orbit.UpdateFromUT(Planetarium.GetUniversalTime()); v.orbitDriver.updateFromParameters(); await Wait.RealSeconds(${SETTLE:-4});
var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.ORBITAL); await Wait.Frames(3); fc.setMode(FlightCamera.Modes.FREE); await Wait.Frames(3); fc.SetDistanceImmediate(${5:-38}f); fc.camHdg = ${6:-2.2}f; fc.camPitch = ${7:-0.12}f; await Wait.RealSeconds(${WAIT:-3});
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); return "$1 " + v.mainBody.bodyName + " alt " + v.altitude.ToString("0") + " ground " + v.heightFromTerrain.ToString("0") + " angle " + ang().ToString("0") + " v " + v.srf_velocity.magnitude.ToString("0") + " rho " + v.atmDensity.ToString("0.0000");
X
timeout 90 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/w_$1.csx
