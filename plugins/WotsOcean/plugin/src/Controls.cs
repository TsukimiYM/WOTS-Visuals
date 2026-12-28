using System;
using BepInEx.Configuration;
using UnityEngine;
namespace WotsOcean {
 partial class OceanPlugin {
    const int Swell=0,Rough=1,Sun=2,DeepR=3,DeepG=4,DeepB=5,Gain=6,Opacity=7,Air=8,Warm=9,HorizonR=10,HorizonG=11,HorizonB=12;
    static readonly string[] labels={"Swell","Roughness bias","Sun reflection","Deep R","Deep G","Deep B","Foam gain trim","Foam opacity","High altitude air","Twilight strength","Horizon R","Horizon G","Horizon B","Water clarity"};
    static readonly float[] lo={.5f,-.03f,0,0,.05f,.10f,0,0,.45f,0,.50f,.36f,.25f,.55f}, hi={1.4f,.06f,1.4f,.14f,.24f,.34f,1.5f,.85f,1,1,.98f,.78f,.68f,1.55f};
    static readonly string[] regions={"Pacific_TFA","NorthAtlantic_Cold"}, modes={"Vanilla / off","Auto region","Pacific","Atlantic"};
    readonly float[][] paramsByRegion={new float[labels.Length],new float[labels.Length]};
    readonly ConfigEntry<float>[,] settings=new ConfigEntry<float>[2,labels.Length];
    readonly ConfigEntry<string>[] lookSettings=new ConfigEntry<string>[2];
    static readonly string[] lookNames={"A Natural","B Crisp","C Swell"};
    ConfigEntry<int> modeSetting;
    ConfigEntry<float> clearFogSetting;
    float clearFog=.22f;
    float wakeCore=.80f,wakeBubbles=1f;
    ConfigEntry<float> wakeCoreSetting,wakeBubbleSetting;
    bool gunBlastEnabled=true,blastMistEnabled=true,waterImpactEnabled=true;
    ConfigEntry<bool> gunBlastSetting,blastMistSetting,waterImpactSetting;
    int Mode;
    bool PanelOpen;
    string notice="";
    Rect bounds=new Rect(24,30,580,610);
    Vector2 scroll;
    readonly bool[] opened={true,false,false,false,false};
    static readonly string[] groups={"Water and optics","Natural foam","Air and twilight reflection","Foam textures","3D LUT"};
    void InitControls(){
        bool old=Config.SaveOnConfigSet;Config.SaveOnConfigSet=false;
        try{
            modeSetting=Config.Bind("Ocean","Mode",1,"0 off, 1 auto region, 2 Pacific, 3 Atlantic");
            clearFogSetting=Config.Bind("Ocean","Clear day fog density",.22f,"Visual fog multiplier for clear daylight, 0.12 to 1. Scattered uses 75% of the reduction.");
            clearFog=Good(clearFogSetting.Value)?Mathf.Clamp(clearFogSetting.Value,.12f,1f):.22f;
            Mode=Mathf.Clamp(modeSetting.Value,0,3);
            for(int r=0;r<2;r++)for(int i=0;i<labels.Length;i++){
                var e=Config.Bind(regions[r],labels[i],defaults[r][i],labels[i]+" (local visual parameter)");
                settings[r,i]=e;paramsByRegion[r][i]=Good(e.Value)?Mathf.Clamp(e.Value,lo[i],hi[i]):defaults[r][i];
            }
            for(int r=0;r<2;r++){
                lookSettings[r]=Config.Bind(regions[r],"Sea looks 1-8",DefaultLooks,
                    "One letter per sea state from 1 to 8. A Natural, B Crisp, C Swell.");
                seaLooks[r]=ReadLooks(lookSettings[r].Value);
            }
            // Upgrade only untouched prior default triplets, in memory until Save.
            UpgradePacificDeep(paramsByRegion[0]);
            UpgradeAtlanticDeep(paramsByRegion[1]);
            wakeCoreSetting=Config.Bind("Ship wake","White core",.80f,"Ship surface foam only.");
            wakeBubbleSetting=Config.Bind("Ship wake","Bubbles",1f,"Subsurface bubble intensity.");
            wakeCore=Good(wakeCoreSetting.Value)?Mathf.Clamp01(wakeCoreSetting.Value):.80f;
            wakeBubbles=Good(wakeBubbleSetting.Value)?Mathf.Clamp01(wakeBubbleSetting.Value):1f;
            gunBlastSetting=Config.Bind("Gun blast","Enabled",true,"Muzzle blast shock ripples, scoured spindrift, and flash reflections on the sea surface.");
            blastMistSetting=Config.Bind("Gun blast","Skimming mist",true,"Thin, physically-lit, wind-drifting sea spray mist lifted by muzzle blast.");
            waterImpactSetting=Config.Bind("Shell impacts","Enabled",true,"Expanding gravity ripples, lacy foam collar, and regional subsurface bubble boil for shell/bomb/depth-charge water impacts.");
            gunBlastEnabled=gunBlastSetting.Value;
            blastMistEnabled=blastMistSetting.Value;
            waterImpactEnabled=waterImpactSetting.Value;
            InitLutControls();
        }finally{Config.SaveOnConfigSet=old;}
    }
    void SaveControls(){
        bool old=Config.SaveOnConfigSet;Config.SaveOnConfigSet=false;
        try{for(int r=0;r<2;r++)lookSettings[r].Value=seaLooks[r];wakeCoreSetting.Value=wakeCore;wakeBubbleSetting.Value=wakeBubbles;gunBlastSetting.Value=gunBlastEnabled;blastMistSetting.Value=blastMistEnabled;waterImpactSetting.Value=waterImpactEnabled;clearFogSetting.Value=clearFog;modeSetting.Value=Mode;for(int r=0;r<2;r++)for(int i=0;i<labels.Length;i++)settings[r,i].Value=paramsByRegion[r][i]; SaveLutControls(); Config.Save();notice="Saved WotsOcean settings.";}
        finally{Config.SaveOnConfigSet=old;}
    }
    static readonly string[] viewModes={"Water","Depth","Grab"};
    // CombatFX owns this battle-only choice. Bind once per loaded assembly, only while the panel is open.
    static readonly string[] muzzleKeys={"4-3a","1","random"}, muzzleLabels={"4-3a","1","Random"};
    System.Reflection.Assembly muzzleAssembly;
    Func<bool> canSwitch;
    Func<string> getMuzzle;
    Func<string,bool> setMuzzle;
    int muzzleIndex=-1;
    int ReadMuzzle(){
        try{
            BepInEx.PluginInfo plugin;
            if(!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.tsukimi.wots.navalfx.v9",out plugin)
                || plugin==null || plugin.Instance==null)return -1;
            var assembly=plugin.Instance.GetType().Assembly;
            if(assembly!=muzzleAssembly){
                muzzleAssembly=assembly;
                canSwitch=null;
                var api=assembly.GetType("Tsukimi.NavalFX.MuzzleStyleApi",false);
                if(api==null || (int)api.GetProperty("ApiVersion").GetValue(null,null)!=2)return -1;
                getMuzzle=(Func<string>)Delegate.CreateDelegate(typeof(Func<string>),api.GetMethod("GetMode"));
                setMuzzle=(Func<string,bool>)Delegate.CreateDelegate(typeof(Func<string,bool>),api.GetMethod("TrySetMode"));
                canSwitch=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),api.GetProperty("CanSwitch").GetGetMethod());
            }
            return canSwitch!=null && canSwitch()?Array.IndexOf(muzzleKeys,getMuzzle()):-1;
        }catch(Exception){return -1;} // Optional API failures must not trip the ocean renderer.
    }
    void DrawMuzzle(){
        // Keep the same controls through input and repaint.
        if(Event.current.type==EventType.Layout)muzzleIndex=ReadMuzzle();
        if(muzzleIndex<0)return;
        GUILayout.BeginHorizontal();
        GUILayout.Label("CombatFX muzzle flash",GUILayout.Width(155));
        int next=GUILayout.Toolbar(muzzleIndex,muzzleLabels);
        GUILayout.EndHorizontal();
        if(next<0 || next==muzzleIndex)return;
        try{
            if(setMuzzle(muzzleKeys[next])){
                muzzleIndex=next;
                notice="CombatFX applies to new shots in this battle only.";
                return;
            }
        }catch(Exception){}
        notice="CombatFX could not switch the muzzle flash.";
    }
    void DrawPanel(){
        bounds.width=Mathf.Min(590,Screen.width-8);bounds.height=Mathf.Min(650,Screen.height-8);
        bounds.x=Mathf.Clamp(bounds.x,0,Screen.width-bounds.width);bounds.y=Mathf.Clamp(bounds.y,0,Screen.height-bounds.height);
        bounds=GUILayout.Window(0x574F5432,bounds,Window,"WotsOcean " + BuildVersion.Value);
    }
    void Window(int id){
        GUILayout.Label(Status); if(ownsTop)GUILayout.Label(string.Format("Sea {0:F3} | roughness {1:F3} | gain {2:F3} | air {3:F2} | dusk W {4:F2} | sun {5:F2} | grade fix {6:F2}",seaWeight,rough,gain,air,skyW,sun,gradeFix));
        GUILayout.Label(LutStatus);
        int m=GUILayout.Toolbar(Mode,modes);if(m!=Mode){Mode=m;TickNow();}
        int r=Mode==3||(Mode==1&&effectiveCold)?1:0;
        GUILayout.BeginHorizontal();GUILayout.Label("Edit "+regions[r]);
        if(GUILayout.Button("Reset sliders")){Array.Copy(defaults[r],paramsByRegion[r],labels.Length);TickNow();}
        if(GUILayout.Button("Save settings"))SaveControls();
        if(GUILayout.Button("Close")){inspect=0;PanelOpen=false;}
        GUILayout.EndHorizontal();if(notice!="")GUILayout.Label(notice);
        bool live=ownsTop && boundBattle!=null && Mode!=0;
        int state=live?boundBattle.currentSeaState:1;
        GUILayout.BeginHorizontal();
        GUILayout.Label(live?"Sea "+(SeaIndex(state)+1)+" only":"No battle",GUILayout.Width(95));
        bool gui=GUI.enabled;
        GUI.enabled=gui && live;
        int current=LookCodes.IndexOf(seaLooks[r][SeaIndex(state)]);
        int local=GUILayout.Toolbar(live?current:-1,lookNames);
        GUI.enabled=gui;
        if(live && local>=0 && local!=current){
            ChooseLook(r,state,local,false);TickNow();notice="Sea "+(SeaIndex(state)+1)+" changed. Save settings to keep.";
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("All seas",GUILayout.Width(95));
        int whole=GUILayout.Toolbar(-1,lookNames);
        if(whole>=0){
            ChooseLook(r,state,whole,true);TickNow();notice="All sea states in "+regions[r]+" changed. Save settings to keep.";
        }
        GUILayout.EndHorizontal();
        GUILayout.Label("Sea 1-8: "+seaLooks[r]+"    |    "+regions[r]+"    |    A Natural / B Crisp / C Swell");
        scroll=GUILayout.BeginScrollView(scroll);
        GUILayout.BeginHorizontal();
        modelDepth=GUILayout.Toggle(modelDepth,"Model depth (test)");
        sprayEnabled=GUILayout.Toggle(sprayEnabled,"Spray shading");
        GUILayout.Label("Pass: "+depthStatus);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        bool nextBlast=GUILayout.Toggle(gunBlastEnabled,"Gun blast on water");
        bool mistGui=GUI.enabled;
        GUI.enabled=mistGui && nextBlast;
        bool nextMist=GUILayout.Toggle(blastMistEnabled,"Blast sea mist");
        GUI.enabled=mistGui;
        bool nextImpact=GUILayout.Toggle(waterImpactEnabled,"Shell impacts on water");
        if(nextBlast!=gunBlastEnabled || nextMist!=blastMistEnabled || nextImpact!=waterImpactEnabled){gunBlastEnabled=nextBlast;blastMistEnabled=nextMist;waterImpactEnabled=nextImpact;TickNow();}
        GUILayout.EndHorizontal();
        DrawMuzzle();
        int viewMode=inspect & 3;
        bool noCaps=(inspect & 4)!=0;
        bool noGlint=(inspect & 8)!=0;
        bool noCrest=(inspect & 16)!=0;
        GUILayout.BeginHorizontal();
        viewMode=GUILayout.Toolbar(viewMode,viewModes);
        noCaps=GUILayout.Toggle(noCaps,"No caps");
        noGlint=GUILayout.Toggle(noGlint,"No glint");
        noCrest=GUILayout.Toggle(noCrest,"No crest");
        GUILayout.EndHorizontal();
        int nextInspect=viewMode | (noCaps?4:0) | (noGlint?8:0) | (noCrest?16:0);
        if(nextInspect!=inspect){inspect=nextInspect;TickNow();}
        GUILayout.BeginHorizontal();
        GUILayout.Label("Water clarity",GUILayout.Width(145));
        paramsByRegion[r][Clarity]=GUILayout.HorizontalSlider(paramsByRegion[r][Clarity],lo[Clarity],hi[Clarity]);
        GUILayout.Label(paramsByRegion[r][Clarity].ToString("F2"),GUILayout.Width(54));
        if(GUILayout.Button("Default"))paramsByRegion[r][Clarity]=1;
        GUILayout.EndHorizontal();
        GUILayout.Label("Ship wake: white core "+wakeCore.ToString("F2"));
        wakeCore=GUILayout.HorizontalSlider(wakeCore,0f,1f);
        GUILayout.Label("Ship wake: bubbles "+wakeBubbles.ToString("F2"));
        wakeBubbles=GUILayout.HorizontalSlider(wakeBubbles,0f,1f);
        for(int g=0;g<groups.Length;g++){
            if(GUILayout.Button((opened[g]?"[-] ":"[+] ")+groups[g]))opened[g]=!opened[g];
            if(!opened[g])continue;
            if(g==3){GUILayout.Label(TextureStatus); if(GUILayout.Button("Reload two foam PNGs")){ReloadTextures();TickNow();} if(GUILayout.Button("Use native detail textures")){DefaultTextures();TickNow();}continue;}
            if(g==4){DrawLutControls();continue;}
            if(g==2){
                GUILayout.BeginHorizontal();
                GUILayout.Label("Clear day fog (global)",GUILayout.Width(154));
                clearFog=GUILayout.HorizontalSlider(clearFog,.12f,1f);
                GUILayout.Label(clearFog.ToString("F3"),GUILayout.Width(54));
                if(GUILayout.Button("Default"))clearFog=.22f;
                GUILayout.EndHorizontal();
                if(ownsTop)GUILayout.Label(string.Format("Last main camera fog x{0:F3} (1 = native). Shared by both regions.",renderedFog));
            }
            int start=g==0?0:g==1?Gain:Air,end=g==0?Gain:g==1?Air:Clarity;
            for(int i=start;i<end;i++){
                GUILayout.BeginHorizontal(); GUILayout.Label(i==Air?"Twilight altitude air":labels[i],GUILayout.Width(145));
                paramsByRegion[r][i]=GUILayout.HorizontalSlider(paramsByRegion[r][i],lo[i],hi[i]);
                GUILayout.Label(paramsByRegion[r][i].ToString("F3"),GUILayout.Width(54)); GUILayout.EndHorizontal();
            }
        }
        GUILayout.EndScrollView();
        GUILayout.Label(WakeRenderer.Diagnostic(WakeGate));
        GUI.DragWindow(new Rect(0,0,bounds.width,20));
    }
 }
}
