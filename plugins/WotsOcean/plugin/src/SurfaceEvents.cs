using System;
using System.Collections.Generic;
using Ceto;
using UnityEngine;
using Kind=WotsOcean.ResiduePaint.Kind;

namespace WotsOcean
{
    // Match exact Library prefabs via pool checkout or the ship-owned reference.
    // Do not key on clone names, shared textures or generic FoamFadeOverlay.Start.
    internal static class SurfaceEvents
    {
        const int SourceReserve=32;
        struct Source {
            internal FoamFadeOverlay Emitter;
            internal GameObject Root,Prefab;
            internal Texture Texture;
            internal Kind Kind;
            internal float Seed,PeakOpacity;
            internal WaveOverlay Node;
            internal Vector4[] Corners;
            internal Vector2 Direction;
            internal float Size;
            internal int Seen;
            internal bool Submitted;
        }
        static Source[] Sources=new Source[SourceReserve];
        static readonly Dictionary<WaveOverlay,int> Pending=new Dictionary<WaveOverlay,int>(SourceReserve,WakeReference<WaveOverlay>.Instance);
        static readonly Dictionary<Vector4[],int> Draws=new Dictionary<Vector4[],int>(SourceReserve,WakeReference<Vector4[]>.Instance);
        static int used,ships,air;
        static float lastTime;
        static bool bound;
        internal static int Tracked { get { return used; } }
        internal static void Bind() { Release(); bound=true; }
        internal static void Release()
        {
            bound=false;
            Array.Clear(Sources,0,used);
            Pending.Clear(); Draws.Clear(); used=ships=air=0; lastTime=float.NaN;
        }
        static Kind Identify(GameObject prefab)
        {
            var lib=Library.instance;
            if(!lib||!prefab)return Kind.None;
            var d=lib.particleEffectsDictionary;
            Kind k=prefab==lib.sinkingFoamObject?Kind.Ship:Kind.None;
            GameObject match;
            if(d!=null){
                if(d.TryGetValue("airSplashShallow",out match)&&match==prefab){
                    if(k!=Kind.None)return Kind.None; k=Kind.Shallow;
                }
                if(d.TryGetValue("airSplashSteep",out match)&&match==prefab){
                    if(k!=Kind.None)return Kind.None; k=Kind.Steep;
                }
                if(d.TryGetValue("airHitSea",out match)&&match==prefab){
                    if(k!=Kind.None)return Kind.None; k=Kind.Contact;
                }
            }
            return k;
        }
        // Invoked from the existing CreatePooled postfix. No added gameplay patches.
        internal static void Checkout(GameObject prefab,GameObject root)
        {
            if(!bound||!root||root==prefab)return;
            try {
                Kind k=Identify(prefab);
                if(k==Kind.None)return;
                // A mod may alias an unrelated key to one of these prefabs.
                // Decline ambiguous mappings at checkout, never scan per pixel/draw.
                var dictionary=Library.instance.particleEffectsDictionary;
                if(dictionary!=null){
                    foreach(var pair in dictionary){
                        if(pair.Value!=prefab)continue;
                        if(k==Kind.Ship||pair.Key!=(k==Kind.Shallow?"airSplashShallow":
                            k==Kind.Steep?"airSplashSteep":"airHitSea"))return;
                    }
                }
                var em=root.GetComponent<FoamFadeOverlay>();
                var template=prefab.GetComponent<FoamFadeOverlay>();
                if(!em||!template||!template.foamTexture||em.foamTexture!=template.foamTexture)return;
                int i=0;
                while(i<used&&Sources[i].Root!=root)i++;
                Expand.Ensure(ref Sources,checked(i+1));
                if(i==used)used++;
                Sources[i]=new Source{Emitter=em,Root=root,Prefab=prefab,Kind=k,Texture=em.foamTexture,
                    Seed=((root.GetInstanceID()*1597)&4095)/4096f};
            } catch { /* An unfamiliar pool contract stays native. */ }
        }
        // A camera/material rebind can occur long after the pool callback.
        // The game keeps the same object on this ship for the full fade.
        internal static GameObject Sinking(UnitSea ship)
        {
            if(!ship.isDestroyed)return null;
            var owner=ship.damageableSea;
            return owner&&owner.parentUnitSea==ship?owner.sinkingFoam:null;
        }
        internal static void Recover(UnitSea ship)
        {
            var root=Sinking(ship);
            if(!root||!root.activeInHierarchy||!Library.instance)return;
            for(int i=0;i<used;i++)if(Sources[i].Root==root)return;
            Checkout(Library.instance.sinkingFoamObject,root);
        }
        static bool Current(Source s)
        {
            return s.Root&&s.Root.activeInHierarchy&&s.Emitter&&s.Emitter.isActiveAndEnabled&&
                   s.Texture&&s.Emitter.foamTexture==s.Texture&&s.Emitter.textureFoam&&Identify(s.Prefab)==s.Kind;
        }
        internal static void Tick(Ocean ocean)
        {
            if(!bound)return;
            float now=ocean.OceanTime.Now;
            if(float.IsNaN(now)||float.IsInfinity(now)||now<lastTime){Bind();return;}
            lastTime=now;
            for(int i=used-1;i>=0;i--){
                if(Current(Sources[i]))continue;
                Sources[i]=Sources[--used]; Sources[used]=default(Source);
            }
        }
        internal static void BeginCollect()
        {
            Draws.Clear(); Pending.Clear(); ships=air=0;
            for(int i=0;i<used;i++){
                var s=Sources[i]; s.Seen=0;s.Submitted=false;
                if(!Current(s))continue;
                // Only accept the original single-node fade layout. An added
                // mask or an extra/unrelated node is grounds to leave it alone.
                var nodes=s.Emitter.Overlays as IList<WaveOverlay>;
                if(nodes==null||nodes.Count!=1||!(nodes[0] is FoamOverlay))continue;
                var n=nodes[0];
                if(n.Hide||n.Kill||n.Corners==null||n.Corners.Length!=4)continue;
                if(!ReferenceEquals(s.Node,n)){
                    var dir=s.Emitter.transform.forward;
                    s.Direction=new Vector2(dir.x,dir.z);
                    s.Size=s.Emitter.size; // set by the host *after* checkout
                    s.Node=n;s.PeakOpacity=0;
                }
                s.Corners=n.Corners;
                Sources[i]=s;
                if(Pending.ContainsKey(n))Pending[n]=-1;else Pending.Add(n,i);
            }
        }
        internal static void Register(WaveOverlay n,bool shipWake)
        {
            int i;
            if(Pending.Count==0||n==null||!Pending.TryGetValue(n,out i)||i<0)return;
            var s=Sources[i];
            s.Seen+=shipWake?2:1;
            Sources[i]=s;
            if(s.Seen==1&&!Draws.ContainsKey(s.Corners))Draws.Add(s.Corners,i);
            else Draws[s.Corners]=-1;
        }
        internal static void EndCollect()
        {
            Pending.Clear();Draws.Clear();
        }
        internal static bool Replace(Material top,Vector4[] corners,Vector2 scale,Vector2 offset)
        {
            int i;
            if(Draws.Count==0||!Draws.TryGetValue(corners,out i)||i<0||i>=used)return false;
            try {
                var s=Sources[i];
                var n=s.Node;
                if(s.Seen!=1||!Current(s)||n==null||n.Hide||n.Kill||!ReferenceEquals(n.Corners,corners))return false;
                var list=s.Emitter.Overlays as IList<WaveOverlay>;
                var tex=n.FoamTex;
                var ocean=Ocean.Instance;
                if(list==null||list.Count!=1||!ReferenceEquals(list[0],n)||!ocean||!ocean.Grid||
                   ocean.Grid.oceanTopSideMat!=top||tex==null||!tex.IsDrawable||tex.tex!=s.Texture||
                   tex.mask||!tex.textureFoam||!tex.scaleUV.Equals(scale)||!tex.offsetUV.Equals(offset)||
                   !scale.Equals(new Vector2(1,1))||!offset.Equals(Vector2.zero))return false;
                bool ship=s.Kind==Kind.Ship;
                var batch=ship?ResiduePaint.Ships:ResiduePaint.Impacts;
                int index=ship?ships:WaterImpact.ActiveCount+air;
                if(top.GetFloat(batch.Count)!=index||(!ship&&top.GetVector("Wots_BlastParams").z<.5f))return false;
                if(s.Submitted)return true;
                var p=n.Position+ocean.PositionOffset;
                s.PeakOpacity=Mathf.Max(s.Emitter.alpha,Mathf.Max(s.PeakOpacity,tex.alpha));
                if(!ResiduePaint.Pack(index,s.Kind,p.x,p.z,s.Direction,s.Seed,s.Size,n.Age,n.Duration,tex.alpha,s.PeakOpacity))return false;
                try{batch.Publish(top,index+1);}catch{WakeRenderer.ReportBufferFailure();return false;}
                if(ship)ships++;else air++;
                s.Submitted=true;Sources[i]=s;
                return true;
            } catch { return false; }
        }
    }
}
