#!/usr/bin/env bash
# night.sh : everything that needs a roomy machine, unattended. Results in run/night.txt
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; exec > run/night.txt 2>&1; q() { timeout 90 scripts/ksph quit "$ROOT/instances/$1"; sleep 8; }
boot() { INST=$1 INSTALLED=1 NEED_VIDEO=$2 timeout 5400 scripts/up.sh > run/up.out 2>&1; tail -3 run/up.out | cut -c1-200; grep -q '^UP' run/up.out; }
echo "== ours $(date +%T)"; export INST=retooled
if boot retooled 3000; then
  timeout 30 scripts/ksph run --instance "$ROOT/instances/retooled" run/fixq.csx; WAIT=3 scripts/view.sh n_pad 3.6 pad 0 0 45 2.2 0.05; scripts/motion.sh pad; scripts/motion.sh padpan 0.4
  scripts/world.sh n_orbit Kerbin 100000 40 38 2.2 0.15; scripts/motion.sh orbit; scripts/motion.sh orbitpan 0.4; scripts/pad.sh >/dev/null
  scripts/ground.sh n_forest Kerbin -0.3 -75.6 40 1.9 34 1.2 0.1; scripts/motion.sh forest; scripts/motion.sh forestpan 0.4; scripts/pad.sh >/dev/null; scripts/race.sh ours; q retooled
fi
echo "== classic $(date +%T)"; export INST=classic
if boot classic 5500; then
  WAIT=6 scripts/view.sh cl1 3.6 pad 0 0 45 2.2 0.05; scripts/race.sh classic; q classic
fi
tail -5 run/player.log | cut -c1-160; echo "== done $(date +%T)"
