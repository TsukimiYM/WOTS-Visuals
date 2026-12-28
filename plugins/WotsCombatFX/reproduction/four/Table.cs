// Editor still-life stage. Standalone D3D11, no runtime components.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
public static partial class Table{
 const int W=864,H=540;
 static string root,mode;
 static Camera cam;
 static RenderTexture rt;
 static Texture2D snap;
 static CommandBuffer cb;
 static Mesh cube,jet,cluster,sparks;
 static Material flame,smoke;
 static Texture3D noise;
 static string candidate;
 static string CurrentArt(){return candidate=="3c"?"art/":"../cache1_"+candidate+"/art/";}
 static bool showSmoke=true,showFire=true;
 [Serializable] class ArtSettings { public float[] large, medium, small; }
 static Vector4[] reg=new Vector4[3];static float[] rates=new float[3];
 static void LoadArtSettings(bool current){
  var r=JsonUtility.FromJson<ArtSettings>(File.ReadAllText(PathOf(current?"art/registration.json":"../cache1_2ccc/art/registration.json")));
  float[][] ar={r.large,r.medium,r.small};
  for(int i=0;i<3;i++){float[] x=ar[i];if(x.Length!=5||x[0]<=0||x[1]<=0||x[2]<=0||x[4]<=0)throw new IOException("Invalid art registration");
   reg[i]=new Vector4(x[0],x[1],x[2],x[3]);rates[i]=x[4];}
 }
 static int tier; static float shiftZ=.82f,shiftY=.10f;
 static Vector4[] geometry={new Vector4(15.6f,3.45f,48.5f,34),new Vector4(9.8f,2.15f,29.5f,20.5f),new Vector4(5.5f,1.25f,16.2f,11.2f)};
 static Vector4[] timing={new Vector4(.098f,.48f,.24f,4.2f),new Vector4(.078f,.39f,.19f,2.8f),new Vector4(.058f,.29f,.15f,1.5f)};
 static string[] names={"large","medium","small"};
 static string PathOf(string name){return Path.GetFullPath(Path.Combine(root,name));}
 static Texture3D Field(int x,int y,int z,Color32[] col){
  var tex=new Texture3D(x,y,z,TextureFormat.RGBA32,false);tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
  tex.SetPixels32(col,0);tex.Apply(false,true);return tex;
 }
 static Texture3D Roll(){
  var b=File.ReadAllBytes(PathOf(candidate=="ccc"?"../cache1_2ccc/art/roll.rgba":CurrentArt()+"roll.rgba"));var data=new Color32[192*192*1152];
  if(b.Length!=data.Length*4)throw new IOException("roll length");
  for(int i=0,j=0;i<data.Length;i++,j+=4)data[i]=new Color32(b[j],b[j+1],b[j+2],b[j+3]);
  return Field(192,192,1152,data);
 }
 class Key{public float t;public Vector3 lo,size,inv;public Texture3D tex;}
 static Key[] bank;
 static int dim;
 static Vector3 Vec(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
 static void LoadVolume(string path){
  if(bank!=null)foreach(var a in bank)UnityEngine.Object.DestroyImmediate(a.tex);
  using(var r=new BinaryReader(File.OpenRead(path))){
   if(r.ReadUInt32()!=0x3156464E)throw new IOException("NFV1");
   dim=r.ReadInt32();int n=r.ReadInt32();r.ReadSingle();bank=new Key[n];
   for(int i=0;i<n;i++){
    r.BaseStream.Position=16+i*36;
    Key a=bank[i]=new Key();a.t=r.ReadSingle();a.lo=Vec(r);a.size=Vec(r);
    a.inv=new Vector3(1/a.size.x,1/a.size.y,1/a.size.z);
    int start=16+n*36+r.ReadInt32(),end=start+r.ReadInt32();
    r.BaseStream.Position=start;var pix=new Color32[dim*dim*dim];int p=0;
    while(r.BaseStream.Position<end){
     int code=r.ReadByte(),len=(code&127)+1;
     if(code>127)p+=len;else for(int j=0;j<len;j++)pix[p++]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
    }
    if(p!=pix.Length||r.BaseStream.Position!=end)throw new IOException("bad volume");
    a.tex=Field(dim,dim,dim,pix);
   }
  }
 }
 static void Shot(string dir,int index,float t,float yaw,float pitch,float bg,float framing){
  Vector4 s=timing[tier],g=geometry[tier];
  float L=g.z*.1f; // locked camera: no age-based pull or target shifts
   Vector3 target=new Vector3(0,shiftY*L,shiftZ*L);
  cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
  cam.transform.position=target-cam.transform.forward*(L*framing);
  cam.backgroundColor=new Color(bg*.90f,bg,bg*1.09f);
  int a=0;while(a<bank.Length-2&&bank[a+1].t<t)a++;
  Key u=bank[a],v=bank[a+1];Vector3 lo=Vector3.Min(u.lo,v.lo),size=Vector3.Max(u.lo+u.size,v.lo+v.size)-lo;
  var b=new MaterialPropertyBlock();b.SetVector("_MuzzleTime",new Vector4(t,s.x,s.y,.1f));
  if(candidate!="2c"){
   Vector4 rr=reg[tier];float k=rates[tier],mix=Mathf.Clamp01((t-u.t)/(v.t-u.t));
   float dz=rr.w*Mathf.Lerp(1-Mathf.Exp(-k*u.t),1-Mathf.Exp(-k*v.t),mix);
   b.SetVector("_ArtRegister",new Vector4(1/rr.x,1/rr.y,1/rr.z,dz));
  }else b.SetVector("_ArtRegister",new Vector4(1,1,1,0));
  b.SetVector("_MuzzleGeom",g);b.SetVector("_SeaBlast",contextMode?new Vector4(0,0,2,1):Vector4.zero);if(contextMode){b.SetFloat("_UseDepth",1);b.SetTexture("_CameraDepthTexture",contextDepth);}b.SetVector("_FlashColor",new Vector4(0,0,0,-99));
  b.SetVector("_SunColor",new Vector4(1,.965f,.89f,1));b.SetVector("_AmbColor",new Vector4(.67f,.73f,.82f,1));
  b.SetVector("_SunLocal",new Vector3(-.40f,.86f,.31f));b.SetVector("_MuzzleV13",new Vector4(1,s.z,s.w,0));
  b.SetVector("_BlastStyle",new Vector4(tier==0?.65f:tier==1?.38f:.22f,0,0,0));
  b.SetFloat("_Blend",Mathf.Clamp01((t-u.t)/(v.t-u.t)));b.SetFloat("_Sec",t);b.SetFloat("_MeterScale",.1f);b.SetFloat("_Steps",dim);
  b.SetVector("_UnionLo",lo);b.SetVector("_UnionSize",size);b.SetVector("_LoA",u.lo);b.SetVector("_LoB",v.lo);
  b.SetVector("_InvSizeA",u.inv);b.SetVector("_InvSizeB",v.inv);b.SetTexture("_FieldA",u.tex);b.SetTexture("_FieldB",v.tex);
  var mat=Matrix4x4.TRS(lo*.1f,Quaternion.identity,size*.1f);
  cb.Clear();if(contextMode){cb.Blit(contextColor,BuiltinRenderTextureType.CameraTarget);cb.SetGlobalTexture("_CameraDepthTexture",contextDepth);}int cuts=t>.055f&&t<s.y?8:1;
  for(int j=cuts-1;j>=0;j--){
   float z=L*(framing-1.24f+2.48f*j/cuts);
   b.SetVector("_DepthSlice",cuts==1?Vector4.zero:new Vector4(z,z+L*2.48f/cuts,0,0));
   if(showSmoke && t>.055f && t<=bank[bank.Length-1].t)cb.DrawMesh(cube,mat,smoke,0,0,b);
   if(showFire && t<s.y){
    cb.DrawMesh(sparks,Matrix4x4.identity,flame,0,2,b);
    cb.DrawMesh(cluster,Matrix4x4.identity,flame,0,1,b);
    if(t<s.x)cb.DrawMesh(jet,Matrix4x4.identity,flame,0,0,b);
   }
  }
  cam.Render();RenderTexture.active=rt;snap.ReadPixels(new Rect(0,0,W,H),0,0,false);RenderTexture.active=null;
  string folder=PathOf("work/"+dir);Directory.CreateDirectory(folder);File.WriteAllBytes(Path.Combine(folder,index.ToString("D4")+".png"),snap.EncodeToPNG());
 }
 static void Series(string version){
  candidate=version;bool c=version=="2c",ccc=version=="ccc",fresh=version.StartsWith("3c");
  string folder=ccc?"../cache1_2ccc/art/runtime-art/":c?"../cache1_2c/assets/runtime-art/":"art/runtime-art/";
  AssetBundle bundle=null;
  if(c){
   bundle=AssetBundle.LoadFromFile(PathOf("../cache1_2c/candidate/navalfx_cache1.bundle"));
   if(!bundle)throw new IOException("Missing 2c reference");
   flame=new Material(bundle.LoadAsset<Shader>("assets/editor/navalfxmuzzle.shader"));
   smoke=new Material(bundle.LoadAsset<Shader>("assets/editor/navalfxvolume.shader"));
   flame.SetTexture("_AxialField",bundle.LoadAsset<Texture3D>("assets/editor/cacheaxial.asset"));
   flame.SetTexture("_LobeField",bundle.LoadAsset<Texture3D>("assets/editor/cachelobes.asset"));
   flame.SetTexture("_PyroTex",LoadBc3Texture(PathOf(folder+"muzzle_pyro_512.bc3"),2048,2048,"pyro"));
   flame.SetFloat("_FieldSamples",9);
  }else{
   string src=ccc?"Assets/Editor/Original/":"Assets/Editor/";
   flame=new Material(AssetDatabase.LoadAssetAtPath<Shader>(src+"NavalFXMuzzle.shader"));
   smoke=new Material(AssetDatabase.LoadAssetAtPath<Shader>(src+"NavalFXVolume.shader"));
   flame.SetTexture("_Roll",Roll());flame.SetTexture("_Noise",noise);flame.SetFloat("_FieldSamples",90);
  }
  if(!flame.shader.isSupported||!smoke.shader.isSupported)throw new Exception("Unsupported shaders");
  flame.SetTexture("_JetTex",LoadBc3Texture(PathOf(folder+"muzzle_jet_512.bc3"),1024,512,"jet"));smoke.SetTexture("_Noise",noise);
  for(tier=0;tier<3;tier++){
   if(tier!=0 && (mode=="ship"||mode=="isolate"||mode=="proof"))break;
   string file=PathOf(folder+"muzzle_"+names[tier]+"_512");
   LoadVolume(fresh?PathOf(CurrentArt()+"runtime-art/muzzle_"+names[tier]+"_512.nfxv"):file+".nfxv");sparks=LoadSparkTracksMesh(file+".nfxd","spark");
   string tag=version+tier;shiftZ=.68f;shiftY=.045f;
   float[] key={.0167f,.0333f,.05f,.075f,.10f,.125f,.15f,.18f,.21f,.24f,.27f,.30f,.34f,.38f,.42f,.46f,.50f,.55f,.63f,.8f,1.02f,1.35f,1.70f};
   if(mode=="profile"){
    shiftZ=.84f;shiftY=.105f;
    int[] frames={24,41,50,60,64,72,80,89,96,105,113,120,132,144,154,168,186,198,216};
    foreach(int j in frames){
     float t=j<144?j/240f:.6f+(j-144)/60f;
     t*=tier==0?1f:tier==1?.79f:.59f;
     Shot("profile"+tag,j,t,90,4,.68f,4.85f);
     if(tier==0){
      Shot("back"+tag,j,t,260,12,.68f,4.85f);
      Shot("tilt"+tag,j,t,125,29,.68f,4.85f);
      showFire=false;Shot("soot"+tag,j,t,90,4,.68f,4.85f);showFire=true;
      showSmoke=false;Shot("glow"+tag,j,t,90,4,.68f,4.85f);showSmoke=true;
     }
    }
   }else if(mode=="pilot"||mode=="controls"||mode=="isolate"){
    for(int j=0;j<key.Length;j++){
     if(mode=="isolate"){
      if(j<2||j>16)continue;
      showSmoke=false;Shot("fire"+tag,j,key[j],90,4,.68f,3.8f);
      showSmoke=true;showFire=false;Shot("smoke"+tag,j,key[j],90,4,.68f,3.8f);showFire=true;
     }else{
      Shot("pilot"+tag,j,key[j],90,4,.68f,3.8f);Shot("angle"+tag,j,key[j],241,28,.125f,3.8f);
     }
    }
   }else if(mode=="proof"){
    Shot("proof"+tag,0,.15f,90,4,.68f,3.8f);
   }else if(mode=="ship"){
    shiftZ=ContextZ;shiftY=ContextY;
    for(int j=0;j<=240;j++)Shot("ship"+tag,j,j/60f,ContextYaw,ContextPitch,.50f,ContextFrame);
   }else{
    int last=tier==0?234:200;
    for(int j=0;j<=last;j++){
     float t=j<144?j/240f:.60f+(j-144)/60f;
     if(tier>0&&j<144&&j%4!=0)continue;
     shiftZ=.84f;shiftY=.105f;Shot("side"+tag,j,t,90,4,.68f,4.85f);
     Shot("high"+tag,j,t,241,28,.125f,5.85f);
    }
    if(fresh||ccc&&tier==0){
     float dur=new float[]{12f,7.2f,5.15f}[tier];shiftZ=1.36f;shiftY=.64f;
     for(int j=0;j<=Mathf.CeilToInt((dur+.25f)*30);j++)Shot("life"+tag,j,j/30f,90,8,.38f,13.8f);
    }
    if(fresh && tier==0){
     shiftZ=.68f;shiftY=.055f;float[] ages={.092f,.21f,.32f,.54f,1.15f};
     for(int j=0;j<ages.Length;j++)for(int k=0;k<=120;k++)Shot("orbit"+version+"_"+j,k,ages[j],90+3*k,12+22*Mathf.Sin(k*Mathf.PI/60),.28f,5.85f);
    }
   }
   UnityEngine.Object.DestroyImmediate(sparks);
   Debug.Log("[plate] "+version+" "+tier);
  }
  cb.Clear();if(bank!=null){foreach(var a in bank) UnityEngine.Object.DestroyImmediate(a.tex);bank=null;}
  if(bundle!=null)bundle.Unload(true);else UnityEngine.Object.DestroyImmediate(flame.GetTexture("_Roll"));
  UnityEngine.Object.DestroyImmediate(flame);UnityEngine.Object.DestroyImmediate(smoke);
 }
 public static void Run(){
  root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../"));
  string[] args=Environment.GetCommandLineArgs();mode=args[Array.IndexOf(args,"-plate")+1];
  Debug.Log("[device] "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType);
  cam=new GameObject("Studio").AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.cullingMask=0;
  cam.fieldOfView=21;cam.nearClipPlane=.02f;cam.farClipPlane=90;cam.aspect=(float)W/H;
  rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rt.Create();cam.targetTexture=rt;
  snap=new Texture2D(W,H,TextureFormat.RGB24,false,true);
  cb=new CommandBuffer();cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,cb);
  var go=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
  var vert=cube.vertices;for(int i=0;i<vert.Length;i++)vert[i]+=Vector3.one*.5f;cube.vertices=vert;cube.RecalculateBounds();go.SetActive(false);
  jet=BuildJetClusterMesh();cluster=BuildPyroClusterMesh();
  var rand=new System.Random(1767);var pix=new Color32[64*64*64];
  for(int i=0;i<pix.Length;i++)pix[i]=new Color32((byte)rand.Next(256),(byte)rand.Next(256),(byte)rand.Next(256),255);
  noise=Field(64,64,64,pix);noise.wrapMode=TextureWrapMode.Repeat;
  if(mode=="ship")OpenContext();
  if(mode=="controls"||mode=="comparisons"||mode=="isolate"||mode=="ship"){LoadArtSettings(false);if(mode!="ship")Series("2c");Series("ccc");}
  if(mode!="controls"&&mode!="comparisons"&&mode!="isolate"){LoadArtSettings(true);Series("3c");if(mode!="profile"){Series("3cc");Series("3ccc");}}
  Debug.Log("[studio] complete");
 }
}
