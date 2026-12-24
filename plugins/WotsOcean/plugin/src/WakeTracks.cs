using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ceto;
using UnityEngine;

namespace WotsOcean
{
    internal sealed class WakeReference<T> : IEqualityComparer<T> where T : class {
        public static readonly WakeReference<T> Instance=new WakeReference<T>();
        public bool Equals(T a,T b){return ReferenceEquals(a,b);}
        public int GetHashCode(T a){return RuntimeHelpers.GetHashCode(a);}
    }

    // Scratch copies for ONE native draw, not emission, tracking or history.
    internal sealed class NativeWakeNodes : IDisposable
    {
        const int VertexLimit=60000;
        sealed class Group {
            internal Texture Tex,Mask;
            internal readonly List<int> Indices=new List<int>();
        }
        struct Hull {
            internal UnitSea Ship;
            internal float X,Z,U,V,W,L,MinX,MaxX,MinZ,MaxZ;
            internal Vector2 Local(Vector4 p){
                float x=p.x-X,z=p.z-Z;
                return new Vector2((V*x-U*z)/W,(U*x+V*z)/L);
            }
        }
        internal struct Stamp {
            internal WakeRenderer.ShipNode Source;
            internal Vector4[] Corners;
            internal OverlayFoamTexture Foam;
            internal Texture Tex,Mask;
            internal Vector2 Scale,Offset;
            internal float Alpha,MaskAlpha;
            internal int Mode;
            internal bool Silent;
        }
        struct Decal {
            internal Vector4 A,B,C,D,Data;
            internal Vector2 H0,H1,H2,H3,Scale,Offset;
            internal float Ridge,Mode;
            internal AddFoamTrail Aft;
        }
        internal struct Draw {
            internal Mesh Mesh;
            internal MaterialPropertyBlock Props;
        }
        // Oldest registered sample per emitter, before camera culling. Rebuilt each draw.
        readonly Dictionary<AddFoamTrail,float> ends=new Dictionary<AddFoamTrail,float>(WakeReference<AddFoamTrail>.Instance);
        readonly List<Group> groups=new List<Group>();
        readonly List<Decal> decals=new List<Decal>(128);
        readonly List<Hull> hulls=new List<Hull>(24);
        readonly List<Vector3> pos=new List<Vector3>(512),probes=new List<Vector3>(64);
        readonly List<Vector2> uv=new List<Vector2>(512),raw=new List<Vector2>(512);
        readonly List<Vector4> data=new List<Vector4>(512),hull=new List<Vector4>(512);
        readonly List<int> tri=new List<int>(768);
        readonly List<Draw> draws=new List<Draw>();
        readonly Plane[] planes=new Plane[6];
        static readonly Vector2[] quad={new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
        int usedGroups;
        public int Count {get{return hulls.Count;}}
        public int NodeCount {get{return decals.Count;}}
        public int VertexCount {get;private set;}
        public int BatchCount {get;private set;}
        public IList<Vector3> Probes {get{return probes;}}
        public Draw Batch(int n){return draws[n];}
        internal static bool Finite(float n){return !float.IsNaN(n) && !float.IsInfinity(n);}
        static bool Valid(Vector4 v){return Finite(v.x)&&Finite(v.y)&&Finite(v.z)&&Finite(v.w);}
        static bool Valid(Vector2 v){return Finite(v.x)&&Finite(v.y);}
        static float Smooth(float a,float b,float v){float u=Mathf.Clamp01((v-a)/(b-a));return u*u*(3f-2f*u);}
        internal static float HullGain(float sceneSpeed){
            return .065f*Smooth(15f,27f,Mathf.Abs(sceneSpeed)/.0514444f);
        }
        static bool Eligible(UnitSea s){
            return s && s.isActiveAndEnabled && !s.isDestroyed && !s.isGrounded && s.unitData!=null &&
                Finite(s.currentSpeed) && (s.unitData.unitSubtype!=UnitSubType.Submarine ||
                (Finite(s.currentWaterLevel) && s.currentWaterLevel>-.40f));
        }
        void Frustum(Matrix4x4 m){
            for(int r=0;r<3;r++)for(int k=0;k<2;k++){
                float sign=k==0?1f:-1f;
                var n=new Vector3(m[3,0]+sign*m[r,0],m[3,1]+sign*m[r,1],m[3,2]+sign*m[r,2]);
                float len=n.magnitude;
                planes[2*r+k]=len>0?new Plane(n/len,(m[3,3]+sign*m[r,3])/len):new Plane();
            }
        }
        public void Begin(Camera camera,IList<Unit> units){
            for(int g=0;g<usedGroups;g++){groups[g].Indices.Clear();groups[g].Tex=groups[g].Mask=null;}
            usedGroups=VertexCount=BatchCount=0; decals.Clear();probes.Clear();hulls.Clear();ends.Clear();
            Frustum(camera.projectionMatrix*camera.worldToCameraMatrix);
            for(int i=0;i<units.Count;i++){
                var u=units[i]; if(!u)continue; var s=(u as UnitSea)??u.unitSea;
                if(!s || s.unitData==null)continue;
                var c=s.transform.position; var dir=s.transform.forward;
                float n=Mathf.Sqrt(dir.x*dir.x+dir.z*dir.z),l=s.unitData.length,w=s.unitData.width;
                if(!Finite(c.x)||!Finite(c.z)||!Finite(n)||n<.01f||!Finite(l)||!Finite(w)||l<=0||w<=0)continue;
                // Cover the native bow offset and a full (fading) projection cell:
                // no added height under a hull even at low freeboard.
                float bow=s.bowwavePosition.z;
                float aft=Finite(bow)?Mathf.Abs(bow-.05f*l):.1f*l;
                var h=new Hull{Ship=s,X=c.x,Z=c.z,U=dir.x/n,V=dir.z/n,
                    W=.06f*w+.85f,L=.055f*l+aft+.85f};
                float bx=Mathf.Abs(h.V)*h.W+Mathf.Abs(h.U)*h.L;
                float bz=Mathf.Abs(h.U)*h.W+Mathf.Abs(h.V)*h.L;
                h.MinX=c.x-bx;h.MaxX=c.x+bx;h.MinZ=c.z-bz;h.MaxZ=c.z+bz;
                hulls.Add(h);
            }
        }
        public bool Add(WakeRenderer.ShipNode source,out Stamp stamp){
            stamp=new Stamp();
            var n=source.Node; var ft=n.FoamTex; var c=n.Corners;
            if(n.Hide||n.Kill||!Eligible(source.Ship)||ft==null||!ft.IsDrawable||
                !Finite(ft.alpha)||!Finite(ft.maskAlpha)||!Valid(ft.scaleUV)||!Valid(ft.offsetUV)||
                c==null||c.Length!=4||!Valid(c[0])||!Valid(c[1])||!Valid(c[2])||!Valid(c[3]))return false;
            var aft=source.Part==WakeRenderer.FoamPart.Stern?source.Emitter as AddFoamTrail:null;
            if(aft && !ft.mask && (int)ft.maskMode==0 && Finite(n.NormalizedAge)){
                float old;
                if(!ends.TryGetValue(aft,out old)||n.NormalizedAge>old)ends[aft]=n.NormalizedAge;
            }
            var bounds=n.BoundingBox;
            if(aft && Finite(aft.spacing) && aft.spacing>0)bounds.Expand(4f*aft.spacing);
            if(!GeometryUtility.TestPlanesAABB(planes,bounds))return false;
            float area=(c[1].x-c[0].x)*(c[3].z-c[0].z)-(c[1].z-c[0].z)*(c[3].x-c[0].x);
            if(!Finite(area)||Mathf.Abs(area)<1e-9f)return false;
            int mode=(int)ft.maskMode;
            var part=source.Part;
            float gain=part==WakeRenderer.FoamPart.Hull?HullGain(source.Ship.currentSpeed):1;
            stamp=new Stamp{Source=source,Corners=c,Foam=ft,Tex=ft.tex,Mask=ft.mask,
                Scale=ft.scaleUV,Offset=ft.offsetUV,Alpha=ft.alpha,MaskAlpha=ft.maskAlpha,
                Mode=mode,Silent=gain==0};
            if(gain==0)return true; // intended zero at rest; no synthetic quad
            if(!ft.tex||ft.alpha<=0||mode<0||mode>3||(!ft.mask&&(mode==1||mode==3)))return false;
            float age=part==WakeRenderer.FoamPart.Hull?0:n.NormalizedAge;
            if(!Finite(age))return false;
            var d=new Decal{A=c[0],B=c[1],C=c[2],D=c[3],Scale=ft.scaleUV,Offset=ft.offsetUV,
                Data=new Vector4(Mathf.Clamp01(age),(float)part,Mathf.Min(4,ft.alpha)*gain,
                    ft.mask?Mathf.Clamp01(ft.maskAlpha):0),Mode=mode};
            // A compact cubic kernel along the original propwash axis. At uniform
            // spacing the weights sum to one. Wider aged samples are energy-normalized.
            if(aft && !ft.mask && mode==0 && Finite(aft.spacing) && aft.spacing>0){
                float dx=c[3].x-c[0].x,dz=c[3].z-c[0].z;
                float len=Mathf.Sqrt(dx*dx+dz*dz);
                if(Finite(len) && len>.0001f){
                    float gap=Mathf.Min(1.45f,aft.spacing/len);
                    float step=Mathf.Max(.32f,gap);
                    float pad=2*step-.5f;
                    d.H0=d.H1=d.H2=d.H3=new Vector2(dx*pad,dz*pad);
                    d.Ridge=gap/step;
                    d.Aft=aft;
                }
            }
            if(part==WakeRenderer.FoamPart.Bow){
                bool own=false,other=false;
                float x0=Mathf.Min(Mathf.Min(c[0].x,c[1].x),Mathf.Min(c[2].x,c[3].x)),
                      x1=Mathf.Max(Mathf.Max(c[0].x,c[1].x),Mathf.Max(c[2].x,c[3].x));
                float z0=Mathf.Min(Mathf.Min(c[0].z,c[1].z),Mathf.Min(c[2].z,c[3].z)),
                      z1=Mathf.Max(Mathf.Max(c[0].z,c[1].z),Mathf.Max(c[2].z,c[3].z));
                for(int i=0;i<hulls.Count;i++){
                    var h=hulls[i];
                    if(ReferenceEquals(h.Ship,source.Ship)){
                        own=true;d.H0=h.Local(c[0]);d.H1=h.Local(c[1]);d.H2=h.Local(c[2]);d.H3=h.Local(c[3]);
                    } else if(x0<=h.MaxX && x1>=h.MinX && z0<=h.MaxZ && z1>=h.MinZ)other=true;
                }
                d.Ridge=own&&!other?1:0;
            }
            int j=0;for(;j<usedGroups;j++)if(ReferenceEquals(groups[j].Tex,ft.tex)&&ReferenceEquals(groups[j].Mask,ft.mask))break;
            if(j==usedGroups){if(j==groups.Count)groups.Add(new Group());groups[j].Tex=ft.tex;groups[j].Mask=ft.mask;usedGroups++;}
            groups[j].Indices.Add(decals.Count);decals.Add(d);
            // Native V-shaped shoulder textures may be empty at their centre.
            // Sample the lobes and centre in a rotating order on proof retries.
            Probe(d,.26f,.52f);Probe(d,.74f,.52f);Probe(d,.5f,.5f);Probe(d,.37f,.28f);Probe(d,.63f,.72f);
            return true;
        }
        void Probe(Decal d,float u,float v){
            probes.Add(new Vector3(d.A.x+u*(d.B.x-d.A.x)+v*(d.D.x-d.A.x),d.A.y,
                                   d.A.z+u*(d.B.z-d.A.z)+v*(d.D.z-d.A.z)));
        }
        public void Finish(){
            for(int g=0;g<usedGroups;g++){
                var group=groups[g];
                for(int start=0;start<group.Indices.Count;){
                    int end=Math.Min(start+VertexLimit/4,group.Indices.Count);
                    pos.Clear();uv.Clear();raw.Clear();data.Clear();hull.Clear();tri.Clear();
                    for(int j=start;j<end;j++){
                        var d=decals[group.Indices[j]];int i=pos.Count;
                        if(d.Aft){
                            float oldest;
                            if(ends.TryGetValue(d.Aft,out oldest) && oldest>.028f){
                                float width=Mathf.Min(.23f,.36f*oldest);
                                float fade=Smooth(.028f,.10f,oldest);
                                d.Data.z*=1f-.96f*fade*Smooth(oldest-width,oldest,d.Data.x);
                            }
                        }
                        Vert(d,d.A,d.H0,0);Vert(d,d.B,d.H1,1);Vert(d,d.C,d.H2,2);Vert(d,d.D,d.H3,3);
                        tri.Add(i);tri.Add(i+1);tri.Add(i+2);tri.Add(i);tri.Add(i+2);tri.Add(i+3);
                    }
                    if(BatchCount==draws.Count){
                        var mesh=new Mesh{name="WOTS native ship decals",hideFlags=HideFlags.HideAndDontSave};
                        mesh.MarkDynamic();draws.Add(new Draw{Mesh=mesh,Props=new MaterialPropertyBlock()});
                    }
                    var draw=draws[BatchCount++];
                    draw.Mesh.Clear();draw.Mesh.SetVertices(pos);draw.Mesh.SetUVs(0,uv);draw.Mesh.SetUVs(1,raw);
                    draw.Mesh.SetUVs(2,data);draw.Mesh.SetUVs(3,hull);draw.Mesh.SetTriangles(tri,0);
                    draw.Props.SetTexture("Wots_NodeTex",group.Tex);
                    draw.Props.SetTexture("Wots_NodeMask",group.Mask?group.Mask:Texture2D.blackTexture);
                    VertexCount+=pos.Count;start=end;
                }
            }
        }
        void Vert(Decal d,Vector4 p,Vector2 h,int i){
            var st=quad[i];pos.Add(new Vector3(p.x,p.y,p.z));
            uv.Add(new Vector2(d.Offset.x+st.x*d.Scale.x,d.Offset.y+st.y*d.Scale.y));
            raw.Add(st);data.Add(d.Data);hull.Add(new Vector4(h.x,h.y,d.Ridge,d.Mode));
        }
        public void Dispose(){
            foreach(var draw in draws)try{if(draw.Mesh)UnityEngine.Object.Destroy(draw.Mesh);}catch{}
            groups.Clear();draws.Clear();hulls.Clear();ends.Clear();decals.Clear();probes.Clear();BatchCount=VertexCount=usedGroups=0;
        }
    }
}
