"""Rebuild two exact upstream page banks from checkout-relative chunks; no downloads."""
import hashlib, json, os, tempfile
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
def digest(path):
    h=hashlib.sha256()
    with path.open('rb') as fp:
        for chunk in iter(lambda: fp.read(1024*1024), b''): h.update(chunk)
    return h.hexdigest()
def restore():
    banks=json.loads((ROOT/'tools/split-archive.json').read_text(encoding='utf-8'))
    for name,desc in banks.items():
        out=ROOT/name
        if out.is_file():
            if digest(out)==desc['sha256']: continue
            raise ValueError(f'{name}: local edits or damaged file; refusing to overwrite')
        out.parent.mkdir(parents=True,exist_ok=True)
        tmp=None
        try:
            with tempfile.NamedTemporaryFile(dir=out.parent,prefix='.assembling-',delete=False) as w:
                tmp=Path(w.name)
                for part,expected in desc['parts']:
                    b=(ROOT/part).read_bytes()
                    if hashlib.sha256(b).hexdigest()!=expected: raise ValueError(part)
                    w.write(b)
            if digest(tmp)!=desc['sha256']: raise ValueError(name)
            os.replace(tmp,out)
        finally:
            if tmp and tmp.exists(): tmp.unlink()
        print('Restored',name)
if __name__=='__main__': restore()
