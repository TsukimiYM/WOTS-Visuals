"""Build release ZIPs from package-local sources; verify the selected art, paths and hashes."""
from pathlib import Path
import hashlib,json,zipfile,os
root=Path(__file__).resolve().parents[1]
repo=root.parents[1]
folder='WotsOcean'
display='WotsOcean'
version=(root/'VERSION').read_text().strip()
dist=root/'dist'
def sha(b):return hashlib.sha256(b).hexdigest()
def checked(z,name,data):
    item=zipfile.ZipInfo(folder+'/'+name,(2000,1,1,0,0,0));item.create_system=3;item.external_attr=0o100644<<16;item.compress_type=zipfile.ZIP_DEFLATED
    # BepInEx caches plugin metadata by file time. Keep ZIPs reproducible
    # without reusing the previous DLL's timestamp on an in-place upgrade.
    if name==folder+'.dll':
        from datetime import datetime,timedelta
        stamp=datetime(2000,1,1)+timedelta(seconds=2*(1+int(sha(data)[:7],16)))
        item.date_time=stamp.timetuple()[:6]
    z.writestr(item,data)
locks=json.loads((root/'tools/payload-lock.json').read_text())
for tier,expected in locks.items():
    contents={folder+'.dll':(dist/folder/(folder+'.dll')).read_bytes()}
    contents['wots_ocean_wake.bundle']=(root/'vendor/wots_ocean_wake.bundle').read_bytes()
    for png in sorted((root/'plugin/assets').glob('*.png')):contents['assets/'+png.name]=png.read_bytes()
    actual={k:sha(contents[k]) for k in contents if k!=folder+'.dll'}
    if actual!=expected:raise ValueError('Missing, unexpected or changed artwork')
    for n in ('LICENSE','LICENSE-EXCEPTION.md','THIRD-PARTY-NOTICES.md','ASSET-LICENSE.md','CETO-MIT-NOTICE.txt'):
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
