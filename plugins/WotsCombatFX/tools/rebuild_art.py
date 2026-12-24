"""Optional lossless source verification. Pillow 13.0.0 / NumPy 2.5.5. No previous checkout or original game assets.
Encode the three original local RGBA sheets sets; compare every rebuilt runtime byte with the canonical compressed art inputs.
Uses a disposable per-kind directory so it does not leave another 250 MiB of uncompressed artwork behind."""
from pathlib import Path
import hashlib,struct,sys,zipfile,tempfile
from PIL import Image
import numpy as np
from encode_bc3 import encode
R=Path(__file__).resolve().parents[1]
def main():
 tmp=R/'obj';tmp.mkdir(exist_ok=True)
 for tile in (256,512):
  with zipfile.ZipFile(R/'assets'/'runtime-art'/f'{tile}.zip') as original:
   for kind in ('Shell','Bomb','Heavy'):
    with tempfile.TemporaryDirectory(dir=tmp,prefix='art-') as t:
     out=Path(t).resolve();assert out.parent==tmp.resolve() and out.name.startswith("art-");encode(R/'assets'/'Flipbooks'/kind,out,tile)
     lay=(out/'layout.nfx').read_bytes();sig,w,h,n,*_=struct.unpack('<4s6i3f',lay[:40]);bounds=bytearray(b'NFB1'+struct.pack('<II',tile,n))
     for j in range((n+31)//32):
      page=(out/f'{j:02}.bc3').read_bytes();a=np.asarray(Image.frombytes('RGBA',(w,h),page,'bcn',(3,'DXT5')))[:,:,3]
      for k in range(min(32,n-j*32)):
       x=k%8*tile;y=(3-k//8)*tile;cell=a[y:y+tile,x:x+tile];yy,xx=np.nonzero(cell)
       v=(0,0,0,0) if not len(xx) or np.count_nonzero(cell>=8)<2 else (max(0,int(xx.min())-1),max(0,int(yy.min())-1),min(tile,int(xx.max())+2),min(tile,int(yy.max())+2))
       bounds.extend(struct.pack('<4H',*v))
     (out/'bounds.nfx').write_bytes(bounds)
     for file in out.iterdir():
      assert file.read_bytes()==original.read(kind+'/'+file.name),f'{tile}/{kind}/{file.name}'
     print(f'{tile}/{kind} verified: all regenerated pages, layout, frame bounds match',flush=True)
if __name__=='__main__':main()
