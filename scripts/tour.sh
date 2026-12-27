#!/usr/bin/env bash
# tour.sh <label> : the same dozen views for whichever instance INST names, for side by side comparison
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; timeout 40 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fixq.csx
WAIT=4 scripts/view.sh ${p}_dusk 1.45 pad 0 0 45 1.4 -0.06; WAIT=4 scripts/view.sh ${p}_dawn 1.25 pad 0 0 40 4.5 0.05; WAIT=4 scripts/view.sh ${p}_night 0.5 pad 0 0 45 2.2 0.05; WAIT=4 scripts/view.sh ${p}_close 3.2 pad 0 0 9 1.0 0.05
scripts/iva.sh ${p}_iva 2>&1 | tail -1
for b in Duna Eve Laythe Mun; do a=90000; [ $b = Eve ] && a=150000; [ $b = Mun ] && a=40000; scripts/pad.sh >/dev/null; scripts/world.sh ${p}_$b $b $a 60 38 1 0.3; scripts/down.sh ${p}_$b 1.6; done
scripts/world.sh ${p}_term Kerbin 100000 95 38 1 0.3; scripts/down.sh ${p}_term 1.6
