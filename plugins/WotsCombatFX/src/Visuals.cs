using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Why=Tsukimi.NavalFX.FxAudit.Why;
namespace Tsukimi.NavalFX {
internal struct LightingState {
    internal Vector3 SunDir;
    internal Color SunColor, AmbientColor;
}
internal sealed partial class Visuals {
    // Resolve shader names once, outside the per-camera submission loop.
    static class Property {
        internal static readonly int Noise=Shader.PropertyToID("_Noise");
        internal static readonly int FieldA=Shader.PropertyToID("_FieldA");
        internal static readonly int FieldB=Shader.PropertyToID("_FieldB");
        internal static readonly int UnionLo=Shader.PropertyToID("_UnionLo");
        internal static readonly int UnionSize=Shader.PropertyToID("_UnionSize");
        internal static readonly int Water=Shader.PropertyToID("_Water");
        internal static readonly int DropFade=Shader.PropertyToID("_DropFade");
        internal static readonly int LoA=Shader.PropertyToID("_LoA");
        internal static readonly int InvSizeA=Shader.PropertyToID("_InvSizeA");
        internal static readonly int LoB=Shader.PropertyToID("_LoB");
        internal static readonly int InvSizeB=Shader.PropertyToID("_InvSizeB");
        internal static readonly int SunLocal=Shader.PropertyToID("_SunLocal");
        internal static readonly int SunColor=Shader.PropertyToID("_SunColor");
        internal static readonly int AmbColor=Shader.PropertyToID("_AmbColor");
        internal static readonly int FogParams=Shader.PropertyToID("_FogParams");
        internal static readonly int Blend=Shader.PropertyToID("_Blend");
        internal static readonly int Sec=Shader.PropertyToID("_Sec");
        internal static readonly int MeterScale=Shader.PropertyToID("_MeterScale");
        internal static readonly int Steps=Shader.PropertyToID("_Steps");
        internal static readonly int UseDepth=Shader.PropertyToID("_UseDepth");
        internal static readonly int BlastStyle=Shader.PropertyToID("_BlastStyle");
        internal static readonly int DepthSlice=Shader.PropertyToID("_DepthSlice");
    }
    internal sealed class Slot {
        internal GameObject Source;internal Mesh Mesh;internal VolumeArt Volume;
        internal MaterialPropertyBlock Params;
        internal readonly List<ParticleSystemRenderer> Native=new List<ParticleSystemRenderer>();
        internal readonly List<ParticleSystem> Smoke=new List<ParticleSystem>();
        internal bool[] Hidden;internal Transform Follow;
        internal Vector3 Offset,Pos,Raw;internal Clip Clip;internal float Born,Gain,NextSurface,Surface;internal int Last=-1,Layer;
        internal Quaternion Rotation; internal int Family;
        internal bool Active,Direct,ShownOnce,Water,Draining;internal FxAudit.Mark Event;
        internal bool Volumetric{get{return Volume!=null;}}
        internal bool Muzzle{get{return Art.IsMuzzle(Family);}}
        internal float SampleX,SampleZ;
        internal int CameraChanges,Reasons;internal Why LastReason;internal int LastPx,RenderedFrame;internal bool WillSeen,CoreSeen;internal Camera LastCam;internal float LastSubmit;internal uint SubmittedMask;
        internal readonly Vector2[] Uvs=new Vector2[4];internal readonly Vector3[] Points=new Vector3[4];
    }
    internal int DrawLimit { get; private set; } internal int TrackingCapacity {get{return pool.Length;}}
    internal int PeakDrawn,PeakTracked;internal long PeakFill;
    readonly Slot[] pool;readonly Candidate[] candidates;readonly DrawCmd[] drawList;
    struct Candidate {
        internal Slot Slot;internal int Fr,Ka,Kb,Pw,Ph,Rank;internal long Area;internal float Depth,Blend,Sec;
        internal Vector3 UnionLo,UnionSize;internal Projection Bounds;
    }
    struct DrawCmd {
        internal Mesh Mesh,Drops;internal Matrix4x4 Matrix;internal Material Mat;internal float Depth;
        internal MaterialPropertyBlock Params;internal Projection Bounds;internal int Id;
    }
    sealed class ByPriority:System.Collections.Generic.IComparer<Candidate> {
        internal static readonly ByPriority Instance=new ByPriority();
        public int Compare(Candidate a,Candidate b){int i=b.Rank.CompareTo(a.Rank);if(i!=0)return i;
            i=a.Depth.CompareTo(b.Depth);return i!=0?i:a.Slot.Event.Id.CompareTo(b.Slot.Event.Id);}
    }
    readonly Art art;readonly VolumeArt volArt;readonly Shader volShader;
    VolumeArt shell,bomb;Shader waterShader;
    VolumeArt[] families;
    internal void UseFamilies(VolumeArt[] set){families=set;}
    int FamilyFor(int key,int visualSize){
        switch(key){
        case 0:case 1:case 2:case 3:return 0;
        case 4:return 1;
        case 5:return visualSize>0&&visualSize<=155?4:2;
        case 6:case 10:case 12:return 2;
        case 7:case 9:return 3;
        case 8:case 11:return 4;
        case 13:case 14:return 5;
        case 15:case 16:case 17:case 18:return key-9;
        case FxAudit.Large:return Art.Large;
        case FxAudit.Medium:return Art.Medium;
        case FxAudit.Small:return Art.Small;
        default:return -1;
        }
    }
    Material waterMaterial,blastMaterial;
    internal int WaterDraws,PeakWaterSteps,DropDraws;
    const int DropLimit=6;
    internal void UseWater(VolumeArt shellCache,VolumeArt bombCache,Shader program){
        shell=shellCache;bomb=bombCache;waterShader=program;
    }
    readonly int pixelCap;readonly float far;
    readonly Func<Vector3,float> surfaceHeight;readonly Func<LightingState> lighting;
    internal readonly FxAudit Audit;
    internal int Accepted,BudgetFallback,ColdFallback,Shown,Live,SuppressedNow;
    internal int DirectSeen,DirectAccepted,DirectRendered,DirectBudget;internal string LastDirectRoute;
    const CameraEvent HookEvent=CameraEvent.AfterForwardAlpha;
    const int StackSize=16;
    readonly Camera[] stack=new Camera[StackSize];readonly bool[] allowed=new bool[StackSize];
    readonly CommandBuffer[] cmdBufs=new CommandBuffer[StackSize];readonly Camera[] cmdOwners=new Camera[StackSize];
    readonly DepthTextureMode[] depthRequests=new DepthTextureMode[StackSize];
    int depth,overflow;
    Mesh volCube;
    internal bool Seen(GameObject g){foreach(var s in pool)if(s!=null&&s.Active&&s.Source==g)return s.ShownOnce;return false;}
    internal string DirectSummary(){return " retiredGunTails="+TailReclaims+" peakTracked="+PeakTracked+" peakDrawnPerCamera="+PeakDrawn+" peakCroppedPixels="+PeakFill+" water3DDraws="+WaterDraws+" peakWaterSteps="+PeakWaterSteps+" slicedVolumes="+SlicedVolumes+" peakVolumePasses="+PeakVolumePasses+Audit.Summary();}
    internal Visuals(Art cache,int cap,int pixels,float distance,Func<Vector3,float> surface=null,Action<string> log=null)
        :this(cache,cap,pixels,distance,surface,log,null,null,null){}
    internal Visuals(Art cache,int cap,int pixels,float distance,Func<Vector3,float> surface,Action<string> log,VolumeArt vol,Shader vShader,Func<LightingState> lightFn){
        art=cache;volArt=vol;volShader=vShader;lighting=lightFn;
        DrawLimit=Mathf.Clamp(cap,1,64);pool=new Slot[Mathf.Clamp(DrawLimit*2,48,96)];candidates=new Candidate[pool.Length];drawList=new DrawCmd[DrawLimit];
        groups=new Group[DrawLimit];passes=new Pass[DrawLimit*MaxLayers];
        pixelCap=pixels<=0?0:Mathf.Clamp(pixels,32,16384);far=Mathf.Clamp(distance,0,100000);surfaceHeight=surface;Audit=new FxAudit(log);
    }
    // Borrow Depth for this draw pass only. A changed mode (e.g. Ceto adding
    // Depth | DepthNormals in OnWillRenderObject) belongs to the other writer.
    float VolumeDepth(Camera cam,int idx,bool main){
        DepthTextureMode mode=cam.depthTextureMode;
        if((mode&DepthTextureMode.Depth)!=0)return 1f;
        if(!main)return 0f;
        depthRequests[idx]=mode|DepthTextureMode.Depth;
        cam.depthTextureMode=depthRequests[idx];
        return 1f;
    }
    void FinishPass(int idx){
        Camera cam=stack[idx];stack[idx]=null;
        DepthTextureMode requested=depthRequests[idx];depthRequests[idx]=DepthTextureMode.None;
        if(requested!=DepthTextureMode.None&&cam&&cam.depthTextureMode==requested)
            cam.depthTextureMode=requested&~DepthTextureMode.Depth;
        var cb=cmdBufs[idx];var owner=cmdOwners[idx];cmdOwners[idx]=null;
        if(cb!=null){if(owner)owner.RemoveCommandBuffer(HookEvent,cb);cb.Clear();}
    }
    void ResetPasses(){
        while(depth>0)FinishPass(--depth);
        overflow=0;RestoreAllNative();ClearAllMasks();
    }
    // Pool-only events cannot prove that a shared flash is a gun, even for a known template.
    internal void Fire(GameObject prefab,GameObject source,float now){
        if(!prefab||!source)return;
        int key=FxAudit.Index(prefab.name);
        if(!FxAudit.MuzzleKey(key))return;
        var mark=Audit.Plan(key,"gun-offset",false,source.transform.position.y);
        Begin(source,now,key,mark);
    }
    internal void Spawn(GameObject prefab,GameObject source,float now,FxAudit.Mark planned=default(FxAudit.Mark)){
        if(!prefab||!source)return;int key=FxAudit.Index(prefab.name);if(key<0)return;
        if(FxAudit.MuzzleKey(key))return;
        Begin(source,now,key,planned.Id!=0&&planned.Key==key?planned:Audit.New(key,"pool-only",false));
    }
    void Begin(GameObject source,float now,int key,FxAudit.Mark m){
        Audit[key].Out++;Audit.Watch(m,source);if(m.Trace)Audit.Log(m,"pool checkout rawY="+FxAudit.F(source.transform.position.y));
        Recycle(source);
        int id=FamilyFor(key,m.VisualSize);
        if(id<0){Audit.Route(m,Why.Original);return;}
        bool waterArt=Art.IsWater(id), direct=key==5, muzzle=Art.IsMuzzle(id);
        if(muzzle&&m.Trace)Audit.Log(m,"chosen "+Art.Names[id]);
        if(direct){DirectSeen++;LastDirectRoute="native:no renderer";}
        var cache=families!=null&&id<families.Length?families[id]:(id==0?shell:id==1?bomb:id==2?volArt:null);
        bool canUseVol=cache!=null&&!cache.Failed&&(waterArt?waterShader:volShader)!=null;
        bool useVol=canUseVol&&cache.Ready&&art.Noise;
        Clip clip=null;
        if(!useVol){
            if(canUseVol){cache.Want();art.WarmNoise();}
            // Never show a generic legacy card as a newly supplied family.
            if(id<3)clip=art.Clips[id];
            if(clip==null||!clip.Complete){
                if(!canUseVol&&id<3)art.Want(id);
                ColdFallback++;if(direct)LastDirectRoute="native:cold";
                Audit.Route(m,Why.Cold);return;
            }
        }
        // Reclaim expired seats before checkout, even if many events arrive ahead of LateUpdate.
        // Tick polls draining systems once per update, independent of salvo size.
        foreach(var q in pool)if(q!=null&&q.Active&&!q.Draining)AdvanceExpiry(q,now);
        // Do not let long smoke tails fill every tracking seat during rapid fire.
        if(muzzle){
            int active=0;
            foreach(var q in pool)if(q!=null&&q.Active&&q.Muzzle)active++;
            if(active>=pool.Length/2&&!RetireOldGunTail(now)){BudgetFallback++;Audit.Route(m,Why.Pool);return;}
        }
        if(direct){int active=0;foreach(var q in pool)if(q!=null&&q.Active&&q.Direct&&!q.Draining)active++;
            if(active>=Math.Min(24,Math.Max(1,DrawLimit/2))&&!ReclaimUnseen(now,true)){DirectBudget++;BudgetFallback++;LastDirectRoute="native:impact cap";Audit.Route(m,Why.DirectCap);return;}}
        int i;for(i=0;i<pool.Length;i++)if(pool[i]==null||!pool[i].Active)break;
        if(i==pool.Length&&!muzzle&&ReclaimUnseen(now,false))for(i=0;i<pool.Length;i++)if(pool[i]==null||!pool[i].Active)break;
        if(i==pool.Length){BudgetFallback++;if(direct){DirectBudget++;LastDirectRoute="native:pool cap";}Audit.Route(m,Why.Pool);return;}
        var s=pool[i];if(s==null){s=new Slot();pool[i]=s;}
        var native=s.Native;
        source.GetComponentsInChildren(true,native);
        if(native.Count==0){Audit.Route(m,Why.NoRenderer);return;}
        int layer=native[0].gameObject.layer;
        for(int k=0;k<native.Count;k++)if(native[k]&&native[k].enabled&&native[k].gameObject.activeInHierarchy){layer=native[k].gameObject.layer;break;}
        s.WillSeen=s.CoreSeen=s.Draining=false;s.LastCam=null;s.LastSubmit=float.NegativeInfinity;s.SubmittedMask=0;
        s.Event=m;s.CameraChanges=s.Reasons=0;s.LastReason=Why.None;s.LastPx=0;s.Direct=direct;s.Water=waterArt;s.Family=id;s.ShownOnce=false;s.Volume=useVol?cache:null;
        if(useVol)s.Rotation=muzzle?source.transform.rotation:Quaternion.Euler(0f,key==17?source.transform.eulerAngles.y:(m.Id*137.508f)%360f,0f);
        s.Gain=key==0?.22f:key==1?.42f:key==2?.78f:key==6?1.05f:key==7?.85f:key==9?1.15f:key==10?.88f:1f;
        s.Source=source;s.Raw=source.transform.position;s.Pos=s.Raw;s.Follow=null;
        s.Layer=layer;
        if(s.Hidden==null||s.Hidden.Length<native.Count)s.Hidden=new bool[native.Count];
        s.NextSurface=float.NegativeInfinity;s.Last=-1;s.Clip=clip;s.Born=now;s.Active=true;Live++;PeakTracked=Mathf.Max(PeakTracked,Live);Accepted++;Audit[key].Accepted++;if(direct){DirectAccepted++;LastDirectRoute=useVol?"eligible:3d":"eligible";}
    }
    static void EnsureMesh(Slot s){if(s.Mesh)return;
        s.Mesh=new Mesh();s.Mesh.name="NavalFX quad";s.Mesh.MarkDynamic();
        s.Mesh.vertices=s.Points;s.Mesh.triangles=new int[]{0,1,2,0,2,3};}
    void EnsureVolCube(){
        if(volCube)return;
        volCube=new Mesh();volCube.name="NavalFX volume cube";
        volCube.vertices=new Vector3[]{
            new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,1,0),new Vector3(0,1,0),
            new Vector3(0,0,1),new Vector3(1,0,1),new Vector3(1,1,1),new Vector3(0,1,1)
        };
        // Outward CW winding in Unity LH coords -> Cull Front draws back faces from outside or inside.
        volCube.triangles=new int[]{
            0,3,2, 0,2,1,
            5,6,7, 5,7,4,
            4,7,3, 4,3,0,
            1,2,6, 1,6,5,
            4,0,1, 4,1,5,
            3,7,6, 3,6,2
        };
        volCube.bounds=new Bounds(new Vector3(.5f,.5f,.5f),Vector3.one);
    }
    Material SharedMaterial(bool water){
        Material m=water?waterMaterial:blastMaterial;
        if(m)return m;
        m=new Material(water?waterShader:volShader);
        if(water)waterMaterial=m;else blastMaterial=m;
        m.name=water?"NavalFX/WaterVolume":"NavalFX/VolumeBlast";m.renderQueue=3001;
        m.SetTexture(Property.Noise,art.Noise);
        return m;
    }
    static bool NativeStillPlaying(Slot s){
        if(!s.Source||!s.Source.activeInHierarchy)return false;
        // Discover once at the transition, including inactive child systems.
        // Keep the list capacity but release all references when the pool root returns.
        if(!s.Draining)s.Source.GetComponentsInChildren(true,s.Smoke);
        for(int k=0;k<s.Smoke.Count;k++){
            var ps=s.Smoke[k];if(ps&&ps.particleCount>0)return true;
        }
        return false;
    }
    bool IsPastEnd(Slot s,float now){
        if(s.Volumetric)return (now-s.Born)>=s.Volume.StopSec;
        return s.Clip==null||(now-s.Born)*s.Clip.Rate>=s.Clip.Stop;
    }
    void AdvanceExpiry(Slot s,float now){
        if(s.Draining){
            if(now-s.Born>=30f||!NativeStillPlaying(s))EndSlot(s);
            return;
        }
        if(IsPastEnd(s,now)){
            if(!s.Muzzle&&s.ShownOnce&&(!s.Water||s.Volumetric)&&!s.Direct&&now-s.Born<30f&&NativeStillPlaying(s)){s.Draining=true;return;}
            EndSlot(s);
        }
    }
    void ConfirmPass(Slot s,Camera c){
        if(s==null||!s.Active||s.Draining||!c)return;
        if(!s.WillSeen){s.WillSeen=true;Audit[s.Event.Key].WillRender++;if(s.Event.Trace)Audit.Log(s.Event,"cameraRender "+c.name+(s.Volumetric?" [3D]":"")+" frame="+s.RenderedFrame+" layer="+s.Layer);}
        if(!s.CoreSeen&&s.RenderedFrame>=24&&s.RenderedFrame<=96){s.CoreSeen=true;Audit[s.Event.Key].CoreRendered++;
            if(s.Event.Trace)Audit.Log(s.Event,"coreRender "+c.name+(s.Volumetric?" [3D]":"")+" frame="+s.RenderedFrame+" projectedPx="+s.LastPx+" near/far="+FxAudit.F(c.nearClipPlane)+"/"+FxAudit.F(c.farClipPlane));}
    }
    // Only detached, mature visual smoke may yield to a new muzzle. Native ownership,
    // all fresh flashes and the half pool reserved for water/impacts are untouched.
    int TailReclaims;
    bool RetireOldGunTail(float now){
        Slot tail=null;int bestIdle=-1;float oldest=-1f;
        foreach(var q in pool){
            if(q==null||!q.Active||!q.Muzzle||q.Source||q.Draining||q.Volume==null)continue;
            float sec=now-q.Born;if(sec<1.25f)continue;
            int idle=now-q.LastSubmit>.25f?1:0;
            float progress=sec/q.Volume.StopSec;
            if(idle>bestIdle||(idle==bestIdle&&progress>oldest)){tail=q;bestIdle=idle;oldest=progress;}
        }
        if(tail==null)return false;
        EndSlot(tail);TailReclaims++;return true;
    }
    bool ReclaimUnseen(float now,bool directOnly){
        Slot candidate=null;
        foreach(var q in pool)if(q!=null&&q.Active&&!q.Draining&&(!directOnly||q.Direct)&&!q.ShownOnce&&now-q.Born>.5f&&
            (q.LastReason==Why.TooFar||q.LastReason==Why.ClipDepth||q.LastReason==Why.Angle||q.LastReason==Why.Frustum||q.LastReason==Why.Layer||q.LastReason==Why.Projection))
            if(candidate==null||q.Born<candidate.Born)candidate=q;
        if(candidate==null)return false;EndSlot(candidate);return true;
    }
    internal void ShiftOrigin(Vector3 delta){
        if(Live==0)return;
        foreach(var s in pool)if(s!=null&&s.Active){
            if(s.Muzzle||(s.Source==null&&s.Follow==null)){s.Raw-=delta;s.Pos-=delta;}
            if(s.Water)s.NextSurface=float.NegativeInfinity;
        }
    }
    internal void NativeReturn(GameObject prefab,GameObject obj){if(prefab)Audit.Returned(FxAudit.Index(prefab.name),obj);Recycle(obj);}
    // A muzzle cloud is emitted into world space. Source stays attached to the ship for
    // native audio, renderer suppression and recycle only. Never move a pooled object.
    void Anchor(Slot s,float now){
        if(s.Muzzle){s.Pos=s.Raw;return;}
        if(s.Source)s.Raw=s.Source.transform.position;else if(s.Follow)s.Raw=s.Follow.TransformPoint(s.Offset);
        s.Pos=s.Raw;if(!s.Water)return;
        // Shell spray (Micro through Medium) is baked at local y=0. Even the old
        // +.008 bias can separate a Micro column from the trough at its first key.
        // Reuse one sample across player views at the same simulation time and XZ.
        bool shellSpray=s.Family==0;
        if((shellSpray?now!=s.NextSurface:now>=s.NextSurface)||s.SampleX!=s.Raw.x||s.SampleZ!=s.Raw.z){
            float h=surfaceHeight==null?0:surfaceHeight(s.Raw);
            if(float.IsNaN(h)||float.IsInfinity(h))h=0;
            s.Surface=h;s.NextSurface=shellSpray?now:now+.25f;s.SampleX=s.Raw.x;s.SampleZ=s.Raw.z;
        }
        s.Pos.y=shellSpray?s.Surface:Mathf.Max(s.Raw.y,s.Surface)+.008f;
    }
    internal void Recycle(GameObject g){if(!g||Live==0)return;foreach(var s in pool)if(s!=null&&s.Active&&s.Source==g){
        RestoreNative(s);if(!s.Muzzle)s.Raw=g.transform.position;
        if(s.Event.Trace)Audit.Log(s.Event,"native recycle; wasSubmitted="+s.ShownOnce+" last="+s.LastReason+" rawY="+FxAudit.F(s.Raw.y));
        Transform p=g.transform.parent;if(!s.Muzzle&&!s.Water&&!s.Direct&&p!=null&&p.name!="TempObjects"){s.Follow=p;s.Offset=p.InverseTransformPoint(s.Raw);}
        s.Source=null;s.Native.Clear();s.Smoke.Clear();
        if(s.Draining)EndSlot(s);
    }}
    static bool NativeAvailable(Slot s){
        if(s.Native.Count==0)return true; // detached display tail
        foreach(var r in s.Native)if(r&&r.enabled&&r.gameObject.activeInHierarchy)return true;
        return false;
    }
    void RestoreNative(Slot s){
        for(int k=0;k<s.Native.Count;k++)if(s.Hidden[k]){if(s.Native[k])s.Native[k].enabled=true;s.Hidden[k]=false;SuppressedNow--;}}
    void SuppressNative(Slot s){
        for(int k=0;k<s.Native.Count;k++){var re=s.Native[k];if(re&&re.enabled&&!s.Hidden[k]){s.Hidden[k]=true;re.enabled=false;SuppressedNow++;}}}
    void RestoreAllNative(){if(Live==0)return;foreach(var s in pool)if(s!=null&&s.Active)RestoreNative(s);}
    void SuppressForDepth(int d){if(Live==0)return;uint bit=1u<<d;foreach(var s in pool)if(s!=null&&s.Active&&(s.SubmittedMask&bit)!=0)SuppressNative(s);}
    void ClearAllMasks(){if(Live==0)return;foreach(var s in pool)if(s!=null&&s.Active)s.SubmittedMask=0;}
    void EndSlot(Slot s){RestoreNative(s);s.SubmittedMask=0;
        if(!s.ShownOnce){Audit[s.Event.Key].NoView++;if(s.Event.Trace)Audit.Log(s.Event,"ended without submitting; last="+s.LastReason+" projected="+s.LastPx);}
        s.Active=false;s.Draining=false;s.Volume=null;Live--;s.Source=null;s.Follow=null;s.Native.Clear();s.Smoke.Clear();s.Clip=null;s.LastCam=null;
        if(s.Params!=null)s.Params.Clear();}
    internal void Tick(float now){if(depth!=0||overflow!=0)ResetPasses();
        if(Live==0)return;
        foreach(var s in pool){if(s==null||!s.Active)continue;
            AdvanceExpiry(s,now);if(!s.Active)continue;
            if(s.Source&&!s.Source.activeInHierarchy)Recycle(s.Source);
        }}
    internal void Pre(Camera cam,bool main,bool horizon,float now){
        if(Live==0&&depth==0)return;
        bool player=main||horizon;
        RestoreAllNative();
        if(!player&&depth>0&&!allowed[depth-1]&&stack[depth-1]==cam)return;
        if(depth==stack.Length||overflow!=0){overflow++;return;}
        int idx=depth;stack[depth]=cam;allowed[depth++]=player;
        if(player)Apply(cam,idx,now,main);
        else if(depth==1)foreach(var s in pool)if(s!=null&&s.Active&&!s.Draining&&!s.ShownOnce)Reject(s,Why.OtherCamera,cam,0);
    }
    internal void Post(Camera cam){
        if(depth==0){if(overflow>0)overflow--;return;}
        int idx=-1;for(int k=depth-1;k>=0;k--)if(stack[k]==cam){idx=k;break;}
        if(idx<0){if(overflow>0)overflow--;return;}
        overflow=0;
        // Unwind this camera and any nested RenderWithShader sub-cameras that never fired onPostRender.
        if(allowed[idx]){uint bit=1u<<idx;foreach(var s in pool)if(s!=null&&s.Active&&(s.SubmittedMask&bit)!=0)ConfirmPass(s,cam);}
        uint keep=(1u<<idx)-1u;
        if(Live>0)foreach(var s in pool)if(s!=null&&s.Active)s.SubmittedMask&=keep;
        for(int k=depth-1;k>=idx;k--)FinishPass(k);
        depth=idx;
        RestoreAllNative();
        if(depth>0&&allowed[depth-1])SuppressForDepth(depth-1);
    }
    void Reject(Slot s,Why why,Camera cam,int px){int bit=1<<(int)why;s.LastReason=why;s.LastPx=px;
        if((s.Reasons&bit)!=0)return;s.Reasons|=bit;Audit[s.Event.Key].Reasons[(int)why]++;
        if(s.Event.Trace&&!s.ShownOnce)Audit.Log(s.Event,"no card: "+why+" camera="+(cam?cam.name:"none")+" rawY="+FxAudit.F(s.Raw.y)+" cardY="+FxAudit.F(s.Pos.y)+" projectedPx="+px);}
    LightingState ReadLighting(){
        if(lighting!=null)return lighting();
        Vector4 sd=Shader.GetGlobalVector("Ceto_SunDir");
        Vector3 dir=sd.sqrMagnitude>.001f?new Vector3(sd.x,sd.y,sd.z).normalized:new Vector3(.55f,.65f,-.52f).normalized;
        return new LightingState{SunDir=dir,SunColor=new Color(1f,.97f,.92f,1f),AmbientColor=new Color(.82f,.86f,.92f,1f)};
    }
    readonly Vector3[] corners=new Vector3[8];
    readonly float[] cornerZ=new float[8];
    bool ProjectBox(Camera cam,Vector3 originW,Quaternion rot,Vector3 sizeW,int width,int height,out int pw,out int ph,out Projection box){
        Vector3 ax=rot*new Vector3(sizeW.x,0,0),ay=rot*new Vector3(0,sizeW.y,0),az=rot*new Vector3(0,0,sizeW.z);
        float near=cam.nearClipPlane;
        float lx=1f,hx=0f,ly=1f,hy=0f,minZ=float.PositiveInfinity,maxZ=float.NegativeInfinity;
        for(int c=0;c<8;c++){
            Vector3 p=originW;if((c&1)!=0)p+=ax;if((c&2)!=0)p+=ay;if((c&4)!=0)p+=az;
            Vector3 v=cam.WorldToViewportPoint(p);
            corners[c]=p;cornerZ[c]=v.z;
            minZ=Mathf.Min(minZ,v.z);maxZ=Mathf.Max(maxZ,v.z);
            if(v.z>=near){
                if(v.x<lx)lx=v.x;if(v.x>hx)hx=v.x;
                if(v.y<ly)ly=v.y;if(v.y>hy)hy=v.y;
            }
        }
        // The midpoint of the full signed range is the rotated box centre,
        // independent of its projected radius. Clip only the integration bounds.
        box=new Projection{Center=(minZ+maxZ)*.5f,Near=Mathf.Max(minZ,near),Far=Mathf.Min(maxZ,cam.farClipPlane)};
        if(box.Near>=box.Far){pw=0;ph=0;return false;}
        // A box crossing the eye plane can be entirely off-screen. Include
        // intersections along its 12 edges instead of charging a full screen
        // or projecting negative Z corners into unrelated groups.
        if(minZ<near){
            for(int a=0;a<8;a++)for(int bit=1;bit<=4;bit<<=1){
                if((a&bit)!=0)continue;
                int b=a|bit;
                if((cornerZ[a]<near)==(cornerZ[b]<near))continue;
                float f=(near-cornerZ[a])/(cornerZ[b]-cornerZ[a]);
                Vector3 v=cam.WorldToViewportPoint(Vector3.Lerp(corners[a],corners[b],f));
                lx=Mathf.Min(lx,v.x);hx=Mathf.Max(hx,v.x);ly=Mathf.Min(ly,v.y);hy=Mathf.Max(hy,v.y);
            }
        }
        lx=Mathf.Clamp01(lx);hx=Mathf.Clamp01(hx);ly=Mathf.Clamp01(ly);hy=Mathf.Clamp01(hy);
        box.Screen=new Vector4(lx,ly,hx,hy);
        pw=Mathf.CeilToInt((hx-lx)*width);ph=Mathf.CeilToInt((hy-ly)*height);
        return pw>0&&ph>0;
    }
    void Apply(Camera cam,int depthIdx,float now,bool main){if(!cam)return;int drawn=0,n=0;
        int width=cam.pixelWidth,height=cam.pixelHeight;if(width<1||height<1)return;
        long budget=pixelCap>0?(long)pixelCap*pixelCap:(long)width*height*3L;
        uint depthBit=1u<<depthIdx;
        foreach(var s in pool){if(s==null||!s.Active)continue;
            if(s.Draining){
                if(!cam.orthographic&&!cam.stereoEnabled&&(cam.cullingMask&(1<<s.Layer))!=0&&s.Native.Count!=0){
                    s.SubmittedMask|=depthBit;SuppressNative(s);}
                continue;
            }
            if(cam.orthographic||cam.stereoEnabled){Reject(s,Why.Projection,cam,0);continue;}
            if((cam.cullingMask&(1<<s.Layer))==0){Reject(s,Why.Layer,cam,0);continue;}
            if(s.Source&&!s.Source.activeInHierarchy){Reject(s,Why.NativeOff,cam,0);continue;}
            Anchor(s,now);Vector3 delta=cam.transform.position-s.Pos;float d2=delta.sqrMagnitude;
            if(far>0f&&d2>far*far){Reject(s,Why.TooFar,cam,0);continue;}
            if(s.Volumetric){
                VolumeArt cache=s.Volume;
                if(!cache.Ready||!(s.Water?waterShader:volShader)){Reject(s,Why.Material,cam,0);continue;}
                float sec=Mathf.Max(0f,now-s.Born);
                if(sec>=cache.StopSec||(s.Water&&sec<cache.Frames[0].Time)){Reject(s,Why.Blank,cam,0);continue;}
                int ka,kb;float blend;cache.Sample(sec,out ka,out kb,out blend);
                if(!cache.Tex[ka]||!cache.Tex[kb]){Reject(s,Why.Material,cam,0);continue;}
                var fa=cache.Frames[ka];var fb=cache.Frames[kb];
                // A completely transparent pair must never spend budget or mask native art.
                // Keep the last nonempty -> empty transition at its full authored duration.
                if(s.Muzzle&&!fa.HasSignal&&!fb.HasSignal){Reject(s,Why.Blank,cam,0);continue;}
                Vector3 uLo,uSize;
                if(s.Water){
                    uLo=Vector3.Lerp(fa.Lo,fb.Lo,blend);
                    uSize=Vector3.Lerp(fa.Size,fb.Size,blend);
                }else{
                    uLo=Vector3.Min(fa.Lo,fb.Lo);
                    uSize=Vector3.Max(fa.Lo+fa.Size,fb.Lo+fb.Size)-uLo;
                }
                float scale=.1f*s.Gain;Quaternion rot=s.Rotation;
                Vector3 originW=s.Pos+rot*(uLo*scale);
                int pw,ph;Projection box;
                if(!ProjectBox(cam,originW,rot,uSize*scale,width,height,out pw,out ph,out box)){
                    Reject(s,box.Near>=box.Far?Why.ClipDepth:Why.Frustum,cam,0);continue;
                }
                int px=Math.Max(pw,ph);
                if(px<2){Reject(s,Why.TooSmall,cam,px);continue;}
                long fill=(long)pw*ph;if(fill>budget){Reject(s,Why.TooBig,cam,px);continue;}
                if(!NativeAvailable(s)){Reject(s,Why.NativeOff,cam,px);continue;}
                int fr=(int)(sec*24f);int phase=fr<96?2:1;
                // Preserve existing water/blast admission. Gun flashes precede gun smoke.
                int rank=(s.Muzzle?(sec<.25f?2:0):phase*4)+(s.LastCam==cam&&now-s.LastSubmit<=.22f?1:0);
                candidates[n++]=new Candidate{Slot=s,Fr=fr,Ka=ka,Kb=kb,Blend=blend,Sec=sec,UnionLo=uLo,UnionSize=uSize,Pw=pw,Ph=ph,Area=fill,Depth=box.Center,Bounds=box,Rank=rank};
                continue;
            }
            if(d2<.001f){Reject(s,Why.TooFar,cam,0);continue;}
            // Only the optional legacy cards have a fixed-angle projection.
            if(delta.y< -1f||delta.y*delta.y>(s.Water?.90f:.88f)*d2){Reject(s,Why.Angle,cam,0);continue;}
            var c=s.Clip;int fr2=(int)Mathf.Max(0,(now-s.Born)*c.Rate);
            if(fr2>=c.Stop||c.Bounds[fr2].Empty){Reject(s,Why.Blank,cam,0);continue;}var b=c.Bounds[fr2];
            Vector3 vp=cam.WorldToViewportPoint(s.Pos);
            if(vp.z<=cam.nearClipPlane||vp.z>=cam.farClipPlane){Reject(s,Why.ClipDepth,cam,0);continue;}
            float w=c.Size*s.Gain;var tr=cam.transform;
            Vector3 left=tr.right*w,up=tr.up*w;
            Vector3 ll=cam.WorldToViewportPoint(s.Pos+left*(b.X0-c.U)+up*(b.Y0-c.V));
            Vector3 ur=cam.WorldToViewportPoint(s.Pos+left*(b.X1-c.U)+up*(b.Y1-c.V));
            float lx=Mathf.Clamp01(Mathf.Min(ll.x,ur.x)),hx=Mathf.Clamp01(Mathf.Max(ll.x,ur.x));
            float ly=Mathf.Clamp01(Mathf.Min(ll.y,ur.y)),hy=Mathf.Clamp01(Mathf.Max(ll.y,ur.y));
            int pw2=Mathf.CeilToInt((hx-lx)*width),ph2=Mathf.CeilToInt((hy-ly)*height),px2=Math.Max(pw2,ph2);
            if(pw2<=0||ph2<=0){Reject(s,Why.Frustum,cam,0);continue;}
            if(px2<2){Reject(s,Why.TooSmall,cam,px2);continue;}
            long fill2=(long)pw2*ph2;if(fill2>budget){Reject(s,Why.TooBig,cam,px2);continue;}
            int page=fr2/32;if(!c.Mats[page]||!c.Tex[page]){Reject(s,Why.Material,cam,px2);continue;}
            if(!NativeAvailable(s)){Reject(s,Why.NativeOff,cam,px2);continue;}
            int phase2=fr2<Math.Min(c.Stop,96)?2:1;
            int rank2=phase2*4+(s.LastCam==cam&&now-s.LastSubmit<=.22f?1:0);
            candidates[n++]=new Candidate{Slot=s,Fr=fr2,Pw=pw2,Ph=ph2,Area=fill2,Depth=vp.z,Rank=rank2};
        }
        if(n>1)Array.Sort(candidates,0,n,ByPriority.Instance);
        // Resolve admission first. Swapping two accepted centre depths must
        // not change one column's ray density just because it was drawn last.
        int admitted=0;long fillTotal=0;
        for(int i=0;i<n;i++){
            var z=candidates[i];
            if(admitted>=DrawLimit){Reject(z.Slot,Why.DrawLimit,cam,Math.Max(z.Pw,z.Ph));continue;}
            if(z.Area>budget-fillTotal){Reject(z.Slot,Why.Pixels,cam,Math.Max(z.Pw,z.Ph));continue;}
            candidates[admitted++]=z;fillTotal+=z.Area;
        }
        float pressure=fillTotal/Mathf.Min(1500000f,(float)width*height);
        float waterFactor=Mathf.Max(.48f,1f/Mathf.Sqrt(Mathf.Max(1f,pressure)));
        LightingState lit=default(LightingState);Vector4 fogVec=Vector4.zero;
        float useDepth=-1f;int drops=0;
        for(int ci=0;ci<admitted;ci++){Candidate z=candidates[ci];Slot s=z.Slot;int pw=z.Pw,ph=z.Ph,px=Math.Max(pw,ph),fr=z.Fr;
            if(s.Volumetric){
                if(useDepth<0f){
                    useDepth=VolumeDepth(cam,depthIdx,main);
                    lit=ReadLighting();
                    if(RenderSettings.fog){
                        Color fog=RenderSettings.fogColor;
                        fogVec=new Vector4(fog.r,fog.g,fog.b,RenderSettings.fogDensity);
                    }
                }
                EnsureVolCube();var material=SharedMaterial(s.Water);
                var cache=s.Volume;
                float scale=.1f*s.Gain;Quaternion rot=s.Rotation;
                Vector3 originW=s.Pos+rot*(z.UnionLo*scale);
                Vector3 sunLocal=Quaternion.Inverse(rot)*lit.SunDir;
                if(s.Params==null)s.Params=new MaterialPropertyBlock();
                var m=s.Params;m.Clear();
                m.SetTexture(Property.FieldA,cache.Tex[z.Ka]);m.SetTexture(Property.FieldB,cache.Tex[z.Kb]);
                m.SetVector(Property.UnionLo,z.UnionLo);m.SetVector(Property.UnionSize,z.UnionSize);
                float steps=cache.Steps;
                Mesh spray=null;
                if(s.Water){
                    // Reduce ray work gradually with size and fill pressure. Every LOD stays 3D.
                    float detail=Mathf.Clamp01((px-96f)/150f);
                    steps=Mathf.Min(steps,9f+px*.132f);
                    // Absolute fill matters as well as the fraction of the screen at 1440p/4K.
                    steps*=waterFactor;
                    float fade=Mathf.Clamp01((cache.StopSec-z.Sec)*1.5f);
                    m.SetVector(Property.Water,new Vector4(cache==shell?1f/.556f:1f,detail,fade,1f/cache.Dim));
                    if(px>160&&drops<DropLimit&&cache.Drops){
                        spray=cache.Drops;drops++;DropDraws++;
                        m.SetFloat(Property.DropFade,fade*Mathf.Clamp01((px-160f)/120f));
                    }
                    WaterDraws++;PeakWaterSteps=Mathf.Max(PeakWaterSteps,Mathf.CeilToInt(steps));
                }else{
                    var fa=cache.Frames[z.Ka];var fb=cache.Frames[z.Kb];
                    float style=s.Muzzle?Art.MuzzleStyle(s.Family):s.Family==4?.46f:s.Family==5?.60f:s.Family==3?1.25f:1f;
                    m.SetVector(Property.BlastStyle,new Vector4(style,s.Family==5?1:0,s.Event.Key==11||s.Event.Key==12?1:0,s.Event.Key==14?1:0));
                    // Keep the blast ray-grid density fixed across adjacent camera poses. Small changes in the projected budget must not re-grid the entire hot core.
                    m.SetVector(Property.LoA,fa.Lo);m.SetVector(Property.InvSizeA,fa.InvSize);
                    m.SetVector(Property.LoB,fb.Lo);m.SetVector(Property.InvSizeB,fb.InvSize);
                }
                m.SetVector(Property.SunLocal,sunLocal);m.SetColor(Property.SunColor,lit.SunColor);m.SetColor(Property.AmbColor,lit.AmbientColor);
                m.SetVector(Property.FogParams,fogVec);
                m.SetFloat(Property.Blend,z.Blend);m.SetFloat(Property.Sec,z.Sec);m.SetFloat(Property.MeterScale,scale);
                m.SetFloat(Property.Steps,steps);m.SetFloat(Property.UseDepth,useDepth);
                drawList[drawn]=new DrawCmd{Mesh=volCube,Drops=spray,Matrix=Matrix4x4.TRS(originW,rot,z.UnionSize*scale),Mat=material,Params=m,Depth=z.Depth,Bounds=z.Bounds,Id=s.Event.Id};
            }else{
                var c=s.Clip;var b=c.Bounds[fr];int page=fr/32;EnsureMesh(s);
                if(fr!=s.Last){
                    float w=c.Size*s.Gain,x0=(b.X0-c.U)*w,x1=(b.X1-c.U)*w,y0=(b.Y0-c.V)*w,y1=(b.Y1-c.V)*w;
                    s.Points[0]=new Vector3(x0,y0,0);s.Points[1]=new Vector3(x0,y1,0);s.Points[2]=new Vector3(x1,y1,0);s.Points[3]=new Vector3(x1,y0,0);
                    s.Mesh.vertices=s.Points;s.Mesh.RecalculateBounds();
                    Bounds mb=s.Mesh.bounds;if(mb.extents.z<.05f){mb.extents=new Vector3(mb.extents.x,mb.extents.y,.05f);s.Mesh.bounds=mb;}
                    int col=fr%8,row=fr%32/8;
                    float left=col/8f+.5f/c.W,right=(col+1)/8f-.5f/c.W,lower=(3-row)/4f+.5f/c.H,upper=(4-row)/4f-.5f/c.H;
                    float u0=Mathf.Lerp(left,right,b.X0),u1=Mathf.Lerp(left,right,b.X1),v0=Mathf.Lerp(lower,upper,b.Y0),v1=Mathf.Lerp(lower,upper,b.Y1);
                    s.Uvs[0]=new Vector2(u0,v0);s.Uvs[1]=new Vector2(u0,v1);s.Uvs[2]=new Vector2(u1,v1);s.Uvs[3]=new Vector2(u1,v0);s.Mesh.uv=s.Uvs;s.Last=fr;}
                drawList[drawn]=new DrawCmd{Mesh=s.Mesh,Matrix=Matrix4x4.TRS(s.Pos,cam.transform.rotation,Vector3.one),Mat=c.Mats[page],Depth=z.Depth,Id=s.Event.Id};
            }
            s.SubmittedMask|=depthBit;s.RenderedFrame=fr;SuppressNative(s);
            drawn++;Shown++;if(!s.ShownOnce){s.ShownOnce=true;Audit[s.Event.Key].First++;if(s.Direct)DirectRendered++;
                if(s.Event.Trace)Audit.Log(s.Event,"firstSubmit camera="+cam.name+(s.Volumetric?" [3D]":"")+" frame="+fr+" projected="+pw+"x"+ph+" rawY="+FxAudit.F(s.Raw.y)+" cardY="+FxAudit.F(s.Pos.y));}
            if(s.LastCam!=cam&&s.ShownOnce&&s.LastCam&&s.Event.Trace&&s.RenderedFrame>=24&&s.RenderedFrame<=96&&!s.CoreSeen&&s.CameraChanges++<2)Audit.Log(s.Event,"camera change to "+cam.name);
            s.LastReason=Why.None;s.LastPx=px;s.LastCam=cam;s.LastSubmit=now;
        }
        if(drawn>0){
            var cb=cmdBufs[depthIdx];
            if(cb==null){cb=new CommandBuffer();cb.name="NavalFX V12C1";cmdBufs[depthIdx]=cb;}
            cb.Clear();
            Submit(cb,drawn);
            cam.AddCommandBuffer(HookEvent,cb);cmdOwners[depthIdx]=cam;
        }
        PeakDrawn=Mathf.Max(PeakDrawn,drawn);if(fillTotal>PeakFill)PeakFill=fillTotal;Array.Clear(candidates,0,n);Array.Clear(drawList,0,drawn);}
    internal void Close(){ResetPasses();
        for(int k=0;k<cmdBufs.Length;k++)if(cmdBufs[k]!=null){cmdBufs[k].Release();cmdBufs[k]=null;}
        foreach(var s in pool)if(s!=null){if(s.Active)EndSlot(s);if(s.Mesh)FxResources.Release(s.Mesh);s.Mesh=null;s.Params=null;}
        Audit.ClearTracked();
        if(waterMaterial)FxResources.Release(waterMaterial);waterMaterial=null;
        if(blastMaterial)FxResources.Release(blastMaterial);blastMaterial=null;
        if(volCube){FxResources.Release(volCube);volCube=null;}}
}
}
