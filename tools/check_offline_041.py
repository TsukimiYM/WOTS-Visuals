"""Compare complete local install packs against the selected signed-off candidate bytes."""
from pathlib import Path, PurePosixPath
from zipfile import ZipFile
import argparse, hashlib, json

ROOT=Path(__file__).resolve().parents[1]
HASHES={
    'WotsOcean-0.4.1.zip': '87d246d6df6d4e3a3e0767c7150456a6d977f5c37eda812df706cc0516330546',
    'WotsCombatFX-0.4.1-HQ.zip': '1f39204796ac3042d1f1e7bcaec6cc39d53b5add17be60ffa1b1ddd2c52f3795',
    'WotsCombatFX-0.4.1-Low.zip': '0fe1b89b19ef43b089e35a486e0a05acf9951c8c5a4bde0ce31f6b67ef8f70bd',
}
def sha(path):
 h=hashlib.sha256()
 with path.open('rb') as f:
  for b in iter(lambda:f.read(1024*1024),b''): h.update(b)
 return h.hexdigest()
def verify():
 rows=[]
 for n, expected in HASHES.items():
  f=ROOT/'dist'/n; real=sha(f)
  if real!=expected: raise ValueError((n,expected,real))
  if f.with_name(n+'.sha256').read_text('ascii').strip().split()!=[real,n]: raise ValueError('sidecar: '+n)
  with ZipFile(f) as z:
   names=z.namelist()
   if len(set(names))!=len(names) or any(PurePosixPath(x).is_absolute() or '..' in PurePosixPath(x).parts or ':' in x or chr(92) in x for x in names): raise ValueError('unsafe entries: '+n)
   if z.testzip() is not None: raise ValueError('zip CRC: '+n)
   if any(PurePosixPath(x).name in ('Assembly-CSharp.dll','UnityEngine.dll','0Harmony.dll','BepInEx.dll') for x in names): raise ValueError('external host DLL: '+n)
   rows.append(dict(filename=n,bytes=f.stat().st_size,sha256=real,entries=len(names)))
 return rows
if __name__=='__main__':
 parser=argparse.ArgumentParser();parser.add_argument('--report',type=Path); args=parser.parse_args()
 result=json.dumps({'version':'0.4.1','byte_identical_to_selected_candidates':True,'packages':verify()},indent=2)
 if args.report:
  args.report.parent.mkdir(parents=True,exist_ok=True);args.report.write_text(result+'\n',encoding='utf8')
 print(result)
