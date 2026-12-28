// Minimal IMGUI and config stubs for selector, bitmask debug toggles, and persistence regression.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace BepInEx {
 public class PluginInfo{public object Instance;}
 namespace Bootstrap {
  static class Chainloader{public static readonly Dictionary<string,PluginInfo> PluginInfos=new Dictionary<string,PluginInfo>();}
 }
}
namespace Tsukimi.NavalFX {
 public static class MuzzleStyleApi {
  public static int ApiVersion {get{return 2;}}
  public static bool CanSwitch {get;set;}
  public static int writes;
  public static string mode="4-3a";
  public static bool reject,fail;
  public static string GetMode(){if(fail)throw new Exception();return mode;}
  public static bool TrySetMode(string s){
   if(fail)throw new Exception();
   if(reject || !CanSwitch)return false;
   writes++;mode=s;return true;
  }
 }
}
namespace BepInEx.Configuration {
 public class ConfigEntry<T>{ public T Value; }
 public class Memory {
  public bool SaveOnConfigSet=true;
  public int saves;
  public void Save(){saves++;}
  public Dictionary<string,object> data=new Dictionary<string,object>();
  public ConfigEntry<T> Bind<T>(string r,string key,T v,string help){
   string id=r+"/"+key;
   if(!data.ContainsKey(id))data.Add(id,new ConfigEntry<T>{Value=v});
   return (ConfigEntry<T>)data[id];
  }
 }
}
namespace UnityEngine {
 public enum EventType{Layout,Repaint,MouseUp}
 public class Event {public static Event current=new Event(); public EventType type;}
 public struct Vector4 {public float x,y,z,w;public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}}
 public struct Vector2 {}
 public class Mat {public void SetVector(string s,Vector4 v){} public void SetFloat(string s,float f){}}
 public struct Rect {public float x,y,width,height;public Rect(float a,float b,float w,float h){x=a;y=b;width=w;height=h;}}
 static class Screen {public static int width=1920,height=1080;}
 static class Mathf {
  public static float Min(float x,float y){return Math.Min(x,y);}
  public static float Clamp01(float x){return Clamp(x,0,1);}
  public static float Clamp(float x,float a,float b){return Math.Min(Math.Max(a,x),b);}
  public static int Clamp(int x,int a,int b){return Math.Min(Math.Max(a,x),b);}
 }
 static class GUI {public static bool enabled=true;public static void DragWindow(Rect r){}}
 static class GUILayout{
  public static int row,action,requested;
  public static string btn,toggleName;
  public static Rect Window(int id,Rect r,Action<int> fn,string s){row=0;fn(id);return r;}
  public static int Toolbar(int old,string[] choices){
   row++;return GUI.enabled && row==action?requested:old;
  }
  public static void Label(string a,params int[] x){} public static int Width(int n){return n;}
  public static void BeginHorizontal(){}public static void EndHorizontal(){}
  public static Vector2 BeginScrollView(Vector2 v){return v;}public static void EndScrollView(){}
  public static bool Button(string name){return name==btn;}
  public static bool Toggle(bool on,string title){return title==toggleName?!on:on;}
  public static float HorizontalSlider(float v,float a,float b){return v;}
 }
}
namespace WotsOcean {
 using FX=Tsukimi.NavalFX.MuzzleStyleApi;
 static class BuildVersion{public const string Value="stub";}
 static class WakeRenderer{public static string Diagnostic(bool x){return "";}}
 partial class OceanPlugin{
  class Battle {public int currentSeaState;}
  Battle boundBattle=new Battle();
  BepInEx.Configuration.Memory Config=new BepInEx.Configuration.Memory();
  Mat top=new Mat(); int inspect=0,ticks;
  string Status="",LutStatus="",TextureStatus="",depthStatus="";
  bool ownsTop=true,effectiveCold=false,modelDepth=false,sprayEnabled=true,WakeGate=false;
  float seaWeight=0,rough=0,gain=0,air=0,skyW=0,sun=0,gradeFix=0,renderedFog=0;
  static bool Good(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
  void TickNow(){ticks++;} void InitLutControls(){}void DrawLutControls(){}void SaveLutControls(){}
  void ReloadTextures(){}void DefaultTextures(){}
  void Click(int row,int value,string button=null,string toggle=null){
    GUILayout.action=row;GUILayout.requested=value;GUILayout.btn=button;GUILayout.toggleName=toggle;
    PanelOpen=true;DrawPanel();
    if(!GUI.enabled || !PanelOpen)throw new Exception("IMGUI state leaked");
  }
  void Maps(string first,string second) {
    if(seaLooks[0]!=first || seaLooks[1]!=second)throw new Exception("map "+string.Join(",",seaLooks));
  }
  const string FxId="com.tsukimi.wots.navalfx.v9";
  void TestMuzzle(){
    var entries=BepInEx.Bootstrap.Chainloader.PluginInfos;
    var row=entries[FxId]=new BepInEx.PluginInfo{Instance=new object()};
    Click(0,0); if(GUILayout.row!=4)throw new Exception("Old CombatFX exposed");
    row.Instance=this;
    Click(0,0); if(GUILayout.row!=4)throw new Exception("Not ready");
    FX.CanSwitch=true;
    Click(4,0); if(muzzleIndex!=0 || GUILayout.row!=5 || FX.writes!=0)throw new Exception("Default write");
    Click(4,1); if(FX.mode!="1")throw new Exception("Cache1");
    Click(4,2); if(FX.mode!="random")throw new Exception("Random");
    Click(4,2); Click(4,0);
    if(FX.mode!="4-3a" || FX.writes!=3 || Config.saves!=0 || ticks!=0)throw new Exception("Unwanted persistence or refresh");
    FX.mode="1";FX.reject=true;Click(4,2);
    if(muzzleIndex!=1 || FX.writes!=3)throw new Exception("Refusal");
    FX.fail=true;Event.current.type=EventType.MouseUp;Click(4,0);
    Event.current.type=EventType.Repaint;Click(0,0);
    if(GUILayout.row!=5 || muzzleIndex!=1)throw new Exception("Changed IMGUI layout mid-frame");
    Event.current.type=EventType.Layout;Click(0,0);if(GUILayout.row!=4)throw new Exception("API error");
    FX.fail=FX.reject=false;FX.mode="unknown";Click(0,0);if(GUILayout.row!=4)throw new Exception("Unknown");
    FX.mode="4-3a";Click(0,0);if(muzzleIndex!=0)throw new Exception("Recovery");
    entries.Clear();Click(0,0);if(GUILayout.row!=4)throw new Exception("Unloaded");
    Console.WriteLine("CombatFX optional panel PASS: absent/old/not ready, three modes, rejection, exception, layout, recovery, unload.");
  }
  // Optional test against a real NavalFX DLL. Substitute only the host registration and battle identity.
  void TestDelivery(string path){
    var asm=System.Reflection.Assembly.LoadFrom(path);
    var api=asm.GetType("Tsukimi.NavalFX.MuzzleStyleApi",true);
    var entries=BepInEx.Bootstrap.Chainloader.PluginInfos;
    var reg=entries[FxId]=new BepInEx.PluginInfo();
    const System.Reflection.BindingFlags hidden=System.Reflection.BindingFlags.NonPublic;
    var field=api.GetField("policy",hidden|System.Reflection.BindingFlags.Static);
    if((int)api.GetProperty("ApiVersion").GetValue(null,null)==1){
        reg.Instance=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(field.FieldType);
        Click(0,0);if(GUILayout.row!=4 || canSwitch!=null)throw new Exception("Persistent API bound");
        Console.WriteLine("Legacy persistent v1 ignored PASS");
        return;
    }
    bool ocean=false;
    object battle=new object();
    var ctor=field.FieldType.GetConstructors(hidden|System.Reflection.BindingFlags.Instance)[0];
    object choice=ctor.Invoke(new object[]{(Func<bool>)(()=>ocean),(Func<object>)(()=>battle),new System.Random(12)});
    reg.Instance=choice;field.SetValue(null,choice);
    Func<string> current=()=>(string)api.GetMethod("GetMode").Invoke(null,null);
    Func<bool> one=()=>(bool)field.FieldType.GetMethod("ChooseOne",hidden|System.Reflection.BindingFlags.Instance).Invoke(choice,null);
    Click(0,0);if(GUILayout.row!=4 || one())throw new Exception("Standalone");
    ocean=true;Click(0,0);if(muzzleIndex!=0 || one())throw new Exception("Initial");
    Click(4,1);if(!one() || current()!="1")throw new Exception("Click Cache1");
    PanelOpen=false;Click(0,0,"Save settings");Click(0,0,"Reset sliders");
    if(!one() || muzzleIndex!=1)throw new Exception("Panel reset affected mode");
    Click(4,2);int n=0;for(int i=0;i<100;i++)if(one())n++;
    if(current()!="random" || n==0 || n==100)throw new Exception("Random");
    battle=new object();if(one() || current()!="4-3a")throw new Exception("Before panel reopen");
    Click(0,0);if(muzzleIndex!=0)throw new Exception("New battle");
    Click(4,2);field.FieldType.GetMethod("Reset",hidden|System.Reflection.BindingFlags.Instance).Invoke(choice,null);
    if(current()!="4-3a")throw new Exception("Scene reset");
    Click(4,1);battle=null;Click(0,0);
    if(GUILayout.row!=4 || current()!="4-3a")throw new Exception("Menu");
    battle=new object();Click(4,1);ocean=false;
    if(one() || current()!="4-3a" || Config.saves!=1)throw new Exception("Standalone fallback");
    Console.WriteLine("Real CombatFX v2 + DrawPanel PASS: default, Cache1, random ("+n+"/100 Cache1), save/reset sliders, new battle before UI, scene, menu, Ocean absent.");
  }
  static void Main(string[] args){
    foreach(string path in args){var panel=new OceanPlugin();panel.InitControls();panel.TestDelivery(path);BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();}
    var p=new OceanPlugin();p.InitControls();var cfg=p.Config;
    p.TestMuzzle();
    p.Maps(DefaultLooks,DefaultLooks);
    p.boundBattle.currentSeaState=1;p.Click(2,1);p.Maps("BAAAAAAA",DefaultLooks);
    p.boundBattle.currentSeaState=8;p.Click(2,2);p.Maps("BAAAAAAC",DefaultLooks);
    p.effectiveCold=true;p.Click(3,2);p.Maps("BAAAAAAC","CCCCCCCC");
    p.boundBattle.currentSeaState=4;p.Click(2,0);p.Maps("BAAAAAAC","CCCACCCC");
    p.Click(0,0,"Reset sliders");p.Maps("BAAAAAAC","CCCACCCC");
    if(cfg.saves!=0 || p.ticks!=5)throw new Exception("Unintended save or missing live update");
    // Independent debug toggles: can combine No caps + No glint + No crest + Depth simultaneously.
    p.Click(0,0,null,"No caps"); if(p.inspect!=4)throw new Exception("No caps toggle");
    p.Click(0,0,null,"No glint"); if(p.inspect!=12)throw new Exception("No glint combine");
    p.Click(0,0,null,"No crest"); if(p.inspect!=28)throw new Exception("No crest combine");
    p.Click(4,1); if(p.inspect!=29)throw new Exception("Depth view + independent toggles");
    p.Click(0,0,null,"No caps"); if(p.inspect!=25)throw new Exception("No caps clear independent");
    if(!p.gunBlastEnabled || !p.blastMistEnabled || !p.waterImpactEnabled)throw new Exception("Gun blast / impact defaults");
    p.Click(0,0,null,"Blast sea mist"); if(p.blastMistEnabled)throw new Exception("Blast mist toggle off");
    p.Click(0,0,null,"Gun blast on water"); if(p.gunBlastEnabled)throw new Exception("Gun blast toggle off");
    p.Click(0,0,null,"Shell impacts on water"); if(p.waterImpactEnabled)throw new Exception("Shell impact toggle off");
    var unsaved=new OceanPlugin{Config=cfg};unsaved.InitControls();unsaved.Maps(DefaultLooks,DefaultLooks);
    if(!unsaved.gunBlastEnabled || !unsaved.blastMistEnabled || !unsaved.waterImpactEnabled)throw new Exception("Unsaved blast/impact leaked");
    p.Click(0,0,"Save settings");
    if(cfg.saves!=1 || !cfg.SaveOnConfigSet)throw new Exception("Save policy");
    var loaded=new OceanPlugin{Config=cfg};loaded.InitControls();loaded.Maps("BAAAAAAC","CCCACCCC");
    if(loaded.gunBlastEnabled || loaded.blastMistEnabled || loaded.waterImpactEnabled)throw new Exception("Saved blast/impact did not persist");
    loaded.ownsTop=false;loaded.boundBattle=null;loaded.Click(2,0);loaded.Maps("BAAAAAAC","CCCACCCC");
    loaded.Click(3,0);loaded.Maps(DefaultLooks,"CCCACCCC");
    Console.WriteLine("Panel and memory config stubs: A/B/C presets, independent debug toggles, gun blast toggles, auto region, save/reload PASS.");
  }
 }
}
