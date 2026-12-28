using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
[assembly: AssemblyCopyright("Copyright (C) 2026 TsukimiYM")]
[assembly:AssemblyVersion("0.4.1.0")]
[assembly:AssemblyInformationalVersion("0.4.1+cache4.4.four")]
namespace Tsukimi.NavalFX {
[BepInDependency("com.tsukimi.wots.ocean",BepInDependency.DependencyFlags.SoftDependency)]
[BepInPlugin(Id,"WotsCombatFX","0.4.1")]
public sealed partial class Plugin:BaseUnityPlugin {
    const string Id="com.tsukimi.wots.navalfx.v9";
    static Plugin instance;Harmony hook; Art art; Visuals view; SpriteShader cardShader;HitProbe samples;
    readonly VolumeArt[] volumes=new VolumeArt[Art.Names.Length];
    int uploadCursor;
    readonly FrameGuard guard=new FrameGuard(System.Diagnostics.Stopwatch.Frequency);
    bool appPaused;
    FourWarm four;HotResidency optional;
    static bool OceanAvailable(){BepInEx.PluginInfo row;var entries=BepInEx.Bootstrap.Chainloader.PluginInfos;return entries!=null&&entries.TryGetValue("com.tsukimi.wots.ocean",out row)&&row!=null&&row.Instance;}
    static Vector3 VisualWind(){var o=Ceto.Ocean.Instance;
        if(o&&o.Spectrum!=null){var d=o.WindDirVector;float speed=o.Spectrum.windSpeed;
            if(!Single.IsNaN(speed)&&!Single.IsInfinity(speed)&&speed>=0&&!Single.IsNaN(d.sqrMagnitude)&&!Single.IsInfinity(d.sqrMagnitude)){
                d.y=0;return d.normalized*speed;}}
        return new Vector3(1.36f,0,-3.26f); // neutral preview wind if no host wave spectrum
    }
    void OnApplicationPause(bool state){appPaused=state;guard.Break();}
    void OnApplicationFocus(bool focus){guard.Break();}
    ConfigEntry<bool> enabledCfg,prewarm,volumetricCfg,waterCfg,muzzleCfg;ConfigEntry<int> tile;
    bool paused,disabled,prewarmed;
    void Awake(){
        Logger.LogInfo("Copyright (C) 2026 TsukimiYM | License: GPL-3.0-only + Host Application Linking Exception | Source: https://github.com/TsukimiYM/WOTS-Visuals");
        instance=this;
        MuzzleStyleApi.policy=new MuzzleChoice(OceanAvailable,delegate{
            var manager=EngagementManager.instance;
            return manager?manager.engagementData:null;
        },new System.Random());
        enabledCfg=Config.Bind<bool>("Display","Enabled",true,"Enable WotsCombatFX effects. Ctrl+Shift+F11 temporarily toggles without saving.");
        prewarm=Config.Bind<bool>("Display","WarmOnBattle",true,"Load validated art incrementally after a battle camera exists; otherwise first event of each cold group stays native.");
        volumetricCfg=Config.Bind<bool>("Display","Volumetric3DExplosions",true,"Render explosions as true 3D raymarched volumes (all angles including 90 deg top-down, depth-occluded by ship hulls). False falls back to 2D card.");
        waterCfg=Config.Bind<bool>("Display","Volumetric3DWater",true,"Use full 3D shell and bomb spray. False loads legacy water cards instead.");
        muzzleCfg=Config.Bind<bool>("Display","Volumetric3DMuzzles",true,"Use verified gun muzzle flashes. Use the approved cache4_3c plume per visual size. Shared non-gun flashes stay native.");
        tile=Config.Bind<int>("Budget","Tile",0,"0 = installed standalone art pack; 256/512 explicitly select a present tier. Old count/fill/distance caps are ignored.");
        if(!SystemInfo.SupportsTextureFormat(TextureFormat.DXT5)){LogWarning("BC3 unavailable; all native");disabled=true;return;}
        try{
            hook=new Harmony(Id);
            var t=typeof(ObjectPool);var checkout=t.GetMethod("Instanciate",new Type[]{typeof(Vector3),typeof(Quaternion)});
            var back=t.GetMethod("Recycle",new Type[]{typeof(GameObject)});
            if(checkout==null||checkout.ReturnType!=typeof(GameObject)||back==null)throw new MissingMethodException("ObjectPool visual checkout/recycle");
            hook.Patch(checkout,postfix:new HarmonyMethod(typeof(Plugin),"Out"));
            hook.Patch(back,prefix:new HarmonyMethod(typeof(Plugin),"Back"));
            // Optional read-only origin markers. A missing marker never prevents pool-only rendering.
            Observe("CheckWaterHit",Type.EmptyTypes,"WaterBegin","WaterEnd");
            Observe("ExplodeAmmunition",new Type[]{typeof(GameObject),typeof(bool),typeof(bool),typeof(Unit)},"SelectBegin","SelectEnd");
            BindGunVisual();
            Camera.onPreCull+=Pre;Camera.onPostRender+=Post;SceneManager.activeSceneChanged+=Scene;FloatingOrigin.OnReset+=OriginReset;
            LogInfo("NavalFX WotsCombatFX 0.4.1 attached (directional muzzle volumes, independent C1 draw submission and camera depth slices). Native audio and simulation unchanged.");
        }catch(Exception ex){Fail(ex);}
    }
    void Observe(string method,Type[] args,string prefix,string end){
        try{var m=typeof(Ammunition).GetMethod(method,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,args,null);
            if(m==null)throw new MissingMethodException(method);hook.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),prefix),finalizer:new HarmonyMethod(typeof(Plugin),end));
        }catch(Exception ex){LogWarning("Optional visual-origin observation unavailable: "+method+"; pool-only visual routing retained: "+ex.Message);}
    }
    struct WaterScope {internal bool Watched,Prev,PrevSelected;}
    struct ChoiceScope {internal FxAudit.Mark Prev;internal bool PrevOut;internal Visuals V;}
    [ThreadStatic]static bool water,selected,checkedOut;
    [ThreadStatic]static FxAudit.Mark choice;
    static void WaterBegin(Ammunition __instance,out WaterScope __state){
        __state=new WaterScope{Prev=water,PrevSelected=selected};selected=false;water=false;
        if(instance&&instance.view!=null&&__instance&&__instance.ammoType==AmmoType.Shell){__state.Watched=true;water=true;instance.view.Audit.BeginShellWater();}
    }
    static void WaterEnd(WaterScope __state){
        if(__state.Watched&&!selected&&instance&&instance.view!=null)instance.view.Audit.MissShellWater();
        water=__state.Prev;selected=__state.PrevSelected;
    }
    static void SelectBegin(Ammunition __instance,GameObject __0,out ChoiceScope __state){
        __state=new ChoiceScope{Prev=choice,PrevOut=checkedOut};choice=default(FxAudit.Mark);checkedOut=false;
        if(!instance||instance.view==null||!__0||!__instance)return;int key=FxAudit.Index(__0.name);if(key<0)return;
        var v=instance.view;__state.V=v;bool shell=__instance.ammoType==AmmoType.Shell;
        if(water)selected=true;
        choice=v.Audit.Plan(key,shell?(water?"shell-water":"shell-fx"):"other-ammo",shell,__instance.transform.position.y);
        // Same water prefab is also used by depth charges, shells and rockets in installed content.
        // Only a positively observed non-torpedo visual selection may claim that shared prefab.
        if(key==15)choice.OtherPlumeOwner=FxAudit.OtherPlumeOrigin((int)__instance.ammoType);
        if(shell&&key==5)choice.VisualSize=VisualSize(__instance);
    }
    static void SelectEnd(ChoiceScope __state){
        try{if(__state.V!=null&&choice.Id!=0&&!checkedOut)__state.V.Audit.NoPool(choice);}finally{choice=__state.Prev;checkedOut=__state.PrevOut;}
    }
    bool waveQueryFailed;
    float Surface(Vector3 x){
        var o=Ceto.Ocean.Instance;if(o&&!waveQueryFailed){try{return o.QueryWaves(x.x,x.z);}catch(Exception){waveQueryFailed=true;LogWarning("Water surface sample unavailable; using native mean level for display card.");}}
        return Shader.GetGlobalFloat("Ceto_OceanLevel");
    }
    LightingState SceneLighting(){
        Vector3 dir=new Vector3(.55f,.65f,-.52f).normalized;
        Color sun=new Color(1f,.97f,.92f,1f);
        var o=Ceto.Ocean.Instance;
        Light l=o&&o.m_sun?o.m_sun.GetComponent<Light>():RenderSettings.sun;
        if(l&&l.enabled){
            dir=-l.transform.forward;
            float inten=Mathf.Clamp(l.intensity,0f,1.35f);
            sun=l.color*inten;
        }else{
            Vector4 sd=Shader.GetGlobalVector("Ceto_SunDir");
            if(sd.sqrMagnitude>.001f)dir=new Vector3(sd.x,sd.y,sd.z).normalized;
            Vector4 sc=Shader.GetGlobalVector("Ceto_SunColor");
            if(sc.x+sc.y+sc.z>.001f)sun=new Color(sc.x,sc.y,sc.z,1f);
        }
        Color amb=RenderSettings.ambientLight;
        // Preserve dark realistic nighttime ambient; scale up gently for daytime soot parity.
        float lum=amb.r*.3f+amb.g*.59f+amb.b*.11f;
        if(lum<.001f)amb=new Color(.12f,.14f,.18f,1f);
        else amb=new Color(Mathf.Clamp(amb.r*1.8f,.08f,1.25f),Mathf.Clamp(amb.g*1.8f,.08f,1.25f),Mathf.Clamp(amb.b*1.8f,.10f,1.3f),1f);
        return new LightingState{SunDir=dir,SunColor=sun,AmbientColor=amb};
    }
    static void Out(ObjectPool __instance,GameObject __result){
        Plugin p=instance;if(!p||p.view==null||p.paused||p.guard.Native)return;
        try{int was=p.view.DirectSeen;var f=__instance.Prefab;if(!f)return;
            int key=FxAudit.Index(f.name);
            if(key<0||FxAudit.MuzzleKey(key))return; // only the exact post-offset gun tap admits these
            if(choice.Id!=0&&key==choice.Key)checkedOut=true;
            p.view.Spawn(f,__result,Time.time,choice);if(p.view.DirectSeen!=was&&p.samples!=null)p.samples.Add(__result,p.view.LastDirectRoute);}catch(Exception ex){p.Fail(ex);}
    }
    static void Back(ObjectPool __instance,GameObject obj){
        Plugin p=instance;if(!p||p.view==null)return;
        try{if(p.samples!=null)p.samples.Recycle(obj,p.view);p.view.NativeReturn(__instance.Prefab,obj);}catch(Exception ex){p.Fail(ex);}
    }
    void OriginReset(){if(view!=null)try{view.ShiftOrigin(FloatingOrigin.cameraPosition);}catch(Exception ex){Fail(ex);}}
    void StartSession(){
        string folder=Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
        if(cardShader==null){cardShader=new SpriteShader();cardShader.Open(Path.Combine(folder,"navalfx_card.bundle"),BundleInfo.Crc);}
        Shader shader=cardShader.Program;
        if(!shader||!shader.isSupported)throw new NotSupportedException("Unlit/Transparent unavailable");
        string artRoot=Path.Combine(folder,"Art");int t=Tier.Select(artRoot,tile.Value);
        if(t==0)throw new FileNotFoundException("No complete NavalFX art layout: install ONE FULL Low or HQ ZIP; all native");
        string tierDir=Path.Combine(artRoot,t.ToString());
        LogInfo("NavalFX active art: "+t+" px per frame, "+(t==512?"HQ":"Low")+"; requested="+tile.Value);
        #if WOTS_DEVELOPER_LOG
        Action<string> diagnostics=delegate(string s){LogInfo(s);};
#else
        Action<string> diagnostics=null;
#endif
        art=new Art(tierDir,t,shader,diagnostics);
        bool wantVol=volumetricCfg.Value&&cardShader.Volume!=null;
        bool wantWater=waterCfg.Value&&cardShader.Water!=null;
        bool wantMuzzle=gunTap&&muzzleCfg.Value;
        if(wantMuzzle){
            four=new FourWarm(Path.Combine(Path.Combine(folder,"Cache1"),t.ToString()),t);
            optional=new HotResidency(Path.Combine(Path.Combine(folder,"Cache4_3c"),t.ToString()),t);
        }
        for(int id=0;id<volumes.Length;id++){
            if(id==8||id==9||Art.IsMuzzle(id))continue; // no airplane data or legacy C5 muzzle volumes
            if(Art.IsWater(id)?wantWater:wantVol)volumes[id]=new VolumeArt(tierDir,t,diagnostics,id);
        }
        waveQueryFailed=false;
        view=new Visuals(art,0,0,0,Surface,diagnostics,volumes[2],wantVol?cardShader.Volume:null,SceneLighting);
        view.HullRoots=delegate(System.Collections.Generic.List<Transform> list){
            var manager=EngagementManager.instance;
            if(!manager||manager.allSeaUnits==null)return;
            foreach(var unit in manager.allSeaUnits){if(!unit)continue;var ship=(unit as UnitSea)??unit.unitSea;if(ship&&ship.isActiveAndEnabled)list.Add(ship.transform);}
        };
        view.UseStyles(MuzzleStyleApi.policy,null);view.UsePlumes(null,VisualWind);view.BindBanks(four,optional);view.SetNativeOnly(guard.Native);
        if(wantWater)view.UseWater(volumes[0],volumes[1],cardShader.Water);
        view.UseFamilies(volumes);
        #if WOTS_DEVELOPER_LOG
        samples=new HitProbe(delegate(string s){LogInfo(s);});
#else
        samples=null;
#endif
        prewarmed=false;
        LogInfo("WotsCombatFX cache4_4: four paired Cache1 variants by instance; hot-empty-skip loaded only on request; bounded packed pages, original on miss; grow on demand; aircraft water and torpedo-hit plumes native; independent draw; realtime frame guard active.");
    }
    void LateUpdate(){
        if(disabled)return;
        try{
            if(Input.GetKey(KeyCode.LeftControl)&&Input.GetKey(KeyCode.LeftShift)&&Input.GetKeyDown(KeyCode.F11)){
                paused=!paused;LogInfo("Temporary WotsCombatFX "+(paused?"OFF":"ON"));}
            if(paused||!enabledCfg.Value){guard.Break();if(view!=null)End();return;}
            if(!ThirdPersonCamera.instance&&!ZoomedCamera.instance){guard.Break();if(view!=null)End();return;}
            if(!appPaused && guard.Step(System.Diagnostics.Stopwatch.GetTimestamp())){
                if(view!=null)view.SetNativeOnly(guard.Native);
                Logger.LogInfo("CombatFX frame guard: "+(guard.Native?"native fallback (<5 FPS continuously >5s)":"replacement restored (>=30 FPS continuously >=5s)"));
            }
            if(guard.Native)return;
            if(view==null)StartSession();
            bool warm=prewarm.Value;
            if(!prewarmed&&warm){
                for(int id=0;id<3;id++){
                    if(volumes[id]!=null)volumes[id].Want();else art.Want(id);
                }
                prewarmed=true;
            }
            if(prewarmed){
                bool commonSettled=true;
                for(int k=0;k<3;k++){var c=volumes[k];if(c!=null&&!c.Ready&&!c.Failed){commonSettled=false;break;}}
                if(commonSettled)for(int k=3;k<volumes.Length;k++){var c=volumes[k];if(c!=null&&!c.Ready&&!c.Failed){c.Want();break;}}
            }
            art.Pump();
            if(four!=null){
                string problem=four.Tick(art,volumes,warm);if(problem!=null)Logger.LogWarning("Cache1 four-way: "+problem);
                string error=optional.Tick(MuzzleStyleApi.policy.Current()!="1",view.HotLive,view.IdleCameras);
                if(error!=null)Logger.LogWarning("Optional hot remains unavailable; retaining Cache1: "+error);
            }else VolumeQueue.PumpGroups(volumes,null,art,warm,ref uploadCursor);
            view.Tick(Time.time);if(samples!=null)samples.Update(view);
        }catch(Exception ex){Fail(ex);}
    }
    void Pre(Camera c){
        if(view==null||guard.Native)return;try{
            var third=ThirdPersonCamera.instance;var zoom=ZoomedCamera.instance;
            bool main=(third&&third.thisCamera==c)||(zoom&&zoom.mainCamera==c);
            bool horizon=(third&&third.horizonCamera==c)||(zoom&&zoom.horizonCamera==c);
            // Only real camera references from the game; not all cameras named Main Camera or every RT.
            view.Pre(c,main,horizon,Time.time);
        }catch(Exception ex){Fail(ex);}
    }
    void Post(Camera c){if(view!=null&&!guard.Native)try{view.Post(c);}catch(Exception ex){Fail(ex);}}
    void Scene(Scene a,Scene b){MuzzleStyleApi.policy.Reset();guard.Break();End();}
    void End(){
        if(view!=null){var v=view;view=null;v.Close();LogInfo("Scene totals accepted="+v.Accepted+" cold="+v.ColdFallback+" cap="+v.BudgetFallback+" cardViews="+v.Shown+v.DirectSummary());}
        samples=null;
        for(int i=0;i<volumes.Length;i++)if(volumes[i]!=null){volumes[i].Close();volumes[i]=null;}
        if(optional!=null){optional.Close();optional=null;}if(four!=null){four.Close();four=null;}
        if(art!=null){art.Close();art=null;}prewarmed=false;
    }
    void Fail(Exception ex){disabled=true;try{End();}finally{Logger.LogWarning("WotsCombatFX suspended; native visuals retained: "+ex.Message);}}
    void OnDestroy(){Camera.onPreCull-=Pre;Camera.onPostRender-=Post;SceneManager.activeSceneChanged-=Scene;FloatingOrigin.OnReset-=OriginReset;End();
        if(cardShader!=null)cardShader.Close();if(hook!=null)hook.UnpatchSelf();if(instance==this){instance=null;MuzzleStyleApi.policy=null;}}
}
}
