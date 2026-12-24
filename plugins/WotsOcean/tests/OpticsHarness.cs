// Compile ONLY with src/Optics.cs, src/WaterLook.cs, and src/VisualFog.cs. No Unity simulation.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine {
 public class Object {public static implicit operator bool(Object o){return o!=null;}}
 public struct Vector2 {public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}public static Vector2 right{get{return new Vector2(1,0);}}public float sqrMagnitude{get{return x*x+y*y;}}public Vector2 normalized{get{float f=(float)Math.Sqrt(sqrMagnitude);return new Vector2(x/f,y/f);}}}
 public struct Vector3 {public float x,y,z; public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}public static Vector3 up{get{return new Vector3(0,1,0);}}public static Vector3 zero{get{return new Vector3();}}public float sqrMagnitude{get{return x*x+y*y+z*z;}}public Vector3 normalized{get{float f=(float)Math.Sqrt(sqrMagnitude);return new Vector3(x/f,y/f,z/f);}}public static Vector3 operator -(Vector3 a){return new Vector3(-a.x,-a.y,-a.z);}}
 public struct Vector4{public float x,y,z,w;public Vector4(float x,float y,float z,float w){this.x=x;this.y=y;this.z=z;this.w=w;}}
 public struct Color{public Vector4 v;public Color(float r,float g,float b,float a){v=new Vector4(r,g,b,a);}}
 public class Mat:Object{public object shader=new object();public Dictionary<string,float> f=new Dictionary<string,float>();public Dictionary<string,Vector4> v=new Dictionary<string,Vector4>();public void SetFloat(string k,float n){f[k]=n;}public void SetColor(string k,Color c){v[k]=c.v;}public void SetVector(string k,Vector4 n){v[k]=n;}}
 public static class Mathf{public static float Max(float a,float b){return Math.Max(a,b);}public static float Clamp01(float v){return Clamp(v,0,1);}public static float Clamp(float v,float l,float h){return Math.Min(h,Math.Max(l,v));}public static int Clamp(int v,int l,int h){return Math.Min(h,Math.Max(l,v));}public static float Pow(float v,float p){return (float)Math.Pow(v,p);}public static float Lerp(float a,float b,float t){return a+(b-a)*Clamp01(t);}public static float MoveTowards(float v,float g,float step){return v+Math.Sign(g-v)*Math.Min(Math.Abs(g-v),step);}}
 public static class Time{public static float unscaledDeltaTime=.016f;}
 public class Light:Object{public bool isActiveAndEnabled=true;public Light transform{get{return this;}}public Vector3 forward=new Vector3(-1,0,0);}
}
namespace Ceto{class Ocean:UnityEngine.Object{public static Ocean Instance;public Grid Grid=new Grid();public float level=0;public Spectrum Spectrum=new Spectrum();public Clock OceanTime=new Clock(); public Vector3 WindDirVector=new Vector3(-3,0,4);}class Spectrum{public Vector4 GridSizes=new Vector4(1372,392,28,4);public float gridScale=.1f;public float waveSpeed=2,foamAmount; public bool disableFoam;}class Clock{public float Now=3;}}
class EnvironmentManager:UnityEngine.Object{public static EnvironmentManager instance=new EnvironmentManager();public Light primaryLight=new Light();}
namespace UnityEngine.SceneManagement{
 public class Scene{}
 public static class SceneManager{public static Scene active=new Scene(); public static Scene GetActiveScene(){return active;}}
}
namespace UnityEngine{
 public class Camera:Object{public bool isActiveAndEnabled=true; public Camera transform{get{return this;}} public Vector3 position=new Vector3(0,74.2f,0);}
 public enum FogMode{Linear,ExponentialSquared}
 public static class RenderSettings{public static float fogDensity=1; public static bool fog=true; public static FogMode fogMode=FogMode.ExponentialSquared;}
}
class Grid:UnityEngine.Object{public Mat oceanTopSideMat;}
class ThirdPersonCamera:UnityEngine.Object{public static ThirdPersonCamera instance=new ThirdPersonCamera(); public Camera thisCamera=new Camera(),horizonCamera=new Camera();}
class EngagementManager:UnityEngine.Object{public static EngagementManager instance=new EngagementManager(); public EngagementData engagementData; public EngagementManager gameObject{get{return this;}} public bool activeInHierarchy=true;}
class EnvironmentSwitch:UnityEngine.Object{public static EnvironmentSwitch instance=new EnvironmentSwitch();public bool isUnderwater; public float surfaceFogDensity=1;}
class EngagementData{public bool isStorm;public float currentVisibilityModifier=.45f;public string environmentWeather="Clear";public int currentSeaState; public string environmentTime="Day"; public bool isRaining=false,isSnowing=false;}
namespace WotsOcean{partial class OceanPlugin{
 const int Swell=0,Rough=1,Sun=2,DeepR=3,DeepG=4,DeepB=5,Gain=6,Opacity=7,Air=8,Warm=9,HorizonR=10,HorizonG=11,HorizonB=12;
 int inspect=0;
 readonly float[][] paramsByRegion={(float[])defaults[0].Clone(),(float[])defaults[1].Clone()};
 float DaylightGradeWeight(bool cold){return cold?1f:.75f;}
 Mat top=new Mat();EngagementData boundBattle=new EngagementData();
 Grid grid;object custom;float clearFog=.22f;int Mode=1,nativeDepth=0;
 bool started=true,broken=false,isActiveAndEnabled=true,ownsTop=true,surfaceHooksReady=true;
 void Trip(Exception e){throw e;}
 void TestFog(Ceto.Ocean ocean){
    Ceto.Ocean.Instance=ocean; grid=ocean.Grid; grid.oceanTopSideMat=top;custom=top.shader;
    var rig=ThirdPersonCamera.instance;
    var b=boundBattle;
    EngagementManager.instance.engagementData=b;
    Camera cam=rig.thisCamera,aux=new Camera();
    BeginVisualFog(aux);Near(RenderSettings.fogDensity,1);
    foreach(var view in new[]{cam,rig.horizonCamera}){
        BeginVisualFog(view);Near(RenderSettings.fogDensity,.22f);
        BeginVisualFog(aux);EndVisualFog(aux);Near(RenderSettings.fogDensity,.22f);
        EndVisualFog(view);Near(RenderSettings.fogDensity,1);
    }
    for(int i=0;i<100;i++){BeginVisualFog(cam);EndVisualFog(cam);}
    Near(RenderSettings.fogDensity,1);
    Near(renderedFog,.22f);
    b.environmentWeather="Scattered";Near(DayFogFactor(b),.415f);
    foreach(string s in new[]{"Broken","Overcast","unknown",null}){b.environmentWeather=s;Near(DayFogFactor(b),1);}
    b.environmentWeather="Clear";
    foreach(string s in new[]{"Night","Dawn","Dusk",null}){b.environmentTime=s;Near(DayFogFactor(b),1);}
    b.environmentTime="Day";
    foreach(float v in new[]{0,.30f,float.NaN,float.PositiveInfinity}){b.currentVisibilityModifier=v;Near(DayFogFactor(b),1);}
    b.currentVisibilityModifier=.35f;Near(DayFogFactor(b),.61f);b.currentVisibilityModifier=.45f;
    b.isStorm=true;Near(DayFogFactor(b),1);b.isStorm=false;
    b.isSnowing=true;Near(DayFogFactor(b),1);b.isSnowing=false;
    b.isRaining=true;Near(DayFogFactor(b),1);b.isRaining=false;
    Mode=0;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);Mode=1;
    nativeDepth=1;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);nativeDepth=0;
    EnvironmentSwitch.instance.isUnderwater=true;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);
    EnvironmentSwitch.instance.isUnderwater=false;
    RenderSettings.fog=false;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);RenderSettings.fog=true;Near(renderedFog,1);
    RenderSettings.fogMode=FogMode.Linear;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);RenderSettings.fogMode=FogMode.ExponentialSquared;
    BeginVisualFog(cam);RestoreVisualFog();Near(RenderSettings.fogDensity,1);
    BeginVisualFog(cam);RenderSettings.fogDensity=.73f;EndVisualFog(cam);Near(RenderSettings.fogDensity,.73f);
    BeginVisualFog(cam);Near(RenderSettings.fogDensity,.73f);RenderSettings.fogDensity=1;
    BeginVisualFog(cam);UnityEngine.SceneManagement.SceneManager.active=new UnityEngine.SceneManagement.Scene();
    EndVisualFog(cam);Near(RenderSettings.fogDensity,.22f);RenderSettings.fogDensity=1;
    foreach(float setting in new[]{.12f,.22f,.35f,.52f,1f}){
       clearFog=setting; BeginVisualFog(cam);Near(RenderSettings.fogDensity,setting);
       EndVisualFog(cam);Near(RenderSettings.fogDensity,1);
    }
    clearFog=1;BeginVisualFog(cam);Near(RenderSettings.fogDensity,1);clearFog=.22f;
 }
 static int n;static void Near(float a,float b){if(Math.Abs(a-b)>.00011f||float.IsNaN(a))throw new Exception("Expected "+b+" got "+a);n++;}
 void TestFoamAndDefaults(Ceto.Ocean o){
   // Verify untouched N16G/N15/N14 default upgrades do not overwrite custom RGB values.
   foreach(var oldPac in new[]{new[]{.026f,.116f,.225f}, new[]{.045f,.122f,.205f}, new[]{.042f,.145f,.245f}}){
     for(int changed=-1;changed<3;changed++){
       var saved=(float[])defaults[0].Clone();
       System.Array.Copy(oldPac,0,saved,DeepR,3);
       if(changed>=0)saved[DeepR+changed]+=.001f;
       var before=(float[])saved.Clone(); UpgradePacificDeep(saved);
       for(int i=DeepR;i<=DeepB;i++)
         Near(saved[i],changed==-1?defaults[0][i]:before[i]);
     }
   }
   foreach(var oldAtl in new[]{new[]{.075f,.135f,.172f}, new[]{.063f,.139f,.184f}, new[]{.056f,.148f,.202f}}){
     var saved=(float[])defaults[1].Clone();
     System.Array.Copy(oldAtl,0,saved,DeepR,3);
     UpgradeAtlanticDeep(saved);
     for(int i=DeepR;i<=DeepB;i++) Near(saved[i],defaults[1][i]);
   }
   for(int region=0;region<2;region++){
     bool cold=region==1;
     float opacity=paramsByRegion[region][Opacity];
     for(int i=0;i<=8;i++){
         boundBattle.currentSeaState=i;ApplyOptics(o,cold,0);
         Near(top.v["Wots_Clarity"].w,cold?116:142);
         Near(top.v["Wots_CrestLight"].w,cold?.24f:.30f);
         Near(top.v["Wots_Aeration"].x,airBreak[i].x);
         Near(top.v["Wots_SeaAir"].w,0);Near(top.v["Wots_SeaAir"].z,cold?.82f:.84f);
         Near(seaWeight,FoamBand(1,8,i));
     }
     paramsByRegion[region][Clarity]=.55f; ApplyOptics(o,cold,0);
     Near(top.v["Wots_Clarity"].w,.55f*(cold?116:142));
     paramsByRegion[region][Clarity]=1.55f; ApplyOptics(o,cold,0);
     Near(top.v["Wots_Clarity"].w,1.55f*(cold?116:142));
     paramsByRegion[region][Clarity]=1f;
     o.Spectrum.foamAmount=4.2f;
     for(int state=0;state<=2;state++){
      boundBattle.currentSeaState=state;
      if(!ValidOpticsInputs(o,boundBattle)||!ApplyOptics(o,cold,0))throw new Exception("Calm state refused");
      Near(top.f["Wots_FoamGain"],0);
     }
     boundBattle.currentSeaState=5;o.Spectrum.foamAmount=2f;
     ApplyOptics(o,cold,0);Near(gain,1.08f);
     boundBattle.currentSeaState=8;o.Spectrum.foamAmount=2f;
     ApplyOptics(o,cold,0);Near(gain,1.04f);
     boundBattle.currentSeaState=8;o.Spectrum.foamAmount=4.2f;
     paramsByRegion[region][Gain]=1.50f;
     paramsByRegion[region][Opacity]=.85f;ApplyOptics(o,cold,0);Near(gain,.897f);Near(top.f["Wots_FoamOpacity"],.7735f);
     paramsByRegion[region][Opacity]=opacity;
     paramsByRegion[region][Gain]=1f;ApplyOptics(o,cold,0);Near(gain,.78f);
   }
   boundBattle.currentSeaState=-1;
   if(ValidOpticsInputs(o,boundBattle))throw new Exception("Invalid sea state passed the load gate");n++;
 }
 void TestLooksAndNight(){
   if(ReadLooks(null)!=DefaultLooks || ReadLooks("")!=DefaultLooks ||
      ReadLooks("AABCRABX")!=DefaultLooks || ReadLooks("bbcaabrc")!="BBCAABAC")
      throw new Exception("Invalid preset row or R migration");n+=4;
   ChooseLook(0,2,1,false);ChooseLook(1,8,2,false);ChooseLook(0,0,2,false);
   if(seaLooks[0]!="CBAAAAAA" || seaLooks[1]!="AAAAAAAC")throw new Exception("Regional overlap");n+=2;
   var o=new Ceto.Ocean();o.Spectrum.foamAmount=2f;
   for(int i=0;i<2;i++) for(int state=1;state<=8;state++){
       bool cold=i==1;
       boundBattle.currentSeaState=state;
       boundBattle.environmentTime="Day";
       ChooseLook(i,state,0,true); ApplyOptics(o,cold,0);
       float roughA=rough, sunA=sun, reflA=top.v["Wots_SurfaceTune"].y, waveA=top.v["Wots_SurfaceTune"].x;
       ChooseLook(i,state,1,true); ApplyOptics(o,cold,0);
       float roughB=rough, sunB=sun, reflB=top.v["Wots_SurfaceTune"].y, waveB=top.v["Wots_SurfaceTune"].x;
       ChooseLook(i,state,2,true); ApplyOptics(o,cold,0);
       float roughC=rough, sunC=sun, reflC=top.v["Wots_SurfaceTune"].y, waveC=top.v["Wots_SurfaceTune"].x;
       // Distinct monotonic ordering across B (Crisp) / A (Natural) / C (Swell) at ALL sea states.
       if(!(roughB < roughA && roughA < roughC)) throw new Exception("Roughness preset separation");
       if(!(sunB > sunA && sunA > sunC)) throw new Exception("Sun preset separation");
       if(!(reflB > reflA && reflA > reflC)) throw new Exception("Reflection preset separation");
       if(!(waveB > waveA && waveA > waveC)) throw new Exception("Wavelet preset separation");
       n+=4;
       // Night keeps Blockbuster plum neutralizer active and proportional foam opacity.
       boundBattle.environmentTime="Night";
       ChooseLook(i,state,0,true); ApplyOptics(o,cold,0);
       Near(top.v["Wots_Conditions"].y,1f);
       Near(gradeFix,cold?1f:.75f);
       Near(top.v["Wots_Grade"].x,cold?1f:.75f);
       Near(top.v["Wots_CrestLight"].w,0f);
       Near(top.v["Wots_Froth"].x,.90f);
       Near(top.f["Wots_FoamOpacity"],paramsByRegion[i][Opacity]*.88f);
   }
 }
 static void Main(){
   try {
   new OceanPlugin().TestLooksAndNight();
   var p=new OceanPlugin();var o=new Ceto.Ocean();p.TestFog(o);p.TestFoamAndDefaults(o);
   o.Spectrum.gridScale=0;if(p.ApplyOptics(o,true,0))throw new Exception("Invalid grid scale");n++;o.Spectrum.gridScale=.1f;
   p.boundBattle.currentSeaState=5;p.boundBattle.environmentTime="Day";
   p.inspect=4|8|16; p.ApplyOptics(o,false,0); Near(p.top.f["Wots_Inspect"],28f);
   o.Spectrum.disableFoam=true;p.ApplyOptics(o,false,0);Near(p.gain,0);
   o.OceanTime.Now=float.NaN;if(p.ApplyOptics(o,false,0))throw new Exception("Invalid time");n++;
   Console.WriteLine("Actual Optics.cs + WaterLook.cs + VisualFog.cs (N16G): "+n+" checks passed");
   } catch (Exception ex) { Console.WriteLine("FAIL: " + ex.Message); Environment.Exit(1); }
 }
}}
