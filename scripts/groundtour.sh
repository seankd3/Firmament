#!/usr/bin/env bash
# groundtour.sh <label> : standing on six worlds, camera placed by direction so every mod set gives the same framing
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; J=$ROOT/instances/${INST:-retooled}
S(){ scripts/pad.sh >/dev/null; timeout 30 scripts/ksph run --instance $J run/clean.csx >/dev/null; scripts/ground.sh x $2 $3 $4 14 $5 45 1.2 0.05 2>&1 | head -1 | cut -c1-90; cat > run/gt.csx <<Y
var fc = FlightCamera.fetch; var v = FlightGlobals.ActiveVessel; foreach (var (n, d, e, a) in new[] { ("a", 30f, .16f, 20f), ("b", 9f, .1f, 200f) }) { for (int i = 0; i < 90; i++) { var up = (Vector3)FlightGlobals.upAxis; var side = Quaternion.AngleAxis(a, up) * Vector3.Cross(up, Vector3.up).normalized; fc.SetCamCoordsFromPosition((Vector3)v.CoM + (up * e + side).normalized * d); await Wait.Frames(1); } await Wait.RealSeconds(3); await Screenshot.Capture(@"Z:$ROOT/run/shots/${p}_gt_$1" + n + ".png"); } return "$1 " + v.situation;
Y
timeout 60 scripts/ksph run --instance $J run/gt.csx; }
S hills Kerbin 5 -78 3.6; S shore Kerbin -0.3 -74.35 3.9; S duna Duna 5 20 4.2; S mun Mun 3 25 4.2; S minmus Minmus 20 40 4.0; S laythe Laythe 0 0 3.8
