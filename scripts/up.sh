#!/usr/bin/env bash
# up.sh : boots the test game, starts a save, rolls a rocket out and loads Firmament
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/retooled
rm -f run/player.log; TURN_GPU=1 TURN_LIMIT=90m nohup turn ksp-gfx "cd $ROOT && scripts/launch.sh retooled ${W:-1920} ${H:-1080}" > run/launch.out 2>&1 &
until timeout 20 scripts/ksph run --instance $I -e 'HighLogic.LoadedScene.ToString()' 2>/dev/null | grep -q MAINMENU; do sleep 5; done
sed 's/@A0@/gfx/' scripts/snippets/StartSandbox.csx > run/s.csx; timeout 120 scripts/ksph run --instance $I run/s.csx
sed "s/@A0@/${CRAFT:-Kerbal X}/;s/@A1@/LaunchPad/" scripts/snippets/Launch.csx > run/l.csx; timeout 200 scripts/ksph run --instance $I run/l.csx
scripts/reload.sh; echo UP
