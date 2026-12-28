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
            internal float Ridge,Mode,Shared;
            internal int BowGroup;
            internal AddFoamTrail Aft;
            internal int Station;
        }
        // Frame-local, indexed by native node identity. No time integration.
        struct Station {
            internal Vector2 Center,Axis,Tangent;
            internal float Age,HalfWidth,Step,Bend,WidthFade;
            internal int Prev,Next;
        }
        readonly Dictionary<WaveOverlay,int> stationIds=new Dictionary<WaveOverlay,int>(WakeReference<WaveOverlay>.Instance);
        readonly List<Station> stations=new List<Station>(128);
        readonly Dictionary<WaveOverlay,int> bowIds=new Dictionary<WaveOverlay,int>(WakeReference<WaveOverlay>.Instance);
        readonly HashSet<AddFoamTrail> bowRuns=new HashSet<AddFoamTrail>(WakeReference<AddFoamTrail>.Instance);
        struct BowState {internal float Age,Stretch;internal int Frame;}
        readonly Dictionary<WaveOverlay,BowState> bowState=new Dictionary<WaveOverlay,BowState>(WakeReference<WaveOverlay>.Instance);
        readonly List<WaveOverlay> oldBows=new List<WaveOverlay>();
        int drawSerial;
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
        public int NodeCount {get;private set;}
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
            stations.Clear();stationIds.Clear();bowIds.Clear();bowRuns.Clear();NodeCount=0;drawSerial++;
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
            var part=source.Part;
            // Only the ship-shaped stamp survives the normal wake eligibility
            // cutoff as intentional silence. Never mute its bow or stern here.
            bool hullPart=part==WakeRenderer.FoamPart.Hull;
            bool sinking=hullPart && source.Ship && source.Ship.isDestroyed && source.Ship.damageableSea && source.Ship.damageableSea.parentUnitSea==source.Ship;
            if(n.Hide||n.Kill||(hullPart&&!sinking&&!Eligible(source.Ship))||ft==null||!ft.IsDrawable||
                !Finite(ft.alpha)||!Finite(ft.maskAlpha)||!Valid(ft.scaleUV)||!Valid(ft.offsetUV)||
                c==null||c.Length!=4||!Valid(c[0])||!Valid(c[1])||!Valid(c[2])||!Valid(c[3]))return false;
            var aft=source.Part==WakeRenderer.FoamPart.Stern?source.Emitter as AddFoamTrail:null;
            if(aft && !ft.mask && (int)ft.maskMode==0 && Finite(n.NormalizedAge)){
                float old;
                if(!ends.TryGetValue(aft,out old)||n.NormalizedAge>old)ends[aft]=n.NormalizedAge;
            }
            var bounds=n.BoundingBox;
            if(aft && Finite(aft.spacing) && aft.spacing>0)bounds.Expand(4f*aft.spacing);
            var bow=part==WakeRenderer.FoamPart.Bow && !ft.mask && (int)ft.maskMode==0 ?
                source.Emitter as AddFoamTrail:null;
            // Keep the neighbouring sample when the camera cuts across a join.
            bool wing=bow && Finite(bow.spacing) && bow.spacing>0;
            if(wing)bounds.Expand(2.7f*bow.spacing);
            bool visible=GeometryUtility.TestPlanesAABB(planes,bounds);
            if(!visible&&!aft&&part!=WakeRenderer.FoamPart.Bow)return false;
            float area=(c[1].x-c[0].x)*(c[3].z-c[0].z)-(c[1].z-c[0].z)*(c[3].x-c[0].x);
            if(!Finite(area)||Mathf.Abs(area)<1e-9f)return false;
            int mode=(int)ft.maskMode;
            float gain=sinking&&SurfaceEvents.Sinking(source.Ship)?0:part==WakeRenderer.FoamPart.Hull?HullGain(source.Ship.currentSpeed):1;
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
                    // Include off-screen neighbours in the *shape* only. Turning
                    // the camera must not change the tangent at a visible join.
                    var width=new Vector2(c[1].x-c[0].x,c[1].z-c[0].z);
                    var center=new Vector2((c[0].x+c[2].x)*.5f,(c[0].z+c[2].z)*.5f);
                    float half=.5f*width.magnitude;
                    if(area>0 && Valid(center) && Finite(half) && half>.0001f &&
                       Mathf.Abs(width.x*dx+width.y*dz)<.01f*half*len){
                        d.Station=stations.Count+1;
                        stationIds[n]=stations.Count;
                        stations.Add(new Station {Center=center,Axis=new Vector2(dx,dz)/len,
                            WidthFade=1f-Smooth(.74f,1f,half/aft.spacing),
                            Age=age,HalfWidth=half,Step=len*step,Prev=-1,Next=-1});
                    }
                }
            }
            if(part==WakeRenderer.FoamPart.Bow){
                if(!ft.mask && mode==0){
                    float knots=source.Ship.currentSpeed/.0514444f;
                    float stretch=2.35f-.70f*Smooth(5,15,knots)-.65f*Smooth(15,27,knots);
                    BowState cached;
                    if(!bowState.TryGetValue(n,out cached)||age<cached.Age-.00001f || (!source.Ship.isDestroyed&&knots>0)){
                        cached=new BowState{Stretch=Smooth(0,1,knots)*stretch};
                    }
                    cached.Age=age;cached.Frame=drawSerial;bowState[n]=cached;
                    d.Data.w=-cached.Stretch;
                }
            }
            if(!visible)return false;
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
            if(wing && area>0 && d.Data.w<0){
                d.BowGroup=j;bowIds[n]=decals.Count;bowRuns.Add(bow);
            }
            groups[j].Indices.Add(decals.Count);decals.Add(d);NodeCount++;
            // Native V-shaped shoulder textures may be empty at their centre.
            // Sample the lobes and centre in a rotating order on proof retries.
            Probe(d,.26f,.52f);Probe(d,.74f,.52f);Probe(d,.5f,.5f);Probe(d,.37f,.28f);Probe(d,.63f,.72f);
            return true;
        }
        void Probe(Decal d,float u,float v){
            probes.Add(new Vector3(d.A.x+u*(d.B.x-d.A.x)+v*(d.D.x-d.A.x),d.A.y,
                                   d.A.z+u*(d.B.z-d.A.z)+v*(d.D.z-d.A.z)));
        }
        static Vector2 Along(Decal d){return new Vector2(d.D.x-d.A.x,d.D.z-d.A.z);}
        static Vector4 Between(Vector4 a,Vector4 b,float t){
            return new Vector4(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t),
                               Mathf.Lerp(a.z,b.z,t),Mathf.Lerp(a.w,b.w,t));
        }
        void JoinWings(int older,int newer,float gap){
            var a=decals[older];var b=decals[newer];
            if(a.BowGroup!=b.BowGroup || a.Data.x<=b.Data.x ||
               a.Scale.x!=b.Scale.x || a.Scale.y!=b.Scale.y ||
               a.Offset.x!=b.Offset.x || a.Offset.y!=b.Offset.y)return;
            var delta=.5f*new Vector2((b.A.x-a.A.x)+(b.C.x-a.C.x),(b.A.z-a.A.z)+(b.C.z-a.C.z));
            float len=delta.magnitude;
            var u=Along(a);var v=Along(b);
            float la=u.magnitude,lb=v.magnitude;
            if(!Finite(len) || len<.68f*gap || len>1.32f*gap || la<.0001f || lb<.0001f ||
               Vector2.Dot(u,v)<.82f*la*lb || Vector2.Dot(delta,u)<.6f*len*la ||
               Vector2.Dot(delta,v)<.6f*len*lb)return;
            // Ramp in with the new native crest. Retire the blend as the older
            // endpoint fades out, before Ceto recycles it. No clock of our own.
            // Wide, aged stamps already overlap. Preserve their native detail.
            float share=.30f*Smooth(0,.016f,b.Data.x)*Smooth(0,.25f,b.Data.z)*
                        (1-Smooth(.40f,.84f,a.Data.x))*(1-Smooth(1.05f,2.55f,Mathf.Min(la,lb)/len));
            if(share<=0)return;
            // The two interpolants sum to share*(alphaA+alphaB). WakeField
            // subtracts this from the plume only. White stays on the crests.
            a.Shared+=share;b.Shared+=share;
            decals[older]=a;decals[newer]=b;
            for(int k=1;k<3;k++){
                float t=k/3f;
                var d=new Decal{A=Between(a.A,b.A,t),B=Between(a.B,b.B,t),
                    C=Between(a.C,b.C,t),D=Between(a.D,b.D,t),
                    H0=Vector2.Lerp(a.H0,b.H0,t),H1=Vector2.Lerp(a.H1,b.H1,t),
                    H2=Vector2.Lerp(a.H2,b.H2,t),H3=Vector2.Lerp(a.H3,b.H3,t),
                    Scale=a.Scale,Offset=a.Offset,Mode=-1f,
                    Data=Between(a.Data,b.Data,t)};
                d.Data.z*=share;
                groups[a.BowGroup].Indices.Add(decals.Count);decals.Add(d);
            }
        }
        void ConnectBows(){
            foreach(var emitter in bowRuns){
                var list=emitter.Overlays as IList<WaveOverlay>;
                if(list==null)continue;
                int prev=-1;
                for(int k=0;k<list.Count;k++){
                    int next;
                    if(list[k]==null || !bowIds.TryGetValue(list[k],out next)){prev=-1;continue;}
                    if(prev>=0)JoinWings(prev,next,emitter.spacing);
                    prev=next;
                }
            }
        }
        void Connect(){
            if(stations.Count<2)return;
            // Ceto appends to this list in emission order. The render dictionary
            // can be in any order. A missing/masked/killed node breaks the run.
            foreach(var emitter in ends.Keys){
                var list=emitter.Overlays as IList<WaveOverlay>;
                if(list==null)continue;
                int prev=-1;
                for(int j=0;j<list.Count;j++){
                    int next;
                    if(list[j]==null||!stationIds.TryGetValue(list[j],out next)){prev=-1;continue;}
                    if(prev>=0){
                        var a=stations[prev];var b=stations[next];
                        var delta=b.Center-a.Center;
                        float len=delta.magnitude,gap=emitter.spacing;
                        // Reject jumps, reverse travel, doubled samples and folds.
                        if(a.Age>b.Age && len>.68f*gap && len<1.32f*gap &&
                           Vector2.Dot(a.Axis,b.Axis)>.82f && Vector2.Dot(a.Axis,delta)>.6f*len &&
                           Vector2.Dot(b.Axis,delta)>.6f*len){
                            a.Next=next;b.Prev=prev;
                            stations[prev]=a;stations[next]=b;
                        }
                    }
                    prev=next;
                }
            }
            for(int i=0;i<stations.Count;i++){
                var s=stations[i];
                if(s.Prev<0 && s.Next<0)continue;
                var a=s.Prev<0?s:stations[s.Prev];var b=s.Next<0?s:stations[s.Next];
                float incoming=(a.Axis-s.Axis).magnitude, outgoing=(b.Axis-s.Axis).magnitude;
                float ready=Smooth(0,.009f,b.Age);
                // A chord follows the transom's path, which can differ substantially
                // from the bow heading. Use half the heading change at open ends.
                if(incoming<=.009f && outgoing<=.009f){
                    s.Tangent=s.Axis;stations[i]=s;continue;
                }
                var back=(s.Center-a.Center).normalized;
                var front=(b.Center-s.Center).normalized;
                var tip=(back+.5f*(s.Axis-a.Axis)).normalized;
                if(s.Prev<0)s.Tangent=(front+.5f*(s.Axis-b.Axis)).normalized;
                else if(s.Next<0)s.Tangent=tip;
                else s.Tangent=Vector2.Lerp(tip,(back+front).normalized,ready).normalized;
                float bend=Mathf.Max(Smooth(.009f,.064f,incoming),ready*Smooth(.009f,.064f,outgoing));
                // A wide old sample still guides the next two stations. Retire
                // its own correction smoothly as its white component disappears.
                s.Bend=bend*s.WidthFade*(1f-Smooth(.15f,.204f,s.Age));
                stations[i]=s;
            }
        }
        // A cubic B-spline spans [-2,2]. Adjacent strips share station centres
        // and normals at integer intersections. Their four B3 weights therefore
        // partition unity on the bend, without dividing away native alpha or fade.
        void Strip(Decal d,Station s){
            int start=pos.Count;
            for(int k=-2;k<=2;k++){
                var row=s;
                int sign=k<0?-1:1;
                float blend=s.Bend;
                var center=s.Center;
                for(int n=0;n<sign*k;n++){
                    int j=sign<0?row.Prev:row.Next;
                    if(j<0){
                        // Outside the sampled path keep the original support
                        // distance, including the short, newly emitted cap.
                        center+=row.Tangent*(sign*s.Step);
                    }else{
                        var other=stations[j];
                        float w=sign<0?1:Smooth(0,.009f,other.Age);
                        center=Vector2.Lerp(center+row.Tangent*(sign*s.Step),other.Center,w);
                        row.Tangent=Vector2.Lerp(row.Tangent,other.Tangent,w).normalized;
                        row.Prev=other.Prev;row.Next=other.Next;
                    }
                }
                center=Vector2.Lerp(s.Center+s.Axis*(k*s.Step),center,blend);
                var t=Vector2.Lerp(s.Axis,row.Tangent,blend).normalized;
                var side=new Vector2(t.y,-t.x)*s.HalfWidth;
                float v=.5f+.25f*k;
                int i=pos.Count;
                for(int u=0;u<2;u++){
                    var pt=center+side*(2*u-1);
                    pos.Add(new Vector3(pt.x,d.A.y,pt.y));
                    uv.Add(new Vector2(d.Offset.x+u*d.Scale.x,d.Offset.y+v*d.Scale.y));
                    raw.Add(new Vector2(u,v));data.Add(d.Data);
                    hull.Add(new Vector4(0,0,d.Ridge,d.Mode));
                }
                if(i==start)continue;
                tri.Add(i-2);tri.Add(i-1);tri.Add(i+1);tri.Add(i-2);tri.Add(i+1);tri.Add(i);
            }
        }
        public void Finish(){
            oldBows.Clear();
            foreach(var pair in bowState)if(pair.Value.Frame!=drawSerial)oldBows.Add(pair.Key);
            foreach(var key in oldBows)bowState.Remove(key);
            Connect();ConnectBows();
            for(int g=0;g<usedGroups;g++){
                var group=groups[g];
                for(int start=0;start<group.Indices.Count;){
                    pos.Clear();uv.Clear();raw.Clear();data.Clear();hull.Clear();tri.Clear();
                    for(;start<group.Indices.Count;start++){
                        var d=decals[group.Indices[start]];int i=pos.Count;
                        bool join=d.Station>0 && stations[d.Station-1].Bend>0;
                        if(i+(join?10:4)>VertexLimit)break;
                        // Unmasked Bow only: [-.60,0) = crest share, -1 = gap.
                        // Keep native alpha for the height, slick and white pass.
                        if(d.Shared>0)d.Mode=-d.Shared;
                        if(d.Aft){
                            float oldest;
                            if(ends.TryGetValue(d.Aft,out oldest) && oldest>.028f){
                                float width=Mathf.Min(.23f,.36f*oldest);
                                float fade=Smooth(.028f,.10f,oldest);
                                d.Data.z*=1f-.96f*fade*Smooth(oldest-width,oldest,d.Data.x);
                            }
                        }
                        if(join){Strip(d,stations[d.Station-1]);continue;}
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
                    VertexCount+=pos.Count;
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
            bowState.Clear();oldBows.Clear();groups.Clear();draws.Clear();hulls.Clear();ends.Clear();decals.Clear();probes.Clear();BatchCount=VertexCount=usedGroups=0;
            stationIds.Clear();stations.Clear();bowIds.Clear();bowRuns.Clear();NodeCount=0;
        }
    }
}
