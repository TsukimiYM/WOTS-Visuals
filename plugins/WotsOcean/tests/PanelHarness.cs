// Minimal IMGUI and config stubs for selector, bitmask debug toggles, and persistence regression.
using System;
using System.Collections.Generic;
using UnityEngine;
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
  static void Main(){
    var p=new OceanPlugin();p.InitControls();var cfg=p.Config;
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
    Console.WriteLine("Panel and memory config stubs (0.3.1): A/B/C presets, independent debug toggles, gun blast toggles, auto region, save/reload PASS.");
  }
 }
}
