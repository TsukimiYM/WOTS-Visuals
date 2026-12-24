"""C5 offline game artwork. No simulation. Only transforms existing baked art, retimes
NFV1 keyframes and gives the original distinct smaller smoke designs the C4-style folds.
Python + NumPy. Build normally; --check reconstructs in memory and compares every output."""
from pathlib import Path
import argparse, hashlib, json
import numpy as np
from codec import H,F,parse,pack,sample,smooth
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'assets/runtime-art'
# Hand-authored display timeline; reference is the visual beat, not real-world measurements.
TIMES={
'large': ([0,.083,.167,.208,.250,.312,.375,.458,.542,.626,.756,.891,1.423,2.506,3.620,5.345,7.6],
          [0,.083,.167,.275,.400,.500,.590,.680,.770,.850,1.02,1.12,1.55,3.7,6.0,8.6,12.0]),
'medium':([0,.062,.125,.167,.208,.250,.312,.375,.458,.542,.667,1.083,1.875,3.0,4.25],
          [0,.068,.190,.265,.380,.460,.570,.660,.760,.850,.960,1.35,2.8,4.9,7.2]),
'small': ([0,.042,.062,.083,.104,.125,.167,.208,.250,.312,.458,.667,1.2,2.0,2.75],
          [0,.042,.086,.125,.175,.255,.350,.440,.510,.590,.740,1.0,2.2,3.6,5.15])
}
ART={
 'medium': {'scale':[2.38,2.38,2.38],'first':.13,'full':.53,'driftStart':.55,'driftEnd':3.94,'drift':[.41,.29,.20],'folds':4,'stop':4.25},
 'small': {'scale':[1.96,1.96,2.08],'first':.10,'full':.34,'driftStart':.36,'driftEnd':2.55,'drift':[.25,.20,.16],'folds':3,'stop':2.75}}
def sha(b):return hashlib.sha256(b).hexdigest()
def time(t,family,last):
    if last:return TIMES[family][1][-1]
    return float(np.interp(t,*TIMES[family]))
def smoke(t,lo,sz,old,family):
    cfg=ART[family];scale=np.array(cfg['scale']);lo,sz=lo*scale,sz*scale
    u=float(smooth(cfg['driftStart'],cfg['driftEnd'],t))
    # Local picture-space drift; preserve early positions and glow, later animate silhouette.
    lo=lo+np.array(cfg['drift'])*u*sz
    w=float(smooth(cfg['first'],cfg['full'],t))
    if w==0 or not old.any():return lo,sz,old
    n=old.shape[0];z,y,x=np.indices((n,n,n),dtype='f')/(n-1)
    a=old.astype('f')/255.;d=a[...,0];h=a[...,1];mass=d+.10*h
    cx,cy,cz=[float((q*mass).sum()/max(.001,mass.sum())) for q in (x,y,z)]
    X,Y,Z=x-cx,y-cy,z-cz
    w2=float(smooth(cfg['full']*.8,cfg['full']*2.2,t))
    wave=np.sin(10*X+8*Z-4*Y-u*2); edge=np.sin(14*Y-8*Z+5*X+u*1.35)
    X1=X+(.018+.027*u)*edge;Y1=Y+(.017+.019*u)*wave;Z1=Z+.020*np.sin(10*Y-5*X+u)
    if family=='medium':
        fields=[(.020*u,.024*u,.020*u,1.04,1.05,1.02,.11,1.00),
                (-.115-.04*u,.11+.05*u,-.045,.75,.82,.78,.49,.79),
                (.085+.05*u,.021+.02*u,.070+.035*u,.82,.65,.72,-.38,.86),
                (-.09*u,-.055+.06*u,-.17-.05*u,.61,.58,.88,.35,.61)]
    else:
        fields=[(.012*u,.016*u,.026*u,1.01,1.00,1.08,.09,1.00),
                (-.08-.02*u,.08+.025*u,-.054,.76,.72,.85,.45,.79),
                (.065+.033*u,-.025+.035*u,.085+.02*u,.74,.61,.72,-.35,.75)]
    P=np.zeros_like(d);shade=P.copy();sky=P.copy()
    for dx,dy,dz,sx,sy,ss,rot,gain in fields:
        ax=X1-dx;ay=Y1-dy;az=Z1-dz;angle=rot+.16*az+.1*np.sin(u*2.5+rot);co,si=np.cos(angle),np.sin(angle)
        b=sample(a,cx+(ax*co+ay*si)/sx,cy+(-ax*si+ay*co)/sy,cz+(az+.12*ay*ax)/ss)
        v=b[...,0]*gain;keep=v>P;P=np.maximum(P,v);den=np.maximum(b[...,:2].max(-1),1/255.)
        shade=np.where(keep,b[...,2]/den,shade);sky=np.where(keep,b[...,3]/den,sky)
    creases=.75+.35*smooth(.10,.85,.5+.5*np.sin(14*X+7*Y+8*Z+u*2.2)*np.cos(8*Y-5*Z))
    D=(1-w)*d+w*(.79*np.maximum(P*.96,d*.64)+.13*np.minimum(P,d))*creases**w2
    groove=np.exp(-((X+.43*Y-.035*np.sin(12*Z+u)-.05)/.066)**2-((Y-.065)/.205)**2-((Z+.04)/.22)**2)
    D*=1-w2*(.68 if family=='medium' else .48)*groove
    D*=1.-.15*w2
    k=np.maximum(a[...,:2].max(-1),1/255.)
    L=(1-w)*a[...,2]/k+w*np.clip(.21+.77*shade+.034*Y,0,1)
    A=(1-w)*a[...,3]/k+w*np.clip(.23+.74*sky+.03*Y,0,1)
    D=np.clip(D,0,1);maxdh=np.maximum(D,h)
    q=np.clip(np.rint(np.stack([D,h,L*maxdh,A*maxdh],axis=-1)*255),0,255).astype('u1')
    dist=np.minimum.reduce([x,1-x,y,1-y,z,1-z])*(n-1)
    q[...,0]=np.rint(q[...,0]*smooth(.3,2.,dist)).astype('u1')
    q[...,2:]=np.minimum(q[...,2:],q[...,:2].max(-1)[...,None])
    q[[0,-1],:]=0;q[:,[0,-1]]=0;q[:,:,[0,-1]]=0
    return lo,sz,q
# Gradual smoke looseness on the display time axis only.
# Growth is around the visible cloud centre rather than its attachment point.
TAIL={
 'large':(1.12,8.9,np.array([.69,.57,.63])),
 'medium':(.96,5.5,np.array([.66,.55,.61])),
 'small':(.74,3.8,np.array([.59,.46,.55])),
}
def blur3(a):
    dst=np.asarray(a,dtype='f')
    for axis in (0,1,2):
        p=np.pad(dst,tuple((1,1) if i==axis else (0,0) for i in range(3)),mode='constant')
        l=[slice(None)]*3; m=l.copy();r=l.copy();l[axis]=slice(0,-2);m[axis]=slice(1,-1);r[axis]=slice(2,None)
        dst=.21*p[tuple(l)]+.58*p[tuple(m)]+.21*p[tuple(r)]
    return dst
def diffuse_tail(t,lo,sz,base,family):
    start,end,expand=TAIL[family]
    u=float(smooth(start,end,t))
    if not base.any() or u<=0:return lo,sz,base
    n=base.shape[0];z,y,x=np.indices((n,n,n),dtype='f')/(n-1)
    field=base.astype('f')/255.;d=field[...,0];h=field[...,1]
    if float(d.sum())<.00001:return lo,sz,base
    centre=np.array([float((a*d).sum()/d.sum()) for a in (x,y,z)])
    grow=1+expand*u
    # Slightly widening the field's display envelope produces an observable expansion.
    # Its centre continues along the previously approved curved drift.
    ns=sz*grow;nl=lo+centre*(sz-ns)
    b1=blur3(d);b2=blur3(b1)
    soft=(1-u*.86)*d+u*.86*(.38*b1+.62*b2)
    # Leave the early hot phase and the entire original glow channel untouched.
    # Reduce density and soften occlusion in the later diffuse material. Existing end fade is retained.
    factor=(1-.48*u)*(1-.28*float(smooth(.50,1.,u)))
    D=np.clip(soft*factor,0,1)
    oldM=np.maximum(np.maximum(d,h),1/255.)
    oldShade=field[...,2]/oldM;oldSky=field[...,3]/oldM
    bM=np.maximum(blur3(d),1/255.)
    bShade=blur3(field[...,2])/bM;bSky=blur3(field[...,3])/bM
    w=u*.68
    shade=np.clip((1-w)*oldShade+w*bShade+.11*u,0,1); sky=np.clip((1-w)*oldSky+w*bSky+.09*u,0,1)
    dist=np.minimum.reduce([x,1-x,y,1-y,z,1-z])*(n-1);D*=smooth(.25,2.15,dist)
    m=np.maximum(D,h)
    q=np.clip(np.rint(np.stack([D,h,shade*m,sky*m],axis=-1)*255),0,255).astype('u1')
    q[...,2:]=np.minimum(q[...,2:],q[...,:2].max(-1)[...,None])
    q[[0,-1],:]=0;q[:,[0,-1]]=0;q[:,:,[0,-1]]=0
    return nl,ns,q
def generate(blob,family,baseline=False):
    n,stop,fs=parse(blob);data=bytearray();keys=[]
    for i,(t,lo,sz,a) in enumerate(fs):
        if family=='large':l,s,q=lo,sz,a
        else:l,s,q=smoke(t,lo,sz,a,family)
        t2=time(t,family,i==len(fs)-1)
        if not baseline:l,s,q=diffuse_tail(t2,l,s,q,family)
        chunk=pack(q);keys.append(F.pack(t2,*l,*s,len(data),len(chunk)));data+=chunk
    return H.pack(b'NFV1',n,len(keys),TIMES[family][1][-1])+b''.join(keys)+data
def main():
    p=argparse.ArgumentParser();p.add_argument('--check',action='store_true');args=p.parse_args()
    locks=json.loads((ROOT/'docs/inputs-lock.json').read_text(encoding='utf-8'))
    for path,dig in locks.items():assert sha((ROOT/path).read_bytes())==dig,path
    report={}
    for family in TIMES:
        for tier in (256,512):
            name='muzzle_%s_%d.nfxv'%(family,tier)
            rel='inputs/'+('c4' if family=='large' else 'r2')+'/'+name
            b=(ROOT/rel).read_bytes();c=generate(b,family);dest=OUT/name
            if args.check:assert dest.read_bytes()==c,name
            else:dest.write_bytes(c)
            n,stop,fs=parse(c);nr,sr,rs=parse(b)
            assert n==nr and len(fs)==len(rs) and all(fs[i][0]<fs[i+1][0] for i in range(len(fs)-1))
            same=sum(np.array_equal(k[3],j[3]) for k,j in zip(fs,rs))
            heat=sum(np.array_equal(k[3][...,1],j[3][...,1]) for k,j in zip(fs,rs))
            assert heat==len(fs),name
            _,_,prev=parse(generate(b,family,baseline=True))
            early=[i for i,k in enumerate(prev) if k[0]<=TAIL[family][0]]
            assert len(early)>5
            for i in early:
                assert all(np.array_equal(x,y) for x,y in zip(fs[i],prev[i])),(name,i)
            assert all(k[0]==j[0] for k,j in zip(fs,prev)),name
            assert any(k[2][0]>j[2][0]*1.3 for k,j in zip(fs,prev) if k[3].any()),name
            assert any(k[3][...,0].max()<j[3][...,0].max() for k,j in zip(fs,prev) if k[3].any()),name
            assert same<len(fs) and same>=4
            assert 0<stop<60 and 2<=len(fs)<=128 and 16<=n<=96
            report[name]={'source':rel,'source_sha256':sha(b),'sha256':sha(c),'bytes':len(c),'grid':n,'keys':len(fs),'duration':round(stop,4),'full_fields_unchanged':same,'all_glow_fields_identical':heat,'unchanged_keys_before_tail_diffusion':len(early),'unchanged_timeline':True,'tail_diffusion_from_sec':TAIL[family][0]}
    s=json.dumps(report,indent=2,sort_keys=True)+'\n'
    if args.check:assert (ROOT/'docs/asset-lock-muzzle-C5.json').read_text(encoding='utf-8')==s
    else:(ROOT/'docs/asset-lock-muzzle-C5.json').write_text(s,encoding='utf-8')
    print(s)
if __name__=='__main__':main()
