#!/usr/bin/env bash
# menu.sh <name> : shot with the settings window open
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/menu.csx <<X
using System.Reflection;
var w = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().First(m => m.GetType().Name == "OptionsWindow"); var f = w.GetType().GetField("open", BindingFlags.NonPublic | BindingFlags.Instance); f.SetValue(w, true);
var o = w.GetType().Assembly.GetType("Firmament.Options").GetField("Now").GetValue(null); await Wait.RealSeconds(1); await Screenshot.Capture(@"Z:$ROOT/run/shots/$1.png"); f.SetValue(w, false);
o.GetType().GetMethod("Save").Invoke(o, null); return "quality " + o.GetType().GetField("Quality").GetValue(o) + " saved " + System.IO.File.Exists(KSPUtil.ApplicationRootPath + "GameData/Firmament/PluginData/options.cfg");
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/menu.csx
