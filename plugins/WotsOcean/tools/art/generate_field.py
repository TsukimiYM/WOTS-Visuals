"""Deterministic optical wave data. Requires NumPy and Pillow. No game inputs."""
from pathlib import Path
import hashlib, json
import numpy as np
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parent
n = 1024
rng = np.random.default_rng(566209)
x = np.fft.fftfreq(n) * n
u,v = np.meshgrid(x,x)
k = np.hypot(u,v)
def field(peak, width, directionality):
    # Gaussian white noise has Hermitian Fourier coefficients. Smooth radial
    # bandwidth and broad angular spread avoid integer combs and single trains.
    s = np.fft.fft2(rng.standard_normal((n,n)))
    band = np.exp(-0.25*(np.log(np.maximum(k, .001)/peak)/width)**2)
    s *= band * (1 + directionality*(u*u-v*v)/np.maximum(k*k,1))
    s[(k<1.5)|(k>120)]=0
    return s

def real(s):
    return np.fft.ifft2(s).real

def pack(x):
    return np.rint(np.clip(127.5 + x*32,0,255)).astype('uint8')

h = field(16,.37,.23)
dx,dy = real(1j*u*h),real(1j*v*h)
scale = np.sqrt(.5*(dx.var()+dy.var()))
z = real(h)
a = real(field(4,.39,0))
data = np.stack([pack(t) for t in (dx/scale,dy/scale,z/z.std(),a/a.std())],axis=-1)
# PNG top row is Unity +V. Keep the differential signs in texture coordinates.
path = root/'Wots_WaveField.png'
Image.fromarray(data[::-1]).save(path,compress_level=8)
