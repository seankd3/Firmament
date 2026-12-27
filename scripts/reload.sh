#!/usr/bin/env bash
# Rebuilds the plugin and shaders and swaps them into the running game.
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd); INST=$ROOT/instances/${INST:-retooled}; N=Firmament_$(date +%s); cd "$ROOT"
[ "${1:-}" = cs ] || tools/py/bin/python -I tools/build_shaders.py
dotnet build src/Firmament.csproj -c Release -v q -nologo -p:AssemblyName=$N -o run/hot 2>&1 | grep -E 'error|Elapsed' | sort -u | head -20 || true
[ -f run/hot/$N.dll ]
mkdir -p "$INST/GameData/Firmament/Shaders"
cat > run/reload.csx <<X
foreach (var a in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("Firmament"))) a.GetType("Firmament.Loader")?.GetMethod("Shutdown")?.Invoke(null, null);
System.IO.File.Copy(@"Z:$ROOT/GameData/Firmament/Shaders/firmament.bundle", KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament.bundle", true);
System.IO.File.Copy(@"Z:$ROOT/GameData/Firmament/Shaders/firmament-raster.bundle", KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament-raster.bundle", true);
var asm = System.Reflection.Assembly.Load(System.IO.File.ReadAllBytes(@"Z:$ROOT/run/hot/$N.dll"));
asm.GetType("Firmament.Loader").GetMethod("Boot").Invoke(null, null);
return asm.GetName().Name;
X
timeout 60 scripts/ksph run --instance "$INST" run/reload.csx
