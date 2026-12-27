#!/usr/bin/env bash
# world.sh <name> <body> <altitude> <sun-angle-deg> [distance heading pitch] : low orbit of any body, that far from noon
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/w_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); CheatOptions.IgnoreMaxTemperature = CheatOptions.UnbreakableJoints = CheatOptions.NoCrashDamage = true;
var b = FlightGlobals.Bodies.First(x => x.bodyName == "$2"); var v = FlightGlobals.ActiveVessel; double r = b.Radius + $3; if ($3 < 0) r = b.Radius; OrbitPhysicsManager.HoldVesselUnpack(9999); v.GoOnRails(); v.Landed = v.Splashed = false;
double ut = Planetarium.GetUniversalTime(); double Off(double lan) { var o = new Orbit(0, 0.0001, r, lan, 0, 0, ut, b); o.Init(); var u = o.getRelativePositionAtUT(ut).xzy.normalized; var s = (Planetarium.fetch.Sun.position - b.position).normalized; var n = o.GetOrbitNormal().xzy.normalized; return Math.Atan2(Vector3d.Dot(Vector3d.Cross(s, u), n), Vector3d.Dot(s, u)) * 57.29578; }
double a0 = Off(0), sg = Math.Sign(Math.IEEERemainder(Off(30) - a0, 360)), lan1 = ((sg * ($4 - a0)) % 360 + 360) % 360;
FlightGlobals.fetch.SetShipOrbit(b.flightGlobalsIndex, 0.0001, r, 0, lan1, 0, 0, ut); v.orbitDriver.SetOrbitMode(OrbitDriver.UpdateMode.UPDATE); v.orbitDriver.updateFromParameters(); await Wait.RealSeconds(${SETTLE:-6});
if (FlightGlobals.ActiveVessel == null || double.IsNaN(v.altitude)) return "$1 LOST the ship";
Func<double> ang = () => { var u = (v.GetWorldPos3D() - b.position).normalized; var s = (Planetarium.fetch.Sun.position - b.position).normalized; return Vector3d.Angle(s, u); };
var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.ORBITAL); await Wait.Frames(3); fc.setMode(FlightCamera.Modes.FREE); await Wait.Frames(3); fc.SetDistanceImmediate(${5:-38}f); fc.camHdg = ${6:-2.2}f; fc.camPitch = ${7:-0.12}f; await Wait.RealSeconds(${WAIT:-3});
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); return "$1 " + v.mainBody.bodyName + " alt " + v.altitude.ToString("0") + " ground " + v.heightFromTerrain.ToString("0") + " angle " + ang().ToString("0") + " v " + v.obt_velocity.magnitude.ToString("0") + " rho " + v.atmDensity.ToString("0.0000");
X
timeout 90 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/w_$1.csx
