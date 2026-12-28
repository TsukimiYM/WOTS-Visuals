using System;using System.IO;using System.Reflection;using System.Threading;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;using UO=UnityEngine.Object;
public static partial class Table{
 const BindingFlags BX=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static object lib2,art2,view2,choice2;static GameObject emitter;static System.Reflection.Assembly releaseAsm;static Camera playCam;static bool submitting;static float age2;static int tile2,submitted,refs;
 static object Make2(Type t,params object[] a){return Activator.CreateInstance(t,BX,null,a,null);}
 static object Go2(object x,string method,params object[] args){return x.GetType().GetMethod(method,BX).Invoke(x,args);}
 static object Get2(object x,string name){var f=x.GetType().GetField(name,BX);return f!=null?f.GetValue(x):x.GetType().GetProperty(name,BX).GetValue(x,null);}
 static Type Ty2(string n){return releaseAsm.GetType("Tsukimi.NavalFX."+n,true);}
 static T Palette<T>(){Type type=typeof(T);object box=Activator.CreateInstance(type);type.GetField("SunDir",BX).SetValue(box,new Vector3(-.40f,.86f,.31f));type.GetField("SunColor",BX).SetValue(box,new Color(1,.965f,.89f,1));type.GetField("AmbientColor",BX).SetValue(box,new Color(.67f,.73f,.82f,1));return (T)box;}
 static void Before2(Camera c){if(submitting&&c==playCam)Go2(view2,"Pre",c,true,false,age2);}
 static void After2(Camera c){if(submitting&&c==playCam)Go2(view2,"Post",c);}
 static void StartEmitter(){
  var palType=Ty2("LightingState");var del=Delegate.CreateDelegate(typeof(Func<>).MakeGenericType(palType),typeof(Table).GetMethod("Palette",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(palType));
  view2=Make2(Ty2("Visuals"),art2,0,0,0f,(Func<Vector3,float>)(p=>-99f),null,null,null,del);
  Go2(view2,"UseStyles",choice2,lib2);
  emitter=new GameObject(new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[tier]);emitter.layer=30;var ps=emitter.AddComponent<ParticleSystem>();var em=ps.emission;em.enabled=false;ps.Stop(true);ps.Clear(true);
  Go2(view2,"Fire",emitter,emitter,0f);if(Convert.ToInt32(Get2(view2,"Live"))!=1)throw new Exception("Default source did not take over");
 }
 static void StopEmitter(){submitting=false;if(view2!=null)Go2(view2,"Close");view2=null;if(emitter)UO.DestroyImmediate(emitter);}
 static void Capture2(string set,int index,float t,float yaw,float pitch,float bg,float f,bool kongo){
  contextMode=kongo;float L=geometry[tier].z*.1f;shiftZ=kongo?ContextZ:.82f;shiftY=kongo?ContextY:.10f;
  string file=index.ToString("D4")+".png";string donor=PathOf("work/ref-"+set+"/"+file);
  submitting=false;if(!File.Exists(donor)){Shot("ref-"+set,index,t,yaw,pitch,bg,f);refs++;}
  cb.Clear();if(kongo){cb.Blit(contextColor,BuiltinRenderTextureType.CameraTarget);cb.SetGlobalTexture("_CameraDepthTexture",contextDepth);}
  cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);cam.transform.position=new Vector3(0,shiftY*L,shiftZ*L)-cam.transform.forward*(L*f);
  cam.backgroundColor=new Color(bg*.90f,bg,bg*1.09f);age2=t;submitting=true;cam.Render();submitting=false;
  RenderTexture.active=rt;snap.ReadPixels(new Rect(0,0,W,H),0,0,false);RenderTexture.active=null;
  string d=PathOf("work/pack"+tile2+"-"+set);Directory.CreateDirectory(d);File.WriteAllBytes(Path.Combine(d,file),snap.EncodeToPNG());submitted++;
 }
 public static void CompareDelivery(){
  try{
   string project=Environment.GetEnvironmentVariable("NAVALFX_ROOT");root=Path.Combine(project,"obj/accepted-ref");tile2=int.Parse(Environment.GetEnvironmentVariable("NAVALFX_QA_TILE"));string install=Path.Combine(project,"obj/installed/independent-"+tile2+"/BepInEx/plugins/NavalFX");
   releaseAsm=Assembly.Load(File.ReadAllBytes(Path.Combine(install,"NavalFX.dll")));Debug.Log("[ArtCheck] actual release DLL "+releaseAsm.GetName()+" "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+" tier="+tile2);
   if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new Exception("Expected D3D11");
   candidate="ccc";RenderSettings.fog=false;cam=new GameObject("Camera").AddComponent<Camera>();playCam=cam;cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.cullingMask=1<<30;
   cam.fieldOfView=21;cam.nearClipPlane=.02f;cam.farClipPlane=90;cam.aspect=(float)W/H;rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rt.Create();cam.targetTexture=rt;
   snap=new Texture2D(W,H,TextureFormat.RGB24,false,true);cb=new CommandBuffer();cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,cb);
   var primitive=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=UO.Instantiate(primitive.GetComponent<MeshFilter>().sharedMesh);var cv=cube.vertices;for(int j=0;j<cv.Length;j++)cv[j]+=Vector3.one*.5f;cube.vertices=cv;cube.RecalculateBounds();primitive.SetActive(false);
   jet=BuildJetClusterMesh();cluster=BuildPyroClusterMesh();var rand=new System.Random(1767);var pixels=new Color32[64*64*64];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32((byte)rand.Next(256),(byte)rand.Next(256),(byte)rand.Next(256),255);
   noise=Field(64,64,64,pixels);noise.wrapMode=TextureWrapMode.Repeat;OpenContext();LoadArtSettings();
   flame=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Reference/NavalFXMuzzle.shader"));smoke=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Reference/NavalFXVolume.shader"));flame.SetTexture("_Roll",Roll());flame.SetTexture("_Noise",noise);flame.SetFloat("_FieldSamples",90);flame.SetTexture("_JetTex",LoadBc3Texture(PathOf("art/runtime-art/muzzle_jet_512.bc3"),1024,512,"jet"));smoke.SetTexture("_Noise",noise);
   art2=Make2(Ty2("Art"),Path.Combine(install,"Art/"+tile2),tile2,null,null);lib2=Make2(Ty2("Cache1Library"));Go2(lib2,"Open",Path.Combine(install,"Cache1/"+tile2),tile2);
   choice2=Make2(Ty2("MuzzleChoice"),(Func<bool>)(()=>false),(Func<object>)(()=>null),new System.Random(4));if((string)Go2(choice2,"Current")!="1")throw new Exception("Standalone default not 2ccc");
   for(int k=0;k<12000;k++){Go2(lib2,"Pump");bool ready=true;foreach(var v in (Array)Get2(lib2,"Volumes")){if((bool)Get2(v,"Failed"))throw new Exception("2ccc volume load failed");ready&=(bool)Get2(v,"Ready");}if(ready)break;Thread.Sleep(1);}
   Camera.onPreCull+=Before2;Camera.onPostRender+=After2;
   for(tier=0;tier<3;tier++){
    string baseName=PathOf("art/runtime-art/muzzle_"+names[tier]+"_512");LoadVolume(baseName+".nfxv");sparks=LoadSparkTracksMesh(baseName+".nfxd","sparks");StartEmitter();
    if(tier==0){for(int j=0;j<=240;j++)Capture2("kongo",j,j/30f,ContextYaw,ContextPitch,.50f,ContextFrame,true);}
    for(int j=0;j<=60;j++)Capture2("side"+tier,j,j/30f,90,4,.14f,5.9f,false);
    for(int j=0;j<=16;j++)Capture2("high"+tier,j,j/12f,238,31,.72f,5.9f,false);
    if(tier==0){for(int j=0;j<=36;j++)Capture2("orbit",j,.33f,90+10*j,12+20*Mathf.Sin(j*Mathf.PI/18),.27f,7.7f,false);}
    float stop=new[]{12f,7.2f,5.15f}[tier];for(int j=0;j<=8;j++)Capture2("tail"+tier,j,stop*j/8f,90,8,.38f,13.8f,false);
    StopEmitter();
   }
   Camera.onPreCull-=Before2;Camera.onPostRender-=After2;Go2(lib2,"Close");Go2(art2,"Close");Debug.Log("[ArtCheck] PASS submitted="+submitted+" independently rendered references="+refs);
  }catch(Exception e){Debug.LogError("[ArtCheck] FAIL "+e);throw;}
 }
}
