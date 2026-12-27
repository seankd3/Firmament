#!/usr/bin/env bash
# fps.sh <label> : true uncapped frame rate, no measuring stalls: frames counted over 2.5 seconds, sixteen times.
# Other programs can only slow a sample, so the figure to compare is the upper quartile (q3); the median shows how disturbed it was
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/fps.csx <<X
int vs = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; await Wait.RealSeconds(2); var r = new List<float>(); for (int i = 0; i < 16; i++) { int n = Time.frameCount; float t = Time.realtimeSinceStartup; await Wait.RealSeconds(2.5f); r.Add((Time.frameCount - n) / (Time.realtimeSinceStartup - t)); } r.Sort(); var c = FlightCamera.fetch.mainCamera; return "$1 q3 " + r[12].ToString("0.0") + " median " + r[8].ToString("0.0") + " low " + r[0].ToString("0.0") + " high " + r[15].ToString("0.0") + " | was vsync " + vs + " cap " + cap + " | " + c.pixelWidth + "x" + c.pixelHeight + " alt " + FlightGlobals.ActiveVessel.altitude.ToString("0") + " sun " + Vector3.Angle(FlightGlobals.upAxis, Planetarium.fetch.Sun.position - (Vector3d)c.transform.position).ToString("0");
X
( for i in 1 2 3 4 5 6 7 8; do nvidia-smi pmon -c 1 -s u 2>/dev/null | awk 'NR>2 && $NF !~ /KSP/ && $4+0>0 {s+=$4} END {print s+0}'; sleep 4; done | sort -n | awk '{a[NR]=$1} END {print "others on the graphics card, median % " a[int(NR/2)+1] " worst " a[NR]}' ) &
timeout 100 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/fps.csx
wait
