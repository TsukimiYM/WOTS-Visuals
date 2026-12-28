from pathlib import Path
import shutil,sys,zipfile,hashlib
r=Path(__file__).resolve().parents[1];tile=int(sys.argv[1]);tag={256:'Low',512:'HQ'}[tile];obj=r/'obj';project=obj/'FourQA';ed=project/'Assets/Editor';ed.mkdir(parents=True,exist_ok=True);review=obj/'FourStore/cache1_3c';original=r/'reproduction/four'
def copy(a,b):
 b.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(a,b)
def inside(n):return '..' not in Path(n).parts and not Path(n).is_absolute() and ':' not in n and '\\' not in n
def extract_item(z,n,where):
 assert inside(n); where.parent.mkdir(parents=True,exist_ok=True)
 with z.open(n) as a,where.open('wb') as b:shutil.copyfileobj(a,b)
with zipfile.ZipFile(r/'delivery'/f'WotsCombatFX-cache4_4-0.4.1-{tag}.zip') as z:
 dest=obj/'installed'/f'independent-{tile}'/'BepInEx/plugins'
 for n in z.namelist():
  assert n.startswith('NavalFX/') and inside(n);extract_item(z,n,dest/n)
 rows=z.read('NavalFX/MANIFEST.sha256').decode().splitlines()
 for row in rows:
  hh,n=row.split('  ',1); assert hashlib.sha256((dest/'NavalFX'/n).read_bytes()).hexdigest()==hh,n
with zipfile.ZipFile(r/'reproduction/cache1_2ccc/Cache1_2ccc-source.zip') as z:
 for n in z.namelist():
  if not n.startswith(('art/','reproduce/')) or n.endswith('/'):continue
  target=review.parent/'cache1_2ccc'/n
  if not target.is_file():extract_item(z,n,target)
# Sources for the independent donor are frozen here, never an installed game file.
for n in ('Table.cs','Meshes.cs','Context.cs'):copy(original/n,ed/n)
for n in ('NavalFXSlice.cginc','NavalFXMuzzle.shader','NavalFXVolume.shader'):
 copy(original/'art'/n,ed/'Three'/n);copy(review.parent/'cache1_2ccc/art/shaders'/n,ed/'Old'/n)
for p in (review.parent/'cache1_2ccc/art/plates').glob('*.png'):copy(p,review/'art/plates'/p.name)
copy(r/'assets/four/registration.json',review/'art/registration.json')
for t in ('3c','3cc','3ccc'):
 donor=review.parent/('cache1_'+t)/'art'
 if not (donor/'roll.rgba').exists():
  from four_inputs import restore
  restore(t,donor/'roll.rgba')
 for p in (r/'assets/four'/t).glob('*.nfxv'):copy(p,donor/'runtime-art'/p.name)
for p in (r/'assets/cache1_2ccc').glob('*'):
 if p.suffix in ('.bc3','.nfxd'):copy(p,review/'art/runtime-art'/p.name)
copy(r/'qa/FourQA.cs',ed/'FourQA.cs')
for n in ('MemoryEvidence.cs','NavalGpuTimer.cs'):copy(r/'qa/gputimer'/n,ed/n)
shutil.copytree(r/'QAUnity/ProjectSettings',project/'ProjectSettings',dirs_exist_ok=True)
shutil.copytree(r/'QAUnity/Assets/Plugins',project/'Assets/Plugins',dirs_exist_ok=True)
print('Checked installed staging and independent inputs',tile)