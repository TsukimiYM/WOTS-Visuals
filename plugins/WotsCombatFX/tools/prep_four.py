"""Freeze real source inputs without trusting cache1_3c's pre-restyle top-level manifest."""
from pathlib import Path
import json,shutil,hashlib,sys,struct
r=Path(__file__).resolve().parents[1]; source=Path(sys.argv[1]); dest=r/'reproduction/four'; target=r/'assets/four'; ed=r/'ShaderBuilder/Assets/Editor'
def h(p):
 q=hashlib.sha256()
 with p.open('rb') as f:
  for chunk in iter(lambda:f.read(1024*1024),b''):q.update(chunk)
 return q.hexdigest()
def cp(a,b):
 b.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(a,b);assert h(a)==h(b)
out={}; kept=source/'cache1_3c'
proof=json.loads((kept/'review/decoded.json').read_text(encoding='utf8'))
for k,info in proof.items():assert h(kept/'delivery'/k)==info['sha256'],k
for tag in ('3c','3cc','3ccc'):
 folder=source/('cache1_'+tag)/'art';raw=folder/'roll.rgba';assert raw.stat().st_size==192*192*1152*4
 out[tag]={'roll.rgba':h(raw)}
 cp(raw,dest/tag/'roll.rgba')
 for sz in ('large','medium','small'):
  n='muzzle_'+sz+'_512.nfxv'; p=folder/'runtime-art'/n;cp(p,target/tag/n);out[tag][n]=h(p)
 for name in ['README.md','SHA256SUMS.txt']:cp(folder.parent/name,dest/tag/name)
for p in (kept/'art/shaders').iterdir():
 if p.is_file():cp(p,dest/'art'/p.name)
cp(kept/'art/registration.json',target/'registration.json');cp(kept/'reproduce/Table.cs',dest/'Table.cs')
for p in (kept/'review').glob('*.json'):cp(p,dest/'review'/p.name)
for name in ('muzzle_jet_512.bc3','muzzle_large_512.nfxd','muzzle_medium_512.nfxd','muzzle_small_512.nfxd'):
 assert h(kept/'art/runtime-art'/name)==h(r/'assets/cache1_2ccc'/name)
assert len(set(row['roll.rgba'] for row in out.values()))==3
for n in list(out['3c'])[1:]:assert len(set(row[n] for row in out.values()))==3
local=ed/'Four';local.mkdir(exist_ok=True)
src=(dest/'art/NavalFXMuzzle.shader').read_text(encoding='utf-8-sig');donor=(ed/'NavalFXMuzzle.shader').read_text(encoding='utf-8-sig');idx=src.rindex('    }\n    Fallback Off'); tail=donor[donor.index('        // Pass 3: draw registered'):donor.rindex('    }\n    Fallback Off')];(local/'NavalFXMuzzle.shader').write_text(src[:idx]+tail+src[idx:],encoding='utf8')
cp(dest/'art/NavalFXVolume.shader',local/'NavalFXVolume.shader');cp(ed/'NavalFXSlice.cginc',local/'NavalFXSlice.cginc')
(r/'docs/four-inputs.json').write_text(json.dumps({'variants':out,'decoded_videos':{k:v['sha256'] for k,v in proof.items()}},indent=2),encoding='utf8')
print(json.dumps(out))