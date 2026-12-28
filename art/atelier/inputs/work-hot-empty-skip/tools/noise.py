"""Tileable wind deformation XYZ and intermittent scalar detail A. Unity x-fastest RGBA32."""
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1]/'assets'
for n in (96,64):
    rng=np.random.default_rng(138802)
    f=np.fft.fftfreq(n)*n
    r2=f[:,None,None]**2+f[None,:,None]**2+f[None,None,:n//2+1]**2
    out=np.empty((n,n,n,4),np.uint8)
    for k in range(4):
        base=3.5 if k<3 else 5.0
        spectrum=(r2+base**2)**(-1.14 if k<3 else -0.94)*np.exp(-r2/(n*.49)**2)
        spectrum[0,0,0]=0
        a=np.fft.irfftn(np.fft.rfftn(rng.standard_normal((n,n,n)))*spectrum)
        out[...,k]=np.clip(np.rint(127.5+43*a/a.std()),0,255)
    out.tofile(root/('eddy%d.rgba'%n))
