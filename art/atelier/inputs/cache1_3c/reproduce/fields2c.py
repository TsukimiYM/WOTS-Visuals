# Frozen Cache1_2c axial and lobe field generator
from pathlib import Path
from PIL import Image
import numpy as np,struct,io,json
O=Path(__file__).resolve().parents[1]; A=O/'art/runtime-art';D=O/'work';D.mkdir(exist_ok=True)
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

def smooth(a,b,x):
 t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def chisel(x,y,z,phase=0.,ax=False):
 # Biased large shoulders, a non-repeating saddle and a second, narrower curl.
 # Compact, smooth functions --> no periodic exploding or inverted specks.
 si=np.sin; co=np.cos
 bend=.32*si(2.9*z+1.05*x+.48*phase)+.15*si(3.7*y-1.8*z)
 a=si(3.85*x-2.7*y+1.65*z+1.18*bend+.36*phase)
 b=co(3.15*y+2.58*z+.85*x+1.10*bend-.30*phase)
 c=si(5.90*z-2.3*x+3.45*y+1.16*a+.28*phase)
 fine=si(8.85*y+4.4*z-4.20*x+1.64*b)*co(7.9*x-5.55*z+1.1*c)
 return a,b,c,fine
def field_parts(coords,phase,ax):
 z,y,x=coords
 a,b,c,f=chisel(x,y,z,phase,ax)
 # A broad asymmetric crown with an oblique saddle; secondary lips vary with azimuth,
 # never screen-space. Preserve a substantial axial spine all the way to the mount.
 rad=np.sqrt((x*(1.00 if ax else .98))**2+(y*1.015)**2+(z*(.97 if ax else 1.00))**2)
 broad=.55*a+.44*b+.37*c
 litlip=np.exp(-((c+.28*a-.1)/.37)**2)
 recess=np.exp(-((.72*a-.44*b+.36*c-.23)/.24)**2)
 support=1-smooth(.675,1.005,rad-.112*broad-.056*f+.061*recess)
 neck=1-smooth(.23,.66,np.sqrt(x*x+y*y))
 if ax:support=np.maximum(support,.89*neck*(1-smooth(.70,.99,np.abs(z))))
 # Both banks are encoded with a transparent guard; a shader intersecting the unit
 # sphere cannot crop material, even where the asymmetric lobes crown the proxy.
 guard=1-smooth(.942,.992,np.sqrt(x*x+y*y+z*z))
 return a,b,c,f,litlip,recess,support*guard,rad
def rawfields():
 base=field;cov=unpack('muzzle_pyro_512.bc3',2048,2048)
 out=D;out.mkdir(exist_ok=True,parents=True)
 stats=[]
 for bank,key in [(0,'axial'),(32,'lobes')]:
  ax=not bank
  with (out/(key+'.raw')).open('wb') as file:
   for i in range(32):
    j=bank+i;tile=cov[j//8*256:(j//8+1)*256,j%8*256:(j%8+1)*256];orig=base(tile,ax).astype('f')/255.
    phase=i/31.;a,b,c,f,ridge,seam,shape,rad=field_parts((z,y,x),phase,ax)
    # Original alpha had its own near-sphere taper. Extrapolate only within its
    # guarded support. This redistributes the rim rather than multiplying a fade twice.
    legacy=1-smooth(.758,.995,np.sqrt(x*x+y*y+z*z));unroll=1/np.maximum(.115,legacy)
    al=np.clip(orig[...,3]*unroll,0,1);soot=np.clip(orig[...,1]*unroll,0,1)
    soft=np.clip(.95+.16*(.54*a+.28*b+.35*f)+.075*ridge-.15*seam,.68,1.2)
    if ax: soft=.35+.65*soft
    new=orig.copy();new[...,3]=np.clip(al*shape*soft,0,1)
    new[...,1]=np.clip(soot*shape*(.93-.20*seam+.11*ridge),0,1)
    # Preserve discrete warm internal ridges and adjoining orange valleys. Not a blur.
    t=orig[...,0];strength=smooth(.16,.74,al)*(.45+.55*(1-smooth(.70,.99,rad)))
    new[...,0]=np.clip(t+strength*((.083 if ax else .148)*ridge-(.083 if ax else .164)*seam+
                                (.035*a+.019*f)*smooth(.28,.85,t)),0,1)
    new[...,2]=np.clip(orig[...,2]+.058*(ridge-seam)*strength,0,1)
    new=np.uint8(np.rint(255*new));file.write(new[:1].tobytes()+new.tobytes()+new[-1:].tobytes())
    if i in (2,8,16):stats.append([key,i,round(float(np.sum(new[...,3]>40)/max(1,np.sum(orig[...,3]>40/255))),3)])
 return stats

if __name__=="__main__": rawfields()
