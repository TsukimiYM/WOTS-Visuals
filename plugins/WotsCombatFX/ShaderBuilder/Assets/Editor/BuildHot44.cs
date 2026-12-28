using System;using System.IO;using UnityEditor;using UnityEngine;
public static class BuildHot44{
 public static void Run(){string p=Path.GetFullPath(Path.Combine(Application.dataPath,"../../obj/HotShader"));Directory.CreateDirectory(p);
 var b=new AssetBundleBuild{assetBundleName="navalfx_hot44.bundle",assetNames=new[]{"Assets/Editor/HotTight.shader","Assets/Editor/Layered.shader","Assets/Editor/ShadowLayer.compute"}};
 if(!BuildPipeline.BuildAssetBundles(p,new[]{b},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.DeterministicAssetBundle|BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64))throw new Exception("shader bundle");Debug.Log("[Hot44] bundle built");}}