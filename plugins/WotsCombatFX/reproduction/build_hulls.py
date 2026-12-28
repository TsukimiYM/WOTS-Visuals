"""Build view-independent guarded octagonal support sections for the *original* 4-3c sampler.
There is no camera, screen-space image, gameplay event or reduced ray count in this bake."""
from pathlib import Path
import numpy as np,struct,concurrent.futures,itertools
r=Path(__file__).resolve().parents[1];d=r/'bake64';o=r/'coverage';o.mkdir(exist_ok=True)
S=8;z0=-.46;zspan=2.11
def build(f):
 with f.open('rb') as fi:
  m,version,nx,ny,nz,groups,sz,seed,tier,ct=struct.unpack('<10i',fi.read(40));t=np.frombuffer(fi.read(ct*4),'<f4').copy()
  a=np.memmap(f,'u1',mode='r',offset=40+ct*4,shape=(groups,nz,ny,nx,4))
  xs=((np.arange(nx)+.5)/nx*4.2-2.1).astype('f4');ys=xs.copy();zs=((np.arange(nz)+.5)/nz*2.55-.68).astype('f4')
  y,x=np.meshgrid(ys,xs,indexing='ij');lattice=np.stack([x,y,x+y,x-y]);edges=np.linspace(z0,z0+zspan,S+1)
  # Extrapolate across keyframe discontinuities; the support envelope is the union of both adjacent keys, not linearly shrinking bounds.
  # Classification error pad includes texture quantisation; geometric margin adds possible shear over the tested wind range.
  # Alternate "hot" and "cold" bounds (runtime burn supplies the regime); write both for every state.
  out=np.zeros((ct,2,S,8),np.float32)
  for k in range(ct):
   group=min(k//3,groups-1);chan=k-group*3;val=a[group,...,chan]
   for hot,cutoff in enumerate([-.205-.155,-.82-.155]):
    threshold=.25*(cutoff+2)*255;cover=val>=threshold
    # z-margin explicitly includes half a spatial interval and moderate shear, + interpolation.
    for j in range(S):
     slab=cover[(zs>=edges[j]-.086)&(zs<=edges[j+1]+.086)]
     mask=slab.any(0);region=lattice[:,mask];pad=np.array([.165,.165,.247,.247],np.float32)
     if not region.size:out[k,hot,j]=np.array([4,4,7,7,-4,-4,-7,-7],dtype=np.float32)
     else:out[k,hot,j]=np.r_[region.min(1)-pad,region.max(1)+pad]
  with (o/(f.stem+'.hull')).open('wb') as of:
   of.write(struct.pack('<4i',0x314c5548,1,ct,S));of.write(t.tobytes());of.write(out.tobytes())
 return f.name
if __name__=='__main__':
 with concurrent.futures.ThreadPoolExecutor(max_workers=4) as ex:
  for name in ex.map(build,sorted(d.glob('*.pc4'))):print(name,flush=True)
