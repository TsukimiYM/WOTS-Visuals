"""Verify actual release manifests and artist pair hashes; optionally compare the prior installed-manual package."""
from pathlib import Path,PurePosixPath
import hashlib,json,zipfile,sys
r=Path(__file__).resolve().parents[1];dest=r/'delivery';proof=dest/'proof';proof.mkdir(exist_ok=True)
base=Path(sys.argv[1]) if len(sys.argv)>1 else r/'rollback-prev-default2ccc/delivery'
def h(b):return hashlib.sha256(b).hexdigest()
def walk(zpath):
 with zipfile.ZipFile(zpath) as z:
  names=z.namelist();assert len(names)==len(set(names)) and all(n.startswith('NavalFX/') and not PurePosixPath(n).is_absolute() and '..' not in PurePosixPath(n).parts and ':' not in n and chr(92) not in n for n in names)
  seen={n[8:]:h(z.read(n)) for n in names}; expected={k:v for v,k in (s.split('  ',1) for s in z.read('NavalFX/MANIFEST.sha256').decode().splitlines())}
  assert expected=={k:v for k,v in seen.items() if k!='MANIFEST.sha256'};return seen
a=json.loads((r/'docs/cache1-2ccc-identity.json').read_text());b=json.loads((r/'docs/four-release-assets.json').read_text());h3=json.loads((r/'docs/four-inputs.json').read_text());frozen=json.loads((r/'docs/cache4_4-identity.json').read_text())
results={}
for tier,tile in [('HQ',512),('Low',256)]:
 filename=f'WotsCombatFX-cache4_4-0.4.1-{tier}.zip';f=dest/filename; p=walk(f);pre=f'Cache1/{tile}/';expected={pre+k:v['sha256'] for k,v in a.items()};expected.update({pre+'Four/'+k:v for k,v in b.items()})
 assert {n:v for n,v in p.items() if n.startswith('Cache1/')}==expected and not any(n.endswith(('UnityEngine.dll','Assembly-CSharp.dll','NavalGpuTimer.dll')) for n in p)
 assert all(p[f'Cache4_4/{tile}/{n}']==v for n,v in frozen[tier].items() if n in ('navalfx_hot44.bundle','pages.idx','pages.bin'))
 for sz in ('large','medium','small'):
  n=f'muzzle_{sz}_512.nfxv';assert len({p[pre+n]}|{p[pre+'Four/'+g+'/'+n] for g in ('3c','3cc','3ccc')})==4
  assert all(p[pre+'Four/'+g+'/'+n]==h3['variants'][g][n] for g in ('3c','3cc','3ccc'))
 hh=h(f.read_bytes());assert hh==(dest/(filename+'.sha256')).read_text().split()[0]
 rs=results[tier]={'sha256':hh,'zip_bytes':f.stat().st_size,'dll':p['NavalFX.dll'],'files':len(p),'four_family_verified':len(expected)}
 for label,old in [('previous-default2ccc',base/filename),('4_3c',r/'reproduction/baseline'/f'WotsCombatFX-0.4.1-{tier}.zip')]:
  if not old.exists():continue
  premap=walk(old);diff=sorted(k for k in set(p)|set(premap) if p.get(k)!=premap.get(k));allowed={'NavalFX.dll','INSTALL.md','OCEAN_API.md','MANIFEST.sha256'}
  assert all(k in allowed or k.startswith('Cache1/') or (label=='4_3c' and k.startswith('Cache4_4/')) for k in diff),diff
  if label=='previous-default2ccc':assert all(k in allowed or k.startswith(pre+'Four/') for k in diff);rs['all_prior_art_unchanged']=sum(k.startswith(('Art/','Cache1/','Cache4_3c/','Cache4_4/')) and p.get(k)==v for k,v in premap.items());rs['optional_payloads_unchanged']=sum(k.startswith(('Cache4_3c/','Cache4_4/')) and p.get(k)==v for k,v in premap.items())
  delta={'baseline':h(old.read_bytes()),'after':hh,'files':[{'path':'BepInEx/plugins/NavalFX/'+k,'before':premap.get(k,'ABSENT'),'after':p.get(k,'ABSENT')} for k in sorted(set(p)|set(premap))]}
  (dest/('delta-from-'+label+'-'+tier+'.json')).write_text(json.dumps(delta,indent=2)+'\n',encoding='utf8')
(proof/'package-verification.json').write_text(json.dumps(results,indent=2)+'\n',encoding='utf8');print(json.dumps(results))