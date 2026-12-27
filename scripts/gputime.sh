#!/usr/bin/env bash
# gputime.sh <label> [width height] : graphics-card milliseconds per frame for the game alone, from the driver's
# per-program usage. Frames are capped low so neither the card nor the processor saturates.
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; I=$ROOT/instances/${INST:-retooled}; P=$(pgrep -f '^Z:.*ksp-graphics.*KSP_x64.exe' | head -1)
cat > run/gt0.csx <<X
if (${2:-1920} != Screen.width) { Screen.SetResolution(${2:-1920}, ${3:-1080}, false); await Wait.RealSeconds(4); } QualitySettings.vSyncCount = 0; Application.targetFrameRate = ${CAP:-10}; await Wait.RealSeconds(3); return Time.frameCount + " " + Time.realtimeSinceStartup;
X
echo 'return Time.frameCount + " " + Time.realtimeSinceStartup;' > run/gt1.csx
a=$(timeout 60 scripts/ksph run --instance $I run/gt0.csx | tr -d '"'); nvidia-smi pmon -s u -d 1 -c 25 > run/pmon.txt; b=$(timeout 60 scripts/ksph run --instance $I run/gt1.csx | tr -d '"')
python3 -I - "$1" "$P" "$a" "$b" "${2:-1920}x${3:-1080}" run/pmon.txt <<'Y'
import sys,statistics as s
_,label,pid,a,b,res,f=sys.argv; f0,t0=map(float,a.split()); f1,t1=map(float,b.split()); fps=(f1-f0)/(t1-t0); mine=[];other=[]; cur=None
rows={}; n=0
for l in open(f):
    if l.startswith('#'): continue
    c=l.split()
    if len(c)<4: continue
    v=0 if c[3]=='-' else float(c[3])
    if c[1]==pid: mine.append(v)
    else: other.append(v)
m=s.mean(mine) if mine else float('nan'); print(f"{label} {res}: {m*10/fps:.1f} ms of graphics time per frame ({m:.0f}% of the card at {fps:.1f} fps, {len(mine)} samples, others {sum(other)/max(1,len(mine)):.0f}%)")
Y
