#!/usr/bin/env bash
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; timeout 40 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fixq.csx; echo "load $(cut -d' ' -f1 /proc/loadavg)"
WAIT=3 scripts/view.sh $1_pad 3.6 pad 0 0 45 2.2 0.05 >/dev/null; scripts/fps.sh $1_pad; scripts/fps.sh $1_pad
for k in 1 2 3 4; do scripts/pad.sh >/dev/null; q=$(scripts/world.sh $1_orb Kerbin 100000 40 38 2.2 0.4 2>&1 | head -1); echo "$q" | grep -q ' alt [0-9]' && break; done; echo "$q" | cut -c1-90; scripts/fps.sh $1_orb; echo "load $(cut -d' ' -f1 /proc/loadavg)"
