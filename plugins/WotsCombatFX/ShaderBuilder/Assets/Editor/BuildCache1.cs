using System;using System.IO;using UnityEngine;using UnityEditor;
public static class BuildCache1{
 public static void Run(){
  string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));string dest=Path.Combine(root,"vendor/cache1");Directory.CreateDirectory(dest);
  const string rollPath="Assets/Editor/ReleaseRoll.asset";
  var tex=AssetDatabase.LoadAssetAtPath<Texture3D>(rollPath);
  if(!tex){using(var f=File.OpenRead(Path.Combine(root,"assets/cache1_2ccc/roll.rgba"))){
    const int n=192*192*1152;if(f.Length!=n*4L)throw new IOException("roll length");
    var p=new Color32[n];var chunk=new byte[1024*256];int used,j=0;
    using(var br=new BinaryReader(f)){while((used=(int)Math.Min(chunk.Length,f.Length-f.Position))>0){int k=0;while(k<used){int got=f.Read(chunk,k,used-k);if(got<=0)throw new EndOfStreamException();k+=got;}for(int i=0;i<used;i+=4)p[j++]=new Color32(chunk[i],chunk[i+1],chunk[i+2],chunk[i+3]);}}
    tex=new Texture3D(192,192,1152,TextureFormat.RGBA32,false);tex.name="ReleaseRoll";tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;tex.SetPixels32(p,0);tex.Apply(false,true);AssetDatabase.CreateAsset(tex,rollPath);AssetDatabase.SaveAssets();}}
  var pack=new AssetBundleBuild{assetBundleName="navalfx_cache1.bundle",assetNames=new[]{"Assets/Editor/NavalFXMuzzle.shader","Assets/Editor/NavalFXVolume.shader",rollPath}};
  if(!BuildPipeline.BuildAssetBundles(dest,new[]{pack},BuildAssetBundleOptions.ForceRebuildAssetBundle|BuildAssetBundleOptions.DeterministicAssetBundle|BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64))throw new Exception("Cache1 bundle failed");
  Debug.Log("[Cache1] ccc built, 192x192x1152");
 }
}
