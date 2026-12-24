"""Build release ZIPs from package-local sources; verify the selected art, paths and hashes."""
from pathlib import Path
import hashlib,json,zipfile,os
root=Path(__file__).resolve().parents[1]
repo=root.parents[1]
folder='NavalFX'
display='WotsCombatFX'
version=(root/'VERSION').read_text().strip()
dist=root/'dist'
def sha(b):return hashlib.sha256(b).hexdigest()
def checked(z,name,data):
    item=zipfile.ZipInfo(folder+'/'+name,(2000,1,1,0,0,0));item.create_system=3;item.external_attr=0o100644<<16;item.compress_type=zipfile.ZIP_DEFLATED
    z.writestr(item,data)
locks=json.loads((root/'tools/payload-lock.json').read_text())
for tier,expected in locks.items():
    contents={folder+'.dll':(dist/folder/(folder+'.dll')).read_bytes()}
    tile={'HQ':512,'Low':256}[tier]
    contents['navalfx_card.bundle']=(root/'vendor/navalfx_card.bundle').read_bytes()
    with zipfile.ZipFile(root/'assets/runtime-art'/f'{tile}.zip') as art:
        for n in art.namelist():
            if '..' in n or n.startswith('/') or '\\' in n or ':' in n:raise ValueError(n)
            contents[f'Art/{tile}/{n}']=art.read(n)
    for name,row in json.loads((root/'docs/asset-lock.json').read_text()).items():
        if row['tile']==tile: contents[row['dest']]=(root/'assets/runtime-art'/name).read_bytes()
    actual={k:sha(contents[k]) for k in contents if k!=folder+'.dll'}
    if actual!=expected:raise ValueError('Missing, unexpected or changed artwork')
    for n in ('LICENSE','LICENSE-EXCEPTION.md','THIRD-PARTY-NOTICES.md','ASSET-LICENSE.md'):
        contents['licenses/'+n]=(repo/n).read_bytes()
    contents['INSTALL.md']=(root/'INSTALL.md').read_bytes()
    dest=display+'-'+version+('-'+tier if tier else '')+'.zip'
    contents['MANIFEST.sha256']=(''.join(sha(v)+'  '+k+chr(10) for k,v in sorted(contents.items()))).encode()
    out=dist/dest
    tmp=out.with_suffix('.tmp')
    with zipfile.ZipFile(tmp,'w') as z:
        for k,b in sorted(contents.items()):checked(z,k,b)
    with zipfile.ZipFile(tmp) as z:
        if z.testzip() or z.namelist()!=[folder+'/'+k for k in sorted(contents)]:raise ValueError('ZIP structure')
        if any(z.read(folder+'/'+k)!=b for k,b in contents.items()):raise ValueError('ZIP verification')
    os.replace(tmp,out)
    digest=sha(out.read_bytes())
    (dist/(dest+'.sha256')).write_bytes((digest+'  '+dest+chr(10)).encode('ascii'))
    print(digest,out.name)
