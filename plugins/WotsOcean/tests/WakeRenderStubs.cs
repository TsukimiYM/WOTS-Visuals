using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Ceto;

namespace UnityEngine
{
    public enum HideFlags { HideAndDontSave }
    public enum TextureFormat { RGBA32,RGBAHalf }
    public enum RenderTextureFormat { ARGB32,ARGBHalf }
    public enum RenderTextureReadWrite { Linear }
    public enum FilterMode { Bilinear }
    public enum TextureWrapMode { Clamp }
    public enum KeyCode { LeftControl,RightControl,F9 }
    public class GameObject : Object {
        public bool activeInHierarchy=true;
        public readonly List<object> Components=new List<object>();
        public T GetComponent<T>() where T:class { foreach(var c in Components){var t=c as T; if(t!=null)return t;} return null; }
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T:class {
            var res=new List<T>();
            foreach(var c in Components){var t=c as T; if(t!=null)res.Add(t);}
            return res.ToArray();
        }
    }
    public class MonoBehaviour : Object {
        public bool enabled=true,isActiveAndEnabled=true;
        public GameObject gameObject=new GameObject();
        public readonly Transform transform=new Transform();
    }
    public class Texture : Object { }
    public class Texture2D : Texture
    {
        RenderTexture read;
        public static int Reads;
        public int width=1024,height=1024,mipmapCount=11;
        public TextureFormat format=TextureFormat.RGBA32;
        public Texture2D(){}
        public Texture2D(int w,int h,TextureFormat format,bool mips,bool linear){width=w;height=h;this.format=format;}
        public void ReadPixels(Rect src,int x,int y,bool mips)
        {
            ++Reads;read=RenderTexture.active;
            if(read==null || src.x<0 || src.y<0 || src.x+src.width>read.width || src.y+src.height>read.height)
                throw new InvalidOperationException("outside raster target");
        }
        public static readonly Texture2D blackTexture=new Texture2D(),whiteTexture=new Texture2D();
        public Color[] GetPixels(){return new[]{new Color{r=read.Signal?.28f:0f,g=read.Signal?.22f:0f,a=read.BadAlpha?float.NaN:read.Signal?.19f:0}};}
        public Color32[] GetPixels32(){return new[]{new Color32(read.Signal?(byte)32:(byte)0,read.BadAlpha?(byte)1:(byte)0)};}
    }
    public class RenderTexture : Texture
    {
        public static RenderTexture active;
        public static int FailWidth,Live;
        public int width,height,antiAliasing;
        public bool useMipMap,created,Signal,BadAlpha;
        public FilterMode filterMode; public TextureWrapMode wrapMode;
        public RenderTexture(int w,int h,int depth,RenderTextureFormat format,RenderTextureReadWrite color){width=w;height=h;}
        public bool Create(){if(FailWidth>0 && width>=FailWidth)return false;created=true;++Live;return true;}
        public bool IsCreated(){return created;}
        public void Release(){if(created){created=false;--Live;}}
    }
    public class Shader : Object
    {
        public bool isSupported=true;
        public static readonly Dictionary<string,float> GlobalFloats=new Dictionary<string,float>();
        public static readonly Dictionary<string,Vector4> GlobalVectors=new Dictionary<string,Vector4>();
        public static readonly Dictionary<string,Vector4[]> GlobalArrays=new Dictionary<string,Vector4[]>();
        public static void SetGlobalFloat(string n,float v){GlobalFloats[n]=v;}
        public static void SetGlobalVector(string n,Vector4 v){GlobalVectors[n]=v;}
        public static void SetGlobalBuffer(string n,ComputeBuffer v){GlobalArrays[n]=(Vector4[])v.Data.Clone();}
        public static void SetGlobalVectorArray(string n,Vector4[] v){GlobalArrays[n]=(Vector4[])v.Clone();}
    }
    public class ComputeBuffer
    {
        public Vector4[] Data;public ComputeBuffer(int count,int stride){Data=new Vector4[count];}
        public void SetData(System.Array values){Data=(Vector4[])values.Clone();}
        public void Release(){}
    }
    public class Material : Object
    {
        public Shader shader;
        public int renderQueue;
        public static bool Pass=true,ThrowNextWrite;
        readonly Dictionary<string,object> values=new Dictionary<string,object>();
        public Material(Shader shader){this.shader=shader;}
        public Material(Material source){shader=source.shader;name=source.name;renderQueue=source.renderQueue;foreach(var item in source.values)values.Add(item.Key,item.Value);}
        public bool HasProperty(string n){return true;}
        public void SetTexture(string n,Texture texture){if(ThrowNextWrite){ThrowNextWrite=false;throw new InvalidOperationException("injected material cleanup");}values[n]=texture;}
        public void SetVector(string n,Vector4 v){values[n]=v;}
        public bool RejectArrays;
        public void SetBuffer(string n,ComputeBuffer b){if(RejectArrays)throw new InvalidOperationException();values[n]=b.Data.Clone();}
        public void SetVectorArray(string n,Vector4[] data){if(RejectArrays)throw new InvalidOperationException();values[n]=data.Clone();}
        public Vector4[] GetVectorArray(string n){return (Vector4[])values[n];}
        public void SetFloat(string n,float f){values[n]=f;}
        public float GetFloat(string n){object v;return values.TryGetValue(n,out v)?(float)v:0f;}
        public void SetColor(string n,Color c){values[n]=c;}
        public Color GetColor(string n){object v;return values.TryGetValue(n,out v)?(Color)v:new Color();}
        public void SetMatrix(string n,Matrix4x4 m){values[n]=m;}
        public Texture GetTexture(string n){object v;return values.TryGetValue(n,out v)?v as Texture:null;}
        public Vector4 GetVector(string n){object v;return values.TryGetValue(n,out v)?(Vector4)v:new Vector4();}
        public bool SetPass(int pass){return Pass;}
    }
    public class MaterialPropertyBlock {public readonly Dictionary<string,Texture> Values=new Dictionary<string,Texture>();public void SetTexture(string k,Texture t){Values[k]=t;}}
    public class Renderer : Object
    {
        Material[] slots=new Material[1];
        public Material[] sharedMaterials { get { return (Material[])slots.Clone(); } set { slots=(Material[])value.Clone(); } }
        public Material sharedMaterial { get { return slots.Length==0?null:slots[0]; } set { if(slots.Length==0)slots=new Material[1];slots[0]=value; } }
    }
    public class ParticleSystemRenderer : Renderer { }
    public class ParticleSystem : Object
    {
        public readonly Transform transform=new Transform();
        public ParticleSystemRenderer renderer=new ParticleSystemRenderer();
        public T GetComponent<T>() where T:class {return renderer as T;}
    }
    public struct LayerMask { public int value; public static implicit operator LayerMask(int n){return new LayerMask{value=n};} }
    public struct Quaternion { public static Quaternion identity=new Quaternion(); }
    public class Camera : MonoBehaviour
    {
        public delegate void CameraCallback(Camera c);
        public static CameraCallback onPreCull,onPostRender;
        public static Camera current;
        public int cullingMask=-1;
        public int pixelWidth=1280,pixelHeight=720;
        public RenderTexture targetTexture;
        public Rect pixelRect=new Rect(100,40,800,500);
        public float fieldOfView=45,orthographicSize=30;
        public bool orthographic;
        public Matrix4x4 projectionMatrix=Matrix4x4.identity,worldToCameraMatrix=Matrix4x4.identity;
        public void Begin(){current=this;if(onPreCull!=null)onPreCull(this);}
        public void End(){if(onPostRender!=null)onPostRender(this);current=null;}
    }
    public struct Rect
    {
        public float x,y,width,height;
        public Rect(float x,float y,float w,float h){this.x=x;this.y=y;width=w;height=h;}
    }
    public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a){this.r=r;this.g=g;this.b=b;this.a=a;} public static readonly Color clear=new Color(); public static readonly Color black=new Color(0,0,0,1); public static Color operator *(Color c,float s){return new Color(c.r*s,c.g*s,c.b*s,c.a*s);} }
    public class Light : MonoBehaviour { public Color color=new Color(1,1,1,1); public float intensity=1f; }
    public static class RenderSettings { public static Color ambientLight=new Color(.25f,.30f,.38f,1f); }
    public struct Color32
    {
        public byte r,g,b,a;
        public Color32(byte r,byte a){this.r=r;g=b=0;this.a=a;}
    }
    public struct Vector4
    {
        public float x,y,z,w;
        public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
        public static Vector4 zero { get { return new Vector4(); } }
    }
    public struct Matrix4x4
    {
        float[] data;
        public float this[int i] { get { return data==null?0:data[i]; } set { if(data==null)data=new float[16];data[i]=value; } }
        public float this[int r,int c] { get {return this[c*4+r]; } }
        public static Matrix4x4 identity { get { var m=new Matrix4x4();m[0]=m[5]=m[10]=m[15]=1;return m; } }
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b){return a;}
        public static Vector4 operator *(Matrix4x4 a,Vector4 b){return new Vector4(.5f,.5f,0,1);}
    }
    public static class Graphics
    {
        public static bool Blank,BadAlpha;
        public static int Draws,MeshDraws;
        public static void SetRenderTarget(RenderTexture rt){RenderTexture.active=rt;}
        public static void DrawMesh(Mesh mesh,Matrix4x4 matrix,Material mat,int layer,Camera camera){++MeshDraws;}
        public static void ExecuteCommandBuffer(Rendering.CommandBuffer b)
        {
            if(b.Target==null || b.Width!=b.Target.width || b.Height!=b.Target.height || !b.Cleared)
                throw new InvalidOperationException("Viewport/target/clear incomplete");
            Draws+=b.Meshes;
            b.Target.Signal=!Blank && b.Meshes>0;
            b.Target.BadAlpha=BadAlpha;
        }
    }
    public static class GL { public static bool sRGBWrite; public static Rect LastViewport; public static void Viewport(Rect rect){LastViewport=rect;} }
    public static class SystemInfo
    {
        public static Rendering.GraphicsDeviceType graphicsDeviceType=Rendering.GraphicsDeviceType.Direct3D11;
        public static int graphicsShaderLevel=50,maxTextureSize=4096;
        public static bool SupportsRenderTextureFormat(RenderTextureFormat format){return true;}
    }
    public static class Time
    {
        public static int frameCount;
        public static float timeScale=1f,fixedDeltaTime=1f,fixedTime,realtimeSinceStartup,unscaledDeltaTime=.016f;
    }
    public static class Input { public static bool GetKey(KeyCode key){return false;} public static bool GetKeyDown(KeyCode key){return false;} }
    public class ExitGUIException : Exception { }
    public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int order){} }
    public class AssetBundle : Object
    {
        public static int Loads,Unloads;
        public static bool DestroyAll;
        public static AssetBundle LoadFromFile(string name,uint crc){++Loads;return new AssetBundle();}
        public T LoadAsset<T>(string path) where T:class
        {
            if(typeof(T)==typeof(Shader))
                return new Shader {name=path.EndsWith("WakeField.shader")?"WOTS/WakeField":path.EndsWith("BlastMist.shader")?"WOTS/BlastMist":"WOTS/OceanTopSide_TFA"} as T;
            return new Texture2D() as T;
        }
        public void Unload(bool destroy){++Unloads;DestroyAll=destroy;}
    }
}
namespace UnityEngine.Rendering
{
    public enum GraphicsDeviceType { Direct3D9,Direct3D11 }
    public class CommandBuffer
    {
        public string name;
        public RenderTexture Target;
        public bool Cleared;
        public int Meshes;public bool Known;
        public float Width,Height;
        public void Clear(){Target=null;Cleared=false;Meshes=0;Known=false;Width=Height=0;}
        public void Release(){Clear();}
        public void SetRenderTarget(RenderTexture rt){Target=rt;}
        public void SetViewport(Rect r){Width=r.width;Height=r.height;}
        public void ClearRenderTarget(bool depth,bool color,Color value){Cleared=!depth && color;}
        public void DrawMesh(Mesh mesh,Matrix4x4 m,Material material,int sub,int pass,MaterialPropertyBlock props)
        { if(mesh.vertexCount==0 || mesh.vertexCount>=65535)throw new InvalidOperationException("invalid mesh draw");++Meshes;Known=mesh.name=="WOTS wake target proof"; }
    }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene {}
    public static class SceneManager
    {
        public static Action<Scene,Scene> activeSceneChanged;
        public static void Switch(){activeSceneChanged(new Scene(),new Scene());}
    }
}
namespace UnityEngine.EventSystems
{
    public class EventSystem : UnityEngine.Object { public static EventSystem current; public GameObject currentSelectedGameObject; }
}
namespace UnityEngine.UI
{
    public class InputField : UnityEngine.Object { public bool isFocused; }
}
namespace HarmonyLib
{
    public class HarmonyMethod : Attribute {
        public readonly MethodInfo Target;
        public HarmonyMethod(Type t,string name){
            Target=t.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            if(Target==null)throw new MissingMethodException(name);
        }
    }
    public class Harmony
    {
        public static int Patches,Unpatches;
        public Harmony(string id){}
        public static MethodInfo WaterPrefix,WaterFinalizer;
        public void Patch(MethodInfo m,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod finalizer=null){
            ++Patches;
            if(m.DeclaringType==typeof(EnvironmentSwitch) && m.Name=="SwitchToUnderwater"){
                WaterPrefix=prefix.Target;WaterFinalizer=finalizer.Target;
            }
        }
        public void UnpatchSelf(){++Unpatches;}
    }
    public static class AccessTools
    {
        public static MethodInfo Method(Type t,string n,Type[] signature){return t.GetMethod(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static,null,signature,null);}
    }
}
namespace BepInEx
{
    public class BepInPlugin : Attribute { public BepInPlugin(string a,string b,string c){} }
    [AttributeUsage(AttributeTargets.Class,AllowMultiple=true)]
    public class BepInIncompatibility : Attribute { public BepInIncompatibility(string a){} }
    public class BaseUnityPlugin : MonoBehaviour
    {
        public readonly PluginInfo Info=new PluginInfo();
        public readonly TestLogger Logger=new TestLogger();
    }
    public class PluginInfo { public string Location=Path.Combine(Environment.CurrentDirectory,"WotsOcean","WotsOcean.dll"); }
    public class TestLogger { public int Errors; public void LogInfo(object o){} public void LogError(object o){++Errors;} }
}
namespace Ceto
{
    public class UnderWater : MonoBehaviour {private LayerMask GetOceanDepthsLayermask(OceanCameraSettings settings){return 1<<28;}}
    public class OceanCameraSettings {}
    public class WaveSpectrumStub : UnityEngine.Object { public float windSpeed=8f; }
    public class OceanTimeStub { public float Now; }
    public class Ocean : MonoBehaviour
    {
        readonly Dictionary<Camera,CameraData> cameras=new Dictionary<Camera,CameraData>();
        public static Ocean Instance;
        public UnderWater UnderWater=new UnderWater();
        public ProjectedGrid Grid=new ProjectedGrid();
        public WaveSpectrumStub Spectrum=new WaveSpectrumStub();
        public OceanTimeStub OceanTime=new OceanTimeStub();
        public Vector3 PositionOffset;
        public Vector3 WindDirVector=new Vector3(1,0,0);
        public float level;
        public OverlayManager OverlayManager=new OverlayManager();
        public CameraData FindCameraData(Camera camera)
        {
            CameraData data;
            if(!cameras.TryGetValue(camera,out data))cameras.Add(camera,data=new CameraData());
            return data;
        }
        public void RenderWaveOverlays(GameObject obj){}
    }
    public class ProjectedGrid : MonoBehaviour
    {
        public class Grid { public readonly List<Renderer> topRenderer=new List<Renderer>(); }
        readonly Dictionary<int,Grid> m_grids=new Dictionary<int,Grid>();
        public Material oceanTopSideMat;
        public Renderer AddRenderer(Material material)
        {
            Grid g;
            if(!m_grids.TryGetValue(0,out g))m_grids[0]=g=new Grid();
            var renderer=new Renderer { sharedMaterial=material };
            g.topRenderer.Add(renderer); return renderer;
        }
    }
    public class CameraData
    {
        public WaveOverlayData overlay=new WaveOverlayData();
        public ProjectionData projection=new ProjectionData();
        public CameraSettings settings=new CameraSettings();
    }
    public class CameraSettings : UnityEngine.Object { public bool disableAllOverlays; }
    public class ProjectionData
    {
        public bool Ready=true;
        public Matrix4x4 projectorVP=Matrix4x4.identity;
        public bool IsViewUpdated(Camera c){return Ready;}
    }
    public class OverlayManager
    {
        readonly LinkedList<WaveOverlay> m_waveOverlays=new LinkedList<WaveOverlay>();
        public void Enqueue(WaveOverlay node){m_waveOverlays.AddLast(node);}
        public void Remove(WaveOverlay node){m_waveOverlays.Remove(node);}
        void Blit(Vector4[] corners,Vector2 scale,Vector2 offset,RenderTexture target,Material mat,int pass){}
        public void RenderWaveOverlays(Camera cam,WaveOverlayData overlay){}
    }
    public class WaveOverlayData { public RenderTexture foam=new RenderTexture(16,16,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear); }
    public class FoamFadeOverlay : AddWaveOverlayBase {
        public Texture foamTexture; public float size=15,alpha=.8f; public bool textureFoam=true,isActiveAndEnabled=true;
        public Transform transform=new Transform();
    }
    public class FoamOverlay : WaveOverlay {}
    public class WaveOverlay
    {
        public bool Hide,Kill;
        OverlayFoamTexture foam=new OverlayFoamTexture(); public bool ForbidRead;
        public OverlayFoamTexture FoamTex {get{if(ForbidRead)throw new Exception("foreign node payload was read");return foam;}set{foam=value;}}
        public Vector4[] Corners={new Vector4(-1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,2,1),new Vector4(-1,0,2,1)};
        public float NormalizedAge=.18f,Age=1f,Duration=12f; public Vector3 Position;
        public Bounds BoundingBox;
    }
    public class OverlayFoamTexture
    {
        public enum Mode{Waves,Overlay,Both,Blend}
        public bool textureFoam=true;
        public Mode maskMode;public Texture tex=new Texture2D(),mask;
        public Vector2 scaleUV=new Vector2(1,1),offsetUV;
        public float alpha=.73f,maskAlpha=.21f;
        public bool IsDrawable { get {return alpha!=0f&&tex || maskAlpha!=0f&&mask;} }
    }
    public class AddFoamTrail : AddWaveOverlayBase {public float spacing=2.4f;}
    public class AddWaveOverlayBase : UnityEngine.Object
    {
        readonly List<WaveOverlay> nodes=new List<WaveOverlay>();
        public IEnumerable<WaveOverlay> Overlays {get{return nodes;}}
        public void Enqueue(WaveOverlay node){nodes.Add(node);}
        public void Remove(WaveOverlay node){nodes.Remove(node);}
    }
}
public class ThirdPersonCamera : UnityEngine.Object
{
    public static ThirdPersonCamera instance;
    public Camera thisCamera;
    public AmplifyColorBase postColor=new AmplifyColorBase();
    public void ApplyPostProcessingLut(bool active){}
    public void PostProcessing(bool a,bool b){}
}
public class AmplifyColorBase : UnityEngine.Object
{
    public void BlendTo(Texture texture,float seconds,Action onFinish){}
    public void VolumesBlendTo(Texture texture,float seconds){}
}
public enum AmmoType { Shell=0, Torpedo=1, Aerial_Torpedo=2, Depth_Charge=3, Aerial_Depth_Charge=4, Bomb=5, Rocket=6, Air_Gun=7, Air_Turret=8 }
public enum ShellType { AP=0, HE=1, Star=2, AAA=3 }
public class Ammunition : MonoBehaviour
{
    public AmmoType ammoType=AmmoType.Shell;
    public ShellType shellType=ShellType.HE;
    public float damageAmount=250f,maxRadius=1f,velocity=60f;
    public Vector3 lastPos;
    public void CheckWaterHit(){}
    public void ExplodeAmmunition(GameObject particleFX,bool generateDamage,bool directHit,Unit u){}
}
public class AmmunitionMoveSink : MonoBehaviour
{
    public Ammunition parentAmmunition;
    public float explodeDepth=-2.5f;
    public void FixedUpdate(){}
}
public class Library : UnityEngine.Object {
    public static Library instance;
    public GameObject sinkingFoamObject;
    public Dictionary<string,GameObject> particleEffectsDictionary=new Dictionary<string,GameObject>();
}
public static class ObjectPoolManager
{
    public static GameObject CreatePooled(GameObject prefab,Vector3 pos,Quaternion rot){return prefab;}
}
public class MountData { public int calibre=406; }
public class WeaponMount : MonoBehaviour
{
    public AmmoType ammoType=AmmoType.Shell;
    public MountData mountData=new MountData();
    public Unit parentUnit;
    public Transform[] baseTransforms=new Transform[0];
    public Transform[] elevateTransforms=new Transform[0];
    public float muzzleFlashZOffset=1.8f;
    public int[] numberToFire=new int[0];
    public int[,] ammoRemaining=new int[3,3];
    public bool isLinked;
    public System.Collections.IEnumerator SpawnAmmo(int index,int number,bool airTarget,float delay){yield break;}
    public System.Collections.IEnumerator SpawnAmmos(int index,int number,bool airTarget,float delay,float sol){yield break;}
}
public class EnvironmentManager : MonoBehaviour
{
    public static EnvironmentManager instance=new EnvironmentManager();
    public Light primaryLight=new Light();
    public void SetupEnvironment(string a,string b){}
    public void SetupFog(){}
}
public class EnvironmentSwitch : UnityEngine.Object
{
    public static EnvironmentSwitch instance;
    public bool isUnderwater;
    public void SwitchToUnderwater(bool value){isUnderwater=value;}
}
public class EngagementData { public string environmentTime="Day"; }
public class EngagementManager : MonoBehaviour
{
    public static EngagementManager instance;
    public EngagementData engagementData=new EngagementData();
    public List<Unit> allSeaUnits=new List<Unit>();
    public void InitialiseEngagement(string path,bool fromFile,bool switchSides){}
    public void ClearEngagementScene(){}
}
