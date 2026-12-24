using System;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Tsukimi.NavalFX;
using UO=UnityEngine.Object;
public static partial class V11Proof {
 const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static int checks;static Type vt,at,vat,mark;static object art,view;static Array vols;
 static SpriteShader shaders;static Camera eye;static RenderTexture rt;static float age;
 static int tile;static string qa,folder;static bool player=true;
 static readonly string[] keys={"splashMicro","splashTiny","splashSmall","splashMedium","splashLarge","impact_large_shell","explosionSecondary","explosionLarge","explosionVerySmall","explosionMagazine","airHitSea","landSmall","landLarge","underwaterExplosion","implosion","torpedoPlume","depthChargeSurface","airSplashShallow","airSplashSteep","flakBurst"};
 static readonly int[] ids={0,0,0,0,1,2,2,3,4,3,2,4,2,5,5,6,7,8,9,-1};
 static object Make(Type t,params object[] a){return Activator.CreateInstance(t,B,null,a,null);}
 static object Call(object x,string m,params object[] a){return x.GetType().GetMethod(m,B).Invoke(x,a);}
 static object F(object x,string m){return x.GetType().GetField(m,B).GetValue(x);}
 static int N(object x,string m){return Convert.ToInt32(F(x,m));}
 static void Ok(bool b,string s){if(!b)throw new Exception(s);checks++;Debug.Log("[NavalFX check] "+s);}
 static string Stats(object x){return (string)Call(x,"DirectSummary");}
 static object NewView(int limit,int side,bool all){
  var x=Make(vt,art,limit,side,0f,(Func<Vector3,float>)(p=>0),null,vols.GetValue(2),shaders.Volume,null);
  Call(x,"UseWater",vols.GetValue(0),vols.GetValue(1),shaders.Water);
  if(all)Call(x,"UseFamilies",vols);
  return x;
 }
 static GameObject Src(int key,Vector3 p){
  var g=new GameObject(keys[key]);g.layer=30;g.transform.position=p;
  var ps=g.AddComponent<ParticleSystem>();var em=ps.emission;em.enabled=false;ps.Stop(true);ps.Clear(true);
  return g;
 }
 static void Spawn(GameObject g,float start,int size=0){
  var m=Activator.CreateInstance(mark);
  if(size!=0){object audit=F(view,"Audit");m=Call(audit,"New",5,"visual-size",true);mark.GetField("VisualSize",B).SetValue(m,size);}
  Call(view,"Spawn",g,g,start,m);
 }
 static object Slot(GameObject g){foreach(object s in (Array)F(view,"pool"))if(s!=null&&(bool)F(s,"Active")&&(GameObject)F(s,"Source")==g)return s;return null;}
 static void Pre(Camera c){if(view!=null)Call(view,"Pre",c,player&&c==eye,false,age);}
 static void Post(Camera c){if(view!=null)Call(view,"Post",c);}
 static Texture2D Read(){RenderTexture a=RenderTexture.active;RenderTexture.active=rt;var p=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);p.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);p.Apply();RenderTexture.active=a;return p;}
 static int Ink(Texture2D p){int n=0;foreach(var c in p.GetPixels32())if(c.r>10||c.b>10||c.g>10)n++;return n;}
 static bool IsCool(Texture2D p){long r=0,b=0;foreach(var c in p.GetPixels32()){r+=c.r;b+=c.b;}return b>r;}
 static void Aim(Vector3 p){eye.transform.position=p;eye.transform.LookAt(new Vector3(0,.65f,0));}
 static void Families(){
  var sheet=new Texture2D(5*rt.width,4*rt.height,TextureFormat.RGB24,false);
  for(int k=0;k<20;k++){
   view=NewView(48,0,true);var g=Src(k,new Vector3(0,k==13||k==14?-.7f:0,0));
   g.transform.rotation=Quaternion.Euler(0,64,0);var audio=g.AddComponent<AudioSource>();audio.enabled=false;audio.mute=true;
   var pr=g.GetComponent<ParticleSystemRenderer>();
   try{
    Aim(new Vector3(0,2.4f,-5.1f));age=.63f;Spawn(g,0);object s=Slot(g);
    if(k==19){eye.Render();var z=Read();Ok(s==null&&Ink(z)==0&&pr.enabled,"flak stays native");UO.DestroyImmediate(z);continue;}
    Ok(s!=null&&N(s,"Family")==ids[k]&&F(s,"Volume")==vols.GetValue(ids[k]),"correct asset "+keys[k]);
    if(k==17)Ok(Quaternion.Angle((Quaternion)F(s,"Rotation"),g.transform.rotation)<.1f,"directional shallow splash keeps checkout yaw");
    if(k<5||k>=15){
     age=0;Call(view,"Pre",eye,true,false,age);Ok(pr.enabled,keys[k]+" native before first baked water frame");Call(view,"Post",eye);age=.63f;
    }
    eye.Render();var p=Read();int lit=Ink(p);sheet.SetPixels((k%5)*rt.width,(3-k/5)*rt.height,p.width,p.height,p.GetPixels());
    Ok(lit>7 && pr.enabled && N(view,"Shown")==1 && N(view,"SuppressedNow")==0 && !audio.enabled&&audio.mute,keys[k]+" submitted and visible px="+lit);
    if(k==13||k==14)Ok(IsCool(p)&&((Vector3)F(s,"Pos")).y==g.transform.position.y,"cool Sub stays at submerged position");
    UO.DestroyImmediate(p);
    Aim(new Vector3(.01f,5f,.01f));eye.Render();p=Read();Ok(Ink(p)>5 && pr.enabled,keys[k]+" top view visible");UO.DestroyImmediate(p);
    Call(view,"NativeReturn",g,g);Call(view,"Tick",35f);Ok(N(view,"Live")==0 && pr.enabled,keys[k]+" end restores and recycles");
   }finally{Call(view,"Close");view=null;UO.DestroyImmediate(g);}
  }
  sheet.Apply();File.WriteAllBytes(Path.Combine(qa,"coverage-"+tile+".png"),sheet.EncodeToPNG());UO.DestroyImmediate(sheet);
  view=NewView(48,0,true);var hit=Src(5,Vector3.zero);
  for(int z=0;z<3;z++){int sz=new int[]{155,156,0}[z];Spawn(hit,0,sz);Ok(N(Slot(hit),"Family")== (z==0?4:2),"read-only visual key size "+sz);Call(view,"NativeReturn",hit,hit);Call(view,"Tick",40f);}
  UO.DestroyImmediate(hit);Call(view,"Close");view=null;
 }
 static void NativeAndLight(){
  Aim(new Vector3(0,2.4f,-5.1f));age=.7f;
  view=NewView(48,0,true);var g=Src(9,Vector3.zero);
  var mat=new Material(Shader.Find("Particles/Additive"));mat.SetColor("_TintColor",Color.magenta);g.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
  var ps=g.GetComponent<ParticleSystem>();var ep=new ParticleSystem.EmitParams();ep.position=new Vector3(0,.65f,0);ep.startSize=.8f;ep.startColor=Color.white;ep.startLifetime=10;ep.velocity=Vector3.zero;ps.Play();ps.Emit(ep,1);ps.Simulate(.02f,false,false);
  Spawn(g,0);Func<int> marker=delegate{eye.Render();var p=Read();int n=0;foreach(var c in p.GetPixels32())if(c.r>120&&c.g<65&&c.b>120)n++;UO.DestroyImmediate(p);return n;};
  player=false;int control=marker();player=true;int repl=marker();Ok(control>20&&repl==0&&N(view,"Shown")==1,"real native particle control/accepted marker="+control+"/"+repl);
  Call(view,"Close");view=NewView(4,1,true);Spawn(g,0);int budget=marker();
  Ok(budget==control&&N(view,"Shown")==0&&N(view,"SuppressedNow")==0,"budget-rejected event leaves original pixels "+budget);
  Call(view,"Close");view=NewView(48,0,true);Spawn(g,0);Call(view,"Pre",eye,true,false,age);Ok(!g.GetComponent<Renderer>().enabled,"pending player render suppresses native");
  eye.depthTextureMode|=DepthTextureMode.DepthNormals;Call(view,"Tick",age);Ok(g.GetComponent<Renderer>().enabled&&(eye.depthTextureMode&DepthTextureMode.DepthNormals)!=0&&eye.GetCommandBuffers(CameraEvent.AfterForwardAlpha).Length==0,"missed post recovers native, buffer, foreign depth flags");
  eye.depthTextureMode=DepthTextureMode.None;Call(view,"Close");view=null;
  UO.DestroyImmediate(g);UO.DestroyImmediate(mat);
 }
 static void BadAndPartial(){
  var bad=Make(vat,Path.Combine(qa,"missing-group-no-assets"),tile,null,3);
  Call(bad,"Want");
  for(int i=0;i<250;i++){Call(bad,"Pump");if((bool)F(bad,"Failed"))break;Thread.Sleep(1);}
  Ok((bool)F(bad,"Failed")&&F(bad,"Tex")==null,"absent asset fails closed without textures");
  var prev=vols.GetValue(3);vols.SetValue(bad,3);view=NewView(48,0,true);var src=Src(9,Vector3.zero);
  try{Spawn(src,0);eye.Render();Ok(N(view,"Live")==0&&src.GetComponent<Renderer>().enabled,"failed Mag never hides original");}
  finally{Call(view,"Close");view=null;vols.SetValue(prev,3);Call(bad,"Close");UO.DestroyImmediate(src);}
  for(int session=0;session<3;session++){
    var w=Make(vat,folder,tile,null,6);Call(w,"Want");
    for(int i=0;i<1000;i++){Call(w,"Pump");if(N(w,"Loaded")>=2)break;Thread.Sleep(1);}
    var part=(Texture3D[])F(w,"Tex");var mesh=(Mesh)F(w,"Drops");
    Ok(part!=null&&part[0]&&mesh,"partially warmed water session "+session);
    Call(w,"Close");Thread.Sleep(12);Call(w,"Pump");
    Ok(!part[0]&&!mesh&&F(w,"Tex")==null,"partial shutdown and late jobs released "+session);
  }
 }
 static void Lighting(){
  var a=vt.Assembly;var st=a.GetType("Tsukimi.NavalFX.LightingState");
  var func=typeof(Func<>).MakeGenericType(st);
  Func<float,object> build=delegate(float f){
    object l=Activator.CreateInstance(st);
    st.GetField("SunDir",B).SetValue(l,new Vector3(.3f,.92f,-.2f).normalized);
    st.GetField("SunColor",B).SetValue(l,Color.white*f);
    st.GetField("AmbientColor",B).SetValue(l,Color.white*Mathf.Max(.08f,f));
    var d=System.Linq.Expressions.Expression.Lambda(func,System.Linq.Expressions.Expression.Constant(l,st),new System.Linq.Expressions.ParameterExpression[0]).Compile();
    var vv=Make(vt,art,48,0,0f,null,null,vols.GetValue(2),shaders.Volume,d);
    Call(vv,"UseWater",vols.GetValue(0),vols.GetValue(1),shaders.Water);Call(vv,"UseFamilies",vols);return vv;
  };
  foreach(int key in new int[]{7,8,15}){
   long day=0,night=0;
   for(int i=0;i<2;i++){view=build(i==0?1f:.10f);var g=Src(key,Vector3.zero);Aim(new Vector3(0,3,-5));age=key==15?1.4f:2.2f;Spawn(g,0);
     eye.Render();var p=Read();long sum=0;foreach(var c in p.GetPixels32())sum+=c.r+c.g+c.b;
     if(i==0)day=sum;else night=sum;
     UO.DestroyImmediate(p);Call(view,"Close");view=null;UO.DestroyImmediate(g);
   }
   Ok(night>0&&day>night*1.05,"day/dark visible "+keys[key]+" integrated RGB="+day+"/"+night);
  }
 }
 static void Stress(){
  Aim(new Vector3(0,6,-21));age=1f;view=NewView(12,0,true);var objs=new List<GameObject>(); 
  try{
   for(int i=0;i<75;i++){var g=Src(i%2==0?7:15,new Vector3((i%5-2)*1.4f,0,(i/5%4-2)*1.1f));objs.Add(g);Spawn(g,0);}
   var samples=new List<double>();var tiny=new Texture2D(1,1,TextureFormat.RGB24,false);
   for(int k=-1;k<13;k++){var timer=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<3;i++)eye.Render();var prev=RenderTexture.active;RenderTexture.active=rt;tiny.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=prev;timer.Stop();if(k>=0)samples.Add(timer.Elapsed.TotalMilliseconds/3);}
   samples.Sort();Ok(N(view,"PeakTracked")==48&&N(view,"PeakDrawn")==12&&N(view,"PeakVolumePasses")<=12*8,"75 checkouts bounded; median/p90 ms "+samples[6].ToString("0.000")+"/"+samples[11].ToString("0.000")+" "+Stats(view).Split('\n')[0]);
   foreach(var g in objs)Call(view,"NativeReturn",g,g);Call(view,"Tick",40f);Ok(N(view,"Live")==0&&N(view,"SuppressedNow")==0,"stress recycle no active slots");UO.DestroyImmediate(tiny);
  }finally{Call(view,"Close");view=null;foreach(var g in objs)UO.DestroyImmediate(g);}
 }
 public static void Run(){
  try{
   string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));qa=Path.Combine(root,"qa");tile=int.Parse(Environment.GetEnvironmentVariable("NAVALFX_QA_TILE"));
   string installed=Path.Combine(root,"obj/installed/visuals-"+tile+"/BepInEx/plugins/NavalFX");folder=Path.Combine(installed,"Art/"+tile);
   var asm=Assembly.Load(File.ReadAllBytes(Path.Combine(installed,"NavalFX.dll")));Ok(asm.GetName().Version.ToString()=="0.4.0.0","actual final zip assembly");
   vt=asm.GetType("Tsukimi.NavalFX.Visuals",true);at=asm.GetType("Tsukimi.NavalFX.Art",true);vat=asm.GetType("Tsukimi.NavalFX.VolumeArt",true);mark=asm.GetType("Tsukimi.NavalFX.FxAudit+Mark",true);
   shaders=new SpriteShader();shaders.Open(Path.Combine(installed,"navalfx_card.bundle"),uint.Parse(File.ReadAllText(Path.Combine(root,"vendor/navalfx_card.crc"))));
   Ok(shaders.Volume&&shaders.Volume.isSupported&&shaders.Water&&shaders.Water.isSupported,"packaged D3D shaders; "+SystemInfo.graphicsDeviceName);
   art=Make(at,folder,tile,shaders.Program,(Action<string>)(x=>Debug.Log("[NavalFX art] "+x)));Call(art,"WarmNoise");
   vols=Array.CreateInstance(vat,13);long bytes=0;
   for(int i=0;i<13;i++){
    var v=Make(vat,folder,tile,(Action<string>)(x=>Debug.Log("[NavalFX load] "+x)),i);vols.SetValue(v,i);Call(v,"Want");
    for(int tick=0;tick<7000;tick++){Call(art,"Pump");Call(v,"Pump");if((bool)F(v,"Ready")||(bool)F(v,"Failed"))break;Thread.Sleep(1);}
    Ok((bool)F(v,"Ready")&&(art.GetType().GetProperty("Noise",B).GetValue(art,null) as Texture3D),"family ready "+i+" textures="+N(v,"Count"));
    bytes+=(long)N(v,"Count")*N(v,"Dim")*N(v,"Dim")*N(v,"Dim")*4L;
   }
   Ok((int)at.GetProperty("ReadyCount",B).GetValue(art,null)==0,"no duplicate BC3 atlas residency; volume MiB="+(bytes/1048576.0).ToString("0.0"));
   eye=new GameObject("V11 isolated player").AddComponent<Camera>();eye.enabled=false;eye.backgroundColor=Color.black;eye.clearFlags=CameraClearFlags.SolidColor;eye.nearClipPlane=.1f;eye.farClipPlane=300;eye.fieldOfView=42;eye.cullingMask=1<<30;
   rt=new RenderTexture(384,288,24);rt.Create();eye.targetTexture=rt;
   Camera.onPreCull+=Pre;Camera.onPostRender+=Post;
   Families();Waves();Muzzles();NativeAndLight();BadAndPartial();Lighting();Stress();
   Camera.onPreCull-=Pre;Camera.onPostRender-=Post;
   checks+=SalvoCheck.CheckLarge(vt,delegate{return NewView(48,0,true);},tile,qa);
   checks+=SalvoCheck.Verify(vt,eye,delegate{return NewView(48,0,true);},tile,qa);
   eye.targetTexture=null;rt.Release();UO.DestroyImmediate(rt);UO.DestroyImmediate(eye.gameObject);
   var texrefs=new List<Texture3D>();var meshes=new List<Mesh>();
   foreach(var v in vols){texrefs.AddRange((Texture3D[])F(v,"Tex"));meshes.Add((Mesh)F(v,"Drops"));Call(v,"Close");}
   foreach(var t in texrefs)if(t)throw new Exception("leaked Texture3D");foreach(var m in meshes)if(m)throw new Exception("leaked Mesh");
   Call(art,"Close");shaders.Close();Ok(true,"teardown released "+texrefs.Count+" volume textures and all spray meshes");
   Debug.Log("[NavalFX] PASS "+checks+" checks");
  }catch(Exception ex){Debug.LogError("[NavalFX] FAIL "+ex);EditorApplication.Exit(2);throw;}
 }
}