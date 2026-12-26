#!/usr/bin/env bash
# Boots a test instance under Proton on a hidden display. Usage: launch.sh <instance> [width height]
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd); INST=$ROOT/instances/$1; W=${2:-1920}; H=${3:-1080}
STEAM=$HOME/.local/share/Steam
export KSPGFX_RUN=$ROOT/run; mkdir -p "$ROOT/run/compat" "$INST/.harness"; rm -f "$ROOT/run/display"
WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 env -u WAYLAND_DISPLAY -u DISPLAY sway --unsupported-gpu -c "$ROOT/scripts/headless.conf" >"$ROOT/run/sway.log" 2>&1 &
SWAY=$!; trap 'kill $SWAY 2>/dev/null || true' EXIT
for _ in $(seq 50); do [ -s "$ROOT/run/display" ] && break; sleep 0.2; done
export DISPLAY=$(cat "$ROOT/run/display"); unset WAYLAND_DISPLAY
PORT=${KSPGFX_PORT:-47811}; TOKEN=$(od -An -N16 -tx1 /dev/urandom | tr -d ' \n')
(umask 077; printf '{"pid":%d,"port":%d,"token":"%s","instance":"%s","playerLog":"%s","startedUtc":"%s"}\n' "$$" "$PORT" "$TOKEN" "$INST" "$ROOT/run/player.log" "$(date -u +%FT%TZ)" > "$INST/.harness/session.json")
cd "$INST"
export STEAM_COMPAT_CLIENT_INSTALL_PATH=$STEAM STEAM_COMPAT_DATA_PATH=$ROOT/run/compat SteamAppId=0 PROTON_ENABLE_NVAPI=1 DXVK_LOG_LEVEL=info DXVK_LOG_PATH=$ROOT/run
"$STEAM/steamapps/common/SteamLinuxRuntime_4/run" --filesystem="$ROOT" -- "$STEAM/steamapps/common/Proton - Experimental/proton" run "$INST/KSP_x64.exe" \
  -screen-fullscreen 0 -screen-width "$W" -screen-height "$H" -popupwindow -ksp-harness-port "$PORT" -ksp-harness-token "$TOKEN" -logFile "Z:$ROOT/run/player.log" ${KSPGFX_ARGS:-}
