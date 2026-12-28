"""Cache1_2c original art direction. No reference images are read, sampled or redistributed.
All art coordinates below are local to the stylized 3D cloud, independent of viewer.
Specifically an art layer: no emitter, gameplay or lighting-ownership decisions.""" 
from pathlib import Path
import numpy as np,struct,hashlib,re,json
O=Path(__file__).resolve().parents[1];A=O/'assets'/'runtime-art';S=O/'sources';V=O/'review';N=48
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
def readfield_context():
 # Load the 1_1 artwork projection recipe only, with this project's local source folder.
 # It supplies original user-owned internal folds; intentional new composition is authored here.
 src=(S/'bake_1_1.py').read_text(encoding='utf-8-sig').split("a=unpack('muzzle_pyro_512.bc3'")[0]
 ctx={'__file__':str(O/'reproduce'/'sculpt.py')};exec(compile(src,'1_1_projection','exec'),ctx)
 return ctx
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
 ctx=readfield_context();x,y,z=ctx['x'],ctx['y'],ctx['z'];base=ctx['field'];cov=ctx['unpack']('muzzle_pyro_512.bc3',2048,2048)
 out=V/'field';out.mkdir(exist_ok=True,parents=True)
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
def fetch(c,z,y,x):
 n=len(c); zz=np.clip(z,0,n-1);yy=np.clip(y,0,n-1);xx=np.clip(x,0,n-1)
 zi,yi,xi=map(lambda v:v.astype('i'),(zz,yy,xx));tz,ty,tx=zz-zi,yy-yi,xx-xi
 result=np.zeros_like(c,dtype='f')
 for dz in (0,1):
  for dy in (0,1):
   for dx in (0,1):
    w=(tz if dz else 1-tz)*(ty if dy else 1-ty)*(tx if dx else 1-tx)
    result+=c[np.minimum(zi+dz,n-1),np.minimum(yi+dy,n-1),np.minimum(xi+dx,n-1)]*w[...,None]
 return result
def dec(payload,n):
 a=np.zeros((n**3,4),dtype='B');i=j=0
 while i<len(payload):
  cmd=payload[i];i+=1;cnt=(cmd&127)+1
  if cmd<128:a[j:j+cnt]=np.frombuffer(payload,dtype='B',count=cnt*4,offset=i).reshape(cnt,4);i+=cnt*4
  j+=cnt
 assert j==n**3 and i==len(payload);return a.reshape(n,n,n,4)
def enc(v):
 a=v.reshape(-1,4);nz=np.any(a,axis=1);br=np.r_[0,np.flatnonzero(nz[1:]!=nz[:-1])+1,len(a)]
 out=bytearray()
 for i,j in zip(br[:-1],br[1:]):
  for st in range(i,j,128):
   cnt=min(j-st,128);out.append(cnt-1+(0 if nz[st] else 128))
   if nz[st]:out.extend(a[st:st+cnt].tobytes())
 return out
def nfvalues(v,t,grade):
 n=v.shape[0];z,y,x=np.mgrid[-1:1:complex(n),-1:1:complex(n),-1:1:complex(n)].astype('f')
 phase=t/(1. if grade=='large' else .77 if grade=='medium' else .63);gain=1-smooth(.38,.89,phase)
 if gain<1e-6:return v
 a,b,c,f,lip,seam,shape,rad=field_parts((z,y,x),phase,False)
 # Sculpt the transitional smoke in its own paired moving frame. Limited displacements;
 # do not translate the plume, change bounds, timestamps, or late simulation/spline.
 grow=smooth(.014,.17,phase);q=gain*grow
 pinch=.65*a+.44*b+.28*c
 edge=smooth(.23,.88,np.maximum(np.maximum(abs(x),abs(y)),abs(z)*.72))
 ds=.103*pinch+.035*f-.043*seam
 xx=x*(1-q*edge*ds)-.050*q*np.sin(3.1*y+2.9*z+.9*b)
 yy=y*(1-q*edge*ds)-.068*q*np.sin(4.5*z-1.3*x+1.2*a)
 zz=z*(1-.58*q*edge*ds)-.038*q*np.sin(3.6*x-1.4*y+1.1*b)
 vv=fetch(v,(zz+1)*(n-1)*.5,(yy+1)*(n-1)*.5,(xx+1)*(n-1)*.5)/255.
 den,hot=vv[...,0],vv[...,1]; old=np.maximum(den,hot)
 lighting=np.clip(vv[...,2:]/np.maximum(old,1/255)[...,None],0,1)
 low=1-smooth(.15,.61,den); feather=np.clip(.43+.23*a+.17*b+.15*c+.12*f,.22,.97)
 # Soften the thin, dark veil locally. Leave thick charcoal creases in the crown.
 dd=den*(1-q*low*(1-feather))*(1+.065*q*(lip-.40)*smooth(.14,.50,den))
 hh=hot*(1+q*(.22*lip-.20*seam+.062*a)*smooth(.09,.49,hot))
 vv[...,0]=np.clip(dd,0,1);vv[...,1]=np.clip(hh,0,1)
 lighting[...,0]=np.clip(lighting[...,0]+.065*q*(lip-.85*seam)*smooth(.04,.43,den)+.045*q*low*lip,0,1)
 vv[...,2:]=lighting*np.maximum(vv[...,0],vv[...,1])[...,None]
 # Exactly empty surrounding reference cells: no crop-box silhouette.
 guard=1-smooth(.91,.994,np.maximum(np.maximum(abs(x),abs(y)),abs(z)))
 vv*=(1-q+q*guard)[...,None]
 return np.uint8(np.rint(255*np.clip(vv,0,1)))
def nfx():
 audit={}
 for src in sorted(S.glob('*.nfxv')):
  blob=src.read_bytes();magic,n,cnt,stop=struct.unpack_from('<4sIIf',blob);assert magic==b'NFV1'
  off=16+36*cnt;hdr=bytearray(blob[:16]);pay=bytearray();meta=[]
  for head in struct.iter_unpack('<7fII',blob[16:off]):
   t,*_,start,size=head;raw=blob[off+start:off+start+size];grade=src.name.split('_')[1]
   if t<(.89 if grade=='large' else .89*.77 if grade=='medium' else .89*.63):
    dat=dec(raw,n);new=nfvalues(dat,t,grade)
    out=enc(new) if not np.array_equal(dat,new) else raw
    assert np.array_equal(dec(out,n),new);meta.append([round(t,3),bool(bytes(out)!=raw)])
   else:out=raw;meta.append([round(t,3),False])
   hdr.extend(struct.pack('<7fII',*head[:7],len(pay),len(out)));pay.extend(out)
  out=bytes(hdr+pay);(A/src.name).write_bytes(out);audit[src.name]=meta
  f=O/'src'/'Cache1Library.cs';text=f.read_text(encoding='utf-8-sig');pat=r'(case "'+re.escape(src.name)+r'":return ")[a-f0-9]{64}(";)'
  text,nsub=re.subn(pat,lambda m:m[1]+hashlib.sha256(out).hexdigest()+m[2],text);assert nsub==1
  f.write_text(text,encoding='utf-8')
 return audit
if __name__=='__main__':
 import sys
 if '--smoke-only' in sys.argv:print(nfx())
 else:
  stages={'early_alpha_ratio':rawfields(),'smoke_keys':nfx()}
  (V/'proof/field-audit.json').write_text(json.dumps(stages,indent=1));print('Built original crown/ribbon sculpture from user-owned baseline; no reference frames read.')
