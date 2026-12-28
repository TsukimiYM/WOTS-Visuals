using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using P=NavalFX.Cache4_3c.C2Plume;
namespace Tsukimi.NavalFX {
internal sealed class PlumeLibrary {
    internal Hot44 Effects;string optPath;int optTier;
    internal void OpenOptimizations(string original,int tile){optPath=Hot44.Root(original);optTier=tile;var v=new Hot44();try{v.Open(optPath,tile);Effects=v;}catch(Exception ex){v.Dispose();Effects=null;Debug.LogWarning("[NavalFX 4-4] original 4-3c route active: "+ex.Message);}}
    internal void SuspendCache(bool suspend){if(Effects==null)return;if(suspend&&Effects.Live!=null)Effects.Live.Clear();if(Effects.Bank!=null){Effects.Bank.Dispose();Effects.Bank=null;}if(!suspend)try{Effects.Bank=new PageBank(optPath,optTier);}catch(Exception e){Debug.LogWarning("[NavalFX 4-4] smoke cache unavailable: "+e.Message);}}
    internal Shader Shader;internal Texture3D Field;AssetBundle bundle;
    internal static void Check(string path,string expected){using(var f=File.OpenRead(path))using(var h=SHA256.Create()){
        if(!String.Equals(BitConverter.ToString(h.ComputeHash(f)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))
            throw new IOException("CombatFX mismatch: "+Path.GetFileName(path));}}
    internal void Open(string dir,int tile){if(!SystemInfo.supports3DTextures||SystemInfo.graphicsShaderLevel<40)throw new NotSupportedException("3D plume unsupported");
        try{bool low=tile==256;string file=Path.Combine(dir,"navalfx_cache4_3c.bundle");
            Check(file,"4CC1E4C426FD773946DC4734D545C4327965A066C4A6D4E77368FA53A04E0D2E");
            Check(Path.Combine(dir,low?"roll80.rgba":"roll128.rgba"),low?"3214F8A7F1DE7B4AD1872F2FADF38168F1BBAD2CACB59961C29CB712CEA9E7DA":"499641327C0F3B85010AFF33566EF0901E2EA6543B92BC0B4280E12BDBCEC28A");
            bundle=AssetBundle.LoadFromFile(file);if(!bundle)throw new IOException("plume bundle load failed");
            Shader=bundle.LoadAsset<Shader>("assets/editor/c2plume.shader");if(!Shader||!Shader.isSupported)throw new NotSupportedException("plume shader unsupported");
            Field=P.LoadField(dir,low);if(!Field)throw new IOException("plume field load failed");OpenOptimizations(dir,tile);
        }catch{Close();throw;}
    }
    internal void OpenPrepared(string dir,int tile,Color32[] pixels,ref PageBank bank){
        if(!SystemInfo.supports3DTextures||SystemInfo.graphicsShaderLevel<40)throw new NotSupportedException("3D plume unsupported");
        int n=tile==256?80:128;if(pixels==null||pixels.Length!=n*n*n||bank==null)throw new IOException("optional data not verified");
        try{bundle=AssetBundle.LoadFromFile(Path.Combine(dir,"navalfx_cache4_3c.bundle"));if(!bundle)throw new IOException("optional shader bundle");
            Shader=bundle.LoadAsset<Shader>("assets/editor/c2plume.shader");if(!Shader||!Shader.isSupported)throw new IOException("optional shader");
            Field=new Texture3D(n,n,n,TextureFormat.RGBA32,false);Field.name="NavalFX/OptionalHot/field";Field.wrapMode=TextureWrapMode.Repeat;Field.filterMode=FilterMode.Bilinear;Field.SetPixels32(pixels);Field.Apply(false,true);
            optPath=Hot44.Root(dir);optTier=tile;Effects=new Hot44();Effects.OpenChecked(optPath,ref bank);
        }catch{Close();throw;}
    }
    internal void Close(){if(Effects!=null)Effects.Dispose();Effects=null;if(Field)FxResources.Release(Field);Field=null;Shader=null;if(bundle)bundle.Unload(true);bundle=null;}
}
// Original author's sampler/material/axes; submit the original cube explicitly only on accepted player cameras.
internal sealed class PlumeInstance {
    readonly Hot44Material route;bool routeFailed;internal Material ForDraw(float age,UnityEngine.Rendering.CommandBuffer cb){if(route==null||routeFailed)return Art.material;try{return route.Pick(Art,age,cb);}catch(Exception ex){routeFailed=true;Debug.LogWarning("[NavalFX 4-4] keeping original material on optional route failure: "+ex.Message);return Art.material;}}
    internal readonly P Art;internal readonly Mesh Mesh;internal readonly float Lifetime;
    bool lightEnabled;float last=float.NaN;Vector3 lastWind,lastSun;float lastSea;
    internal PlumeInstance(PlumeLibrary lib,int family,Vector3 pos,Quaternion rot,int layer,int serial){
        var size=family==Tsukimi.NavalFX.Art.Large?P.Size.Large:family==Tsukimi.NavalFX.Art.Medium?P.Size.Medium:P.Size.Small;
        float spacing=size==P.Size.Large?.92f:size==P.Size.Medium?0f:.39f;
        Lifetime=P.Lifetime(size);Art=new P(lib.Shader,lib.Field,size,pos,rot,.1f,spacing,.151f+.373f*((serial-1)%4096),layer,true);
        Art.volume.GetComponent<MeshRenderer>().enabled=false;Mesh=Art.volume.GetComponent<MeshFilter>().sharedMesh;
        Art.CameraGated=true;if(lib.Effects!=null)route=new Hot44Material(lib.Effects,size,(serial-1)%4096);
    }
    internal void Sample(float age,Vector3 wind,Vector3 sun,float sea){
        if(age==last&&wind==lastWind&&sun==lastSun&&sea==lastSea)return;
        if(float.IsNaN(last)||sun.x!=lastSun.x||sun.y!=lastSun.y||sun.z!=lastSun.z)Art.SetSun(sun);
        Art.Sample(age,wind,sea);last=age;lastWind=wind;lastSun=sun;lastSea=sea;
    }
    internal void Shift(Vector3 delta){Art.Shift(delta);last=float.NaN;}
    internal void LightForCamera(bool visible){
        bool next=visible&&Art.LightWanted;
        if(next==lightEnabled)return;
        lightEnabled=next;if(Art.bounce)Art.bounce.enabled=next;
    }
    internal void Dispose(){LightForCamera(false);if(Art.volume)Art.volume.SetActive(false);if(route!=null)route.Close();Art.Dispose();}
}
}

// Unity 5.6 player's managed profile omits System.IO.InvalidDataException.
namespace NavalFX.Cache4_3c { internal sealed class InvalidDataException:System.IO.IOException { internal InvalidDataException(string message):base(message){} } }
