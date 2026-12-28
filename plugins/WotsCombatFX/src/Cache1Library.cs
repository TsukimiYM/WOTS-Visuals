using System;using System.IO;using UnityEngine;
namespace Tsukimi.NavalFX {
// One LateUpdate queue per scene. The primary library leaves slots 10-12 empty.
// Read Cache1's entries there without giving the primary library ownership of them.
internal sealed class VolumeQueue {
 readonly Art art;
 readonly VolumeArt[] groups;
 internal readonly Cache1Library One;
 string pendingDir;
 int first;
 internal VolumeQueue(Art owner,VolumeArt[] primary,string cache1Dir){
  art=owner;groups=primary;pendingDir=cache1Dir;
  if(cache1Dir!=null)One=new Cache1Library(); // Default artwork; open in the first scene update, no panel required.
 }
 internal Exception Pump(MuzzleChoice policy,bool prewarm){
  Exception failure=null;
  if(pendingDir!=null&&policy!=null&&policy.WantsCache1){
   string dir=pendingDir;pendingDir=null; // One attempt per scene, including missing packs.
   try{One.Open(dir,art.Tile);}catch(Exception ex){failure=ex;}
  }
  // Keep warming after a switch back. Existing slots retain their original resources.
  PumpGroups(groups,One,art,prewarm,ref first);
  return failure;
 }
 internal static void PumpGroups(VolumeArt[] groups,Cache1Library one,Art art,bool prewarm,ref int first){
  int uploads=0;
  for(int i=0;i<groups.Length&&uploads<2;i++){
   int id=(first+i)%groups.Length;
   var cache=one!=null&&Art.IsMuzzle(id)?one.Volumes[id-Art.Large]:groups[id];
   if(cache==null||cache.Ready||cache.Failed)continue;
   int before=cache.Loaded;cache.Pump();
   if(cache.Loaded>before){
    uploads++;
    if(art!=null&&!Art.IsMuzzle(id))art.WarmNoise();
   }
   if(cache.Failed&&prewarm&&id<3)art.Want(id);
  }
  first=(first+1)%groups.Length;
 }
}
internal sealed class Cache1Library {
 internal MuzzleFlashRig Rig;internal Material Material;internal Texture3D Noise;
 internal readonly VolumeArt[] Volumes=new VolumeArt[3];AssetBundle bundle;
 internal static readonly int RegId=Shader.PropertyToID("_ArtRegister");
 readonly Vector4[] inv=new Vector4[3]; readonly float[] rate=new float[3];
 readonly float[][] shift=new float[3][];
 [Serializable] sealed class Registration {public float[] large=null,medium=null,small=null;}
 internal Vector4 Register(int i,int a,int b,float blend){
   if(shift[i]==null){var f=Volumes[i].Frames;var z=new float[f.Length];float k=rate[i],far=inv[i].w;
     for(int j=0;j<f.Length;j++)z[j]=far*(1-Mathf.Exp(-k*f[j].Time));shift[i]=z;}
   Vector4 v=inv[i];v.w=Mathf.Lerp(shift[i][a],shift[i][b],blend);return v;
 }
 internal void Open(string dir,int tile){
  try{
   string sub=dir;foreach(string n in AcceptedArt.Files)PlumeLibrary.Check(Path.Combine(sub,n),AcceptedArt.Id(n));
   RegistrationFrom(Path.Combine(dir,"registration.json"));
   bundle=AssetBundle.LoadFromFile(Path.Combine(dir,"navalfx_cache1.bundle"));if(!bundle)throw new IOException("Cache1 shader bundle");
   Shader jet=bundle.LoadAsset<Shader>("assets/editor/navalfxmuzzle.shader"),vol=bundle.LoadAsset<Shader>("assets/editor/navalfxvolume.shader");
   if(!jet||!vol||!jet.isSupported||!vol.isSupported)throw new NotSupportedException("Cache1 GPU shaders");
   MakeNoise();
   Material=new Material(vol);Material.SetTexture("_Noise",Noise);Rig=new MuzzleFlashRig(dir,tile,jet,bundle.LoadAsset<Texture3D>("assets/editor/releaseroll.asset"),Noise);
   for(int i=0;i<3;i++){string n="muzzle_"+new[]{"large","medium","small"}[i]+"_512.nfxv";
    Volumes[i]=new VolumeArt(Path.Combine(dir,n),tile,null,10+i,AcceptedArt.Id(n));Volumes[i].Want();}
  }catch{Close();throw;}
 }
 bool sharedNoise;
 void RegistrationFrom(string path){
   var spec=JsonUtility.FromJson<Registration>(File.ReadAllText(path));
   float[][] rows={spec.large,spec.medium,spec.small};for(int j=0;j<3;j++){var q=rows[j];if(q==null||q.Length!=5||q[0]<=0||q[1]<=0||q[2]<=0||q[4]<=0)throw new IOException("Invalid smoke registration");inv[j]=new Vector4(1f/q[0],1f/q[1],1f/q[2],q[3]);rate[j]=q[4];}
 }
 void MakeNoise(){
   Noise=new Texture3D(64,64,64,TextureFormat.RGBA32,false);Noise.wrapMode=TextureWrapMode.Repeat;Noise.filterMode=FilterMode.Bilinear;
   var rand=new System.Random(1767);var pixels=new Color32[64*64*64];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32((byte)rand.Next(256),(byte)rand.Next(256),(byte)rand.Next(256),255);
   Noise.SetPixels32(pixels,0);Noise.Apply(false,true);
 }
 internal void BindVariant(int id,string root,int tile,Shader fire,Shader smoke,Texture3D roll,Cache1Library common) {
  if(!fire||!smoke||!fire.isSupported||!smoke.isSupported||!roll||roll.width!=192||roll.height!=192||roll.depth!=1152)throw new IOException("Incomplete variant shaders/texture");
  string ext=Path.Combine(root,"Four");string data=id==0?root:Path.Combine(ext,FourWarm.Tags[id-1]);
  RegistrationFrom(id==0?Path.Combine(root,"registration.json"):Path.Combine(ext,"registration.json"));
  if(common==null)MakeNoise();else{sharedNoise=true;Noise=common.Noise;}
  Rig=common==null?new MuzzleFlashRig(root,tile,fire,roll,Noise):new MuzzleFlashRig(common.Rig,fire,roll,Noise);
  Material=new Material(smoke);Material.SetTexture("_Noise",Noise);
  for(int i=0;i<3;i++){string n="muzzle_"+new[]{"large","medium","small"}[i]+"_512.nfxv";
   Volumes[i]=new VolumeArt(Path.Combine(data,n),tile,null,10+i,id==0?AcceptedArt.Id(n):FourManifest.Id(FourWarm.Tags[id-1]+"/"+n));Volumes[i].Want();}
 }
 // Standalone proof entry point. Production pumps these groups through VolumeQueue.
 int first;
 internal void Pump(){VolumeQueue.PumpGroups(Volumes,null,null,false,ref first);}
 internal void Close(){for(int i=0;i<3;i++){if(Volumes[i]!=null)Volumes[i].Close();Volumes[i]=null;shift[i]=null;}if(Rig!=null)Rig.Dispose();Rig=null;
  if(Material)FxResources.Release(Material);Material=null;if(!sharedNoise&&Noise)FxResources.Release(Noise);Noise=null;if(bundle)bundle.Unload(true);bundle=null;}
}
}
