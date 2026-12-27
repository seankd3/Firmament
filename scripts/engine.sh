#!/usr/bin/env bash
# engine.sh <name> <distance> : holds the rocket still with engines lit and looks at the nozzles
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/en.csx <<X
GameEvents.onHideUI.Fire(); CheatOptions.InfinitePropellant = CheatOptions.IgnoreMaxTemperature = CheatOptions.NoCrashDamage = CheatOptions.UnbreakableJoints = true; var v = FlightGlobals.ActiveVessel; FlightInputHandler.state.mainThrottle = 1; foreach (var p in v.parts.ToArray()) if (p.inverseStage >= v.parts.Max(q => q.inverseStage)) foreach (var e in p.Modules.OfType<ModuleEngines>()) e.Activate();
await Wait.RealSeconds(2.5); var fc = FlightCamera.fetch; fc.setMode(FlightCamera.Modes.FREE); fc.SetDistanceImmediate(${2}f); fc.camHdg = 2.2f; fc.camPitch = -.02f; FlightCamera.SetTarget(v.parts.First(p => p.Modules.OfType<ModuleEngines>().Any(e => e.finalThrust > 0))); fc.SetDistanceImmediate(${2}f); await Wait.RealSeconds(2);
await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); return v.parts.SelectMany(p => p.Modules.OfType<ModuleEngines>()).Count(e => e.finalThrust > 0) + " lit, alt " + v.altitude.ToString("0");
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/en.csx
