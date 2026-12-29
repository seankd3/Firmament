#!/usr/bin/env bash
# woodrace.sh [rounds] : uncapped frame rate standing in Kerbin's woods, ours and the rivals taking turns
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
for r in $(seq "${1:-3}"); do for s in ${SETS:-retooled classic}; do export INST=$s INSTALLED=1 NEED_VIDEO=${NEED_VIDEO:-1300}; J=$ROOT/instances/$s
  t=0; until awk -v m="${CALM:-9}" '{exit !($1 < m && $2 < m + 2)}' /proc/loadavg; do sleep 20; t=$((t + 20)); [ $t -ge ${PATIENCE:-3600} ] && { echo "GAVE UP: load stayed high"; exit 1; }; done; rm -f run/up.out
  timeout 5400 scripts/up.sh > run/up.out 2>&1 & U=$!; until grep -qE '^UP|GONE' run/up.out 2>/dev/null; do kill -0 $U 2>/dev/null || break; sleep 5; done; echo "== round $r $s: $(tail -1 run/up.out)"
  timeout 40 scripts/ksph run --instance $J run/fixq.csx; IFS=, read -ra SPOTS <<< "${SPOTS_LIST:-hills 5 -78,highland 32 -70}"; for c in "${SPOTS[@]}"; do set -- $c; scripts/pad.sh >/dev/null; timeout 30 scripts/ksph run --instance $J run/clean.csx >/dev/null; scripts/ground.sh $s${r}_$1 Kerbin $2 $3 14 3.8 45 1.2 .12 | cut -c1-70; scripts/fps.sh $s${r}_$1; done; echo "load $(cut -d' ' -f1 /proc/loadavg)"
  timeout 20 scripts/ksph quit --instance $J | tail -1; sleep 15; done; done; echo DONE
