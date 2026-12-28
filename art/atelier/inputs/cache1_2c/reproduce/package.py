from pathlib import Path
from zipfile import ZipFile,ZipInfo,ZIP_DEFLATED
import hashlib,json
O=Path(__file__).resolve().parents[1];R=O.parents[2];D=O/'delivery';D.mkdir(exist_ok=True)
def h(x):return hashlib.sha256(x).hexdigest()
def wr(z,key,data):
 info=ZipInfo(key,(2000,1,1,0,0,0));info.create_system=3;info.external_attr=0o100644<<16;info.compress_type=ZIP_DEFLATED;z.writestr(info,data)
record={}
for q,t in [('HQ',512),('Low',256)]:
 src=R/'work-combatfx-cache4_3c'/'dist'/f'WotsCombatFX-0.4.1-{q}.zip'
 prior=O.parent/'cache1_1'/'delivery'/f'WotsCombatFX_4-3c_Cache1_1_{q}.zip'
 out=D/f'WotsCombatFX_4-3c_Cache1_2c_{q}.zip'
 expected=['NavalFX/NavalFX.dll',f'NavalFX/Cache1/{t}/navalfx_cache1.bundle',*[f'NavalFX/Cache1/{t}/muzzle_{size}_{t}.nfxv' for size in ['large','medium','small']]]
 man='NavalFX/MANIFEST.sha256';data={}
 with ZipFile(src) as zin:
  for key in zin.namelist():
   if key.endswith('/'):continue
   orig=zin.read(key)
   if key in expected:
    name=key.split('/')[-1];target=(O/'assets/runtime-art' if name.endswith('.nfxv') else O/'candidate')/name
    data[key]=target.read_bytes()
   else:data[key]=orig
 assert all(key in data for key in expected)
 data[man]=(''.join(h(v)+'  '+k[8:]+'\n' for k,v in sorted(data.items()) if k!=man)).encode()
 with ZipFile(out,'w') as z:
  for k,v in sorted(data.items()):wr(z,k,v)
 with ZipFile(out) as z,ZipFile(prior) as old:
  assert z.testzip() is None and set(z.namelist())==set(data) and len(data)==len([k for k in old.namelist() if not k.endswith('/')])
  diff={k:{'before':h(old.read(k)),'after':h(z.read(k))} for k in data if k!=man and old.read(k)!=z.read(k)}
  assert set(diff)==set(expected),(list(diff),expected)
  for l in z.read(man).decode().splitlines():
   sha,rel=l.split('  ',1);assert h(z.read('NavalFX/'+rel))==sha
 record[q]={'zip':out.name,'sha256':h(out.read_bytes()),'bytes':out.stat().st_size,'prior':prior.name,'sha256_prior':h(prior.read_bytes()),'changed_1_1_payload':diff,'unchanged_1_1_payload':len(data)-len(diff)-1}
(D/'package-lock.json').write_text(json.dumps(record,indent=2));print({k:(v['sha256'][:12],v['bytes'],v['unchanged_1_1_payload']) for k,v in record.items()})
