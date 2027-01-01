#!/usr/bin/env bash
# looks.sh <label> : the same set of views for any mod set, for side by side pictures. INST picks the game copy. The game must be up.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; J=$ROOT/instances/${INST:-retooled}; cp scripts/snippets/CloseWindows.csx run/clean.csx; sed "s/, .75f)/, ${QUALITY:-1}f)/" scripts/snippets/FixQuality.csx > run/fixq1.csx
timeout 40 scripts/ksph run --instance $J run/fixq1.csx >/dev/null 2>&1; scripts/pad.sh >/dev/null; timeout 30 scripts/ksph run --instance $J run/clean.csx >/dev/null
scripts/view.sh ${p}_pad 2 pad 0 0 40 1.2 -0.05 | cut -c1-60; scripts/view.sh ${p}_dusk 4.4 pad 0 0 40 4.2 -0.05 | cut -c1-60; scripts/view.sh ${p}_l 2.2 pad 0 0 40 1.2 .05 >/dev/null; scripts/engine.sh ${p}_fire 20 | cut -c1-60
for w in "Kerbin 100000 -30" "Mun 6000 72" "Vall 9000 60" "Laythe 90000 50" "Duna 90000 50" "Eve 150000 50"; do set -- $w; scripts/pad.sh >/dev/null; scripts/world.sh ${p}_$1 $1 $2 $3 38 1 .3 | cut -c1-80; scripts/down.sh ${p}_$1 1.8 60 >/dev/null; done
scripts/pad.sh >/dev/null; scripts/view.sh x 2 pad 0 0 40 1.2 -0.05 >/dev/null; scripts/pad.sh >/dev/null; SETTLE=2 WAIT=2 scripts/world.sh ${p}_re Kerbin 42000 -30 38 1 .3 | cut -c1-80; scripts/down.sh ${p}_re 1.6 45 >/dev/null
scripts/groundtour.sh $p | cut -c1-90
