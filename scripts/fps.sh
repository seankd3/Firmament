#!/usr/bin/env bash
# fps.sh <label> : true uncapped frame rate, no measuring stalls: frames counted over 5 seconds, three times
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/fps.csx <<X
int vs = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; await Wait.RealSeconds(2); var r = new List<string>(); for (int i = 0; i < 3; i++) { int n = Time.frameCount; float t = Time.realtimeSinceStartup; await Wait.RealSeconds(5); r.Add(((Time.frameCount - n) / (Time.realtimeSinceStartup - t)).ToString("0.0")); } var c = FlightCamera.fetch.mainCamera; return "$1 fps " + string.Join(" ", r) + " | was vsync " + vs + " cap " + cap + " | " + c.pixelWidth + "x" + c.pixelHeight + " alt " + FlightGlobals.ActiveVessel.altitude.ToString("0") + " sun " + Vector3.Angle(FlightGlobals.upAxis, Planetarium.fetch.Sun.position - (Vector3d)c.transform.position).ToString("0");
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fps.csx
