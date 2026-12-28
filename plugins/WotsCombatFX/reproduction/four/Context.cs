// Optional proof setup: use the owner's game model for one fixed day plate.
// No original game bundles are redistributed. Standard contextual playback
// and its scene-depth occlusion consume only the two plates inside this folder.
using System;using System.IO;using UnityEngine;using UnityEngine.Rendering;
public static partial class Table{
 const float ContextZ=.42f,ContextY=.19f,ContextYaw=67f,ContextPitch=14f,ContextFrame=7.2f;
 static Texture2D contextColor,contextDepth;static bool contextMode=false;
 static string PlatePath(string file){return PathOf("art/plates/"+file);}
 static void SetContextCamera(){
  float L=.1f*geometry[0].z;var tgt=new Vector3(0,ContextY*L,ContextZ*L);
  cam.transform.rotation=Quaternion.Euler(ContextPitch,ContextYaw,0);
  cam.transform.position=tgt-cam.transform.forward*(L*ContextFrame);
 }
 static void OpenContext(){
  contextMode=true;
  contextColor=new Texture2D(W,H,TextureFormat.RGB24,false,true);contextColor.LoadImage(File.ReadAllBytes(PlatePath("Kongo_day.png")));contextColor.filterMode=FilterMode.Point;
  var encoded=new Texture2D(W,H,TextureFormat.RGB24,false,true);encoded.LoadImage(File.ReadAllBytes(PlatePath("Kongo_depth.png")));var cs=encoded.GetPixels32();
  var f=new float[cs.Length];for(int i=0;i<cs.Length;i++){Color32 c=cs[i];f[i]=(c.r+256f*c.g+65536f*c.b)/16777215f;}
  contextDepth=new Texture2D(W,H,TextureFormat.RFloat,false,true);var bytes=new byte[4*f.Length];Buffer.BlockCopy(f,0,bytes,0,bytes.Length);
  contextDepth.LoadRawTextureData(bytes);contextDepth.Apply(false,true);contextDepth.filterMode=FilterMode.Point;contextDepth.wrapMode=TextureWrapMode.Clamp;
  Debug.Log("[context] self-contained color/depth plates loaded.");
 }
}
