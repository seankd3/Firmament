import UnityPy,sys
for p in sys.argv[1:]:
    e=UnityPy.load(p); print('##',p.split('GameData/')[-1], [ (type(f).__name__,getattr(f,'unity_version',None)) for f in e.files.values()][:2])
    for o in e.objects:
        try: d=o.read_typetree()
        except Exception as x: print(o.type.name,'ERR',x); continue
        n=d.get('m_Name') or d.get('m_ParsedForm',{}).get('m_Name'); print(' ',o.type.name,o.path_id,n)
