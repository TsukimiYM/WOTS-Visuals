"""Materialize a verified, editable offline art workspace. No external source directories."""
from pathlib import Path
from collections import defaultdict
import argparse, hashlib, json, shutil, zipfile
here=Path(__file__).resolve().parent
repo=here.parents[1]
m=json.loads((here/'manifest.json').read_text('utf-8'))
def inside(base,path):
    candidate=(base/path).resolve()
    if not candidate.is_relative_to(base.resolve()): raise ValueError("unsafe path "+str(path))
    return candidate
def digest(p):
    with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def verify(row,f):
    if not f.is_file() or f.stat().st_size!=row['size'] or digest(f)!=row['sha256']:
        raise RuntimeError('Art input checksum mismatch: '+row['target'])
def run(out,check_only):
    if not check_only:
        if out.exists() and any(out.iterdir()):raise RuntimeError("Output must be empty or absent. Preserve old edits separately.")
        if out.is_relative_to(repo):raise RuntimeError("Use a separate scratch directory outside repository")
        out.mkdir(parents=True,exist_ok=True)
    groups=defaultdict(list)
    for row in m['entries']:groups[row['path']].append(row)
    total=0
    for file,rows in groups.items():
        source=inside(repo,file)
        if not source.is_file():raise FileNotFoundError(source)
        members=[r for r in rows if 'zip_member' in r]
        if members:
            with zipfile.ZipFile(source) as z:
                for row in members:
                    with z.open(row['zip_member']) as f:
                        if check_only:
                            h=hashlib.sha256();count=0
                            while chunk:=f.read(1024*1024):h.update(chunk);count+=len(chunk)
                            if count!=row['size'] or h.hexdigest()!=row['sha256']:raise RuntimeError('Art member checksum mismatch: '+row['target'])
                        else:
                            dst=inside(out,row['target']);dst.parent.mkdir(parents=True,exist_ok=True)
                            with dst.open('xb') as target:shutil.copyfileobj(f,target,1024*1024)
                            verify(row,dst)
        for row in rows:
            if 'zip_member' not in row:
                verify(row,source)
                if not check_only:
                    dst=inside(out,row['target']);dst.parent.mkdir(parents=True,exist_ok=True)
                    with dst.open('xb') as target,source.open('rb') as f:shutil.copyfileobj(f,target,1024*1024)
                    verify(row,dst)
            total+=1
    print(f'PASS: {total} SHA256-verified art inputs; '+('source check only' if check_only else str(out)))
if __name__=='__main__':
    arg=argparse.ArgumentParser(description=__doc__)
    arg.add_argument('--out',type=Path)
    arg.add_argument('--verify-only',action='store_true')
    args=arg.parse_args()
    if not args.verify_only and args.out is None:arg.error('--out is required for materialization')
    run(args.out.resolve() if args.out else None,args.verify_only)
