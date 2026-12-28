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
  if(cache1Dir!=null)One=new Cache1Library(); // Empty until the panel requests it.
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
 static string Id(string n){switch(n){case "muzzle_jet_256.bc3":return "776f733c7c544891a6aa721f04c2c76fa31340f2d4efed72d79bb77d4a7369e6";
case "muzzle_jet_512.bc3":return "45a7e43a0ffb0d9fd7cb0eab73734efed1fe21095d7ae0c1edcf7fb0d7ba7b9b";
case "muzzle_large_256.nfxd":return "35e8bf804a6d6284a89d0767a793afeadb9865dd9e89d68bd545efdacc505c64";
case "muzzle_large_256.nfxv":return "f06ec903c82df42e6d1ea3d08d5979714316ddc911990c415ac34e70d98ce4e1";
case "muzzle_large_512.nfxd":return "6a09f5bc7a24ab3659575cd3d476e6929a19b6a501fc9ce0f077c88dafdb9731";
case "muzzle_large_512.nfxv":return "0548b75c99808a7c617ef036fb3318884b4e54744dea18e68eb95db6747f0d60";
case "muzzle_medium_256.nfxd":return "659f3449c500bbaab8943e11f8e20c9a2c7bd886a2277d73728f5392616ea6a9";
case "muzzle_medium_256.nfxv":return "e133c79dbe273cd2e2417643352457a5aebff566d6066b19b1e10f4b941155c0";
case "muzzle_medium_512.nfxd":return "758286bd635dd14363d241e2c0e95c8b82d52a9573f54eeaf74e463342f97e8e";
case "muzzle_medium_512.nfxv":return "5ecf5c43c138c985cf70036f7a63e324fce29b6d7ea991c268641613e5a98134";
case "muzzle_pyro_256.bc3":return "f01a7b310e75d55cfb71cae7181f9e1d3a74845d0fc734c9dc2bfade0f86e996";
case "muzzle_pyro_512.bc3":return "123a1fea80c590297ec12189cd433037539df6bab864a6071291680facfb4e05";
case "muzzle_small_256.nfxd":return "bf90ee04103a3c68f5c0342a5e7ce19a0b80dbc3d8c19cf1a4ee51eb2ec60a50";
case "muzzle_small_256.nfxv":return "862c61057c5f8e29c49db47e12bc624d3985ffa515a83d1800cfd3af7ebef98c";
case "muzzle_small_512.nfxd":return "99404e34f7841956fabb27565f5c437e70b7dba8736a258deadbb8704087c367";
case "muzzle_small_512.nfxv":return "248a18d4ecfa2010d07c54dea28210ef71a1fc5edd9f8882df64fb9ce8b58bec";
default:return "";}}
 internal void Open(string dir,int tile){
  try{
   foreach(string stem in new[]{"jet","pyro","large","medium","small"}){
    string n="muzzle_"+stem+"_"+tile+(stem=="jet"||stem=="pyro"?".bc3":".nfxd");
    PlumeLibrary.Check(Path.Combine(dir,n),Id(n));}
   PlumeLibrary.Check(Path.Combine(dir,"navalfx_cache1.bundle"),"85e3d3cf7c4575d2f700100074d32e5cb41bb928d3265470978c12fe99ec0eeb");
   bundle=AssetBundle.LoadFromFile(Path.Combine(dir,"navalfx_cache1.bundle"));if(!bundle)throw new IOException("Cache1 shader bundle");
   Shader jet=bundle.LoadAsset<Shader>("assets/editor/navalfxmuzzle.shader"),vol=bundle.LoadAsset<Shader>("assets/editor/navalfxvolume.shader");
   if(!jet||!vol||!jet.isSupported||!vol.isSupported)throw new NotSupportedException("Cache1 GPU shaders");
   Noise=new Texture3D(64,64,64,TextureFormat.RGBA32,false);Noise.wrapMode=TextureWrapMode.Repeat;Noise.filterMode=FilterMode.Bilinear;
   var rand=new System.Random(1767);var pixels=new Color32[64*64*64];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32((byte)rand.Next(256),(byte)rand.Next(256),(byte)rand.Next(256),255);
   Noise.SetPixels32(pixels,0);Noise.Apply(false,true);
   Material=new Material(vol);Material.SetTexture("_Noise",Noise);Rig=new MuzzleFlashRig(dir,tile,jet,bundle.LoadAsset<Texture3D>("assets/editor/cacheaxial.asset"),bundle.LoadAsset<Texture3D>("assets/editor/cachelobes.asset"));
   for(int i=0;i<3;i++){string n="muzzle_"+new[]{"large","medium","small"}[i]+"_"+tile+".nfxv";
    Volumes[i]=new VolumeArt(Path.Combine(dir,n),tile,null,10+i,Id(n));Volumes[i].Want();}
  }catch{Close();throw;}
 }
 // Standalone proof entry point. Production pumps these groups through VolumeQueue.
 int first;
 internal void Pump(){VolumeQueue.PumpGroups(Volumes,null,null,false,ref first);}
 internal void Close(){for(int i=0;i<3;i++){if(Volumes[i]!=null)Volumes[i].Close();Volumes[i]=null;}if(Rig!=null)Rig.Dispose();Rig=null;
  if(Material)FxResources.Release(Material);Material=null;if(Noise)FxResources.Release(Noise);Noise=null;if(bundle)bundle.Unload(true);bundle=null;}
}
}
