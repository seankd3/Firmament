#!/usr/bin/env bash
# race.sh <label> : the same views and frame counts for whichever instance INST names
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/${INST:-retooled}
timeout 40 scripts/ksph run --instance $I run/fixq.csx
WAIT=2 scripts/view.sh $1_pad 3.6 pad 0 0 45 2.2 0.05; for i in 1 2 3 4 5; do echo "load $(cut -d' ' -f1 /proc/loadavg) video free $(nvidia-smi --query-gpu=memory.free --format=csv,noheader)"; scripts/frame.sh $1_pad; done
scripts/world.sh $1_orbit Kerbin 100000 40 38 2.2 0.4; for i in 1 2 3; do scripts/frame.sh $1_orbit; done; echo "load $(cut -d' ' -f1 /proc/loadavg)"
