"""Bake water transport, not projections. All dimensions are SI before scene placement.
Each sample represents a bundle of droplets or a fragment of aerated water.
World units: metre, second, +Y up. Closed form integration on each drag interval.
"""
from pathlib import Path
import numpy as np, json, time
ROOT = Path(__file__).resolve().parents[1]
G = 9.81
WIND = np.array([2.5, 0., .65])
def state(p,v,k,t):
    k=k[:,None]; t=t[:,None]
    vinf=WIND-[0,G,0]/k
    f=-np.expm1(-k*t)
    return p+vinf*t+(v-vinf)*f/k,v+(vinf-v)*f

def wet(p,v,k):
    # Bracket & solve the descending root of y(t) = 0. No negative flight time.
    top=np.log1p(np.maximum(v[:,1],0)*k/G)/k
    lo=top.copy()
    hi=top+40.
    for _ in range(26):
        t=(lo+hi)*.5
        y=p[:,1]+((v[:,1]+G/k)*(-np.expm1(-t*k))-t*G)/k
        mask=y>0
        lo=np.where(mask,t,lo); hi=np.where(mask,hi,t)
    return top,(lo+hi)*.5

def bake(name,seed,L,N):
    g=np.random.default_rng(seed)
    U=g.uniform; R=g.normal
    S=np.sqrt(L)
    packets=[]; summary=[]; stamp=time.time()
    def add(p,v,k,st,w,kind,until=None):
        top,hit=wet(p,v,k)
        ph,vh=state(p,v,k,hit)
        hp=state(p,v,k,top)[0][:,1]
        assert np.max(abs(ph[:,1]))<4e-5
        assert np.max(vh[:,1])<=0
        stop=hit if until is None else np.minimum(hit,until)
        # float4 * 3 per interval. Position, velocity, drag and optical area.
        packets.append(np.column_stack((p,st,v,k,st+stop,w,np.full(len(p),kind),hit)).astype('<f4'))
        i=hp.argmax()
        summary.append(dict(kind=kind,points=len(p),apexMaxM=float(hp[i]),atSec=float(st[i]+top[i]),
                            heightQuantilesM=np.quantile(hp,[.5,.9,.99,.999]).tolist(),
                            impactSec=np.quantile(st+hit,[0,.05,.5,.95,.999,1]).tolist(),
                            maxHitResidualM=float(np.max(np.abs(ph[:,1])))))
        return top,hit,ph,vh
    # Cohesive bundles have an angularly correlated launch field. Each coherent
    # filament spans a continuum of vertical speeds; narrowest close to its tip.
    jets=[]
    def stream(n,a,peak,vr,base,wid,speedmin,lag,delay,drag,weight,outer=0):
        nf=max(25,int(n/630))
        group=g.integers(0,nf,n)
        def shared(s):return R(0,s,nf)[group]
        def detail(s):return R(0,s,n)
        spread=wid*(1+outer*.5)
        angle=a+shared(spread)+detail(.026)
        ca=np.cos(angle); sa=np.sin(angle)
        h=np.clip(U(0,1,n)*.62+g.beta(2,1.55,nf)[group]*.38+detail(.033),0,1)
        # A minority of longer, fast ligaments, biased to the centre of the jet
        band=U(0,1,nf)[group]
        h=np.where(band<.12,g.beta(4.2,1.4,n),h)
        h=np.where(band>.85,g.beta(1.4,3,n),h)
        # Within one filament the tail is slower than the leading edge.
        # Irregular ranks of coherent ligaments break up the speed distribution.
        phase=shared(2.5)
        wig=.4*np.sin(h*11+phase)+.2*np.sin(h*23+phase*2)
        advance=U(0,1,nf)[group]
        vup=(speedmin+(peak-speedmin)*h)*(1+shared(.038)+detail(.009))
        vup=np.clip(vup,2.,peak*1.018)
        radial=(vr*(.47+.53*h)+shared(.49)+detail(.082)+wig*.56)
        side=shared(.39)+detail(.081)+wig*.37
        def along(d,e):return d*ca-e*sa,d*sa+e*ca
        x,z=along(base+shared(.4)+detail(.083),shared(.42)+detail(.084))
        vx,vz=along(radial,side)
        t=lag+delay*(.13+.65*advance+.22*U(0,1,n))*(1.23-.64*h)
        k=drag*np.exp(shared(.19)+detail(.074))
        p=np.column_stack([x,U(.002,.065,n),z])
        # Directional entry leaves horizontal momentum. Keep it on the
        # ballistic branch, independently of the wind response.
        forward=(-.66 if L==1 else 1.86)*(.23+.77*h)
        v=np.column_stack([vx+forward+.18*wig,vup,vz-.17])
        w=weight*(.8+U(0,.4,n))*(.68+.48*(1.-h))*np.exp(shared(.57)-.16)
        jets.append(np.column_stack([p,v,t,k,w]))
    # Asymmetric fan: fast axial fingers, oblique sheets, then collapsing cavity.
    for a,v,vr,r,n in [(2.94,32.7,1.47,.9,128),(1.35,30.6,1.45,1.35,112),
                          (.24,30.7,2.26,1.24,105),(4.58,27.3,1.78,1.38,88)]:
        stream(int(n*N),a,v,vr,r,.255,10,U(.025,.09),.51,.093,1.13)
    for j in range(11 if L==1 else 8):
        a=6.283*(j+U(-.25,.25))/(11 if L==1 else 8)
        peak=U(17.5,29.8); radial=U(2.7,5.85)
        stream(int(U(27,56)*N),a,peak,radial,U(1.6,3),.132,7,U(.018,.115),.57,.132,.91)
    for j in range(18):
        a=(j+U(-.3,.3))*6.283/18
        stream(int(U(8,16)*N),a,U(10.,17.),U(6.,11.),U(2.45,3.85),.141,3,U(.01,.07),.41,.245,.75,1)
    stream(int(103*N),.2,20.7,.5,.35,2.7,4.,.36,.98,.119,1.02)
    stream(int(107*N),.3,12.8,2.9,1,2.2,2.35,.16,1.26,.24,.78)
    stream(int(112*N),.35,9.7,10.85,2.3,2.3,2.5,0,.49,.39,.83)
    J=np.concatenate(jets); del jets
    p=J[:,:3]*L; v=J[:,3:6]*S; st=J[:,6]*S; k=J[:,7]/S
    # Optical cross section of a parcel (m²), not a claim of liquid mass.
    w=J[:,8]*.0058*(1000/N)*L**2
    n=len(J)
    # Precompute first surface hits and record the exact end of each liquid path.
    top,hit,ph,vh=add(p,v,k,st,w,0)
    # Convert some of the fast bundles to slower coarse rain at random breakup times.
    # The parent ends where the broken droplet bundle starts.
    idx=np.nonzero((U(0,1,n)<.40)&(hit>1.1*S))[0]
    bt=hit[idx]*U(.18,.81,len(idx))
    bp,bv=state(p[idx],v[idx],k[idx],bt)
    packets[0][idx,8]=st[idx]+bt
    bk=U(.44,1.36,len(idx))/S
    _,t2,p2,v2=add(bp,bv,bk,st[idx]+bt,w[idx]*.69,1)
    hit[idx]=bt+t2;ph[idx]=p2;vh[idx]=v2
    # Fine spray peeled from the main jet. Emission position & velocity sampled
    # before coarse breakup. Drag and weak turbulent dispersion differentiate sizes.
    mi=g.choice(n,int(.29*n),replace=False)
    mt=(packets[0][mi,8]-st[mi])*U(.055,.96,len(mi))
    mp,mv=state(p[mi],v[mi],k[mi],mt)
    mv+=R(0,3.2,mv.shape)*S
    mk=U(2.15,6.6,len(mi))/S
    _,mh,_,_=add(mp,mv,mk,st[mi]+mt,w[mi]*.87,2)
    # Secondary spray is sourced only by arrivals. No looping white base.
    ids=g.choice(n,int(.32*n),replace=False)
    cp=ph[ids].copy(); cp[:,1]=.003
    ct=st[ids]+hit[ids]
    ang=U(0,2*np.pi,len(ids))
    mag=-vh[ids,1]*U(.095,.34,len(ids))
    cv=np.column_stack([np.cos(ang)*mag,.055+mag*U(.58,1.36,len(ids)),np.sin(ang)*mag])
    cv[:,[0,2]]+=vh[ids][:,[0,2]]*.23
    ck=U(.49,1.44,len(ids))/S
    _,ch,_,_=add(cp,cv,ck,ct,w[ids]*.8,3)
    # Contiguous arrays by phase. Each record is individually time-addressable.
    data=np.concatenate(packets)
    D=ROOT/name; D.mkdir(exist_ok=True)
    data.tofile(D/'tracks.bin')
    dt=dict(id=name,seed=seed,gravityMps2=[0,-G,0],windMps=WIND.tolist(),lengthScale=L,
            diffuseLifetime='exp(-age/2.15) modulated by subgrid entrainment for aerosol only',
            format='little-endian float32 x12: xyzM,t0Sec,vxyzMps,linearDragPerSec,t1Sec,opticalAreaM2,kind,flightSec',
            kinds=['coherent','coarse rain','fine aerosol','impact spray'],count=len(data),stats=summary,
            arrivalSec=np.quantile(st+hit,[.01,.1,.5,.9,.99,.999,1]).tolist(),
            secondaryMaxSpeedRatio=float((np.linalg.norm(cv,axis=1)/np.linalg.norm(vh[ids],axis=1)).max()),
            secondsUntilLastSplash=float(max(ct+ch)),secondsUntilLastRain=float(max(st+hit)))
    assert dt['secondaryMaxSpeedRatio'] < 1
    (D/'metadata.json').write_text(json.dumps(dt,indent=2))
    print(name,len(data),'tracks',summary[0],dt['arrivalSec'],dt['secondsUntilLastSplash'],round(time.time()-stamp,2),flush=True)
def fragments():
    g=np.random.default_rng(140173)
    n=516; u=g.uniform
    # A few correlated fans rather than an isotropic shower of fireworks.
    axes=u(0,np.pi*2,21); groups=g.integers(len(axes),size=n)
    angle=axes[groups]+g.normal(0,.072,n)
    pitch=u(.12,1.47,len(axes))[groups]+g.normal(0,.082,n)
    speed=u(17,45,len(axes))[groups]*u(.56,1.21,n)
    hot=g.random(n)>.16
    v=np.stack([np.cos(angle)*np.cos(pitch),np.sin(pitch),np.sin(angle)*np.cos(pitch)],1)*speed[:,None]
    p=np.array([0.,1.45,0.])+v*u(.018,.09,n)[:,None]+g.normal(0,.24,(n,3))
    p[:,1]=np.maximum(.08,p[:,1])
    k=np.where(hot,u(.68,1.74,n),u(.31,.76,n))
    st=u(0,.12,n)**1.2
    impact=wet(p,v,k)[1]
    vis=np.minimum(impact,np.where(hot,u(.27,1.06,n),u(.85,2.65,n)))
    np.column_stack([p,st,v,k,st+vis,u(.43,1.3,n),np.where(hot,4,5),impact]).astype('<f4').tofile(ROOT/'ejecta.bin')

if __name__=='__main__':
    fragments()
    bake('Bomb',276541,1.,1000)
    bake('Shell',8368,.556,710)
