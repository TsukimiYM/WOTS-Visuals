using System;
using System.IO;
using UnityEngine;
using UO=UnityEngine.Object;

public static partial class V11Proof {
 static void Waves(){
  Aim(new Vector3(0,2,-5));
  for(int k=0;k<4;k++){
   int samples=0;float height=.32f;
   Func<Vector3,float> sample=delegate(Vector3 p){samples++;return height;};
   view=Make(vt,art,48,0,0f,sample,null,vols.GetValue(2),shaders.Volume,null);
   Call(view,"UseWater",vols.GetValue(0),vols.GetValue(1),shaders.Water);
   Call(view,"UseFamilies",vols);
   var g=Src(k,new Vector3(0,1.9f,0));Spawn(g,0);var s=Slot(g);
   Action<float> visit=delegate(float t){Call(view,"Pre",eye,true,false,t);Call(view,"Post",eye);};
   Func<float> y=delegate{return ((Vector3)F(s,"Pos")).y;};
   visit(.25f);visit(.25f);
   Ok(y()==height&&samples==1&&g.transform.position.y==1.9f,keys[k]+" crest and camera reuse, native Y untouched");
   height=-.33f;visit(.266f);
   Ok(y()==height&&samples==2&&N(view,"Shown")==3,keys[k]+" trough refreshed next frame");
   g.transform.position+=Vector3.right;height=-.19f;visit(.266f);
   Ok(samples==3&&y()==height,keys[k]+" XZ invalidates sample");
   Call(view,"NativeReturn",g,g);Call(view,"ShiftOrigin",Vector3.right);height=.17f;visit(.266f);
   Ok(samples==4&&y()==height&&((Vector3)F(s,"Pos")).x==0,keys[k]+" detached origin shift refreshes surface");
   Call(view,"Tick",12f);height=-.2f;Spawn(g,.1f);s=Slot(g);visit(.266f);
   Ok(samples==5&&y()==height,keys[k]+" slot reuse resets cached height");
   Call(view,"Close");view=null;UO.DestroyImmediate(g);
  }
 }
 static int Hot(Texture2D p){
  int n=0;
  foreach(var c in p.GetPixels32())if(c.r>=145&&c.r>c.b+50)n++;
  return n;
 }
 static void FrameBoundaries(){
  var guard=Make(vt.Assembly.GetType("Tsukimi.NavalFX.FrameGuard"),30000L);
  long t=0;Func<long,bool> step=delegate(long dt){t+=dt;return (bool)Call(guard,"Step",t);};
  Func<bool> native=delegate{return (bool)guard.GetType().GetProperty("Native",B).GetValue(guard,null);};
  step(0);for(int i=0;i<90;i++)step(6000);Ok(!native(),"exactly 5 FPS for 18 s never enters fallback");
  for(int i=0;i<19;i++)step(7500);step(6000);for(int i=0;i<20;i++)step(7500);
  Ok(!native(),"low streak interruption resets; exactly 5s at 4 FPS not enough");Ok(step(7500)&&native(),"continuous low >5s enters fallback");
  for(int i=0;i<149;i++)step(1000);step(1001);for(int i=0;i<149;i++)step(1000);Ok(native(),"slightly below 30 resets recovery; 149/30 seconds insufficient");
  Ok(step(1000)&&!native(),"exactly 30 FPS sustained exactly 5s recovers");
  for(int i=0;i<19;i++)step(7500);Call(guard,"Break");step(300000);for(int i=0;i<20;i++)step(7500);Ok(!native(),"paused/scene gaps never count as low frames");step(7500);
  Call(guard,"Break");step(900000);for(int i=0;i<149;i++)step(1000);Ok(native()&&step(1000)&&!native(),"native state preserved through scene change; new uninterrupted 5s recovers");
 }
 static void Muzzles(){
  var api=vt.Assembly.GetType("Tsukimi.NavalFX.MuzzleStyleApi",true);
  var pfield=api.GetField("policy",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);pfield.SetValue(null,policy);
  Func<string> current=()=> (string)api.GetMethod("GetMode").Invoke(null,null);
  Func<string,bool> set=x=>(bool)api.GetMethod("TrySetMode").Invoke(null,new object[]{x});
  Func<bool> allowed=()=> (bool)api.GetProperty("CanSwitch").GetValue(null,null);
  Ok((int)api.GetProperty("ApiVersion").GetValue(null,null)==2,"battle-only muzzle API v2");
  battle=new object();ocean=false;
  Ok(!allowed()&&current()=="1"&&!set("random")&&(bool)Call(policy,"ChooseOne"),"standalone CombatFX is fixed to accepted 2ccc");
  ocean=true;
  Ok(allowed()&&current()=="1"&&set("4-3a")&&!set("bad")&&current()=="4-3a","optional selection survives invalid input");
  battle=new object();
  Ok(current()=="1"&&set("random"),"new engagement resets to 2ccc without opening panel");
  Call(policy,"Reset");Ok(current()=="1"&&set("4-3a"),"active scene change resets selection");
  battle=null;Ok(!allowed()&&!set("1")&&current()=="1","outside battle the selector is unavailable");
  battle=new object();Ok(allowed()&&current()=="1","fresh battle starts with 2ccc");
  Ok(set("1")&&set("4-3b")&&current()=="4-3a"&&set("4-3a")&&current()=="4-3a","4-3b alias and existing panel wire key select the same primary artwork");
  var g=Src(0,new Vector3(0,1.2f,0));var extra=Src(1,Vector3.zero);extra.transform.SetParent(g.transform);g.name="muzzleFlashLarge";
  var rend=g.GetComponent<ParticleSystemRenderer>();var sound=g.AddComponent<AudioSource>();sound.mute=true;
  Aim(new Vector3(1,3,-9));g.transform.rotation=Quaternion.Euler(-2,72,3);
  var target=new Vector3(1.15f,1.15f,0);eye.transform.LookAt(target);
  view=NewView(1,1,true);Spawn(g,0);Ok(N(view,"Live")==0&&rend.enabled,"shared pool checkout alone never claims an unproven muzzle");Call(view,"Close");view=null;
  for(int variant=0;variant<2;variant++)for(int family=0;family<3;family++){
   view=NewView(1,1,true);g.name=new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[family];set(variant==0?"4-3a":"1");
   g.transform.position=new Vector3(0,1.2f,0);Call(view,"Fire",g,g,0f);var slot=Slot(g);
   var asset=variant==0?F(slot,"Plume"):F(slot,"Volume");var lifetime=variant==0?(float)F(asset,"Lifetime"):(float)F(asset,"StopSec");
   Ok(slot!=null&&N(slot,"Family")==10+family&&(bool)F(slot,"CacheOne")==(variant==1)&&Mathf.Abs(lifetime-(variant==0?new[]{18f,11f,7f}:new[]{12f,7.2f,5.15f})[family])<.001f,"selected art family "+variant+"/"+family+" correct lifetime "+lifetime);
   set(variant==0?"1":"4-3a");age=.14f;eye.Render();var img=Read();int lit=Ink(img);File.WriteAllBytes(Path.Combine(qa,"muzzle-"+tile+"-"+variant+"-"+family+".png"),img.EncodeToPNG());if(variant==0){
    var a=img.GetPixels32();var oldView=view;view=null;
    var original=new NavalFX.Cache4_3b.C2Plume(sourceShader,(Texture3D)F(plumeLib,"Field"),family==0?NavalFX.Cache4_3b.C2Plume.Size.Large:family==1?NavalFX.Cache4_3b.C2Plume.Size.Medium:NavalFX.Cache4_3b.C2Plume.Size.Small,g.transform.position,g.transform.rotation,.1f,family==0?.92f:family==1?0:.39f,.151f,g.layer,true);
    var d=eye.depthTextureMode;eye.depthTextureMode|=DepthTextureMode.Depth;original.SetSun((Vector3)F(Call(oldView,"ReadLighting"),"SunDir"));original.Sample(age,new Vector3(1.36f,0,-3.26f),0);eye.Render();var refImg=Read();var b=refImg.GetPixels32();long sum=0;int max=0;for(int px=0;px<a.Length;px++){int dr=Math.Abs(a[px].r-b[px].r),dg=Math.Abs(a[px].g-b[px].g),db=Math.Abs(a[px].b-b[px].b);sum+=dr+dg+db;max=Math.Max(max,Math.Max(dr,Math.Max(dg,db)));}double mae=sum/(3.0*a.Length);
    original.Dispose();UO.DestroyImmediate(refImg);eye.depthTextureMode=d;view=oldView;Ok(mae<1&&lit>5,"4-3c packaged command-buffer vs unmodified source MeshRenderer, family="+family+" mean abs /255="+mae.ToString("F4")+", max="+max);
   }UO.DestroyImmediate(img);
   Ok(lit>5&&N(view,"Shown")==1&&(bool)F(slot,"CacheOne")==(variant==1)&&rend.enabled&&sound.mute,"new setting does not flip active plume; actual flame pixels="+lit);
   var orig=(Vector3)F(slot,"Raw");g.transform.position+=5*Vector3.right;Call(view,"Pre",eye,true,false,age);Ok(!rend.enabled&&!extra.GetComponent<Renderer>().enabled&&(Vector3)F(slot,"Raw")==orig,"muzzle frozen in world; both native layers hidden only on submitted player pass");
   Call(view,"Post",eye);Call(view,"NativeReturn",g,g);Ok(rend.enabled&&extra.GetComponent<Renderer>().enabled&&N(view,"Live")==1,"pool return detaches existing world-space plume");
   age=lifetime*.38f;eye.Render();img=Read();var smoke=Ink(img);UO.DestroyImmediate(img);Ok(smoke>1,"detached smoke visible at "+age+"s pixels="+smoke);
   Call(view,"ShiftOrigin",new Vector3(.25f,0,0));Ok((Vector3)F(slot,"Raw")==orig-new Vector3(.25f,0,0),"floating origin keeps smoke anchored");
   age=lifetime+.01f;Call(view,"Tick",age);eye.Render();img=Read();int end=Ink(img);UO.DestroyImmediate(img);Ok(end==0&&N(view,"Live")==0&&rend.enabled,"tail ends, cache slot and original render state released");
   Call(view,"Close");view=null;
  }
  PrimarySequence(set);view=NewView(1,1,true);set("random");int first=0,second=0;
  for(int i=0;i<28;i++){var h=Src(0,Vector3.zero);h.name="muzzleFlashSmall";Call(view,"Fire",h,h,0f);var slot=Slot(h);bool a=(bool)F(slot,"CacheOne");if(a)second++;else first++;Call(view,"NativeReturn",h,h);UO.DestroyImmediate(h);}
  Ok(N(view,"Live")==28&&first>0&&second>0,"each event samples random exactly once: 4-3c="+first+" Cache1="+second);Call(view,"SetNativeOnly",true);
  Ok(N(view,"Live")==0&&GameObject.Find("Cache4_3c Small")==null,"fallback releases both kinds of detached tails");
  Call(view,"Close");view=null;set("4-3a");ocean=false;battle=null;pfield.SetValue(null,null);
  UO.DestroyImmediate(extra);UO.DestroyImmediate(g);
 }
}
