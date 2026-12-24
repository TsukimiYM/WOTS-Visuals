using UnityEngine;
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
internal static partial class SalvoCheck {
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static object v,mark;static float now;static Camera active;static int checks;
    static object Call(object o,string name,params object[] p){return o.GetType().GetMethod(name,B).Invoke(o,p);}
    static int Count(object o,string name){return Convert.ToInt32(o.GetType().GetField(name,B).GetValue(o));}
    static long Count64(object o,string name){return Convert.ToInt64(o.GetType().GetField(name,B).GetValue(o));}
    static void Ok(bool value,string msg){if(!value)throw new Exception(msg);checks++;Debug.Log("[NavalFX salvo] "+msg);}
    static void Pre(Camera c){if(v!=null)Call(v,"Pre",c,c==active,false,now);}
    static void Post(Camera c){if(v!=null)Call(v,"Post",c);}
    static bool Native(List<GameObject> all){foreach(var g in all)if(!g.GetComponent<ParticleSystemRenderer>().enabled)return false;return true;}
    static GameObject Source(List<GameObject> all,Vector3 pos,string name="splashLarge"){
        var g=new GameObject(name);g.layer=30;g.transform.position=pos;
        var ps=g.AddComponent<ParticleSystem>();var emission=ps.emission;emission.enabled=false;ps.Stop(true);ps.Clear(true);
        g.AddComponent<AudioSource>().mute=true;all.Add(g);return g;
    }
    static void Spawn(GameObject g,float time){Call(v,"Spawn",g,g,time,mark);}
    static Texture2D Read(RenderTexture target){
        var before=RenderTexture.active;RenderTexture.active=target;var pic=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        pic.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pic.Apply();RenderTexture.active=before;return pic;
    }
    static int CountBright(RenderTexture target,byte threshold){
        var pic=Read(target);try{int n=0;foreach(var c in pic.GetPixels32())if(c.r>threshold||c.g>threshold||c.b>threshold)n++;return n;}
        finally{UnityEngine.Object.DestroyImmediate(pic);}
    }

    const DepthTextureMode Off=DepthTextureMode.None;
    static void MainPass(Camera eye){Call(v,"Pre",eye,true,false,now);}
    internal static int Verify(Type vt,Camera eye,Func<object> make,int tile,string qa){
        checks=0;mark=Activator.CreateInstance(vt.Assembly.GetType("Tsukimi.NavalFX.FxAudit+Mark"));active=eye;
        Camera.onPreCull+=Pre;Camera.onPostRender+=Post;
        try{OverlapCheck(vt,eye,make,tile,qa);return checks;}
        finally{Camera.onPreCull-=Pre;Camera.onPostRender-=Post;active=null;v=null;}
    }
}