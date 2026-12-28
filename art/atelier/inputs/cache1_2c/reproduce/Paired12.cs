using System;using System.IO;using System.Collections.Generic;using System.Globalization;using System.Text;using UnityEngine;using UnityEngine.Rendering;using UO=UnityEngine.Object;
public static partial class WakeProof {
 sealed class ProofLeg{
  public bool old; public int grade; public object a,c,v,l;public Type at,vt,lt,pt;public List<GameObject> gos;
  public void Save(){old=original;grade=quality;a=art;c=choice;v=visual;l=one;at=av;vt=vv;lt=ll;pt=pp;gos=live;}
  public void Use(){original=old;quality=grade;art=a;choice=c;visual=v;one=l;av=at;vv=vt;ll=lt;pp=pt;live=gos;}
 }
 static void ArtBenchPaired(){
  var csv=new StringBuilder("tile,block,version,instances,age,sample,ms,status\n");var begin=new CommandBuffer();var end=new CommandBuffer();var tiny=new Texture2D(1,1,TextureFormat.RGB24,false,true);
  var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rt.Create();int ok=0,no=0;
  try{
   foreach(int tile in new[]{512,256}){
    var parts=new ProofLeg[2];
    for(int side=0;side<2;side++){
     art=visual=one=choice=null;live=new List<GameObject>();StartLib(side==0,tile);
     var fld=ll.GetField("bundle",bf);var bun=(AssetBundle)fld.GetValue(one);
     if(!bun)throw new Exception("missing verified asset bundle for interleave");
     // Unity 5 refuses two *handles* with the same internal name. Keep the verified
     // bundle's already-loaded shaders and 3D texture objects, drop only its handle.
     bun.Unload(false);fld.SetValue(one,null);parts[side]=new ProofLeg();parts[side].Save();
    }
    try{
     ship.SetActive(true);if(bench)bench.SetActive(false);withHull=true;
     Vector3 t=(tip[0]+tip[1])*.5f;
     foreach(int copies in new[]{1,4}){
      foreach(var l in parts){l.Use();NewView();for(int j=0;j<copies;j++)Fire(0,tip[j%2]+shipRoot.right*(j/2)*.80f,aim,0);l.Save();}
      Lens(t+aim*new Vector3(0,.25f,2.2f),-5,24,12.2f,34);cam.targetTexture=rt;
      foreach(float a in new[]{.065f,.18f,.35f,.65f}){
       simNow=a;
       for(int i=-40;i<48;i++){
        for(int s=0;s<2;s++){
         int leg=(i&1)==0?s:1-s;parts[leg].Use();if(i>=0){
          begin.Clear();end.Clear();NavalGpuTimer.Begin(begin);NavalGpuTimer.End(end);
          cam.AddCommandBuffer(CameraEvent.BeforeDepthTexture,begin);cam.AddCommandBuffer(CameraEvent.AfterEverything,end);}
         cam.Render();
         if(i>=0){cam.RemoveCommandBuffer(CameraEvent.BeforeDepthTexture,begin);cam.RemoveCommandBuffer(CameraEvent.AfterEverything,end);}
         var prev=RenderTexture.active;RenderTexture.active=rt;tiny.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=prev;
         if(i>=0){double ms;bool good=NavalGpuTimer.TryRead(out ms);if(good)ok++;else no++;
          csv.Append(tile).Append(',').Append(i/24).Append(',').Append(leg==0?"A":"B").Append(',').Append(copies).Append(',').Append(a.ToString("F3",CultureInfo.InvariantCulture)).Append(',').Append(i).Append(',').Append(good?ms.ToString("F7",CultureInfo.InvariantCulture):"").Append(',').Append(NavalGpuTimer.Status).Append('\n');}
        }
       }
      }
     }
    }finally{foreach(var l in parts)if(l!=null){l.Use();EndLib();}cam.targetTexture=null;}
   }
  }finally{try{cam.RemoveCommandBuffer(CameraEvent.BeforeDepthTexture,begin);cam.RemoveCommandBuffer(CameraEvent.AfterEverything,end);}catch{}begin.Release();end.Release();UO.DestroyImmediate(tiny);rt.Release();UO.DestroyImmediate(rt);
   File.WriteAllText(Path.Combine(dir,"review/proof/camera-gpu-paired.csv"),csv.ToString());}
  Debug.Log("[verified11] PAIRED12 valid="+ok+" invalid="+no);if(ok<1500)throw new Exception("insufficient interleaved GPU samples");
 }
}
