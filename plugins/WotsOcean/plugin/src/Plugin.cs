using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using Ceto;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[assembly: AssemblyCopyright("Copyright (C) 2026 TsukimiYM")]

namespace WotsOcean
{
    [DefaultExecutionOrder(10000)]
    [BepInPlugin(PluginId, "WotsOcean", BuildVersion.Value)]
    [BepInIncompatibility("com.tsukimi.wots.oceanvisuallab")]
    [BepInIncompatibility("com.tsukimi.wots.ocean.stage1")]
    [BepInIncompatibility("com.tsukimi.wots.ocean.stage2")]
    [BepInIncompatibility("com.tsukimi.wots.ocean.stage2_1")]
    [BepInIncompatibility("com.tsukimi.wots.ocean.stage2_2")]
    [BepInIncompatibility("com.tsukimi.wots.ocean.v2")]
    public sealed partial class OceanPlugin : BaseUnityPlugin
    {
        const string PluginId = "com.tsukimi.wots.ocean";
        const string Native = "Ceto/OceanTopSide_Opaque";
        string AssetsPath, Status = "Starting", bundleProblem;
        AssetBundle bundle;
        Texture2D waveField;
        Shader custom; Material nativeMat;
        Material top;
        ProjectedGrid grid;
        EngagementData boundBattle;
        float next;
        int nativeDepth;
        bool started, broken, ownsTop, surfaceHooksReady, exposedTop;
        Harmony harmony;
        static OceanPlugin active;
        readonly Dictionary<Renderer, Material> rebound = new Dictionary<Renderer, Material>();
        readonly List<Renderer> expired = new List<Renderer>();
        static readonly FieldInfo Grids = typeof(ProjectedGrid).GetField("m_grids", BindingFlags.NonPublic | BindingFlags.Instance);

        void Awake()
        {
            try
            {
                Logger.LogInfo("Copyright (C) 2026 TsukimiYM | License: GPL-3.0-only + Host Application Linking Exception | Source: https://github.com/TsukimiYM/WOTS-Visuals");
                InitControls();
                var dir = Path.GetDirectoryName(Info.Location);
                AssetsPath = Path.Combine(dir,"assets");
                if (Grids==null || !SupportedDevice()) bundleProblem="Native graphics path";
                started=true;
                LogInfo("WotsOcean " + BuildVersion.Value + " initialized. Toggle panel: Ctrl+F9.");
            }
            catch(Exception e) { Trip(e); }
        }

        Shader wakeShader, mistShader;
        Texture2D wakeCurl;
        static bool SupportedDevice()
        {
            return SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 &&
                SystemInfo.graphicsShaderLevel>=50 && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
        }
        static bool WakeTextureOK(Texture2D tex)
        {
            return tex && tex.width==1024 && tex.height==1024 && tex.mipmapCount==11 && tex.format==TextureFormat.RGBA32;
        }
        bool AcquireBundle(Camera camera)
        {
            if(bundle) return true;
            if (bundleProblem!=null) return false;
            try
            {
                if(!SupportedDevice()) throw new InvalidOperationException();
                var path=Path.Combine(Path.GetDirectoryName(Info.Location),"wots_ocean_wake.bundle");
                using(var stream=File.OpenRead(path))
                using(var sha=SHA256.Create())
                {
                    if(stream.Length!=16690343L || BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=
                        "07801AC1B22A0A95CA40931F8D1DBA7D774772F2AC9CA75C9853057B476ABCD0") throw new IOException();
                    bundle=AssetBundle.LoadFromFile(path,892147018u);
                }
                if(!bundle) throw new IOException();
                const string root="Assets/WotsOceanV2/";
                custom=bundle.LoadAsset<Shader>(root+"Shaders/OceanTop.shader");
                wakeShader=bundle.LoadAsset<Shader>(root+"Shaders/WakeField.shader");
                mistShader=bundle.LoadAsset<Shader>(root+"Shaders/BlastMist.shader");
                waveField=bundle.LoadAsset<Texture2D>(root+"Textures/Wots_WaveField.png");
                wakeCurl=bundle.LoadAsset<Texture2D>(root+"Textures/Wots_WakeCurl.png");
                if(!custom || !custom.isSupported || custom.name!="WOTS/OceanTopSide_TFA" ||
                   !wakeShader || !wakeShader.isSupported || wakeShader.name!="WOTS/WakeField" ||
                   !mistShader || !mistShader.isSupported || mistShader.name!="WOTS/BlastMist" ||
                   !WakeTextureOK(waveField) || !WakeTextureOK(wakeCurl)) throw new IOException();
                var probe=new Material(custom);
                try
                {
                    foreach(string name in new[]{"Wots_WakeMap","Wots_WakeControl","Wots_WakeTint","Wots_AerialCaps","Wots_Conditions","Wots_WaveField","Wots_SurfaceTune","Wots_BlastParams"})
                        if(!probe.HasProperty(name)) throw new IOException();
                }
                finally { Destroy(probe); }
                if(!WakeRenderer.Probe(wakeShader,wakeCurl,camera)) throw new IOException();
                if(!surfaceHooksReady) InstallHooks();
                if(!surfaceHooksReady) throw new InvalidOperationException();
                if(!externalReady){ ReloadTextures(); ReloadLuts(); externalReady=true; }
                return true;
            }
            catch { QuietFallback(bundleProblem??"Graphics or assets unavailable"); return false; }
        }
        bool externalReady;
        float lastStep=float.NaN;
        void DropBundle(bool transferred)
        {
            var old=bundle; bundle=null;
            waveField=null; wakeCurl=null; wakeShader=null; mistShader=null; custom=null;
            // When another writer deliberately adopted our clone, leave the
            // assets it may still reference alive instead of breaking that material.
            try { if(old)old.Unload(!transferred); } catch { }
        }
        bool ServiceWakeFault()
        {
            var reason=WakeRenderer.TakeFault();
            if(reason==null)return false;
            QuietFallback(reason);
            return true;
        }
        void QuietFallback(string reason)
        {
            bundleProblem=reason;
            Status="Native / "+reason;
            try { ReleaseBinding(); }
            finally
            {
                DetachHooks();
                nativeDepth=0;
                ReleaseExternalAssets();
            }
        }
        void ReleaseExternalAssets()
        {
            try { ReleaseLuts(); } catch { }
            try { ReleaseTextures(); } catch { }
            externalReady=false;
        }
        string WakeGate
        {
            get { return bundleProblem ?? (broken?"faulted":Mode==0?"off":ownsTop?"ready":"waiting"); }
        }
        void FixedUpdate()
        {
            if(!started || broken || !ownsTop || nativeDepth!=0) return;
            try
            {
                var now=Time.fixedTime;
                if(now==lastStep) return;
                if(now<lastStep) { ReleaseBinding(); next=0; return; }
                lastStep=now;
                // Keep rewind isolation; native Ceto alone advances ship nodes.
            }
            catch(Exception e){Trip(e);}
        }

        void InstallHooks()
        {
            try
            {
                active=this;
                harmony=new Harmony(PluginId);
                Hook(typeof(EnvironmentManager), "SetupEnvironment", new[] { typeof(string),typeof(string) },false);
                Hook(typeof(EnvironmentManager), "SetupFog", Type.EmptyTypes,false);
                Hook(typeof(EnvironmentSwitch), "SwitchToUnderwater", new[] { typeof(bool) },true);
                Hook(typeof(ThirdPersonCamera), "ApplyPostProcessingLut", new[] { typeof(bool) },false);
                Hook(typeof(ThirdPersonCamera), "PostProcessing", new[] { typeof(bool),typeof(bool) },false);
                Hook(typeof(EngagementManager), "InitialiseEngagement", new[] { typeof(string),typeof(bool),typeof(bool) },true);
                Hook(typeof(EngagementManager), "ClearEngagementScene", Type.EmptyTypes,true);
                HookLutTransition("BlendTo", new[] { typeof(Texture),typeof(float),typeof(Action) });
                HookLutTransition("VolumesBlendTo", new[] { typeof(Texture),typeof(float) });
                Camera.onPreCull+=BeginVisualFog;
                Camera.onPostRender+=EndVisualFog;
                // This only modifies the return value for a single depth draw.
                // Never change a serialized mask or the main camera's visibility.
                var depthMask=AccessTools.Method(typeof(UnderWater),"GetOceanDepthsLayermask",new[]{typeof(OceanCameraSettings)});
                if(depthMask!=null && depthMask.ReturnType==typeof(LayerMask)){
                    harmony.Patch(depthMask,postfix:new HarmonyMethod(typeof(OceanPlugin),nameof(IncludeSurfaceModels)));
                    depthStatus="waiting";
                }
                WakeRenderer.Install(harmony);
                GunBlast.Install(harmony);
                WaterImpact.Install(harmony);
                surfaceHooksReady=true;
            }
            catch { DetachHooks(); bundleProblem="Lifecycle hooks unavailable"; }
        }
        string depthStatus="native";
        bool modelDepth=false;
        int inspect;
        static void IncludeSurfaceModels(UnderWater __instance,ref LayerMask __result)
        {
            var p=active;
            if(!p || !p.started || !p.surfaceHooksReady || p.broken || p.nativeDepth!=0 ||
                p.Mode==0 || !p.ownsTop || !p.isActiveAndEnabled || !p.top || p.top.shader!=p.custom) return;
            var ocean=Ocean.Instance;
            var rig=ThirdPersonCamera.instance;
            var view=EnvironmentSwitch.instance;
            var cam=Camera.current;
            if(!ocean || ocean.UnderWater!=__instance || !ocean.Grid || ocean.Grid.oceanTopSideMat!=p.top ||
               !rig || !cam || cam!=rig.thisCamera || !cam.isActiveAndEnabled ||
               !view || view.isUnderwater || cam.transform.position.y<ocean.level) return;
            // Kongo / Fletcher / Gato renderers are Default. Their separate
            // colliders are on the faction layers and do not supply colour.
            if(!p.modelDepth || (cam.cullingMask&1)==0){p.depthStatus="native";return;}
            __result=(LayerMask)(__result.value | 1);
            p.depthStatus="Default + native";
        }
        void DetachHooks()
        {
            surfaceHooksReady=false;

            try { Camera.onPreCull-=BeginVisualFog; } catch { }
            try { Camera.onPostRender-=EndVisualFog; } catch { }
            try { WakeRenderer.Uninstall(); } catch { }
            try { GunBlast.Uninstall(); } catch { }
            try { WaterImpact.Uninstall(); } catch { }
            if(active==this) active=null;
            var h=harmony; harmony=null;
            try { if(h!=null) h.UnpatchSelf(); } catch { }
        }
        void Hook(Type type,string name,Type[] signature,bool battle)
        {
            var method=AccessTools.Method(type,name,signature);
            if(method==null) throw new MissingMethodException(type.Name+"."+name);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(OceanPlugin),battle?"BeforeBindingTeardown":"BeforeNative"),
                finalizer:new HarmonyMethod(typeof(OceanPlugin),nameof(AfterNative)));
        }
        void HookLutTransition(string name,Type[] signature)
        {
            var method=AccessTools.Method(typeof(AmplifyColorBase),name,signature);
            if(method==null) throw new MissingMethodException("AmplifyColorBase."+name);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(OceanPlugin),nameof(BeforeLutTransition)));
        }
        static void BeforeLutTransition(AmplifyColorBase __instance)
        {
            var p=active;
            var cam=ThirdPersonCamera.instance;
            if(p==null || !p.started || p.broken || !cam || cam.postColor!=__instance) return;
            try { p.RestoreLut(); } catch(Exception e){p.Trip(e);}
        }
        static void BeforeNative() { BeginNative(false); }
        static void BeforeBindingTeardown() { BeginNative(true); }
        static void BeginNative(bool battle)
        {
            var p=active;
            if (p==null) return;
            p.nativeDepth++;
            if (!p.started || p.broken) return;
            try
            {
                if(battle) p.ReleaseBinding();
                else p.ReleaseSurface();
            }
            catch(Exception e){p.Trip(e);}
        }
        static Exception AfterNative(Exception __exception)
        {
            var p=active;
            if(p!=null)
            {
                p.nativeDepth=Math.Max(0,p.nativeDepth-1);
                p.next=0;
            }
            return __exception; // preserve the game's original exception semantics
        }

        void Update()
        {
            ServiceWakeFault();
            // Failsafe for an interrupted render with no post-render callback.
            if(!ReferenceEquals(fogOwner,null)) RestoreVisualFog();
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.F9))
            {
                var es=EventSystem.current;
                var selected=es ? es.currentSelectedGameObject : null;
                var field=selected ? selected.GetComponent<InputField>() : null;
                if (!field || !field.isFocused) { PanelOpen=!PanelOpen; if(!PanelOpen) inspect=0; }
            }
        }
        void LateUpdate()
        {
            if(ServiceWakeFault())return;
            bool sample = Time.realtimeSinceStartup >= next;
            if(sample) next = Time.realtimeSinceStartup+.25f;
            if (!started || broken || nativeDepth!=0) return;
            try { Tick(sample); } catch(Exception e) { Trip(e); }
        }
        void TickNow()
        {
            if (ServiceWakeFault() || !started || broken || nativeDepth!=0) return;
            try { Tick(true); } catch(Exception e) { Trip(e); }
        }
        bool effectiveCold;
        int liveCloud=-1;
        float liveFoam;
        ProjectedGrid yieldedGrid;
        EngagementData yieldedBattle;
        string lastDiagnostic="";
        void Tick(bool sample)
        {
            var manager=EngagementManager.instance;
            var sea=Ocean.Instance;
            if (!manager || !manager.gameObject.activeInHierarchy || manager.engagementData==null || !sea || !sea.Grid || !sea.Grid.isActiveAndEnabled || !sea.Grid.oceanTopSideMat)
            {
                ReleaseBinding();
                Status=bundleProblem==null ? "Waiting for battle ocean" : "Native fallback: "+bundleProblem;
                return;
            }
            var nextTop=sea.Grid.oceanTopSideMat;
            if (Mode==0 || bundleProblem!=null)
            {
                ReleaseBinding();
                if(sample) SeaEnvironment.Read(sea,out _,out liveCloud,out liveFoam,out lastDiagnostic);
                Status="Original / "+(bundleProblem??"off")+"\n"+lastDiagnostic; return;
            }
            var view=EnvironmentSwitch.instance;
            var cam=ThirdPersonCamera.instance;
            bool surface=view!=null && !view.isUnderwater && cam!=null && cam.thisCamera!=null &&
                cam.thisCamera.isActiveAndEnabled && cam.thisCamera.transform.position.y>=sea.level;
            if(!surface || !sea.Spectrum || sea.OceanTime==null)
            {
                ReleaseBinding();
                if(sample) SeaEnvironment.Read(sea,out _,out liveCloud,out liveFoam,out lastDiagnostic);
                Status="Original / waiting for above-water view"+"\n"+lastDiagnostic;
                return;
            }
            if(ownsTop && grid==sea.Grid && boundBattle==manager.engagementData &&
                (top!=nextTop || !top || top.shader!=custom))
            {
                yieldedGrid=grid; yieldedBattle=boundBattle;
            }
            if(yieldedGrid==sea.Grid && yieldedBattle==manager.engagementData)
            {
                ReleaseBinding(); Status="Native / another material writer";return;
            }
            yieldedGrid=null; yieldedBattle=null;
            if(!ValidOpticsInputs(sea,manager.engagementData))
            {
                ReleaseBinding(); Status="Native / invalid ocean inputs";return;
            }
            if(sample && !SupportedDevice()) { QuietFallback("Native graphics path"); return; }
            if (!top || top!=nextTop || grid!=sea.Grid || top.shader!=custom || boundBattle!=manager.engagementData)
            {
                ReleaseBinding(); sample=true;
                nextTop=sea.Grid.oceanTopSideMat;
                if (!nextTop || !nextTop.shader || nextTop.shader.name!=Native) { Status="Not taking over unknown shader"; return; }
                if(!AcquireBundle(cam.thisCamera)) { Status="Native / "+bundleProblem; return; }
                nativeMat=nextTop; grid=sea.Grid; boundBattle=manager.engagementData;
                top=new Material(nativeMat); ownsTop=true; top.shader=custom;
                top.SetFloat("_CullFace",2f); top.renderQueue=nativeMat.renderQueue;
                top.SetTexture("Wots_WaveField",waveField);
                top.SetVector("Wots_WakeControl",Vector4.zero);
                top.SetVector("Wots_WakeTint",new Vector4(1f,1f,1f,0f));
                firstSky=true;
            }
            if(sample)
            {
                bool cold;
                SeaEnvironment.Read(sea,out cold,out liveCloud,out liveFoam,out lastDiagnostic);
                effectiveCold=Mode==3 || (Mode==1 && cold);
            }

            if(!ApplyOptics(sea,effectiveCold,liveCloud)) { ReleaseBinding(); Status="Native / invalid ocean inputs"; return; }
            WakeRenderer.Bind(boundBattle,top,wakeShader,wakeCurl,effectiveCold?1f:0f,wakeCore,wakeBubbles);
            if(ServiceWakeFault())return;
            bool isNight=string.Equals(boundBattle.environmentTime,"Night",StringComparison.OrdinalIgnoreCase);
            GunBlast.Tick(sea,top,mistShader,wakeCurl,cam.thisCamera,gunBlastEnabled,blastMistEnabled,waterImpactEnabled,effectiveCold,isNight,skyW,liveSunDir,liveHorizon);
            WaterImpact.Tick(sea,waterImpactEnabled);
            grid.oceanTopSideMat=top; exposedTop=true; SyncGrid();
            if(sample) ApplySpray(manager,isNight);
            ApplyLut(effectiveCold);
            if(sample) AttachTextures(sea);
            if(sample) Status=custom.name+"  |  "+(effectiveCold?"NorthAtlantic_Cold":"Pacific_TFA")+"\n"+lastDiagnostic+
                (surfaceHooksReady?"":"\nAtmosphere and LUT unavailable; native preserved.");
        }
        void SyncGrid()
        {
            expired.Clear();
            foreach (var item in rebound) if (!item.Key || item.Key.sharedMaterial!=top) expired.Add(item.Key);
            foreach (var r in expired) rebound.Remove(r);
            var lods=Grids==null ? null : Grids.GetValue(grid) as IDictionary<int,ProjectedGrid.Grid>;
            if (lods!=null)
                foreach(var lod in lods.Values) if(lod!=null && lod.topRenderer!=null)
                    foreach(var r in lod.topRenderer) SyncRenderer(r);

        }
        void SyncOwnedOnExit()
        {
            var lods=Grids==null?null:Grids.GetValue(grid) as IDictionary<int,ProjectedGrid.Grid>;
            if(lods==null)return;
            foreach(var lod in lods.Values) if(lod!=null && lod.topRenderer!=null)
                foreach(var r in lod.topRenderer) if(r && r.sharedMaterial==top && !rebound.ContainsKey(r)) rebound[r]=nativeMat;
        }
        void SyncRenderer(Renderer r)
        {
            if(!r) return;
            var prev=r.sharedMaterial;
            if(prev==top) { if(!rebound.ContainsKey(r)) rebound[r]=nativeMat; return; }
            if (prev!=nativeMat) return;
            rebound[r]=prev; r.sharedMaterial=top;
        }
        // Release ownership before a native transition so equal native values cannot
        // accidentally be mistaken for ours. Never write native underwater baselines.
        void ReleaseSurface()
        {
            try { RestoreVisualFog(); }
            finally { RestoreLut(); }
        }
        bool TransferredTop()
        {
            return exposedTop && top && custom && top.shader!=custom;
        }
        void ReleaseBinding()
        {
            bool transferred=false;
            try { transferred=TransferredTop(); } catch { }
            try { RestoreVisualFog(); } catch { }
            try { RestoreLut(); } catch { }
            try { ReleaseOcean(transferred); }
            finally { DropBundle(transferred); }
        }
        void ReleaseOcean(bool transferred)
        {
            inspect=0;
            lastStep=float.NaN;
            try { ReleaseSpray(); } catch { }
            try { WakeRenderer.Release(); } catch { }
            try { GunBlast.Release(); } catch { }
            try { WaterImpact.Release(); } catch { }
            try { DetachTextures(); } catch { }
            RestoreOwnedOcean(transferred);
        }
        void RestoreOwnedOcean(bool transferred)
        {
            if(!ownsTop) return;
            try
            {
                if(transferred)
                {
                    // The other writer kept our material object but changed its
                    // shader. Do not rebind renderers or destroy the adopted clone.
                    return;
                }
                // Newly-created LODs may share our clone before LateUpdate.
                try { if(grid && top) SyncOwnedOnExit(); } catch { }
                foreach(var item in rebound)
                    try { if(item.Key && item.Value && item.Key.sharedMaterial==top) item.Key.sharedMaterial=item.Value; }
                    catch { }
                try { if(grid && grid.oceanTopSideMat==top) grid.oceanTopSideMat=nativeMat; } catch { }
                try { if(top)Destroy(top); } catch { }
            }
            finally
            {
                rebound.Clear(); expired.Clear();
                top=null; nativeMat=null; grid=null; boundBattle=null; ownsTop=exposedTop=false;
            }
        }
        void Trip(Exception error)
        {
            broken=true;
            Status="Disabled (restart required): "+error.Message;
            LogError(error);
            try { ReleaseBinding(); } catch(Exception e){LogError(e);}
        }
        void OnGUI()
        {
            if(!PanelOpen) return;
            try { DrawPanel(); } catch(ExitGUIException){throw;} catch(Exception e){PanelOpen=false;Trip(e);}
        }
        void OnEnable(){ if(started && !broken) { bundleProblem=Grids!=null && SupportedDevice()?null:"Native graphics path"; next=0; } }
        void OnDisable()
        {
            try { ReleaseBinding(); }
            finally
            {
                DetachHooks(); nativeDepth=0; yieldedGrid=null; yieldedBattle=null;
                ReleaseExternalAssets();
            }
        }
        void OnDestroy(){ OnDisable(); }
    }
}
