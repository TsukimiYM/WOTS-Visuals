using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using P=NavalFX.Cache4_3c.C2Plume;
namespace Tsukimi.NavalFX {
internal sealed class PlumeLibrary {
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
            Field=P.LoadField(dir,low);if(!Field)throw new IOException("plume field load failed");
        }catch{Close();throw;}
    }
    internal void Close(){if(Field)FxResources.Release(Field);Field=null;Shader=null;if(bundle)bundle.Unload(true);bundle=null;}
}
// Original author's sampler/material/axes; submit the original cube explicitly only on accepted player cameras.
internal sealed class PlumeInstance {
    internal readonly P Art;internal readonly Mesh Mesh;internal readonly float Lifetime;
    bool lightEnabled;float last=float.NaN;Vector3 lastWind,lastSun;float lastSea;
    internal PlumeInstance(PlumeLibrary lib,int family,Vector3 pos,Quaternion rot,int layer,int serial){
        var size=family==Tsukimi.NavalFX.Art.Large?P.Size.Large:family==Tsukimi.NavalFX.Art.Medium?P.Size.Medium:P.Size.Small;
        float spacing=size==P.Size.Large?.92f:size==P.Size.Medium?0f:.39f;
        Lifetime=P.Lifetime(size);Art=new P(lib.Shader,lib.Field,size,pos,rot,.1f,spacing,.151f+.373f*((serial-1)%4096),layer,true);
        Art.volume.GetComponent<MeshRenderer>().enabled=false;Mesh=Art.volume.GetComponent<MeshFilter>().sharedMesh;
        Art.CameraGated=true;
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
    internal void Dispose(){LightForCamera(false);if(Art.volume)Art.volume.SetActive(false);Art.Dispose();}
}
}

// Unity 5.6 player's managed profile omits System.IO.InvalidDataException.
namespace NavalFX.Cache4_3c { internal sealed class InvalidDataException:System.IO.IOException { internal InvalidDataException(string message):base(message){} } }
