"""Periodic displacement and rounded cell surfaces, stored x-fastest.
The two tiers use the same cells and phase; only the sampling grid changes.
"""
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1]/'assets'
def bake(n):
    rng=np.random.default_rng(451391)
    # Randomly sized, overlapping spherical parcels distributed on a perturbed grid.
    k=6
    pts=(np.indices((k,k,k)).reshape(3,-1).T+rng.uniform(.025,.975,(k**3,3)))/k
    radius=rng.uniform(.36,.67,len(pts))/k
    axis=(np.arange(n,dtype='f')+.5)/n
    field=np.full((n,n,n),-1.,dtype='f')
    for center,r in zip(pts,radius):
        dx=np.abs(center.astype('f')[:,None]-axis[None,:])
        dx=np.minimum(dx,1-dx)
        idx=[np.flatnonzero(d<.255) for d in dx]
        iz,iy,ix=idx
        length=np.sqrt(dx[0,iz,None,None]**2+dx[1,None,iy,None].reshape(1,-1,1)**2+dx[2,ix]**2)
        patch=np.ix_(*idx)
        field[patch]=np.maximum(field[patch],r-length)
    data=np.empty((n,n,n,4),np.uint8)
    data[...,3]=np.clip(128+field*910,0,255).round()
    freq=np.fft.fftfreq(64)*64
    r2=sum(u*u for u in np.ix_(freq,freq,freq))
    for j in range(3):
        # Concentrate power at large scales; higher octaves are sampled explicitly in shader.
        basis=np.fft.fftn(rng.normal(size=(64,)*3))*(r2+10)**-1.22*np.exp(-r2/129)
        basis[0,0,0]=0
        padded=np.zeros((n,n,n),complex)
        padded[np.ix_(*([freq.astype(int)%n]*3))]=basis
        values=np.fft.ifftn(padded).real
        data[...,j]=np.clip(127.5+values*(44/values.std()),0,255).round()
    data.tofile(root/f'roll{n}.rgba')
    print(n, data.mean(axis=(0,1,2)))
for size in (128,80): bake(size)
