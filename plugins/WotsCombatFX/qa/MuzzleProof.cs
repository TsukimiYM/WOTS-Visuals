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
 static void MuzzlePressure(){
  view=NewView(8,0,true);var objs=new System.Collections.Generic.List<GameObject>();
  try{
   Aim(new Vector3(0,4,-18));
   for(int i=0;i<40;i++){
    var g=Src(0,new Vector3((i%5-2)*.6f,0,(i/5%3)*.2f));g.name="muzzleFlashLarge";objs.Add(g);Call(view,"Fire",g,g,0f);
   }
   Ok(N(view,"Live")==24&&N(view,"BudgetFallback")==16&&N(view,"TailReclaims")==0,"40 starts: native fallback preserves sixteen, no fresh flash discarded");
   for(int i=0;i<40;i++)Call(view,"NativeReturn",objs[i],objs[i]);
   var recent=Src(0,Vector3.zero);recent.name="muzzleFlashSmall";objs.Add(recent);Call(view,"Fire",recent,recent,.5f);
   Ok(N(view,"Live")==24&&Slot(recent)==null&&recent.GetComponent<Renderer>().enabled,"young detached starts cannot be stolen");
   Call(view,"Fire",recent,recent,2f);
   Ok(N(view,"Live")==24&&N(view,"TailReclaims")==1&&Slot(recent)!=null,"new start reuses only a mature detached tail");
   var h=Src(7,new Vector3(-1,0,.3f));var w=Src(3,new Vector3(1,0,.1f));objs.Add(h);objs.Add(w);Spawn(h,1.3f);Spawn(w,1.3f);
   age=2.08f;eye.Render();
   Ok(Slot(h)!=null&&Slot(w)!=null&&(bool)F(Slot(h),"ShownOnce")&&(bool)F(Slot(w),"ShownOnce")&&(bool)F(Slot(recent),"ShownOnce"),"dense long tails do not starve explosion, water or fresh flash");
   Ok(N(view,"PeakDrawn")<=8&&N(view,"PeakTracked")<=48&&N(view,"SuppressedNow")==0,"hard bounds and camera renderer restoration under long-tail pressure");
   foreach(var g in objs)Call(view,"NativeReturn",g,g);Call(view,"Tick",36f);
   Ok(N(view,"Live")==0&&N(view,"SuppressedNow")==0,"all detached long-tail seats released after expiry");
  }finally{Call(view,"Close");view=null;foreach(var g in objs)UO.DestroyImmediate(g);}
 }
 static void Muzzles(){
  var proof=new Texture2D(rt.width*3,rt.height*6,TextureFormat.RGB24,false);
  var g=Src(0,Vector3.zero);var pr=g.GetComponent<ParticleSystemRenderer>();
  var ship=new GameObject("moving mount");var child=Src(1,Vector3.zero);child.transform.SetParent(g.transform);
  var extra=child.GetComponent<ParticleSystemRenderer>();var sound=g.AddComponent<AudioSource>();sound.mute=true;
  view=NewView(48,0,true);g.name="muzzleFlashSmall";Spawn(g,0);
  Ok(N(view,"Live")==0&&pr.enabled&&extra.enabled,"unmarked shared Small remains entirely native");
  Call(view,"Close");view=NewView(48,0,true);
  int tested=0;
  var muzzle=new Vector3(.28f,.18f,0);
  var rot=Quaternion.Euler(-11f,82f,7f);
  var zoom=new GameObject("second gun camera").AddComponent<Camera>();zoom.CopyFrom(eye);zoom.enabled=false;
  for(int i=0;i<3;i++){
   g.name=i==0?"muzzleFlashLarge":i==1?"muzzleFlashMedium":"muzzleFlashSmall";
   g.transform.SetParent(null);g.transform.position=muzzle;g.transform.rotation=rot;
   Call(view,"Fire",g,g,0f);g.transform.SetParent(ship.transform);
   var s=Slot(g);if(s==null)throw new Exception("gun not accepted");
   int id=N(s,"Family");if(id!=10+i)throw new Exception("incorrect gun family "+id);
   {
    tested++;
    Ok(F(s,"Volume")==vols.GetValue(id)&&!(bool)F(s,"Water")&&F(vols.GetValue(id),"Drops")==null,"NFV1-only gun family "+id);
    float scale=id==12?.45f:id==11?.7f:1f;
    var target=muzzle+rot*Vector3.forward*(.95f*scale);
    eye.transform.position=target+new Vector3(0,.32f,-3.25f)*scale;eye.transform.LookAt(target);
    zoom.transform.position=target+new Vector3(0,.28f,-1.32f)*scale;zoom.transform.LookAt(target);
    float stop=new float[]{12f,7.2f,5.15f}[i];
    Ok(Mathf.Abs(Convert.ToSingle(F(vols.GetValue(id),"StopSec"))-stop)<.001f,"C5 duration "+i+" = "+stop);
    long peakLight=0;int firstSmoke=0;
    for(int j=0;j<6;j++){
     age=j==0?0:j==1?.083333f:j==2?(id==12?.85f:1.35f):j==3?stop*.45f:j==4?stop*.72f:stop*.94f;
     if(j==1){
      ship.transform.position+=new Vector3(2,1,0);ship.transform.Rotate(0,35,0);
      Call(view,"Pre",zoom,true,false,age);
      Ok(!pr.enabled&&!extra.enabled&&sound.mute&&N(s,"Family")==id,"near switched camera suppresses only gun renderers "+id);
      Call(view,"Post",zoom);
      Ok(pr.enabled&&extra.enabled&&N(view,"SuppressedNow")==0,"restored native children "+id);
     }
     if(j==2){
      Call(view,"NativeReturn",g,g);g.transform.position=Vector3.one*88;
      var delta=new Vector3(2,0,-1);Call(view,"ShiftOrigin",delta);eye.transform.position-=delta;
     }
     if(j>=2){
      // Fixed wide framing for all middle/late samples, including post-recycle/shift.
      var fixedTarget=muzzle-new Vector3(2,0,-1)+rot*new Vector3(0f,1.0f,2.5f)*scale;
      eye.transform.position=fixedTarget+new Vector3(0,2f,-12.5f)*scale;eye.transform.LookAt(fixedTarget);
     }
     int before=N(view,"Shown");eye.Render();var p=Read();
     int fire=Hot(p),ink=Ink(p);
     Ok(N(view,"Shown")==before+(j==5?0:1)&&(j!=5||F(s,"LastReason").ToString()=="Blank")&&N(s,"Family")==id&&pr.enabled&&extra.enabled&&
       Quaternion.Angle((Quaternion)F(s,"Rotation"),rot)<.1f&&
       Vector3.Distance((Vector3)F(s,"Pos"),j>=2?muzzle-new Vector3(2,0,-1):muzzle)<.0001f,
       "C5 family/origin locked "+id+" t="+age);
     // The existing middle and 72%-time visibility floors remain; the additional
     // 94%-time fade sample may legitimately already be below the visibility threshold.
     Ok(j<2?fire>12:(j==5||ink>20)&&fire==0,"gun "+id+" t="+age+" hot="+fire+" visible="+ink);
     if(j>=2){
      long light=0;foreach(var px in p.GetPixels32())light+=px.r+px.g+px.b;
      if(j==2)firstSmoke=ink;
      if(j==3)Ok(ink>firstSmoke*1.1f,"same wide view: late smoke spreads from "+firstSmoke+" to "+ink+" pixels; family "+id);
      if(j==5)Ok(light<peakLight*.65,"same wide view: late smoke faded; RGB sum "+light+" versus peak "+peakLight+" family "+id);
      else peakLight=Math.Max(peakLight,light);
     }
     proof.SetPixels((id-10)*rt.width,(5-j)*rt.height,p.width,p.height,p.GetPixels());
     UO.DestroyImmediate(p);
    }
    age=stop+.02f;Call(view,"Tick",age);eye.Render();var blank=Read();
    Ok(Ink(blank)==0&&N(view,"Live")==0&&N(view,"SuppressedNow")==0,"after C5 StopSec no pixels, slots or suppression remain "+id);UO.DestroyImmediate(blank);
   }

   if(N(view,"Live")!=0)throw new Exception("leaked gun slot");
  }
  Ok(tested==3,"one and only one verified C5 variant for each visual tier");
  proof.Apply();File.WriteAllBytes(Path.Combine(qa,"muzzle-"+tile+".png"),proof.EncodeToPNG());UO.DestroyImmediate(proof);
  Call(view,"Close");view=NewView(48,0,true);g.transform.SetParent(null);g.transform.position=muzzle;g.name="muzzleFlashLarge";
  eye.transform.position=muzzle+new Vector3(0,2,-12);eye.transform.LookAt(muzzle);
  Call(view,"Fire",g,g,0f);age=.083333f;eye.Render();
  Ok(N(view,"Shown")==1,"attached positive control: actual C5 visual submitted before fade");
  Call(view,"Pre",eye,true,false,11.4f);
  Ok(pr.enabled&&extra.enabled&&N(view,"SuppressedNow")==0&&N(view,"Shown")==1&&F(Slot(g),"LastReason").ToString()=="Blank","attached C5 all-empty tail never masks native or consumes a draw");
  Call(view,"Post",eye);Call(view,"Tick",12.01f);
  Ok(N(view,"Live")==0&&pr.enabled&&extra.enabled,"at StopSec do not re-suppress a completed C5 tail");
  Call(view,"Close");view=NewView(48,1,true);g.name="muzzleFlashSmall";g.transform.SetParent(null);g.transform.position=muzzle;
  eye.transform.position=muzzle+new Vector3(0,.5f,-3);eye.transform.LookAt(muzzle);
  Call(view,"Fire",g,g,0f);age=.08f;eye.Render();
  Ok(N(view,"Shown")==0&&pr.enabled&&extra.enabled&&sound.mute,"gun pixel budget fallback and audio state");
  Call(view,"Close");view=NewView(48,0,true);
  var temp=vols.GetValue(12);vols.SetValue(null,12);Call(view,"Fire",g,g,0f);vols.SetValue(temp,12);eye.Render();
  Ok(N(view,"Live")==0&&pr.enabled&&extra.enabled,"missing Small stays native even after late load");
  Call(view,"Close");view=null;MuzzlePressure();UO.DestroyImmediate(zoom.gameObject);UO.DestroyImmediate(g);UO.DestroyImmediate(ship);
 }
}
