"""Self-contained GPU 3D Navier-Stokes fluid simulation & NFV1 volume baker for NavalFX V10G2.
Bakes four genuinely distinct, floor-free, physically simulated 3D explosion families:
  1. Heavy (DX=0.25m, 0..10.25s, 48 keyframes): 32^3 Low / 44^3 HQ
     Heavy naval shell hits (>155mm), secondary explosions, air-to-ship crash, large land hits.
  2. Small (DX=0.15m, 0..5.00s, 36 keyframes):  28^3 Low / 38^3 HQ
     explosionVerySmall (ship compartment/weapon destruction + light/AP bombs), <=155mm shells, small land hits.
  3. Mag   (DX=0.34m, 0..13.50s, 48 keyframes): 32^3 Low / 44^3 HQ
     Catastrophic magazine detonations (explosionMagazine) & 500-1000kg heavy bombs (explosionLarge).
  4. Sub   (DX=0.18m, 0..5.50s, 32 keyframes):  28^3 Low / 36^3 HQ
     Underwater detonations (underwaterExplosion) & hull-crush cavitation clouds (implosion).

Both simulations run in true free 3D air (zero solid floor, zero wall-jet pancake skirt),
so explosions sit naturally via _CameraDepthTexture on decks and remain organic, rounded,
turbulent 3D fireballs/plumes on hull sides, turrets, and superstructures.

NFV1 RGBA8 voxel channels (with premultiplied lighting for artifact-free trilinear filtering):
  R = optical soot/smoke density (0..255)
  G = temperature / incandescence (0..255)
  B = max(R, G) * sky_transmittance (rotation-invariant vertical sky light)
  A = max(R, G) * isotropic_6dir_ao (sculptural cauliflower crevice occlusion)

Runtime dependencies for regeneration only: numpy, NVIDIA OpenCL (Windows OpenCL.dll),
optional Pillow for diagnostic preview sheets. Building/packaging never requires GPU re-bake.
"""
from pathlib import Path
import argparse
import ctypes as C
from ctypes import byref as ref, c_int as I, c_void_p as P, c_size_t as S
import hashlib
import struct
import time
import numpy as np

KEYFRAMES_HEAVY = [
    0, 1, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20,
    22, 24, 28, 32, 36, 40, 44, 48, 52, 56, 60, 64,
    68, 72, 80, 88, 96, 104, 112, 120, 128, 136, 144, 152,
    160, 168, 176, 184, 192, 200, 208, 216, 224, 232, 240, 246,
]
assert len(KEYFRAMES_HEAVY) == 48

KEYFRAMES_SMALL = [
    0, 1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16,
    18, 20, 22, 24, 27, 30, 33, 36, 40, 44, 48, 52,
    56, 60, 66, 72, 78, 84, 90, 96, 102, 108, 114, 120,
]
assert len(KEYFRAMES_SMALL) == 36

KEYFRAMES_SUB = [
    0, 1, 2, 3, 4, 6, 8, 10, 12, 15, 18, 21,
    24, 28, 32, 36, 40, 45, 50, 56, 62, 68, 74, 80,
    86, 92, 98, 104, 110, 118, 125, 132,
]
assert len(KEYFRAMES_SUB) == 32

KEYFRAMES_MAG = [
    0, 1, 2, 4, 6, 8, 10, 12, 15, 18, 21, 24,
    28, 32, 36, 42, 48, 54, 60, 66, 72, 80, 88, 96,
    104, 112, 120, 130, 140, 150, 160, 170, 180, 190, 200, 210,
    220, 230, 240, 250, 260, 270, 280, 290, 300, 310, 318, 324,
]
assert len(KEYFRAMES_MAG) == 48


# ---------- Minimal OpenCL 1.2 Driver (Windows x64) ----------
class GPU:
    def __init__(self, code: str, flags: str):
        self.dll = C.WinDLL("OpenCL.dll")
        platforms = (P * 16)()
        n = I()
        self._call("GetPlatformIDs", 16, platforms, ref(n))
        dev = None
        dev_name = ""
        for platform in platforms[: n.value]:
            cand = P()
            if not self.dll.clGetDeviceIDs(P(platform), S(4), 1, ref(cand), None):
                buf = C.create_string_buffer(256)
                self._call("GetDeviceInfo", cand, 0x102B, S(256), buf, None)
                name_s = buf.value.decode(errors="replace")
                if "NVIDIA" in name_s:
                    dev = cand
                    dev_name = name_s
                    break
                if dev is None:
                    dev = cand
                    dev_name = name_s
        if dev is None:
            raise RuntimeError("No OpenCL GPU found")
        print(f"[OpenCL] {dev_name}", flush=True)
        self.ctx = self._create("Context", None, 1, ref(dev), None, None)
        self.q = self._create("CommandQueue", self.ctx, dev, S(0))
        src = C.c_char_p(code.encode("utf-8"))
        self.prg = self._create("ProgramWithSource", self.ctx, 1, ref(src), None)
        self.kernels = {}
        err = self.dll.clBuildProgram(self.prg, 1, ref(dev), flags.encode("utf-8"), None, None)
        if err:
            buf = C.create_string_buffer(131072)
            self._call("GetProgramBuildInfo", self.prg, dev, 0x1183, S(len(buf)), buf, None)
            print(buf.value.decode(errors="replace"))
            raise RuntimeError(f"OpenCL build failed: {err}")

    def _check(self, err, where):
        if err:
            raise RuntimeError(f"{where}: OpenCL {err}")

    def _call(self, name, *args):
        self._check(getattr(self.dll, "cl" + name)(*args), name)

    def _create(self, name, *args):
        f = getattr(self.dll, "clCreate" + name)
        f.restype = P
        err = I()
        handle = P(f(*args, ref(err)))
        self._check(err.value, name)
        return handle

    def alloc(self, size):
        buf = self._create("Buffer", self.ctx, S(1), S(size), None)
        self.zero(buf, size)
        return buf

    def zero(self, buf, size):
        self._call("EnqueueFillBuffer", self.q, buf, ref(I(0)), S(4), S(0), S(size), 0, None, None)

    def run(self, name, grid, *args):
        if name not in self.kernels:
            self.kernels[name] = self._create("Kernel", self.prg, name.encode("utf-8"))
        k = self.kernels[name]
        for i, a in enumerate(args):
            arg = I(a) if isinstance(a, int) else C.c_float(a) if isinstance(a, float) else a
            self._call("SetKernelArg", k, i, S(C.sizeof(arg)), ref(arg))
        self._call("EnqueueNDRangeKernel", self.q, k, len(grid), None, (S * len(grid))(*grid), None, 0, None, None)

    def read(self, mem, arr):
        self._call("EnqueueReadBuffer", self.q, mem, 1, S(0), S(arr.nbytes), P(arr.ctypes.data), 0, None, None)

    def sync(self):
        self._call("Finish", self.q)

    def release(self):
        for k in self.kernels.values():
            self.dll.clReleaseKernel(k)
        self.kernels.clear()
        self.dll.clReleaseProgram(self.prg)
        self.dll.clReleaseCommandQueue(self.q)
        self.dll.clReleaseContext(self.ctx)


# ---------- OpenCL Free-Space 3D Navier-Stokes Solver ----------
FLOW_CL = r"""
#define XY (X*Y)
#define ID(x,y,z) ((x)+X*(y)+XY*(z))
#define GID int x=get_global_id(0),y=get_global_id(1),z=get_global_id(2),i=ID(x,y,z)
#define GRID ((int3)(x,y,z))
#define CELL convert_float3(GRID)
#define BASE ((float3)(BASE_X, BASE_Y, BASE_Z))
#define POS (BASE+(CELL+.5f)*DX)
#define WIND ((float3)(WIND_X, 0.f, WIND_Z))
#define MAX_X (BASE_X + X * DX)
#define MAX_Y (BASE_Y + Y * DX)
#define MAX_Z (BASE_Z + Z * DX)

inline float sat(float x){ return clamp(x,0.f,1.f); }
inline float3 unit(float3 p){ return p*rsqrt(dot(p,p)+.0001f); }
inline float rnd(int3 p){
    uint h=as_uint(p.x)*1894933677u ^ as_uint(p.y)*283349129u ^ as_uint(p.z)*462580879u ^ SEED;
    h^=h>>16; h*=0x7feb352du; h^=h>>15; h*=0x846ca68bu; h^=h>>16;
    return convert_float(h)*4.656612873e-10f - 1.f;
}
inline float noise(float3 p){
    int3 a=convert_int3_rtn(p);
    float3 u=p-floor(p); u=u*u*(3.f-2.f*u);
    int3 dx=(int3)(1,0,0),dy=dx.zxy,dz=dy.zxy;
    return mix(mix(mix(rnd(a),rnd(a+dx),u.x),mix(rnd(a+dy),rnd(a+dy+dx),u.x),u.y),
               mix(mix(rnd(a+dz),rnd(a+dz+dx),u.x),mix(rnd(a+dy+dz),rnd(a+dy+dz+dx),u.x),u.y),u.z);
}
inline float3 noise3(float3 p){
    return (float3)(noise(p),noise(p+31.47f),noise(p-11.35f));
}
inline int stencil(float3 p, float3 *w){
    p=clamp(p,0.f,(float3)(X-1.001f,Y-1.001f,Z-1.001f));
    int3 a=convert_int3_rtz(p); *w=p-convert_float3(a);
    return ID(a.x,a.y,a.z);
}
inline float4 tri(global const float4 *a, float3 p){
    float3 w;
    int j=stencil(p,&w);
    return mix(mix(mix(a[j],a[j+1],w.x),mix(a[j+X],a[j+X+1],w.x),w.y),
               mix(mix(a[j+XY],a[j+XY+1],w.x),mix(a[j+XY+X],a[j+XY+X+1],w.x),w.y),w.z);
}
inline float4 limit8(global const float4 *a,float3 p,float4 value) {
    float3 w;
    int j=stencil(p,&w);
    float4 A=a[j],B=a[j+1],C=a[j+X],D=a[j+X+1],
        E=a[j+XY],F=a[j+XY+1],G=a[j+XY+X],H=a[j+XY+X+1];
    return clamp(value, min(min(min(A,B),min(C,D)), min(min(E,F),min(G,H))),
                        max(max(max(A,B),max(C,D)), max(max(E,F),max(G,H))));
}
kernel void turbulence(global float4 *turb){
    GID;
    float3 p=POS * TURB_FREQ;
    float3 v=1.55f*noise3(p*.49f)+noise3(p*1.08f)+.49f*noise3(p*2.13f);
    turb[i]=(float4)(v,noise(p*.83f+71.f)+.46f*noise(p*1.74f-33.f)+.28f*noise(p*3.51f));
}
inline float3 centered(global const float4* v, int i,int x,int y,int z){
    return .5f*(v[i].xyz+(float3)(x?v[i-1].x:0.f, y?v[i-X].y:0.f,z?v[i-XY].z:0.f));
}
kernel void tocenter(global const float4 *v, global float4 *cv){
    GID;
    cv[i]=(float4)(centered(v,i,x,y,z),0.f);
}
kernel void predictor(global const float4* v,global const float4* q,global float4* va,global float4* qa,global const float4* cv,float step){
    GID;
    float3 u=cv[i].xyz+WIND;
    float3 mid=CELL-.5f*step*u;
    float3 dep=CELL-step*(WIND+tri(cv,mid).xyz);
    va[i]=tri(v,dep);
    qa[i]=tri(q,dep);
}
kernel void correct(global const float4* v,global const float4* q,
                    global const float4* va,global const float4* qa,
                    global float4* vb,global float4* qb,global const float4* cv,float step){
    GID;
    float3 u=cv[i].xyz+WIND;
    float3 dep=CELL-step*(WIND+tri(cv,CELL-.5f*step*u).xyz);
    float3 rev=CELL+step*(WIND+tri(cv,CELL+.5f*step*u).xyz);
    float4 vc=va[i]+.39f*(v[i]-tri(va,rev));
    float4 qc=qa[i]+.475f*(q[i]-tri(qa,rev));
    vb[i]=limit8(v,dep,vc);
    qb[i]=limit8(q,dep,qc);
}
kernel void curlfield(global const float4 *v, global float4 *omega) {
    GID;
    float3 vx=.5f*(v[x<X-1?i+1:i].xyz-v[x?i-1:i].xyz);
    float3 vy=.5f*(v[y<Y-1?i+X:i].xyz-v[y?i-X:i].xyz);
    float3 vz=.5f*(v[z<Z-1?i+XY:i].xyz-v[z?i-XY:i].xyz);
    float3 w=(float3)(vy.z-vz.y,vz.x-vx.z,vx.y-vy.x)/DX;
    omega[i]=(float4)(w,length(w));
}
inline float3 curlTurb(global const float4 *turb, float3 cellPos) {
    float step = max(1.f, .45f / (DX * TURB_FREQ));
    float inv2h = .5f / (step * DX * TURB_FREQ);
    float3 xp=tri(turb,cellPos+(float3)(step,0.f,0.f)).xyz;
    float3 xm=tri(turb,cellPos-(float3)(step,0.f,0.f)).xyz;
    float3 yp=tri(turb,cellPos+(float3)(0.f,step,0.f)).xyz;
    float3 ym=tri(turb,cellPos-(float3)(0.f,step,0.f)).xyz;
    float3 zp=tri(turb,cellPos+(float3)(0.f,0.f,step)).xyz;
    float3 zm=tri(turb,cellPos-(float3)(0.f,0.f,step)).xyz;
    return inv2h*(float3)((yp.z-ym.z)-(zp.y-zm.y),
                          (zp.x-zm.x)-(xp.z-xm.z),
                          (xp.y-xm.y)-(yp.x-ym.x));
}
// Exact analytical divergence-free 3D Gaussian vortex ring: v = curl(f * (ax x r)).
// Preserved 100% by Poisson pressure projection -> genuine violent toroidal lobe turnover!
inline float3 vortexRing(float3 p, float3 c, float3 ax, float Rr, float Rh) {
    float3 r=p-c;
    float h=dot(r,ax);
    float3 rp=r-ax*h;
    float rho2=dot(rp,rp);
    float invRr2=1.f/(Rr*Rr);
    float invRh2=1.f/(Rh*Rh);
    float f=exp(-.5f*(rho2*invRr2+h*h*invRh2));
    return f*((2.f-rho2*invRr2)*ax+(h*invRh2)*rp);
}

// BURST_KERNEL_HERE

// Pure open-air Dirichlet pressure boundary on all 6 domain walls (zero solid floor!).
#define MG int x=get_global_id(0),y=get_global_id(1),z=get_global_id(2),N=get_global_size(0),M=get_global_size(1),L=get_global_size(2),i=x+sx*y+sy*z
inline float neighbours(global const float *p, int i,int x,int y,int z,int N,int M,int L,int sx,int sy){
    return (x?p[i-1]:0.f)+(x<N-1?p[i+1]:0.f)
         +(y?p[i-sx]:0.f)+(y<M-1?p[i+sx]:0.f)
         +(z?p[i-sy]:0.f)+(z<L-1?p[i+sy]:0.f);
}
kernel void jacobi(global const float *rhs, global const float *p, global float *out,int sx,int sy){
    MG;
    float u=(neighbours(p,i,x,y,z,N,M,L,sx,sy)-rhs[i])/6.f;
    out[i]=mix(p[i],u,.79f);
}
kernel void residual(global const float* rhs,global const float* p,global float* out,int sx,int sy){
    MG;
    out[i]=rhs[i]+6.f*p[i]-neighbours(p,i,x,y,z,N,M,L,sx,sy);
}
kernel void restrict8(global const float* v,global float* out,int sx,int sy){
    MG;
    int j=2*x+4*sx*y+8*sy*z;
    int a=2*sx,b=4*sy;
    out[i]=.5f*(v[j]+v[j+1]+v[j+a]+v[j+a+1]+v[j+b]+v[j+b+1]+v[j+b+a]+v[j+b+a+1]);
}
kernel void prolong(global const float* v,global float* p,int sx,int sy){
    MG;
    int a=sx/2,b=sy/4,j=x/2+(y/2)*a+(z/2)*b;
    int u=(x==0||x==N-1)?0:((x&1)?1:-1);
    int w=(y==0||y==M-1)?0:((y&1)?a:-a);
    int k=(z==0||z==L-1)?0:((z&1)?b:-b);
    p[i]+=mix(mix(mix(v[j],v[j+u],.25f),mix(v[j+w],v[j+w+u],.25f),.25f),
              mix(mix(v[j+k],v[j+k+u],.25f),mix(v[j+w+k],v[j+w+k+u],.25f),.25f),.25f);
}
kernel void project(global float4* vel,global const float* p){
    GID;
    float3 correction=(float3)(x<X-1?p[i+1]:0.f,y<Y-1?p[i+X]:0.f,z<Z-1?p[i+XY]:0.f)-p[i];
    float3 v=vel[i].xyz-correction;
    v*=min(1.f,MAX_SPEED*rsqrt(dot(v,v)+1e-6f));
    vel[i]=(float4)(v,0.f);
}
kernel void pack(global const float4* state,global ushort *out, float t){
    GID;
    float4 q=state[i];
    float3 p=POS;
    float margin=min(min(p.x-BASE_X,MAX_X-p.x),min(min(p.z-BASE_Z,MAX_Z-p.z),min(p.y-BASE_Y,MAX_Y-p.y)));
    float fade=smoothstep(FADE_EDGE_LO,FADE_EDGE_HI,margin)*(1.f-smoothstep(FADE_T0,FADE_T1,t));
    int den=convert_int_rte(sat(PACK_GAIN*q.x*fade)*255.f);
    int temp=convert_int_rte(sat(q.y*fade)*255.f);
    if(!all(isfinite(q))){ out[i]=0xff00; return; }
    out[i]=(ushort)((den||temp)?(den+256*temp):0);
}
"""

BURST_HEAVY_CL = r"""
// Free-space 3D heavy naval shell/bomb explosion (ZERO solid floor, ZERO wall-jet pancake!).
// Organic multi-lobe detonation -> toroidal vortex roll-up -> buoyant dark cauliflower smoke plume.
kernel void react(global float4* vel,global float4* state,global const float4* omega,
                  global const float4* turb,float t,float dt,int initialize) {
    GID;
    float3 p=POS;
    float3 v=vel[i].xyz;
    float4 q=state[i];
    float4 nd=turb[i];
    float3 grad=(float3)(omega[x<X-1?i+1:i].w-omega[x?i-1:i].w,
                         omega[y<Y-1?i+X:i].w-omega[y?i-X:i].w,
                         omega[z<Z-1?i+XY:i].w-omega[z?i-XY:i].w);
    float3 vc=cross(unit(grad),omega[i].xyz);
    float active=sat(2.f*q.x+q.y+q.w);
    float3 eddy=nd.xyz;
    if(active>.001f) eddy=tri(turb,CELL-(t/DX)*(WIND+(float3)(-.45f,2.7f,.28f))).xyz;
    float shear=smoothstep(.04f,.68f,t);
    v+=dt*(DX*(.15f+(2.6f+2.3f*shear)*active)*vc + active*eddy*(.95f+shear*(1.55f+2.5f*q.y)));

    // Combustion & turbulent entrainment cooling (rich dark soot contrast against incandescent core)
    float mixing=sat(1.f-1.15f*q.w);
    float burn=min(q.z,dt*(.52f+.62f*mixing)*smoothstep(.08f,.25f,q.y));
    q.z-=burn;
    q.y+=burn*1.32f*sat(1.20f-q.y);
    q.x+=burn*.54f;
    q.w+=burn*.26f;
    q.y*=exp(-dt*(.74f+.62f*q.y+2.35f*mixing));
    q.w*=exp(-dt*(.34f+.19f*mixing));
    q.x*=exp(-dt*(.085f+.14f*mixing+.80f*smoothstep(4.2f,8.2f,t)));

    // Thermal buoyancy lifts the fireball naturally & curls its lower skirt into a vortex ring
    float buoyancy=9.81f*sat(.78f*q.y+.98f*q.w)-.14f*q.x;
    v.y+=dt*buoyancy;
    v*=exp(-dt*(.125f+.011f*length(v)+.30f*(1.f-active)));
    v.xz*=exp(-dt*(.12f+.07f*smoothstep(2.f,12.f,p.y)));

    if(initialize) {
        // Multi-lobe asymmetric naval detonation (primary core + 2 off-center blast pockets + dark cordite shroud)
        float3 r=p-(float3)(-.12f,1.45f,.08f);
        float3 rEll=r*(float3)(.92f,1.06f,.96f);
        float3 dir=unit(r);
        float n=noise(dir*1.90f+3.7f)+.50f*noise(dir*3.65f-1.25f)+.24f*noise(dir*6.9f+5.1f);
        float s0=1.f-smoothstep(1.65f,3.15f,length(rEll)-.86f*n-.26f*nd.w);
        float3 r1=p-(float3)(1.85f,1.15f,-1.05f);
        float3 r2=p-(float3)(-1.55f,2.10f,1.35f);
        float s1=1.f-smoothstep(1.05f,2.30f,length(r1)-.45f*nd.w);
        float s2=1.f-smoothstep(1.10f,2.45f,length(r2)-.48f*nd.w);
        float s=sat(max(s0, max(.88f*s1, .84f*s2)));

        // Thick irregular peripheral dark cordite/oil soot shell enveloping the glowing core
        float rim0=1.f-smoothstep(2.40f,4.35f,length(rEll)-.82f*n-.36f*nd.w);
        float rim1=1.f-smoothstep(1.85f,3.55f,length(r1-(float3)(.6f,-.2f,-.3f))-.42f*nd.w);
        float rim2=1.f-smoothstep(1.90f,3.60f,length(r2-(float3)(-.5f,.2f,.4f))-.45f*nd.w);
        float rim=sat(max(rim0, max(.82f*rim1, .80f*rim2)));

        float3 roll=noise3(1.25f*p+6.f);
        float mixf=sat(.55f+.52f*noise(p*.78f+8.3f)+.30f*nd.w);
        float coreHot=smoothstep(.18f,.85f,s);
        q=(float4)(.48f+.28f*mixf, (.82f+.42f*mixf)*coreHot, max(.05f,-.10f+1.58f*mixf)*coreHot, 1.0f)*s;
        // Cool dense black-soot billows wrap around and between the hot fiery lobes from t=0
        float shell=rim*(1.f-coreHot*.85f);
        q.x+=.52f*shell*max(.16f,.85f+.85f*nd.w);
        q.w+=.28f*shell;
        float lobeJet=max(0.f,n);
        v+=rim*(6.4f*roll+3.1f*noise3(p*.82f))+s*dir*(2.6f+4.4f*lobeJet);
        v+=s*((float3)(-1.8f,6.2f,-.9f)+1.45f*nd.xyz-.55f*WIND);
    }

    // Isotropic outer-fringe cooling: thin protruding tongues cool rapidly into dark oily smoke
    float distCenter=length(p-(float3)(0.f,2.2f,0.f));
    if(t<2.8f && q.w>.002f){
        float exposure=smoothstep(4.2f,10.2f,distCenter);
        float cool=exposure*(1.45f+1.75f*mixing+.55f*nd.w);
        float u=exp(-dt*cool);
        q.z*=u*u; q.y*=u; q.w*=sqrt(u);
        q.x+=dt*q.w*.24f*cool;
    }

    // Compact 3D breach afterburn near impact origin (no flat plane!)
    float3 bp=p-(float3)(0.f,.85f,0.f);
    if(t<1.95f && dot(bp,bp)<9.f){
        float d=length(bp*(float3)(1.04f,1.18f,1.04f))-.34f*nd.w;
        float feed=(1.f-smoothstep(.42f,1.95f,d))*(1.f-smoothstep(.60f,1.90f,t));
        q=max(q,feed*(float4)(.55f,.62f+.14f*nd.w,.44f+.22f*nd.w,.74f));
    }

    float boundary=min(min(p.x-BASE_X,MAX_X-p.x),min(min(p.z-BASE_Z,MAX_Z-p.z),min(p.y-BASE_Y,MAX_Y-p.y)));
    v*=smoothstep(.35f,3.6f,boundary);
    vel[i]=(float4)(v,0.f);
    state[i]=clamp(q,0.f,1.28f);
}
kernel void divergence(global const float4* v,global const float4* q,global float* rhs,float t,float strength){
    GID;
    float3 u=v[i].xyz;
    float d=u.x-(x?v[i-1].x:0.f)+u.y-(y?v[i-X].y:0.f)+u.z-(z?v[i-XY].z:0.f);
    float parcel=smoothstep(.15f,.90f,q[i].w);
    float expansion=strength*1.58f*exp(-t/.78f)/(t+.068f);
    rhs[i]=d-DX*expansion*parcel*(.74f+.275f*min(1.28f,q[i].z));
}
"""

BURST_SMALL_CL = r"""
// Free-space 3D small/medium naval blast (compartment/turret destruction, 25-60kg & AP bombs, <=155mm shells).
// Plump sculptural rolling cauliflower billows (zero spikes, zero smooth-potato look), crisp asymmetric gust.
kernel void react(global float4* vel,global float4* state,global const float4* omega,
                  global const float4* turb,float t,float dt,int initialize) {
    GID;
    float3 p=POS;
    float3 v=vel[i].xyz;
    float4 q=state[i];
    float4 nd=turb[i];
    float3 grad=(float3)(omega[x<X-1?i+1:i].w-omega[x?i-1:i].w,
                         omega[y<Y-1?i+X:i].w-omega[y?i-X:i].w,
                         omega[z<Z-1?i+XY:i].w-omega[z?i-XY:i].w);
    float3 vc=cross(unit(grad),omega[i].xyz);
    float active=sat(2.2f*q.x+q.y+q.w);
    float3 curlE=(float3)(0.f);
    if(active>.001f){
        float3 adv1=CELL-(t/DX)*(WIND+(float3)(-.55f,3.2f,.35f));
        float3 adv2=CELL-(t/DX)*(float3)(1.15f,1.8f,-.95f)+(float3)(19.f,11.f,27.f);
        curlE=.65f*curlTurb(turb,adv1)+.35f*curlTurb(turb,adv2);
    }
    float shear=smoothstep(.02f,.25f,t);
    v+=dt*(DX*(.22f+(2.7f+2.2f*shear)*active)*vc + active*curlE*(1.55f+shear*(1.85f+2.45f*q.y)));

    // Snappy small-charge combustion + vivid dark-soot vs glowing-lobe contrast
    float mixing=sat(1.f-1.14f*q.w);
    float flameSheet=smoothstep(.08f,.24f,q.y)*(.45f+1.65f*mixing*(1.15f-.65f*mixing));
    float burn=min(q.z,dt*(1.15f*flameSheet));
    q.z-=burn;
    q.y+=burn*1.36f*sat(1.24f-q.y);
    q.x+=burn*.64f;
    q.w+=burn*.30f;
    q.y*=exp(-dt*(1.18f+.92f*q.y+3.30f*mixing));
    q.w*=exp(-dt*(.55f+.28f*mixing));
    q.x*=exp(-dt*(.135f+.19f*mixing+1.32f*smoothstep(2.0f,4.1f,t)));

    // Unsaturated baroclinic buoyancy: hot billows punch up through cooler outer soot
    float hotBuoy=9.6f*q.y*q.y + 8.4f*q.w - 1.25f*q.x*sat(1.f-1.45f*q.y);
    v.y+=dt*clamp(hotBuoy,-2.6f,18.5f);
    v*=exp(-dt*(.23f+.019f*length(v)+.44f*(1.f-active)));
    v.xz*=exp(-dt*(.16f+.09f*smoothstep(1.f,7.f,p.y)));

    // Single tilted divergence-free mushroom torus (0.02..0.55s) + curl eddies -> plump rolling turnover!
    if(t>.02f && t<.55f && active>.04f){
        float fade=smoothstep(.55f,.07f,t);
        float grow=1.f+.40f*smoothstep(.03f,.48f,t);
        float3 c1=(float3)(WIND_X*t*.55f, .92f+3.1f*t, WIND_Z*t*.55f);
        float3 ax1=normalize((float3)(-.14f,.98f,.14f));
        v+=dt*fade*active*(10.5f*vortexRing(p,c1,ax1,1.30f*grow,.95f*grow));
    }

    if(initialize) {
        // 5 plump overlapping rounded lobes (smooth blend, ZERO high-freq needle spikes!)
        float3 c0=(float3)(.02f,.82f,-.02f);
        float3 r=p-c0;
        float3 rEll=r*(float3)(.94f,1.02f,.95f);
        float3 dir=unit(r);
        float n=noise(dir*1.85f+6.3f)+.36f*noise(dir*3.30f-2.15f);
        float s0=1.f-smoothstep(.88f,1.65f,length(rEll)-.38f*n-.14f*nd.w);
        float3 r1=p-(float3)(.92f,.64f,.58f);
        float3 r2=p-(float3)(-.88f,1.08f,-.52f);
        float3 r3=p-(float3)(.20f,1.32f,-.76f);
        float3 r4=p-(float3)(-.55f,.52f,.72f);
        float s1=1.f-smoothstep(.62f,1.34f,length(r1)-.18f*nd.w);
        float s2=1.f-smoothstep(.64f,1.36f,length(r2)-.18f*nd.w);
        float s3=1.f-smoothstep(.58f,1.28f,length(r3)-.16f*nd.w);
        float s4=1.f-smoothstep(.58f,1.26f,length(r4)-.16f*nd.w);
        float s=sat(1.f-(1.f-s0)*(1.f-.82f*s1)*(1.f-.82f*s2)*(1.f-.78f*s3)*(1.f-.76f*s4));

        // Plump asymmetric outer dark-cordite gust shroud
        float rim0=1.f-smoothstep(1.26f,2.40f,length(rEll)-.36f*n-.20f*nd.w);
        float rim1=1.f-smoothstep(.96f,1.94f,length(r1-(float3)(.42f,-.08f,.30f))-.18f*nd.w);
        float rim2=1.f-smoothstep(.94f,1.90f,length(r2-(float3)(-.38f,.06f,-.26f))-.18f*nd.w);
        float rim=sat(max(rim0, max(.86f*rim1, .84f*rim2)));

        // Sculptural hot/cool cordite marbling so bright lobes & dark crevices interleave from t=0
        float marb=sat(.46f+.58f*noise(p*1.75f+4.1f)+.32f*nd.w);
        float coreHot=smoothstep(.18f,.84f,s)*smoothstep(.18f,.74f,marb+.18f*s);
        q=(float4)(.55f+.30f*marb, (.92f+.36f*marb)*coreHot, max(.06f,-.04f+1.58f*marb)*coreHot, 1.0f)*s;
        float shell=rim*(1.f-coreHot*.82f);
        q.x+=.64f*shell*max(.20f,.88f+.78f*nd.w);
        q.w+=.28f*shell;

        // Exact divergence-free tilted mushroom torus + normalized 3D curl eddies + outer gust cuff
        float3 ax1=normalize((float3)(-.14f,.98f,.14f));
        float3 vTor=5.2f*vortexRing(p,c0,ax1,1.25f,.92f);
        float3 cEddy=curlTurb(turb,CELL);
        float gustMask=sat(.34f+.82f*noise(dir*1.45f+(float3)(2.1f,-.4f,3.2f)));
        v+=shell*dir*(10.5f*gustMask)+rim*(2.4f*cEddy);
        v+=s*(vTor+2.2f*cEddy+dir*(1.9f+.85f*smoothstep(-.3f,.8f,n))+(float3)(.45f,2.2f,.28f)-.45f*WIND);
    }

    // Isotropic outer cooling: protruding rolling lobes cool quickly into dark velvety smoke
    float3 cCool=(float3)(WIND_X*t*.45f, 1.20f+2.5f*t, WIND_Z*t*.45f);
    float distCenter=length(p-cCool);
    if(t<1.6f && q.w>.002f){
        float exposure=smoothstep(1.95f,4.8f,distCenter);
        float cool=exposure*(2.05f+2.15f*mixing+.55f*nd.w);
        float u=exp(-dt*cool);
        q.z*=u*u; q.y*=u; q.w*=sqrt(u);
        q.x+=dt*q.w*.26f*cool;
    }

    // Brief rising core feed inside the lower torus (cuts off early -> zero orphaned ember!)
    float3 bp=p-(float3)(-.22f*sin(t*7.f), .75f+2.2f*t, .20f*cos(t*6.f));
    if(t<.48f && dot(bp,bp)<3.2f){
        float d=length(bp*(float3)(1.04f,1.12f,1.04f))-.18f*nd.w;
        float feed=(1.f-smoothstep(.25f,1.05f,d))*(1.f-smoothstep(.15f,.46f,t));
        q=max(q,feed*(float4)(.54f,.72f+.16f*nd.w,.48f+.22f*nd.w,.76f));
        v.y+=dt*feed*(6.0f+2.4f*nd.y);
    }

    float boundary=min(min(p.x-BASE_X,MAX_X-p.x),min(min(p.z-BASE_Z,MAX_Z-p.z),min(p.y-BASE_Y,MAX_Y-p.y)));
    v*=smoothstep(.25f,2.2f,boundary);
    vel[i]=(float4)(v,0.f);
    state[i]=clamp(q,0.f,1.28f);
}
kernel void divergence(global const float4* v,global const float4* q,global float* rhs,float t,float strength){
    GID;
    float3 u=v[i].xyz;
    float d=u.x-(x?v[i-1].x:0.f)+u.y-(y?v[i-X].y:0.f)+u.z-(z?v[i-XY].z:0.f);
    float parcel=smoothstep(.15f,.90f,q[i].w);
    float expansion=strength*1.58f*exp(-t/.20f)/(t+.038f);
    rhs[i]=d-DX*expansion*parcel*(.74f+.275f*min(1.28f,q[i].z));
}
"""

BURST_SUB_CL = r"""
// Free-space 3D underwater explosion & cavitation bubble globe (torpedo underwater / depth charge / sub implosion).
// High water drag damps early shock expansion; brief muffled flash quenches fast; buoyant bubble cloud rises & churns.
kernel void react(global float4* vel,global float4* state,global const float4* omega,
                  global const float4* turb,float t,float dt,int initialize) {
    GID;
    float3 p=POS;
    float3 v=vel[i].xyz;
    float4 q=state[i];
    float4 nd=turb[i];
    float3 grad=(float3)(omega[x<X-1?i+1:i].w-omega[x?i-1:i].w,
                         omega[y<Y-1?i+X:i].w-omega[y?i-X:i].w,
                         omega[z<Z-1?i+XY:i].w-omega[z?i-XY:i].w);
    float3 vc=cross(unit(grad),omega[i].xyz);
    float active=sat(2.2f*q.x+q.y+q.w);
    float3 eddy=nd.xyz;
    if(active>.001f) eddy=tri(turb,CELL-(t/DX)*(WIND+(float3)(0.f,1.8f,0.f))).xyz;
    float shear=smoothstep(.04f,.55f,t);
    v+=dt*(DX*(.25f+(3.4f+2.6f*shear)*active)*vc + active*eddy*(.85f+shear*1.45f));

    // Rapid water quenching of initial flash; persistent aerated bubble density q.x
    float mixing=sat(1.f-1.10f*q.w);
    q.y*=exp(-dt*(5.2f+2.8f*mixing));
    q.z*=exp(-dt*(3.4f+1.5f*mixing));
    q.w*=exp(-dt*(.34f+.22f*mixing));
    q.x*=exp(-dt*(.11f+.18f*mixing+1.15f*smoothstep(2.6f,4.9f,t)));

    // Buoyant gas bubbles rising smoothly through dense ocean water
    float buoyancy=6.4f*sat(.45f*q.x+.85f*q.w);
    v.y+=dt*buoyancy;
    // Strong hydrodynamic drag in liquid water
    v*=exp(-dt*(.68f+.042f*length(v)+.55f*(1.f-active)));

    if(initialize) {
        float3 r=p;
        float3 dir=unit(r);
        float n=noise(dir*2.2f+5.3f)+.48f*noise(dir*4.4f-1.9f)+.22f*noise(dir*7.8f+3.1f);
        float s=1.f-smoothstep(1.15f,2.25f,length(r)-.42f*n-.18f*nd.w);
        float rim=1.f-smoothstep(1.65f,2.95f,length(r)-.38f*n-.22f*nd.w);
        float3 roll=noise3(1.65f*p+4.4f);
        float core=smoothstep(.20f,.88f,s);
        q=(float4)(.72f+.28f*core, .96f*core, .85f*core, 1.0f)*s;
        q.x+=.45f*rim*(1.f-core*.8f)*max(.2f,.85f+.75f*nd.w);
        q.w+=.35f*rim*(1.f-core*.8f);
        v+=rim*(4.2f*roll+1.8f*noise3(p*1.1f))+s*dir*(4.8f+2.8f*max(0.f,n));
        v.y+=s*1.8f;
    }

    // Secondary bubble-globe rebound pulse around t=0.45s (classic underwater gas-globe oscillation!)
    if(t>.32f && t<.85f && dot(p,p)<18.f){
        float pulse=sin((t-.32f)/.53f*3.14159f);
        float d=length(p-(float3)(0.f,1.2f*t,0.f))-.35f*nd.w;
        float feed=(1.f-smoothstep(.8f,2.8f,d))*pulse*.38f;
        q.x=max(q.x,feed*1.1f);
        q.w=max(q.w,feed*.9f);
    }

    float boundary=min(min(p.x-BASE_X,MAX_X-p.x),min(min(p.z-BASE_Z,MAX_Z-p.z),min(p.y-BASE_Y,MAX_Y-p.y)));
    v*=smoothstep(.3f,2.5f,boundary);
    vel[i]=(float4)(v,0.f);
    state[i]=clamp(q,0.f,1.28f);
}
kernel void divergence(global const float4* v,global const float4* q,global float* rhs,float t,float strength){
    GID;
    float3 u=v[i].xyz;
    float d=u.x-(x?v[i-1].x:0.f)+u.y-(y?v[i-X].y:0.f)+u.z-(z?v[i-XY].z:0.f);
    float parcel=smoothstep(.15f,.88f,q[i].w);
    float expansion=strength*1.32f*exp(-t/.28f)/(t+.055f);
    rhs[i]=d-DX*expansion*parcel*(.70f+.30f*min(1.28f,q[i].z));
}
"""

BURST_MAG_CL = r"""
// Free-space 3D colossal magazine detonation / 500-1000kg heavy bomb eruption (ZERO solid floor!).
// Crisp asymmetric blast-gust shroud -> single rising mushroom torus + multi-scale 3D curl eddies -> genuine lobe turnover!
kernel void react(global float4* vel,global float4* state,global const float4* omega,
                  global const float4* turb,float t,float dt,int initialize) {
    GID;
    float3 p=POS;
    float3 v=vel[i].xyz;
    float4 q=state[i];
    float4 nd=turb[i];
    float3 grad=(float3)(omega[x<X-1?i+1:i].w-omega[x?i-1:i].w,
                         omega[y<Y-1?i+X:i].w-omega[y?i-X:i].w,
                         omega[z<Z-1?i+XY:i].w-omega[z?i-XY:i].w);
    float3 vc=cross(unit(grad),omega[i].xyz);
    float active=sat(2.f*q.x+q.y+q.w);
    float3 curlE=(float3)(0.f);
    if(active>.001f){
        // Dual counter-drifting 3D curl eddy fields so lobes genuinely churn, overtake & turn over (zero frozen seams!)
        float3 adv1=CELL-(t/DX)*(WIND+(float3)(-1.6f,6.8f,.95f));
        float3 adv2=CELL-(t/DX)*(float3)(2.8f,3.2f,-2.4f)+(float3)(31.f,19.f,43.f);
        curlE=.62f*curlTurb(turb,adv1)+.38f*curlTurb(turb,adv2);
    }
    float shear=smoothstep(.02f,.32f,t);
    v+=dt*(DX*(.30f+(3.8f+2.6f*shear)*active)*vc + active*curlE*(3.2f+shear*(3.6f+4.4f*q.y)));

    // Sustained cordite combustion at turbulent flame sheet -> rich glowing embers through dark billows at 1.0..1.5s
    float mixing=sat(1.f-1.15f*q.w);
    float flameSheet=smoothstep(.08f,.24f,q.y)*(.46f+1.65f*mixing*(1.15f-.65f*mixing));
    float burn=min(q.z,dt*(.58f*flameSheet));
    q.z-=burn;
    q.y+=burn*1.46f*sat(1.26f-q.y);
    q.x+=burn*.58f;
    q.w+=burn*.28f;
    q.y*=exp(-dt*(.45f+.40f*q.y+1.82f*mixing));
    q.w*=exp(-dt*(.25f+.16f*mixing));
    q.x*=exp(-dt*(.065f+.12f*mixing+.72f*smoothstep(6.2f,11.5f,t)));

    // Unsaturated baroclinic buoyancy: intense internal gradient drives authentic Rayleigh-Taylor lobe turnover!
    float hotBuoy=11.6f*q.y*q.y + 9.8f*q.w - 1.35f*q.x*sat(1.f-1.45f*q.y);
    v.y+=dt*clamp(hotBuoy,-3.5f,24.0f);
    v*=exp(-dt*(.112f+.010f*length(v)+.28f*(1.f-active)));
    v.xz*=exp(-dt*(.10f+.065f*smoothstep(4.f,22.f,p.y)));

    // Single main rising divergence-free mushroom vortex torus (0.02..1.25s):
    // Central hot chimney punches fresh billows UP onto the crown, spills 360-deg outward over the shoulders,
    // and curls outer lobes DOWN into shadow (NO opposing straight-cleaving diagonal seams!).
    if(t>.02f && t<1.25f && active>.04f){
        float fade=smoothstep(1.25f,.14f,t);
        float grow=1.f+.52f*smoothstep(.04f,1.05f,t);
        float3 c1=(float3)(WIND_X*t*.58f, 3.0f+6.8f*t, WIND_Z*t*.58f);
        float3 ax1=normalize((float3)(.10f,.99f,-.09f));
        v+=dt*fade*active*(22.0f*vortexRing(p,c1,ax1,3.9f*grow,2.85f*grow));
    }

    if(initialize) {
        // 6 organic soft-blended lobes + sculptural internal marbling (5-7 distinct cauliflower domes, zero straight split!)
        float3 c0=(float3)(0.f,2.8f,0.f);
        float3 r=p-c0;
        float3 rEll=r*(float3)(.95f,.88f,.95f);
        float3 dir=unit(r);
        float n=noise(dir*1.85f+2.1f)+.44f*noise(dir*3.55f-4.2f)+.18f*noise(dir*6.1f+1.8f);
        float s0=1.f-smoothstep(2.5f,4.8f,length(rEll)-1.20f*n-.38f*nd.w);
        float3 r1=p-(float3)(2.5f,2.2f,-1.5f);
        float3 r2=p-(float3)(-2.2f,4.1f,1.7f);
        float3 r3=p-(float3)(-.4f,2.1f,-2.5f);
        float3 r4=p-(float3)(1.2f,4.2f,2.2f);
        float3 r5=p-(float3)(-2.4f,1.9f,-1.1f);
        float s1=1.f-smoothstep(1.7f,3.6f,length(r1)-.55f*nd.w);
        float s2=1.f-smoothstep(1.7f,3.7f,length(r2)-.58f*nd.w);
        float s3=1.f-smoothstep(1.5f,3.4f,length(r3)-.50f*nd.w);
        float s4=1.f-smoothstep(1.6f,3.5f,length(r4)-.52f*nd.w);
        float s5=1.f-smoothstep(1.5f,3.3f,length(r5)-.50f*nd.w);
        float s=sat(1.f-(1.f-s0)*(1.f-.80f*s1)*(1.f-.80f*s2)*(1.f-.76f*s3)*(1.f-.78f*s4)*(1.f-.74f*s5));

        // Asymmetric outer dark-soot blast-gust shroud (surges out early & decelerates -> tactile blast-wave cadence!)
        float rim0=1.f-smoothstep(3.8f,7.0f,length(rEll)-1.15f*n-.50f*nd.w);
        float rim1=1.f-smoothstep(3.0f,5.9f,length(r1-(float3)(1.8f,-.2f,-1.1f))-.60f*nd.w);
        float rim2=1.f-smoothstep(2.9f,5.7f,length(r2-(float3)(-1.6f,.3f,1.3f))-.58f*nd.w);
        float rim=sat(max(rim0, max(.88f*rim1, .86f*rim2)));

        // Rich multi-scale marbling so dark soot folds & bright glowing lobes interleave organically in all views
        float marb=sat(.46f+.56f*noise(p*.42f+6.4f)+.36f*noise(p*.92f-2.7f)+.26f*nd.w);
        float coreHot=smoothstep(.16f,.82f,s)*smoothstep(.16f,.70f,marb+.18f*s);
        q=(float4)(.52f+.28f*marb, (.94f+.36f*marb)*coreHot, max(.08f,-.02f+1.84f*marb)*coreHot, 1.0f)*s;
        float shell=rim*(1.f-coreHot*.82f);
        q.x+=.62f*shell*max(.18f,.88f+.80f*nd.w);
        q.w+=.30f*shell;

        // Exact divergence-free main mushroom torus + strong normalized 3D curl eddies + fast asymmetric blast gust
        float3 ax1=normalize((float3)(.10f,.99f,-.09f));
        float3 vTor=11.5f*vortexRing(p,c0,ax1,3.7f,2.7f);
        float3 cEddy=curlTurb(turb,CELL);
        float gustMask=sat(.32f+.86f*noise(dir*1.45f+(float3)(3.1f,.5f,-2.4f)));
        v+=shell*dir*(21.5f*gustMask)+rim*(5.5f*cEddy);
        v+=s*(vTor+5.2f*cEddy+dir*(2.4f+2.0f*smoothstep(-.2f,.9f,n))+(float3)(-.8f,4.8f,-.5f)-.5f*WIND);
    }

    // Outer fringe cooling: lobes rolling over the shoulders darken into thick jet-black smoke billows
    float3 cCool=(float3)(WIND_X*t*.55f, 4.0f+5.6f*t, WIND_Z*t*.55f);
    float distCenter=length(p-cCool);
    if(t<4.2f && q.w>.002f){
        float exposure=smoothstep(6.2f,15.5f,distCenter);
        float cool=exposure*(1.40f+1.60f*mixing+.48f*nd.w);
        float u=exp(-dt*cool);
        q.z*=u*u; q.y*=u; q.w*=sqrt(u);
        q.x+=dt*q.w*.24f*cool;
    }

    // Early rising central chimney feed (0.04..0.95s, tracks rising belly -> pumps NEW bright lobes into crown, ZERO orphaned dot!)
    float3 bp=p-(float3)(WIND_X*t*.5f+1.2f*sin(t*5.0f), 2.4f+5.4f*t, WIND_Z*t*.5f-1.0f*cos(t*4.4f));
    if(t<.98f && dot(bp,bp)<32.f){
        float d=length(bp*(float3)(1.0f,.88f,1.0f))-.60f*nd.w;
        float feed=(1.f-smoothstep(1.0f,3.8f,d))*(1.f-smoothstep(.35f,.95f,t));
        q=max(q,feed*(float4)(.56f,.86f+.16f*nd.w,.72f+.26f*nd.w,.90f));
        v.y+=dt*feed*(14.0f+4.5f*nd.y);
    }

    float boundary=min(min(p.x-BASE_X,MAX_X-p.x),min(min(p.z-BASE_Z,MAX_Z-p.z),min(p.y-BASE_Y,MAX_Y-p.y)));
    v*=smoothstep(.5f,5.2f,boundary);
    vel[i]=(float4)(v,0.f);
    state[i]=clamp(q,0.f,1.28f);
}
kernel void divergence(global const float4* v,global const float4* q,global float* rhs,float t,float strength){
    GID;
    float3 u=v[i].xyz;
    float d=u.x-(x?v[i-1].x:0.f)+u.y-(y?v[i-X].y:0.f)+u.z-(z?v[i-XY].z:0.f);
    float parcel=smoothstep(.15f,.90f,q[i].w);
    float expansion=strength*1.90f*exp(-t/.30f)/(t+.050f);
    rhs[i]=d-DX*expansion*parcel*(.74f+.275f*min(1.28f,q[i].z));
}
"""


# ---------- 3D Resampling, Premultiplied Lighting & RLE Codec ----------
def resample_trilinear_3d(vol: np.ndarray, out_dim: int) -> np.ndarray:
    inner = out_dim - 2
    out = np.zeros((out_dim, out_dim, out_dim), dtype=np.float32)

    def sample_axis(a, target_n, axis):
        src_n = a.shape[axis]
        coords = (np.arange(target_n, dtype=np.float32) + 0.5) * (src_n / float(target_n)) - 0.5
        coords = np.clip(coords, 0.0, max(0.0, src_n - 1.0))
        i0 = np.floor(coords).astype(np.int32)
        i1 = np.minimum(i0 + 1, src_n - 1)
        w = (coords - i0).astype(np.float32)
        a = np.moveaxis(a, axis, 0)
        res = a[i0] * (1.0 - w)[:, None, None] + a[i1] * w[:, None, None]
        return np.moveaxis(res, 0, axis)

    cur = vol
    for ax in (0, 1, 2):
        while cur.shape[ax] >= inner * 2:
            n2 = (cur.shape[ax] // 2) * 2
            cur = np.moveaxis(cur, ax, 0)
            cur = 0.5 * (cur[0:n2:2] + cur[1:n2:2])
            cur = np.moveaxis(cur, 0, ax)
    cur = sample_axis(cur, inner, 0)
    cur = sample_axis(cur, inner, 1)
    cur = sample_axis(cur, inner, 2)
    out[1:-1, 1:-1, 1:-1] = cur
    return out


def compute_lighting_channels(dens: np.ndarray, cell_size_m: np.ndarray, k_sky: float, k_ao: float):
    dx_m, dy_m, dz_m = float(cell_size_m[0]), float(cell_size_m[1]), float(cell_size_m[2])
    tau_up = np.cumsum(dens[:, ::-1, :], axis=1)[:, ::-1, :] * dy_m
    sky = np.exp(-k_sky * tau_up)

    tau_dn = np.cumsum(dens, axis=1) * dy_m
    tau_xp = np.cumsum(dens[:, :, ::-1], axis=2)[:, :, ::-1] * dx_m
    tau_xm = np.cumsum(dens, axis=2) * dx_m
    tau_zp = np.cumsum(dens[::-1, :, :], axis=0)[::-1, :, :] * dz_m
    tau_zm = np.cumsum(dens, axis=0) * dz_m
    ao = (
        np.exp(-k_ao * tau_up)
        + np.exp(-k_ao * tau_dn)
        + np.exp(-k_ao * tau_xp)
        + np.exp(-k_ao * tau_xm)
        + np.exp(-k_ao * tau_zp)
        + np.exp(-k_ao * tau_zm)
    ) / 6.0
    return sky, ao


def rle_encode_rgba(rgba: np.ndarray) -> bytes:
    flat = rgba.reshape(-1, 4)
    empty = (flat[:, 0] == 0) & (flat[:, 1] == 0)
    raw = flat.tobytes()
    n = len(empty)
    out = bytearray()
    i = 0
    while i < n:
        if empty[i]:
            j = i + 1
            lim = min(n, i + 128)
            while j < lim and empty[j]:
                j += 1
            out.append(0x80 | (j - i - 1))
            i = j
        else:
            j = i + 1
            lim = min(n, i + 128)
            while j < lim and not empty[j]:
                j += 1
            out.append(j - i - 1)
            out.extend(raw[i * 4 : j * 4])
            i = j
    return bytes(out)


def rle_decode_verify(blob: bytes, n_voxels: int, expected: np.ndarray):
    out = bytearray(n_voxels * 4)
    pos = 0
    vi = 0
    blen = len(blob)
    while pos < blen:
        tag = blob[pos]
        pos += 1
        cnt = (tag & 0x7F) + 1
        if (tag & 0x80) != 0:
            vi += cnt
        else:
            nb = cnt * 4
            out[vi * 4 : vi * 4 + nb] = blob[pos : pos + nb]
            pos += nb
            vi += cnt
    assert vi == n_voxels, f"RLE count mismatch {vi} != {n_voxels}"
    dec = np.frombuffer(out, dtype=np.uint8).reshape(expected.shape)
    exp_clean = expected.copy()
    mask = (exp_clean[..., 0] == 0) & (exp_clean[..., 1] == 0)
    exp_clean[mask] = 0
    assert np.array_equal(dec, exp_clean), "RLE roundtrip mismatch"


# ---------- Simulation & Direct Multi-Tier Bake ----------
def simulate_and_bake(spec: dict, out_dir: Path, preview_dir: Path | None):
    t0 = time.perf_counter()
    name = spec["name"]
    X, Y, Z = spec["grid"]
    dx = spec["dx"]
    base = np.array(spec["base"], dtype=np.float64)
    levels = spec["levels"]
    steps_align = 2 ** (levels - 1)
    keyframes = spec["keyframes"]
    kf_set = set(keyframes)
    max_frame = keyframes[-1]
    tiers = spec["tiers"]  # list of (dim, out_filename)

    src = FLOW_CL.replace("// BURST_KERNEL_HERE", spec["burst_cl"])
    flags = (
        f"-cl-std=CL1.2 -DX={X} -DY={Y} -DZ={Z} -DDX={dx}f -DSEED={spec['seed']}u "
        f"-DBASE_X={base[0]}f -DBASE_Y={base[1]}f -DBASE_Z={base[2]}f "
        f"-DWIND_X={spec['wind'][0]}f -DWIND_Z={spec['wind'][2]}f "
        f"-DTURB_FREQ={spec['turb_freq']}f -DMAX_SPEED={spec['max_speed']}f "
        f"-DFADE_EDGE_LO={spec['fade_edge'][0]}f -DFADE_EDGE_HI={spec['fade_edge'][1]}f "
        f"-DFADE_T0={spec['fade_t'][0]}f -DFADE_T1={spec['fade_t'][1]}f "
        f"-DPACK_GAIN={spec['pack_gain']}f -cl-mad-enable"
    )
    gpu = GPU(src, flags)
    N = X * Y * Z
    v, q, va, qa, vb, qb, omega, turb = (gpu.alloc(16 * N) for _ in range(8))
    packed = gpu.alloc(2 * N)
    fields = np.empty((Z, Y, X), dtype="<u2")
    rhs, p, tmp = [[gpu.alloc(4 * N // (8 ** k)) for k in range(levels)] for _ in range(3)]
    gpu.run("turbulence", (X, Y, Z), turb)
    gpu.sync()
    print(f"[{name}] GPU init in {time.perf_counter() - t0:.2f}s, grid={spec['grid']} dx={dx}m", flush=True)

    def multigrid(k, live):
        dims = tuple(d >> k for d in live)
        strides = (X >> k, X * Y >> (2 * k))
        gpu.zero(p[k], 4 * N // (8 ** k))

        def smooth(n_iter):
            for _ in range(n_iter):
                gpu.run("jacobi", dims, rhs[k], p[k], tmp[k], *strides)
                p[k], tmp[k] = tmp[k], p[k]

        if k == levels - 1:
            smooth(24)
            return
        smooth(3)
        gpu.run("residual", dims, rhs[k], p[k], tmp[k], *strides)
        gpu.run("restrict8", tuple(d >> 1 for d in dims), tmp[k], rhs[k + 1], strides[0] // 2, strides[1] // 4)
        multigrid(k + 1, live)
        gpu.run("prolong", dims, p[k + 1], p[k], *strides)
        smooth(3)

    def project(vv, qq, t_now, live):
        gpu.run("divergence", live, vv, qq, rhs[0], float(t_now), float(spec["strength"]))
        multigrid(0, live)
        gpu.run("project", live, vv, p[0])

    streams = {dim: {"records": [], "payload": bytearray(), "last_lo": None, "last_sz": None} for dim, _ in tiers}
    preview_samples = {}
    preview_low_samples = {}
    early_samples = {}
    preview_frames = set(spec["preview_frames"])
    early_frames = set(spec.get("early_frames", ()))
    min_wall_clearance = 1e9
    sim_box_max = base + np.array([X, Y, Z], dtype=np.float64) * dx

    for f in range(max_frame + 1):
        t = f / 24.0
        live = spec["live_fn"](t)
        assert all(d % steps_align == 0 for d in live), f"live {live} not divisible by {steps_align}"
        if f == 0:
            gpu.run("react", live, v, q, omega, turb, 0.0, 1.0 / 48.0, 1)
            project(v, q, 0.0, live)
        else:
            n_sub = spec["substeps_fn"](t)
            dt = 1.0 / (n_sub * 24.0)
            for k in range(n_sub):
                ts = t - (n_sub - 1 - k) * dt
                gpu.run("tocenter", live, v, omega)
                gpu.run("predictor", live, v, q, va, qa, omega, dt / dx)
                gpu.run("correct", live, v, q, va, qa, vb, qb, omega, dt / dx)
                gpu.run("tocenter", live, vb, va)
                gpu.run("curlfield", live, va, omega)
                gpu.run("react", live, vb, qb, omega, turb, ts, dt, 0)
                project(vb, qb, ts, live)
                v, vb = vb, v
                q, qb = qb, q

        if f in kf_set:
            gpu.zero(packed, 2 * N)
            gpu.run("pack", live, q, packed, float(t))
            gpu.read(packed, fields)
            zs, ys, xs = [np.flatnonzero(fields.any(axis=ax)) for ax in ((1, 2), (0, 2), (0, 1))]
            if xs.size:
                x0, x1 = max(0, int(xs[0]) - 1), min(X, int(xs[-1]) + 2)
                y0, y1 = max(0, int(ys[0]) - 1), min(Y, int(ys[-1]) + 2)
                z0, z1 = max(0, int(zs[0]) - 1), min(Z, int(zs[-1]) + 2)
                crop = fields[z0:z1, y0:y1, x0:x1]
                if np.any(crop == 0xFF00):
                    raise ArithmeticError(f"Non-finite scalar in {name} frame {f}")
                dens = (crop & 255).astype(np.float32) * (1.0 / 255.0)
                heat = (crop >> 8).astype(np.float32) * (1.0 / 255.0)
                lo_inner = base + np.array([x0, y0, z0], dtype=np.float64) * dx
                sz_inner = np.array([x1 - x0, y1 - y0, z1 - z0], dtype=np.float64) * dx
                hi_inner = lo_inner + sz_inner
                wall_clr = float(min(np.min(lo_inner - base), np.min(sim_box_max - hi_inner)))
                min_wall_clearance = min(min_wall_clearance, wall_clr)
            else:
                dens = heat = None
                lo_inner = sz_inner = None

            if f in (0, 4, 8, 12, 24, 36, 48, 72, 120, 180, max_frame):
                if dens is not None:
                    print(
                        f"[{name}] fr={f:3d} t={t:5.2f}s lo=({lo_inner[0]:5.1f},{lo_inner[1]:5.1f},{lo_inner[2]:5.1f}) "
                        f"sz=({sz_inner[0]:4.1f},{sz_inner[1]:4.1f},{sz_inner[2]:4.1f}) "
                        f"maxD={dens.max():.2f} maxH={heat.max():.2f} elapsed={time.perf_counter()-t0:.1f}s",
                        flush=True,
                    )
                else:
                    print(f"[{name}] fr={f:3d} t={t:5.2f}s EMPTY elapsed={time.perf_counter()-t0:.1f}s", flush=True)

            for dim, _ in tiers:
                st = streams[dim]
                inner = dim - 2
                if dens is None:
                    rgba = np.zeros((dim, dim, dim, 4), dtype=np.uint8)
                    lo = st["last_lo"] if st["last_lo"] is not None else np.array([-2.0, -2.0, -2.0], dtype=np.float32)
                    size = st["last_sz"] if st["last_sz"] is not None else np.array([4.0, 4.0, 4.0], dtype=np.float32)
                else:
                    cell_m = sz_inner / float(inner)
                    lo = (lo_inner - cell_m).astype(np.float32)
                    size = (sz_inner + 2.0 * cell_m).astype(np.float32)
                    st["last_lo"], st["last_sz"] = lo, size

                    d_rs = resample_trilinear_3d(dens, dim)
                    h_rs = resample_trilinear_3d(heat, dim)
                    sky, ao = compute_lighting_channels(d_rs, cell_m, spec["k_sky"], spec["k_ao"])
                    w_ch = np.maximum(d_rs, h_rs)

                    rgba = np.zeros((dim, dim, dim, 4), dtype=np.uint8)
                    rgba[..., 0] = np.clip(np.round(d_rs * 255.0), 0, 255).astype(np.uint8)
                    rgba[..., 1] = np.clip(np.round(h_rs * 255.0), 0, 255).astype(np.uint8)
                    # Premultiply sky (B) and AO (A) by max(R, G) to eliminate trilinear edge darkening!
                    rgba[..., 2] = np.clip(np.round(w_ch * sky * 255.0), 0, 255).astype(np.uint8)
                    rgba[..., 3] = np.clip(np.round(w_ch * ao * 255.0), 0, 255).astype(np.uint8)
                    empty = (rgba[..., 0] == 0) & (rgba[..., 1] == 0)
                    rgba[empty] = 0

                if dim == tiers[-1][0] and preview_dir is not None:
                    if f in preview_frames:
                        preview_samples[f] = (t, lo.copy(), size.copy(), rgba.copy())
                    if f in early_frames:
                        early_samples[f] = (t, lo.copy(), size.copy(), rgba.copy())
                if dim == tiers[0][0] and f in preview_frames and preview_dir is not None:
                    preview_low_samples[f] = (t, lo.copy(), size.copy(), rgba.copy())

                blob = rle_encode_rgba(rgba)
                rle_decode_verify(blob, dim * dim * dim, rgba)
                off = len(st["payload"])
                st["payload"].extend(blob)
                st["records"].append(
                    (t, float(lo[0]), float(lo[1]), float(lo[2]), float(size[0]), float(size[1]), float(size[2]), off, len(blob))
                )

    gpu.release()

    out_dir.mkdir(parents=True, exist_ok=True)
    hashes = {}
    for dim, fname in tiers:
        st = streams[dim]
        header = bytearray(b"NFV1")
        header.extend(struct.pack("<IIf", dim, len(st["records"]), max_frame / 24.0))
        for rec in st["records"]:
            header.extend(struct.pack("<7f2i", *rec))
        full_bytes = bytes(header) + bytes(st["payload"])
        out_path = out_dir / fname
        out_path.write_bytes(full_bytes)
        sha = hashlib.sha256(full_bytes).hexdigest()
        hashes[fname] = sha
        vram_mb = (dim ** 3 * 4 * len(st["records"])) / (1024 * 1024)
        print(
            f"[{name}] Wrote {fname}: dim={dim}^3 x {len(st['records'])} kfs, "
            f"{len(full_bytes):,} bytes, {vram_mb:.2f} MiB VRAM, sha256={sha}",
            flush=True,
        )

    print(f"[{name}] Min domain wall clearance across all keyframes: {min_wall_clearance:.2f}m", flush=True)
    if preview_dir is not None and preview_samples:
        render_diagnostic_sheet(name, preview_samples, spec, preview_dir / f"diag_{name.lower()}.png")
    if preview_dir is not None and preview_low_samples:
        render_diagnostic_sheet(f"{name}_Low", preview_low_samples, spec, preview_dir / f"diag_{name.lower()}_low.png")
    if preview_dir is not None and early_samples:
        early_spec = dict(spec)
        early_spec["preview_span"] = spec.get("early_span", spec["preview_span"] * 0.68)
        render_diagnostic_sheet(
            f"{name}_Early",
            early_samples,
            early_spec,
            preview_dir / f"diag_{name.lower()}_early.png",
            views=("front", "side", "top"),
            cell_px=200,
        )
    return hashes


def render_diagnostic_sheet(
    name: str,
    samples: dict,
    spec: dict,
    out_path: Path,
    views=("front", "side", "top", "bottom"),
    cell_px: int = 220,
):
    """Render orthographic Front, Side, Top, AND Bottom views directly from the baked Texture3D."""
    from PIL import Image, ImageDraw

    frames = sorted(samples.keys())
    bg = np.array([0.14, 0.19, 0.25], dtype=np.float32)
    ext_scale = spec["preview_ext"]
    span = spec["preview_span"]  # metres across cell

    sheet = Image.new("RGB", (cell_px * len(frames), cell_px * len(views)), (20, 26, 34))
    draw = ImageDraw.Draw(sheet)

    def blackbody(h):
        def ss(e0, e1, x):
            u = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
            return u * u * (3.0 - 2.0 * u)
        c = np.zeros((*h.shape, 3), dtype=np.float32)
        c[:] = np.array([0.22, 0.025, 0.006], dtype=np.float32)
        c = c * (1 - ss(0.22, 0.426, h)[..., None]) + np.array([0.93, 0.14, 0.012]) * ss(0.22, 0.426, h)[..., None]
        c = c * (1 - ss(0.36, 0.565, h)[..., None]) + np.array([1.16, 0.398, 0.04]) * ss(0.36, 0.565, h)[..., None]
        c = c * (1 - ss(0.50, 0.76, h)[..., None]) + np.array([1.36, 0.81, 0.177]) * ss(0.50, 0.76, h)[..., None]
        c = c * (1 - ss(0.68, 1.0, h)[..., None]) + np.array([1.52, 1.29, 0.91]) * ss(0.68, 1.0, h)[..., None]
        return c

    for col, fr in enumerate(frames):
        t, lo, sz, rgba = samples[fr]
        # rgba is (Z, Y, X, 4)
        f = rgba.astype(np.float32) * (1.0 / 255.0)
        d = f[..., 0]
        h = f[..., 1]
        w = np.maximum(d, h)
        sky = np.where(w > 1e-4, np.clip(f[..., 2] / np.maximum(w, 1e-4), 0.0, 1.0), 1.0)
        ao = np.where(w > 1e-4, np.clip(f[..., 3] / np.maximum(w, 1e-4), 0.0, 1.0), 1.0)
        dim = d.shape[0]
        step_x, step_y, step_z = sz[0] / dim, sz[1] / dim, sz[2] / dim

        for row, vname in enumerate(views):
            if vname == "front":
                # march along +Z (near to far), image (Y up, X right)
                dd, hh, sk, ao_v = d, h, sky, ao
                step_m = step_z
                u0, u1, v0, v1 = lo[0], lo[0] + sz[0], lo[1], lo[1] + sz[1]
            elif vname == "side":
                # march along +X, image (Y up, Z right)
                dd = d.transpose(2, 1, 0)
                hh = h.transpose(2, 1, 0)
                sk = sky.transpose(2, 1, 0)
                ao_v = ao.transpose(2, 1, 0)
                step_m = step_x
                u0, u1, v0, v1 = lo[2], lo[2] + sz[2], lo[1], lo[1] + sz[1]
            elif vname == "top":
                # march along -Y (top down), image (Z up, X right)
                dd = d[:, ::-1, :].transpose(1, 0, 2)
                hh = h[:, ::-1, :].transpose(1, 0, 2)
                sk = sky[:, ::-1, :].transpose(1, 0, 2)
                ao_v = ao[:, ::-1, :].transpose(1, 0, 2)
                step_m = step_y
                u0, u1, v0, v1 = lo[0], lo[0] + sz[0], lo[2], lo[2] + sz[2]
            else:
                # bottom: march along +Y (looking UP from underneath!)
                dd = d.transpose(1, 0, 2)
                hh = h.transpose(1, 0, 2)
                sk = sky.transpose(1, 0, 2)
                ao_v = ao.transpose(1, 0, 2)
                step_m = step_y
                u0, u1, v0, v1 = lo[0], lo[0] + sz[0], lo[2], lo[2] + sz[2]

            C_acc = np.zeros((*dd.shape[1:], 3), dtype=np.float32)
            T = np.ones(dd.shape[1:], dtype=np.float32)
            for sl in range(dd.shape[0]):
                ds, hs, sks, aos = dd[sl], hh[sl], sk[sl], ao_v[sl]
                if spec.get("underwater"):
                    light = np.clip(0.28 + 0.72 * sks, 0.0, 1.0) * (0.48 + 0.52 * aos)
                    bubble = np.array([0.07, 0.17, 0.24], dtype=np.float32) * (1.0 - light)[..., None] + np.array([0.62, 0.80, 0.86], dtype=np.float32) * light[..., None]
                    flash = np.clip((hs - 0.32) / 0.55, 0.0, 1.0)
                    flash = flash * flash * (3.0 - 2.0 * flash)
                    col_s = bubble * (1.0 - flash[..., None]) + np.array([1.05, 0.96, 0.82], dtype=np.float32) * flash[..., None]
                    ext = (ds * 0.92 + flash * 0.28) * ext_scale
                else:
                    sun = np.clip(0.32 + 0.68 * sks, 0.0, 1.0) * (0.42 + 0.58 * aos)
                    soot = (0.045 + (0.36 - 0.045) * sun)[..., None] * np.array([1.0, 0.89, 0.78], dtype=np.float32)
                    soot += (0.062 * sks)[..., None] * np.array([0.70, 0.84, 1.04], dtype=np.float32)
                    burn = np.clip((hs - 0.304) / (0.49 - 0.304), 0.0, 1.0)
                    burn = burn * burn * (3.0 - 2.0 * burn)
                    col_s = soot * (1.0 - burn[..., None]) + blackbody(hs) * burn[..., None]
                    ext = (ds * (1.28 + (0.73 - 1.28) * burn) + np.clip((hs - 0.225) / 0.405, 0.0, 1.0) * 0.32) * ext_scale
                op = 1.0 - np.exp(-ext * step_m)
                C_acc += (T * op)[..., None] * col_s
                T *= 1.0 - op

            bg_use = np.array([0.04, 0.10, 0.16], dtype=np.float32) if spec.get("underwater") else bg
            rgb = C_acc + T[..., None] * bg_use[None, None, :]
            rgb = np.clip(rgb[::-1], 0.0, 1.0)  # Unity Gamma-space direct match (no extra 2.2 brighten!)
            tile = Image.fromarray((rgb * 255).astype(np.uint8))

            # Place in fixed world-metre window so scale & y=0 horizon line are obvious
            canvas = Image.new("RGB", (cell_px, cell_px), tuple((bg_use * 255).astype(int)))
            px_per_m = cell_px / span
            cx = cell_px * 0.5
            cy = cell_px * (0.75 if vname in ("front", "side") else 0.50)
            w_px = max(1, round((u1 - u0) * px_per_m))
            h_px = max(1, round((v1 - v0) * px_per_m))
            tile = tile.resize((w_px, h_px), Image.Resampling.BICUBIC)
            px0 = round(cx + u0 * px_per_m)
            py0 = round(cy - v1 * px_per_m)
            canvas.paste(tile, (px0, py0))

            cd = ImageDraw.Draw(canvas)
            if vname in ("front", "side"):
                # Draw subtle dashed reference line at y=0 (impact origin level)
                y_zero = round(cy)
                for x_dash in range(0, cell_px, 10):
                    cd.line([(x_dash, y_zero), (x_dash + 4, y_zero)], fill=(90, 120, 145))
            cd.text((4, 4), f"{name} {vname} t={t:.2f}s", fill=(235, 240, 245))
            sheet.paste(canvas, (col * cell_px, row * cell_px))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path)
    print(f"[{name}] Saved 4-view diagnostic sheet -> {out_path}", flush=True)


HEAVY_SPEC = {
    "name": "Heavy",
    "grid": (224, 288, 224),
    "dx": 0.25,
    "base": (-22.0, -12.0, -28.0),
    "wind": (2.2, 0.0, 0.55),
    "levels": 5,
    "seed": 81427,
    "strength": 1.04,
    "turb_freq": 1.0,
    "max_speed": 48.0,
    "fade_edge": (0.5, 4.0),
    "fade_t": (7.8, 10.25),
    "pack_gain": 1.38,
    "k_sky": 0.42,
    "k_ao": 0.34,
    "keyframes": KEYFRAMES_HEAVY,
    "tiers": [(32, "vol_256.nfxv"), (44, "vol_512.nfxv")],
    "burst_cl": BURST_HEAVY_CL,
    "live_fn": lambda t: (
        (160, 160, 160) if t < 0.45 else
        (176, 192, 176) if t < 1.50 else
        (192, 224, 192) if t < 3.40 else
        (208, 256, 208) if t < 6.00 else
        (224, 288, 224)
    ),
    "substeps_fn": lambda t: 9 if t < 0.14 else 5 if t < 0.46 else 3 if t < 1.5 else 2 if t < 3.0 else 1,
    "preview_frames": (0, 6, 12, 24, 48, 96, 168),
    "preview_ext": 1.0,
    "preview_span": 38.0,
}

SMALL_SPEC = {
    "name": "Small",
    "grid": (160, 192, 160),
    "dx": 0.15,
    "base": (-10.5, -5.5, -11.5),
    "wind": (1.8, 0.0, 0.45),
    "levels": 4,
    "seed": 39251,
    "strength": 0.94,
    "turb_freq": 1.45,
    "max_speed": 36.0,
    "fade_edge": (0.3, 2.2),
    "fade_t": (3.1, 5.0),
    "pack_gain": 1.48,
    "k_sky": 0.62,
    "k_ao": 0.50,
    "keyframes": KEYFRAMES_SMALL,
    "tiers": [(28, "small_256.nfxv"), (38, "small_512.nfxv")],
    "burst_cl": BURST_SMALL_CL,
    "live_fn": lambda t: (160, 160, 160) if t < 1.20 else (160, 192, 160),
    "substeps_fn": lambda t: 9 if t < 0.18 else 5 if t < 0.55 else 2 if t < 1.5 else 1,
    "preview_frames": (0, 4, 8, 16, 30, 56, 90),
    "early_frames": (1, 2, 3, 4, 6, 8, 10, 14, 20),
    "early_span": 13.5,
    "preview_ext": 1.35,
    "preview_span": 22.5,
}

SUB_SPEC = {
    "name": "Sub",
    "underwater": True,
    "grid": (144, 192, 144),
    "dx": 0.18,
    "base": (-13.0, -7.0, -13.0),
    "wind": (0.35, 0.0, 0.12),
    "levels": 4,
    "seed": 55109,
    "strength": 0.96,
    "turb_freq": 1.35,
    "max_speed": 26.0,
    "fade_edge": (0.4, 2.4),
    "fade_t": (3.5, 5.5),
    "pack_gain": 1.32,
    "k_sky": 0.48,
    "k_ao": 0.38,
    "keyframes": KEYFRAMES_SUB,
    "tiers": [(28, "sub_256.nfxv"), (36, "sub_512.nfxv")],
    "burst_cl": BURST_SUB_CL,
    "live_fn": lambda t: (
        (112, 128, 112) if t < 0.35 else
        (128, 152, 128) if t < 1.40 else
        (144, 176, 144) if t < 2.80 else
        (144, 192, 144)
    ),
    "substeps_fn": lambda t: 6 if t < 0.15 else 3 if t < 0.55 else 2 if t < 1.6 else 1,
    "preview_frames": (0, 4, 10, 21, 40, 74, 110),
    "preview_ext": 1.0,
    "preview_span": 22.0,
}

MAG_SPEC = {
    "name": "Mag",
    "grid": (224, 288, 224),
    "dx": 0.34,
    "base": (-32.0, -16.0, -35.0),
    "wind": (2.4, 0.0, 0.6),
    "levels": 5,
    "seed": 94321,
    "strength": 1.12,
    "turb_freq": 0.58,
    "max_speed": 62.0,
    "fade_edge": (0.8, 5.5),
    "fade_t": (10.2, 13.5),
    "pack_gain": 1.38,
    "k_sky": 0.34,
    "k_ao": 0.28,
    "keyframes": KEYFRAMES_MAG,
    "tiers": [(32, "mag_256.nfxv"), (44, "mag_512.nfxv")],
    "burst_cl": BURST_MAG_CL,
    "live_fn": lambda t: (
        (224, 224, 224) if t < 2.00 else
        (224, 256, 224) if t < 4.50 else
        (224, 288, 224)
    ),
    "substeps_fn": lambda t: 9 if t < 0.25 else 5 if t < 0.85 else 3 if t < 2.0 else 2 if t < 4.0 else 1,
    "preview_frames": (0, 8, 18, 36, 72, 140, 240),
    "early_frames": (2, 4, 6, 8, 10, 12, 15, 18, 24),
    "early_span": 46.0,
    "preview_ext": 0.85,
    "preview_span": 74.0,
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[1] / "assets" / "runtime-art")
    ap.add_argument("--preview", type=Path, default=None)
    ap.add_argument("--only", choices=("heavy", "small", "sub", "mag", "all"), default="all")
    args = ap.parse_args()

    all_hashes = {}
    if args.only in ("heavy", "all"):
        all_hashes.update(simulate_and_bake(HEAVY_SPEC, args.out, args.preview))
    if args.only in ("small", "all"):
        all_hashes.update(simulate_and_bake(SMALL_SPEC, args.out, args.preview))
    if args.only in ("sub", "all"):
        all_hashes.update(simulate_and_bake(SUB_SPEC, args.out, args.preview))
    if args.only in ("mag", "all"):
        all_hashes.update(simulate_and_bake(MAG_SPEC, args.out, args.preview))

    print("\n=== BAKED SHA-256 SUMMARY ===")
    for k, v in sorted(all_hashes.items()):
        print(f"{k}: {v}")


if __name__ == "__main__":
    main()
