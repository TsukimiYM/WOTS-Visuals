using System;
using System.IO;
using System.Threading;
using System.Security.Cryptography;
using UnityEngine;

namespace Tsukimi.NavalFX {
internal static class FxResources {
    internal static void Release(UnityEngine.Object resource){
        // The edit-mode rendering proof has no end-of-frame destroy queue.
        if(Application.isEditor&&!Application.isPlaying)UnityEngine.Object.DestroyImmediate(resource);
        else UnityEngine.Object.Destroy(resource);
    }
}
internal sealed class Clip {
    internal int N, Rate, W, H; internal float Size, U, V;
    internal Material[] Mats; internal Texture2D[] Tex; internal byte[][] Hashes;
    internal struct Crop { internal float X0,Y0,X1,Y1; internal bool Empty { get {return X1<=X0 || Y1<=Y0;} } }
    internal Crop[] Bounds; internal int Stop;
    internal bool Complete; internal int Loaded;
    internal void Release() {
        if(Mats != null) foreach(Material x in Mats) if(x) FxResources.Release(x);
        if(Tex != null) foreach(Texture2D x in Tex) if(x) FxResources.Release(x);
        Complete=false; Loaded=0;
    }
}
// One in-flight job at a time, one upload per frame. The worker never calls Unity APIs.
// A retired cache ignores (and drops) late managed work without touching a new scene.
internal sealed class Art {
    internal readonly Clip[] Clips=new Clip[3]; internal static readonly string[] Names={"Shell","Bomb","Heavy","Mag","Small","Sub","Torpedo","DepthCharge","AirShallow","AirSteep","MuzzleLarge","MuzzleMedium","MuzzleSmall"};
    internal static bool IsWater(int id){return id==0||id==1||(id>=6&&id<=9);}
    internal const int Large=10, Medium=11, Small=12;
    internal static bool IsMuzzle(int id){return id>=Large&&id<=Small;}
    internal static float MuzzleStyle(int id){return id==Small?.22f:id==Medium?.38f:.55f;}
    Texture3D noise;
    sealed class NoiseJob {
        internal Color32[] Data;
        internal string Error;
        internal volatile bool Done;
        internal void Run(object unused){
            try{
                var rng=new System.Random(1767);
                Data=new Color32[64*64*64];
                for(int i=0;i<Data.Length;i++)
                    Data[i]=new Color32((byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256),255);
            }catch(Exception e){Error=e.Message;}finally{Done=true;}
        }
    }
    NoiseJob pendingNoise;
    internal Texture3D Noise{get{return noise;}}
    // All volume families use the same 1 MiB noise texture.
    internal void WarmNoise(){
        if(retired||noise||pendingNoise!=null)return;
        pendingNoise=new NoiseJob();
        ThreadPool.QueueUserWorkItem(pendingNoise.Run);
    }
    void UploadNoise(){
        var j=pendingNoise;pendingNoise=null;
        if(j.Error!=null)throw new IOException(j.Error);
        noise=new Texture3D(64,64,64,TextureFormat.RGBA32,false);
        noise.name="NavalFX/VolumeNoise64";
        noise.wrapMode=TextureWrapMode.Repeat;noise.filterMode=FilterMode.Bilinear;
        noise.SetPixels32(j.Data,0);noise.Apply(false,true);
    }
    readonly bool[] wanted=new bool[3], bad=new bool[3]; readonly string root; readonly int tile;
    internal int Tile {get{return tile;}}
    readonly Shader shader; readonly Action<string> say; volatile bool retired;
    sealed class Job {internal int Id,Page; internal Clip Layout; internal byte[] Data; internal string Error; internal volatile bool Done;}
    Job job;
    internal Art(string folder,int t,Shader s,Action<string> log){root=folder;tile=t;shader=s;say=log;}
    internal void Want(int id){if(!bad[id]) wanted[id]=true;}
    internal int ReadyCount { get {int n=0;foreach(Clip c in Clips)if(c!=null && c.Complete)n++;return n;} }
    internal void Close(){retired=true;job=null;pendingNoise=null;if(noise)FxResources.Release(noise);noise=null;for(int i=0;i<3;i++){if(Clips[i]!=null)Clips[i].Release();Clips[i]=null;}}
    internal void Pump(){
        if(retired)return;
        if(pendingNoise!=null&&pendingNoise.Done)UploadNoise();
        if(job!=null){
            if(!job.Done)return; Job j=job;job=null;int i=j.Id;
            try{
                if(j.Error!=null)throw new IOException(j.Error);
                Clip c=j.Layout;
                if(j.Page<0){Clips[i]=c;}
                else{
                    var t=new Texture2D(c.W,c.H,TextureFormat.DXT5,false,false);
                    c.Tex[j.Page]=t;t.name="NavalFX/"+Names[i]+"/"+j.Page;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.anisoLevel=0;
                    t.LoadRawTextureData(j.Data);t.Apply(false,true);
                    Material m=new Material(shader);c.Mats[j.Page]=m;m.name=t.name;m.mainTexture=t;m.renderQueue=3001;
                    c.Loaded++;
                    if(c.Loaded==c.Mats.Length){c.Complete=true;wanted[i]=false;if(say!=null)say(Names[i]+" ready: "+c.N+" frames; "+(i==2?"V10 Open":"water retained")+"; page00="+Hex(c.Hashes[0]).Substring(0,16)+"; last visible="+(c.Stop-1));}
                }
            }catch(Exception ex){bad[i]=true;wanted[i]=false;if(Clips[i]!=null)Clips[i].Release();Clips[i]=null;if(say!=null)say(Names[i]+" native fallback: "+ex.Message);}
        }
        for(int i=0;i<3;i++) if(wanted[i]&&!bad[i]&&(Clips[i]==null||!Clips[i].Complete)){
            var j=new Job();j.Id=i;j.Layout=Clips[i];j.Page=j.Layout==null?-1:j.Layout.Loaded;job=j;
            ThreadPool.QueueUserWorkItem(delegate(object ignored){Read(j);});break;
        }
    }
    static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
    static byte[] Verified(string path,string expected,int max){
        var info=new FileInfo(path);if(!info.Exists||info.Length<1||info.Length>max)throw new IOException("missing or invalid "+info.Name);
        byte[] b=File.ReadAllBytes(path);using(var h=SHA256.Create())if(Hex(h.ComputeHash(b))!=expected)throw new IOException("wrong V10 art: "+info.Name);
        return b;
    }
    void Read(Job j){
        try{
            if(retired)return;
            string dir=Path.Combine(root,Names[j.Id]);
            if(j.Page<0){
                var c=new Clip(); using(var br=new BinaryReader(new MemoryStream(Verified(Path.Combine(dir,"layout.nfx"),AssetIdentity.Get(tile,Names[j.Id],false),1024)))){
                    if(br.ReadUInt32()!=0x3158464eU)throw new IOException("layout signature");
                    c.W=br.ReadInt32();c.H=br.ReadInt32();c.N=br.ReadInt32();c.Rate=br.ReadInt32();
                    if(c.W!=tile*8||c.H!=tile*4||c.N!=(j.Id==0?216:j.Id==1?276:288)||c.Rate!=24||br.ReadInt32()!=8||br.ReadInt32()!=4)throw new IOException("layout grid");
                    c.Size=br.ReadSingle();c.U=br.ReadSingle();c.V=br.ReadSingle();
                    if(!(c.Size>0&&c.Size<100&&c.U>0&&c.U<1&&c.V>0&&c.V<1))throw new IOException("pivot/width");
                    int n=(c.N+31)/32;c.Hashes=new byte[n][];c.Tex=new Texture2D[n];c.Mats=new Material[n];
                    for(int k=0;k<n;k++){c.Hashes[k]=br.ReadBytes(32);if(c.Hashes[k].Length!=32)throw new EndOfStreamException();}
                    if(br.BaseStream.ReadByte()!=-1)throw new IOException("layout tail");
                }
                using(var br=new BinaryReader(new MemoryStream(Verified(Path.Combine(dir,"bounds.nfx"),AssetIdentity.Get(tile,Names[j.Id],true),4096)))){
                    if(br.ReadUInt32()!=0x3142464eU||br.ReadInt32()!=tile||br.ReadInt32()!=c.N)throw new IOException("visibility grid");
                    c.Bounds=new Clip.Crop[c.N];
                    for(int k=0;k<c.N;k++){
                        int l=br.ReadUInt16(),b=br.ReadUInt16(),r=br.ReadUInt16(),t=br.ReadUInt16();
                        if(r>tile||t>tile||l>r||b>t)throw new IOException("bad frame crop");
                        float z=1f/tile;c.Bounds[k]=new Clip.Crop{X0=l*z,Y0=b*z,X1=r*z,Y1=t*z};if(!c.Bounds[k].Empty)c.Stop=k+1;
                    }
                    if(c.Stop==0||br.BaseStream.ReadByte()!=-1)throw new IOException("visibility bounds tail");
                } j.Layout=c;
            }else{
                string f=Path.Combine(dir,j.Page.ToString("00")+".bc3");long len=(long)j.Layout.W*j.Layout.H;
                using(var fs=File.OpenRead(f)){if(fs.Length!=len)throw new IOException("BC3 length");
                    j.Data=new byte[(int)len];int at=0;while(at<len){int count=fs.Read(j.Data,at,j.Data.Length-at);if(count==0)throw new EndOfStreamException();at+=count;}}
                byte[] h;using(var sha=SHA256.Create()){h=sha.ComputeHash(j.Data);}
                for(int k=0;k<32;k++)if(h[k]!=j.Layout.Hashes[j.Page][k])throw new IOException("page checksum "+j.Page);
            }
        }catch(Exception ex){j.Error=ex.Message;}finally{j.Done=true;}
    }
}
}
