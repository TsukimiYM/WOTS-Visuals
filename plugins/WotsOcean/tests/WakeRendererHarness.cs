using System;
using System.Reflection;
using Ceto;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using WotsOcean;

static class WakeRendererHarness
{
    const string Map="Wots_WakeMap",Control="Wots_WakeControl";
    static readonly MethodInfo Pre=typeof(WakeRenderer).GetMethod("BeforeOverlay",BindingFlags.Static|BindingFlags.NonPublic);
    static readonly MethodInfo Post=typeof(WakeRenderer).GetMethod("AfterOverlay",BindingFlags.Static|BindingFlags.NonPublic);
    static readonly MethodInfo Born=typeof(WakeRenderer).GetMethod("AfterShipInitialised",BindingFlags.Static|BindingFlags.NonPublic);
    static void Check(bool value,string label){WakeTracksHarness.Check(value,label);}
    static bool Near(float a,float b){return Math.Abs(a-b)<.00001f;}

    internal sealed class Fixture
    {
        public readonly Ocean Ocean=new Ocean();
        public readonly EngagementManager Engagement=new EngagementManager();
        public readonly Camera Camera=new Camera(),Child=new Camera();
        public readonly UnitSea Ship=new UnitSea();
        public readonly WaveOverlay Hull=new WaveOverlay(),Bow=new WaveOverlay(),Tail=new WaveOverlay(),Other=new WaveOverlay();
        public readonly Material Native=new Material(new Shader {name="Ceto/OceanTopSide_Opaque"});
        public readonly Renderer GridRenderer;
        public Fixture()
        {
            WakeRenderer.Uninstall();
            Graphics.Blank=Graphics.BadAlpha=false;
            Material.Pass=true; Material.ThrowNextWrite=false; RenderTexture.FailWidth=0;
            Time.timeScale=1f; Time.fixedTime=0f; Time.frameCount+=100;
            Ocean.Instance=Ocean;
            EngagementManager.instance=Engagement;
            EnvironmentSwitch.instance=new EnvironmentSwitch();
            ThirdPersonCamera.instance=new ThirdPersonCamera{thisCamera=Camera};
            Engagement.allSeaUnits.Add(Ship);
            Camera.transform.position.y=90;
            Ship.overlay.Enqueue(Hull); Ship.foamTrails[0].Enqueue(Bow); Ship.foamTrails[1].Enqueue(Tail);
            Ocean.OverlayManager.Enqueue(Hull); Ocean.OverlayManager.Enqueue(Bow); Ocean.OverlayManager.Enqueue(Tail); Ocean.OverlayManager.Enqueue(Other);
            Ocean.Grid.oceanTopSideMat=Native;
            GridRenderer=Ocean.Grid.AddRenderer(Native);
        }
        public Material Attach()
        {
            WakeRenderer.Install(new Harmony("wake-harness"));
            var clone=new Material(new Shader {name="WOTS/OceanTopSide_TFA"});
            Ocean.Grid.oceanTopSideMat=clone;
            WakeRenderer.Bind(Engagement.engagementData,clone,
                new Shader {name="WOTS/WakeField"},new Texture2D(),0,1,1);
            return clone;
        }
        public void Move()
        {
            Ship.transform.position.z=2f; // native corners remain the only rendering source
        }
    }

    internal static WakeRenderer.OverlayCall Enter(Fixture f,Camera camera)
    {
        object[] args={f.Ocean.OverlayManager,camera,f.Ocean.FindCameraData(camera).overlay,null};
        Pre.Invoke(null,args);
        return (WakeRenderer.OverlayCall)args[3];
    }
    internal static Exception Leave(WakeRenderer.OverlayCall call,Exception ex=null)
    {
        return (Exception)Post.Invoke(null,new object[] { ex,call });
    }
    static void Close(Fixture f,WakeRenderer.OverlayCall call)
    {
        Leave(call); f.Camera.End();
    }

    static readonly MethodInfo Blit=typeof(WakeRenderer).GetMethod("BeforeBlit",BindingFlags.Static|BindingFlags.NonPublic);
    internal static bool Native(Fixture f,WaveOverlay n,int pass=2,RenderTexture overrideRT=null){
        return (bool)Blit.Invoke(null,new object[]{f.Ocean.OverlayManager,n.Corners,new Vector2(1,1),new Vector2(0,0),
            overrideRT??f.Ocean.FindCameraData(f.Camera).overlay.foam,pass});
    }
    static void Unchanged(Fixture f,string where){
        Check(f.Bow.FoamTex.alpha==.73f&&f.Tail.FoamTex.maskAlpha==.21f&&f.Hull.FoamTex.alpha==.73f,where);
    }
    internal static void Run(){
        var f=new Fixture();var top=f.Attach();
        f.Other.FoamTex=f.Tail.FoamTex;f.Other.ForbidRead=true;
        f.Camera.Begin();
        var sentinel=new RenderTexture(40,40,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        RenderTexture.active=sentinel;GL.sRGBWrite=true;f.Camera.targetTexture=sentinel;
        var call=Enter(f,f.Camera);var mainRT=top.GetTexture(Map);
        Check(mainRT!=null&&top.GetVector(Control).x==1&& !Native(f,f.Bow)&&!Native(f,f.Tail,5)&&!Native(f,f.Hull),
            "proven field replaces both native trails AND fast hull at the actual Blit boundary");
        Unchanged(f,"no temporary writes even during an active replacement draw");
        Check(Native(f,f.Other)&&Native(f,f.Bow,1)&&Native(f,f.Tail,2,sentinel),
            "foreign node sharing FoamTex passes without payload inspection; non-foam pass/other target pass");
        Check(RenderTexture.active==sentinel&&GL.sRGBWrite&&GL.LastViewport.width==800,
            "raster/readback restore active target, viewport subrect and sRGB");
        f.Child.Begin();var inner=Enter(f,f.Child);
        Check(top.GetTexture(Map)==null&&Native(f,f.Bow)&&Native(f,f.Hull),"nested view sees pristine original rendering");
        Leave(inner);f.Child.End();Camera.current=f.Camera;
        Check(top.GetTexture(Map)==mainRT&&!Native(f,f.Bow),"parent map and exact draw gate resume");
        Leave(call);Check(Native(f,f.Bow)&&Native(f,f.Tail),"gate ends as soon as the Ceto draw returns");
        f.Ocean.OverlayManager.Remove(f.Tail);
        call=Enter(f,f.Camera);Check(Native(f,f.Tail)&&!Native(f,f.Bow),"same camera same VP recaptures registry; removed node cannot be muted");
        Leave(call);f.Ocean.FindCameraData(f.Camera).projection.Ready=false;
        call=Enter(f,f.Camera);Check(top.GetTexture(Map)==null&&Native(f,f.Bow),"invalid later callback cannot reuse previous field");Close(f,call);
        ++Time.frameCount;f.Ocean.FindCameraData(f.Camera).projection.Ready=true;f.Camera.Begin();call=Enter(f,f.Camera);Leave(call);
        f.Child.Begin();f.Camera.End();
        Check(top.GetTexture(Map)==null&&WakeRenderer.Diagnostic("ready").Contains("stack 0/"),"missing child end is unwound by parent end");

        ++Time.frameCount;f.Camera.Begin();call=Enter(f,f.Camera);inner=Enter(f,f.Camera);
        Check(Native(f,f.Bow)&&top.GetTexture(Map)==null,"same-camera reentry explicitly suspends field and gate");
        var original=new InvalidOperationException("native failure");Material.ThrowNextWrite=true;
        Check(ReferenceEquals(Leave(inner,original),original)&&Native(f,f.Bow),"inner exception is not replaced, original draws continue");
        Check(ReferenceEquals(Leave(call,original),original),"outer unwind preserves original exception");f.Camera.End();WakeRenderer.Uninstall();

        f=new Fixture();top=f.Attach();Graphics.Blank=true;++Time.frameCount;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)==null&&Native(f,f.Bow)&&Native(f,f.Tail)&&WakeRenderer.Diagnostic("ready").Contains("not proven"),
            "successful command submission with zero signal leaves both visible trails native");Close(f,call);
        Graphics.Blank=false;Time.frameCount+=31;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)!=null&&!Native(f,f.Tail),"valid retry after blank field");Close(f,call);
        int reads=Texture2D.Reads;
        Graphics.Blank=true;
        foreach(float angle in new[]{41.3f,41.4f,41.41f,41.5f,90f,175f,90f,41.42f,41f,0f}){
            float a=angle*Mathf.Deg2Rad;
            f.Camera.transform.forward=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            ++Time.frameCount;f.Camera.Begin();call=Enter(f,f.Camera);
            Check(top.GetTexture(Map)!=null&&!Native(f,f.Bow)&&Texture2D.Reads==reads,"orbit keeps current bow field without extra probes at "+angle);
            Close(f,call);
        }
        Time.frameCount+=121;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)!=null&&!Native(f,f.Bow)&&Texture2D.Reads>reads,"single empty resample does not flip the bow");Close(f,call);
        Graphics.Blank=false;Time.frameCount+=8;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)!=null&&!Native(f,f.Bow),"second probe recovers without a native frame");Close(f,call);
        Graphics.Blank=true;Time.frameCount+=121;f.Camera.Begin();call=Enter(f,f.Camera);Close(f,call);
        Time.frameCount+=8;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)==null&&Native(f,f.Tail),"two sampled misses revoke trust in an empty target");Close(f,call);WakeRenderer.Uninstall();

        f=new Fixture();top=f.Attach();f.Camera.Begin();call=Enter(f,f.Camera);
        Born.Invoke(null,new object[]{f.Ship});
        Check(Native(f,f.Bow)&&top.GetTexture(Map)==null,"pooled ship reinitialization invalidates ongoing draw & field");Close(f,call);WakeRenderer.Uninstall();
        f=new Fixture();top=f.Attach();f.Bow.FoamTex=f.Tail.FoamTex;
        f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)==null&&Native(f,f.Bow)&&Native(f,f.Tail)&&Native(f,f.Hull),"an ambiguous bow/stern FoamTex excludes all nodes of that ship");Close(f,call);WakeRenderer.Uninstall();
        Check(RenderTexture.Live==0,"releases all private targets");
        f=new Fixture();top=f.Attach();f.Camera.Begin();call=Enter(f,f.Camera);
        ((RenderTexture)top.GetTexture(Map)).Release();
        Check(Native(f,f.Tail)&&top.GetTexture(Map)==null&&WakeRenderer.TakeFault()==null,"RT lost between preparation and Blit: draw native, defer unhook");
        Close(f,call);Check(WakeRenderer.TakeFault()=="RT lost","lost-RT reason survives native unwind");WakeRenderer.Uninstall();
        f=new Fixture();top=f.Attach();Graphics.BadAlpha=true;f.Camera.Begin();call=Enter(f,f.Camera);
        Check(top.GetTexture(Map)==null&&Native(f,f.Bow),"NaN private depth rejects field before mute");
        Close(f,call);Check(WakeRenderer.TakeFault()=="invalid private optical depth","floating point field fault is reported to quiet fallback");WakeRenderer.Uninstall();
        f=new Fixture();top=f.Attach();f.Camera.Begin();call=Enter(f,f.Camera);
        top.shader=new Shader{name="other"};inner=Enter(f,f.Camera);
        Check(Native(f,f.Bow),"nested draw remains native after same-material takeover");Leave(inner);
        Check(Native(f,f.Bow),"taking over material immediately disarms outer gate");Close(f,call);WakeRenderer.Uninstall();
        Check(top.GetTexture(Map)==null&&top.GetVector(Control).x==0&&!top.destroyed,"transferred clone detaches only its exact private target");

        f=new Fixture();top=f.Attach();f.Camera.Begin();call=Enter(f,f.Camera);inner=Enter(f,f.Camera);
        f.Ship.foamTrails[0]=f.Ship.foamTrails[1];Leave(inner);
        Check(Native(f,f.Tail),"aliased emitter introduced inside original cannot resume mute");Close(f,call);WakeRenderer.Uninstall();

        f=new Fixture();top=f.Attach();f.Bow.Hide=f.Tail.Hide=true;
        foreach(float k in new[]{0f,1f,7.5f,15f,21f,30f}){
            f.Ship.currentSpeed=k*.0514444f;++Time.frameCount;f.Camera.Begin();call=Enter(f,f.Camera);
            Check(!Native(f,f.Hull)&&Native(f,f.Bow)&&Native(f,f.Tail)&&(top.GetTexture(Map)!=null)==(k>15f),
                "hull gate is zero at rest/slow; above 15 knots it enters private field at "+k+" kn");
            Close(f,call);Unchanged(f,"exact original values after "+k+" kn draw");
        }
        WakeRenderer.Uninstall();
    }
}

namespace WotsOcean
{
    // These methods replace unrelated optics, UI, and LUT code only. Wake,
    // lifecycle/material ownership and the gating code are the real Plugin.cs.
    internal static class BuildVersion { public const string Value="0.2.0-harness"; }
    internal static class SeaEnvironment
    {
        public static void Read(Ocean ocean,out bool cold,out int cloud,out float foam,out string diag)
        { cold=false;cloud=1;foam=1;diag="stub"; }
    }
    public sealed partial class OceanPlugin
    {
        int Mode=1;
        bool PanelOpen,firstSky,gunBlastEnabled=true,blastMistEnabled=true,waterImpactEnabled=true;
        Camera fogOwner;
        float wakeCore=1f,wakeBubbles=1f,skyW=0f;
        Vector3 liveSunDir=Vector3.up;
        Color liveHorizon=Color.clear;
        static bool OpticsValid=true;
        bool ApplyOptics(Ocean ocean,bool cold,int cloud){if(firstSky)firstSky=false;return OpticsValid;}
        static bool ValidOpticsInputs(Ocean ocean,EngagementData battle){return OpticsValid;}
        void InitControls(){}
        void RestoreVisualFog(){fogOwner=null;}
        void BeginVisualFog(Camera cam){fogOwner=cam;}
        void EndVisualFog(Camera cam){fogOwner=null;}
        void RestoreLut(){}
        void ApplyLut(bool cold){}
        void ReloadTextures(){}
        void ReloadLuts(){}
        void AttachTextures(Ocean ocean){}
        void DetachTextures(){}
        void ReleaseLuts(){}
        void ReleaseTextures(){}
        void DrawPanel(){}

        static OceanPlugin Ready(WakeRendererHarness.Fixture f)
        {
            var p=new OceanPlugin();
            p.Awake(); p.LateUpdate();
            WakeTracksHarness.Check(p.ownsTop && p.surfaceHooksReady && f.GridRenderer.sharedMaterial==p.top,"actual plugin gate binds the known Ceto grid and renderer");
            p.FixedUpdate(); f.Ship.transform.position.z=2f; ++Time.fixedTime; p.FixedUpdate();
            return p;
        }
        static void Failure(bool resize)
        {
            var f=new WakeRendererHarness.Fixture();
            var p=Ready(f); var owned=p.top;
            int previousUnpatches=Harmony.Unpatches;
            if(resize){f.Camera.pixelWidth=2240;RenderTexture.FailWidth=1300;}
            else Material.Pass=false;
            ++Time.frameCount; f.Camera.Begin();
            var call=WakeRendererHarness.Enter(f,f.Camera);
            WakeTracksHarness.Check(p.ownsTop && f.Hull.FoamTex.alpha==.73f && owned.GetVector("Wots_WakeControl").x==0f,
                resize?"large private allocation failure stays native in current Ceto draw":"runtime SetPass failure stays native in current Ceto draw");
            // An artificial Update inside the original is not a safe unpatch boundary.
            p.ServiceWakeFault();
            WakeTracksHarness.Check(p.surfaceHooksReady && Harmony.Unpatches==previousUnpatches,"defer actual unpatch until the native scope has unwound");
            WakeRendererHarness.Leave(call); f.Camera.End(); p.Update();
            WakeTracksHarness.Check(!p.ownsTop && !p.surfaceHooksReady && p.bundle==null && p.Logger.Errors==0 &&
                f.Ocean.Grid.oceanTopSideMat==f.Native && f.GridRenderer.sharedMaterial==f.Native &&
                owned.destroyed && RenderTexture.Live==0 && Harmony.Unpatches==previousUnpatches+1 &&
                Camera.onPreCull==null && Camera.onPostRender==null,
                resize?"actual plugin restores native material, releases assets and unhooks quietly after large RT failure":
                    "actual plugin restores native material, releases assets and unhooks quietly after SetPass failure");
            p.OnDisable(); p.OnDestroy();
        }

        static void SprayHarness()
        {
            var manager=new EngagementManager();var ship=new UnitSea(); manager.allSeaUnits.Add(ship);
            var native=new Material(new Shader{name="Particles/Alpha Blended"}){name="bow wave",renderQueue=3000};
            var tint=new Color(1f,.8f,.6f,1f);
            native.SetColor("_TintColor",tint);native.SetFloat("_InvFade",1f);
            native.SetTexture("_MainTex",new Texture2D{name="foam128"});
            var trail=new Material(new Shader{name="unrelated trail"});
            ship.bowwave=new ParticleSystem();ship.propwash=new ParticleSystem();
            var bow=ship.bowwave.renderer;var stern=ship.propwash.renderer;
            bow.sharedMaterials=new[]{native,trail};stern.sharedMaterials=new[]{native,null};
            var outsider=new ParticleSystemRenderer{sharedMaterial=native};
            var p=new OceanPlugin();ship.currentSpeed=3f*.0514444f;
            p.ApplySpray(manager,false);
            var bowClone=bow.sharedMaterial;var sternClone=stern.sharedMaterial;
            var dayLow=sternClone.GetColor("_TintColor");
            WakeTracksHarness.Check(bowClone!=native && sternClone!=native && sternClone!=bowClone &&
                dayLow.r<.3f && dayLow.a<.2f && bowClone.GetColor("_TintColor").r>dayLow.r &&
                native.GetColor("_TintColor").Equals(tint) && outsider.sharedMaterial==native && bow.sharedMaterials[1]==trail &&
                stern.sharedMaterials.Length==2 && stern.sharedMaterials[1]==null,
                "3 knot ship-only private spray materials attenuate stern, preserve native tint and other slots");
            p.ApplySpray(manager,true);var nightLow=sternClone.GetColor("_TintColor");
            WakeTracksHarness.Check(nightLow.r<dayLow.r*.4f && nightLow.a<dayLow.a*.5f && stern.sharedMaterial==sternClone,
                "night attenuates existing particle rendering without replacing simulations or material each sample");
            ship.currentSpeed=15f*.0514444f;p.ApplySpray(manager,false);var medium=sternClone.GetColor("_TintColor");
            ship.currentSpeed=-30f*.0514444f;p.ApplySpray(manager,false);var high=sternClone.GetColor("_TintColor");
            WakeTracksHarness.Check(medium.r>dayLow.r && medium.a>.5f && high.r>.75f && high.a>.7f,
                "medium/high and reverse speed preserve substantial daytime spray");
            p.sprayEnabled=false;p.ApplySpray(manager,false);
            WakeTracksHarness.Check(bow.sharedMaterial==native && stern.sharedMaterial==native && bowClone.destroyed && sternClone.destroyed &&
                bow.sharedMaterials[1]==trail && native.GetColor("_TintColor").Equals(tint),"spray A/B reverses both private bindings exactly");
            p.sprayEnabled=true;p.ApplySpray(manager,false);sternClone=stern.sharedMaterial;
            stern.sharedMaterial=trail;p.ApplySpray(manager,false);
            WakeTracksHarness.Check(stern.sharedMaterial==trail && sternClone.destroyed,"external material replacement yields safely");
            stern.sharedMaterial=native;p.ApplySpray(manager,false);
            WakeTracksHarness.Check(stern.sharedMaterial==native,"yielded renderer stays native until release");
            p.ReleaseSpray();p.ApplySpray(manager,false);bowClone=bow.sharedMaterial;
            bowClone.shader=trail.shader;p.ApplySpray(manager,false);p.ReleaseSpray();
            WakeTracksHarness.Check(bow.sharedMaterial==bowClone && !bowClone.destroyed && bowClone.shader==trail.shader,
                "adopted same-instance material is retained without further writes");
            bow.sharedMaterial=native;p.ApplySpray(manager,false);sternClone=stern.sharedMaterial;
            ship.bowwave=ship.propwash;p.ApplySpray(manager,false);
            WakeTracksHarness.Check(bow.sharedMaterial==native && stern.sharedMaterial==native && sternClone.destroyed,
                "aliased or replaced ship particle references restore both native renderers");
            ship.bowwave=new ParticleSystem{renderer=bow};p.ApplySpray(manager,false);sternClone=stern.sharedMaterial;
            manager.allSeaUnits.Clear();p.ApplySpray(manager,false);
            WakeTracksHarness.Check(stern.sharedMaterial==native && sternClone.destroyed,"removed ship restores private spray rendering");
            p.ReleaseSpray();
        }

        void WaterSwitch(bool underwater)
        {
            Harmony.WaterPrefix.Invoke(null,null);
            EnvironmentSwitch.instance.SwitchToUnderwater(underwater);
            BeforeNative(); AfterNative(null); // nested ApplyPostProcessingLut
            LateUpdate();
            if(ownsTop || nativeDepth!=1)throw new Exception("premature ocean rebind in nested native call");
            Harmony.WaterFinalizer.Invoke(null,new object[]{null});
            ++Time.frameCount; LateUpdate();
        }
        static void BundleHarness()
        {
            var f=new WakeRendererHarness.Fixture();
            var p=Ready(f);
            var cached=p.bundle; var field=p.waveField; var curl=p.wakeCurl;
            int loads=AssetBundle.Loads, unloads=AssetBundle.Unloads;
            var file=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(p.Info.Location),"wots_ocean_wake.bundle");
            // A second File.OpenRead (including SHA validation) would fail under this lock.
            using(System.IO.File.Open(file,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.None))
            {
                for(int i=0;i<12;i++)
                {
                    var clone=p.top;
                    p.WaterSwitch(true); p.LateUpdate();
                    if(!clone.destroyed || p.ownsTop || p.grid || p.top || p.boundBattle!=null ||
                       f.GridRenderer.sharedMaterial!=f.Native || f.Ocean.Grid.oceanTopSideMat!=f.Native ||
                       RenderTexture.Live!=0 || p.bundle!=cached)throw new Exception("dive ownership");
                    p.WaterSwitch(false);
                    if(!p.ownsTop || p.top==clone || p.top.GetTexture("Wots_WaveField")!=field ||
                       p.wakeCurl!=curl || p.bundle!=cached)throw new Exception("resurface binding");
                }
                f.Camera.transform.position.y=-1; p.LateUpdate();
                WakeTracksHarness.Check(!p.ownsTop && p.bundle==cached,"height-only submersion restores native and keeps bundle");
                f.Camera.transform.position.y=90; p.LateUpdate();
            }
            WakeTracksHarness.Check(p.ownsTop && AssetBundle.Loads==loads && AssetBundle.Unloads==unloads,
                "12 nested dive/resurface cycles plus height crossing with locked file, zero additional loads and unloads");
            p.WaterSwitch(true); SceneManager.Switch();
            WakeTracksHarness.Check(!p.bundle && !p.bundleGrid && !p.bundleManager && p.bundleBattle==null &&
                AssetBundle.Unloads==unloads+1 && AssetBundle.DestroyAll,"scene change drops suspended bundle and owner");
            p.WaterSwitch(false); p.WaterSwitch(true); BeforeBindingTeardown(); AfterNative(null);
            WakeTracksHarness.Check(!p.bundle && AssetBundle.Loads==loads+1 && AssetBundle.Unloads==unloads+2,
                "battle teardown drops suspended bundle even when the manager persists");
            p.WaterSwitch(false); p.WaterSwitch(true); f.Engagement.engagementData=new EngagementData(); p.LateUpdate();
            WakeTracksHarness.Check(!p.bundle,"new battle identity invalidates suspended bundle");
            p.WaterSwitch(false); p.WaterSwitch(true); f.Engagement.gameObject.activeInHierarchy=false; p.LateUpdate();
            WakeTracksHarness.Check(!p.bundle,"inactive battle manager invalidates suspended bundle");
            f.Engagement.gameObject.activeInHierarchy=true; p.WaterSwitch(false); p.WaterSwitch(true);
            var grid=f.Ocean.Grid;
            f.Ocean.Grid=new ProjectedGrid{oceanTopSideMat=f.Native}; p.LateUpdate();
            WakeTracksHarness.Check(!p.bundle,"replacement grid invalidates suspended bundle");
            f.Ocean.Grid=grid; p.WaterSwitch(false); p.WaterSwitch(true);
            UnityEngine.Object.Destroy(p.wakeCurl); loads=AssetBundle.Loads; p.WaterSwitch(false);
            WakeTracksHarness.Check(p.ownsTop && p.wakeCurl && AssetBundle.Loads==loads+1,"lost bundle asset takes validated cold path");
            p.WaterSwitch(true); Material.Pass=false; loads=AssetBundle.Loads; p.WaterSwitch(false); Material.Pass=true;
            WakeTracksHarness.Check(!p.bundle && !p.ownsTop && !p.surfaceHooksReady && SceneManager.activeSceneChanged==null &&
                RenderTexture.Live==0 && f.GridRenderer.sharedMaterial==f.Native && AssetBundle.Loads==loads,
                "warm SetPass probe failure drops bundle and hooks, keeps native renderer");
            p.OnDisable();
            f=new WakeRendererHarness.Fixture(); p=Ready(f);
            var adopted=p.top; adopted.shader=new Shader{name="another writer"}; p.WaterSwitch(true);
            WakeTracksHarness.Check(!p.bundle && !AssetBundle.DestroyAll && !adopted.destroyed && f.GridRenderer.sharedMaterial==adopted,
                "adoption during dive unloads container only and preserves material and texture references");
            p.WaterSwitch(false); p.OnDisable();
            f=new WakeRendererHarness.Fixture(); p=Ready(f); p.WaterSwitch(true); p.Mode=0; p.LateUpdate();
            WakeTracksHarness.Check(!p.bundle && AssetBundle.DestroyAll,"off mode releases suspended bundle");
            p.Mode=1; p.WaterSwitch(false); p.WaterSwitch(true); p.OnDisable(); p.OnDestroy();
            WakeTracksHarness.Check(!p.bundle && SceneManager.activeSceneChanged==null && RenderTexture.Live==0,
                "disable and destroy while submerged leave no scene handler or private target");
        }
        static void TestFrameProtection(){
            var f=new WakeRendererHarness.Fixture();var p=Ready(f);
            int initialLoads=AssetBundle.Loads;int mode=p.Mode;
            Time.timeScale=0f;
            Action<float,int> run=(dt,n)=>{
                for(int j=0;j<n;j++){Time.unscaledDeltaTime=dt;Time.realtimeSinceStartup+=dt;Time.frameCount++;p.LateUpdate();}
            };
            run(.25f,22);
            WakeTracksHarness.Check(p.frameGuard.Native&&!p.ownsTop&&p.Mode==mode&&p.bundle&&f.Ocean.Grid.oceanTopSideMat==f.Native,"paused battle FPS guard releases ownership but not mode or bundle");
            run(1f/30f,151);
            WakeTracksHarness.Check(!p.frameGuard.Native&&p.ownsTop&&AssetBundle.Loads==initialLoads,"restoration reuses validated bundle at 30 FPS in paused battle");
            Time.timeScale=5f;
            run(.25f,22);
            p.Mode=0;p.TickNow();run(1f/30f,180);
            WakeTracksHarness.Check(!p.ownsTop&&!p.frameGuard.Native&&p.Mode==0,"manual native selection prevails over automatic recovery");
            p.Mode=1;p.TickNow();run(1f/60f,3);
            WakeTracksHarness.Check(p.ownsTop,"manual mode rebind clears stale FPS state");
            p.OnDisable();p.OnDestroy();Time.timeScale=1f;Time.unscaledDeltaTime=.016f;
        }
        internal static void Harness()
        {
            TestSurfaceEvents();TestFrameProtection();
            SprayHarness();
            GunBlastHarness.Run();
            var seaFixture=new WakeRendererHarness.Fixture();var diving=Ready(seaFixture);
            LayerMask mask=1<<28;
            seaFixture.Child.Begin();IncludeSurfaceModels(seaFixture.Ocean.UnderWater,ref mask);
            WakeTracksHarness.Check(mask.value==1<<28,"secondary camera unchanged");seaFixture.Child.End();
            seaFixture.Camera.Begin();
            seaFixture.Camera.cullingMask=~1;
            IncludeSurfaceModels(seaFixture.Ocean.UnderWater,ref mask);
            WakeTracksHarness.Check(mask.value==1<<28,"main camera hidden model layer unchanged");
            seaFixture.Camera.cullingMask=-1;
            WakeTracksHarness.Check(!diving.modelDepth,"terrain depth by default");IncludeSurfaceModels(seaFixture.Ocean.UnderWater,ref mask);
            WakeTracksHarness.Check(mask.value==1<<28 && diving.depthStatus=="native","native depth override");
            diving.modelDepth=true;IncludeSurfaceModels(seaFixture.Ocean.UnderWater,ref mask);
            WakeTracksHarness.Check(mask.value==((1<<28)|1) && diving.depthStatus=="Default + native" && diving.inspect==0,"surface adds only model layer");
            var scope=WakeRendererHarness.Enter(seaFixture,seaFixture.Camera);
            WakeTracksHarness.Check(!WakeRendererHarness.Native(seaFixture,seaFixture.Tail),"actual plugin replaces an already-live tail");
            WakeRendererHarness.Leave(scope);seaFixture.Camera.End();
            var oldCorners=seaFixture.Tail.Corners;var depth=seaFixture.Tail.NormalizedAge;
            diving.WaterSwitch(true);
            mask=1<<28;seaFixture.Camera.Begin();IncludeSurfaceModels(seaFixture.Ocean.UnderWater,ref mask);
            WakeTracksHarness.Check(mask.value==1<<28,"dive skips depth hook");seaFixture.Camera.End();
            diving.LateUpdate();WakeTracksHarness.Check(!diving.ownsTop&&seaFixture.Ocean.Grid.oceanTopSideMat==seaFixture.Native,
                "switch underwater releases material and private render state");
            diving.WaterSwitch(false);
            seaFixture.Camera.Begin();scope=WakeRendererHarness.Enter(seaFixture,seaFixture.Camera);
            WakeTracksHarness.Check(diving.ownsTop&&!WakeRendererHarness.Native(seaFixture,seaFixture.Bow)&&!WakeRendererHarness.Native(seaFixture,seaFixture.Tail)
                && ReferenceEquals(seaFixture.Tail.Corners,oldCorners)&&seaFixture.Tail.NormalizedAge==depth,
                "first resurfaced render reuses BOTH pre-dive nodes without movement or additional physics ticks");
            WakeRendererHarness.Leave(scope);seaFixture.Camera.End();diving.OnDisable();
            BundleHarness();
            Failure(true); Failure(false);
            var f=new WakeRendererHarness.Fixture();
            OpticsValid=false;
            var p=new OceanPlugin();
            int loads=AssetBundle.Loads;
            p.Awake();
            for(int i=0;i<5;i++)p.LateUpdate();
            WakeTracksHarness.Check(AssetBundle.Loads==loads && f.Ocean.Grid.oceanTopSideMat==f.Native,
                "persistent bad optics fails before even reading/loading the Bundle");
            OpticsValid=true; p.LateUpdate();
            var clone=p.top;
            var custom=new Shader { name="third-party" };
            clone.shader=custom;
            var foreignTexture=new Texture2D();
            clone.SetTexture("Wots_WakeMap",foreignTexture);
            p.LateUpdate(); p.LateUpdate();
            WakeTracksHarness.Check(f.Ocean.Grid.oceanTopSideMat==clone && f.GridRenderer.sharedMaterial==clone &&
                clone.shader==custom && !clone.destroyed && clone.GetTexture("Wots_WakeMap")==foreignTexture &&
                !AssetBundle.DestroyAll && !p.ownsTop,"third-party same-instance shader is not overwritten, destroyed, or reacquired");
            p.OnDisable(); p.OnDestroy();

            f=new WakeRendererHarness.Fixture();
            UnityEngine.Rendering.GraphicsDeviceType old=SystemInfo.graphicsDeviceType;
            SystemInfo.graphicsDeviceType=UnityEngine.Rendering.GraphicsDeviceType.Direct3D9;
            try
            {
                int hooks=Harmony.Patches; loads=AssetBundle.Loads;
                p=new OceanPlugin(); p.Awake(); p.LateUpdate();
                WakeTracksHarness.Check(Harmony.Patches==hooks && AssetBundle.Loads==loads && p.Logger.Errors==0 &&
                    f.GridRenderer.sharedMaterial==f.Native,"unsupported device leaves original untouched and installs no hooks");
                p.OnDisable();
            }
            finally { SystemInfo.graphicsDeviceType=old; }
        }
    }
}
