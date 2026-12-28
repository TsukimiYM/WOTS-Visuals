using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;
using System.Runtime.InteropServices;
using UnityEngine;
using P=NavalFX.Cache4_3c.C2Plume;
namespace Tsukimi.NavalFX {
// Optional scene-owned material routes. Neither a cache miss nor an invalid page creates/hides an event.
internal sealed class Hot44 : IDisposable {
    internal Shader Hot,Smoke; internal PageBank Bank;internal Live44 Live;internal void Tick(){if(Bank!=null)Bank.Tick();if(Live!=null)Live.Frame++;} AssetBundle bundle;
    internal long HeatDraws,PackedDraws,ColdDraws,UnknownDraws;
    internal const string ExpectedHash="2FD6DA37E773D52606DE84446861DC3DED1B5E66CA9A34146E1380F11A93D597";
    internal static string Root(string originalDir){return Path.GetFullPath(Path.Combine(originalDir,Path.Combine("../../Cache4_4",new DirectoryInfo(originalDir).Name)));}
    internal void Open(string dir,int tile){
        string file=Path.Combine(dir,"navalfx_hot44.bundle");PlumeLibrary.Check(file,ExpectedHash);
        BindBundle(file);
        try{Bank=new PageBank(dir,tile);}catch(Exception e){Debug.LogWarning("[NavalFX 4-4] smoke cache unavailable; original 4-3c smoke: "+e.Message);}
    }
    void BindBundle(string file){
        bundle=AssetBundle.LoadFromFile(file);if(!bundle)throw new IOException("4_4 optional bundle");
        Hot=bundle.LoadAsset<Shader>("assets/editor/hottight.shader");Smoke=bundle.LoadAsset<Shader>("assets/editor/layered.shader");
        if(!Hot||!Hot.isSupported||!Smoke||!Smoke.isSupported)throw new NotSupportedException("4_4 optional D3D shaders");
        try{if(SystemInfo.supportsComputeShaders&&SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)){var cs=bundle.LoadAsset<ComputeShader>("assets/editor/shadowlayer.compute");if(cs)Live=new Live44(cs);}}catch(Exception e){Debug.LogWarning("[NavalFX 4-4] no live smoke field: "+e.Message);}
    }
    internal void OpenChecked(string dir,ref PageBank prepared){BindBundle(Path.Combine(dir,"navalfx_hot44.bundle"));Bank=prepared;prepared=null;}
    public void Dispose(){if(Live!=null)Live.Dispose();Live=null;if(Bank!=null)Bank.Dispose();Bank=null;Hot=null;Smoke=null;if(bundle)bundle.Unload(true);bundle=null;}
}
internal sealed class PageBank:IDisposable{
    const int N=64*64*48,Stride=N*4,Slots=56,Depth=6; // 42 MiB for packed GPU texels; object reuse, no deferred-eviction allocations.
    internal const long Limit=Slots*(long)Stride;
    internal long Bytes,PeakBytes,Uploads,Evictions,Rejected,Faults,WallTicks; internal int MaxQueue;
    // These must match the generated, independently verified seek tables; payload is authenticated per raw page off-thread.
    const string IndexHQ="1ac3374060585552f6bc3c55bcf5d203e9f5a0395d9ccf2f6a99cb4c9ee2249f",IndexLow="a48827818a916914d306be2c20ddb509f106b3f6741f08be744af8ac5aae30b7";
    internal sealed class Entry{internal int offset,compressed;internal byte[] hash;internal bool broken;internal int slot=-1;}
    internal sealed class Row{internal float[] t;internal Entry[] pages;internal Vector4[] lo,hi;}
    readonly Row[,] rows=new Row[3,6]; readonly Texture3D[] tex=new Texture3D[Slots];readonly Entry[] occupants=new Entry[Slots];readonly long[] touches=new long[Slots];
    readonly Entry[] queue=new Entry[Depth];readonly Vector4[] minHull=new Vector4[8],maxHull=new Vector4[8];
    readonly string blob;readonly object gate=new object();int count;bool closed;Entry inflight,ready;byte[] decoded;Color32[] pixels;long frame=1;
    static int globalIo; // one transient job even if scenes change rapidly
    internal PageBank(string dir,int tile){
        var idx=Path.Combine(dir,"pages.idx");PlumeLibrary.Check(idx,tile==512?IndexHQ:IndexLow);blob=Path.Combine(dir,"pages.bin");var length=new FileInfo(blob).Length;
        using(var b=new BinaryReader(File.OpenRead(idx))){
            if(b.ReadInt32()!=0x34425846||b.ReadInt32()!=1||b.ReadInt32()!=(tile==512?128:80)||b.ReadInt32()!=18)throw new IOException("4_4 index");
            long last=0;
            for(int i=0;i<18;i++){int s=b.ReadInt32(),id=b.ReadInt32(),n=b.ReadInt32();if(s!=i/6||id!=i%6||n<4||n>128||(n-1)%3!=0)throw new IOException("4_4 identity");
                var r=rows[s,id]=new Row{t=new float[n],pages=new Entry[(n-1)/3],lo=new Vector4[n*16],hi=new Vector4[n*16]};
                for(int j=0;j<n;j++){r.t[j]=b.ReadSingle();if(j>0&&r.t[j]<=r.t[j-1])throw new IOException("4_4 times");}
                for(int k=0;k<n*16;k++){r.lo[k]=Vec(b);r.hi[k]=Vec(b);}
                for(int k=0;k<r.pages.Length;k++){var e=r.pages[k]=new Entry{offset=b.ReadInt32(),compressed=b.ReadInt32(),hash=b.ReadBytes(32)};
                    if(e.hash.Length!=32||e.offset!=last||e.compressed<1||e.compressed>2*Stride)throw new IOException("4_4 page index");last+=e.compressed;}
            }if(last!=length||b.BaseStream.Position!=b.BaseStream.Length)throw new IOException("4_4 bank length");
        }
    }
    static Vector4 Vec(BinaryReader b){return new Vector4(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());}
    static int Interval(float[] ts,float t){int j=Array.BinarySearch(ts,t);return Mathf.Clamp(j<0?~j:j,1,ts.Length-1)-1;}
    void Ask(Entry e,bool priority){if(e==null||e.broken||e.slot>=0||closed)return;
        lock(gate){if(closed||e==inflight||e==ready)return;for(int k=0;k<count;k++)if(queue[k]==e)return;
            if(count==Depth){if(!priority)return;count--;} // an evicted request is only a visual cache miss
            if(priority){for(int k=count;k>0;k--)queue[k]=queue[k-1];queue[0]=e;}else queue[count]=e;
            count++;if(count>MaxQueue)MaxQueue=count;}
    }
    void StartIo(){
        lock(gate){if(closed||count==0||inflight!=null||ready!=null||Interlocked.CompareExchange(ref globalIo,1,0)!=0)return;
            var e=inflight=queue[0];for(int k=1;k<count;k++)queue[k-1]=queue[k];queue[--count]=null;
            if(!ThreadPool.QueueUserWorkItem(delegate(object unused){Read(e);})){inflight=null;Interlocked.Exchange(ref globalIo,0);}
        }
    }
    void Read(Entry e){byte[] raw=null;try{
        var data=new byte[e.compressed];using(var f=File.OpenRead(blob)){f.Position=e.offset;Full(f,data);}
        var buf=new byte[Stride];using(var f=new MemoryStream(data,false))using(var z=new DeflateStream(f,CompressionMode.Decompress)){Full(z,buf);if(z.ReadByte()!=-1)throw new IOException("page overflow");}
        using(var sha=SHA256.Create()){var h=sha.ComputeHash(buf);for(int i=0;i<32;i++)if(h[i]!=e.hash[i])throw new IOException("page checksum");}
        raw=buf;
    }catch(Exception){}finally{lock(gate){inflight=null;if(!closed){ready=e;decoded=raw;}}Interlocked.Exchange(ref globalIo,0);}}
    static void Full(Stream f,byte[] dst){int off=0;while(off<dst.Length){int n=f.Read(dst,off,dst.Length-off);if(n<=0)throw new EndOfStreamException();off+=n;}}
    // Call only between camera passes. Current + preceding frame are protected from LRU slot reuse.
    internal void Tick(){if(closed)return;frame++;Entry e;byte[] b;lock(gate){e=ready;b=decoded;ready=null;decoded=null;}
        if(e!=null){if(b==null){e.broken=true;Faults++;if(Faults==1)Debug.LogWarning("[NavalFX 4-4] invalid packed page; using original 4-3c for that page.");}else Upload(e,b);}StartIo();}
    void Upload(Entry e,byte[] raw){int slot=-1;long min=long.MaxValue;
        for(int i=0;i<Slots;i++){if(!tex[i]){slot=i;break;}if(touches[i]<frame-1&&touches[i]<min){min=touches[i];slot=i;}}
        if(slot<0){Rejected++;return;}
        var at=System.Diagnostics.Stopwatch.GetTimestamp();
        try{if(pixels==null)pixels=new Color32[N];
            var pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);try{Marshal.Copy(raw,0,pin.AddrOfPinnedObject(),raw.Length);}finally{pin.Free();}
            if(occupants[slot]!=null){occupants[slot].slot=-1;occupants[slot]=null;Evictions++;}
            if(!tex[slot]){tex[slot]=new Texture3D(64,64,48,TextureFormat.RGBA32,false);tex[slot].filterMode=FilterMode.Bilinear;tex[slot].wrapMode=TextureWrapMode.Clamp;Bytes+=Stride;if(Bytes>PeakBytes)PeakBytes=Bytes;}
            // Keep CPU copy readable to safely reuse physical Unity Texture3D slots; CPU backing <= same 42 MiB and is accounted separately.
            tex[slot].SetPixels32(pixels);tex[slot].Apply(false,false);
            e.slot=slot;occupants[slot]=e;touches[slot]=frame;Uploads++;
        }catch(Exception){e.broken=true;Faults++;}finally{WallTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-at;}
    }
    internal bool Bind(Material src,Material dst,P.Size s,int seed,float age){
        if(closed||seed<0||seed>=6||src.GetVector("_Drift").sqrMagnitude>.0121f)return false;
        Row r=rows[(int)s,seed];int lo=Interval(r.t,age),g=lo/3,c=lo%3;Entry e=r.pages[g];
        if(e.slot<0){Ask(e,true);return false;}int slot=e.slot;touches[slot]=frame;
        if(g+1<r.pages.Length&&r.t[(g+1)*3]-age<.24f)Ask(r.pages[g+1],false);
        float v=Mathf.Clamp01((age-r.t[lo])/(r.t[lo+1]-r.t[lo]));Vector4 w=Vector4.zero;w[c]=1-v;w[c+1]=v;
        dst.SetTexture("_Pack",tex[slot]);dst.SetVector("_Weights",w);dst.SetFloat("_UseFile",1f);dst.SetFloat("_Mode",0);dst.SetFloat("_Guard",.30f);
        int hot=src.GetFloat("_Burn")<1.02f?8:0;
        for(int i=0;i<8;i++){int j=lo*16+hot+i;minHull[i]=Vector4.Min(r.lo[j],r.lo[j+16]);maxHull[i]=Vector4.Max(r.hi[j],r.hi[j+16]);}
        dst.SetVectorArray("_HullMin",minHull);dst.SetVectorArray("_HullMax",maxHull);dst.SetFloat("_UseHull",1);return true;
    }
    public void Dispose(){lock(gate){closed=true;count=0;ready=null;decoded=null;Array.Clear(queue,0,queue.Length);}
        for(int j=0;j<Slots;j++){if(occupants[j]!=null)occupants[j].slot=-1;occupants[j]=null;if(tex[j])FxResources.Release(tex[j]);tex[j]=null;}pixels=null;Bytes=0;}
}
internal sealed class Hot44Material{
    readonly Hot44 set;readonly P.Size size;readonly int seed;Material hot,smoke;int slot=-1;long first;bool fault;
    internal Hot44Material(Hot44 s,P.Size p,int id){set=s;size=p;seed=id;}
    static void Sync(Material from,Material to){
        to.SetFloat("_Burn",from.GetFloat("_Burn"));to.SetVector("_Shape",from.GetVector("_Shape"));to.SetVector("_TimeC2",from.GetVector("_TimeC2"));
        to.SetVector("_World",from.GetVector("_World"));to.SetVector("_Drift",from.GetVector("_Drift"));to.SetVector("_KeyC4",from.GetVector("_KeyC4"));
    }
    static Material New(Shader sh,Material from){var m=new Material(sh);m.SetTexture("_Eddy",from.GetTexture("_Eddy"));m.SetFloat("_Steps",from.GetFloat("_Steps"));return m;}
    internal Material Pick(P p,float age,UnityEngine.Rendering.CommandBuffer cb){Material src=p.material;float burn=src.GetFloat("_Burn");if(p.Transparent)return src;
        if(age<.82f&&burn<1.01f){if(!hot)hot=New(set.Hot,src);Sync(src,hot);float x=Mathf.Clamp01((burn-.28f)/.73f);
            float emit=1-x*x*(3-2*x);hot.SetFloat("_HotPad",Mathf.Max(.212f,Mathf.Log(Mathf.Max(emit,.000001f)/.00079f)/9f+.006f));
            set.HeatDraws++;return hot;}
        if(age<.82f||burn<1.30f){set.ColdDraws++;return src;}
        if(seed<0||seed>=6){
            set.UnknownDraws++;var live=set.Live;if(live==null||fault)return src;
            try{if(slot<0){slot=live.Take();first=live.Frame;}if(slot<0||live.Frame<=first)return src;
                if(!smoke)smoke=New(set.Smoke,src);
                if(!live.Record(slot,cb,src,smoke))return src;Sync(src,smoke);return smoke;
            }catch(Exception e){fault=true;Debug.LogWarning("[NavalFX 4-4] live field unavailable; original smoke: "+e.Message);return src;}
        }
        if(set.Bank==null)return src;if(!smoke)smoke=New(set.Smoke,src);
        if(!set.Bank.Bind(src,smoke,size,seed,age)){set.ColdDraws++;return src;}
        Sync(src,smoke);set.PackedDraws++;return smoke;
    }
    internal void Close(){if(slot>=0&&set.Live!=null)set.Live.Give(slot);slot=-1;if(hot)FxResources.Release(hot);if(smoke)FxResources.Release(smoke);hot=null;smoke=null;}
}
}