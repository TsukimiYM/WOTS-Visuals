"""Build release ZIPs from package-local sources; verify the selected art, paths and hashes."""
from pathlib import Path
import hashlib,json,zipfile,os
root=Path(__file__).resolve().parents[1]
repo=root/'licenses'
folder='NavalFX'
display='WotsCombatFX-cache4_4'
version=(root/'VERSION').read_text().strip()
dist=root/'dist'
def sha(b):return hashlib.sha256(b).hexdigest()
def checked(z,name,data):
    item=zipfile.ZipInfo(folder+'/'+name,(2000,1,1,0,0,0));item.create_system=3;item.external_attr=0o100644<<16;item.compress_type=zipfile.ZIP_DEFLATED
    z.writestr(item,data)
locks=json.loads((root/'tools/payload-lock.json').read_text())
primary=json.loads((root/'docs/cache4_3c-identity.json').read_text())
assert sha((root/'src/C2Plume.cs').read_bytes())==primary['script_sha256']
for n,d in primary['payload_sha256'].items():assert sha((root/'assets/cache4_3c'/n).read_bytes())==d
assert primary['payload_sha256']['navalfx_cache4_3c.bundle'].upper() in (root/'src/CachePlume.cs').read_text()
freeze=json.loads((root/'docs/cache4_4-identity.json').read_text(encoding='utf8'))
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
    # V12C1 retained art is byte-checked against its complete published art lock above.
    for n in list(contents):
        if any(k.lower() in n.lower() for k in ('AirSteepVol','AirShallowVol','MuzzleLargeVol','MuzzleMediumVol','MuzzleSmallVol')):
            del contents[n]
    for n in ('navalfx_cache4_3c.bundle','roll80.rgba' if tile==256 else 'roll128.rgba'):
        contents[f'Cache4_3c/{tile}/{n}']=(root/'assets/cache4_3c'/n).read_bytes()
    for n,p in [('navalfx_hot44.bundle',root/'assets/hot44/navalfx_hot44.bundle')]+[(n,root/'assets/hot44'/tier/n) for n in ('pages.idx','pages.bin')]:
        contents[f'Cache4_4/{tile}/{n}']=p.read_bytes();assert sha(contents[f'Cache4_4/{tile}/{n}'])==freeze[tier][n]
    h=json.loads((root/'docs/cache1-2ccc-identity.json').read_text())
    for name,info in h.items():
        b=(root/info['source']).read_bytes();assert sha(b)==info['sha256'],name
        contents[f'Cache1/{tile}/{name}']=b
    four=json.loads((root/'docs/four-release-assets.json').read_text(encoding='utf8'))
    for n,expected in four.items():
        p=root/'assets/four'/(('bundles/'+n) if n.endswith('.bundle') else n)
        v=p.read_bytes();assert sha(v)==expected,n
        contents[f'Cache1/{tile}/Four/{n}']=v
    for n in ('LICENSE','LICENSE-EXCEPTION.md','THIRD-PARTY-NOTICES.md','ASSET-LICENSE.md','CETO-MIT-NOTICE.txt'):
        contents['licenses/'+n]=(repo/n).read_bytes()
    contents['OCEAN_API.md']=(root/'docs/OCEAN_API.md').read_bytes()
    contents['INSTALL.md']=(root/'INSTALL.md').read_bytes()
    dest=display+'-'+version+('-'+tier if tier else '')+'.zip'
    contents['MANIFEST.sha256']=(''.join(sha(v)+'  '+k+chr(10) for k,v in sorted(contents.items()))).encode()
    out=root/'delivery'/dest
    tmp=out.with_suffix('.tmp')
    with zipfile.ZipFile(tmp,'w') as z:
        for k,b in sorted(contents.items()):checked(z,k,b)
    with zipfile.ZipFile(tmp) as z:
        if z.testzip() or z.namelist()!=[folder+'/'+k for k in sorted(contents)]:raise ValueError('ZIP structure')
        if any(z.read(folder+'/'+k)!=b for k,b in contents.items()):raise ValueError('ZIP verification')
    os.replace(tmp,out)
    digest=sha(out.read_bytes())
    ((root/'delivery')/(dest+'.sha256')).write_bytes((digest+'  '+dest+chr(10)).encode('ascii'))
    print(digest,out.name)
