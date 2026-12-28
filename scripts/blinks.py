"""blinks.py <name>...: lists the spots in a glide that cannot be found again in the next frame, and crops the worst of each."""
import sys, glob, numpy as np
from PIL import Image
B = 12
def cost(p, q):
    best = np.full((45, 80), 1e9, np.float32)
    for dy in range(-8, 25):
        for dx in range(-22, 23): np.minimum(best, np.abs(p - np.roll(q, (dy, dx), (0, 1))).reshape(45, B, 80, B).mean((1, 3)), out=best)
    return best
rows = []
for n in sys.argv[1:]:
    fs = sorted(glob.glob(f'run/motion/{n}_*.png')); a = [np.asarray(Image.open(f).convert('L').resize((960, 540), Image.BOX), dtype=np.float32) for f in fs]; found = []
    for k in range(1, len(a) - 2, 2):
        c = cost(a[k], a[k + 1]); c[:1] = 0; c[-4:] = 0; c[:, :4] = 0; c[:, -4:] = 0
        found += [(float(c[y, x]), k, y, x) for y, x in zip(*np.where(c > 14))]
    found.sort(reverse=True); print(n, 'spots lost:', len(found), [(round(v), k, y, x) for v, k, y, x in found[:6]])
    for v, k, y, x in found[:2]:
        cx, cy = x * 24 + 12, y * 24 + 12; l, t = min(max(0, cx - 160), 1600), min(max(0, cy - 110), 860)
        rows.append(np.hstack([np.asarray(Image.open(fs[j]).convert('RGB').crop((l, t, l + 320, t + 220))) for j in range(k - 1, k + 3)]))
if rows: Image.fromarray(np.vstack(rows)).save('/tmp/m.png')
