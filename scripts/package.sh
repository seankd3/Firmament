#!/usr/bin/env bash
# package.sh : builds the player-ready GameData/Firmament folder and zip in dist/
set -euo pipefail; ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"
tools/py/bin/python -I tools/build_shaders.py; dotnet build src/Firmament.csproj -c Release -v q -nologo -o run/build | grep -E ' error ' && exit 1
rm -rf dist/GameData; mkdir -p dist/GameData/Firmament/{Plugins,Shaders}; cp run/build/Firmament.dll dist/GameData/Firmament/Plugins/; cp GameData/Firmament/Shaders/*.bundle dist/GameData/Firmament/Shaders/; cp LICENSE README.md dist/GameData/Firmament/
(cd dist && python3 -m zipfile -c Firmament-0.9.51.zip GameData/); ls -la dist
