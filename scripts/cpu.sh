#!/usr/bin/env bash
# cpu.sh : processor milliseconds spent in Firmament's own per-frame code
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/cpu.csx <<'X'
using System.Reflection;
var F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance; var res = new List<string>(); var sw = new System.Diagnostics.Stopwatch();
foreach (var m in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().Where(x => x.GetType().Namespace == "Firmament")) foreach (var n in new[] { "Update", "LateUpdate", "OnPreCull", "OnPostRender" }) { var f = m.GetType().GetMethod(n, F); if (f == null) continue; var t = new List<double>(); for (int i = 0; i < 15; i++) { sw.Restart(); f.Invoke(m, null); t.Add(sw.Elapsed.TotalMilliseconds); } t.Sort(); res.Add(m.GetType().Name + "." + n + " " + t[7].ToString("0.000")); }
return string.Join(", ", res);
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/cpu.csx
