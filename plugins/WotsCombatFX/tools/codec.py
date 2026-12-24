"""Local NFV1 decoder / encoder and dimensionless image sampling from the project QA utilities."""
from pathlib import Path
import argparse, struct, hashlib, json
import numpy as np
BASE=Path(__file__).resolve().parents[1]
H=struct.Struct('<4sIIf'); F=struct.Struct('<7f2i')
def parse(blob):
    m,n,nf,stop=H.unpack_from(blob); assert m==b'NFV1' and 4<=n<=96
    header=16+F.size*nf; end=0; fs=[]
    for i in range(nf):
        t,*rest=F.unpack_from(blob,16+i*F.size); lo,sz=rest[:3],rest[3:6]; off,length=rest[6:]
        assert off==end and length>0 and min(sz)>0 and all(np.isfinite([t]+lo+sz))
        v=blob[header+off:header+off+length]; p=0;b=bytearray()
        while p<len(v):
            cmd=v[p]; p+=1; k=((cmd&127)+1)*4
            if cmd>=128: b+=bytes(k)
            else: b+=v[p:p+k]; p+=k
        assert p==length and len(b)==4*n**3
        a=np.frombuffer(b,dtype='u1').reshape(n,n,n,4)
        assert all(not s.any() for s in (a[0],a[-1],a[:,0],a[:,-1],a[:,:,0],a[:,:,-1]))
        assert (a[:,:, :,2:].max(-1)<=a[:,:,:,:2].max(-1)).all()
        fs.append((t,np.array(lo),np.array(sz),a));end+=length
    assert header+end==len(blob) and not fs[-1][3].any() and abs(fs[-1][0]-stop)<1e-4
    return n,stop,fs
def pack(a):
    v=np.ascontiguousarray(a.reshape(-1,4)); mask=v.any(axis=1); changes=np.r_[0, np.flatnonzero(mask[1:]!=mask[:-1])+1,len(mask)]
    out=bytearray()
    for i,j in zip(changes[:-1],changes[1:]):
        on=mask[i]
        for p in range(i,j,128):
            n=min(128,j-p); out.append(n-1+(0 if on else 128))
            if on: out+=v[p:p+n].tobytes()
    return out
def sample(a,x,y,z):
    n=a.shape[0]; coords=[np.clip(k,0,1)*(n-1) for k in [x,y,z]]
    ij=[np.minimum(v.astype('i'),n-2) for v in coords]; w=[(v-i).astype('f') for v,i in zip(coords,ij)]
    i,j,k=ij; u,v,s=w; out=np.zeros_like(a,dtype='f')
    for dz in (0,1):
        for dy in (0,1):
            for dx in (0,1):
                coeff=(s if dz else 1-s)*(v if dy else 1-v)*(u if dx else 1-u)
                out+=coeff[...,None]*a[k+dz,j+dy,i+dx]
    return out
def smooth(a,b,x):
    v=np.clip((x-a)/(b-a),0,1);return v*v*(3-2*v)
