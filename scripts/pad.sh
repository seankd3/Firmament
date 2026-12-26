#!/usr/bin/env bash
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; { echo 'FlightDriver.SetPause(false); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss();'; sed "s/@A0@/${1:-Kerbal X}/;s/@A1@/${2:-LaunchPad}/" scripts/snippets/Launch.csx; } > run/l.csx; timeout 200 scripts/ksph run --instance $ROOT/instances/retooled run/l.csx
