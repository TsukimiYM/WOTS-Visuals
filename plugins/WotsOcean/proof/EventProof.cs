using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
using WotsOcean;
using Kind=WotsOcean.ResiduePaint.Kind;
public static class EventProof {
    const int W=960,H=540;
    static string root,output;
    static Material top;
    static Camera cam;static Light sun;
    static Texture2D zero;
    static RenderTexture map;
    static Matrix4x4 vp,baseVP;
    static float fxYaw;
    static void Require(bool x,string why){if(!x)throw new Exception(why);}
    static void V(string k,float x,float y,float z,float w){top.SetVector("Wots_"+k,new Vector4(x,y,z,w));}
    static void F(string k,float v){top.SetFloat("Wots_"+k,v);}
    static void T(string k,Texture t){Shader.SetGlobalTexture("Ceto_"+k,t);}
    static void G(string k,float x,float y,float z,float w){Shader.SetGlobalVector("Ceto_"+k,new Vector4(x,y,z,w));}
    static Texture2D Png(string path,bool clamp=true){
        var t=new Texture2D(2,2,TextureFormat.RGBA32,true,true);
        Require(t.LoadImage(File.ReadAllBytes(path)),"PNG "+path);
        t.filterMode=FilterMode.Trilinear;t.wrapMode=clamp?TextureWrapMode.Clamp:TextureWrapMode.Repeat;return t;
    }
    static Texture2D ReadRaw(string name)
    {
        Texture2D tex=new Texture2D(64,64,TextureFormat.RGBAFloat,true,true);
        byte[] raw=File.ReadAllBytes(output+name+".raw");
        // Unity 5.6 LoadRawTextureData wants the entire mip chain.
        byte[] data=new byte[87376];
        Array.Copy(raw,data,raw.Length);
        tex.LoadRawTextureData(data);
        tex.filterMode=FilterMode.Trilinear;
        tex.anisoLevel=9;
        tex.Apply(true,true);
        return tex;
    }
    static Mesh Grid()
    {
        const int nx=301,ny=211;
        Vector3[] verts=new Vector3[nx*ny];
        int[] indices=new int[(nx-1)*(ny-1)*6];
        int k=0;
        for(int y=0;y<ny;y++)for(int x=0;x<nx;x++){
            int n=y*nx+x;
            verts[n]=new Vector3(x/(nx-1f),y/(ny-1f),0);
            if(x==nx-1||y==ny-1)continue;
            indices[k++]=n; indices[k++]=n+nx; indices[k++]=n+1;
            indices[k++]=n+nx; indices[k++]=n+nx+1; indices[k++]=n+1;
        }
        var mesh=new Mesh();
        mesh.vertices=verts; mesh.uv=new Vector2[verts.Length];
        mesh.triangles=indices;
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*8000);
        return mesh;
    }

    static void SetCamera(float alt,float width,float x=0,float z=0){
        
        cam.transform.position=new Vector3(x,alt,z);cam.transform.rotation=Quaternion.Euler(90,0,0);
        cam.aspect=(float)W/H;cam.orthographic=true;cam.orthographicSize=.5f*width*H/W;
        cam.nearClipPlane=.05f;cam.farClipPlane=5000f;
        float dx=.5f*width*1.06f,dz=dx*H/W;
        vp=Matrix4x4.zero;vp.SetRow(0,new Vector4(.5f/dx,0,0,.5f-.5f*x/dx));
        vp.SetRow(1,new Vector4(0,0,.5f/dz,.5f-.5f*z/dz));vp.m33=1;baseVP=vp;
        Matrix4x4 m=Matrix4x4.zero;m.SetRow(0,new Vector4(x-dx,0,z-dz,1));m.SetRow(1,new Vector4(x+dx,0,z-dz,1));
        m.SetRow(2,new Vector4(x+dx,0,z+dz,1));m.SetRow(3,new Vector4(x-dx,0,z+dz,1));
        Shader.SetGlobalMatrix("Ceto_Interpolation",m);Project(false);
    }
    static void Project(bool rotate){
        vp=baseVP;
        if(rotate){
            // 90-degree rotation about projector UV centre. Re-render the
            // same world quads into it. The physical slope must NOT rotate.
            var one=baseVP.GetRow(3);vp.SetRow(0,baseVP.GetRow(1));vp.SetRow(1,one-baseVP.GetRow(0));
        }
        Shader.SetGlobalMatrix("Ceto_ProjectorVP",vp);
    }
    static Texture2D Read(RenderTexture rt,bool hdr){
        var old=RenderTexture.active;
        try {RenderTexture.active=rt;var t=new Texture2D(rt.width,rt.height,hdr?TextureFormat.RGBAHalf:TextureFormat.RGBA32,false,true);
             t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);t.Apply(false);return t;}
        finally{RenderTexture.active=old;}
    }
    static bool stockNight,clearSun;
    static void Weather(int state,int tod,bool cold,bool foam){
        bool night=tod==2,cloud=tod==1;

        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=night?new Color(.068f,.09f,.14f):cloud?new Color(.48f,.51f,.59f):new Color(.42f,.48f,.54f);
        sun.color=night?new Color(.56f,.69f,.93f):cloud?new Color(.78f,.84f,.90f):new Color(1,.975f,.90f);
        sun.intensity=night?.14f:cloud?.45f:.98f;
        sun.transform.rotation=Quaternion.Euler(40,148,0);
        // Local Night_Clear / Day_Clear values. Sky remains a surrogate.
        G("ReflectionTint",night?.103f:.75f,night?.116f:.75f,night?.16f:.75f,1);
        if(night || clearSun){
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=night?new Color32(50,64,88,255):new Color32(255,255,255,255);
            RenderSettings.ambientEquatorColor=night?new Color32(29,25,51,255):new Color32(128,128,128,255);
            RenderSettings.ambientGroundColor=new Color32(1,23,36,255);
            sun.transform.rotation=Quaternion.Euler(night?15:30,180,0);
            sun.color=night?new Color32(148,159,195,255):new Color32(255,255,255,255);
            sun.intensity=night?(stockNight?.3f:1f):.6f;
        }
        G("DefaultSkyColor",night?.05f:.50f,night?.075f:.62f,night?.12f:.77f,1);
        V("WindTime",.8f,.6f,23f,state/8f);V("Deep",cold?.063f:.026f,cold?.139f:.116f,cold?.184f:.225f,1);
    }
    static void Perspective(float h,float angle,float fov,float x=0,float z=0){
        SetCamera(h,12,x,z);
        cam.orthographic=false;cam.fieldOfView=fov;cam.transform.rotation=Quaternion.Euler(angle,fxYaw,0);
        Matrix4x4 m=Matrix4x4.zero;
        for(int k=0;k<4;k++){
            float a=(k==0||k==3)?-2.23f:2.23f,b=k<2?-3.45f:1.141f;
            float t=Mathf.Tan(fov*Mathf.Deg2Rad*.5f);
            var ray=cam.transform.rotation*new Vector3(t*cam.aspect*a,t*b,1);
            m.SetRow(k,new Vector4(h*ray.x-x*ray.y,0,h*ray.z-z*ray.y,-ray.y));
        }
        Shader.SetGlobalMatrix("Ceto_Interpolation",m);
        var mat=cam.projectionMatrix*cam.worldToCameraMatrix;
        var w=mat.GetRow(3);
        baseVP=mat;
        baseVP.SetRow(0,.5f*w+.43f*mat.GetRow(0));
        baseVP.SetRow(1,.5f*w+.43f*mat.GetRow(1));
        Project(false);
    }
    static void Reflection(){
        var sky=new Texture2D(256,128,TextureFormat.RGBA32,false,true);
        var c=new Color[256*128];
        for(int y=0;y<128;y++)for(int x=0;x<256;x++){
            float u=x/255f,v=y/127f;
            float cloud=.085f*Mathf.PerlinNoise(u*7,v*11)+.04f*Mathf.PerlinNoise(u*18,v*24);
            c[y*256+x]=Color.Lerp(new Color(.29f,.48f,.73f),new Color(.91f,.94f,1),v*.86f+cloud);
        }
        sky.SetPixels(c);sky.Apply();sky.wrapMode=TextureWrapMode.Clamp;
        T("Reflections0",sky);G("ReflectionTint",.75f,.75f,.75f,1);
        Shader.SetGlobalFloat("Ceto_ReflectionDistortion",.2f);
        Shader.EnableKeyword("CETO_REFLECTION_ON");top.EnableKeyword("CETO_REFLECTION_ON");
    }
    // Synthetic test mask for the otherwise unchanged 0.4.0 overlay path.
    // No stock pixels are extracted. Its red channel goes through WakeCoverage.
    static Material legacy;
    static Mesh tile;
    static bool before;
    static readonly AnimationCurve planeCurve=new AnimationCurve(
        new Keyframe(0,0,0,0),new Keyframe(.012f,.98f,0,0),
        new Keyframe(.789f,.2633f,-1.52f,-1.52f),new Keyframe(1,0,.123f,.123f));
    static readonly AnimationCurve shipCurve=new AnimationCurve(
        new Keyframe(0,0,0,0),new Keyframe(.09175f,.9909f,.139f,.139f),
        new Keyframe(.778f,.6535f,-1.378f,-1.378f),new Keyframe(1,0,-.486f,-.486f));

    static void Legacy(float extent,float opacity){
        var old=RenderTexture.active;
        try {
            Graphics.SetRenderTarget(map);
            GL.Clear(false,true,Color.clear);
            legacy.SetMatrix("_VP",vp);
            legacy.SetFloat("_Fade",opacity);
            Require(legacy.SetPass(0),"legacy pass");
            Graphics.DrawMeshNow(tile,Matrix4x4.TRS(Vector3.zero,Quaternion.identity,Vector3.one*extent));
        } finally {RenderTexture.active=old;}
        T("Overlay_FoamMap",map);
    }
    static void Settings(int sea,int alt,int tod,bool cold,float t){
        Weather(sea,tod,cold,true);
        foreach(var row in File.ReadAllLines(output+"params_"+sea+"_"+alt+"_"+tod+"_"+(cold?1:0)+".txt")){
            var w=row.Split(' ');if(w[0]=="Wots_Inspect"||!top.HasProperty(w[0]))continue;
            var ic=System.Globalization.CultureInfo.InvariantCulture;
            if(w.Length==2)top.SetFloat(w[0],float.Parse(w[1],ic));
            else top.SetVector(w[0],new Vector4(float.Parse(w[1],ic),float.Parse(w[2],ic),float.Parse(w[3],ic),float.Parse(w[4],ic)));
        }
        var wt=top.GetVector("Wots_WindTime");
        wt.z+=t*(sea==7?1.16f:sea==4?.65f:.35f);
        top.SetVector("Wots_WindTime",wt);
        V("WakeControl",0,cold?1:0,1,1);
        float lambda=sea==2?.5f:1.2f;
        G("Choppyness",2.3f*lambda,2.1f*lambda,1.6f*lambda,.9f*lambda);
        G("FoamTextureScale0",1,.5f,2.3f+.07f*t,0);
        G("FoamTextureScale1",.5f,1,-2.3f-.04f*t,0);
    }
    static string[] names={"SlopeMap0","SlopeMap1","DisplacementMap0","DisplacementMap1","FoamMap0","DisplacementMap2"};
    static string[] paths={"slope","fine","disp","mid","foam","short"};
    static Texture2D[] waves=new Texture2D[6];
    static void ClearInputs(){
        for(int k=0;k<waves.Length;k++)if(waves[k]){T(names[k],zero);Object.DestroyImmediate(waves[k]);waves[k]=null;}
    }
    static int[] seas={2,4,7,4,7,2,4,2,4,7};
    static int[] heights={9,19,8,28,10,45,19,10,19,28};
    static float[] pitch={32,72,24,50,25,71,39,26,38,62};
    static float[] fovs={33,28,28,36,34,39,36,34,33,38};
    static Kind[] aircraft={Kind.Shallow,Kind.Steep,Kind.Contact};
    static void Frame(int shot,int frame,string dest,bool control){
        int sea=seas[shot],alt=heights[shot],tod=shot==6?2:shot==4?1:0;
        float sec=frame/24f;
        bool cold=shot==1||shot==4||shot==6;
        ClearInputs();
        for(int k=0;k<6;k++){waves[k]=ReadRaw(sea+"_"+frame+"_"+paths[k]);T(names[k],waves[k]);}
        float angle=pitch[shot];
        fxYaw=new float[]{-18,38,3,16,-29,48,10,-8,5,-52}[shot]+(sec-3)*1.4f;
        float d=alt/Mathf.Tan(angle*Mathf.Deg2Rad),y=fxYaw*Mathf.Deg2Rad;
        Perspective(alt,angle,fovs[shot],-d*Mathf.Sin(y),-d*Mathf.Cos(y));
        // Alternate phases, stronger light, and a separate high-angle rough sea.
        clearSun=shot==7;
        Settings(sea,alt,tod,cold,sec);
        if(shot==8)sun.intensity=1.38f;
        Kind kind=shot<3?aircraft[shot]:Kind.Ship;
        bool ship=kind==Kind.Ship;
        float duration=ship?500:kind==Kind.Contact?10:12;
        float age=shot==0?sec:shot==1?2.4f+sec:shot==2?4.25f+sec:shot==3?sec*3f:shot==4?24+sec:shot==5?48+sec*77:shot==7?31+sec:shot==9?75+sec:16+sec;
        float size=ship?22:kind==Kind.Contact?8:15;
        float a=(ship?.7f*shipCurve.Evaluate(age/duration):2*planeCurve.Evaluate(age/duration));
        if(age>=duration||control)a=0;
        Vector2 forward=kind==Kind.Steep?new Vector2(0,1):new Vector2(.94f,.34f);
        if(before)Legacy(size+age*(ship?0:kind==Kind.Contact?1:.5f),Mathf.Max(0,a));
        else {
            float seed=shot==7?.812f:shot==8?.153f:shot==9?.59f:ship?.39f:.61f;
            bool draw=ResiduePaint.Pack(0,kind,0,0,forward,seed,size,age,duration,a);
            V("BlastParams",0,.13f,1,0);
            ResiduePaint.Ships.Publish(top,draw&&ship?1:0);
            ResiduePaint.Impacts.Publish(top,draw&&!ship?1:0);
        }
        Capture(dest);
    }
    static void Capture(string dest){
        var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        try{
            cam.targetTexture=rt;cam.Render();cam.targetTexture=null;
            var tex=Read(rt,false);
            try{
                var data=tex.GetRawTextureData();
                int pink=0;for(int j=0;j<data.Length;j+=4)if(data[j]>218&&data[j+1]<50&&data[j+2]>215)pink++;
                Require(pink<8,"uncovered or invalid pixels "+pink+" in "+dest);
                File.WriteAllBytes(dest,dest.EndsWith("png")?tex.EncodeToPNG():tex.EncodeToJPG(97));
            }finally{Object.DestroyImmediate(tex);}
        }finally{cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);}
    }
    // GPU-only complement to the plugin callback tests. Rasterize an original,
    // hollow V against the same sea without it. No stock decal is required.
    static void Orbit(AssetBundle bundle,string target){
        var field=new Material(bundle.LoadAsset<Shader>("Assets/WotsOceanV2/Shaders/WakeField.shader"));
        var mask=new Texture2D(128,128,TextureFormat.RGBA32,true,true);
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            float u=Mathf.Abs((x+.5f)/64-1),v=(y+.5f)/128;
            float b=(u-.08f-.71f*(1-v))/.095f;
            float a=Mathf.Exp(-b*b)*Mathf.Sin(v*Mathf.PI);
            mask.SetPixel(x,y,new Color(1,1,1,a));
        }
        mask.Apply();field.SetTexture("Wots_NodeTex",mask);field.SetTexture("Wots_NodeMask",zero);
        field.SetTexture("Wots_WakeCurl",bundle.LoadAsset<Texture2D>("Assets/WotsOceanV2/Textures/Wots_WakeCurl.png"));
        var mesh=new Mesh();
        mesh.vertices=new[]{new Vector3(-3,0,-2),new Vector3(-3,0,2),new Vector3(3,0,2),new Vector3(3,0,-2)};
        mesh.triangles=tile.triangles;
        mesh.uv=mesh.uv2=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
        var a0=new Vector4(.019f,0,1,0);
        mesh.SetUVs(2,new List<Vector4>{a0,a0,a0,a0});
        mesh.SetUVs(3,new List<Vector4>{Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero});
        fxYaw=0;
        for(int k=0;k<6;k++){waves[k]=ReadRaw("2_53_"+paths[k]);T(names[k],waves[k]);}
        Settings(2,9,0,false,0);
        top.SetTexture("Wots_WakeMap",map);
        for(int n=0;n<144;n++){
            float angle=24+.69f*Mathf.Min(n,144-n);
            Perspective(9,angle,36,0,-9/Mathf.Tan(angle*Mathf.Deg2Rad));
            var old=RenderTexture.active;
            try{
                Graphics.SetRenderTarget(map);GL.Clear(false,true,Color.clear);
                field.SetMatrix("Wots_WakeVP",vp);
                Require(field.SetPass(0),"wake field pass");
                Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
            }finally{RenderTexture.active=old;}
            string path=target+n.ToString("D4");
            V("WakeControl",0,0,1,1);Capture(path+"-base.png");
            V("WakeControl",1,0,1,1);Capture(path+".png");
        }
        Object.DestroyImmediate(mesh);Object.DestroyImmediate(mask);Object.DestroyImmediate(field);
    }
    static void History(AssetBundle bundle,string target){
        var field=new Material(bundle.LoadAsset<Shader>("Assets/WotsOceanV2/Shaders/WakeField.shader"));
        var mask=new Texture2D(128,128,TextureFormat.RGBA32,true,true);
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            float u=Mathf.Abs((x+.5f)/64-1),v=(y+.5f)/128;
            float a=(1-Mathf.SmoothStep(.3f,1,u))*Mathf.Sin(v*Mathf.PI);
            mask.SetPixel(x,y,new Color(1,1,1,a));
        }
        mask.Apply();field.SetTexture("Wots_NodeTex",mask);field.SetTexture("Wots_NodeMask",zero);
        field.SetTexture("Wots_WakeCurl",bundle.LoadAsset<Texture2D>("Assets/WotsOceanV2/Textures/Wots_WakeCurl.png"));
        for(int k=0;k<6;k++){waves[k]=ReadRaw("2_53_"+paths[k]);T(names[k],waves[k]);}
        Settings(2,9,0,false,0); SetCamera(38,64,0,13);
        top.SetTexture("Wots_WakeMap",map);
        var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
        mesh.triangles=tile.triangles;mesh.uv=mesh.uv2=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
        var q=new Vector4(0,0,0,0);
        mesh.SetUVs(3,new List<Vector4>{q,q,q,q});
        var curve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.012f,.98f),new Keyframe(.026f,1),new Keyframe(1,0));
        // Fixed camera / waves. Frame 0 = just before sinking; 1..61 = 0..30 battle seconds.
        for(int n=0;n<62;n++){
            float sec=Mathf.Max(0,n-1)*.5f;
            bool native=before&&n>0;
            var old=RenderTexture.active;
            try{
                Graphics.SetRenderTarget(map);GL.Clear(false,true,Color.clear);
                field.SetMatrix("Wots_WakeVP",vp);
                legacy.SetMatrix("_VP",vp);
                for(int j=22;j>=0;j--){
                    float age=(2.5f+j*1.1f+sec)/80f;
                    float a=curve.Evaluate(age)*.68f;
                    float width=2.35f+1.6f*age;
                    float z=1.1f*j;
                    if(native){
                        legacy.SetFloat("_Fade",a);Require(legacy.SetPass(0),"legacy wake");
                        Graphics.DrawMeshNow(tile,Matrix4x4.TRS(new Vector3(0,0,z),Quaternion.identity,new Vector3(width,1,2.25f)));
                    }else{
                        // Stamp corners baked in world space as in WakeTracks. Mesh uses the
                        // production shader's stern optics, without copying any game texture.
                        mesh.vertices=new[]{new Vector3(-width/2,0,z-1.12f),new Vector3(-width/2,0,z+1.12f),new Vector3(width/2,0,z+1.12f),new Vector3(width/2,0,z-1.12f)};
                        var val=new Vector4(age,1,a,0);mesh.SetUVs(2,new List<Vector4>{val,val,val,val});
                        Require(field.SetPass(0),"wake history field");Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
                    }
                }
            }finally{RenderTexture.active=old;}
            T("Overlay_FoamMap",native?(Texture)map:zero);V("WakeControl",native?0:1,0,1,1);
            F("ImpactCount",0);F("EventCount",0);V("BlastParams",0,.13f,0,0);
            Capture(target+n.ToString("D4")+".png");
        }
        if(!before){
            T("Overlay_FoamMap",zero);V("WakeControl",0,0,1,1);V("BlastParams",0,.13f,1,0);
            for(int j=0;j<33;j++)Require(ResiduePaint.Pack(j,Kind.Shallow,j==32?0:900+j,13,Vector2.right,.37f,12,1,12,.8f),"impact pack");
            for(int j=0;j<9;j++)Require(ResiduePaint.Pack(j,Kind.Ship,j==8?0:900+j,13,Vector2.right,.37f,18,18,100,.7f,.8f),"residue pack");
            ResiduePaint.Impacts.Publish(top,32);ResiduePaint.Ships.Publish(top,8);Capture(target+"capacity-old.png");
            ResiduePaint.Impacts.Publish(top,33);ResiduePaint.Ships.Publish(top,9);Capture(target+"capacity-expanded.png");
            F("ImpactCount",0);F("EventCount",0);
            ResiduePaint.Impacts.Release();ResiduePaint.Ships.Release();
            V("BlastParams",1,.13f,0,0);
            var gp=new Vector4[17];var gd=new Vector4[17];var gf=new Vector4[17];var hp=new Vector4[17];var hd=new Vector4[17];
            for(int j=0;j<17;j++){
                gp[j]=new Vector4(j==16?0:900+j,13,1.15f,.3f);
                gd[j]=new Vector4(1,0,1.1f,4.0f);gf[j]=new Vector4(.2f,.5f,2.5f,.37f);
                hp[j]=new Vector4(-1000,-1000,0,1);hd[j]=new Vector4(0,0,2,1);
            }
            var names=new[]{"Wots_BlastPos","Wots_BlastDir","Wots_BlastFlash","Wots_BlastHullPos","Wots_BlastHullDim"};
            var arrays=new[]{gp,gd,gf,hp,hd};var buffers=new EventGpu[5];
            for(int j=0;j<5;j++){buffers[j]=new EventGpu();buffers[j].Upload(null,names[j],arrays[j]);}
            Shader.SetGlobalFloat("Wots_BlastCount",16);Capture(target+"mist-capacity-old.png");
            Shader.SetGlobalFloat("Wots_BlastCount",17);Capture(target+"mist-capacity-expanded.png");
            Shader.SetGlobalFloat("Wots_BlastCount",0);foreach(var buf in buffers)buf.Dispose();
        }
        Object.DestroyImmediate(mesh);Object.DestroyImmediate(mask);Object.DestroyImmediate(field);
    }
    public static void Run(){
        root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
        output=Path.Combine(root,"obj/inputs")+"/";
        before=Array.IndexOf(Environment.GetCommandLineArgs(),"-before")>=0;
        bool orbit=Array.IndexOf(Environment.GetCommandLineArgs(),"-orbit")>=0;
        bool history=Array.IndexOf(Environment.GetCommandLineArgs(),"-history")>=0;
        bool movie=Array.IndexOf(Environment.GetCommandLineArgs(),"-movie")>=0;
        bool checks=Array.IndexOf(Environment.GetCommandLineArgs(),"-checks")>=0;
        string pack=Path.Combine(root,before?(history?"obj/base43/WotsOcean/":"obj/base/WotsOcean/"):"obj/tests/WotsOcean/")+"/";
        string target=Path.Combine(root,"obj/"+(history?"history":orbit?"orbit":movie?"movie":checks?"checks":"quick")+(before?"-before/":"-after/"))+"/";
        Directory.CreateDirectory(target);
        Debug.Log("[EventProof] "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+" "+pack);
        Require(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace==ColorSpace.Gamma,"D3D11 Gamma");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var bundle=AssetBundle.LoadFromFile(pack+"wots_ocean_wake.bundle",before?(history?4267228156u:892147018u):3953676129u);
        Require(bundle,"missing packaged bundle");
        const string assets="Assets/WotsOceanV2/";
        top=new Material(bundle.LoadAsset<Shader>(assets+"Shaders/OceanTop.shader"));
        Require(top.shader.isSupported&&top.HasProperty(ResiduePaint.Ships.Count)==(!before||history)&&top.HasProperty(ResiduePaint.Impacts.Count)==(!before||history),"wrong shader");
        top.SetTexture("Wots_WaveField",bundle.LoadAsset<Texture2D>(assets+"Textures/Wots_WaveField.png"));
        zero=new Texture2D(2,2,TextureFormat.RGBA32,false,true);zero.SetPixels(new Color[4]);zero.Apply();
        foreach(var k in new[]{"Overlay_ClipMap","Overlay_HeightMap","Overlay_NormalMap","Overlay_FoamMap","DisplacementMap3"})T(k,zero);
        T("FoamTexture0",Png(pack+"assets/Wots_FoamDetail0_Lace.png",false));
        T("FoamTexture1",Png(pack+"assets/Wots_FoamDetail1_Froth.png",false));
        G("FoamTint",1,1,1,1);G("DefaultOceanColor",.01f,.11f,.13f,1);
        G("GridScale",.1f,.1f,0,0);G("GridSizes",1372,392,28,4);
        G("ScreenGridSize",1/300f,1/210f,0,0);Shader.SetGlobalFloat("Ceto_MapSize",64);
        Shader.SetGlobalFloat("Ceto_MaxWaveHeight",40f);Shader.SetGlobalFloat("Ceto_WaveSmoothing",2);
        Shader.SetGlobalFloat("Ceto_TextureWaveFoam",1);Shader.SetGlobalFloat("Ceto_OceanLevel",0);
        Shader.EnableKeyword("CETO_USE_4_SPECTRUM_GRIDS");top.EnableKeyword("CETO_USE_4_SPECTRUM_GRIDS");
        cam=new GameObject("Fixture camera").AddComponent<Camera>();cam.enabled=false;cam.allowHDR=false;cam.allowMSAA=false;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.magenta;cam.renderingPath=RenderingPath.Forward;
        sun=new GameObject("Fixture sun").AddComponent<Light>();sun.type=LightType.Directional;sun.renderMode=LightRenderMode.ForcePixel;
        RenderSettings.sun=sun;RenderSettings.fog=false;stockNight=true;clearSun=false;
        var g=new GameObject("Projected sea");g.AddComponent<MeshFilter>().sharedMesh=Grid();g.AddComponent<MeshRenderer>().sharedMaterial=top;
        Reflection();
        map=new RenderTexture(W,H,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        map.wrapMode=TextureWrapMode.Clamp;Require(map.Create(),"test target");
        legacy=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/LegacyTest.shader"));
        tile=new Mesh();tile.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
        tile.triangles=new[]{0,1,2,0,2,3};
        if(history)History(bundle,target);
        else if(orbit)Orbit(bundle,target);
        else for(int shot=0;shot<(movie?6:seas.Length);shot++){
            if(movie)for(int frame=0;frame<144;frame++)Frame(shot,frame,target+(shot*144+frame).ToString("D4")+".jpg",false);
            else foreach(int frame in new[]{0,12,53,112,143})Frame(shot,frame,target+shot+"_"+frame+".png",checks);
            Debug.Log("[EventProof] completed shot "+shot);
        }
        ClearInputs();map.Release();Object.DestroyImmediate(map);Object.DestroyImmediate(top);bundle.Unload(true);
        Debug.Log("[EventProof] SUCCESS "+target);
    }
}
