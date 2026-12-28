"""Lossless, separately-deflated pages: no whole-bank decompress at runtime.
Input is an independent offline bake (pc4 + .hull). Package also includes frozen output."""
from pathlib import Path
import hashlib,struct,zlib,sys,json
R=Path(__file__).resolve().parents[1]
src=Path(sys.argv[1]).resolve()
L=64*64*48*4
for tier,N in [('HQ',128),('Low',80)]:
 base=(Path(sys.argv[2]).resolve() if len(sys.argv)>2 else R/'assets/hot44')/tier
 base.mkdir(parents=True,exist_ok=True)
 index=bytearray(struct.pack('<4i',0x34425846,1,N,18))
 with (base/'pages.bin').open('wb') as blob:
  for s,name in enumerate(('Small','Medium','Large')):
   for id in range(6):
    key=f'{tier}-{name}-{id:02}'
    with (src/'bake64'/f'{key}.pc4').open('rb') as f:
     h=struct.unpack('<10i',f.read(40));magic,v,nx,ny,nz,groups,sz,seed,n,nt=h
     assert (magic,v,nx,ny,nz,sz,seed,n)==(0x34434C50,1,64,64,48,s,id,N) and nt==groups*3+1
     ts=f.read(4*nt);index+=struct.pack('<3i',s,id,nt)+ts
     hull=(src/'coverage'/f'{key}.hull').read_bytes()
     assert struct.unpack('<4i',hull[:16])==(0x314C5548,1,nt,8) and hull[16:16+4*nt]==ts and len(hull)==16+4*nt+nt*16*32
     index+=hull[16+4*nt:]
     for i in range(groups):
      raw=f.read(L);assert len(raw)==L
      co=zlib.compressobj(3,zlib.DEFLATED,-15)
      data=co.compress(raw)+co.flush();assert raw==zlib.decompress(data,-15)
      index+=struct.pack('<2i',blob.tell(),len(data))+hashlib.sha256(raw).digest();blob.write(data)
     assert not f.read(1)
 (base/'pages.idx').write_bytes(index)
 print(tier,[(p.name,p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest()) for p in sorted(base.iterdir())], flush=True)
