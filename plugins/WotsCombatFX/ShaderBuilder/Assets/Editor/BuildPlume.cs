using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildPlume {
    public static void Run(){
        string path=Path.GetFullPath(Path.Combine(Application.dataPath,"../../obj/Plume"));
        Directory.CreateDirectory(path);
        var build=new AssetBundleBuild{assetBundleName="navalfx_cache4_3c.bundle",
            assetNames=new[]{"Assets/Editor/C2Plume.shader"}};
        if(!BuildPipeline.BuildAssetBundles(path,new[]{build},BuildAssetBundleOptions.ChunkBasedCompression|
           BuildAssetBundleOptions.ForceRebuildAssetBundle|BuildAssetBundleOptions.DeterministicAssetBundle,BuildTarget.StandaloneWindows64))
            throw new Exception("Plume bundle build failed");
        Debug.Log("[Plume] bundle built");
    }
}
