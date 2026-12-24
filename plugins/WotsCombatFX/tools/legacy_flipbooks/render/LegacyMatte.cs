using UnityEngine;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Isolated, editor-only rasterizer of existing baked game-art fields.
// Adapted from the author's V9/V10 matte renderer; no host, game objects or world simulation.
public static class LegacyMatte {

    const string Dir="Assets/Editor/";
    static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
    static RenderTexture MakeField(int x,int y,int z) {
        var tex=new RenderTexture(x,y,0,z==1?RenderTextureFormat.RFloat:RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        if(z>1){tex.dimension=TextureDimension.Tex3D; tex.volumeDepth=z;}
        tex.enableRandomWrite=true;
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.filterMode=FilterMode.Bilinear;
        Require(tex.Create(),"3D target "+x+" x "+y+" x "+z);
        return tex;
    }
    class Transport : IDisposable {
        ComputeShader solver;
        ComputeBuffer dense,wet,fog,cache,tracks;
        RenderTexture raw,lit,sea,mist;
        Texture2D disturbance;
        FileStream response;
        byte[] waveBytes;
        int nx,ny,nz,nTracks;
        public readonly bool gas;
        public Material drops;
        readonly List<GameObject> cards=new List<GameObject>();
        void MakeDrops() {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+(gas?"FragmentsV10.shader":"FragmentsV9.shader"));
            Require(shader && shader.isSupported,"Fragments.shader");
            drops=new Material(shader);
            drops.SetBuffer("_Tracks",tracks);drops.SetTexture("_Field",lit);
            drops.SetVector("_Lo",lo);drops.SetVector("_Size",new Vector3(nx,ny,nz)*dx);
            drops.SetFloat("_Scale",length);
            int stride=gas?1:17, count=nTracks/stride;
            for(int b=0;b<count;b+=15000){
                int n=Math.Min(count-b,15000);
                var v=new Vector3[n*4];var uv=new Vector2[n*4];var tri=new int[n*6];
                for(int j=0;j<n;j++){
                    int i=4*j,k=6*j;
                    for(int u=0;u<4;u++) {
                        v[i+u]=new Vector3((b+j)*stride,0,0);
                        uv[i+u]=new Vector2((u&1)*2-1,(u>>1)*2-1);
                    }
                    tri[k]=i;tri[k+1]=i+1;tri[k+2]=i+2;
                    tri[k+3]=i+2;tri[k+4]=i+1;tri[k+5]=i+3;
                }
                var sm=new Mesh();sm.vertices=v;sm.uv=uv;sm.triangles=tri;
                sm.bounds=new Bounds(Vector3.zero,Vector3.one*500);
                var ob=new GameObject("Preview_"+b);cards.Add(ob);
                ob.AddComponent<MeshFilter>().sharedMesh=sm;
                var rend=ob.AddComponent<MeshRenderer>();
                rend.sharedMaterial=drops;rend.receiveShadows=false;rend.shadowCastingMode=ShadowCastingMode.Off;
            }
        }
        float dx,length;
        Vector3 lo;
        string folder;
        public Transport(string asset,string ev,Material m) {
            folder=Path.Combine(asset,ev=="Heavy"?"Open":ev);
            gas=ev=="Heavy";
            solver=AssetDatabase.LoadAssetAtPath<ComputeShader>(Dir+"Transport.compute");
            Require(solver!=null && SystemInfo.supportsComputeShaders,"Transport kernels / DX11");
            length=ev=="Shell"?.556f:1;
            if(gas) {
                nx=288;ny=288;nz=176;dx=.25f;lo=new Vector3(-22,-8,-19);
                cache=new ComputeBuffer(nx*ny*nz/2,4);
                var embers=File.ReadAllBytes(Path.Combine(asset,"ejecta_open.bin"));
                nTracks=embers.Length/48;tracks=new ComputeBuffer(nTracks*3,16);tracks.SetData(embers);
            } else {
                nx=320;ny=288;nz=320;dx=.19f*length;lo=new Vector3(-26.4f,-2.6f,-30.4f)*length;
                dense=new ComputeBuffer(nx*ny*nz,4);
                fog=new ComputeBuffer(nx*ny*nz/64,4);
                wet=new ComputeBuffer(512*512,4);
                waveBytes=new byte[320*320*8];
                response=File.OpenRead(Path.Combine(folder,"waves.rgba16f"));
                disturbance=new Texture2D(320,320,TextureFormat.RGBAHalf,false,true);
                disturbance.wrapMode=TextureWrapMode.Clamp; disturbance.filterMode=FilterMode.Bilinear;
                Shader.SetGlobalTexture("_ImpulseMap",disturbance);
                mist=MakeField(nx/4,ny/4,nz/4);
                var bytes=File.ReadAllBytes(Path.Combine(folder,"coupled.bin"));
                Require(bytes.Length%48==0,"Malformed transport");
                nTracks=bytes.Length/48;
                tracks=new ComputeBuffer(nTracks*3,16);
                tracks.SetData(bytes);
                Debug.Log("[LegacyMatte] Loading cached art: "+ev);
            }
            sea=MakeField(512,512,1);
            raw=MakeField(nx,ny,nz);lit=MakeField(nx,ny,nz);
            MakeDrops();
            m.SetTexture("_Sea",sea); m.SetTexture("_Field",lit);
            m.SetVector("_Lo",lo);m.SetVector("_Size",new Vector3(nx,ny,nz)*dx);
            m.SetFloat("_Dx",dx);m.SetFloat("_Scale",length);
            m.SetFloat("_Gas",gas?1:0);m.SetFloat("_Density",1f);
            solver.SetVector("_Dims",new Vector4(nx,ny,nz,0));solver.SetVector("_Lo",lo);
            solver.SetFloat("_Dx",dx);solver.SetFloat("_Scale",length);
            solver.SetInt("_Count",nTracks);solver.SetInt("_IsGas",gas?1:0);
        }
        int Kernel(string key){return solver.FindKernel(key);}
        public void DrawFrame(int tick,Vector3 sunDir,Vector3 origin) {
            Shader.SetGlobalVector("_ImpulseBox",new Vector4(origin.x,origin.z,1f/(8*length),gas||tick<0?0:1));
            if(!gas && tick>=0){
                int n=waveBytes.Length;
                response.Position=Math.Min(response.Length-n,(long)tick*n);
                Require(response.Read(waveBytes,0,n)==n,"Wave frame incomplete");
                disturbance.LoadRawTextureData(waveBytes);disturbance.Apply(false,false);
            }
            solver.SetFloat("_Sec",tick/24f); solver.SetVector("_Sun",sunDir);
            int k;
            if(gas) {
                int[] h=new int[6];
                if(tick>=0) {
                    byte[] blob=File.ReadAllBytes(Path.Combine(folder,tick.ToString("D4")+".bin"));
                    Buffer.BlockCopy(blob,0,h,0,24);
                    int bytes=h[3]*h[4]*h[5]*2;
                    Require(blob.Length==24+bytes,"Unexpected volume size");
                    if(bytes>0){
                        uint[] words=new uint[(bytes+3)/4];
                        Buffer.BlockCopy(blob,24,words,0,bytes);cache.SetData(words);
                    }
                }
                k=Kernel("Gas");
                solver.SetVector("_Crop",new Vector4(h[0],h[1],h[2],0));
                solver.SetVector("_Box",new Vector4(h[3],h[4],h[5],0));
                solver.SetBuffer(k,"_Cache",cache);
            }else{
                k=Kernel("Reset");
                solver.SetBuffer(k,"_Dense",dense);solver.SetBuffer(k,"_Wet",wet);solver.SetBuffer(k,"_Fog",fog);
                solver.Dispatch(k,256,450,1);
                k=Kernel("Deposit");
                solver.SetBuffer(k,"_Dense",dense);solver.SetBuffer(k,"_Wet",wet);solver.SetBuffer(k,"_Fog",fog);
                solver.SetBuffer(k,"_Tracks",tracks); solver.Dispatch(k,(nTracks+255)/256,1,1);
                k=Kernel("Surface");solver.SetBuffer(k,"_Wet",wet);solver.SetTexture(k,"_Sea",sea);
                solver.Dispatch(k,64,64,1);
                k=Kernel("Mist");solver.SetBuffer(k,"_Fog",fog);solver.SetTexture(k,"_Out",mist);
                solver.Dispatch(k,nx/32,ny/16,nz/32);
                k=Kernel("Field");solver.SetBuffer(k,"_Dense",dense);solver.SetTexture(k,"_Mist",mist);
            }
            solver.SetTexture(k,"_Out",raw);solver.Dispatch(k,nx/8,ny/4,nz/8);
            k=Kernel("LightField");solver.SetTexture(k,"_Source",raw);solver.SetTexture(k,"_Out",lit);
            solver.Dispatch(k,nx/8,ny/4,nz/8);
        }
        public void Dispose() {
            foreach(var card in cards){var mesh=card.GetComponent<MeshFilter>().sharedMesh;Object.DestroyImmediate(card);Object.DestroyImmediate(mesh);}
            if(drops)Object.DestroyImmediate(drops);
            if(response!=null)response.Dispose();
            if(disturbance)Object.DestroyImmediate(disturbance);
            foreach(var b in new[]{dense,wet,fog,cache,tracks}) if(b!=null)b.Release();
            foreach(var t in new[]{raw,lit,sea,mist}) if(t){t.Release();Object.DestroyImmediate(t);}
        }
    }
static string Arg(string key,string fallback=null){
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-"+key);
        if(i<0)return fallback;
        Require(i+1<args.Length,"Missing value for "+key);return args[i+1];
    }
    public static void Run(){
        Require(Application.unityVersion=="5.6.6f2" && PlayerSettings.colorSpace==ColorSpace.Gamma,"Use Unity 5.6.6f2 Gamma");
        Require(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use D3D11");
        string ev=Arg("legacy-event");Require(ev=="Bomb"||ev=="Shell"||ev=="Heavy","Unsupported art family");
        bool heavy=ev=="Heavy",bomb=ev=="Bomb";
        string asset=Arg("legacy-art-data");Require(!String.IsNullOrEmpty(asset)&&Directory.Exists(asset),"Missing cached artwork input directory");
        string dest=Arg("legacy-art-out");Require(!String.IsNullOrEmpty(dest),"Missing staging directory");
        string folder=Path.Combine(dest,ev);
        int stopDefault=heavy?287:bomb?275:215;
        int start=Int32.Parse(Arg("legacy-start","0"),CultureInfo.InvariantCulture);
        int stop=Int32.Parse(Arg("legacy-stop",stopDefault.ToString(CultureInfo.InvariantCulture)),CultureInfo.InvariantCulture);
        Require(start>=0&&stop>=start&&stop<=stopDefault,"Invalid frame range");
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        int width=1824,height=1026;
        const float fov=30f;
        Vector3 origin=Vector3.zero;
        float distance=heavy?16.1f:bomb?16.9f:11.5f;
        Vector3 aim=new Vector3(heavy?.56f:0,heavy?2f:bomb?1.86f:.99f,0);
        Quaternion rotation=Quaternion.Euler(18.8f,-9f,0);
        Vector3 eye=aim+rotation*new Vector3(0,0,-distance);
        var cameraObject=new GameObject("Legacy transparent art camera");
        var cam=cameraObject.AddComponent<Camera>();cam.enabled=false;cam.allowHDR=false;cam.allowMSAA=false;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
        cam.renderingPath=RenderingPath.Forward;cam.depthTextureMode=DepthTextureMode.Depth;
        cam.orthographic=false;cam.aspect=(float)width/height;cam.fieldOfView=fov;cam.nearClipPlane=.05f;cam.farClipPlane=5000f;
        cam.transform.position=eye;cam.transform.rotation=rotation;
        RenderSettings.fog=false;
        Vector3 sunDir=-(Quaternion.Euler(36f,133f,0)*Vector3.forward);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+(heavy?"VolumeV10.shader":"VolumeV9.shader"));
        Require(shader&&shader.isSupported,"Legacy art shader unavailable");
        var m=new Material(shader);var canvas=GameObject.CreatePrimitive(PrimitiveType.Quad);
        var renderer=canvas.GetComponent<MeshRenderer>();renderer.sharedMaterial=m;
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        canvas.transform.position=eye+cam.transform.forward;
        var tex3=new Texture3D(64,64,64,TextureFormat.RGBA32,false);
        var rng=new System.Random(1767);var noise=new Color32[64*64*64];
        for(int i=0;i<noise.Length;i++)noise[i]=new Color32((byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256),255);
        tex3.SetPixels32(noise,0);tex3.Apply(false,true);tex3.wrapMode=TextureWrapMode.Repeat;tex3.filterMode=FilterMode.Bilinear;
        m.SetTexture("_Noise",tex3);m.SetFloat("_Isolated",1);
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var read=new Texture2D(1024,1024,TextureFormat.RGBA32,false,true);
        Directory.CreateDirectory(folder);
        try{
            using(var model=new Transport(asset,ev,m))for(int f=start;f<=stop;f++){
                string path=Path.Combine(folder,f.ToString("D4")+".rgba");
                Require(!File.Exists(path),"Refusing to overwrite "+path);
                float sec=f/24f;
                model.DrawFrame(f,sunDir,origin);
                m.SetVector("_Eye",(eye-origin)*10f);m.SetVector("_Origin",origin);
                m.SetVector("_Sun",sunDir);m.SetFloat("_Sec",sec);
                float tan=Mathf.Tan(fov*Mathf.Deg2Rad*.5f);
                m.SetVector("_Right",cam.transform.right*tan*cam.aspect);m.SetVector("_Up",cam.transform.up*tan);m.SetVector("_Forward",cam.transform.forward);
                model.drops.SetVector("_Eye",(eye-origin)*10f);model.drops.SetVector("_Origin",origin);
                model.drops.SetFloat("_Sec",sec);model.drops.SetVector("_Up",cam.transform.up);
                cam.targetTexture=rt;cam.Render();cam.targetTexture=null;
                var prev=RenderTexture.active;try{RenderTexture.active=rt;read.ReadPixels(new Rect(400,1,1024,1024),0,0,false);}
                finally{RenderTexture.active=prev;}
                using(var output=new FileStream(path,FileMode.CreateNew)) {
                    byte[] data=read.GetRawTextureData();output.Write(data,0,data.Length);
                }
            }
        }finally{
            cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(read);Object.DestroyImmediate(tex3);Object.DestroyImmediate(canvas);
            Object.DestroyImmediate(m);Object.DestroyImmediate(cameraObject);
        }
        Debug.Log("[LegacyMatte] SUCCESS "+ev+" "+(stop-start+1)+" frame(s)");
    }
}
