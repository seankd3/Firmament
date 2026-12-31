#!/usr/bin/env bash
# woodrace.sh [rounds] : uncapped frame rate standing in Kerbin's woods, ours and the rivals taking turns
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
for r in $(seq "${1:-3}"); do for s in ${SETS:-retooled classic}; do export INST=$s INSTALLED=1 NEED_VIDEO=${NEED_VIDEO:-1300}; J=$ROOT/instances/$s
  t=0; up=no; while [ $up = no ]; do # nothing is measured until the game is really up
    until awk -v m="${CALM:-9}" '{exit !($1 < m && $2 < m + 2)}' /proc/loadavg && [ "$(nvidia-smi --query-gpu=memory.free --format=csv,noheader,nounits)" -ge "$NEED_VIDEO" ]; do sleep 20; t=$((t + 20)); [ $t -ge ${PATIENCE:-3600} ] && { echo "GAVE UP: the machine stayed busy"; exit 1; }; done
    rm -f run/up.out; timeout 5400 scripts/up.sh > run/up.out 2>&1; grep -q '^UP' run/up.out && up=yes || { echo "did not start: $(tail -1 run/up.out)"; t=$((t + 300)); sleep 60; }; done
  echo "== round $r $s: $(tail -1 run/up.out)"
  timeout 40 scripts/ksph run --instance $J run/fixq.csx; IFS=, read -ra SPOTS <<< "${SPOTS_LIST:-hills 5 -78,highland 32 -70}"; for c in "${SPOTS[@]}"; do set -- $c; scripts/pad.sh >/dev/null; timeout 30 scripts/ksph run --instance $J run/clean.csx >/dev/null; scripts/ground.sh $s${r}_$1 Kerbin $2 $3 14 3.8 45 1.2 .12 | cut -c1-70; for try in 1 2 3 4 5 6; do n=0; until awk -v m="${CALM:-9}" '{exit !($1 < m)}' /proc/loadavg || [ $n -ge 60 ]; do sleep 10; n=$((n + 1)); done; b=$(cut -d' ' -f1 /proc/loadavg); out=$(scripts/fps.sh $s${r}_$1); e=$(cut -d' ' -f1 /proc/loadavg); ok=$(awk -v b=$b -v e=$e -v m="${CALM:-9}" 'BEGIN {print (b < m + 2 && e < m + 4) ? "calm" : "BUSY"}'); echo "$out"; echo "$ok $s${r}_$1 try $try load $b to $e"; [ $ok = calm ] && break; done; done; echo "load $(cut -d' ' -f1 /proc/loadavg)"
  timeout 20 scripts/ksph quit --instance $J | tail -1; sleep 15; done; done; echo DONE
