using System.IO;
using UnityEngine;
using UnityEditor;
public static class NavalFxBundle {
    public static void Build(){
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../obj/shader-bake"));Directory.CreateDirectory(dir);
        AssetBundleBuild b=new AssetBundleBuild();
        b.assetBundleName="navalfx_card.bundle";
        b.assetNames=new string[]{"Assets/NavalFXCard.shader","Assets/NavalFXVolume.shader","Assets/NavalFXWater.shader"};
        var m=BuildPipeline.BuildAssetBundles(dir,new AssetBundleBuild[]{b},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64);
        uint crc;if(!m||!BuildPipeline.GetCRCForAssetBundle(Path.Combine(dir,b.assetBundleName),out crc))throw new System.Exception("bundle");
        File.WriteAllText(Path.Combine(dir,"navalfx_card.crc"),crc.ToString());Debug.Log("[NavalFX] BUNDLE crc="+crc);
    }
}
