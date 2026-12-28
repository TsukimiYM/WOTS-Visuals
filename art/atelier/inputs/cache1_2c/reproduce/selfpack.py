"""Self-contained ZIP rebuild using this delivery's own frozen, unchanged upstream files.
Use --verify to re-emit temporary ZIPs only and check both against the shipped ZIPs.
This does not require cache1_1, any upstream art folder, or any original-game asset."""
from pathlib import Path
from zipfile import ZipFile,ZipInfo,ZIP_DEFLATED
import hashlib,json,sys,os,tempfile
O=Path(__file__).resolve().parents[1];D=O/'delivery';V=O/'review/proof'
def h(b):return hashlib.sha256(b).hexdigest()
def run():
 lock=D/'package-lock.json';rec=json.loads(lock.read_text());verify='--verify' in sys.argv;out={}
 for q in ('HQ','Low'):
  r=rec[q];src=D/r['zip'];t=512 if q=='HQ' else 256
  if h(src.read_bytes())!=r['sha256']:raise RuntimeError('refuse unverified local donor: '+q)
  with ZipFile(src) as z:
   data={i:z.read(i) for i in z.namelist() if not i.endswith('/')}
  man='NavalFX/MANIFEST.sha256';original=data[man].decode().splitlines()
  assert len(original)==len(data)-1
  for row in original:
   dig,k=row.split('  ',1);assert h(data['NavalFX/'+k])==dig
  assert len(r['changed_1_1_payload'])==5 and r['unchanged_1_1_payload']==58
  for key,row in r['changed_1_1_payload'].items():
   name=Path(key).name
   assert key in data and name in ('NavalFX.dll','navalfx_cache1.bundle',*(f'muzzle_{s}_{t}.nfxv' for s in ('large','medium','small')))
   data[key]=(O/('assets/runtime-art' if name.endswith('.nfxv') else 'candidate')/name).read_bytes();row['after']=h(data[key])
  data[man]=''.join(h(v)+'  '+k[8:]+'\n' for k,v in sorted(data.items()) if k!=man).encode()
  fd,path=tempfile.mkstemp(prefix='.rebuild-',suffix='.zip',dir=D);os.close(fd);p=Path(path)
  try:
   with ZipFile(p,'w') as z:
    for k,v in sorted(data.items()):
     j=ZipInfo(k,(2000,1,1,0,0,0));j.create_system=3;j.external_attr=0o100644<<16;j.compress_type=ZIP_DEFLATED;z.writestr(j,v)
   with ZipFile(p) as z:
    assert z.testzip() is None and set(z.namelist())==set(data)
   hd=h(p.read_bytes());size=p.stat().st_size
   if verify:assert hd==r['sha256'] and size==r['bytes']
   else:os.replace(p,src);r['sha256']=hd;r['bytes']=size
   out[q]={'identical_shipped_zip':verify,'sha256':hd,'bytes':size}
  finally:
   if p.exists():p.unlink()
 if not verify:lock.write_text(json.dumps(rec,indent=2))
 else:(V/'self-contained-repack.json').write_text(json.dumps(out,indent=2))
 print('local-only:',out)
if __name__=='__main__':run()
