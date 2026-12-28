"""Deform the 2c folds inside each original key, keeping all times and the advancing bulk.
The grid is material-local. The angular offset is fixed per variant and never faces the camera.
"""
from pathlib import Path
from register import cfg,O,register
import numpy as np
import argparse
import json, struct,hashlib
W=O/'work'
def sm(a,b,x):
    t=np.clip((x-a)/(b-a),0,1)
    return t*t*(3-2*t)
def read(b,n):
    v=bytearray();i=0
    while i<len(b):
        cmd=b[i];i+=1;size=((cmd&127)+1)*4
        if cmd<128:v+=b[i:i+size];i+=size
        else:v+=bytes(size)
    assert i==len(b) and len(v)==4*n**3
    return np.frombuffer(v,'u1').reshape(n,n,n,4)
def encode(v):
    a=v.reshape(-1,4);nonzero=np.any(a,axis=1)
    boundaries=np.r_[0,np.flatnonzero(nonzero[:-1]!=nonzero[1:])+1,len(a)]
    data=bytearray()
    for j,k in zip(boundaries[:-1],boundaries[1:]):
        for p in range(j,k,128):
            length=min(k-p,128);data.append(length-1+(0 if nonzero[p] else 128))
            if nonzero[p]:data.extend(a[p:p+length].tobytes())
    return data
def interp(src,x,y,z):
    n=len(src);v=np.zeros_like(src,dtype='f')
    x,y,z=[np.clip((a+1)*(.5*(n-1)),0,n-1) for a in (x,y,z)]
    a,b,c=[l.astype('i') for l in (x,y,z)]
    for k in [0,1]:
        for j in [0,1]:
            for i in [0,1]:
                f=(z-c if k else 1-(z-c))*(y-b if j else 1-(y-b))*(x-a if i else 1-(x-a))
                v+=src[np.minimum(c+k,n-1),np.minimum(b+j,n-1),np.minimum(a+i,n-1)]*f[...,None]
    return v
def fold(src,t,ver,grade):
    n=len(src);age=t/[1.,.79,.59][grade]
    power=sm(.11,.49,age)
    if power<.00001 or not src.any():return src
    z,y,x=np.mgrid[-1:1:complex(n),-1:1:complex(n),-1:1:complex(n)].astype('f')
    s=np.sin; c=np.cos; phi=[1.57,4.06,-.47][ver]
    roll=[.27,-.39,.48][ver]
    # Do not spin the rising trajectory. The rotation is about the moving local core.
    d=src[...,0].astype('f')
    center_x=(d*x).sum()/max(d.sum(),1.)
    center_y=(d*y).sum()/max(d.sum(),1.)
    u=x-center_x;v=y-center_y
    drift=.55*np.log1p(age)
    # Rotate about the centroid without rotating back near the edges.
    # A second root of the old spatial mapping could leave an isolated rim.
    k=power
    rim=1-sm(.805,.985,np.maximum(abs(y),abs(x)))
    fade=1-power*(1-rim)
    axial=1-sm(.69,.98,abs(z))
    cap=sm(-.2,.5,z)
    theta=k*(roll*(.72+.26*cap)+.19*s(4.2*z+phi+drift))
    X=u*c(theta)-v*s(theta)+center_x
    Y=u*s(theta)+v*c(theta)+center_y
    a=s(4.74*X+3.25*Y+3.7*z+phi+drift)
    b=c(3.45*Y-3.84*z+.95*a+phi*1.36+.34*drift)
    e=s(5.3*z+4.7*X-2.8*Y+.87*b-phi-.61*drift)
    fine=s(9.2*X+7.3*Y+3*z+a+1.11*phi)*c(7.7*Y-8.3*z+1.25*e)
    # Different crown notches and strips of thinning wake. Axial deformation is mild.
    ridge=.055*a+.048*b+.020*fine
    xx=X+k*(.064*b+.026*e+.018*fine+u*ridge)
    yy=Y+k*(.089*e-.039*a-.021*fine+v*ridge)
    zz=z+axial*k*((.056*b-.032*a+.013*fine)*(.4+.6*cap)+.036*v*s(phi*1.2))
    if ver==0:
        # Bow out the centre of the advancing cap and roll the shoulders
        # behind it. Keep the root and the later mushroom trajectory intact.
        blend=sm(.14,.375,age)*(1-sm(.475,1.31,age))
        tip=blend*sm(.015,.51,z)
        dy=v-.112-.035*a
        radius=np.sqrt((u+.045*b)**2+dy**2)
        core=1-sm(.05,.74,radius)
        heel=sm(.39,.83,-v)
        rim=sm(.37,.89,radius)
        brow=np.exp(-6.8*(u+.077)**2-23*(v-.318-.048*e)**2)
        advance=(.102*core+.024*e+.059*sm(-.17,.32,v)+.020*fine+.090*brow)*(1-sm(.76,.99,z))
        zz+=tip*(.049*rim+.069*heel-advance)
        yy+=tip*(.032*rim*v-.052*heel)
        xx+=tip*.038*rim*u
    dst=interp(src,xx,yy,zz)
    if ver==0:
        pocket=sm(.1,.49,abs(u))*(1-sm(.31,.70,abs(v))) * (1-sm(.41,.67,age))
        dst*=(1-tip*((.29*heel+.105*rim)*sm(.36,.79,z)+.34*pocket))[...,None]
    dst*=(fade*(1-sm(.915,.999,np.maximum(abs(xx),abs(yy)))))[...,None]
    # Compensate resampling across thin edges. Optical channels stay premultiplied.
    mag=dst[...,:2].max(-1)
    light=dst[...,2:]/np.maximum(1.,mag[...,None])
    thin=1-sm(29,142,dst[...,0])
    dst[...,0]*=1+k*((.24*e+.18*b+.21*fine)*(.36+.64*thin)+.08*(1-thin))
    dst[...,1]*=1+k*(.07*a+.05*fine)
    dst[...,:2]=np.clip(dst[...,:2],0,255)
    light[...,0]+=k*(.089*b+.046*fine)
    dst[...,2:]=np.clip(light,0,1)*dst[...,:2].max(-1)[...,None]
    return np.rint(dst).clip(0,255).astype('u1')
def build(only_3c=False):
    W.mkdir(exist_ok=True)
    log=O/'review/smoke.json'
    report=json.loads(log.read_text()) if only_3c and log.is_file() else {}
    for name in ('large','medium','small'):
        grade=['large','medium','small'].index(name)
        f='muzzle_'+name+'_512.nfxv'
        src=O.parent/'cache1_2c/assets/runtime-art'/f
        meta=register(src,W/f);blob=(W/f).read_bytes()
        n=meta['dim'];count=meta['keys'];base=16+count*36
        for edition,label in enumerate(['3c','3cc','3ccc']):
            if only_3c and edition:continue
            art=O.parent/('cache1_'+label)/'art/runtime-art';art.mkdir(parents=True,exist_ok=True)
            header=bytearray(blob[:16]);body=bytearray();changed=0
            for key in struct.iter_unpack('<7fII',blob[16:base]):
                raw=blob[base+key[-2]:base+key[-2]+key[-1]]
                old=read(raw,n)
                new=fold(old,key[0],edition,grade)
                if not np.array_equal(old,new):
                    changed+=1
                    raw=encode(new)
                    assert np.array_equal(read(raw,n),new)
                header.extend(struct.pack('<7fII',*key[:7],len(body),len(raw)));body.extend(raw)
            for j in range(count):
                assert header[16+36*j:44+36*j]==blob[16+36*j:44+36*j]
            output=header+body
            (art/f).write_bytes(output)
            report[label+'/'+name]=dict(keys=count,changed=changed,seconds=meta['seconds'],dim=n,original2c=meta['original_sha256'],sha256=hashlib.sha256(output).hexdigest())
            print(label,name,changed,flush=True)
    (O/'review').mkdir(exist_ok=True)
    (O/'review/smoke.json').write_text(json.dumps(report,indent=2))
if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('--only-3c',action='store_true')
    build(ap.parse_args().only_3c)
