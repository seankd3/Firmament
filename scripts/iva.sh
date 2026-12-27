#!/usr/bin/env bash
# iva.sh <name> : shot from the cockpit
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/iva.csx <<X
CameraManager.Instance.SetCameraIVA(); await Wait.RealSeconds(4); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png");
var r = CameraManager.Instance.currentCameraMode + " cams " + string.Join(",", Camera.allCameras.Select(c => c.name + (c.GetComponents<MonoBehaviour>().Any(m => m.GetType().Name == "ImagePass") ? "*" : "")));
CameraManager.Instance.SetCameraFlight(); await Wait.RealSeconds(1); return r;
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/iva.csx
