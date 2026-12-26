import UnityPy,sys,json
for p in sys.argv[1:]:
  e=UnityPy.load(p)
  for o in e.objects:
    if o.type.name=='ComputeShader':
        d=o.read_typetree(); print('=====',p[-40:],d['m_Name'],[k for k in d],len(d['variants']))
        for v in d['variants']:
            print({k:(x if not isinstance(x,(list,dict)) else '...') for k,x in v.items()})
            k=v['kernels'][0]; print({a:(b if a!='code' else (type(b).__name__,len(b),bytes(b[:4]))) for a,b in k.items()})
            print(json.dumps(v.get('constantBuffers'))[:1300]); print('resourcesResolved',v.get('resourcesResolved'))
    if o.type.name=='AssetBundle' or 0: pass
  f=list(e.files.values())[0]; sf=list(f.files.values())[0]
  print(sf.unity_version, sf.header.version, sf.target_platform, sf._enable_type_tree, f.signature,f.version_player,f.version_engine,list(f.files))
