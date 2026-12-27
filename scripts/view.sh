#!/usr/bin/env bash
# view.sh <name> <local-hour 0-6> <lat> <lon> <altitude> [distance heading pitch] : moves the vessel and saves a shot.
# lat "pad" leaves the vessel where it is.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/v_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); CheatOptions.IgnoreMaxTemperature = true;
var b = FlightGlobals.currentMainBody; string lat = "$3"; double lon = $4;
double want = $2 * 3600, day = b.solarDayLength; var v = FlightGlobals.ActiveVessel;
Func<double> hour = () => { var s = (Planetarium.fetch.Sun.position - b.position).normalized; double sl = b.GetLongitude(b.position + s * b.Radius); double l = lat == "pad" ? v.longitude : lon; return ((l - sl) / 360 + .5) % 1; };
for (int i = 0; i < 3; i++) { double f = $2 / 6.0 - hour(); f -= Math.Floor(f); if (f > .999) break; Planetarium.SetUniversalTime(Planetarium.GetUniversalTime() + f * day); await Wait.RealSeconds(.7); }
CheatOptions.UnbreakableJoints = CheatOptions.NoCrashDamage = true;
if (lat != "pad") { OrbitPhysicsManager.HoldVesselUnpack(9999); v.GoOnRails(); v.Landed = false; double la = double.Parse(lat) * Math.PI / 180, r = b.Radius + $5; FlightGlobals.fetch.SetShipOrbit(b.flightGlobalsIndex, 0, r, 0, 0, 0, 0, Planetarium.GetUniversalTime()); await Wait.Frames(5);
  // Slide along the equatorial orbit until the vessel is over the wanted longitude.
  double cur = b.GetLongitude(v.GetWorldPos3D()); v.orbit.LAN = (v.orbit.LAN + lon - cur + 720) % 360; v.orbit.Init(); v.orbit.UpdateFromUT(Planetarium.GetUniversalTime()); v.orbitDriver.updateFromParameters(); await Wait.RealSeconds(${SETTLE:-2}); }
var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.FREE); fc.SetDistanceImmediate(${6:-38}f); fc.camHdg = ${7:-2.2}f; fc.camPitch = ${8:-0.12}f;
await Wait.RealSeconds(${WAIT:-2.5});
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png");
int n = Time.frameCount; float t = Time.realtimeSinceStartup; await Wait.RealSeconds(1);
return "$1 hour " + (hour() * 6).ToString("0.00") + " alt " + v.altitude.ToString("0") + " " + ((Time.frameCount - n) / (Time.realtimeSinceStartup - t)).ToString("0.0") + " fps";
X
timeout 90 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/v_$1.csx
