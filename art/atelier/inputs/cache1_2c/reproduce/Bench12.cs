using System;using System.IO;using System.Text;using System.Globalization;using UnityEngine;using UnityEngine.Rendering;
public static partial class WakeProof {
 static void ArtBench12(){
   var csv=new StringBuilder("tile,block,version,instances,age,sample,ms,status\n");
   var m0=new CommandBuffer();var m1=new CommandBuffer();var tiny=new Texture2D(1,1,TextureFormat.RGB24,false,true);
   int valid=0,bad=0;
   try{
    foreach(int tile in new[]{512,256}){
     bool[] prior={true,false,false,true};
     for(int block=0;block<prior.Length;block++){
      bool old=prior[block];StartLib(old,tile);
      try{
       ship.SetActive(true);if(bench)bench.SetActive(false);withHull=true;
       Vector3 t=(tip[0]+tip[1])*.5f;
       foreach(int copies in new[]{1,4}){
        NewView();for(int j=0;j<copies;j++)Fire(0,tip[j%2]+shipRoot.right*(j/2)*.80f,aim,0);
        Lens(t+aim*new Vector3(0,.25f,2.2f),-5,24,12.2f,34);cam.targetTexture=rgbTarget;
        foreach(float a in new[]{.065f,.18f,.35f,.65f}){
         simNow=a;
         for(int i=-7;i<15;i++){
          if(i>=0){m0.Clear();m1.Clear();NavalGpuTimer.Begin(m0);NavalGpuTimer.End(m1);cam.AddCommandBuffer(CameraEvent.BeforeDepthTexture,m0);cam.AddCommandBuffer(CameraEvent.AfterEverything,m1);}
          cam.Render();
          if(i>=0){cam.RemoveCommandBuffer(CameraEvent.BeforeDepthTexture,m0);cam.RemoveCommandBuffer(CameraEvent.AfterEverything,m1);}
          var save=RenderTexture.active;RenderTexture.active=rgbTarget;tiny.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=save;
          if(i>=0){double ms;bool good=NavalGpuTimer.TryRead(out ms);if(good)valid++;else bad++;
           csv.Append(tile).Append(',').Append(block).Append(',').Append(old?"A":"B").Append(',').Append(copies).Append(',').Append(a.ToString("F3",CultureInfo.InvariantCulture)).Append(',').Append(i).Append(',').Append(good?ms.ToString("F7",CultureInfo.InvariantCulture):"").Append(',').Append(NavalGpuTimer.Status).Append('\n');}
         }
        }
       }
      }finally{cam.targetTexture=null;EndLib();}
     }
    }
   }finally{try{cam.RemoveCommandBuffer(CameraEvent.BeforeDepthTexture,m0);cam.RemoveCommandBuffer(CameraEvent.AfterEverything,m1);}catch{}m0.Release();m1.Release();UnityEngine.Object.DestroyImmediate(tiny);
    File.WriteAllText(Path.Combine(dir,"review/proof/camera-gpu.csv"),csv.ToString());}
   Debug.Log("[verified11] BENCH12 valid="+valid+" invalid="+bad);if(valid<800)throw new Exception("too few valid GPU timestamps");
 }
}
