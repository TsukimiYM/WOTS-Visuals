"""Only read files to verify; or write the local final manifest when --seal is given."""
from pathlib import Path
import argparse,hashlib,json,sys
O=Path(__file__).resolve().parents[1]
def h(path):
 d=hashlib.sha256()
 with path.open('rb') as f:
  while True:
   bb=f.read(4*2**20)
   if not bb:break
   d.update(bb)
 return d.hexdigest()
def listfiles(path):
 return sorted((f for f in path.rglob('*') if f.is_file() and f.name!='SHA256SUMS.txt'),key=lambda p:p.relative_to(path).as_posix())
def verify_old():
 b=O.parent/'cache1_1';p=b/'SHA256SUMS.txt'
 n=0
 for line in p.read_text(encoding='utf-8-sig').splitlines():
  if not line.strip():continue
  digest,rel=line.strip().split(None,1);rel=rel.lstrip(' *');f=(b/rel).resolve()
  if not f.is_relative_to(b.resolve()) or h(f)!=digest.lower():raise RuntimeError('frozen baseline mismatch '+str(f))
  n+=1
 return n
def verify_bin():
 import zipfile
 cand=O/'candidate';records=json.loads((O/'delivery/package-lock.json').read_text())
 for q,rec in records.items():
  p=O/'delivery'/rec['zip'];assert h(p)==rec['sha256'];t=512 if q=='HQ' else 256
  with zipfile.ZipFile(p) as z:
   for key,v in rec['changed_1_1_payload'].items():
    name=key.split('/')[-1];src=O/('assets/runtime-art' if key.endswith('.nfxv') else 'candidate')/name
    assert hashlib.sha256(z.read(key)).hexdigest()==h(src)==v['after']
 return records
if __name__=='__main__':
 if '--prior' in sys.argv:
  n=verify_old();p=O/'review/proof/baseline-seal.json';p.write_text(json.dumps({'baseline':'cache1_1','verified_unique_manifest_records':n,'reference_manifest_sha256':h(O.parent/'cache1_1/SHA256SUMS.txt')}));print('original seal:',n);sys.exit()
 if '--seal' in sys.argv:
  verify_bin();fs=listfiles(O);(O/'SHA256SUMS.txt').write_text(''.join(h(f)+'  '+f.relative_to(O).as_posix()+'\n' for f in fs),encoding='utf-8')
 m=(O/'SHA256SUMS.txt').read_text(encoding='utf-8-sig').splitlines()
 for item in m:
  sha,rel=item.split('  ',1);p=(O/rel).resolve();assert p.is_relative_to(O.resolve()) and h(p)==sha,rel
 print(len(m),'/',len(m),'final manifest verified')
