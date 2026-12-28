using System;using System.IO;using System.Reflection;using System.Threading;using System.Diagnostics;using System.Collections.Generic;using System.Globalization;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;using UO=UnityEngine.Object;
public static partial class Table{
 const BindingFlags BX=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static object art2,view2,choice2,banks2,hot2;static Array pairs2;static GameObject[] em2=new GameObject[8];static int emitN,dchecks,packFrames,refFrames,rawCount;
 static System.Reflection.Assembly asm2;static Camera play2;static bool sample2;static float age2;static int qt,ticks;static string install,proof2;
 static bool finished4;static Stopwatch boot;static System.Random rolls;static object battle2=new object();static string[] labels={"2ccc","3c","3cc","3ccc"};
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;static string Fmt(double n){return n.ToString("F4",Inv);}
 sealed class Rng:System.Random{internal int wanted,Calls;internal Rng():base(30){}public override int Next(int n){if(n==4){Calls++;return wanted;}return base.Next(n);}}
 static Rng testRoll;
 static object Mk(Type t,params object[] a){return Activator.CreateInstance(t,BX,null,a,null);}
 static object Go(object x,string m,params object[] a){try{return x.GetType().GetMethod(m,BX).Invoke(x,a);}catch(TargetInvocationException e){throw new Exception(m+": "+e.InnerException,e);}}
 static object Get(object x,string n){var t=x.GetType();var f=t.GetField(n,BX);return f!=null?f.GetValue(x):t.GetProperty(n,BX).GetValue(x,null);}
 static Type Ty(string s){return asm2.GetType("Tsukimi.NavalFX."+s,true);}
 static void Log(string s){File.AppendAllText(Path.Combine(proof2,"status.log"),s+"\n");UnityEngine.Debug.Log("[FourProof] "+s);}
 static void Check(bool ok,string note){if(!ok)throw new Exception(note);dchecks++;File.AppendAllText(Path.Combine(proof2,"assertions.txt"),"ok "+note+"\n");}
 static T Palette<T>(){var t=typeof(T);object b=Activator.CreateInstance(t);t.GetField("SunDir",BX).SetValue(b,new Vector3(-.40f,.86f,.31f));t.GetField("SunColor",BX).SetValue(b,new Color(1,.965f,.89f,1));t.GetField("AmbientColor",BX).SetValue(b,new Color(.67f,.73f,.82f,1));return (T)b;}
 static void Pre4(Camera c){if(sample2&&c==play2)Go(view2,"Pre",c,true,false,age2);}
 static void Post4(Camera c){if(sample2&&c==play2)Go(view2,"Post",c);}
 static void MakeView(){
  var t=Ty("LightingState");var d=Delegate.CreateDelegate(typeof(Func<>).MakeGenericType(t),typeof(Table).GetMethod("Palette",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(t));
  view2=Mk(Ty("Visuals"),art2,0,0,0f,(Func<Vector3,float>)(p=>-99f),null,null,null,d);
  Go(view2,"UseStyles",choice2,null);Go(view2,"BindBanks",banks2,hot2);
 }
 static void ResetView(){sample2=false;if(view2!=null)Go(view2,"Close");view2=null;for(int i=0;i<emitN;i++)if(em2[i])UO.DestroyImmediate(em2[i]);emitN=0;MakeView();}
 static object Birth(int style,int sz,float now,Vector3 p){if(emitN>=em2.Length)throw new Exception("fixture capacity");testRoll.wanted=style;
  var go=em2[emitN++]=new GameObject(new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[sz]);go.layer=30;go.transform.position=p;var ps=go.AddComponent<ParticleSystem>();var e=ps.emission;e.enabled=false;ps.Stop(true);ps.Clear(true);
  Go(view2,"Fire",go,go,now);
  foreach(var s in (Array)Get(view2,"pool"))if(s!=null&&(bool)Get(s,"Active")&&ReferenceEquals(Get(s,"Source"),go))return s;
  throw new Exception("Actual Visuals.Fire did not accept known new visual");
 }
 static void StageCam(float t,float yaw,float pitch,float bg,float f,bool ship){
  contextMode=ship;float L=geometry[tier].z*.1f;shiftZ=ship?ContextZ:.82f;shiftY=ship?ContextY:.10f;
  cb.Clear();if(ship){cb.Blit(contextColor,BuiltinRenderTextureType.CameraTarget);cb.SetGlobalTexture("_CameraDepthTexture",contextDepth);}
  cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);cam.transform.position=new Vector3(0,shiftY*L,shiftZ*L)-cam.transform.forward*(L*f);
  cam.backgroundColor=new Color(bg*.90f,bg,bg*1.09f);age2=t;sample2=true;
 }
 static void Read4(){RenderTexture.active=rt;snap.ReadPixels(new Rect(0,0,W,H),0,0,false);RenderTexture.active=null;}
 static void TimeGPU(string phase,float t){
  tier=0;string dest=Path.Combine(proof2,"gpu.csv");if(!File.Exists(dest))File.WriteAllText(dest,"phase,sample,gpu_ms,cpu_submit_ms,result\n");
  for(int j=-2;j<12;j++){StageCam(t,90,8,.38f,6f,false);var begin=new CommandBuffer();var end=new CommandBuffer();NavalGpuTimer.Begin(begin);NavalGpuTimer.End(end);Graphics.ExecuteCommandBuffer(begin);var cpu=Stopwatch.StartNew();cam.Render();cpu.Stop();Graphics.ExecuteCommandBuffer(end);Read4();begin.Release();end.Release();double ms;bool good=NavalGpuTimer.TryRead(out ms);
    if(j>=0)File.AppendAllText(dest,phase+","+j+","+Fmt(ms)+","+Fmt(cpu.Elapsed.TotalMilliseconds)+","+NavalGpuTimer.Status+"\n");if(!good)throw new Exception("GPU timing: "+NavalGpuTimer.Status);}
  sample2=false;
 }
 static void Mem(string name){try{MemoryEvidence.Snap(Path.Combine(proof2,"memory.csv"),qt.ToString(),name);}catch(Exception e){File.AppendAllText(Path.Combine(proof2,"memory-unavailable.txt"),name+": "+e.Message+"\n");}}
 static void HotTick(bool wanted,int n,bool clean){var sw=Stopwatch.StartNew();object err=Go(hot2,"Tick",wanted,n,clean);sw.Stop();File.AppendAllText(Path.Combine(proof2,"hot-tick.csv"),(wanted?1:0)+","+n+","+(clean?1:0)+","+Fmt(sw.Elapsed.TotalMilliseconds)+"\n");if(err!=null)throw new Exception(err.ToString());}
 static void Mode(string s){Check((bool)Go(choice2,"Set",s),"selected "+s);}
 static void Life(){
  var guard=Mk(Ty("FrameGuard"),3000L);long time=0;Go(guard,"Step",time);
  for(int j=0;j<30;j++){time+=600;Go(guard,"Step",time);}Check(!(bool)Get(guard,"Native"),"exactly 5 FPS never triggers native");
  for(int j=0;j<20;j++){time+=750;Go(guard,"Step",time);}Check(!(bool)Get(guard,"Native"),"exactly five seconds below five FPS is not enough");
  time+=750;Go(guard,"Step",time);Check((bool)Get(guard,"Native"),"sustained below five FPS falls back");
  for(int j=0;j<150;j++){time+=100;Go(guard,"Step",time);}Check(!(bool)Get(guard,"Native"),"exactly 30 FPS held five seconds restores replacements");
  Mem("four-only-before-hot");Check(Get(hot2,"Ready")==null&&(int)Get(hot2,"Loads")==0,"cold default: hot family never opened");
  string missing=Path.Combine(install,"no-optional-art");var bad=Mk(Ty("HotResidency"),missing,qt);object fault=null;for(int i=0;i<1500&&fault==null;i++){fault=Go(bad,"Tick",true,0,true);Thread.Sleep(1);}Check(fault!=null&&!(bool)Get(bad,"Available"),"corrupt/missing optional keeps Cache1 effective");Go(bad,"Close");
  Mode("1");ResetView();int before=testRoll.Calls;var slots=new object[4];int[] ids={3,1,1,0};for(int j=0;j<4;j++){slots[j]=Birth(ids[j],0,0,new Vector3((j-1.5f)*.64f,0,0));Check((int)Get(slots[j],"Variant")==ids[j]&&ReferenceEquals(Get(slots[j],"Pair"),pairs2.GetValue(ids[j])),"one fixed pair for same-tick instance "+j);}
  Check(testRoll.Calls==before+4,"four same-tick births made four independent draws, repetition allowed");
  TimeGPU("four-default-overlap",.32f);Check(testRoll.Calls==before+4,"no reroll on GPU draws / camera passes");for(int j=0;j<4;j++)Check(ReferenceEquals(Get(slots[j],"Volume"),((Array)Get(pairs2.GetValue(ids[j]),"Volumes")).GetValue(0)),"unchanged paired smoke "+j);
  var probe=Mk(Ty("MuzzleChoice"),(Func<bool>)(()=>true),(Func<object>)(()=>battle2),new System.Random(9281));int[] hist=new int[4];int repeat=0,last=-5;for(int k=0;k<16384;k++){int a=(int)Go(probe,"ChooseVisual",false);hist[a]++;if(a==last)repeat++;last=a;}
  foreach(int n in hist)Check(n>3700&&n<4500,"seeded four-way sample count "+n);Check(repeat>3500&&repeat<4750,"independent repeats "+repeat);
  ResetView();Mode("4-3a");HotTick(true,0,true);var pending=Birth(2,0,0,Vector3.zero);Check((int)Get(pending,"Variant")==2,"a cold hot request never blanks a ready Cache1 birth");Mem("hot-requested");
  Mode("1");HotTick(false,0,true);Mode("4-3a");
  for(int j=0;j<15000&&!(bool)Get(hot2,"Available");j++){HotTick(true,0,true);Thread.Sleep(1);}
  Check((bool)Get(hot2,"Available")&&(int)Get(hot2,"Loads")==1,"one completed hot load after rapid request/cancel/request");Mem("hot-ready-dual");
  ResetView();var h=Birth(0,0,0,Vector3.zero);Check((int)Get(h,"Variant")==-1&&(int)Get(view2,"HotLive")==1,"new hot visual acquired");TimeGPU("hot-steady-single",.35f);
  for(int j=0;j<40;j++){float at=.86f+j*.036f;Go(view2,"Tick",at);StageCam(at,90,8,.38f,6f,false);cam.Render();Read4();Thread.Sleep(2);}
  sample2=false;var effects=Get(Get(hot2,"Ready"),"Effects");var bank=Get(effects,"Bank");var liveGrid=Get(effects,"Live");long used=(long)Get(bank,"Bytes");Check(used>0,"actual optional GPU packed page allocations before retirement: "+used);Mem("hot-packed-pages-live");
  Mode("1");var c=Birth(3,0,.8f,new Vector3(.45f,0,0));Check((int)Get(c,"Variant")==3&&(int)Get(h,"Variant")==-1,"switch back: new Cache1 while old hot stays bound");
  Go(view2,"Tick",2.4f);HotTick(false,(int)Get(view2,"HotLive"),true);TimeGPU("draining-hot-plus-new-four",2.45f);Mem("dual-while-draining");
  Go(view2,"Tick",17.8f);HotTick(false,(int)Get(view2,"HotLive"),true);Check((bool)Get(hot2,"Available")&&(int)Get(view2,"HotLive")==1,"large hot smoke still owns resources at 17.8 seconds");
  Go(view2,"Tick",18.2f);Check((int)Get(view2,"HotLive")==0,"last smoke naturally expired");
  HotTick(false,0,false);HotTick(false,0,false);Check((bool)Get(hot2,"Available"),"still retained at nested/unretired camera boundary");
  HotTick(false,0,true);HotTick(false,0,true);Check(Get(hot2,"Ready")==null&&(int)Get(hot2,"Releases")==1&&(bool)Get(banks2,"Complete"),"GPU fence, hot unloading, four still fully ready");
  Check((long)Get(bank,"Bytes")==0L&&(liveGrid==null||(long)Get(liveGrid,"Bytes")==0L),"retired bank and optional live grids released");Mem("after-hot-retired");TimeGPU("after-retire-empty",1f);Mem("post-retire-settled");
  Mode("random");int cache=0,ht=0;for(int j=0;j<4096;j++){int x=(int)Go(choice2,"ChooseVisual",true);if(x<0)ht++;else cache++;}Check(ht>1750&&ht<2350&&cache>1750,"explicit mixed family "+ht+"/4096 hot");Mode("1");ResetView();Log("residency and per-birth regressions passed: "+string.Join("/",Array.ConvertAll(hist,k=>k.ToString())));
 }
 static void Capture(int group,string set,int j,float t,float yaw,float pitch,float bg,float dist,bool ship){
  string name=labels[group]+"-"+set;string donor=PathOf("work/ref-"+name+"/"+j.ToString("D4")+".png");
  sample2=false;contextMode=ship;shiftZ=ship?ContextZ:.82f;shiftY=ship?ContextY:.10f;
  if(!File.Exists(donor)){Shot("ref-"+name,j,t,yaw,pitch,bg,dist);refFrames++;}
  StageCam(t,yaw,pitch,bg,dist,ship);cam.Render();Read4();sample2=false;
  string dir=PathOf("work/pack"+qt+"-"+name);Directory.CreateDirectory(dir);File.WriteAllBytes(Path.Combine(dir,j.ToString("D4")+".png"),snap.EncodeToPNG());packFrames++;
 }
 static void SetupDonor(int g){
  candidate=g==0?"ccc":labels[g];LoadArtSettings(g!=0);
  string sh=g==0?"Old":"Three";flame=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/"+sh+"/NavalFXMuzzle.shader"));smoke=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/"+sh+"/NavalFXVolume.shader"));
  if(!flame||!smoke||!flame.shader.isSupported||!smoke.shader.isSupported)throw new Exception("Donor shaders missing");
  flame.SetTexture("_Roll",Roll());flame.SetTexture("_Noise",noise);flame.SetFloat("_FieldSamples",90);flame.SetTexture("_JetTex",LoadBc3Texture(PathOf("art/runtime-art/muzzle_jet_512.bc3"),1024,512,"jet"));smoke.SetTexture("_Noise",noise);
 }
 static void CloseDonor(){if(flame){var r=flame.GetTexture("_Roll");var jt=flame.GetTexture("_JetTex");UO.DestroyImmediate(flame);if(r)UO.DestroyImmediate(r);if(jt)UO.DestroyImmediate(jt);}if(smoke)UO.DestroyImmediate(smoke);flame=smoke=null;if(sparks)UO.DestroyImmediate(sparks);sparks=null;}
 static void Visuals4(){
  var rnd=new System.Random(1767);var px=new Color32[64*64*64];for(int i=0;i<px.Length;i++)px[i]=new Color32((byte)rnd.Next(256),(byte)rnd.Next(256),(byte)rnd.Next(256),255);noise=Field(64,64,64,px);noise.wrapMode=TextureWrapMode.Repeat;
  OpenContext();
  for(int g=0;g<4;g++){SetupDonor(g);
   for(tier=0;tier<3;tier++){
    string path=PathOf((g==0?"../cache1_2ccc/art/":CurrentArt())+"runtime-art/muzzle_"+names[tier]+"_512.nfxv");LoadVolume(path);
    if(sparks)UO.DestroyImmediate(sparks);sparks=LoadSparkTracksMesh(PathOf("art/runtime-art/muzzle_"+names[tier]+"_512.nfxd"),"reference sparks");
    ResetView();object slot=Birth(g,tier,0,Vector3.zero);Check((int)Get(slot,"Variant")==g,"captured actual package pair "+labels[g]+" size "+tier);
    if(tier==0){
     for(int j=0;j<=90;j++)Capture(g,"kongo",j,j/30f,ContextYaw,ContextPitch,.5f,ContextFrame,true);
     for(int j=0;j<=24;j++)Capture(g,"orbit",j,.32f,90+15*j,10+18*Mathf.Sin(j*Mathf.PI/12),.27f,6.9f,false);
    }
    for(int j=0;j<=31;j++)Capture(g,"side"+tier,j,j/20f,90,4,.42f,5.9f,false);
    float end=new[]{12f,7.2f,5.15f}[tier];for(int j=0;j<=7;j++)Capture(g,"tail"+tier,j,end*j/7f,93,9,.42f,13.8f,false);
   }CloseDonor();Log("Rendered donor and packaged "+labels[g]+" at tier "+qt);
  }
  ResetView();tier=0;int[] styles={0,1,2,3};for(int j=0;j<4;j++)Birth(styles[j],0,0,new Vector3(.23f*j,0,(j-1.5f)*.38f));
  for(int j=0;j<=48;j++){StageCam(.27f,60+j*5,10+8*Mathf.Sin(j*.13f),.32f,7.4f,false);cam.Render();Read4();var dir=PathOf("work/mixed"+qt);Directory.CreateDirectory(dir);File.WriteAllBytes(Path.Combine(dir,j.ToString("D4")+".png"),snap.EncodeToPNG());}
  sample2=false;
 }
 static void Update4(){try{
  object error=Go(banks2,"Tick",art2,null,false);if(error!=null)throw new Exception(error.ToString());ticks++;
  if(!(bool)Get(banks2,"Complete")){if(boot.Elapsed.TotalMinutes>9)throw new Exception("Four-bank warm timeout: update "+ticks);return;}
  EditorApplication.update-=Update4;Log("four complete, updates "+ticks);pairs2=(Array)Get(banks2,"Pairs");
  finished4=true;Camera.onPreCull+=Pre4;Camera.onPostRender+=Post4;Life();Visuals4();Camera.onPreCull-=Pre4;Camera.onPostRender-=Post4;
  ResetView();Go(hot2,"Close");Go(banks2,"Close");Go(art2,"Close");string result="PASS checks="+dchecks+" package_frames="+packFrames+" donor_frames_rendered="+refFrames+" mixed=49, D3D11, "+SystemInfo.graphicsDeviceName;Log(result);File.WriteAllText(Path.Combine(proof2,"SUCCESS.txt"),result+"\n");EditorApplication.Exit(0);
 }catch(Exception e){finished4=true;EditorApplication.update-=Update4;Log("FAIL: "+e);EditorApplication.Exit(2);}}
 public static void ProveFour(){
  string project=Environment.GetEnvironmentVariable("NAVALFX_ROOT");qt=int.Parse(Environment.GetEnvironmentVariable("NAVALFX_QA_TILE"));proof2=Path.Combine(project,"delivery/proof/four-"+qt);
  try{Directory.CreateDirectory(proof2);File.WriteAllText(Path.Combine(proof2,"status.log"),"Starting actual package proof\n");File.WriteAllText(Path.Combine(proof2,"assertions.txt"),"");File.WriteAllText(Path.Combine(proof2,"hot-tick.csv"),"requested,live,command_buffers_detached,cpu_tick_ms\n");
   root=Path.Combine(project,"obj/FourStore/cache1_3c");install=Path.Combine(project,"obj/installed/independent-"+qt+"/BepInEx/plugins/NavalFX");asm2=Assembly.Load(File.ReadAllBytes(Path.Combine(install,"NavalFX.dll")));Log("loaded "+asm2.GetName()+" on "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType);
   Check(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Actual D3D11 device");RenderSettings.fog=false;cam=new GameObject("A/B camera").AddComponent<Camera>();play2=cam;cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.cullingMask=1<<30;cam.fieldOfView=21;cam.nearClipPlane=.02f;cam.farClipPlane=90;cam.aspect=(float)W/H;
   rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rt.Create();cam.targetTexture=rt;snap=new Texture2D(W,H,TextureFormat.RGB24,false,true);cb=new CommandBuffer();cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,cb);
   var p=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=UO.Instantiate(p.GetComponent<MeshFilter>().sharedMesh);var cv=cube.vertices;for(int j=0;j<cv.Length;j++)cv[j]+=Vector3.one*.5f;cube.vertices=cv;cube.RecalculateBounds();p.SetActive(false);jet=BuildJetClusterMesh();cluster=BuildPyroClusterMesh();
   art2=Mk(Ty("Art"),Path.Combine(install,"Art/"+qt),qt,null,null);hot2=Mk(Ty("HotResidency"),Path.Combine(install,"Cache4_3c/"+qt),qt);
   testRoll=new Rng();rolls=testRoll;choice2=Mk(Ty("MuzzleChoice"),(Func<bool>)(()=>true),(Func<object>)(()=>battle2),rolls);Mem("cold-common-only");
   banks2=Mk(Ty("FourWarm"),Path.Combine(install,"Cache1/"+qt),qt);boot=Stopwatch.StartNew();finished4=false;
   // Editor 5.6 -batchmode does not reliably advance global native async request queues after
   // executeMethod returns. Explicitly join requests in THIS OFFLINE fixture only. No change
   // to the shipping player; do not infer real player cold-start milliseconds from this loop.
   for(int iter=0;!finished4;iter++){
     var open=(AssetBundleCreateRequest)Get(banks2,"opening");if(open!=null&&!open.isDone){var nativeBundle=open.assetBundle;GC.KeepAlive(nativeBundle);}
     var tex=(AssetBundleRequest)Get(banks2,"texReq");if(tex!=null&&!tex.isDone){var nativeTex=tex.asset;GC.KeepAlive(nativeTex);}
     Update4();if(!finished4&&iter%200==0)Log("batch warm step "+iter+" stage "+Get(banks2,"stage"));if(!finished4)Thread.Sleep(2);
   }
  }catch(Exception ex){Log("FAIL "+ex);EditorApplication.Exit(2);}
 }
}