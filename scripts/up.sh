#!/usr/bin/env bash
# up.sh : boots the test game, starts a save, rolls a rocket out and loads Firmament
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/${INST:-retooled}
# Never compete with other work for memory: wait for room, and give it back if the machine runs short.
free_gb() { awk '/MemAvailable/ {print int($2/1048576)}' /proc/meminfo; }
free_video() { nvidia-smi --query-gpu=memory.free --format=csv,noheader,nounits; }
until [ "$(free_gb)" -ge "${NEED_GB:-20}" ] && [ "$(free_video)" -ge "${NEED_VIDEO:-3000}" ]; do sleep 15; done; echo "memory ok: $(free_gb) GB, video $(free_video) MB"
while turn | grep -q ' ksp-gfx '; do sleep 5; done # the last game may still be leaving the queue, which takes one of us at a time
rm -f run/player.log; TURN_GPU=1 TURN_LIMIT=90m nohup turn ksp-gfx "cd $ROOT && scripts/launch.sh ${INST:-retooled} ${W:-1920} ${H:-1080}" > run/launch.out 2>&1 &
( sleep 60; while sleep 2; do P=$(pgrep -f '^Z:.*ksp-graphics.*KSP_x64.exe'); [ -z "$P" ] && { [ -n "${SEEN:-}" ] && exit; continue; }; SEEN=1; if [ "$(free_gb)" -lt 10 ]; then echo "low memory: closing the test game" >> run/up.out; kill $P; exit; fi; done ) >/dev/null 2>&1 &
GUARD=$!
until timeout 20 scripts/ksph run --instance $I -e 'HighLogic.LoadedScene.ToString()' 2>/dev/null | grep -q MAINMENU; do sleep 5; if turn | grep -q ksp-gfx; then MISS=0; else MISS=$((${MISS:-0} + 1)); fi; [ "${MISS:-0}" -lt 6 ] || { echo "GONE: the game ended before the menu"; exit 1; }; done # the queue forgets a job for a moment as it starts
sed 's/@A0@/gfx/' scripts/snippets/StartSandbox.csx > run/s.csx; timeout 120 scripts/ksph run --instance $I run/s.csx
sed "s/@A0@/${CRAFT:-Kerbal X}/;s/@A1@/LaunchPad/" scripts/snippets/Launch.csx > run/l.csx; timeout 200 scripts/ksph run --instance $I run/l.csx
[ -n "${INSTALLED:-}" ] || scripts/reload.sh || { echo "GONE: the build failed, nothing new was loaded"; exit 1; }; echo UP # INSTALLED=1 tests the packaged mod instead of a hot load
