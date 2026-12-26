#!/usr/bin/env bash
# sheet.sh <out> <names...> : tiles shots two across
ROOT=$(cd "$(dirname "$0")/.." && pwd); cd "$ROOT"; tools/py/bin/python -I - "$@" <<'P'
import sys
from PIL import Image
n=sys.argv[2:]; W,H=960,540; s=Image.new('RGB',(W*2,H*((len(n)+1)//2)))
for i,x in enumerate(n): s.paste(Image.open(f'run/shots/{x}.png').convert('RGB').resize((W,H),Image.LANCZOS),((i%2)*W,(i//2)*H))
s.save(f'run/shots/{sys.argv[1]}.png')
P
