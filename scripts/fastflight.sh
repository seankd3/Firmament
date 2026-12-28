#!/usr/bin/env bash
# fastflight.sh <name> <speed m/s> <height> : throws the ship along at speed over fresh ground, unpaused, then pauses and compares the
# picture at that instant with the same view three seconds later.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/ff.csx <<Y
GameEvents.onHideUI.Fire(); CheatOptions.IgnoreMaxTemperature = CheatOptions.UnbreakableJoints = CheatOptions.NoCrashDamage = true; var v = FlightGlobals.ActiveVessel; var b = v.mainBody; var fc = FlightCamera.fetch; string s = "";
FlightGlobals.fetch.SetVesselPosition((b = FlightGlobals.Bodies.First(x => x.bodyName == "${BODY:-Kerbin}")).flightGlobalsIndex, ${LAT:-5}, ${LON:--80}, ${START:-$3}, 0, 0, true, false); await Wait.RealSeconds(2); v = FlightGlobals.ActiveVessel; var start = v.GetWorldPos3D() - b.position; var r0 = b.bodyTransform.rotation; Vector3d s0 = QuaternionD.Inverse(b.bodyTransform.rotation) * start; float t0 = Time.time;
while (Time.time - t0 < 14) { var up = (Vector3)FlightGlobals.upAxis; var east = Vector3.Cross(up, (Vector3)b.angularVelocity.normalized).normalized; if (Vector3.Dot(east, (Vector3)b.getRFrmVel(v.CoM)) < 0) east = -east; double h = v.heightFromTerrain < 0 ? v.altitude : v.heightFromTerrain; var want = (Vector3d)east * -${2} + (Vector3d)up * Math.Max(-60, Math.Min(120, (${3} - h) * 1.5)); v.IgnoreGForces(20); v.ChangeWorldVelocity(want - v.srf_velocity); fc.SetCamCoordsFromPosition((Vector3)v.CoM + (east + up * .28f).normalized * 45); await Wait.Frames(1); }
s = "speed " + v.srf_velocity.magnitude.ToString("0") + " height " + v.heightFromTerrain.ToString("0") + " covered " + Vector3d.Distance(QuaternionD.Inverse(b.bodyTransform.rotation) * (v.GetWorldPos3D() - b.position), s0).ToString("0") + " m " + ScienceUtil.GetExperimentBiome(b, v.latitude, v.longitude);
FlightDriver.SetPause(true); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1_a.png"); await Wait.RealSeconds(3); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1_b.png"); FlightDriver.SetPause(false); return s;
Y
timeout 100 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/ff.csx
