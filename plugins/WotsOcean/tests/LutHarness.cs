// Stand-ins only for Unity objects; ownership and transition logic come from the release Lut.cs.
using System;
using UnityEngine;
namespace UnityEngine {
 public class Object { public string name; public static implicit operator bool(Object o){return o!=null;} public static void Destroy(Object o){} }
 public class Texture:Object {}
 public enum TextureFormat{ RGB24 } public enum TextureWrapMode{Clamp} public enum FilterMode{Bilinear}
 public class Texture2D:Texture {
  public Texture2D(int w,int h,TextureFormat f,bool m,bool l){width=w;height=h;}
  public int width,height,mipmapCount=1,anisoLevel; public FilterMode filterMode;public TextureWrapMode wrapMode;
  public bool LoadImage(byte[] b,bool keep){return true;}
 }
 public static class GUILayout{public static void Label(string s){} public static int Toolbar(int i,string[] v){return i;}public static float HorizontalSlider(float v,float lo,float hi){return v;}public static bool Button(string s){return false;}}
 public static class Mathf{public static float Clamp01(float v){return Math.Max(0,Math.Min(1,v));}public static float Min(float a,float b){return Math.Min(a,b);}}
}
namespace BepInEx.Configuration {
 public class ConfigEntry<T>{public T Value;}
 public class TestConfig{public ConfigEntry<T> Bind<T>(string a,string b,T c,string d){return new ConfigEntry<T>{Value=c};}}
}
class AmplifyColorBase:UnityEngine.Object {
 private bool volumesBlending; public void SetVolume(bool flag){volumesBlending=flag;}public bool Volume(){return volumesBlending;}
 public bool isActiveAndEnabled=true,enabled=true,UseVolumes=false,IsBlending=false,activeInHierarchy=true;public AmplifyColorBase gameObject{get{return this;}}
 public float BlendAmount;public Texture LutBlendTexture,LutTexture;
}
class AmplifyColorEffect:AmplifyColorBase{}
class ThirdPersonCamera:UnityEngine.Object{ public static ThirdPersonCamera instance=new ThirdPersonCamera();public AmplifyColorEffect postColor=new AmplifyColorEffect(); }
namespace WotsOcean {
 class Battle{public string environmentTime;}
 class TestLog{public void LogWarning(string s){}}
 partial class OceanPlugin {
 readonly BepInEx.Configuration.TestConfig Config=new BepInEx.Configuration.TestConfig();readonly TestLog Logger=new TestLog();
 string AssetsPath="";Battle boundBattle=new Battle();void TickNow(){} static uint PngWord(byte[] b,int i){return 0;}
 static bool Is(string s,string tag){return string.Equals(s,tag,StringComparison.OrdinalIgnoreCase);}
 static int count;static void Eq(bool b){if(!b)throw new Exception("LUT regression #"+(count+1));count++;}
 void Test(){
  var e=ThirdPersonCamera.instance.postColor;var native=new Texture();e.LutTexture=new Texture();var baseTex=e.LutTexture;
  loadedLuts=new[]{new Texture2D(1,1,TextureFormat.RGB24,false,true),new Texture2D(1,1,TextureFormat.RGB24,false,true),new Texture2D(1,1,TextureFormat.RGB24,false,true)};
  InitLutControls();e.LutBlendTexture=native;e.BlendAmount=.23f;
  for(int mode=1;mode<=4;mode++)foreach(bool cold in new[]{false,true}){
   lutMode=mode;int i=mode==1?(cold?1:0):mode-2;
   foreach(string t in new[]{"Day","Night","Night","Dawn","Day","Night"}){
    boundBattle.environmentTime=t;ApplyLut(cold);
    Eq(e.LutBlendTexture==loadedLuts[i]&&e.LutTexture==baseTex);Eq(Math.Abs(e.BlendAmount-(t=="Night"&&i<2?.56f:.35f))<1e-6f);
    Eq(lutOwner==e&&yieldedLut==null&&lutAmountInstalled==e.BlendAmount&&lutStrengthEntry.Value==.35f);
   }
   lutMode=0;ApplyLut(cold);Eq(e.LutBlendTexture==native&&e.BlendAmount==.23f&&lutOwner==null);
  }
  lutMode=2;boundBattle.environmentTime="Night";ApplyLut(false);e.BlendAmount=.31f;
  ApplyLut(false);Eq(e.LutBlendTexture==native&&e.BlendAmount==.31f&&yieldedLut==e);ApplyLut(false);Eq(e.LutBlendTexture==native&&e.BlendAmount==.31f);
  RestoreLut();e.SetVolume(true);ApplyLut(false);Eq(lutOwner==null&&e.BlendAmount==.31f);
 }
 static void Main(){new OceanPlugin().Test();Console.WriteLine("Actual Lut.cs day/night/neutral/ownership: "+count+" passed");}
 }
}