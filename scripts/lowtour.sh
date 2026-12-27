#!/usr/bin/env bash
# lowtour.sh <label> : ground level views on four worlds for whichever instance INST names
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; timeout 40 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fixq.csx >/dev/null
g(){ scripts/pad.sh >/dev/null; scripts/ground.sh "$@" 2>&1 | head -1 | cut -c1-110; }
g ${p}_g_shore Kerbin -0.3 -74.35 12 3.9 45 1.2 0.06; g ${p}_g_hills Kerbin 5 -78 14 4.4 45 2.0 0.04; g ${p}_g_duna Duna 5 20 14 4.2 45 1.2 0.05; g ${p}_g_mun Mun 3 25 14 4.2 45 1.2 0.05; g ${p}_g_eve Eve 2 40 14 3.6 45 1.2 0.05
