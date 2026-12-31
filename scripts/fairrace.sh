#!/usr/bin/env bash
# fairrace.sh : queues the ground race of ours, Parallax and the free rivals as its own service, so nothing but the race itself can end it.
# Needs 2.5 GB of free video memory and a quiet machine; waits up to PATIENCE seconds for both. Results: run/race50b.out. Stop: systemctl --user stop ksp-race
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; rm -f run/race50b.out
systemd-run --user --unit=ksp-race --collect -p WorkingDirectory="$ROOT" --setenv=PATH="$PATH" --setenv=HOME="$HOME" --setenv=SETS="${SETS:-parallax classic retooled}" --setenv=NEED_VIDEO=2500 --setenv=SPOTS_LIST="hills 5 -78,shore -0.3 -74.35,highland 32 -70" --setenv=CALM=12 --setenv=PATIENCE="${PATIENCE:-7200}" bash -c "scripts/woodrace.sh ${1:-2} > run/race50b.out 2>&1"
