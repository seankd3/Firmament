"""Writes Unity Shader assets (Direct3D 11, 2019.4 layout) from HLSL. A `//@shader Name` line starts a file and each
`//@pass Name vs=.. ps=.. key=value` line adds a pass."""
import copy, re, struct
import UnityPy
from UnityPy.helpers import CompressionHelper

I = lambda *a: struct.pack(f"<{len(a)}i", *a)
def S(s): b = s.encode(); return I(len(b)) + b + b"\0" * (-len(b) % 4)
SAMPLER_NONE = -1


def passes(text):
    name = re.search(r"//@shader (\S+)", text)[1]
    out = []
    for m in re.finditer(r"//@pass (\w+) (.*)", text):
        out.append((m[1], dict(kv.split("=") for kv in m[2].split())))
    return name, out


def strip(dx, keep=(b"ISGN", b"OSGN", b"SHDR", b"SHEX", b"SFI0")):
    """Unity binds from its own tables, so reflection and debug chunks go. The hash is left as compiled over the rest."""
    return dx


def blob(kind, dx, k, cbs):
    code = bytes([1, len(k["textures"]) + len(k["inBuffers"]), len(k["cbs"]), len(k["builtinSamplers"]), 0, 0]) + dx
    o = I(201806140, kind, 0, 0, 0, 0) + I(0) + I(0) + I(len(code)) + code + b"\0" * (-len(code) % 4)
    o += I(0, 0) + I(1 + len(k["cbs"])) + I(0, 0, 0, 0)
    for c in k["cbs"]:
        cb = cbs[c["name"]]
        o += S(c["name"]) + I(cb["byteSize"]) + I(len(cb["params"]))
        for p in cb["params"]: o += S(p["name"]) + I(p["type"], p["rowCount"], p["colCount"], int(p["rowCount"] == 4), p["arraySize"], p["offset"])
        o += I(0)
    b = [S(c["name"]) + I(1, c["bindPoint"], 0) for c in k["cbs"]]
    b += [S(t["name"]) + I(0, t["bindPoint"], SAMPLER_NONE, t["texDimension"] * 2) for t in k["textures"]]
    b += [S(t["name"]) + I(2, t["bindPoint"], 0) for t in k["inBuffers"]]
    b += [S("") + I(4, s["sampler"], s["bindPoint"]) for s in k["builtinSamplers"]]
    return o + I(len(b)) + b"".join(b)


def program(proto, index, kind, k, cbs, ids):
    n = lambda s: ids.setdefault(s, len(ids))
    p = copy.deepcopy(proto)
    p.update(m_BlobIndex=index, m_GpuProgramType=kind, m_Channels=dict(m_Channels=[], m_SourceMap=0), m_TextureParams=[], m_BufferParams=[], m_ConstantBuffers=[], m_ConstantBufferBindings=[], m_Samplers=[], m_ShaderRequirements=33 if not k["inBuffers"] else 4095)
    for t in k["textures"]: p["m_TextureParams"].append(dict(m_NameIndex=n(t["name"]), m_Index=t["bindPoint"], m_SamplerIndex=SAMPLER_NONE, m_MultiSampled=False, m_Dim=t["texDimension"]))
    for t in k["inBuffers"]: p["m_BufferParams"].append(dict(m_NameIndex=n(t["name"]), m_Index=t["bindPoint"], m_ArraySize=0))
    for s in k["builtinSamplers"]: p["m_Samplers"].append(dict(sampler=s["sampler"], bindPoint=s["bindPoint"]))
    for c in k["cbs"]:
        cb = cbs[c["name"]]
        mats = [dict(m_NameIndex=n(q["name"]), m_Index=q["offset"], m_ArraySize=q["arraySize"], m_Type=q["type"], m_RowCount=4) for q in cb["params"] if q["rowCount"] == 4]
        vecs = [dict(m_NameIndex=n(q["name"]), m_Index=q["offset"], m_ArraySize=q["arraySize"], m_Type=q["type"], m_Dim=q["colCount"]) for q in cb["params"] if q["rowCount"] != 4]
        p["m_ConstantBuffers"].append(dict(m_NameIndex=n(c["name"]), m_MatrixParams=mats, m_VectorParams=vecs, m_StructParams=[], m_Size=cb["byteSize"]))
        p["m_ConstantBufferBindings"].append(dict(m_NameIndex=n(c["name"]), m_Index=c["bindPoint"]))
    return p


def state(proto, a, name):
    s = copy.deepcopy(proto); v = lambda key, x: s[key].update(val=float(x), name="<noninit>")
    s["m_Name"] = name
    v("zTest", a.get("ztest", 4)); v("zWrite", a.get("zwrite", 1)); v("culling", a.get("cull", 2))
    if "blend" in a:
        src, dst = a["blend"].split(",")
        s["rtBlend0"]["srcBlend"]["val"] = float(src); s["rtBlend0"]["destBlend"]["val"] = float(dst)
    if "stencil" in a:
        v("stencilRef", a["stencil"]); v("stencilReadMask", a.get("read", 255)); v("stencilWriteMask", a.get("write", 0))
        for op in ("stencilOp", "stencilOpFront", "stencilOpBack"): s[op]["comp"]["val"] = float(a.get("comp", 8)); s[op]["pass"]["val"] = float(a.get("op", 0))
    s["m_Tags"] = dict(tags=[("LIGHTMODE", a["light"])] if "light" in a else [])
    return s


def pack(files, compiled, reflect, template, out):
    """files: {stem: text}; compiled: {(stem, entry): dxbc}."""
    env = UnityPy.load(str(template)); sf = next(o.assets_file for o in env.objects)
    proto = next(o for o in env.objects if o.type.name == "Shader"); ab = next(o for o in env.objects if o.type.name == "AssetBundle")
    base, abt = proto.read_typetree(), ab.read_typetree(); pp = base["m_ParsedForm"]["m_SubShaders"][0]["m_Passes"][0]
    for pid in [p for p in sf.objects if p != ab.path_id]: del sf.objects[pid]
    abt.update(m_PreloadTable=[], m_Container=[], m_Name="firmament-raster", m_AssetBundleName="firmament-raster")
    for i, (stem, text) in enumerate(files.items()):
        name, ps = passes(text); t = copy.deepcopy(base); f = t["m_ParsedForm"]; f["m_Name"] = name; f["m_PropInfo"]["m_Props"] = []
        blobs, out_p = [], []
        for pname, a in ps:
            ids, q = {}, copy.deepcopy(pp)
            for slot, key, kind in (("progVertex", "vs", 16), ("progFragment", "ps", 18)):
                dx = compiled[(stem, a[key])]; k, cbs = reflect(dx)
                q[slot]["m_SubPrograms"] = [program(pp[slot]["m_SubPrograms"][0], len(blobs), kind, k, cbs, ids)]; blobs.append(blob(kind, dx, k, cbs))
            q["m_NameIndices"] = sorted(ids.items()); q["m_State"] = state(pp["m_State"], a, pname); q["m_ProgramMask"] = 6; out_p.append(q)
        f["m_SubShaders"][0]["m_Passes"] = out_p
        pos = 4 + 12 * len(blobs); head = I(len(blobs)); body = b""
        for b in blobs: head += I(pos + len(body), len(b), 0); body += b
        raw = head + body; lz = CompressionHelper.compress_lz4(raw)
        t.update(platforms=[4], offsets=[[0]], compressedLengths=[[len(lz)]], decompressedLengths=[[len(raw)]], compressedBlob=list(lz) if isinstance(base["compressedBlob"], list) else lz)
        t["m_Dependencies"], t["m_NonModifiableTextures"] = [], []
        o = copy.copy(proto); o.path_id = 2000 + i; sf.objects[o.path_id] = o; o.save_typetree(t)
        ref = dict(m_FileID=0, m_PathID=o.path_id); abt["m_PreloadTable"].append(ref)
        abt["m_Container"].append((f"assets/firmament/{stem}.shader", dict(preloadIndex=i, preloadSize=1, asset=ref)))
    ab.save_typetree(abt); out.write_bytes(env.file.save(packer="lz4"))
