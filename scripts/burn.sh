#!/usr/bin/env bash
# burn.sh <name> <hour> <throttle-seconds> <distance heading pitch> : lights the engines on the pad and shoots
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/b_$1.csx <<X
foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); GameEvents.onHideUI.Fire(); CheatOptions.IgnoreMaxTemperature = CheatOptions.UnbreakableJoints = CheatOptions.NoCrashDamage = true;
var v = FlightGlobals.ActiveVessel; v.ActionGroups.SetGroup(KSPActionGroup.SAS, true); FlightInputHandler.state.mainThrottle = 1;
if (v.currentStage >= v.parts.Max(p => p.inverseStage)) KSP.UI.Screens.StageManager.ActivateNextStage();
var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.FREE); fc.SetDistanceImmediate(${4:-60}f); fc.camHdg = ${5:-2.2}f; fc.camPitch = ${6:-0.05}f;
await Wait.GameSeconds($3); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png");
var on = v.parts.SelectMany(p => p.Modules.OfType<ModuleEngines>()).Where(e => e.finalThrust > 0).ToArray();
return on.Length + " engines, alt " + v.altitude.ToString("0") + ", stage " + v.currentStage + ", " + string.Join(",", v.parts.SelectMany(p => p.GetComponentsInChildren<Renderer>()).Where(r => r is ParticleSystemRenderer).Take(4).Select(r => r.name + ":" + r.forceRenderingOff));
X
timeout 90 scripts/ksph run --instance $ROOT/instances/retooled run/b_$1.csx
