#!/usr/bin/env bash
# up.sh : boots the test game, starts a save, rolls a rocket out and loads Firmament
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/${INST:-retooled}
# Never compete with other work for memory: wait for room, and give it back if the machine runs short.
free_gb() { awk '/MemAvailable/ {print int($2/1048576)}' /proc/meminfo; }
until [ "$(free_gb)" -ge "${NEED_GB:-14}" ]; do sleep 15; done; echo "memory ok: $(free_gb) GB"
rm -f run/player.log; TURN_GPU=1 TURN_LIMIT=90m nohup turn ksp-gfx "cd $ROOT && scripts/launch.sh ${INST:-retooled} ${W:-1920} ${H:-1080}" > run/launch.out 2>&1 &
( sleep 60; while sleep 5; do P=$(pgrep -f '^Z:.*ksp-graphics.*KSP_x64.exe'); [ -z "$P" ] && { [ -n "${SEEN:-}" ] && exit; continue; }; SEEN=1; if [ "$(free_gb)" -lt 5 ]; then echo "low memory: closing the test game" >> run/up.out; kill $P; exit; fi; done ) &
GUARD=$!
until timeout 20 scripts/ksph run --instance $I -e 'HighLogic.LoadedScene.ToString()' 2>/dev/null | grep -q MAINMENU; do sleep 5; done
sed 's/@A0@/gfx/' scripts/snippets/StartSandbox.csx > run/s.csx; timeout 120 scripts/ksph run --instance $I run/s.csx
sed "s/@A0@/${CRAFT:-Kerbal X}/;s/@A1@/LaunchPad/" scripts/snippets/Launch.csx > run/l.csx; timeout 200 scripts/ksph run --instance $I run/l.csx
[ -n "${INSTALLED:-}" ] || scripts/reload.sh; echo UP # INSTALLED=1 tests the packaged mod instead of a hot load
