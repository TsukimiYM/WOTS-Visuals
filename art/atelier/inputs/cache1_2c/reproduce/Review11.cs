using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UO=UnityEngine.Object;
// Both adapters are compiled from their unmodified/production renderer sources. Only
// the baseline namespace changes, so both versions can be observed in one editor.
public static partial class WakeProof {
    const int X=720,Y=404; static string dir,run,path; static bool original,aux; static float simNow;
    static GameObject bench; static Transform shipRoot;static Vector3[] tip;static Quaternion aim;
    static RenderTexture rgbTarget;static Texture2D rgbRead;static Texture2D[] seaTex;
    static string[] bands={"SlopeMap0","SlopeMap1","DisplacementMap0","DisplacementMap1","FoamMap0","DisplacementMap2"};
    static string[] files={"slope","fine","disp","mid","foam","short"};
    static object visual,one,art,choice;static Type av,vv,ll,pp;static int quality;
    const BindingFlags bf=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Obj(Type t,params object[] p){return Activator.CreateInstance(t,bf,null,p,null);}
    static object Invoke(object o,string n,params object[] p){return o.GetType().GetMethod(n,bf).Invoke(o,p);}
    static object Field(object o,string key){return o.GetType().GetField(key,bf).GetValue(o);}
    static string Arg11(string k,string d){var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,k);return i<0?d:a[i+1];}
    static List<GameObject> live=new List<GameObject>();static object battle=new object();
    static int jobs;static bool withHull=true;
    static void StartLib(bool baseline,int tile){
        original=baseline;quality=tile;
        string ns=baseline?"Cache1Baseline.":"Tsukimi.NavalFX.";
        var asm=typeof(WakeProof).Assembly;av=asm.GetType(ns+"Art",true);vv=asm.GetType(ns+"Visuals",true);ll=asm.GetType(ns+"Cache1Library",true);pp=asm.GetType(ns+"MuzzleChoice",true);
        string data=Path.Combine(dir,baseline?"review/data/A":"review/data/B");
        art=Obj(av,data,tile,null,null);one=Obj(ll);Invoke(one,"Open",data,tile);
        var groups=(Array)Field(one,"Volumes");bool ready=false;
        var sw=System.Diagnostics.Stopwatch.StartNew();
        while(!ready && sw.Elapsed.TotalSeconds<90){
            Invoke(one,"Pump"); ready=true;foreach(object v in groups){if((bool)v.GetType().GetField("Failed",bf).GetValue(v))throw new Exception("volume failed");
                ready &= (bool)v.GetType().GetField("Ready",bf).GetValue(v);}if(!ready)Thread.Sleep(1);
        }Require(ready,"warm all original signed tier fields "+tile);
        choice=Obj(pp,(Func<bool>)(()=>true),(Func<object>)(()=>battle),new System.Random(9));
        Require((bool)Invoke(choice,"Set","1"),"panel selects Cache1");
    }
    static void NewView(){
        CloseView();visual=Obj(vv,art,0,0,0f,(Func<Vector3,float>)(p=>surfaceLevel),null);
        Invoke(visual,"UseStyles",choice,one);
        Invoke(Field(Field(one,"Rig"),"Receivers"),"Invalidate");
        vv.GetField("HullRoots",bf).SetValue(visual,(Action<List<Transform>>)(l=>{if(withHull&&ship&&ship.activeSelf)l.Add(shipRoot);if(withHull&&bench&&bench.activeSelf)l.Add(bench.transform);}));
    }
    static void CloseView(){if(visual!=null){Invoke(visual,"Close");visual=null;}foreach(var g in live)if(g)UO.DestroyImmediate(g);live.Clear();}
    static void EndLib(){CloseView();if(one!=null)Invoke(one,"Close");one=null;if(art!=null)Invoke(art,"Close");art=null;}
    static void Pre11(Camera c){if(c==cam && visual!=null)Invoke(visual,"Pre",c,!aux,aux,simNow);}
    static void Post11(Camera c){if(c==cam&&visual!=null)Invoke(visual,"Post",c);}
    static GameObject Fire(int tier,Vector3 pos,Quaternion q,float birth){
        var g=new GameObject(new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[tier]);g.transform.position=pos;g.transform.rotation=q;
        var ps=g.AddComponent<ParticleSystem>();var em=ps.emission;em.enabled=false;ps.Stop(true);ps.Clear(true);live.Add(g);Invoke(visual,"Fire",g,g,birth);return g;
    }
    static void Geometry(){
        shipRoot=ship.transform;var axis=shipRoot.forward;var lateral=shipRoot.right;
        var fs=ship.GetComponentsInChildren<MeshFilter>(true);MeshFilter active=null;foreach(var m in fs)if(m.name=="Barrel0"){active=m;break;}
        Require(active&&active.sharedMesh,"Kongo visible forward twin geometry");var mesh=active.sharedMesh;var vertices=mesh.vertices;
        float zmax=-1e6f,minx=1e5f,maxx=-1e5f;
        foreach(var v in vertices){Vector3 p=active.transform.TransformPoint(v);zmax=Mathf.Max(zmax,Vector3.Dot(p,axis));}
        foreach(var v in vertices){var p=active.transform.TransformPoint(v);if(zmax-Vector3.Dot(p,axis)>.023f)continue;float x=Vector3.Dot(p,lateral);minx=Mathf.Min(minx,x);maxx=Mathf.Max(maxx,x);}
        float mid=(minx+maxx)*.5f; Vector3[] lo={Vector3.one*1e5f,Vector3.one*1e5f},hi={Vector3.one*-1e5f,Vector3.one*-1e5f};int[] n={0,0};
        foreach(var v in vertices){var p=active.transform.TransformPoint(v);if(zmax-Vector3.Dot(p,axis)>.023f)continue;int k=Vector3.Dot(p,lateral)<mid?0:1;lo[k]=Vector3.Min(lo[k],p);hi[k]=Vector3.Max(hi[k],p);n[k]++;}
        Require(n[0]>=3&&n[1]>=3,"two measured endpoint rings");tip=new[]{(lo[0]+hi[0])*.5f,(lo[1]+hi[1])*.5f};
        aim=Quaternion.LookRotation(axis,Vector3.up);Debug.Log("[anchors11] "+mesh.name+" "+tip[0].ToString("F5")+" "+tip[1].ToString("F5")+" ring vertices "+n[0]+"/"+n[1]+" separation "+Vector3.Distance(tip[0],tip[1]).ToString("F5")); 
    }
    static void InitSea(){
        Reflection();var old=RenderTexture.active;RenderTexture.active=map;GL.Clear(true,true,Color.clear);RenderTexture.active=old;
        var s=GameObject.Find("Projected sea").GetComponent<MeshRenderer>();s.shadowCastingMode=ShadowCastingMode.Off;s.receiveShadows=true;
        QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowDistance=70;QualitySettings.shadowCascades=2;QualitySettings.shadowResolution=ShadowResolution.High;
        sun.shadows=LightShadows.Soft;sun.shadowStrength=.65f;sun.shadowBias=.025f;
        seaTex=new Texture2D[6];var buf=new byte[87376];
        for(int j=0;j<6;j++){var tex=seaTex[j]=new Texture2D(64,64,TextureFormat.RGBAFloat,true,true);tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;
            using(var f=File.OpenRead(Path.Combine(root,"Sea/2_104_"+files[j]+".raw"))){if(f.Read(buf,0,65536)!=65536)throw new Exception("sea fixture");}
            tex.LoadRawTextureData(buf);tex.Apply(true,false);T(bands[j],tex);}
        G("Choppyness",1.15f,1.05f,.8f,.45f);V("WakeControl",0,0,1,1);top.SetTexture("Wots_WakeMap",map);
        cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.04f;cam.backgroundColor=new Color(.46f,.59f,.69f);clearSun=true; Weather(2,0,false,true);sun.transform.rotation=Quaternion.Euler(36,133,0);
        rgbTarget=new RenderTexture(X,Y,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rgbTarget.Create();rgbRead=new Texture2D(X,Y,TextureFormat.RGB24,false,true);
    }
    static void Lens(Vector3 center,float yaw,float elev,float radius,float fov){
        fxYaw=yaw;var eye=center+Quaternion.Euler(elev,yaw,0)*new Vector3(0,0,-radius);Perspective(eye.y,elev,fov,eye.x,eye.z);
        float h=height;height=h<9?2:h<10?9:h<19?10:19;time=0;ActualSettings(2,0,false,true);height=h;
        V("WakeControl",0,0,1,1);top.SetTexture("Wots_WakeMap",map);
    }
    static void ImageAt(string group,int index){
        string sub=Path.Combine(path,group);Directory.CreateDirectory(sub);
        cam.targetTexture=rgbTarget;cam.Render();var old=RenderTexture.active;RenderTexture.active=rgbTarget;
        rgbRead.ReadPixels(new Rect(0,0,X,Y),0,0,false);RenderTexture.active=old;cam.targetTexture=null;
        File.WriteAllBytes(Path.Combine(sub,index.ToString("D4")+".png"),rgbRead.EncodeToPNG());jobs++;
    }
    static void StartEvents(int n,int tier,Vector3 center,Quaternion rotation,bool useActual){
        NewView(); Vector3 s=rotation*Vector3.right;
        for(int i=0;i<n;i++)Fire(tier,useActual?tip[i]:center+s*((i-(n-1)*.5f)*.31f),rotation,0);
    }
    static GameObject Block(PrimitiveType type,string name,Vector3 p,Vector3 size,Quaternion q,Transform parent,Color col){
        var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.position=p;g.transform.localScale=size;g.transform.rotation=q;g.transform.SetParent(parent,true);
        var m=new Material(Shader.Find("Legacy Shaders/Diffuse"));m.color=col;g.GetComponent<Renderer>().sharedMaterial=m;return g;
    }
    static void RigFixture(int n,Vector3 c,Quaternion q){
        if(bench)UO.DestroyImmediate(bench);bench=new GameObject("isolated "+n+" anchor fixture");
        Block(PrimitiveType.Cube,"deck",c+q*new Vector3(0,-.6f,-.15f),new Vector3(1.9f,.35f,2.9f),q,bench.transform,new Color(.34f,.37f,.4f));
        Block(PrimitiveType.Cube,"housing",c+q*new Vector3(0,-.08f,-1.02f),new Vector3(1.1f,.53f,.6f),q,bench.transform,new Color(.45f,.46f,.48f));
        for(int i=0;i<n;i++){var p=c+q*(Vector3.right*((i-(n-1)*.5f)*.31f)+Vector3.back*.46f);
            Block(PrimitiveType.Cylinder,"receiver"+i,p,new Vector3(.105f,.46f,.105f),q*Quaternion.Euler(90,0,0),bench.transform,new Color(.53f,.54f,.56f));}
    }
    static void Scenes(bool pilot){
        string side=original?"A":"B";path=Path.Combine(dir,"review/frames/"+quality+side);Directory.CreateDirectory(path);
        Vector3 t=(tip[0]+tip[1])*.5f;Vector3 focus=t+aim*new Vector3(0,.32f,1.25f);
        ship.SetActive(true);if(bench)bench.SetActive(false);withHull=true;
        StartEvents(2,0,t,aim,true);
        if(quality==512){
            for(int j=0;j<3;j++){
                float[] yaw={-4,102,8};float[] el={23,20,75};
                Lens(focus,yaw[j],el[j],j==2?10f:10.5f,33);
                int count=pilot?5:14;
                for(int f=0;f<count;f++){simNow=pilot?new[]{0,.012f,.04f,.125f,.35f}[f]:f*.005f;ImageAt("ignite"+j,f);}
            }
            Lens(focus,-8,26,14,38);
            int max=pilot?4:301;for(int f=0;f<max;f++){simNow=pilot?new[]{.04f,.11f,.21f,.62f}[f]:f/24f;ImageAt("life",f);}
            int m=pilot?8:85;for(int f=0;f<m;f++){float u=f/(float)(m-1);Lens(focus,-95+204*u,24+15*Mathf.Sin(u*Mathf.PI),11,34);simNow=.115f;ImageAt("orbit",f);}
        }
        if(quality==512){
            // Freeze the same *single* measured visible endpoint, not a second
            // independently triggered lobe. Near close-up and a full 360 degree orbit.
            StartEvents(1,0,t,aim,true);
            float[] frozen={.025f,.045f,.055f,.115f,.18f,.32f};
            int n=pilot?13:73;
            for(int j=0;j<frozen.Length;j++){
                for(int f=0;f<n;f++){
                    float u=f/(float)(n-1); Lens(tip[0]+aim*new Vector3(0,.18f,.95f),-180+360*u,44+32*Mathf.Sin(2*u*Mathf.PI),j>=5?11.5f:j>=4?9.5f:7.0f,34);
                    simNow=frozen[j];ImageAt("worldorbit"+j,f);
                }
            }
            // A close fixed-side full early handoff, incl. every 4 ms through 0.48s.
            Lens(tip[0]+aim*new Vector3(0,.25f,1.65f),74,24,10.8f,35);
            int nAge=pilot?13:121;for(int f=0;f<nAge;f++){
                simNow=pilot?f*.04f:f*.004f;ImageAt("worldlife",f);
            }
        }
        // Three visible mount geometries, not a preset barrel count. No firing/gameplay logic.
        ship.SetActive(false);Vector3 cp=new Vector3(0,1.1f,0);Quaternion q=Quaternion.identity;
        for(int tier=0;tier<3;tier++)for(int n=1;n<=3;n++){
            RigFixture(n,cp,q);StartEvents(n,tier,cp,q,false);var delta=q*Vector3.forward*(tier==0?1.25f:tier==1?.8f:.4f);
            Lens(cp+delta,72,34,tier==0?8:tier==1?6:4.5f,34);
            int count=pilot?3:8;float[] ages={0,.012f,.03f,.052f,.09f,.17f,.40f,.78f};
            for(int f=0;f<count;f++){simNow=pilot?new[]{.01f,.04f,.16f}[f]:ages[f];ImageAt("anchors"+tier+"_"+n,f);}
        }
        if(quality==512){
            // Fixed hot back / cool front, then orbit to reverse actual eye-depth.
            // 'nearfar' has projected overlap but no 3D contact; 'contact' has true overlap.
            if(bench)bench.SetActive(false);var center=new Vector3(0,2.6f,0);q=Quaternion.LookRotation(Vector3.right);
            for(int clash=0;clash<2;clash++){
                float d=clash==0?3.4f:.70f;NewView();
                Fire(0,center+Vector3.forward*d,q,0);Fire(0,center-Vector3.forward*d,q,-.49f);
                int m=pilot?5:55;
                for(int f=0;f<m;f++){
                    float u=f/(float)(m-1);Lens(center+Vector3.right*1.9f,u*180,18,13,32);simNow=.142f;
                    ImageAt(clash==0?"nearfar":"contact",f);
                }
            }
            // Identical ocean, angle and event. No synthetic Ocean blast injected.
            ship.SetActive(true);Lens(focus,-8,24,13,35);
            int nm=pilot?3:10;float[] aa={0,.02f,.05f,.08f,.12f,.19f,.28f,.39f,.58f,.88f};
            for(int state=0;state<3;state++){withHull=state!=2;NewView();
                if(state!=0){Fire(0,tip[0],aim,0);Fire(0,tip[1],aim,0);}
                Invoke(Field(Field(one,"Rig"),"Receivers"),"Invalidate");
                for(int f=0;f<nm;f++){simNow=aa[f];ImageAt("water"+state,f);}
            }
            // Surface-only control: receiver geometry removed. Bright/foam pixels at
            // 480..880ms cannot be attributed to deck lighting. Also sample with air
            // emitter facing away, close enough for the old foam footprint.
            ship.SetActive(false);withHull=false;Lens(new Vector3(0,0,0),28,57,11,35);
            for(int st=0;st<2;st++){NewView();if(st==1)Fire(0,new Vector3(0,.95f,0),Quaternion.identity,0);
                for(int f=0;f<nm;f++){simNow=aa[f];ImageAt("baresea"+st,f);}}
            Oracle();
            if(!original){
                NewView();var g=Fire(0,new Vector3(0,1,0),Quaternion.identity,0);
                cam.depthTextureMode=DepthTextureMode.None;aux=true;Invoke(visual,"Pre",cam,false,true,.035f);
                Require(g.GetComponent<ParticleSystemRenderer>().enabled&&cam.GetCommandBuffers(CameraEvent.AfterForwardAlpha).Length==0,"depthless auxiliary camera must leave native visual enabled");
                Invoke(visual,"Post",cam);aux=false;cam.depthTextureMode=DepthTextureMode.Depth;
            }
        }
        if(!original){var v=(Tsukimi.NavalFX.Cache1Library)one;Debug.Log("[verified11] "+quality+" receiver submissions="+v.Rig.Receivers.Commands+" jobs="+jobs);}
        if(bench)bench.SetActive(false);ship.SetActive(true);
    }
    // Additional art proof: deliberately wider lenses for an unclipped contour,
    // plus blank backgrounds and the complete three-grade transition.
    static void ArtViews(bool pilot){
        Vector3 t=(tip[0]+tip[1])*.5f;Vector3 directional=aim*Vector3.forward;
        ship.SetActive(true);if(bench)bench.SetActive(false);withHull=true;
        StartEvents(2,0,t,aim,true);
        float[] yaw={77,-7,8};float[] elev={16,26,74};
        if(quality==512){
            for(int j=0;j<3;j++){
                Lens(t+aim*new Vector3(0,.30f,2.8f),yaw[j],elev[j],16f,34);
                int n=pilot?9:57;for(int i=0;i<n;i++){
                    simNow=pilot?new float[]{0,.022f,.05f,.09f,.15f,.23f,.35f,.52f,.85f}[i]:i/60f;
                    ImageAt("artship"+j,i);
                }
            }
        }
        ship.SetActive(false);if(bench)bench.SetActive(false);withHull=false;var sr=GameObject.Find("Projected sea").GetComponent<MeshRenderer>();
        bool enabled=sr.enabled;var bg=cam.backgroundColor;var clear=cam.clearFlags;float was=surfaceLevel;
        try{
            sr.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;surfaceLevel=-1000f;
            var c=new Vector3(0,3.7f,0);Quaternion q=Quaternion.identity;
            for(int tier=0;tier<3;tier++){
                float k=tier==0?1f:tier==1?.61f:.365f;
                for(int plate=0;plate<2;plate++){
                    cam.backgroundColor=plate==0?new Color(.075f,.105f,.135f):new Color(.67f,.72f,.76f);
                    StartEvents(1,tier,c,q,false);
                    Lens(c+q*new Vector3(0,.10f,2.80f)*k,73,18,14.3f*k,34);
                    int n=pilot?9:32;
                    float[] ages={0,.006f,.012f,.018f,.024f,.030f,.036f,.043f,.050f,.060f,.072f,.084f,.096f,.11f,.125f,.14f,.155f,.175f,.195f,.22f,.245f,.275f,.305f,.34f,.38f,.425f,.48f,.54f,.60f,.70f,.83f,1.15f};
                    for(int i=0;i<n;i++){
                        simNow=(pilot?new float[]{0,.012f,.035f,.065f,.11f,.18f,.26f,.41f,.85f}[i]:ages[i])*(tier==0?1f:tier==1?.80f:.64f);
                        ImageAt("artplate"+tier+"_"+plate,i);
                    }
                }
            }
        }finally{sr.enabled=enabled;cam.backgroundColor=bg;cam.clearFlags=clear;surfaceLevel=was;ship.SetActive(true);withHull=true;}
    }
    static float surfaceLevel;
    static void Oracle(){
        var sea=GameObject.Find("Projected sea");var sr=sea.GetComponent<MeshRenderer>();bool enabled=sr.enabled;sr.enabled=false;
        var bg=cam.backgroundColor;ship.SetActive(false);if(bench)bench.SetActive(false);withHull=false;surfaceLevel=-1000;
        var c=new Vector3(0,2.8f,0);Quaternion q=Quaternion.LookRotation(Vector3.right);
        try{
            for(int rev=0;rev<2;rev++){
                Lens(c+Vector3.right*1.65f,rev*180,2.2f,21,29);
                for(int mode=0;mode<4;mode++){
                    NewView();if((mode&1)!=0)Fire(0,c+Vector3.forward*5.4f,q,0);if((mode&2)!=0)Fire(0,c-Vector3.forward*5.4f,q,-.48f);
                    simNow=.152f;
                    for(int b=0;b<2;b++){cam.backgroundColor=b==0?Color.black:new Color(.29f,.29f,.29f);ImageAt("oracle"+rev+"_"+mode,b);}
                }
            }
        }finally{sr.enabled=enabled;surfaceLevel=0;cam.backgroundColor=bg;ship.SetActive(true);}
    }

    static void Review11(){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../"));run=Arg11("-set","pilot");C5ship();Geometry();InitSea();
        Debug.Log("[renderer11] "+Application.unityVersion+" "+SystemInfo.graphicsDeviceType+" "+SystemInfo.graphicsDeviceName+" "+QualitySettings.activeColorSpace);
        Camera.onPreCull+=Pre11;Camera.onPostRender+=Post11;
        try{
            if(run=="bench12"){ArtBench12();return;} if(run=="paired12"){ArtBenchPaired();return;}
            foreach(var tile in new[]{512,256}){
                foreach(var baseline in new[]{true,false}){if((run=="BOnly"||run=="worldpilot")&&baseline)continue;StartLib(baseline,tile);
                    try{
                      if(run=="artpilot"){path=Path.Combine(dir,"review/pilotframes/"+quality+(original?"A":"B"));ArtViews(true);}
                      else{Scenes(false);ArtViews(false);}
                    }finally{EndLib();}}
            }
        }finally{Camera.onPreCull-=Pre11;Camera.onPostRender-=Post11;if(rgbTarget)rgbTarget.Release();if(rgbRead)UO.DestroyImmediate(rgbRead);}
        Debug.Log("[verified11] COMPLETE "+jobs+" images @ "+X+"x"+Y);
    }
}
