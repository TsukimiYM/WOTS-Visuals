using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using System;using System.IO;
public static class FourPlayerBuild{
 public static void Build(){string tar=Environment.GetEnvironmentVariable("NAVALFX_PLAYER_OUT");
 PlayerSettings.runInBackground=true;PlayerSettings.defaultIsFullScreen=false;PlayerSettings.displayResolutionDialog=ResolutionDialogSetting.Disabled; var sc=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);new GameObject("FourTest").AddComponent<FourPlayer>();var ca=new GameObject("Render frame pump").AddComponent<Camera>();ca.clearFlags=CameraClearFlags.SolidColor;
 Directory.CreateDirectory("Assets/Scenes");if(!EditorSceneManager.SaveScene(sc,"Assets/Scenes/Proof.unity"))throw new Exception("Cannot save isolated scene");
 var s=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/Proof.unity"},tar,BuildTarget.StandaloneWindows64,BuildOptions.None);
 if(s!=null&&s.Length!=0)throw new Exception(s);File.WriteAllText(tar+".ok","Built "+Application.unityVersion);}
}