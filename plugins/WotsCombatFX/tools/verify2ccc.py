"""Verify final ZIP trust boundaries, unchanged optional art, standalone donor registration and previous->new staging manifest."""
from pathlib import Path
import hashlib,json,zipfile,struct,math
r=Path(__file__).resolve().parents[1];d=r/'delivery';p=d/'proof';p.mkdir(exist_ok=True)
def h(b):return hashlib.sha256(b).hexdigest()
def lockzip(f):
 with zipfile.ZipFile(f) as z:
  assert len(z.namelist())==len(set(z.namelist()))
  result={}
  for n in z.namelist():
   assert n.startswith('NavalFX/') and '..' not in n and '\\' not in n and not n.endswith('/')
   result[n[8:]]=h(z.read(n))
  for row in z.read('NavalFX/MANIFEST.sha256').decode().splitlines():
   v,n=row.split('  ',1);assert result[n]==v,(f,n)
  assert len(result)-1==len(z.read('NavalFX/MANIFEST.sha256').decode().splitlines())
  return result
ids=json.loads((r/'docs/cache1-2ccc-identity.json').read_text())
donor=r/'reproduction/cache1_2ccc/Cache1_2ccc-source.zip'
report={'donor':h(donor.read_bytes()),'dll':h((r/'dist/NavalFX/NavalFX.dll').read_bytes()),'sizes':{},'tiers':{}}
with zipfile.ZipFile(donor) as z:
 for n,o in ids.items():
  if n.endswith('.bundle'):continue
  assert o['sha256']==h(z.read(('art/' if n.endswith('.json') else 'art/runtime-art/')+n))
 reg=json.loads(z.read('art/registration.json'))
 for key,conf in reg.items():
  name='muzzle_'+key+'_512.nfxv';current=z.read('art/runtime-art/'+name);native=z.read('reference/2ccc_r2/runtime-art/'+name)
  _,dim,count,dur=struct.unpack_from('<4sIIf',current);k=16+count*36
  assert current[k:]==native[k:] and len(current)==len(native)
  for q in range(count):
   off=16+q*36;a=struct.unpack_from('<7fII',current,off);b=struct.unpack_from('<7fII',native,off)
   sx,sy,sz,delta,rate=conf;exp=[b[1]*sx,b[2]*sy,b[3]*sz+delta*(1-math.exp(-rate*b[0])),b[4]*sx,b[5]*sy,b[6]*sz]
   assert a[0]==b[0] and a[7:]==b[7:] and all(abs(m-n)<.00006 for m,n in zip(a[1:7],exp))
  report['sizes'][key]={'keys':count,'dim':dim,'duration_s':dur,'registered_header_same_voxels':True,'decoded_mib':dim**3*count*4/2**20}
for tier,t in [('HQ',512),('Low',256)]:
 name='WotsCombatFX-cache4_4-0.4.1-'+tier+'.zip';f=d/name;c=lockzip(f)
 assert c['NavalFX.dll']==report['dll']
 with zipfile.ZipFile(f) as z:
  assert all(c['Cache1/'+str(t)+'/'+n]==v['sha256'] for n,v in ids.items())
  assert all('UnityEngine.dll' not in n and 'Assembly-CSharp' not in n and 'NavalGpuTimer' not in n for n in c)
 rawhash=h(f.read_bytes());assert rawhash==(d/(name+'.sha256')).read_text().split()[0]
 tinfo=report['tiers'][tier]={'sha256':rawhash,'files':len(c),'runtime_bytes':f.stat().st_size,'art_assets':len(ids)}
 for label,base in [('4_3c',r/'reproduction/baseline'/('WotsCombatFX-0.4.1-'+tier+'.zip')),('previous-4_4',r/'rollback-prev-hot44'/name)]:
  if not base.is_file():
   if label=='previous-4_4':continue
   raise FileNotFoundError(base)
  a=lockzip(base);changed=[n for n in sorted(a.keys()|c.keys()) if a.get(n)!=c.get(n)]
  allowed=lambda n:n.startswith('Cache1/') or n in {'NavalFX.dll','INSTALL.md','MANIFEST.sha256','OCEAN_API.md'} or (label=='4_3c' and n.startswith('Cache4_4/'))
  assert all(allowed(n) for n in changed),changed
  assert set(n for n in c if n.startswith('Cache1/'))=={'Cache1/'+str(t)+'/'+n for n in ids}
  if label=='previous-4_4':
   assert all(c[n]==a[n] for n in a if n.startswith(('Art/','Cache4_3c/','Cache4_4/')))
   tinfo['optional_render_assets_unchanged']=sum(n.startswith(('Cache4_3c/','Cache4_4/')) for n in a);tinfo['unchanged_non_muzzle_assets']=sum(n.startswith('Art/') for n in a)
  out={'baseline_sha256':h(base.read_bytes()),'candidate_sha256':rawhash,'candidate_archive':name,'files':[{'path':'BepInEx/plugins/NavalFX/'+n,'before':a.get(n,'ABSENT'),'after':c.get(n,'ABSENT')} for n in sorted(a.keys()|c.keys())]}
  (d/('delta-from-'+label+'-'+tier+'.json')).write_text(json.dumps(out,indent=2)+'\n',encoding='utf8')
(p/'package-verification.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
print(json.dumps(report))
