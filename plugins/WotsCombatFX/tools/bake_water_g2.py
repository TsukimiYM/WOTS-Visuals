"""Offline, art-directed water VFX. Python 3.10+ and NumPy. No game, Unity or external assets needed.
Coordinates are visual local metres; Y up; no weapon, damage or event simulation. Fixed PCG64 seeds.
The spray transport matches the existing water shader. Density is deposited from these same tracks.
"""
from pathlib import Path
import argparse,struct,hashlib,json,math
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
# name : (seed,duration,visual crest height,visual width)
PRESETS={'Torpedo':(404729,12.2,38.0,15.),'DepthCharge':(510763,9.5,15.2,23.),'AirShallow':(217091,7.0,6.2,8.6),'AirSteep':(623483,8.1,15.5,14.2)}
TIERS={256:(32,3072),512:(48,8192)}
def rle(a):
    v=a.reshape(-1,4);empty=~np.any(v,axis=1);idx=np.r_[0,np.flatnonzero(empty[1:]!=empty[:-1])+1,len(v)]
    raw=v.tobytes();out=bytearray()
    for l,r in zip(idx[:-1],idx[1:]):
        z=empty[l];l=int(l);r=int(r)
        while r>l:
            count=min(128,r-l);out.append(count-1+(128 if z else 0))
            if not z:out.extend(raw[4*l:4*(l+count)])
            l+=count
    return bytes(out)
def decode(b,n):
    i=k=0;out=bytearray(n*4)
    while i<len(b):
        tag=b[i];i+=1;c=(tag&127)+1
        if not tag&128:out[k:k+4*c]=b[i:i+4*c];i+=4*c
        k+=4*c
    if k!=4*n or i!=len(b):raise ValueError('RLE')
    return bytes(out)
def xyz(p,t):
    a=np.maximum(t-p[:,3],0);d=p[:,7];q=-np.expm1(-d*a)/d;sl=a-q
    return p[:,:3]+p[:,4:7]*q[:,None]+sl[:,None]*np.column_stack((np.full_like(d,2.5),-9.81/d,np.full_like(d,.65)))
def visual_patch(angle, center, softness):
    # Soft-edged directional patches on the silhouette, in art coordinates.
    # Wrap smoothly across the seam; avoid repeating angular harmonics.
    delta=np.arctan2(np.sin(angle-center),np.cos(angle-center))
    return np.exp(-.5*(delta/softness)**2)

def irregular_envelope(angle, patches, baseline):
    return baseline+sum(amplitude*visual_patch(angle,center,softness)
                        for center,softness,amplitude in patches)

def art_tracks(name):
    seed,stop,h,w=PRESETS[name];rng=np.random.default_rng(seed);n=55000;u=rng.random;norm=rng.normal
    # Correlated lobes rather than isotropic noise. The jitter stays attached to each parcel for its whole life.
    lobes=27;g=rng.integers(0,lobes,n);base=(np.arange(lobes)+u(lobes)*.67)*2*np.pi/lobes
    ang=base[g]+norm(0,.13,n);ca,sa=np.cos(ang),np.sin(ang);a=u(n);r=u(n)**.52
    birth=.015+u(n)**1.8*(1.18 if name=='Torpedo' else .72)
    art_weight=np.ones(n) # optical art only: coherent density, not extra droplets
    # Keep independently shaped core, crown and dissipating skirt. The scale is a visual envelope.
    if name=='Torpedo':
        # Broad continuous body beneath the irregular sheets. No repeated lobes.
        outline=irregular_envelope(ang,[(.18,.30,.28),(1.56,.37,-.17),(2.72,.35,.39),(4.08,.47,-.12),(4.85,.57,.23)],.86)
        rr=w*.46*r*(.72+.28*outline); target=h*(.18+.79*(1-r**1.8))*(.73+.27*a)*(.83+.16*outline)
        dx=ca*(.9+4*r)*outline;dz=sa*(.9+4*r)*outline;x=ca*rr;z=sa*rr
        # Correlated optical bundles break up the large curtain without temporal noise.
        art_weight*=np.clip(np.exp(rng.normal(0,.64,lobes)[g]-.12),.28,2.2)
        art_weight*=irregular_envelope(ang,[(.31,.24,.45),(1.51,.40,-.33),(2.90,.40,.28),(4.17,.28,-.25),(5.03,.34,.32)],.91)
    elif name=='DepthCharge':
        rr=w*.46*r; target=h*np.sqrt(np.maximum(.03,1-r*r))*(.75+.25*a)
        target*=irregular_envelope(ang,[(.18,.63,.10),(2.13,.91,.15),(4.77,.38,.08)],.88)
        art_weight*=np.clip(np.exp(rng.normal(0,.52,lobes)[g]-.08),.32,2.1)
        dx=ca*(1.2+1.6*r);dz=sa*(1.2+1.6*r);x=ca*rr;z=sa*rr
    elif name=='AirShallow':
        sweep=u(n);z=-7.0+16.2*sweep;x=np.sign(ca)*(.15+w*.35*(1-sweep)**.66*r)+norm(0,.24,n)
        birth+=sweep*.55; target=h*(.27+.71*sweep**.65)*(.58+.42*a)*(.87+.13*np.cos(ang*3))
        dx=np.sign(ca)*(.65+2*(1-sweep))*(.65+.35*a);dz=1.7+5*sweep+.45*sa
    else:
        core=u(n)<.26
        # Local infoldings and connecting wisps soften the otherwise precise inside edge.
        bridges=(~core)&(u(n)<.28*visual_patch(ang,2.6,.72)+.21*visual_patch(ang,5.50,.40))
        rr=np.where(core,w*.105*r,np.where(bridges,w*(.14+.20*r),w*(.24+.16*r)))
        x=ca*rr;z=sa*rr
        art_weight*=np.where(core,1.,irregular_envelope(ang,[(.28,.30,.41),(1.27,.35,-.60),(2.53,.42,.16),(3.75,.32,-.36),(4.98,.51,.48)],.85))
        art_weight*=np.where(core,1.,np.clip(np.exp(rng.normal(0,.45,lobes)[g]-.08),.35,2.0))
        target=h*np.where(core,.58+.42*(1-r**2),.22+.37*a)
        dx=ca*np.where(core,.55,1.8+1.7*a);dz=sa*np.where(core,.55,1.8+1.7*a)
    # A single coherent curtain has sheets/holes, not an opaque cylinder.
    if name=='Torpedo':
        # V9 visual approach: intersect irregular sheets and finer filaments,
        # not equally spaced rays and not a template stamped across the body.
        # Independently authored heading/width/weight, grounded by the broad core.
        angles=np.array([.24,.73,1.36,2.35,2.94,3.35,4.57,5.21,5.93])
        widths=np.array([.14,.29,.11,.21,.17,.34,.19,.32,.16])
        weights=np.array([.14,.055,.14,.075,.155,.10,.16,.09,.085])
        idx=u(n)<.48;j=rng.choice(len(angles),idx.sum(),p=weights/weights.sum())
        # Smaller coherent sheets within each broad patch, with a little free jitter.
        subhead=rng.normal(0,.095,(len(angles),7));filament=rng.integers(0,7,idx.sum())
        phi=angles[j]+subhead[j,filament]+norm(0,1,idx.sum())*widths[j]
        d0=u(idx.sum())
        lobew=np.array([1.03,.71,1.20,.82,1.10,.68,.90,1.14,.72])
        radial=(1.4+2.5*d0)*lobew[j]
        x[idx]=np.cos(phi)*radial+norm(0,.70,idx.sum());z[idx]=np.sin(phi)*radial+norm(0,.66,idx.sum())
        rr2=(2.2+3.1*d0)*lobew[j]
        ca[idx]=np.cos(phi);sa[idx]=np.sin(phi);ang[idx]=phi;dx[idx]=ca[idx]*rr2;dz[idx]=sa[idx]*rr2
        peaks=np.array([.98,.43,.67,.56,.87,.46,.99,.65,.71])
        target[idx]=h*peaks[j]*(.48+.56*u(idx.sum())**.65)
        opt=rng.uniform(.24,1.9,(len(angles),7))
        art_weight[idx]=opt[j,filament]*np.array([1.06,.62,.86,.83,1.15,.59,1.16,.90,.69])[j]
    elif name=='DepthCharge':
        # Low domed mass, unequal broad creases lifting at different places.
        # Unequal rounded bulges merge rather than becoming a regular polygon.
        rim=irregular_envelope(ang,[(.15,.31,.19),(.96,.26,-.07),(2.05,.47,.14),(3.28,.32,-.15),(4.12,.35,.15),(5.26,.29,.10),(5.76,.25,-.06)],.94)
        x*=rim;z*=rim;dx*=rim;dz*=rim
        # Unequal overlapping surface patches (no periodic checker or star).
        bumps=.78+.20*np.exp(-((x-2.3)**2+(z+1.8)**2)/19) + .15*np.exp(-((x+4.4)**2+(z-1.)**2)/25)
        target*=bumps
        art_weight*=irregular_envelope(ang,[(.31,.35,.45),(1.1,.21,-.28),(2.04,.49,.27),(3.16,.31,-.26),(4.58,.32,.39),(5.63,.35,-.12)],.9)
    elif name=='AirSteep':
        # Preserve off-centre rebound and a broken ring. The rim is irregular
        # in width and height with independently spaced openings, never a star.
        rim=irregular_envelope(ang,[(.22,.48,.18),(2.28,.37,.12),(3.09,.43,-.12),(4.66,.67,.15),(5.41,.26,-.06)],.91)
        x*=rim;z*=rim;dx*=rim;dz*=rim
        crest=irregular_envelope(ang,[(.68,.39,.24),(1.55,.31,-.21),(3.65,.56,.22),(5.2,.45,.13)],.97)
        target*=np.where(core,1.,crest)
        x[core]+=.45;z[core]-=.35
    else:
        # Reconnect spray across the keel intermittently and break its two side fans into feathers.
        rib=.65+.35*(.5+.5*np.cos(sweep*18+np.where(x>0,1.,-.65)))
        x*=rib;dx*=rib;target*=.80+.24*(.5+.5*np.cos(sweep*17+np.where(x>0,0.,1.1)))
        middle=u(n)<.23;x[middle]*=.23;dx[middle]*=.27;target[middle]*=.5
        x+=.34*np.sin(sweep*11);dz+=norm(0,.32,n)
    # Art-fit transverse envelope; keep the aircraft's forward axis unchanged.
    sx,sz={'Torpedo':(.80,.80),'DepthCharge':(.78,.78),'AirShallow':(.65,1.),'AirSteep':(.62,.62)}[name]
    x*=sx;z*=sz;dx*=sx;dz*=sz
    if name=='Torpedo':target*=1.12
    target*=np.clip(1+norm(0,.055,n),.82,1.13)
    # Continue to feed a root ribbon while earlier petals have already crested. An isolated
    # simultaneous upward burst leaves a floating arch at mid-life, unlike the reference spray.
    fill=u(n)<(.42 if name=='Torpedo' else .36)
    target[fill]*=rng.uniform(.06,.80,fill.sum())
    birth[fill]+=rng.uniform(.15,2.55 if name=='Torpedo' else 1.55 if name=='DepthCharge' else 1.05,fill.sum())
    if name=='Torpedo':
        # A few offset, unequal low spurs merge back into the denser body.
        # Keep their silhouette independent from the upper sheet tips.
        spur=irregular_envelope(ang,[(.06,.60,.13),(2.05,.43,.36),(3.68,.58,.14),(5.19,.31,.26)],.84)
        dx*=spur;dz*=spur
        dx+=ca*(1.1+.7*visual_patch(ang,2.32,.54))*(1-r)
        dz+=sa*(1.1+.7*visual_patch(ang,2.32,.54))*(1-r)
    drag=.075+.10*u(n);vy=np.sqrt(2*9.81*target)*(1+.32*drag*np.sqrt(2*target/9.81))
    p=np.column_stack((x,np.full(n,.025),z,birth,dx+norm(0,.26,n),vy,dz+norm(0,.26,n),drag,np.full(n,stop),u(n)))
    area=(.104 if name=='Torpedo' else .024 if name=='DepthCharge' else .011)*(.35+.8*u(n))
    if name!='AirShallow':
        # Reallocate opacity to coherent sheets/filaments while keeping overall
        # opacity budget comparable to earlier art. No runtime emitter changes.
        art_weight=np.maximum(.12,art_weight)
        area*=art_weight/np.average(art_weight,weights=area)
    # Short-lived fog inherits the parent position during breakup; a second low spray sheet is born
    # where water returns to the surface. It spreads and thins, never rewinds the original column.
    tmin=birth+.01;tmax=birth+10
    for _ in range(17):
        tt=(tmin+tmax)*.5;mounted=xyz(p,tt)[:,1]>.015
        tmin=np.where(mounted,tt,tmin);tmax=np.where(mounted,tmax,tt)
    landing=(tmin+tmax)*.5;p[:,8]=landing
    j=rng.integers(0,n,36000);f=u(len(j))**.86;tc=p[j,3]+(landing[j]-p[j,3])*(.37+.60*f)
    pc=xyz(p[j],tc);a0=tc-p[j,3];parent_v=p[j,4:7]*np.exp(-p[j,7]*a0)[:,None]
    mist=np.column_stack((pc,tc,parent_v[:,0]*.22+norm(0,1.25,len(j)),norm(.7,1.1,len(j)),parent_v[:,2]*.22+norm(0,1.1,len(j)),1.4+u(len(j))*1.4,np.minimum(stop,tc+2+4*u(len(j))),u(len(j))))
    mist_area=area[j]
    j=rng.integers(0,n,37000);tip=xyz(p[j],landing[j]);tip[:,1]=.025;ang2=np.arctan2(tip[:,2],tip[:,0]);sp=1+u(len(j))*3
    low=np.column_stack((tip,landing[j],sp*np.cos(ang2),1+u(len(j))*5,sp*np.sin(ang2),.6+u(len(j))*2,np.minimum(stop,landing[j]+1+u(len(j))*2.4),u(len(j))))
    low_area=area[j]
    # Low entrained water mist peels off the descending curtain. It is not another flash.
    # Its low settling speed and distributed expiration leave a soft, drifting last third.
    j=rng.integers(0,n,24500);tq=p[j,3]+(landing[j]-p[j,3])*rng.uniform(.86,.98,len(j))
    pq=xyz(p[j],tq);pq[:,1]=np.minimum(pq[:,1],1.1+.10*h*u(len(j)))
    fog=np.column_stack((pq,tq,norm(0,.8,len(j)),norm(.15,.55,len(j)),norm(0,.75,len(j)),rng.uniform(16,28,len(j)),np.full(len(j),stop),u(len(j))))
    fog_area=area[j]
    data=np.concatenate((p,mist,low,fog)).astype('f')
    # The V9 visual sequence peels mist and secondary spray off the parent
    # sheet. Preserve its optical variation through that transition rather
    # than indexing unrelated parcels. The accepted shallow wake keeps its
    # legacy density weights exactly, so its assets remain byte-identical.
    if name=='AirShallow':
        mist_area,low_area,fog_area=area[:len(mist)],area[:len(low)],area[:len(fog)]
    areas=np.r_[area,mist_area*.15,low_area*.32,fog_area*.25].astype('f')
    kinds=np.r_[np.zeros(len(p),'i1'),np.ones(len(mist),'i1'),np.full(len(low),2,'i1'),np.full(len(fog),3,'i1')]
    return data,areas,kinds
def field(p,a,k,t,dim,name):
    ok=(p[:,3]<=t)&(p[:,8]>t);pp=p[ok];pos=xyz(pp,t);a=a[ok];k=k[ok];age=t-pp[:,3]
    ok=pos[:,1]>=-.05;pos=pos[ok];a=a[ok];k=k[ok];age=age[ok]
    a=a*np.minimum(1,age/.10)**.7*np.where(k==1,np.exp(-age/1.55),np.where(k==2,np.exp(-age/.8),np.where(k==3,np.exp(-age/2.15),1)))
    stop=PRESETS[name][1];a*=min(1,max(.001,(stop-t)/1.35))**1.3
    if len(pos)>8:
        lo=np.quantile(pos,.0006,axis=0);hi=np.quantile(pos,.9994,axis=0);lo[1]=-.16
        # Feather low-density outskirts inside the 2-cell guard. A few individual droplets outside
        # the volume are still rendered via the companion NFD1 pass; no wrapping on any axis.
        hi=np.maximum(hi,lo+np.array([3.5,1.25,3.5]));cell=(hi-lo)/(dim-6);lo-=3*cell
        grid=(pos-lo)/cell-.5;q=np.floor(grid).astype('i');frac=grid-q
        valid=((q>=1)&(q<dim-2)).all(axis=1);q=q[valid];frac=frac[valid];a=a[valid]/cell.prod()
        base=q[:,0]+dim*(q[:,1]+dim*q[:,2]);f=np.zeros(dim**3)
        for i in range(8):
            bits=np.array([i&1,(i>>1)&1,(i>>2)&1]);off=bits[0]+dim*(bits[1]+dim*bits[2])
            w=a*np.where(bits,frac,1-frac).prod(axis=1);f+=np.bincount(base+off,weights=w,minlength=f.size)
        f=f.reshape(dim,dim,dim)
        for j in (0,1,2):f=.64*f+.18*(np.roll(f,-1,j)+np.roll(f,1,j))
        for j in (0,1,2):
            edge=f.swapaxes(0,j);edge[:1]=0;edge[-1:]=0
        return lo,cell,f
    return np.array([-1.,-.16,-1.]),np.array([2.,1.,2.])/dim,np.zeros((dim,dim,dim))
def shade(d,cell):
    def trans(ax):
        u=(d.cumsum(axis=ax)-d*.5)*cell[2-ax];v=(np.flip(np.flip(d,ax).cumsum(axis=ax),ax)-d*.5)*cell[2-ax]
        return np.exp(-.72*v),np.exp(-.72*u)
    xp,xm=trans(2);zp,zm=trans(0);yp,_=trans(1)
    a=np.minimum(1,np.sqrt(d/5));a[a<.008]=0
    return np.rint(255*np.stack((a,a*(.5+.5*(xp-xm)),a*yp,a*(.5+.5*(zp-zm))),axis=-1)).astype('u1')
def bake(name,out):
    seed,stop,_,_=PRESETS[name];p,a,k=art_tracks(name);rng=np.random.default_rng(seed+101)
    # Actual sampled particles from the same animation, not a second unrelated emitter.
    idx=np.concatenate([rng.choice(np.flatnonzero(k==j),n,replace=False) for j,n in enumerate((5570,1158,1464))]);rng.shuffle(idx)
    time=np.r_[np.linspace(.045,.95,13),np.linspace(1.08,stop*.64,23),np.linspace(stop*.68,stop,9)]
    print(name,flush=True)
    for tier,(dim,count) in TIERS.items():
        if name=='Torpedo' and tier==512:dim=56
        raw=struct.pack('<4sI',b'NFD1',count)+p[idx[:count]].astype('<f4').tobytes();(out/f'{name}_{tier}.nfxd').write_bytes(raw)
        hdr=bytearray();pay=bytearray()
        for t in time:
            lo,cell,f=field(p,a,k,t,dim,name);rgba=shade(f,cell);blob=rle(rgba)
            assert decode(blob,dim**3)==rgba.tobytes()
            hdr.extend(struct.pack('<7f2i',float(t),*lo,*(cell*dim),len(pay),len(blob)));pay.extend(blob)
        raw=struct.pack('<4sIIf',b'NFV1',dim,len(time),stop)+hdr+pay
        assert len(raw)<32*1024**2
        (out/f'{name}_{tier}.nfxv').write_bytes(raw);print(tier,dim,len(raw),flush=True)
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--out',type=Path,default=ROOT/'water-art');parser.add_argument('names',nargs='*')
    args=parser.parse_args();args.out.mkdir(parents=True,exist_ok=True)
    for name in args.names or PRESETS:bake(name,args.out)
