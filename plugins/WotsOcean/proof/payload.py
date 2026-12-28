"""Verify candidate asset identity, preserving untouched rendering state and variants."""
from pathlib import Path
import sys,hashlib
here=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(here.parents[1]/'tools'))
from compare_shader_payload import inspect
baseline=Path(sys.argv[sys.argv.index('--baseline')+1]) if '--baseline' in sys.argv else None
a=inspect(baseline or here/'proof/reference/wots_ocean_043.bundle',True)
target=here/('BuildOutput' if '--build' in sys.argv else 'vendor')/'wots_ocean_wake.bundle'
b=inspect(target,True)
assert set(a)==set(b) and len(b)==5
for k in sorted(a):
    allowed=('wakefield.shader',) if baseline else ('oceantop.shader','blastmist.shader','wakefield.shader')
    if not k.lower().endswith(allowed):
        assert a[k]==b[k],k
        print('MATCH',k)
        continue
    old,new=a[k][1],b[k][1]
    if k.lower().endswith('wakefield.shader'):
        assert old['compressedBlob']!=new['compressedBlob']
        assert {key for key in old if old[key]!=new[key]} <= {'compressedBlob','compressedLengths','decompressedLengths'}
        print('WakeField GPU program',new['compressedBlob'])
    p=old['m_ParsedForm']['m_SubShaders'][0]['m_Passes']
    q=new['m_ParsedForm']['m_SubShaders'][0]['m_Passes']
    assert len(p)==len(q)
    for x,y in zip(p,q):
        assert x['m_State']==y['m_State']
        for stage in ('progVertex','progFragment'):
            def variants(v):
                names={idx:name for name,idx in v['m_NameIndices']}
                return sorted(tuple(sorted(names[i] for i in z['m_KeywordIndices'])) for z in v[stage]['m_SubPrograms'])
            assert variants(x)==variants(y)
    print('PASS render state and keyword variants',k)
print(hashlib.sha256(target.read_bytes()).hexdigest())
