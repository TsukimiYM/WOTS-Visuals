"""Deterministic surface foam synthesis, in texels on a periodic domain."""
from pathlib import Path
import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parent
LACE = 'Wots_FoamDetail0_Lace.png'
FROTH = 'Wots_FoamDetail1_Froth.png'
N = 1023
Y,X = np.mgrid[:N,:N].astype('f')
U = np.fft.rfftfreq(N).astype('f')[None,:]
V = np.fft.fftfreq(N).astype('f')[:,None]


def blur(a, sx, sy=None, tilt=0):
    if sy is None:
        sy = sx
    kernel = np.exp((-2*np.pi**2)*((sx*(U+tilt*V))**2 + (sy*V)**2))
    return np.fft.irfft2(np.fft.rfft2(a)*kernel, s=a.shape).astype('f')


def unit(a):
    return (a-a.mean())/a.std()


def sample(a, x, y):
    # Wrapped bilinear lookup.
    i, j = np.floor(x).astype('i'), np.floor(y).astype('i')
    p, q = x-i.astype('f'), y-j.astype('f')
    i0, j0, i1, j1 = i%N, j%N, (i+1)%N, (j+1)%N
    return (1-q)*((1-p)*a[j0,i0]+p*a[j0,i1])+q*((1-p)*a[j1,i0]+p*a[j1,i1])


class Foam:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)

    def noise(self, x, y=None, tilt=0):
        return unit(blur(self.rng.standard_normal((N,N),dtype='f'),x,y,tilt))

    def drift(self, bands):
        # Integrate backward in divergence-free eddies. The stream functions
        # and their derivatives repeat across both edges. Work from fine to
        # coarse eddies so fine-scale fraying follows the large folds.
        x,y = X.copy(),Y.copy()
        for sx,sy,amp in bands:
            psi = self.noise(sx,sy)
            vx = np.roll(psi,1,0)-np.roll(psi,-1,0)
            vy = np.roll(psi,-1,1)-np.roll(psi,1,1)
            step = amp/(3*vy.std())
            for _ in range(3):
                x,y = x+step*sample(vx,x,y), y+step*sample(vy,x,y)
        return x,y

    def film(self, nx, ny, x, y):
        # Randomly sized cavities in a stretched sheet. A soft film forms
        # where the first two expanding fronts almost touch.
        sites = self.rng.uniform(.02,.98,(ny,nx,3)).astype('f')
        u,v = X*(nx/N),Y*(ny/N)
        j,i = v.astype('i'), u.astype('i')
        first = np.full_like(X,10)
        second = first.copy()
        for a in range(-2,3):
            for b in range(-2,3):
                px,py,r = sites[(j+b)%ny,(i+a)%nx].transpose(2,0,1)
                d = np.sqrt((u-(i+a).astype('f')-px)**2+(v-(j+b).astype('f')-py)**2)-.34*r
                second = np.minimum(second,np.maximum(d,first))
                first = np.minimum(d,first)
        return sample(second-first,x,y)

    def spray(self, count, radius, stretch=1., tilt=0., ring=0., density=None):
        # Smooth, subpixel solid drops interleaved with broken bubble rims.
        rng = self.rng
        x,y = rng.uniform(0,N,(2,count)).astype('f')
        i,j = x.astype('i'),y.astype('i')
        r = rng.uniform(*radius,count).astype('f')
        light = rng.uniform(.45,1.05,count).astype('f')
        if density is not None:
            light *= density[j,i]
        hollow = rng.random(count) < ring
        angle = rng.uniform(0,2*np.pi,count).astype('f')
        ax,ay = np.cos(angle),np.sin(angle)
        shape = rng.uniform(.83,1.17,count).astype('f')*stretch
        lean = tilt + rng.normal(0,.12,count).astype('f')
        out = np.zeros_like(X)
        m = int(np.ceil(radius[1]*stretch*1.2+1))
        for a in range(-m+1,m+1):
            dx = (i+a).astype('f')-x
            for b in range(-m+1,m+1):
                dy = (j+b).astype('f')-y - lean*dx
                d = np.sqrt((dx/shape)**2+dy**2)
                fill = np.clip((r-d)*.94+.52,0,1)
                if ring:
                    rim = np.maximum(0, 1-abs(d-r+.32)/1.05)
                    rim *= np.clip(.84+.57*(ax*dx+ay*dy)/(d+.01),0,1)
                    fill = np.where(hollow,rim,fill)
                np.maximum.at(out, ((j+b)%N,(i+a)%N), light*fill)
        return out

    def lace(self):
        x,y = self.drift([(1.75,1.05,.27),(5.,2.8,.76),(15,7,2.35),(37,15,6.8),(69,27,9.)])
        gap = self.film(18,39,x,y)
        narrow = self.film(39,74,x,y)
        widths = np.clip(.127+.041*self.noise(24,12)+.022*self.noise(5,3),.05,.25)
        sheet = np.exp(-(gap/widths)**1.48)
        veins = np.exp(-(narrow/.112)**1.52)
        patches = sample(self.noise(14,8),x,y)
        strands = sample(self.noise(11,1.75),x,y)
        base = 1.20*sheet + .73*veins + .138*patches + .108*strands
        base += .082*self.noise(3.3,1.4) + .063*self.noise(.68)
        bubbles = self.spray(24000,(.9,2.65),1.13,0,.73)
        voids = self.spray(25000,(.51,2.14),1.18)
        flecks = self.spray(66000,(.38,1.05),1.25)
        score = base*(1-.85*voids) + .59*bubbles + .58*flecks
        return finish(score,.40,39,.425)

    def froth(self):
        tilt = -.265
        x,y = self.drift([(2.6,2.1,.67),(10,6,1.75)])
        clouds = sample(self.noise(9.2,3.7,tilt),x,y)
        filaments = sample(self.noise(5.5,1.12,tilt),x,y)
        fine = self.noise(1.04,.72,tilt)
        group = np.clip(.75+.21*clouds+.11*filaments,.26,1.15)
        large = self.spray(21000,(1.1,3.),1.10,tilt,.72,group)
        small = self.spray(64000,(.55,1.39),1.19,tilt,.11,group)
        mist = self.spray(79000,(.29,.79),1.32,tilt,0,group)
        spray = np.maximum(large,small) + .76*mist
        score = spray + .116*clouds + .104*filaments + .078*fine
        return finish(score,.30,18,.355)


def finish(score, target, scale, softness):
    # Locally level the sheet, then balance coverage with a smooth curve.
    score = score-.91*blur(score, scale)
    for k in range(3):
        threshold = np.quantile(score,1-target)
        t = np.clip(.5+(score-threshold)/(2*softness),0,1)
        mask = t*t*(3-2*t)
        # Long upper shoulder keeps the fine particulate texture in bright foam.
        hot = np.maximum(0,(score-threshold)/softness)
        mask = np.where(hot>0,.5+.5*np.tanh(1.12*hot),mask)
        if k < 2:
            score -= .90*(blur(mask,scale)-mask.mean())
    mask = np.rint(mask*255).astype('uint8')
    return np.pad(mask,((0,1),(0,1)),mode='wrap')


def generate():
    for name,mask in [(LACE,Foam(4870).lace()),(FROTH,Foam(6187).froth())]:
        print(name, 'bright', (mask>=128).mean(), 'mean', mask.mean()/255, 'zero', (mask==0).mean(), 'white', (mask==255).mean())
        a = Image.fromarray(mask)
        Image.merge('RGBA',(a,)*4).save(OUT/name,compress_level=7)


if __name__ == '__main__':
    generate()
