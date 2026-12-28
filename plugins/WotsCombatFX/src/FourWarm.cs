using System;using System.IO;using System.Threading;using UnityEngine;
namespace Tsukimi.NavalFX {
// Four persistent scene-owned pairs. Never opens anything from the optional hot family.
// Heavy archive verification is off-thread. Only one fire Texture3D request is in flight.
// All stock + new smoke caches share one budget (at most two successful key uploads/tick).
internal sealed class FourWarm {
 internal static readonly string[] Tags={"3c","3cc","3ccc"};
 internal readonly Cache1Library[] Pairs={new Cache1Library(),new Cache1Library(),new Cache1Library(),new Cache1Library()};
 readonly string root;readonly int tile;readonly AssetBundle[] bags=new AssetBundle[5];
 AssetBundleCreateRequest opening;AssetBundleRequest texReq;int stage,cursor;bool failed,closed;
 Shader familyFire,familySmoke;readonly Job job;
 sealed class Job{internal volatile bool Done,Cancel;internal string Error;}
 internal FourWarm(string dir,int t){root=dir;tile=t;job=new Job();var j=job;
  if(!ThreadPool.QueueUserWorkItem(delegate(object unused){try{
   for(int i=0;i<AcceptedArt.Files.Length&&!j.Cancel;i++){string n=AcceptedArt.Files[i];PlumeLibrary.Check(Path.Combine(dir,n),AcceptedArt.Id(n));}
   foreach(string n in FourManifest.Small){if(j.Cancel)break;PlumeLibrary.Check(Path.Combine(Path.Combine(dir,"Four"),n),FourManifest.Id(n));}
  }catch(Exception e){j.Error=e.Message;}finally{j.Done=true;}})){j.Error="worker unavailable";j.Done=true;}
 }
 internal bool Complete{get{foreach(var p in Pairs){if(p.Rig==null)return false;foreach(var v in p.Volumes)if(v==null||!v.Ready)return false;}return true;}}
 string Resource(int i){return i==0?Path.Combine(root,"navalfx_cache1.bundle"):Path.Combine(Path.Combine(root,"Four"),i==1?"four-shaders.bundle":"fire-"+Tags[i-2]+".bundle");}
 internal string Tick(Art art,VolumeArt[] groups,bool prewarm){
   string error=null;
   if(!closed&&!failed&&stage<5&&job.Done)try{
     if(job.Error!=null)throw new IOException(job.Error);
     if(bags[stage]==null){
       if(opening==null){opening=AssetBundle.LoadFromFileAsync(Resource(stage));if(opening==null)throw new IOException("Cannot schedule "+stage);}
       else if(opening.isDone){bags[stage]=opening.assetBundle;opening=null;if(!bags[stage])throw new IOException("Cannot load "+stage);}
     }else if(stage==1){
       familyFire=bags[1].LoadAsset<Shader>("assets/editor/four/navalfxmuzzle.shader");
       familySmoke=bags[1].LoadAsset<Shader>("assets/editor/four/navalfxvolume.shader");
       if(!familyFire||!familySmoke||!familyFire.isSupported||!familySmoke.isSupported)throw new IOException("3-series shaders not supported");stage++;
     }else if(texReq==null){texReq=bags[stage].LoadAssetAsync<Texture3D>(stage==0?"assets/editor/releaseroll.asset":"assets/editor/four/fire-"+Tags[stage-2]+".asset");if(texReq==null)throw new IOException("Cannot request paired texture");}
     else if(texReq.isDone){
        var roll=texReq.asset as Texture3D;texReq=null;int id=stage==0?0:stage-1;
        var flame=id==0?bags[0].LoadAsset<Shader>("assets/editor/navalfxmuzzle.shader"):familyFire;
        var smoke=id==0?bags[0].LoadAsset<Shader>("assets/editor/navalfxvolume.shader"):familySmoke;
        Pairs[id].BindVariant(id,root,tile,flame,smoke,roll,id==0?null:Pairs[0]);stage++;
     }
   }catch(Exception e){failed=true;error=e.Message;}
   int g=groups==null?0:groups.Length,n=g+12,uploaded=0;
   for(int step=0;step<n&&uploaded<2;step++){
      int at=(step+cursor)%n;var v=at<g?groups[at]:Pairs[(at-g)/3].Volumes[(at-g)%3];if(v==null||v.Ready||v.Failed)continue;
      int before=v.Loaded;v.Pump();if(v.Loaded>before){uploaded++;if(at<g&&art!=null&&!Art.IsMuzzle(at))art.WarmNoise();}
      if(v.Failed){if(at<g&&prewarm&&at<3&&art!=null)art.Want(at);if(at>=g)error="paired smoke verification failed: "+at;}
   }
   cursor=(cursor+1)%n;return error;
 }
 internal void Close(){if(closed)return;closed=true;job.Cancel=true;
   // Only scene teardown may join an in-flight Unity native bundle load; no synchronous join on a shot or camera.
   if(opening!=null){var b=opening.assetBundle;if(b)b.Unload(true);opening=null;}
   for(int i=3;i>=0;i--)Pairs[i].Close();texReq=null;familyFire=familySmoke=null;
   for(int i=4;i>=0;i--){if(bags[i])bags[i].Unload(true);bags[i]=null;}
 }
}
}