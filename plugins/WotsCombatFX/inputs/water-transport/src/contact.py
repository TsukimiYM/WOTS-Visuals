"""One predictor/corrector pass. Sample the displaced wave rather than Y=0.
The incident field drives surface.py once. Corrected arrivals regenerate the
secondary sources; no artificial recursive production of new splashes.
"""
from water import ROOT,G,state
import numpy as np, json,time
def reflect(name):
    d=ROOT/name; clock=time.perf_counter()
    L=json.loads((d/'metadata.json').read_text())['lengthScale']
    field=np.fromfile(d/'waves.rgba16f',dtype='<f2').reshape(-1,320,320,4)[...,0].astype('f')
    def height(t,x,z):
        s=np.clip(t*24,0,len(field)-1.00001)
        x=np.clip(x/(.25*L)+160,0,318.99999)
        z=np.clip(z/(.25*L)+160,0,318.99999)
        a=s.astype('i');b=x.astype('i');c=z.astype('i')
        i=x-b; j=z-c; k=s-a
        def plane(frame):
            return ((1-j)*((1-i)*field[frame,c,b]+i*field[frame,c,b+1])
                    +j*((1-i)*field[frame,c+1,b]+i*field[frame,c+1,b+1]))
        return (1-k)*plane(a)+k*plane(a+1)
    src=np.fromfile(d/'tracks.bin','<f4').reshape(-1,12)
    parts=[src[src[:,10]==j].astype('d') for j in range(4)]
    p,r,air,ch=parts
    split=p[:,8]-p[:,3]<p[:,11]-.0002
    # Original secondary sample IDs, recovered from stored times and impact positions.
    a=np.concatenate([p[~split],r])
    ids=np.argsort(a[:,8])
    s=a[ids,8]
    i=np.searchsorted(s,ch[:,3]); j=np.searchsorted(s,ch[:,3],side='right')
    assert (j>i).all()
    loc,_=state(a[:,:3],a[:,4:7],a[:,7],a[:,11])
    best=np.full(len(ch),1e10); source=np.zeros(len(ch),'i')
    for shift in range(int(max(j-i))):
        ix=ids[np.minimum(j-1,i+shift)]
        err=np.linalg.norm(ch[:,0:3:2]-loc[ix,::2],axis=1)
        mask=err<best; best[mask]=err[mask];source[mask]=ix[mask]
    assert best.max()<.0001
    def correct(b,secondary=False):
        valid=np.ones(len(b),bool)
        # Sort by arrival to keep the wave field lookups local.
        order=np.argsort(b[:,8])
        for base in range(0,len(b),72000):
            js=order[base:base+72000]
            q=b[js]
            y=q[:,1]; k=q[:,7]; w=q[:,5]+G/k
            def gap(t):
                f=-np.expm1(-t*k)/k
                x=q[:,0]+2.5*t+(q[:,4]-2.5)*f
                z=q[:,2]+.65*t+(q[:,6]-.65)*f
                return y+w*f-G*t/k-height(t+q[:,3],x,z)
            lo=np.log1p(np.maximum(q[:,5],0)*k/G)/k
            hi=q[:,11]+1.5
            # A fragment originating inside an advancing crest is absorbed.
            if secondary:
                lo=np.minimum(lo,.002)
                hi+=1.
            ok=(gap(lo)>0)&(gap(hi)<=0)
            for j in range(19):
                t=.5*(lo+hi)
                up=gap(t)>0
                lo=np.where(up,t,lo);hi=np.where(up,hi,t)
            valid[js]=ok
            b[js,11]=(lo+hi)*.5
            b[js,8]=b[js,3]+b[js,11]
            b[js[~ok],9]=0
        return valid
    flat=a[:,8].copy()
    live=correct(a)
    pos,vel=state(a[:,:3],a[:,4:7],a[:,7],a[:,11])
    err=np.abs(pos[:,1]-height(a[:,8],pos[:,0],pos[:,2]))
    assert err[live].max()<.001
    # Do not emit an airborne daughter when relative impact speed is insufficient.
    ch[:,:3]=pos[source];ch[:,1]+=.003
    ch[:,3]=a[source,8]
    dt=.015
    dh=(height(ch[:,3]+dt,ch[:,0],ch[:,2])-height(ch[:,3]-dt,ch[:,0],ch[:,2]))/(2*dt)
    strength=np.maximum(0,-vel[source,1]+dh)
    allowed=np.minimum(strength,np.linalg.norm(vel[source],axis=1))*.60
    ch[:,4:7]*=np.minimum(1,allowed/np.linalg.norm(ch[:,4:7],axis=1))[:,None]
    ok=correct(ch,True)&live[source]&(strength>.32)&(ch[:,11]>.02)
    ch=ch[ok]
    parent=source[ok]
    end,_=state(ch[:,:3],ch[:,4:7],ch[:,7],ch[:,11])
    splashErr=np.abs(end[:,1]-height(ch[:,8],end[:,0],end[:,2]))
    assert splashErr.max()<.001
    assert np.allclose(ch[:,3],a[parent,8])
    assert np.allclose(ch[:,::2][:,:2],pos[parent,::2])
    ratio=np.linalg.norm(ch[:,4:7],axis=1)/np.linalg.norm(vel[parent],axis=1)
    assert ratio.max()<=.600001
    # Guard against a false foam contribution, even from fully submerged packets.
    p[~split]=a[:np.sum(~split)];r=a[np.sum(~split):]
    clips=np.concatenate([p,r,air,ch]).astype('<f4')
    assert np.isfinite(clips).all() and np.all(clips[:,8]>=clips[:,3])
    clips.tofile(d/'coupled.bin')
    # Measure residual again from float32 disk data.
    reload=np.fromfile(d/'coupled.bin','<f4').reshape(-1,12)
    finals=reload[(reload[:,10]!=2)&(reload[:,9]>0)&(abs(reload[:,8]-reload[:,3]-reload[:,11])<.0002)].astype('d')
    xx=state(finals[:,:3],finals[:,4:7],finals[:,7],finals[:,11])[0]
    gap=np.abs(xx[:,1]-height(finals[:,8],xx[:,0],xx[:,2]))
    assert gap.max()<.001
    detail=dict(label=name,segments=len(clips),incidentPackets=len(a),submerged=int(sum(~live)),activeSplashCount=len(ch),
                medianArrivalSec=float(np.median(a[live,8])),p90ArrivalSec=float(np.quantile(a[live,8],.9)),
                lastArrivalSec=float(max(a[live,8])),lastSecondarySec=float(max(ch[:,8])),
                absCorrectionSec=np.quantile(abs(a[live,8]-flat[live]),[.5,.95,.999,1]).tolist(),
                maxEntryResidualM=float(max(gap)),maxSplashSpeedRatio=float(max(ratio)))
    print(detail,round(time.perf_counter()-clock,1),flush=True)
    (d/'contact.json').write_text(json.dumps(detail,indent=2))
if __name__=='__main__':
    reflect('Bomb')
    reflect('Shell')
