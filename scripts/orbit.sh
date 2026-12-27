#!/usr/bin/env bash
# orbit.sh <altitude-metres> : puts the vessel in a circular orbit
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/orbit.csx <<X
var b = Planetarium.fetch.Home; var v = FlightGlobals.ActiveVessel; double r = b.Radius + $1;
if (v.situation == Vessel.Situations.PRELAUNCH || v.LandedOrSplashed) { v.Landed = false; v.Splashed = false; }
v.GoOnRails(); FlightGlobals.fetch.SetShipOrbit(b.flightGlobalsIndex, 0, r, 8, 0, ${2:-0}, 0, 0);
await Wait.RealSeconds(5); return v.altitude + " " + v.situation;
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/orbit.csx
