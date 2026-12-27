#!/usr/bin/env bash
# moretour.sh <label> : reentry, Jool and its moons, the Space Center, for whichever instance INST names
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; J=$ROOT/instances/${INST:-retooled}; timeout 40 scripts/ksph run --instance $J run/fixq.csx >/dev/null
SETTLE=3 scripts/world.sh ${p}_re Kerbin 42000 40 34 1.2 0.2 | cut -c1-110; scripts/pad.sh >/dev/null; SETTLE=3 scripts/world.sh ${p}_ren Kerbin 42000 130 34 1.2 0.2 | cut -c1-110
scripts/pad.sh >/dev/null; scripts/world.sh ${p}_Jool Jool 1500000 40 38 1 0.3 | cut -c1-90; scripts/down.sh ${p}_Jool 1.4
scripts/pad.sh >/dev/null; scripts/world.sh ${p}_Tylo Tylo 60000 60 38 1 0.3 | cut -c1-90; scripts/down.sh ${p}_Tylo 1.6
cat > run/kscx.csx <<Y
HighLogic.LoadScene(GameScenes.SPACECENTER); for (int i = 0; i < 90 && HighLogic.LoadedScene != GameScenes.SPACECENTER; i++) await Wait.RealSeconds(1); await Wait.RealSeconds(12); foreach (var d in UnityEngine.Object.FindObjectsOfType<PopupDialog>()) d.Dismiss(); var b = Planetarium.fetch.Home; double day = b.solarDayLength;
foreach (var (n, h) in new[] { ("kscday", 3.4), ("ksceve", 1.5) }) { for (int i = 0; i < 3; i++) { var s = (Planetarium.fetch.Sun.position - b.position).normalized; double f = h / 6 - (((-74.6 - b.GetLongitude(b.position + s * b.Radius)) / 360 + .5) % 1 + 1) % 1; f -= Math.Floor(f); if (f > .998) break; Planetarium.SetUniversalTime(Planetarium.GetUniversalTime() + f * day); await Wait.RealSeconds(1); } await Wait.RealSeconds(6); await Screenshot.Capture(@"Z:$ROOT/run/shots/${p}_" + n + ".png"); } return HighLogic.LoadedScene.ToString();
Y
timeout 150 scripts/ksph run --instance $J run/kscx.csx
