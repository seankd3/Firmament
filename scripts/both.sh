#!/usr/bin/env bash
# both.sh [rounds] : uncapped frame rate of our set and the rival set, taking turns, one game at a time
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
for r in $(seq "${1:-2}"); do for s in ${SETS:-retooled classic}; do export INST=$s INSTALLED=1 NEED_VIDEO=${NEED_VIDEO:-1300}
  # A crowded processor hides any difference, so hold each game back until the machine has room (CALM=99 to skip).
  t=0; until awk -v m="${CALM:-7}" '{exit !($1 < m && $2 < m + 2)}' /proc/loadavg; do sleep 20; t=$((t + 20)); [ $t -ge ${PATIENCE:-5400} ] && { echo "GAVE UP: load stayed high"; exit 1; }; done; echo "waited ${t}s for a calm machine"
  rm -f run/up.out
  timeout 5400 scripts/up.sh > run/up.out 2>&1 & U=$!; until grep -qE '^UP|GONE' run/up.out 2>/dev/null; do kill -0 $U 2>/dev/null || break; sleep 5; done
  echo "== round $r $s: $(tail -1 run/up.out)"; scripts/fpsrace.sh "$s$r"; nvidia-smi --query-gpu=memory.free --format=csv,noheader
  timeout 20 scripts/ksph quit --instance "$ROOT/instances/$s" | tail -1; sleep 15; done; done; echo DONE
