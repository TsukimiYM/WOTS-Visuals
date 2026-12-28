using System;using System.IO;using System.Diagnostics;using System.Reflection;using UnityEngine;
public sealed class FourPlayer:MonoBehaviour{
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
 object sets,art,opt;string outDir;int tile,phase,ticks;bool sent;Stopwatch clock;long lastBeat;float wallMax;
 static object New(Assembly a,string n,params object[] args){return Activator.CreateInstance(a.GetType("Tsukimi.NavalFX."+n,true),B,null,args,null);}
 static object G(object o,string n){var t=o.GetType();var f=t.GetField(n,B);return f!=null?f.GetValue(o):t.GetProperty(n,B).GetValue(o,null);}
 static object Call(object o,string n,params object[] args){return o.GetType().GetMethod(n,B).Invoke(o,args);}
 void Line(string m){File.AppendAllText(Path.Combine(outDir,"player-status.log"),m+"\n");}
 void Mem(string s){try{MemoryEvidence.Snap(Path.Combine(outDir,"player-memory.csv"),tile.ToString(),s);}catch(Exception e){Line("DXGI unavailable "+e.Message);}}
 void Start(){try{
    string project=Environment.GetEnvironmentVariable("NAVALFX_ROOT");tile=int.Parse(Environment.GetEnvironmentVariable("NAVALFX_QA_TILE"));outDir=Path.Combine(project,"delivery/proof/four-"+tile);Directory.CreateDirectory(outDir);File.WriteAllText(Path.Combine(outDir,"player-status.log"),"Play-mode D3D11 sweep\n");
    var dir=Path.Combine(project,"obj/installed/independent-"+tile+"/BepInEx/plugins/NavalFX");var a=Assembly.Load(File.ReadAllBytes(Path.Combine(dir,"NavalFX.dll")));Line(a.GetName()+" | "+SystemInfo.graphicsDeviceName+" | "+SystemInfo.graphicsDeviceType+" | "+Application.unityVersion);if(!Application.isPlaying||SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)throw new Exception("Need real D3D11 player loop");
    Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
    art=New(a,"Art",Path.Combine(dir,"Art/"+tile),tile,null,null);opt=New(a,"HotResidency",Path.Combine(dir,"Cache4_3c/"+tile),tile);Mem("player-common-only");sets=New(a,"FourWarm",Path.Combine(dir,"Cache1/"+tile),tile);clock=Stopwatch.StartNew();
 }catch(Exception e){Stop(e);}}
 void Stop(Exception e){if(sent)return;sent=true;if(outDir!=null)Line("FAIL "+e);Application.Quit();}
 void Update(){if(sent||clock==null)return;try{ticks++;
   if(clock.Elapsed.TotalSeconds>120)throw new Exception("Native player warm/switch timeout at stage "+G(sets,"stage"));
   if(clock.ElapsedMilliseconds-lastBeat>2500){lastBeat=clock.ElapsedMilliseconds;var op=(AssetBundleCreateRequest)G(sets,"opening");var tex=(AssetBundleRequest)G(sets,"texReq");Line("tick "+ticks+" phase "+phase+" four_stage "+G(sets,"stage")+" bundle_progress "+(op==null?-1:op.progress)+" texture_progress "+(tex==null?-1:tex.progress));}
   var sw=Stopwatch.StartNew();var err=Call(sets,"Tick",art,null,false);if(err!=null)throw new Exception(err.ToString());
   if(phase==0){if((bool)G(opt,"Available")||(int)G(opt,"Loads")!=0)throw new Exception("hot allocated on default");
     if((bool)G(sets,"Complete")){Line("ALL FOUR READY normally without joining native requests, frame "+ticks+", seconds "+clock.Elapsed.TotalSeconds.ToString("F3"));Mem("player-four-only");phase=1;}
   }else if(phase==1){
     err=Call(opt,"Tick",true,0,true);if(err!=null)throw new Exception(err.ToString());if((bool)G(opt,"Available")){Line("hot ready after explicit selection at frame "+ticks);Mem("player-hot-ready");phase=2;}
   }else if(phase==2){err=Call(opt,"Tick",false,0,true);if(err!=null)throw new Exception(err.ToString());if(!(bool)G(opt,"Available")){if(!(bool)G(sets,"Complete"))throw new Exception("four lost during optional retire");Mem("player-hot-retired");phase=3;}}
   else if(phase==3&&ticks%60==0){
     Mem("player-hot-retired-settled");Call(opt,"Close");Call(sets,"Close");Call(art,"Close");string note="PASS real player natural async four-way load, switch and retire; production API/no forced asset requests; max main update work "+wallMax.ToString("F3")+" ms";Line(note);File.WriteAllText(Path.Combine(outDir,"PLAYER-PASS.txt"),note+"\n");sent=true;Application.Quit();}
   wallMax=Math.Max(wallMax,(float)sw.Elapsed.TotalMilliseconds);
 }catch(Exception e){Stop(e);}}
}