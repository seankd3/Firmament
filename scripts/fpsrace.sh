#!/usr/bin/env bash
# fpsrace.sh <label> : uncapped frame rate on the pad, with engines lit up close, and in orbit, with a picture of each
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; L(){ echo "load $(cut -d' ' -f1 /proc/loadavg)"; }; timeout 40 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fixq.csx; L
WAIT=3 scripts/view.sh $1_pad 3.6 pad 0 0 45 2.2 0.05 >/dev/null; scripts/fps.sh $1_pad; L
scripts/engine.sh $1_fire 14; sleep 6; scripts/fps.sh $1_fire; L
for k in 1 2 3 4; do scripts/pad.sh >/dev/null; q=$(scripts/world.sh $1_orb Kerbin 100000 -30 38 1 0.3 2>&1 | head -1); echo "$q" | grep -q ' alt [0-9]' && break; done; echo "$q" | cut -c1-90; scripts/down.sh $1_orb 1; scripts/fps.sh $1_orb; L
scripts/pad.sh >/dev/null; SETTLE=3 scripts/world.sh $1_entry Kerbin 45000 40 34 1.2 0.2 | cut -c1-90; scripts/fps.sh $1_entry; L
scripts/down.sh $1_entrydn 1.2 40; scripts/fps.sh $1_entrydn; L
