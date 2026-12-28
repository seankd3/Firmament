#!/usr/bin/env python3
"""Compiles shaders/*.compute with d3dcompiler (under Wine) and packs them into a Unity asset bundle, no Unity editor
needed. Kernels are declared Unity style: `#pragma kernel Name`. Each file becomes one ComputeShader asset."""
import copy, hashlib, os, re, struct, subprocess, sys, tempfile, zlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import UnityPy
sys.path.insert(0, str(Path(__file__).resolve().parent))
import raster

ROOT = Path(__file__).resolve().parent.parent
SRC, OUT = ROOT / "shaders", ROOT / "GameData/Firmament/Shaders/firmament.bundle"
TEMPLATE = ROOT / "tools/template.bundle"
ENV = dict(os.environ, WINEPREFIX=str(ROOT / "run/wine"), WINEDEBUG="-all", WINEDLLOVERRIDES="d3dcompiler_47=n;mscoree,mshtml=")
DIM = {4: 2, 5: 5, 8: 3, 9: 4}
SAMPLERS = {"sampler_LinearClamp": 85, "sampler_LinearRepeat": 1, "sampler_PointClamp": 84}


def inline(path, seen=None):
    seen = set() if seen is None else seen
    out = []
    for line in path.read_text().splitlines():
        m = re.match(r'\s*#include\s+"([^"]+)"', line)
        if m:
            p = path.parent / m[1]
            if p not in seen:
                seen.add(p)
                out += inline(p, seen)
        else:
            out.append(line)
    return out


def cstr(b, o):
    return b[o:b.index(b"\0", o)].decode()


def reflect(dx):
    n = struct.unpack_from("<I", dx, 28)[0]
    chunks = {dx[o:o + 4]: dx[o + 8:o + 8 + struct.unpack_from("<I", dx, o + 4)[0]] for o in struct.unpack_from(f"<{n}I", dx, 32)}
    r = chunks[b"RDEF"]
    ncb, ocb, nres, ores = struct.unpack_from("<4I", r, 0)
    ent = lambda name, bind, dim=-1: dict(name=name, generatedName="", bindPoint=bind, samplerBindPoint=-1, texDimension=dim)
    k = dict(cbs=[], textures=[], builtinSamplers=[], inBuffers=[], outBuffers=[])
    own = {}
    for i in range(nres):
        nm, typ, _, dim, _, bind, _, _ = struct.unpack_from("<8I", r, ores + 32 * i)
        nm = cstr(r, nm)
        if typ == 0: k["cbs"].append(ent(nm, bind))
        elif typ == 2: k["textures"].append(ent(nm, bind, DIM.get(dim, 2)))
        elif typ == 3:
            if nm not in SAMPLERS and nm.startswith("sampler_"): own[nm[7:]] = bind; continue  # a texture's own sampler
            if nm not in SAMPLERS: sys.exit(f"unknown sampler {nm}")
            k["builtinSamplers"].append(dict(sampler=SAMPLERS[nm], bindPoint=bind))
        elif typ in (5, 7): k["inBuffers"].append(ent(nm, bind))
        else: k["outBuffers"].append(ent(nm, bind, DIM.get(dim, 2) if typ == 4 else -1))
    for t in k["textures"]: t["samplerBindPoint"] = own.pop(t["name"], -1)
    if own: sys.exit(f"unknown sampler for {own}")
    cbs = {}
    for i in range(ncb):
        nm, nv, ov, size, _, ctype = struct.unpack_from("<6I", r, ocb + 24 * i)
        if ctype != 0: continue
        params = []
        for j in range(nv):
            vn, start, _, flags, ot = struct.unpack_from("<5I", r, ov + 40 * j)
            _, vt, rows, cols, elems = struct.unpack_from("<5H", r, ot)
            params.append(dict(name=cstr(r, vn), type={3: 0, 2: 1, 19: 5}[vt], offset=start, arraySize=elems, rowCount=rows, colCount=cols))
        cbs[cstr(r, nm)] = dict(name=cstr(r, nm), byteSize=size, params=params)
    return k, cbs


def compile_kernel(job):
    name, kernel, text, tmp, *prof = job; prof = prof[0] if prof else "cs_5_0"
    # Unchanged kernels come from a cache keyed by their full source.
    hit = ROOT / "run/shcache" / hashlib.sha256(((prof + "\n" if prof[:2] != "cs" else "") + kernel + "\n" + text).encode()).hexdigest()
    if hit.exists(): return job, hit.read_bytes(), ""
    src, out = Path(tmp) / f"{name}.{kernel}.hlsl", Path(tmp) / f"{name}.{kernel}.dxbc"
    src.write_text(text)
    p = subprocess.run(["wine", str(ROOT / "tools/hlslc/hlslc.exe"), f"Z:{src}", kernel, prof, f"Z:{out}"], env=ENV, capture_output=True, text=True, errors="replace")
    msg = "\n".join(l for l in p.stderr.splitlines() if "error" in l and "MESA" not in l or (p.returncode and "hlsl" in l))
    if p.returncode or not out.exists(): return job, None, msg or p.stderr
    hit.parent.mkdir(parents=True, exist_ok=True); part = hit.with_suffix(".part"); part.write_bytes(out.read_bytes()); part.replace(hit)
    return job, out.read_bytes(), msg


def main():
    # A // comment in the middle of a line silently swallows the code after it.
    for f in sorted(SRC.glob("*.*")):
        for n, l in enumerate(f.read_text().split("\n"), 1):
            c = l.partition("//")[2]
            if not l.lstrip().startswith("//") and c.rstrip().endswith((";", "}")) or not l.lstrip().startswith("//") and re.search(r";\s*(float|int|uint|if|for|return|[a-z]\w* ?[-+*]?=)[^a-z].*;", c): sys.exit(f"{f.name}:{n}: code after a // comment: {c[:90]}")
    jobs, tmp = [], tempfile.mkdtemp()
    for f in sorted(SRC.glob("*.compute")):
        lines = inline(f)
        kernels = [m[1] for l in lines if (m := re.match(r"\s*#pragma kernel (\w+)", l))]
        text = "\n".join(l for l in lines if not l.strip().startswith("#pragma kernel"))
        jobs += [(f.stem, k, text, tmp) for k in kernels]
    raster_files = {f.name.split(".")[0]: "\n".join(inline(f)) for f in sorted(SRC.glob("*.shader.hlsl"))}
    for stem, text in raster_files.items():
        for key, prof in (("vs", "vs_5_0"), ("ps", "ps_5_0")):
            jobs += [(stem, e, text, tmp, prof) for e in sorted({a[key] for _, a in raster.passes(text)[1]})]
    with ThreadPoolExecutor(3) as ex: results = list(ex.map(compile_kernel, jobs))
    bad = [(j[0], j[1], m) for j, d, m in results if d is None]
    for b in bad: print("FAIL", *b[:2], "\n", b[2][:1500])
    if bad: raise SystemExit(1)
    if bad: sys.exit(1)
    stage = {(j[0], j[1]): d for j, d, _ in results if len(j) > 4}
    results = [r for r in results if len(r[0]) == 4]
    if stage: raster.pack(raster_files, stage, reflect, ROOT / "tools/template-raster.bundle", OUT.with_name("firmament-raster.bundle"))
    shaders = {}
    for (name, kernel, text, _), dx, _ in results:
        v = shaders.setdefault(name, dict(kernels=[], cbs={}))
        k, cbs = reflect(dx)
        tg = re.search(r"\[numthreads\((\d+),\s*(\d+),\s*(\d+)\)\]\s*void\s+" + kernel + r"\b", text)
        v["kernels"].append(dict(name=kernel, **k, code=list(dx), threadGroupSize=[int(x) for x in tg.groups()]))
        # One source means one $Globals layout, so kernels of a file agree on every offset.
        for n, cb in cbs.items():
            if v["cbs"].setdefault(n, cb)["byteSize"] != cb["byteSize"]: sys.exit(f"{name}: {n} layouts differ")
    env = UnityPy.load(str(TEMPLATE))
    sf = next(o.assets_file for o in env.objects)
    proto = next(o for o in env.objects if o.type.name == "ComputeShader")
    ab = next(o for o in env.objects if o.type.name == "AssetBundle")
    abt = ab.read_typetree()
    for pid in [p for p in sf.objects if p != ab.path_id]: del sf.objects[pid]
    abt.update(m_PreloadTable=[], m_Container=[], m_Name="firmament", m_AssetBundleName="firmament")
    for i, (name, v) in enumerate(shaders.items()):
        o = copy.copy(proto); o.path_id = 1000 + i; sf.objects[o.path_id] = o
        o.save_typetree(dict(m_Name=name, variants=[dict(targetRenderer=2, targetLevel=0, kernels=v["kernels"], constantBuffers=list(v["cbs"].values()), resourcesResolved=True)]))
        ref = dict(m_FileID=0, m_PathID=o.path_id)
        abt["m_PreloadTable"].append(ref)
        abt["m_Container"].append((f"assets/firmament/{name.lower()}.compute", dict(preloadIndex=i, preloadSize=1, asset=ref)))
    ab.save_typetree(abt)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_bytes(env.file.save(packer="lz4"))
    print(f"{OUT.name}: {len(shaders)} shaders, {len(results)} kernels, {OUT.stat().st_size // 1024} KB")


main()
