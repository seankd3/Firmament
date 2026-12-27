#!/usr/bin/env bash
# down.sh <name> <tilt> [distance] : same orbit, camera swung overhead; tilt 0 looks straight down, 1 is 45 degrees off
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/dn.csx <<Y
var fc = FlightCamera.fetch; var v = FlightGlobals.ActiveVessel; for (int i = 0; i < 90; i++) { var up = (Vector3)FlightGlobals.upAxis; fc.SetCamCoordsFromPosition((Vector3)v.CoM + (up + Vector3.up * $2f).normalized * ${3:-60}f); await Wait.Frames(1); }
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); return "$1 down " + Vector3.Dot(fc.mainCamera.transform.forward, -(Vector3)FlightGlobals.upAxis).ToString("0.00");
Y
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/dn.csx
