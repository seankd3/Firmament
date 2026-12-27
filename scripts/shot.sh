#!/usr/bin/env bash
# shot.sh <name> <ut> [distance heading pitch] : frames the vessel and saves run/shots/<name>.png
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/sh_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss();
GameEvents.onHideUI.Fire(); Planetarium.SetUniversalTime($2);
var fc = FlightCamera.fetch; fc.SetDistanceImmediate(${3:-38}f); fc.camHdg = ${4:-2.2}f; fc.camPitch = ${5:-0.12}f;
await Wait.RealSeconds(${WAIT:-3});
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png");
int n = Time.frameCount; float t = Time.realtimeSinceStartup; await Wait.RealSeconds(2);
return ((Time.frameCount - n) / (Time.realtimeSinceStartup - t)).ToString("0.0") + " fps";
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/sh_$1.csx
