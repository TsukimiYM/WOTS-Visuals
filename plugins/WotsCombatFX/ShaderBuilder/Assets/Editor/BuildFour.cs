using System;using System.IO;using UnityEditor;using UnityEngine;using System.Runtime.InteropServices;
public static class BuildFour {
 public static void Run(){
  string r=Path.GetFullPath(Path.Combine(Application.dataPath,"../..")),dst=Path.Combine(r,"assets/four/bundles");Directory.CreateDirectory(dst);
  string ed="Assets/Editor/Four/";string[] tags={"3c","3cc","3ccc"};var packs=new AssetBundleBuild[4];
  packs[0]=new AssetBundleBuild{assetBundleName="four-shaders.bundle",assetNames=new[]{ed+"NavalFXMuzzle.shader",ed+"NavalFXVolume.shader"}};
  for(int i=0;i<3;i++){string tag=tags[i],path=ed+"fire-"+tag+".asset";string raw=Path.Combine(r,"obj/four-rebake/"+tag+"/roll.rgba");
   if(AssetDatabase.LoadAssetAtPath<Texture3D>(path))AssetDatabase.DeleteAsset(path); // never reuse a previous artist's texture
   var a=new Color32[192*192*1152];var pin=GCHandle.Alloc(a,GCHandleType.Pinned);try{using(var f=File.OpenRead(raw)){if(f.Length!=a.LongLength*4)throw new IOException("fire atlas length");byte[] b=new byte[1<<20];int n,offset=0;while((n=f.Read(b,0,b.Length))!=0){Marshal.Copy(b,0,new IntPtr(pin.AddrOfPinnedObject().ToInt64()+offset),n);offset+=n;}}}finally{pin.Free();}
   var t=new Texture3D(192,192,1152,TextureFormat.RGBA32,false);t.name="fire-"+tag;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;t.SetPixels32(a);t.Apply(false,true);AssetDatabase.CreateAsset(t,path);AssetDatabase.SaveAssets();a=null;GC.Collect();
   packs[i+1]=new AssetBundleBuild{assetBundleName="fire-"+tag+".bundle",assetNames=new[]{path}};
  }
  if(!BuildPipeline.BuildAssetBundles(dst,packs,BuildAssetBundleOptions.ForceRebuildAssetBundle|BuildAssetBundleOptions.DeterministicAssetBundle|BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64))throw new Exception("bundle build");
  Debug.Log("[Four] four bundles baked");
 }
}