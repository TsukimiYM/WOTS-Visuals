using System;using System.IO;using UnityEngine;using UnityEditor;
public static class Bake11 {
 static void Field(string dest,string n,string f){
    string a="Assets/Editor/"+n+".asset";var raw=File.ReadAllBytes(Path.Combine(dest,"review/field/"+f+".raw"));
    var t=new Texture3D(48,48,1600,TextureFormat.RGBA32,false);t.name=n;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.anisoLevel=0;
    var cd=new Color32[48*48*1600];if(raw.Length!=4*cd.Length)throw new Exception("field length");for(int i=0,j=0;i<cd.Length;i++,j+=4)cd[i]=new Color32(raw[j],raw[j+1],raw[j+2],raw[j+3]);t.SetPixels32(cd,0);t.Apply(false,false);
    AssetDatabase.DeleteAsset(a);AssetDatabase.CreateAsset(t,a);
 }
 public static void Run(){
   string dest=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../"));Field(dest,"cacheaxial","axial");Field(dest,"cachelobes","lobes");AssetDatabase.SaveAssets();
   string outdir=Path.Combine(dest,"candidate");Directory.CreateDirectory(outdir);
   var p=new AssetBundleBuild{assetBundleName="navalfx_cache1.bundle",assetNames=new[]{"Assets/Editor/NavalFXMuzzle.shader","Assets/Editor/NavalFXVolume.shader","Assets/Editor/cacheaxial.asset","Assets/Editor/cachelobes.asset"}};
   if(!BuildPipeline.BuildAssetBundles(outdir,new[]{p},BuildAssetBundleOptions.ForceRebuildAssetBundle|BuildAssetBundleOptions.DeterministicAssetBundle|BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64))throw new Exception("build failed");Debug.Log("[cache1_1] bundle ready");
 }
}