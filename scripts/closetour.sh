#!/usr/bin/env bash
# closetour.sh <label> : cockpit from two angles, parts up close, night launch, Laythe and Eve's sea, for whichever instance INST names
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; p=$1; J=$ROOT/instances/${INST:-retooled}; timeout 40 scripts/ksph run --instance $J run/fixq.csx >/dev/null
WAIT=2 scripts/view.sh x 3.6 pad 0 0 45 2.2 0.05 >/dev/null; sed "s#shots/near\" + k++#shots/${p}_near\" + k++#" run/near.csx > run/near_.csx; timeout 60 scripts/ksph run --instance $J run/near_.csx
sed "s#shots/cab2#shots/${p}_cab#" run/look.csx > run/look_.csx; timeout 40 scripts/ksph run --instance $J run/look_.csx | cut -c1-10; timeout 30 scripts/ksph run --instance $J run/out.csx >/dev/null
scripts/pad.sh >/dev/null; WAIT=2 scripts/view.sh x 0.3 pad 0 0 45 2.2 0.05 >/dev/null; scripts/engine.sh ${p}_nx 14; sleep 5; sed "s#shots/n3#shots/${p}_nightfire#" run/sc3.csx > run/sc_.csx; timeout 30 scripts/ksph run --instance $J run/sc_.csx >/dev/null
scripts/pad.sh >/dev/null; scripts/world.sh ${p}_Laythe Laythe 90000 60 38 1 0.3; scripts/down.sh ${p}_Laythe 1.6
scripts/pad.sh >/dev/null; scripts/ground.sh ${p}_evesea Eve 2 40 14 3.6 45 1.2 0.3 | cut -c1-60; sed "s#shots/our_eveabove#shots/${p}_evesea#;s#shots/our_evebelow#shots/${p}_evedeep#" run/up1.csx > run/up_.csx; timeout 60 scripts/ksph run --instance $J run/up_.csx
