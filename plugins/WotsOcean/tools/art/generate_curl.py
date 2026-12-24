"""Synthesize a periodic, warped multi-scale turbulence field. No photo inputs."""
from pathlib import Path
import hashlib, json
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent
N = 1024
rng = np.random.default_rng(563031)
y,x = np.indices((N,N))
u,v = np.meshgrid(np.fft.fftfreq(N)*N,np.fft.fftfreq(N)*N)
def spectrum(k,stretch=1.,width=.50):
    radius=np.hypot(u,v*stretch)
    amp=np.exp(-.5*(np.log(np.maximum(.01,radius)/k)/width)**2)
    amp[(radius<1.1)|(radius>440)]=0
    return np.fft.fft2(rng.standard_normal(x.shape))*amp

def unit(f):
    return (f-f.mean())/f.std()

def band(k,stretch=1.):
    return unit(np.fft.ifft2(spectrum(k,stretch)).real)

def spin(k):
    s=spectrum(k,1.18,.36)
    return [unit(np.fft.ifft2(s*1j*t).real) for t in (v,-u)]

def warp(a,dx,dy):
    # Toroidal bilinear pullback along the curl of a stream function.
    X,Y=x+dx,y+dy
    i,j=np.floor(X).astype(int),np.floor(Y).astype(int)
    a0,b0=X-i,Y-j
    return ((1-b0)*((1-a0)*a[j%N,i%N]+a0*a[j%N,(i+1)%N])+
                b0*((1-a0)*a[(j+1)%N,i%N]+a0*a[(j+1)%N,(i+1)%N]))

sx,sy=spin(5)
tx,ty=spin(17)
dx,dy=23*sx+5*tx,23*sy+5*ty
def ink(k,stretch,amount):
    return unit(warp(band(k,stretch),dx*amount,dy*amount))
roll=ink(5,1.5,1)
eddy=ink(14,1.3,.94)
grain=ink(49,1.8,.72)
mist=ink(105,1.32,.46)
r=unit(.84*roll+.51*eddy+.23*grain+.10*mist)
g=unit(.74*ink(7,1.8,1)+.55*ink(23,2,.92)+.32*grain+.17*mist)
b=unit(.58*eddy+.38*ink(34,1.7,.96)+.31*mist+.46*band(3,1.4))
strands=ink(30,1.5,.76)+.33*mist
a=unit(.46*grain+.27*mist+.76*np.exp(-6*strands**2)-.48*np.maximum(0,-eddy))
data=np.rint(np.clip(np.stack([r,g,b,a],-1)*46+127.5,0,255)).astype(np.uint8)
out=ROOT/'Wots_WakeCurl.png'
Image.fromarray(data[::-1]).save(out,compress_level=8)
report={'seed':563031,'sha256':hashlib.sha256(out.read_bytes()).hexdigest()}
for i,ch in enumerate('RGBA'):
    t=data[:,:,i].astype(float)/255
    ratios=[]
    for axis in (0,1):
        diff=np.diff(t,axis=axis)
        ratios.append(float(np.sqrt(np.mean((t.take(0,axis)-t.take(-1,axis))**2)/np.mean(diff**2))))
    assert max(ratios)<1.55 and .46<t.mean()<.54
    report[ch]=dict(mean=float(t.mean()),std=float(t.std()),wrap_rms_ratio=ratios)
(ROOT/'curl.json').write_text(json.dumps(report,indent=2)+'\n')
print(report)
