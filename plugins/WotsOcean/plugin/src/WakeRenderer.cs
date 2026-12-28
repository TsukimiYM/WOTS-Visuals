using System;
using System.Collections.Generic;
using System.Reflection;
using Ceto;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace WotsOcean
{
    internal static class WakeRenderer
    {
        const string Map="Wots_WakeMap", Control="Wots_WakeControl", Projector="Wots_WakeVP";
        static readonly FieldInfo NativeNodes=typeof(OverlayManager).GetField("m_waveOverlays",BindingFlags.Instance|BindingFlags.NonPublic);
        static readonly List<View> Views=new List<View>(6);
        static readonly Stack<View> FreeViews=new Stack<View>(6);
        static readonly Stack<OverlayCall> FreeCalls=new Stack<OverlayCall>(4);
        static readonly Target[] Targets={new Target(),new Target()};
        static readonly Dictionary<OverlayFoamTexture,WaveOverlay> Owners=new Dictionary<OverlayFoamTexture,WaveOverlay>(WakeReference<OverlayFoamTexture>.Instance);
        static readonly Dictionary<WaveOverlay,ShipNode> Ships=new Dictionary<WaveOverlay,ShipNode>(WakeReference<WaveOverlay>.Instance);
        static readonly HashSet<WaveOverlay> Registered=new HashSet<WaveOverlay>(WakeReference<WaveOverlay>.Instance);
        static readonly HashSet<UnitSea> Excluded=new HashSet<UnitSea>(WakeReference<UnitSea>.Instance);
        static readonly HashSet<Vector4[]> MutedThisFrame=new HashSet<Vector4[]>(WakeReference<Vector4[]>.Instance);
        static OverlayCall currentCall;
        static EngagementData battle;
        static Material top,field;
        static Shader surfaceShader;
        static NativeWakeNodes nodes;
        static CommandBuffer raster;
        static Texture2D proofPixels;
        static Mesh proofQuad;static MaterialPropertyBlock proofProps;
        static float cold,core,bubbles;
        static bool installed;
        static int renderFrame=-1,viewSerial,epoch;
        static string fault;
        static Metrics metrics;

        sealed class Target
        {
            public RenderTexture Texture;
            public Camera Camera;
            public bool Leased,Proven;
            public int NextProbe,ProbeIndex;
            public bool Missed;
        }
        sealed class ProjectionField
        {
            public Target Target;
            public readonly Dictionary<Vector4[],NativeWakeNodes.Stamp> Coverage=new Dictionary<Vector4[],NativeWakeNodes.Stamp>(WakeReference<Vector4[]>.Instance);
            public void Clear()
            {
                if(Target!=null)Target.Leased=false;
                Target=null; Coverage.Clear();
            }
        }
        sealed class View
        {
            public Camera Camera;
            public Material Material;
            public Texture PreviousMap;
            public Vector4 PreviousControl;
            public Vector2 PreviousEvents;
            public int Serial,Used;
            public readonly ProjectionField[] Fields={new ProjectionField()};
            public void Clear()
            {
                for(int i=0;i<Fields.Length;i++) Fields[i].Clear();
                Camera=null; Material=null; PreviousMap=null; Used=0;
            }
        }
        internal sealed class OverlayCall
        {
            internal OverlayCall Parent;
            internal readonly Dictionary<Vector4[],NativeWakeNodes.Stamp> Silent=new Dictionary<Vector4[],NativeWakeNodes.Stamp>(WakeReference<Vector4[]>.Instance);
            internal readonly HashSet<Vector4[]> ImpactSilent=new HashSet<Vector4[]>(WakeReference<Vector4[]>.Instance);
            internal Dictionary<Vector4[],NativeWakeNodes.Stamp> Coverage;
            internal OverlayManager Manager;
            internal Camera Camera;
            internal RenderTexture Foam,Presented;
            internal Material Material;
            internal Texture PreviousMap;
            internal Vector4 PreviousControl;
            internal Vector2 PreviousEvents;
            internal int Epoch,ViewSerial,Generation;
            internal bool Applied,RestoreMap,IsMain,Recheck;
        }
        static int rosterGeneration;
        internal struct ShipNode
        {
            internal WaveOverlay Node;
            internal UnitSea Ship;
            internal AddWaveOverlayBase Emitter;
            internal FoamPart Part;
        }
        internal enum FoamPart { Bow, Stern, Hull }
        struct Metrics
        {
            public int Hits,MainHits,Depth,Stations,Vertices,Batches,Width,Height,Suppressed;
            public bool Enabled;
            public string Reason;
        }

        internal static string Diagnostic(string gate)
        {
            var d=renderFrame==Time.frameCount?metrics:new Metrics();
            return string.Format("Wake Gate:{0} stack {1}/{2} O:{3}/{4} ships {6} N/V/B:{7}/{8}/{9} RT:{10}×{11} x:{12} adj {13} | {5}",
                gate,Views.Count,d.Depth,d.MainHits,d.Hits,d.Reason??"no callback",
                nodes==null?0:nodes.Count,d.Stations,d.Vertices,d.Batches,d.Width,d.Height,d.Enabled?1:0,d.Suppressed);
        }
        static void Frame()
        {
            if(renderFrame==Time.frameCount)return;
            ClearViews();
            metrics=new Metrics(); renderFrame=Time.frameCount;
            MutedThisFrame.Clear();
            SafeResetMap();
        }

        static bool SurfaceIntact()
        {
            return top && surfaceShader && top.shader==surfaceShader;
        }
        static Vector2 Counts()
        {
            return new Vector2(top.GetFloat(ResiduePaint.Ships.Count),top.GetFloat(ResiduePaint.Impacts.Count));
        }
        static void SetCounts(Vector2 v)
        {
            top.SetFloat(ResiduePaint.Ships.Count,v.x);
            top.SetFloat(ResiduePaint.Impacts.Count,v.y);
        }
        static void ResetMap()
        {
            if(!SurfaceIntact())return;
            top.SetVector(Control,new Vector4(0f,cold,core,bubbles));
            SetCounts(new Vector2(0,WaterImpact.ActiveCount));
            top.SetTexture(Map,null);
        }
        static void SafeResetMap() { try { ResetMap(); } catch { MarkFault("material reset"); } }
        static void MarkFault(string reason)
        {
            if(fault==null) fault=reason;
            metrics.Reason=reason; metrics.Enabled=false;
        }
        internal static string TakeFault()
        {
            // Never unpatch Harmony while an original/finalizer is still on its stack.
            if(currentCall!=null)return null;
            var result=fault; fault=null;
            return result;
        }
        internal static void ReportBufferFailure(){Fail("surface event buffer upload failed");}
        static void Fail(string reason)
        {
            MarkFault(reason);
            SafeResetMap();
        }

        static void Size(Camera camera,out int w,out int h)
        {
            int cap=Math.Max(1,Math.Min(4096,SystemInfo.maxTextureSize));
            w=Mathf.Clamp(camera.pixelWidth,1,cap); h=Mathf.Clamp(camera.pixelHeight,1,cap);
        }
        static RenderTexture Allocate(int w,int h)
        {
            RenderTexture rt=null;
            try
            {
                rt=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                rt.hideFlags=HideFlags.HideAndDontSave;
                rt.filterMode=FilterMode.Bilinear;
                rt.wrapMode=TextureWrapMode.Clamp;
                rt.useMipMap=false;
                rt.antiAliasing=1;
                if(rt.Create())return rt;
            }
            catch { }
            Drop(ref rt);
            return null;
        }
        static void Drop(ref RenderTexture rt)
        {
            var use=rt; rt=null;
            if(!use)return;
            try { use.Release(); } catch { }
            try { UnityEngine.Object.Destroy(use); } catch { }
        }
        internal static bool Probe(Shader shader,Texture2D curl,Camera camera)
        {
            if(NativeNodes==null || !shader || !curl || !camera)return false;
            Material test=null;
            RenderTexture rt=null;
            bool srgb=GL.sRGBWrite, passed=false;
            var before=RenderTexture.active;
            try
            {
                int w,h; Size(camera,out w,out h);
                rt=Allocate(w,h);
                if(!rt)return false;
                test=new Material(shader);
                if(!test.HasProperty("Wots_NodeTex") || !test.HasProperty("Wots_NodeMask") ||
                   !test.HasProperty("Wots_WakeCurl"))return false;
                test.SetTexture("Wots_WakeCurl",curl);

                Graphics.SetRenderTarget(rt);
                GL.sRGBWrite=false;
                if(!test.SetPass(0))return false;
                // Carry the full-sized allocation through first Bind; runtime
                // resize/loss is still checked and can quietly detach the plugin.
                Drop(ref Targets[0].Texture);
                Targets[0].Texture=rt; rt=null;
                Targets[0].Proven=false;
                passed=true;
            }
            catch { }
            finally
            {
                try { if(RenderTexture.active!=before)RenderTexture.active=before; } catch { passed=false; }
                try { GL.sRGBWrite=srgb; } catch { passed=false; }
                Drop(ref rt);
                try { if(test) UnityEngine.Object.Destroy(test); } catch { passed=false; }
            }
            return passed;
        }

        internal static void Install(Harmony harmony)
        {
            if(installed)return;
            var overlay=AccessTools.Method(typeof(OverlayManager),"RenderWaveOverlays",new[]{typeof(Camera),typeof(WaveOverlayData)});
            var born=AccessTools.Method(typeof(UnitSea),"InitialiseUnit",new[]{typeof(UnitType)});
            var dispatch=AccessTools.Method(typeof(Ocean),"RenderWaveOverlays",new[]{typeof(GameObject)});
            var blit=AccessTools.Method(typeof(OverlayManager),"Blit",new[]{typeof(Vector4[]),typeof(Vector2),typeof(Vector2),typeof(RenderTexture),typeof(Material),typeof(int)});
            if(overlay==null || born==null || dispatch==null || blit==null)throw new MissingMethodException("Wake hooks");
            harmony.Patch(overlay,prefix:new HarmonyMethod(typeof(WakeRenderer),nameof(BeforeOverlay)),
                finalizer:new HarmonyMethod(typeof(WakeRenderer),nameof(AfterOverlay)));
            harmony.Patch(blit,prefix:new HarmonyMethod(typeof(WakeRenderer),nameof(BeforeBlit)));
            harmony.Patch(born,postfix:new HarmonyMethod(typeof(WakeRenderer),nameof(AfterShipInitialised)));
            harmony.Patch(dispatch,prefix:new HarmonyMethod(typeof(WakeRenderer),nameof(BeforeDispatch)));
            installed=true;
            Camera.onPreCull+=Begin;
            Camera.onPostRender+=End;
        }
        internal static void Uninstall()
        {
            if(installed)
            {
                installed=false;
                try { Camera.onPreCull-=Begin; } catch { }
                try { Camera.onPostRender-=End; } catch { }
            }
            Release();
            fault=null;
        }
        static void AfterShipInitialised(UnitSea __instance)
        {
            try { ++rosterGeneration; SafeResetMap(); } catch { Fail("unit generation"); }
        }
        internal static void Bind(EngagementData next,Material material,Shader shader,Texture2D curl,float tint,float whiteCore,float bubbleGain)
        {
            cold=tint; core=whiteCore; bubbles=bubbleGain;
            if(ReferenceEquals(next,battle) && ReferenceEquals(material,top))return;
            if(battle!=null || top || field || nodes!=null) Release();
            if(next==null || !material || !shader || !curl) { Fail("wake material unavailable"); return; }
            try
            {
                battle=next; top=material; surfaceShader=material.shader;
                field=new Material(shader) { hideFlags=HideFlags.HideAndDontSave };
                field.SetTexture("Wots_WakeCurl",curl);
                nodes=new NativeWakeNodes();
                SurfaceEvents.Bind();
                raster=new CommandBuffer { name="WOTS private wake field" };
                ResetMap();
            }
            catch { Fail("wake material setup"); }
        }
        static View Last { get { return Views.Count==0?null:Views[Views.Count-1]; } }
        static int CurrentViewSerial { get { var v=Last; return v==null?0:v.Serial; } }
        static void Begin(Camera camera)
        {
            try
            {
                if(!SurfaceIntact() || fault!=null || !camera)return;
                Frame(); Push(camera);
            }
            catch { Fail("camera begin"); }
        }
        static View Push(Camera camera)
        {
            var v=FreeViews.Count>0?FreeViews.Pop():new View();
            v.Camera=camera; v.Material=top; v.Serial=++viewSerial;
            v.PreviousMap=top.GetTexture(Map);
            v.PreviousControl=top.GetVector(Control);
            v.PreviousEvents=Counts();
            Views.Add(v); ResetMap();
            return v;
        }
        static int FindView(Camera camera)
        {
            for(int i=Views.Count-1;i>=0;i--) if(ReferenceEquals(Views[i].Camera,camera)) return i;
            return -1;
        }
        static void Pop()
        {
            var v=Last; if(v==null)return;
            Views.RemoveAt(Views.Count-1);
            try
            {
                if(Views.Count==0 || fault!=null) ResetMap();
                else if(SurfaceIntact() && ReferenceEquals(v.Material,top))
                {
                    top.SetTexture(Map,v.PreviousMap); top.SetVector(Control,v.PreviousControl);
                    SetCounts(v.PreviousEvents);
                }
            }
            finally { v.Clear(); FreeViews.Push(v); }
        }
        static void ClearViews()
        {
            while(Views.Count>0)
            {
                var v=Last; Views.RemoveAt(Views.Count-1);
                v.Clear(); FreeViews.Push(v);
            }
        }
        static void End(Camera camera)
        {
            try
            {
                int i=FindView(camera);
                if(i<0)return;
                // A missing child post-render cannot strand the parent and its RT.
                while(Views.Count>i) Pop();
            }
            catch { ClearViews(); Fail("camera end"); }
        }
        static View MainView(Camera camera)
        {
            if(Camera.current && Camera.current!=camera)return null;
            var v=Last;
            if(v!=null && ReferenceEquals(v.Camera,camera))return v;
            // Ceto's synchronous dispatcher supplies Camera.current. Recover a
            // confirmed current main camera even if a manual render omitted its
            // pre-cull signal, or left an orphan child scope.
            if(Camera.current!=camera)return null;
            int i=FindView(camera);
            if(i<0)return Push(camera);
            while(Views.Count>i+1) Pop();
            return Last;
        }
        static void BeforeDispatch(Ocean __instance)
        {
            try
            {
                if(!SurfaceIntact() || fault!=null)return;
                var cam=Camera.current;
                var rig=ThirdPersonCamera.instance;
                if(!cam || !rig || cam!=rig.thisCamera || __instance!=Ocean.Instance)return;
                Frame();
                if(MainView(cam)==null)return;
                var d=__instance.FindCameraData(cam);
                if(d!=null && d.settings && d.settings.disableAllOverlays)
                {
                    ResetMap();
                    metrics.Reason="Ceto overlays disabled"; metrics.Enabled=false;
                }
                else if(metrics.MainHits==0 && metrics.Reason==null)metrics.Reason="waiting for Ceto manager";
            }
            catch { Fail("Ceto dispatch"); }
        }

        internal static void Release()
        {
            ++epoch;
            SurfaceEvents.Release();
            for(var scope=currentCall;scope!=null;scope=scope.Parent) Restore(scope,true);
            SafeResetMap();
            // A third-party shader can still expose the old property names.
            // Only disconnect an exact reference to our own doomed RT.
            DetachTransferredField();
            ClearViews();
            Owners.Clear(); Registered.Clear(); Ships.Clear(); Excluded.Clear(); MutedThisFrame.Clear();
            var buffer=nodes; nodes=null;
            var commands=raster; raster=null;
            var material=field; field=null;
            var sample=proofPixels; proofPixels=null;
            var quad=proofQuad;proofQuad=null;proofProps=null;
            battle=null; top=null; surfaceShader=null;
            try { if(buffer!=null) buffer.Dispose(); } catch { }
            try { if(commands!=null) commands.Release(); } catch { }
            try { if(material) UnityEngine.Object.Destroy(material); } catch { }
            try { if(sample) UnityEngine.Object.Destroy(sample); } catch { }
            try { if(quad) UnityEngine.Object.Destroy(quad); } catch { }
            foreach(var target in Targets)
            {
                Drop(ref target.Texture);
                target.Camera=null; target.Leased=target.Proven=false;
                target.NextProbe=target.ProbeIndex=0;
            }
            renderFrame=-1; metrics=new Metrics();
        }
        static void DetachTransferredField()
        {
            try
            {
                if(SurfaceIntact() || !top || !top.HasProperty(Map))return;
                var map=top.GetTexture(Map);
                if(!map)return;
                foreach(var slot in Targets)
                    if(ReferenceEquals(map,slot.Texture))
                    {
                        if(top.HasProperty(Control))
                        {
                            var c=top.GetVector(Control); top.SetVector(Control,new Vector4(0f,c.y,c.z,c.w));
                        }
                        top.SetTexture(Map,null);
                        return;
                    }
            }
            catch { }
        }

        static void RememberNode(WaveOverlay node,AddWaveOverlayBase emitter,UnitSea sea,FoamPart part)
        {
            if(node==null || node.FoamTex==null)return;
            ShipNode first;
            if(Ships.TryGetValue(node,out first))
            {
                if(!ReferenceEquals(first.Ship,sea) || !ReferenceEquals(first.Emitter,emitter) || first.Part!=part)
                {
                    Excluded.Add(first.Ship); Excluded.Add(sea);
                }
                return;
            }
            WaveOverlay prior;
            if(Owners.TryGetValue(node.FoamTex,out prior) && !ReferenceEquals(prior,node)){
                Excluded.Add(Ships[prior].Ship); Excluded.Add(sea);
            } else Owners[node.FoamTex]=node;
            Ships.Add(node,new ShipNode { Node=node,Emitter=emitter,Ship=sea,Part=part });
        }
        static void RememberSource(AddWaveOverlayBase source,UnitSea sea,FoamPart part)
        {
            if(!source)return;
            var nodes=source.Overlays;
            if(nodes==null)return;
            var list=nodes as IList<WaveOverlay>;
            if(list!=null) { for(int i=0;i<list.Count;i++) RememberNode(list[i],source,sea,part); }
            else foreach(var node in nodes) RememberNode(node,source,sea,part);
        }
        static bool Collect(OverlayManager manager,EngagementManager engagement)
        {
            Owners.Clear(); Registered.Clear(); Ships.Clear(); Excluded.Clear();
            var native=NativeNodes.GetValue(manager) as LinkedList<WaveOverlay>;
            if(native==null || engagement.allSeaUnits==null)return false;
            var units=engagement.allSeaUnits;
            for(int i=0;i<units.Count;i++)
            {
                var unit=units[i];
                if(!unit)continue;
                var sea=(unit as UnitSea) ?? unit.unitSea;
                if(!sea)continue;
                // Only discover emitters through confirmed ship-owned references.
                SurfaceEvents.Recover(sea);
                RememberSource(sea.overlay,sea,FoamPart.Hull);
                var trails=sea.foamTrails;
                if(trails==null)continue;
                if(trails.Length>0)RememberSource(trails[0],sea,FoamPart.Bow);
                if(trails.Length>1)RememberSource(trails[1],sea,FoamPart.Stern);
            }
            // Membership only. Never open, classify, or read any field of a
            // foreign entry. Sharing a texture with a foreign emitter is safe:
            // the Blit gate below keys on exact, privately-allocated corner arrays,
            // never on textures, and never mutates a node or shared material.
            SurfaceEvents.BeginCollect();
            foreach(var entry in native){
                bool wake=entry!=null && Ships.ContainsKey(entry);
                SurfaceEvents.Register(entry,wake);
                if(wake && !Registered.Add(entry))Excluded.Add(Ships[entry].Ship);
            }
            return true;
        }

        static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
        static bool ProjectionValid(Matrix4x4 m)
        {
            if(m.Equals(default(Matrix4x4)))return false;
            for(int i=0;i<16;i++)if(!Finite(m[i]))return false;
            return true;
        }
        static Target Lease(Camera camera,int w,int h)
        {
            foreach(var t in Targets)
            {
                if(t.Leased)continue;
                if(t.Camera!=camera)
                {
                    t.Camera=camera; t.Proven=t.Missed=false; t.NextProbe=t.ProbeIndex=0;
                }
                if(!t.Texture || !t.Texture.IsCreated() || t.Texture.width!=w || t.Texture.height!=h)
                {
                    Drop(ref t.Texture); t.Proven=t.Missed=false; t.NextProbe=0;
                    t.Texture=Allocate(w,h);
                    if(!t.Texture){ Fail("RT creation failed"); return null; }
                }
                t.Leased=true;
                return t;
            }
            return null;
        }
        static bool Rasterize(Target target,Matrix4x4 vp)
        {
            var rt=target.Texture;
            var before=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            try
            {
                GL.sRGBWrite=false;
                field.SetMatrix(Projector,vp);
                if(!field.SetPass(0)) { Fail("WakeField.SetPass failed"); return false; }
                raster.Clear();
                raster.SetRenderTarget(rt);
                raster.SetViewport(new Rect(0,0,rt.width,rt.height));
                raster.ClearRenderTarget(false,true,Color.clear);
                // Unity 5.6 immediate command buffer renders now, with an explicit
                // full target viewport. No inherited game-camera depth/viewport.
                for(int i=0;i<nodes.BatchCount;i++){
                    var draw=nodes.Batch(i); raster.DrawMesh(draw.Mesh,Matrix4x4.identity,field,0,0,draw.Props);
                }
                Graphics.ExecuteCommandBuffer(raster);
                return true;
            }
            catch { Fail("wake raster failed"); return false; }
            finally
            {
                try { raster.Clear(); } catch { MarkFault("render command cleanup"); }
                try { if(RenderTexture.active!=before) RenderTexture.active=before; } catch { MarkFault("RT restore"); }
                try { GL.sRGBWrite=srgb; } catch { MarkFault("sRGB restore"); }
            }
        }
        // Content probes may miss low-alpha or spatially sparse foam. Validate
        // the same target, same WakeField pass with known coverage, then restore
        // the actual full draw before exposing the map. Never leave the test quad visible.
        static bool ProbeKnown(Target target,Matrix4x4 vp)
        {
            if(!proofQuad){
                proofQuad=new Mesh{name="WOTS wake target proof",hideFlags=HideFlags.HideAndDontSave};
                proofQuad.SetVertices(new List<Vector3>{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,1,0),new Vector3(0,1,0)});
                var uv=new List<Vector2>{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
                proofQuad.SetUVs(0,uv);proofQuad.SetUVs(1,uv);
                var data=new List<Vector4>{new Vector4(0,2,1,0),new Vector4(0,2,1,0),new Vector4(0,2,1,0),new Vector4(0,2,1,0)};
                proofQuad.SetUVs(2,data);proofQuad.SetUVs(3,new List<Vector4>{Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero});
                proofQuad.SetTriangles(new List<int>{0,1,2,0,2,3},0);
                proofProps=new MaterialPropertyBlock();proofProps.SetTexture("Wots_NodeTex",Texture2D.whiteTexture);
                proofProps.SetTexture("Wots_NodeMask",Texture2D.whiteTexture);
            }
            var rt=target.Texture;
            field.SetMatrix(Projector,Matrix4x4.identity);
            if(!field.SetPass(0)){Fail("wake target proof pass failed");return false;}
            GL.sRGBWrite=false;
            raster.Clear();raster.SetRenderTarget(rt);raster.SetViewport(new Rect(0,0,rt.width,rt.height));
            raster.ClearRenderTarget(false,true,Color.clear);
            raster.DrawMesh(proofQuad,Matrix4x4.identity,field,0,0,proofProps);
            Graphics.ExecuteCommandBuffer(raster);
            if(!proofPixels)proofPixels=new Texture2D(16,16,TextureFormat.RGBAHalf,false,true){hideFlags=HideFlags.HideAndDontSave};
            Graphics.SetRenderTarget(rt);
            proofPixels.ReadPixels(new Rect(rt.width/2-8,rt.height/2-8,16,16),0,0,false);
            bool valid=false;
            foreach(var c in proofPixels.GetPixels()){
                if(!Finite(c.r)||!Finite(c.g)||!Finite(c.b)||!Finite(c.a)||c.r<0||c.g<0||c.b<0||c.a<0){Fail("invalid known-target depth");return false;}
                if(c.r>.08f&&c.g>.08f)valid=true;
            }
            // Always re-render the actual geometry, even if validation failed.
            return Rasterize(target,vp)&&valid;
        }
        static bool ProveSignal(Target target,Matrix4x4 vp,Camera camera)
        {
            int now=Time.frameCount;
            // The current VP and quads are rasterized every draw. Cache only
            // the health of this camera/RT, independently of camera movement.
            if(fault!=null)return false;
            if(now<target.NextProbe)return target.Proven;
            var candidates=nodes.Probes;
            var rt=target.Texture;
            if(rt.width<16 || rt.height<16)return false;
            var before=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            int samples=0;
            try
            {
                int first=target.ProbeIndex;
                for(int i=0;i<candidates.Count && samples<3;i++)
                {
                    int index=(first+i)%candidates.Count;
                    Vector3 p=candidates[index];
                    var h=vp*new Vector4(p.x,p.y,p.z,1f);
                    if(!Finite(h.w) || h.w<=1e-5f)continue;
                    float u=h.x/h.w,v=h.y/h.w;
                    if(!Finite(u) || !Finite(v) || u<0 || u>1 || v<0 || v>1)continue;
                    if(!proofPixels)proofPixels=new Texture2D(16,16,TextureFormat.RGBAHalf,false,true) { hideFlags=HideFlags.HideAndDontSave };
                    int x=Mathf.Clamp((int)(u*rt.width)-8,0,rt.width-16);
                    // ReadPixels takes bottom-origin coordinates; the pinned
                    // shader writes its projector field with top-origin UV.
                    int y=Mathf.Clamp((int)((1f-v)*rt.height)-8,0,rt.height-16);
                    if(RenderTexture.active!=rt)RenderTexture.active=rt;
                    proofPixels.ReadPixels(new Rect(x,y,16,16),0,0,false);
                    ++samples;
                    target.ProbeIndex=index+1;
                    bool signal=false;
                    foreach(var c in proofPixels.GetPixels()) {
                        if(!Finite(c.r)||!Finite(c.g)||!Finite(c.b)||!Finite(c.a)||c.r<0||c.g<0||c.b<0||c.a<0){
                            Fail("invalid private optical depth");return false;
                        }
                        // A is slick, B ridge. Neither alone proves a visible replacement.
                        if(c.r>.00001f || c.g>.00001f)signal=true;
                    }
                    if(signal)
                    {
                        target.Proven=true; target.Missed=false; target.NextProbe=now+120;
                        return true;
                    }
                }
                // Off-screen probes give no evidence. A hollow bow texture
                // can miss all three taps once. Rotate taps before revoking.
                if(!target.Proven||target.Missed){
                    target.Proven=ProbeKnown(target,vp);
                    target.Missed=!target.Proven;
                    target.NextProbe=now+(target.Proven?120:30);
                    return target.Proven;
                }
                if(samples>0)target.Missed=true;
                target.NextProbe=now+8;
                return true;
            }
            catch { Fail("private field readback failed"); return false; }
            finally
            {
                try
                {
                    if(RenderTexture.active!=before)
                    {
                        RenderTexture.active=before;
                        // SetRenderTarget defaults to a full viewport. Restore a
                        // split/subrect camera when its own target was active.
                        if(Camera.current==camera && camera.targetTexture==before)GL.Viewport(camera.pixelRect);
                    }
                }
                catch { MarkFault("proof RT restore"); }
                try { GL.sRGBWrite=srgb; } catch { MarkFault("proof sRGB restore"); }
            }
        }

        static void BeforeOverlay(OverlayManager __instance,Camera __0,WaveOverlayData __1,out OverlayCall __state)
        {
            __state=null;
            try
            {
                var parent=currentCall;
                if(parent==null)
                {
                    if(!SurfaceIntact() || !__0 || nodes==null)return;
                    Frame();
                }
                ++metrics.Hits;
                var rig=ThirdPersonCamera.instance;
                bool main=rig && __0==rig.thisCamera;
                if(!main && parent==null)
                {
                    var last=Last;
                    if(last!=null && last.Camera!=__0 && Camera.current==__0)Push(__0);
                    return;
                }
                var call=FreeCalls.Count==0?new OverlayCall():FreeCalls.Pop();
                __state=call; currentCall=call; call.Parent=parent; call.Epoch=epoch; call.IsMain=main; call.Generation=rosterGeneration;
                if(parent!=null)
                {
                    // An inner Ceto invocation always draws native foam. Restore
                    // the parent's node values and disable its texture until this call leaves.
                    Restore(parent,false);
                    if(SurfaceIntact())
                    {
                        call.Material=top; call.ViewSerial=CurrentViewSerial; call.RestoreMap=true;
                        call.PreviousMap=top.GetTexture(Map); call.PreviousControl=top.GetVector(Control);
                        call.PreviousEvents=Counts();
                        ResetMap();
                    }
                    return;
                }
                ++metrics.MainHits;
                metrics.Enabled=false;
                metrics.Stations=metrics.Vertices=metrics.Batches=metrics.Width=metrics.Height=0;
                var view=MainView(__0);
                if(view==null) { metrics.Reason="not current main view"; return; }
                metrics.Depth=Views.Count;
                ResetMap();
                if(fault!=null) { metrics.Reason=fault; return; }
                var engagement=EngagementManager.instance;
                var ocean=Ocean.Instance;
                var layer=EnvironmentSwitch.instance;
                if(!engagement || !ocean || !ocean.Grid || ocean.Grid.oceanTopSideMat!=top ||
                    !ReferenceEquals(engagement.engagementData,battle) || ocean.OverlayManager!=__instance)
                { metrics.Reason="battle/material"; return; }
                if((layer && layer.isUnderwater) || __0.transform.position.y<ocean.level)
                { metrics.Reason="underwater"; return; }
                if(__1==null || !__1.foam){metrics.Reason="no native foam target"; return;}
                var data=ocean.FindCameraData(__0);
                if(data==null || data.overlay!=__1 || data.projection==null || !data.projection.IsViewUpdated(__0))
                { metrics.Reason="projection not ready"; return; }
                if(data.settings && data.settings.disableAllOverlays){metrics.Reason="overlays disabled"; return;}
                var vp=data.projection.projectorVP;
                if(!ProjectionValid(vp)){metrics.Reason="invalid projector VP"; return;}
                if(!Collect(__instance,engagement)){metrics.Reason="native ownership unavailable"; return;}

                // Rebuild from precisely the current native list on EVERY valid
                // invocation, even with a matching camera, VP and fixed time.
                // Nothing here owns, clears, or reconstructs Ceto's history.
                int w,h; Size(__0,out w,out h);
                var slot=view.Fields[0];
                if(slot.Target!=null && (!slot.Target.Texture || !slot.Target.Texture.IsCreated())){
                    Fail("RT lost");return;
                }
                slot.Coverage.Clear(); call.Silent.Clear(); call.ImpactSilent.Clear();
                if(WaterImpact.SuppressNativeSplashOverlays)
                    WaterImpact.CollectMutedImpactCorners(call.ImpactSilent,Registered);
                nodes.Begin(__0,engagement.allSeaUnits);
                foreach(var pair in Ships){
                    var source=pair.Value;
                    if(Excluded.Contains(source.Ship)||!Registered.Contains(pair.Key)||!OwnsEmitter(source))continue;
                    NativeWakeNodes.Stamp st;
                    if(nodes.Add(source,out st)){
                        if(st.Silent)call.Silent.Add(st.Corners,st);
                        else slot.Coverage.Add(st.Corners,st);
                    }
                }
                call.Manager=__instance;call.Camera=__0;call.Foam=__1.foam;call.Material=top;call.ViewSerial=view.Serial;
                nodes.Finish();
                metrics.Stations=nodes.NodeCount; metrics.Vertices=nodes.VertexCount; metrics.Batches=nodes.BatchCount;
                if(nodes.BatchCount==0){metrics.Reason="no visible ship decals";call.Applied=true;return;}
                if(slot.Target!=null && (slot.Target.Texture.width!=w||slot.Target.Texture.height!=h)){
                    slot.Target.Leased=false;slot.Target=null;
                }
                var target=slot.Target??Lease(__0,w,h);
                if(target==null){if(fault==null)metrics.Reason="nested target budget; native";return;}
                slot.Target=target;view.Used=1;
                metrics.Width=target.Texture.width;metrics.Height=target.Texture.height;
                if(!Rasterize(target,vp)||fault!=null)return;
                if(!ProveSignal(target,vp,__0)||fault!=null){
                    if(fault==null){metrics.Reason="private signal not proven; native";call.Applied=true;}
                    return;
                }
                top.SetTexture(Map,target.Texture);
                top.SetVector(Control,new Vector4(1f,cold,core,bubbles));
                metrics.Enabled=true;metrics.Reason="composited";
                call.Coverage=slot.Coverage;call.Presented=target.Texture;call.Applied=true;
            }
            catch
            {
                if(__state!=null)Restore(__state,true);
                Fail("overlay setup failed");
            }
        }
        static bool OwnsEmitter(ShipNode src)
        {
            var s=src.Ship;var e=src.Emitter;if(!s||!e)return false;
            var t=s.foamTrails;
            bool bow=t!=null&&t.Length>0&&ReferenceEquals(t[0],e);
            bool stern=t!=null&&t.Length>1&&ReferenceEquals(t[1],e);
            bool hull=ReferenceEquals(s.overlay,e);
            return src.Part==FoamPart.Hull?hull&&!bow&&!stern:
                   src.Part==FoamPart.Bow?bow&&!stern&&!hull:stern&&!bow&&!hull;
        }
        static bool StillOwned(NativeWakeNodes.Stamp stamp,bool recheck){
            var source=stamp.Source;var node=source.Node;
            if(!OwnsEmitter(source)||node.Hide||node.Kill||!ReferenceEquals(node.Corners,stamp.Corners)||
                !ReferenceEquals(node.FoamTex,stamp.Foam))return false;
            var t=stamp.Foam; var scale=t.scaleUV; var offset=t.offsetUV;
            if(!t.IsDrawable||!ReferenceEquals(t.tex,stamp.Tex)||!ReferenceEquals(t.mask,stamp.Mask)||
                t.alpha!=stamp.Alpha||t.maskAlpha!=stamp.MaskAlpha||(int)t.maskMode!=stamp.Mode||
                !scale.Equals(stamp.Scale)||!offset.Equals(stamp.Offset))return false;
            if(!recheck)return true;
            foreach(var n in source.Emitter.Overlays)if(ReferenceEquals(node,n))return true;
            return false;
        }
        // Ceto uses passes 2 / 5 ONLY for foam and supplies the exact per-node
        // corner array to Blit. Non-ship draws pass unchanged, including unknown
        // nodes with a shared texture. No native alpha, mask, list or pointer writes.
        static bool BeforeBlit(OverlayManager __instance,Vector4[] __0,Vector2 __1,Vector2 __2,RenderTexture __3,int __5)
        {
            var c=currentCall;
            if(c==null||!c.Applied||fault!=null||(__5!=2&&__5!=5)||__0==null||
                !ReferenceEquals(c.Manager,__instance)||!ReferenceEquals(__3,c.Foam)||
                c.Epoch!=epoch||c.Generation!=rosterGeneration||c.ViewSerial!=CurrentViewSerial||
                (Camera.current&&Camera.current!=c.Camera)||!SurfaceIntact())return true;
            try{
                if(SurfaceEvents.Replace(top,__0,__1,__2)){
                    MutedThisFrame.Add(__0);metrics.Suppressed=MutedThisFrame.Count;return false;
                }
                if(c.ImpactSilent.Contains(__0)){
                    var ocean0=Ocean.Instance;
                    if(!ocean0||!ocean0.Grid||ocean0.Grid.oceanTopSideMat!=top)return true;
                    MutedThisFrame.Add(__0);metrics.Suppressed=MutedThisFrame.Count;return false;
                }
                NativeWakeNodes.Stamp stamp;
                if(!c.Silent.TryGetValue(__0,out stamp)&&(c.Coverage==null||!c.Coverage.TryGetValue(__0,out stamp)))return true;
                var ocean=Ocean.Instance;
                if(!ocean||!ocean.Grid||ocean.Grid.oceanTopSideMat!=top)return true;
                if(!stamp.Silent){
                    if(!c.Presented||!c.Presented.IsCreated()){Fail("RT lost");return true;}
                    if(top.GetTexture(Map)!=c.Presented||top.GetVector(Control).x<=.5f)return true;
                }
                if(!__1.Equals(stamp.Scale)||!__2.Equals(stamp.Offset)||!StillOwned(stamp,c.Recheck))return true;
                MutedThisFrame.Add(__0);metrics.Suppressed=MutedThisFrame.Count;return false;
            }catch{Fail("native decal gate");return true;}
        }
        static void Restore(OverlayCall c,bool discard){
            c.Applied=false;
            if(discard){c.Coverage=null;c.Silent.Clear();c.ImpactSilent.Clear();}
        }
        static void Resume(OverlayCall c){
            if(c.Epoch==epoch&&c.Generation==rosterGeneration&&fault==null&&SurfaceIntact()&&c.Manager!=null){
                c.Recheck=true;c.Applied=true;
            }
        }
        static Exception AfterOverlay(Exception __exception,OverlayCall __state)
        {
            if(__state==null)return __exception;
            var call=__state;
            try { Restore(call,true); }
            catch { MarkFault("overlay restoration"); }
            finally
            {
                var parent=call.Parent;
                if(parent==null)SurfaceEvents.EndCollect();
                currentCall=parent;
                try
                {
                    if(__exception!=null || fault!=null)SafeResetMap();
                    else if(call.Epoch==epoch && call.RestoreMap && call.ViewSerial==CurrentViewSerial &&
                        SurfaceIntact() && ReferenceEquals(call.Material,top))
                    {
                        top.SetTexture(Map,call.PreviousMap); top.SetVector(Control,call.PreviousControl);
                        SetCounts(call.PreviousEvents);
                    }
                    // On exception the inner draw already saw the true native
                    // values. Never re-mute them as the exception unwinds.
                    if(parent!=null && __exception==null) Resume(parent);
                }
                catch
                {
                    if(parent!=null) Restore(parent,true);
                    Fail("nested overlay cleanup");
                }
                finally
                {
                    call.Parent=null; call.Material=null; call.PreviousMap=null; call.Foam=call.Presented=null;call.Camera=null;call.Manager=null;call.Coverage=null;call.Recheck=false;
                    call.RestoreMap=call.IsMain=call.Applied=false;
                    try { FreeCalls.Push(call); } catch { }
                }
            }
            return __exception; // Never replace or swallow Ceto's original exception.
        }
    }
}
