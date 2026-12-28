using UnityEngine;
using System.IO;
namespace NavalFX.Cache4_3c {
 // One volume for the rapidly merging jets of one mount. Keep the firing pose fixed.
 public sealed class C2Plume {
    public enum Size { Small, Medium, Large }
    public static float Lifetime(Size size){return size==Size.Large?18f:size==Size.Medium?11f:7f;}
    public static Texture3D LoadField(string directory,bool low){
        return TextureFile(directory,low?80:128,"roll");
    }
    public static Texture3D TextureFile(string directory,int n,string stem){
        byte[] b=File.ReadAllBytes(Path.Combine(directory,stem+n+".rgba"));
        if(b.Length!=4*n*n*n)throw new InvalidDataException("C2 field size");
        Color32[] c=new Color32[n*n*n];
        for(int i=0,j=0;i<c.Length;i++,j+=4)c[i]=new Color32(b[j],b[j+1],b[j+2],b[j+3]);
        var t=new Texture3D(n,n,n,TextureFormat.RGBA32,false);
        t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Bilinear;
        t.SetPixels32(c);t.Apply(false,true);return t;
    }
    public readonly GameObject volume;
    public readonly Material material;
    public readonly Light bounce;
    internal bool CameraGated,LightWanted,Transparent;
    readonly Size size;
    readonly float scale,clock,unit,seed,spacing;
    readonly Quaternion axis;
    Vector3 start;
    public Vector4 Radiation {get;private set;}
    public Vector4 Wash {get;private set;}
    public C2Plume(Shader shader,Texture3D field,Size caliber,Vector3 muzzle,Quaternion direction,
                   float unitsPerMetre,float halfSpacingMetres,float phase,int layer,bool useLight=true){
        size=caliber;start=muzzle;axis=direction;unit=unitsPerMetre;seed=phase;spacing=halfSpacingMetres;
        scale=size==Size.Large?1f:size==Size.Medium?.59f:.345f;
        clock=size==Size.Large?1f:size==Size.Medium?.645f:.475f;
        volume=GameObject.CreatePrimitive(PrimitiveType.Cube);
        volume.GetComponent<Collider>().enabled=false;
        volume.layer=layer;volume.name="Cache4_3c "+size;
        var renderer=volume.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        material=new Material(shader);renderer.sharedMaterial=material;
        material.SetTexture("_Eddy",field);
        material.SetFloat("_Steps",field.width==128?208:field.width==80?112:100);
        volume.transform.rotation=axis;
        SetSun(new Vector3(-.54f,.78f,-.30f));
        if(useLight){
            bounce=new GameObject("Cache4_3c bounce").AddComponent<Light>();
            bounce.type=LightType.Point;bounce.range=unit*scale*42;
            bounce.shadows=LightShadows.None;bounce.renderMode=LightRenderMode.ForcePixel;
        }
        Sample(-1,Vector3.zero,0);
    }
    public void SetSun(Vector3 toSun){
        Vector3 l=Quaternion.Inverse(axis)*toSun.normalized;
        material.SetVector("_KeyC4",new Vector4(l.x,l.y,l.z,0));
    }
    public void Shift(Vector3 delta){start+=delta;}
    static float Ease(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
    // Match ignition position and velocity at 85 ms. Integrate an exponential
    // velocity decay, then ease the slope back to 1 over the final 600 ms.
    // d and v are the 4.3 lead and its derivative at the join. k ensures zero
    // residual offset at 1.6 s. The envelope never runs slower than 1-k.
    static float Expansion(float u,float burn){
        const float join=.085f, d=.17789094f, v=1.46917146f, rate=16f;
        const float k=(d+v/rate)/(1.60f-join-.30f-1f/rate);
        float x=u-join;
        if(x<=0)return burn;
        float end=Mathf.Max(0,u-1f);
        return u+d+(v+k)*(1-Mathf.Exp(-rate*x))/rate-k*x+k*end*end/1.2f;
    }
    // Wind is in world metres per second. Pass elapsed simulation seconds, including pauses.
    public void Sample(float seconds,Vector3 wind,float seaY){
        bool live=seconds>=0 && seconds<Lifetime(size);
        if(volume.activeSelf!=live)volume.SetActive(live);
        LightWanted=false;Transparent=!live;
        if(!live&&bounce&&bounce.enabled)bounce.enabled=false;
        Radiation=Wash=Vector4.zero;
        if(!live)return;
        // Combustion sets the flash and light. Momentum sets the envelope.
        // Avoid retiming the entire volume when its hot core goes out.
        float u=seconds/clock, t=u, age=seconds/Lifetime(size), burn=u;
        if(u<1.60f){
            burn=u+.145f*(1-Mathf.Exp(-12*u))*Mathf.Exp(-1.5f*u)+1.23f*u*Mathf.Exp(-.97f*u);
            burn=Mathf.Min(burn,1.60f); // limit only after extinction
            t=Expansion(u,burn);
            age=t*clock/Lifetime(size);
        }
        material.SetFloat("_Burn",burn);
        float push=1-Mathf.Exp(-4.8f*t), lead=1-Mathf.Exp(-26*t);
        float length=.45f+14*lead+30*push+9*Mathf.Log(1+t*1.6f);
        float radius=.25f+3.2f*lead+10.7f*(1-Mathf.Exp(-3.9f*t))+3.6f*Mathf.Log(1+2*t);
        // Entrainment thins the neck before it reaches the outer cloud.
        float spread=1+.82f*age;
        radius*=spread*(.635f+.34f*Ease(t/1.2f));
        float lift=scale*(4.5f*t/(1+.070f*t)+2.8f*push*t/(1+t));
        Vector3 drift=wind*(seconds-.72f*(1-Mathf.Exp(-seconds/.72f)))+Vector3.up*lift;
        float len=length*scale, rad=radius*scale;
        Vector3 forward=axis*Vector3.forward;
        float coast=Mathf.Max(0,t-.29f);
        float detach=scale*7.2f*Mathf.Log(1+coast*coast/(.42f+coast));
        Vector3 origin=start+unit*(drift+forward*detach);
        float tail=1-Mathf.Exp(-1.24f*coast*coast/(.65f+coast));
        Vector3 shear=Quaternion.Inverse(axis)*wind;
        material.SetVector("_Drift",new Vector4(shear.x,shear.y,shear.z,0)*(.023f*tail));
        float halfZ=len*(.70f+.23f*tail)+.53f*rad;
        float halfR=rad*1.68f+spacing;
        volume.transform.position=origin+forward*(len*.5f*unit);
        volume.transform.localScale=2*unit*new Vector3(halfR,halfR,halfZ);
        material.SetVector("_Shape",new Vector4(halfR/rad,halfZ/len,spacing/rad,seed));
        float visibility=(1-Ease((age-.65f)/.35f))/(1+10*age*age);
        // After .65 life all sizes have zero jet and glow. With the original
        // late/disperse curves even mass+mist < 1.84. Leave generous headroom
        // below the original shader's 0.001 gate. Do not shorten the lifetime.
        Transparent=age>.66f&&visibility<.0005f;
        material.SetVector("_TimeC2",new Vector4(t,age,visibility,tail));
        material.SetVector("_World",new Vector4(seaY,unit,rad,len));
        float power=(1-Ease((burn-.10f)/.96f))*(.52f+.48f*Mathf.Exp(-burn*4.3f));
        Vector3 at=start+forward*(unit*len*.32f);
        Radiation=new Vector4(at.x,at.y,at.z,power*scale);
        Wash=new Vector4(start.x,start.z,u,scale);
        LightWanted=power>.001f;
        if(!CameraGated&&bounce&&bounce.enabled!=LightWanted)bounce.enabled=LightWanted;
        if(LightWanted&&bounce){
            bounce.transform.position=at;
            bounce.color=Color.Lerp(new Color(1,.67f,.28f),new Color(1,.18f,.04f),Ease(burn*1.9f));
            bounce.intensity=power*3;
        }
    }
    static void Release(Object o){if(Application.isPlaying) Object.Destroy(o);else Object.DestroyImmediate(o);}
    public void Dispose(){if(bounce)Release(bounce.gameObject);Release(volume);Release(material);}
 }
}
