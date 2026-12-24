"""Free-surface response in deep water. Linearised Fourier modes, damped short waves.
The source volume and impulse scale are illustrative, not calibrated ordnance data.
"""
from pathlib import Path
import json
import numpy as np
from water import ROOT, G, state
F = np.float32

def bake(label,frames):
    d=ROOT/label; L=json.loads((d/'metadata.json').read_text())['lengthScale']
    records=np.fromfile(d/'tracks.bin','<f4').reshape(-1,12)
    # Optical areas give relative weights; map to one effective displaced volume.
    hit=records[((records[:,10]==0)|(records[:,10]==1)) & (abs(records[:,8]-records[:,3]-records[:,11])<.0002)].astype('d')
    pos,v=state(hit[:,:3],hit[:,4:7],hit[:,7],hit[:,11])
    dt=1/24
    N=512; M=320; dx=.25*L
    rad=np.arange(N,dtype=F)*dx-N*dx*.5
    z,x=np.meshgrid(rad,rad,indexing='ij')
    rng=np.random.default_rng(54539 if label=='Bomb' else 7789)
    q=np.zeros((N,N),F)
    # Compact impact pressure footprint. Fourier |k| means no spurious DC mass.
    for j in range(27):
        a,b=rng.normal(0,1.36,2)*L
        r=rng.uniform(.69,2.45)*L
        q+=np.exp(-((x-a)**2+(z-b)**2)*.5/r**2)
    q=q/q.max()
    kz=2*np.pi*np.fft.fftfreq(N,d=dx).astype(F)[:,None]
    kx=2*np.pi*np.fft.rfftfreq(N,d=dx).astype(F)[None,:]
    k=np.hypot(kx,kz); omega=np.sqrt(G*k)
    s=np.sin(omega*dt); c=np.cos(omega*dt)
    drift=np.exp((-.092-.016*(k*L)**2)*dt/np.sqrt(L)-1j*(kx*.126+kz*.04)*dt)
    source=-k*np.fft.rfft2(q)*18.8*L**1.5
    eta=np.zeros_like(source)
    vel=source.copy()
    # The fraction of normal momentum producing long-range wave motion is
    # controlled separately from visible bubble area and spray.
    relative=hit[:,9]*np.where(hit[:,10]==1,1/.69,1.)
    relV=relative/relative.sum()*385*L**3
    momentum=(-v[:,1])*relV*.74
    p=np.rint(pos[:,[0,2]]/dx+N*.5).astype('i')
    assert np.max(p)<N-1 and np.min(p)>0
    bins=np.rint(hit[:,8]/dt).astype('i')
    idx=np.argsort(bins)
    end=np.searchsorted(bins[idx],np.arange(frames+1))
    smooth=k*np.exp(-.5*(.74*L*k)**2)
    win=np.clip((39-np.hypot(x,z)/L)*.125,0,1)
    win*=win*(3-2*win)
    j=(N-M)//2
    data=[]
    with (d/'waves.rgba16f').open('wb') as dst:
        for f in range(frames):
            ids=idx[end[f]:end[f+1]]
            imp=np.zeros_like(q)
            np.add.at(imp,(p[ids,1],p[ids,0]),momentum[ids]/(dx*dx))
            vel-=smooth*np.fft.rfft2(imp)
            h=np.fft.irfft2(eta)*win
            # Limit extreme slopes where the central cavity is covered by spray.
            h=1.95*L*np.tanh(h/(1.95*L))
            gz,gx=np.gradient(h,dx)
            foam=np.maximum(0,-np.gradient(gx,dx,axis=1)-np.gradient(gz,dx,axis=0))*L
            tile=np.stack([h,gx,gz,foam],axis=-1)[j:j+M,j:j+M]
            assert np.isfinite(tile).all()
            data.append([f, float(h.min()),float(h.max()),float(np.hypot(gx,gz).max()),float(momentum[ids].sum())])
            tile.astype('<f2').tofile(dst)
            eta,vel=drift*(c*eta+s/np.maximum(.0001,omega)*vel),drift*(c*vel-s*omega*eta)
    np.savetxt(d/'waves.csv',data,header='frame,minHeightM,maxHeightM,maxSlope,incidentMomentumScaled',delimiter=',',fmt='%.6g')
    print(label,'min/max height, maximum slope, peak impulse',np.min(data,axis=0),np.max(data,axis=0),flush=True)
if __name__=='__main__':
    bake('Bomb',276)
    bake('Shell',216)
