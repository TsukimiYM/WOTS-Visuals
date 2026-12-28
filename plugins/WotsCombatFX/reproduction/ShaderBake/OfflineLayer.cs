using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using P=NavalFX.Cache4_3c.C2Plume;
using O=UnityEngine.Object;
public static class OfflineLayer {
 public const int Seeds=6; public const float DefaultGuard=.12f;
 const int N=ShadowLayer.NX*ShadowLayer.NY*ShadowLayer.NZ;
 // A camera-independent signed 3D material field. Pack 4 adjacent time states into RGBA8;
 // adjacent time groups overlap by one state to keep interpolation continuous.
 public static float[] Times(P.Size size){
   float end=P.Lifetime(size);var t=new List<float>();
   for(int j=0;j<=18;j++)t.Add(j/18f);
   for(int j=1;j<=21;j++)t.Add(1+j/7f);
   for(float s=4.5f;s<=end+.001f;s+=.5f)t.Add(s);
   while((t.Count-1)%3!=0)t.Add(t[t.Count-1]+.5f);return t.ToArray();
 }
 public static string Key(string tier,P.Size size,int seed){return tier+"-"+size.ToString()+"-"+seed.ToString("D2");}
 public static void Bake(string path,string tier,ComputeShader cs,Texture3D flow,Shader source,Vector3 wind,Quaternion axis){
  Directory.CreateDirectory(path);int kernel=cs.FindKernel("BakeFile");var flat=new ComputeBuffer(N,4);
  cs.SetInt("_X",ShadowLayer.NX);cs.SetInt("_Y",ShadowLayer.NY);cs.SetInt("_Z",ShadowLayer.NZ);cs.SetBuffer(kernel,"_Flat",flat);cs.SetTexture(kernel,"_Eddy",flow);
  try{foreach(var size in new[]{P.Size.Large,P.Size.Medium,P.Size.Small}){float space=size==P.Size.Large?.92f:size==P.Size.Medium?0:.39f;var times=Times(size);
   for(int id=0;id<Seeds;id++){
    var p=new P(source,flow,size,Vector3.zero,axis,.1f,space,.151f+.373f*id,30,false);
    string key=Key(tier,size,id);var vals=new float[N];var group=new byte[4*N];var prev=new byte[N];int groups=(times.Length-1)/3;
    using(var f=new BinaryWriter(File.Create(Path.Combine(path,key+".pc4")))){
     f.Write(0x34434c50);f.Write(1);f.Write(ShadowLayer.NX);f.Write(ShadowLayer.NY);f.Write(ShadowLayer.NZ);f.Write(groups);
     f.Write((int)size);f.Write(id);f.Write(tier=="HQ"?128:80);f.Write(times.Length);
     foreach(float t in times)f.Write(t);
     for(int g=0;g<groups;g++){for(int c=0;c<4;c++){
       if(g>0&&c==0){for(int i=0;i<N;i++)group[4*i]=prev[i];continue;}
       float clock=Mathf.Min(times[g*3+c],P.Lifetime(size)-.0001f);p.Sample(clock,wind,0);
       foreach(string n in new[]{"_Shape","_TimeC2","_Drift","_World"})cs.SetVector(n,p.material.GetVector(n));
       cs.SetFloat("_Burn",p.material.GetFloat("_Burn"));cs.Dispatch(kernel,(ShadowLayer.NX+3)/4,(ShadowLayer.NY+3)/4,(ShadowLayer.NZ+3)/4);flat.GetData(vals);
       for(int i=0;i<N;i++){int q=Mathf.Clamp(Mathf.RoundToInt(255*(vals[i]*.25f+.5f)),0,255);group[4*i+c]=(byte)q;if(c==3)prev[i]=(byte)q;}
      }f.Write(group);}
    }
    p.Dispose();
   }
  }}finally{flat.Release();}
 }
 public sealed class Bank:IDisposable {
  sealed class Page {public float[] times;public Texture3D[] data;public long[] used;public int[] view;public string file;public int header;}
  Dictionary<string,Page> pages=new Dictionary<string,Page>();public long Bytes,PeakBytes,LoadMs,UploadMs,Uploads;public int Files;long touch;int currentView;readonly byte[] scratch=new byte[4*N];readonly Color32[] pixels=new Color32[N];GCHandle pixelPin;
  public void BeginView(){currentView++;}
  static void Drop(Texture3D t){if(Application.isPlaying)O.Destroy(t);else O.DestroyImmediate(t);}
  // CPU-resident headers only, GPU-resident working set kept under a byte budget. Eviction never suppresses an effect.
  const long Limit=48L*1024*1024;
  public Bank(string path,string tier){var sw=Stopwatch.StartNew();pixelPin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
   foreach(var sz in new[]{P.Size.Large,P.Size.Medium,P.Size.Small})for(int id=0;id<Seeds;id++){
    string key=Key(tier,sz,id),file=Path.Combine(path,key+".pc4");if(!File.Exists(file))continue;
    using(var f=new BinaryReader(File.OpenRead(file))){
     if(f.ReadInt32()!=0x34434c50||f.ReadInt32()!=1||f.ReadInt32()!=ShadowLayer.NX||f.ReadInt32()!=ShadowLayer.NY||f.ReadInt32()!=ShadowLayer.NZ)throw new Exception("wrong packed file "+key);
     int groups=f.ReadInt32();if(f.ReadInt32()!=(int)sz||f.ReadInt32()!=id||f.ReadInt32()!=(tier=="HQ"?128:80))throw new Exception("wrong identity "+key);
     int ct=f.ReadInt32();if(ct!=groups*3+1)throw new Exception("wrong timing");var times=new float[ct];for(int j=0;j<ct;j++)times[j]=f.ReadSingle();
     int header=(int)f.BaseStream.Position;if(f.BaseStream.Length!=header+groups*4L*N)throw new Exception("bad byte count "+key);
     pages.Add(key,new Page{data=new Texture3D[groups],times=times,used=new long[groups],view=new int[groups],header=header,file=file});Files++;
    }
   }sw.Stop();LoadMs=sw.ElapsedMilliseconds;
  }
  Texture3D Fetch(Page p,int group){p.used[group]=++touch;p.view[group]=currentView;if(p.data[group])return p.data[group];
   // Every upload happens before the measured render End, never in an uncharged precomputed benchmark.
   var sw=Stopwatch.StartNew();if(Bytes+4L*N>Limit){Page victim=null;int index=-1;long oldest=long.MaxValue;
    foreach(var row in pages.Values)for(int k=0;k<row.data.Length;k++)if(row.data[k]&&row.view[k]!=currentView&&row.used[k]<oldest){victim=row;index=k;oldest=row.used[k];}
    if(victim==null)return null;else{Drop(victim.data[index]);victim.data[index]=null;Bytes-=4L*N;}
   }
   using(var f=File.OpenRead(p.file)){f.Position=p.header+group*4L*N;int got=0;while(got<scratch.Length){int j=f.Read(scratch,got,scratch.Length-got);if(j<=0)throw new EndOfStreamException();got+=j;}}
   Marshal.Copy(scratch,0,pixelPin.AddrOfPinnedObject(),scratch.Length);
   var tex=p.data[group]=new Texture3D(ShadowLayer.NX,ShadowLayer.NY,ShadowLayer.NZ,TextureFormat.RGBA32,false);
   tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;tex.SetPixels32(pixels);tex.Apply(false,true);
   Bytes+=4L*N;PeakBytes=Math.Max(PeakBytes,Bytes);Uploads++;sw.Stop();UploadMs+=sw.ElapsedMilliseconds;return tex;
  }
  public bool Bind(Material m,string tier,P.Size size,int id,float age,Vector3 windLocal,Vector3 bakedLocal){
   // Authored bank is zero-shear; query shader applies first-order inverse local shear and a wider transition guard.
   // The moderate-wind path is validated across changed headings. Anything beyond the tested deformation uses a live field.
   Vector4 drift=m.GetVector("_Drift");if(drift.sqrMagnitude>.0121f)return false;Page page;if(!pages.TryGetValue(Key(tier,size,id),out page))return false;
   int hi=Array.BinarySearch(page.times,Mathf.Max(0,age));if(hi<0)hi=~hi;hi=Math.Max(1,Math.Min(page.times.Length-1,hi));int lo=hi-1,g=lo/3,c=lo%3;
   float u=Mathf.Clamp01((age-page.times[lo])/(page.times[hi]-page.times[lo]));Vector4 w=Vector4.zero;w[c]=1-u;w[c+1]=u;
   var data=Fetch(page,g);if(!data)return false;m.SetTexture("_Pack",data);m.SetVector("_Weights",w);m.SetFloat("_UseFile",1);return true;
  }
  public void Dispose(){foreach(var val in pages.Values)foreach(var t in val.data)if(t)Drop(t);pages.Clear();if(pixelPin.IsAllocated)pixelPin.Free();}
 }
}