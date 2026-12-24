using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildOceanV2
{
    const string Root = "Assets/WotsOceanV2/";
    const string Ocean = Root + "Shaders/OceanTop.shader";
    const string Wave = Root + "Textures/Wots_WaveField.png";
    const string Curl = Root + "Textures/Wots_WakeCurl.png";
    const string Field = Root + "Shaders/WakeField.shader";
    const string Mist = Root + "Shaders/BlastMist.shader";
    const string FileName = "wots_ocean_wake.bundle";

    public static void Run()
    {
        if (Application.unityVersion != "5.6.6f2" || PlayerSettings.colorSpace != ColorSpace.Gamma)
            throw new Exception("Expected Unity 5.6.6f2 Gamma");
        const BuildTarget win = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(win,false);
        PlayerSettings.SetGraphicsAPIs(win,new[] { GraphicsDeviceType.Direct3D11 });
        var apis = PlayerSettings.GetGraphicsAPIs(win);
        if (apis.Length!=1 || apis[0]!=GraphicsDeviceType.Direct3D11)
            throw new Exception("Expected Direct3D11 only");
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        settings.FindProperty("m_FogStripping").intValue = 1;
        foreach (string key in new string[] { "m_FogKeepLinear", "m_FogKeepExp", "m_FogKeepExp2" })
            settings.FindProperty(key).boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        // A killed importer can leave a DefaultAsset under the real shader GUID.
        // Recover just that asset using Unity's normal synchronous reimport.
        if (AssetDatabase.LoadAssetAtPath<Shader>(Ocean) == null)
            AssetDatabase.ImportAsset(Ocean, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        foreach (string file in new[] { Wave, Curl })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(file);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
            AssetDatabase.SaveAssets();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Ocean);
            var field = AssetDatabase.LoadAssetAtPath<Shader>(Field);
            var mist = AssetDatabase.LoadAssetAtPath<Shader>(Mist);
            if (!field || field.name != "WOTS/WakeField") throw new Exception("Missing ribbon pass");
            if (!mist || mist.name != "WOTS/BlastMist") throw new Exception("Missing blast mist shader");
            if (!shader || shader.name != "WOTS/OceanTopSide_TFA" || !tex || tex.mipmapCount != 11 ||
                tex.width != 1024 || tex.height != 1024 || tex.format != TextureFormat.RGBA32)
                throw new Exception("Bad shader or wave field import");
            Debug.Log("[OceanV2] Gamma, Win64, Direct3D11 only, all fog modes, " + file + " " + tex.format + " mips=" + tex.mipmapCount);
        }
        var build = new AssetBundleBuild { assetBundleName = FileName, assetNames = new[] { Ocean, Wave, Field, Curl, Mist } };
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../BuildOutput"));
        Directory.CreateDirectory(output); // Fresh checkouts do not contain generated output directories.
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle |
            BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64);
        string path = Path.Combine(output, FileName);
        uint crc;
        if (!manifest || !BuildPipeline.GetCRCForAssetBundle(path, out crc))
            throw new Exception("Bundle build or CRC failed");
        Debug.Log("[OceanV2] SUCCESS " + path + " bytes=" + new FileInfo(path).Length + " CRC=" + crc);
    }
}
