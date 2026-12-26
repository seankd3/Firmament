import UnityPy,sys,json
e=UnityPy.load(sys.argv[1])
def sh(x,d=0):
    if isinstance(x,dict): return {k:sh(v) for k,v in x.items()}
    if isinstance(x,(bytes,bytearray)): return f'<{len(x)} bytes {bytes(x[:48]).hex()}>'
    if isinstance(x,(list,tuple)):
        if len(x)>64: return f'<list {len(x)} {str(x[:48])}>'
        return [sh(v) for v in x]
    return x
n=0
for o in e.objects:
    if o.type.name in('ComputeShader','AssetBundle'):
        s=json.dumps(sh(o.read_typetree()),indent=1); print(o.type.name,len(s)); print(s[:9000 if o.type.name!='AssetBundle' else 2500]); n+=1
        if n>2: break
