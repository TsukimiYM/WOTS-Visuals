from pathlib import Path
import hashlib,zipfile,shutil,json,sys,tempfile,os
r=Path(__file__).resolve().parents[1];art=r/'reproduction/four';zpath=art/'four-rolls-source.zip';ids=json.loads((r/'docs/four-inputs.json').read_text(encoding='utf8'))['variants']
def h(p):
 a=hashlib.sha256()
 with p.open('rb') as f:
  for v in iter(lambda:f.read(1<<20),b''):a.update(v)
 return a.hexdigest()
def restore(tag,d):
 assert tag in ids;d.parent.mkdir(parents=True,exist_ok=True)
 source=art/tag/'roll.rgba'
 if source.is_file():shutil.copyfile(source,d)
 else:
  with zipfile.ZipFile(zpath) as z,z.open(tag+'/roll.rgba') as f,d.open('wb') as out:shutil.copyfileobj(f,out)
 assert h(d)==ids[tag]['roll.rgba']
if __name__=='__main__':
 if len(sys.argv)>1 and sys.argv[1]=='freeze':
  tmp=zpath.with_suffix('.tmp')
  with zipfile.ZipFile(tmp,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=5) as z:
   for tag in ids:
    p=art/tag/'roll.rgba';assert h(p)==ids[tag]['roll.rgba'];t=zipfile.ZipInfo(tag+'/roll.rgba',(2000,1,1,0,0,0));t.compress_type=zipfile.ZIP_DEFLATED
    with p.open('rb') as f,z.open(t,'w') as out:shutil.copyfileobj(f,out)
   z.writestr('IDENTITY.json',json.dumps({t:row['roll.rgba'] for t,row in ids.items()},indent=2))
  with zipfile.ZipFile(tmp) as z:
   for tag in ids:assert hashlib.sha256(z.read(tag+'/roll.rgba')).hexdigest()==ids[tag]['roll.rgba']
  os.replace(tmp,zpath);print('frozen raw source archive',zpath.stat().st_size,h(zpath))
 else:
  for t in ids:restore(t,r/'obj/four-rebake'/t/'roll.rgba')
