"""Create stand-alone development source; frozen compressed page banks restore from the adjacent two final ZIPs, or rebuild with Rebuild-Pages. No proprietary game/Unity DLLs."""
from pathlib import Path
import zipfile,os,hashlib
r=Path(__file__).resolve().parents[1];out=r/'delivery/WotsCombatFX-cache4_4-source.zip'
folders=['src','assets/four','docs','licenses','vendor','assets/cache1_2ccc','assets/cache4_3b','assets/cache4_3c','assets/runtime-art','reproduction','QAUnity/ProjectSettings','QAUnity/Assets/Plugins','ShaderBuilder/Assets','ShaderBuilder/ProjectSettings','qa/independent-reference','qa/gputimer']
files=set()
for name in folders:
 for f in (r/name).rglob('*'):
  if f.is_file() and f.name not in ("roll.rgba","ReleaseRoll.asset") and not (f.parent.name=='Four' and f.suffix=='.asset') and not (name=='assets/four' and (f.name in ('bundles','bundles.manifest') or f.name.endswith('.bundle.manifest'))):files.add(f)
# Standalone import can reconstruct full frozen banks from included chunks.
files.update(p for p in (r/'assets/hot44').rglob('*') if p.is_file() and p.name != 'pages.bin')
files.update([r/'tools/restore_page_chunks.py', r/'tools/split-archive.json'])
out.parent.mkdir(parents=True,exist_ok=True)
files.update(r.glob('*.ps1'));files.update(r.glob('*.md'));files.add(r/'VERSION')
for name in ['tools/package.py','tools/payload-lock.json','tools/pack_pages.py','tools/verify44.py','tools/results44.py','tools/source44.py','tools/report44.py']:files.add(r/name)
files.update(p for p in (r/'qa').glob('*.cs') if p.name!='GpuAB.cs')
files.update((r/'qa').glob('*.ps1'))
files.update((r/'tools').glob('*2ccc*'))
files.update(p for p in (r/'tools').glob('*four*') if p.is_file() and not p.name.startswith('edit_four_'))
files.update(p for p in (r/'qa').glob('Four*.cs') if p.is_file())
def digest(b):return hashlib.sha256(b).hexdigest()
temp=out.with_suffix('.tmp')
with zipfile.ZipFile(temp,'w',allowZip64=True) as z:
 sums=[]
 for f in sorted(files,key=lambda x:x.relative_to(r).as_posix()):
  n=f.relative_to(r).as_posix();data=f.read_bytes();i=zipfile.ZipInfo(n,(2000,1,1,0,0,0));i.compress_type=zipfile.ZIP_STORED if f.suffix.lower() in ('.zip','.bundle') else zipfile.ZIP_DEFLATED;i.create_system=3;i.external_attr=0o100644<<16;z.writestr(i,data);sums.append(digest(data)+'  '+n)
 i=zipfile.ZipInfo('SOURCE-MANIFEST.sha256',(2000,1,1,0,0,0));i.create_system=3;i.external_attr=0o100644<<16;z.writestr(i,'\n'.join(sums)+'\n')
with zipfile.ZipFile(temp) as z:
 assert z.testzip() is None
 for line in z.read('SOURCE-MANIFEST.sha256').decode().splitlines():
  h,k=line.split('  ',1);assert digest(z.read(k))==h
os.replace(temp,out);h=digest(out.read_bytes());(out.parent/(out.name+'.sha256')).write_text(h+'  '+out.name+'\n',encoding='ascii')
print(out.name,out.stat().st_size,h,len(files))
