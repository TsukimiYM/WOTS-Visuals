using System;
using System.IO;
using System.Threading;
using UnityEngine;
using UO=UnityEngine.Object;

public static partial class V11Proof {
 // Exercise the shipped queue via reflection, including a real primary group under contention.
 static void CacheQueueProof(string installed){
  var queueType=vt.Assembly.GetType("Tsukimi.NavalFX.VolumeQueue",true);
  var primary=Array.CreateInstance(vat,13);
  string dir=Path.Combine(installed,"Cache1/"+tile);
  var queue=Make(queueType,art,primary,dir);
  Call(oneLib,"Close"); // Unity cannot open the same bundle twice.
  oneLib=F(queue,"One");
  var groups=(Array)F(oneLib,"Volumes");
  var load=Make(vat,folder,tile,null,4);
  primary.SetValue(load,4);
  Func<string,bool> set=delegate(string s){return (bool)Call(policy,"Set",s);};
  Action pump=delegate{
   var error=Call(queue,"Pump",policy,false) as Exception;
   if(error!=null)throw error;
  };
  var gun=Src(0,Vector3.zero);gun.name="muzzleFlashLarge";
  try{
   battle=new object();ocean=true;
   foreach(string alias in new[]{"4-3a","4-3b","4-3c"}){
    Ok(set(alias)&&(string)Call(policy,"Current")=="4-3a","primary panel alias "+alias);
    pump();
   }
   Ok(F(oneLib,"Rig")==null&&F(oneLib,"Noise")==null&&groups.GetValue(0)==null,
      "primary mode leaves Cache1 rig, noise and volumes cold");
   var missing=Make(queueType,art,primary,Path.Combine(qa,"missing-cache1"));
   Ok(set("1")&&Call(missing,"Pump",policy,false) is IOException&&
      Call(missing,"Pump",policy,false)==null&&F(F(missing,"One"),"Rig")==null,
      "missing Cache1 fails locally once per session");
   view=NewView(1,1,true);
   Call(view,"Fire",gun,gun,0f);eye.Render();
   Ok(F(oneLib,"Rig")==null&&Slot(gun)==null&&N(view,"ColdFallback")==1&&gun.GetComponent<Renderer>().enabled,
      "cold Cache1 fire and camera pass leave native renderer alone without opening art");
   battle=new object();pump();
   Ok(F(oneLib,"Rig")!=null&&(string)Call(policy,"Current")=="1","battle reset opens the new default 2ccc automatically");
   Ok(set("random"),"random selection accepted before the first random fire");
   Call(load,"Want");pump();
   Ok(F(oneLib,"Rig")!=null&&groups.GetValue(2)!=null,"random prepares all Cache1 sizes without a fire event");
   var all=new[]{load,groups.GetValue(0),groups.GetValue(1),groups.GetValue(2)};
   Ok(set("4-3c"),"switch back during load");
   int total=0,peak=0,tick=0;bool ready=false;
   for(;tick<18000&&!ready;tick++){
    Thread.Sleep(1);pump();
    int after=0;ready=true;
    foreach(var group in all){
     if((bool)F(group,"Failed"))throw new Exception("queue load failed for family "+N(group,"Family"));
     after+=N(group,"Loaded");
     if(!(bool)F(group,"Ready"))ready=false;
    }
    int delta=after-total;
    if(delta<0||delta>2)throw new Exception("shared queue uploaded "+delta+" keyframes in one update");
    peak=Math.Max(peak,delta);total=after;
   }
   Ok(ready&&total>0,"primary + Cache1 shared queue uploaded "+total+" keys over "+tick+" pumps, peak="+peak);
   Ok(set("1")&&Slot(gun)==null&&gun.GetComponent<Renderer>().enabled,"warm selection never replays a cold native event");
   Call(view,"Fire",gun,gun,1f);var slot=Slot(gun);
   Ok(slot!=null&&F(slot,"Volume")==groups.GetValue(0)&&set("4-3b"),"fresh fire uses the warmed Cache1 family");
   pump();
   Ok(Slot(gun)==slot&&F(slot,"Volume")==groups.GetValue(0)&&F(oneLib,"Rig")!=null,"switch retains the live Cache1 instance");
  }finally{
   if(view!=null){Call(view,"Close");view=null;}
   Call(load,"Close");UO.DestroyImmediate(gun);
   Call(policy,"Reset");ocean=false;battle=null;
  }
 }
}
