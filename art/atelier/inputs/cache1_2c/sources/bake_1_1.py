from pathlib import Path
from PIL import Image
import numpy as np,struct,io,json
O=Path(__file__).resolve().parents[1]; A=O/'assets/runtime-art';D=O/'review/field';D.mkdir(exist_ok=True)
N=48;PAD=N+2
def unpack(n,w,h):
 raw=(A/n).read_bytes()
 v=[124,0x00081007,h,w,len(raw),0,1]+[0]*11+[32,4,struct.unpack('<I',b'DXT5')[0],0,0,0,0,0]+[0x1000,0,0,0,0]
 assert len(v)==31
 return np.asarray(Image.open(io.BytesIO(b'DDS '+struct.pack('<31I',*v)+raw)).convert('RGBA'),dtype=np.float32)[::-1,:,:].copy()/255
def clamp(x):return np.clip(x,0,1)
def sm(a,b,x):
 t=clamp((x-a)/(b-a));return t*t*(3-2*t)
def sample(tile,u,v):
 h,w,_=tile.shape;x=clamp(.5+.495*u)*(w-1);y=(1-clamp(.5+.495*v))*(h-1)
 ix=x.astype(int);iy=y.astype(int);tx=(x-ix)[...,None];ty=(y-iy)[...,None]
 return (tile[iy,ix]*(1-tx)+tile[iy,np.minimum(ix+1,w-1)]*tx)*(1-ty)+(tile[np.minimum(iy+1,h-1),ix]*(1-tx)+tile[np.minimum(iy+1,h-1),np.minimum(ix+1,w-1)]*tx)*ty
z,y,x=np.meshgrid(np.linspace(-1,1,N,dtype='f'),np.linspace(-1,1,N,dtype='f'),np.linspace(-1,1,N,dtype='f'),indexing='ij')
NOISE={}
def field(tile,axial):
 # Spatially fixed smooth correlated noise, not a camera-space texture.
 # Warps and dark seams stay at the same coordinates in all six orbit views.
 def noise(seed,k):
  if (seed,k) in NOISE:return NOISE[(seed,k)]
  r=np.random.default_rng(seed).random((k,k,k)).astype('f')
  zz=(z+1)*(k-1)*.5;yy=(y+1)*(k-1)*.5;xx=(x+1)*(k-1)*.5
  iz,iy,ix=zz.astype(int),yy.astype(int),xx.astype(int)
  tz,ty,tx=zz-iz,yy-iy,xx-ix
  tz=tz*tz*(3-2*tz);ty=ty*ty*(3-2*ty);tx=tx*tx*(3-2*tx)
  val=np.zeros_like(x)
  for a in (0,1):
   for b in (0,1):
    for c in (0,1):
     val+=r[np.minimum(k-1,iz+a),np.minimum(k-1,iy+b),np.minimum(k-1,ix+c)]*(tz if a else 1-tz)*(ty if b else 1-ty)*(tx if c else 1-tx)
  NOISE[(seed,k)]=val
  return val
 base=noise(101,6);mid=noise(66,11);fine=noise(92,21)
 dx=.19*(base-.5)+.09*(mid-.5);dy=.18*(noise(202,8)-.5)+.07*(noise(332,16)-.5);dz=.18*(noise(303,7)-.5)+.06*(fine-.5)
 X,Y,Z=x+dx,y+dy,z+dz
 # Each of three projections is static in emitter-local 3D. Projection weights
 # depend on local position, NEVER viewing direction. Different atlas coordinates
 # shape the volume interior and different edges. There are no flat planes.
 if axial:
  p=sample(tile,Z,Y);q=sample(tile,Z,-X);b=sample(tile,Z,.707*Y+.707*X)
 else:
  p=sample(tile, .96*X+.28*Z, Y+.15*Z)
  q=sample(tile, .93*Z-.28*X, Y-.13*X)
  b=sample(tile, .82*X-.32*Y+.25*Z, .93*Z+.29*Y)
 a=np.stack([p[...,3],q[...,3],b[...,3]],axis=-1)
 # Fixed variation between the three projected source textures. A geometric
 # envelope removes unbounded projection tails, not the internal flame folds.
 if axial:
  w1=.25+.25*sm(-.8,.8,y);w2=.25+.25*sm(.8,-.8,x)
 else:
  w1=.25+.26*sm(-.6,.7,z);w2=.25+.25*sm(.7,-.6,x)
 w3=1-w1-w2;w=np.stack([w1,w2,w3],axis=-1)
 values=np.stack([p,q,b],axis=-2)
 weighted=(values*w[...,None]).sum(-2)
 # Fire density has the source's deep creases and real interior. No hard axis
 # gates. Preserve a few hot lobes rather than average down to a blurry sphere.
 strength=(a*w).sum(-1)
 rich=np.sqrt(clamp(a.max(-1)*strength));rad=np.sqrt(x*x+y*y+z*z)
 support=1-sm(.76+.08*(base-.5),1.0,rad)
 warped=.83+.31*sm(.21,.78,.62*base+.28*mid+.10*fine)
 weighted[...,3]=clamp(rich*support*warped)
 weighted[...,1]=clamp(weighted[...,1]*support)
 # Temperatures keep the original blackbody drive but retain bright volume
 # pockets with enough contrast to be visible as the camera moves around them.
 temp=values[...,0]
 # The brightest original folds survive in the 3D interior; preserve hot
 # white crests and orange seams rather than blur them by averaging.
 hotspot=np.max(temp,axis=-1)
 t=.40*weighted[...,0]+.60*hotspot
 seam=sm(.15,.75,.55*base+.35*mid+.10*fine)
 weighted[...,0]=clamp(t+(.11+.20*sm(.22,.82,t))*(seam-.42)+.12*(t-.50))
 return np.round(clamp(weighted)*255).astype('B')
a=unpack('muzzle_pyro_512.bc3',2048,2048)
ims=[]
for bank,k in [(0,'axial'),(32,'lobes')]:
 pth=D/f'{k}.raw'
 with pth.open('wb') as f:
  for i in range(32):
   j=bank+i;row=j//8;col=j%8;tile=a[row*256:(row+1)*256,col*256:(col+1)*256,:]; v=field(tile,bank==0)
   # Replicated endpoint planes guarantee fully local interpolation at all 32 keys.
   f.write(v[:1].tobytes());f.write(v.tobytes());f.write(v[-1:].tobytes())
   if i in [0,4,8,16,24,31]:ims.append(Image.fromarray(np.uint8(tile*255)).resize((128,128)))
out=Image.new('RGBA',(768,256))
for i,im in enumerate(ims):out.paste(im,(i%6*128,i//6*128))
out.save(D/'atlas.png')
print('Baked',N,2*32*PAD*N*N*4,'bytes')
