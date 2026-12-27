#!/usr/bin/env bash
# aa.sh <Off|Fxaa|Smaa|Taa|Xess|Dlss|Fsr|Dlss45> <render-percent>
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
cat > run/aaset.csx <<X
using System.Reflection;
GameSettings.ANTI_ALIASING_MODE = (int)KSP.Retooled.Rendering.AntiAliasingMode.$1; GameSettings.SUPERSAMPLING = $2; typeof(GameSettings).Assembly.GetType("KSP.Retooled.Rendering.AntiAliasing").GetMethod("Apply", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[0], null).Invoke(null, null);
await Wait.RealSeconds(6); var c = FlightCamera.fetch.mainCamera; return "mode " + (KSP.Retooled.Rendering.AntiAliasingMode)GameSettings.ANTI_ALIASING_MODE + " camera draws " + c.pixelWidth + "x" + c.pixelHeight + " on " + Screen.width + "x" + Screen.height + " target " + (c.targetTexture ? c.targetTexture.name + " " + c.targetTexture.width : "screen");
X
timeout 60 scripts/ksph run --instance $ROOT/instances/${INST:-retooled} run/aaset.csx
