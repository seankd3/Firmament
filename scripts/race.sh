#!/usr/bin/env bash
# race.sh <label> : the same views and frame counts for whichever instance INST names
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/${INST:-retooled}
timeout 40 scripts/ksph run --instance $I run/fixq.csx; echo "load $(cut -d' ' -f1 /proc/loadavg)"
WAIT=2 scripts/view.sh $1_pad 3.6 pad 0 0 45 2.2 0.05 >/dev/null; for i in 1 2 3; do scripts/frame.sh $1_pad; done; scripts/frame.sh $1_pad4k 3840 2160; scripts/frame.sh $1_pad4k 3840 2160; scripts/frame.sh $1_padb
scripts/world.sh $1_orbit Kerbin 100000 40 38 2.2 0.15; for i in 1 2 3; do scripts/frame.sh $1_orbit; done
nvidia-smi --query-gpu=memory.used --format=csv,noheader; echo "load $(cut -d' ' -f1 /proc/loadavg)"
