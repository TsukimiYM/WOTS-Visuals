using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using UnityEngine;

namespace Tsukimi.NavalFX {
// One verified scene cache per volume family. Units are metres and seconds.
// Background worker parses & RLE-decodes one keyframe at a time; main thread uploads without scene stutter.
internal sealed class VolumeArt {
    internal struct Frame {
        internal float Time;
        internal Vector3 Lo, Size, InvSize;
        internal int Offset, Length;
        internal bool HasSignal;
        internal Vector3 SignalLo,SignalHi; // Filter-padded coordinates in authored metres.
    }
    internal int Dim, Count, Loaded;
    internal bool Water {get{return Art.IsWater(id);}}
    internal int Family {get{return id;}}
    internal float StopSec, Steps;
    internal Frame[] Frames;
    internal Texture3D[] Tex;
    internal Mesh Drops;
    internal bool Ready, Failed;

    readonly string filePath, name,approved;
    readonly int tile, id;
    readonly Action<string> say;
    byte[] payload;
    Color32[] decodeBuf;
    volatile bool retired;
    bool wanted;

    sealed class Job {
        internal int Index; // -1 = read & verify file header, >=0 = RLE decode keyframe Index
        internal byte[] Payload;
        internal Frame[] Frames;
        internal int Dim;
        internal float StopSec;
        internal Color32[] Pixels;
        internal SprayTracks Spray;
        internal bool HasSignal;
        internal Vector3 SignalLo,SignalHi;
        internal string Error;
        internal volatile bool Done;
    }
    Job job;

    internal VolumeArt(string tierFolder, int t, Action<string> log) : this(tierFolder,t,log,2) {}
    internal VolumeArt(string tierFolder, int t, Action<string> log, int group) {
        id = group; name = Art.Names[id] + "Vol";
        filePath = Path.Combine(Path.Combine(tierFolder, name), "volume.nfxv");
        tile = t;
        Steps = !Water ? (t >= 512 ? 44f : 32f) : (t >= 512 ? 56f : 36f);
        say = log;
    }

    internal VolumeArt(string path,int t,Action<string> log,int group,string expected):this("",t,log,group){filePath=path;approved=expected;}
    internal void Want() { if (!retired && !Failed && !Ready) wanted = true; }

    internal void Close() {
        retired = true; job = null; payload = null; decodeBuf = null;
        if (Tex != null) foreach (var t in Tex) if (t) FxResources.Release(t);
        if (Drops) FxResources.Release(Drops);
        Drops = null;
        Tex = null; Frames = null; Ready = false; Loaded = 0;
    }

    internal void Pump() {
        if (retired || Failed || Ready) return;
        if (job != null) {
            if (!job.Done) return;
            Job j = job; job = null;
            try {
                if (j.Error != null) throw new IOException(j.Error);
                if (j.Index < 0) {
                    Dim = j.Dim; Count = j.Frames.Length; StopSec = j.StopSec;
                    Frames = j.Frames; payload = j.Payload;
                    Tex = new Texture3D[Count];
                    decodeBuf = new Color32[Dim * Dim * Dim];
                    if(j.Spray!=null){
                        Drops=new Mesh();
                        Drops.name="NavalFX/"+name+"/Drops";
                        j.Spray.Upload(Drops);
                    }
                } else {
                    Frames[j.Index].HasSignal=j.HasSignal;
                    Frames[j.Index].SignalLo=j.SignalLo;Frames[j.Index].SignalHi=j.SignalHi;
                    var t = new Texture3D(Dim, Dim, Dim, TextureFormat.RGBA32, false);
                    Tex[j.Index] = t; // close can reclaim partially uploaded textures too
                    t.name = "NavalFX/" + name + "/" + j.Index;
                    t.wrapMode = TextureWrapMode.Clamp;
                    t.filterMode = FilterMode.Bilinear;
                    t.SetPixels32(j.Pixels, 0);
                    t.Apply(false, true);
                    Loaded++;
                    if (Loaded == Count) {
                        Ready = true; wanted = false; payload = null; decodeBuf = null;
                        if (say != null) say(name+" 3D ready: " + Count + " keyframes (" + Dim + "^3 Texture3D, max steps=" + (int)Steps + "); stop=" + StopSec.ToString("0.##") + "s");
                    }
                }
            } catch (Exception ex) {
                Failed = true; wanted = false; Close();
                if (say != null) say(name+" 3D unavailable (native or validated legacy card fallback): " + ex.Message);
            }
        }
        if (wanted && !Failed && !Ready && job == null) {
            var j = new Job();
            j.Index = Frames == null ? -1 : Loaded;
            if (j.Index >= 0) { j.Payload = payload; j.Frames = Frames; j.Dim = Dim; j.Pixels = decodeBuf; }
            job = j;
            ThreadPool.QueueUserWorkItem(delegate(object ignored) { Work(j); });
        }
    }

    internal void Sample(float sec, out int a, out int b, out float blend) {
        int n = Count;
        if (sec <= Frames[0].Time) { a = 0; b = n > 1 ? 1 : 0; blend = 0f; return; }
        if (sec >= Frames[n - 1].Time) { a = n - 1; b = n - 1; blend = 0f; return; }
        int lo = 0, hi = n - 1;
        while (lo + 1 < hi) {
            int mid = (lo + hi) >> 1;
            if (Frames[mid].Time <= sec) lo = mid; else hi = mid;
        }
        a = lo; b = hi;
        float dt = Frames[b].Time - Frames[a].Time;
        blend = dt > 1e-5f ? Mathf.Clamp01((sec - Frames[a].Time) / dt) : 0f;
    }

    static string Hex(byte[] data) { return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant(); }

    void Work(Job j) {
        try {
            if (retired) return;
            if (j.Index < 0) {
                string expected = approved??AssetIdentity.GetVolume(tile,id);
                if (string.IsNullOrEmpty(expected)) throw new IOException("unsupported volume tier " + tile);
                var info = new FileInfo(filePath);
                if (!info.Exists || info.Length < 64 || info.Length > 32 * 1024 * 1024) throw new IOException("missing or invalid volume.nfxv");
                byte[] all = File.ReadAllBytes(filePath);
                using (var sha = SHA256.Create())
                    if (Hex(sha.ComputeHash(all)) != expected) throw new IOException("volume.nfxv checksum mismatch");
                if(Water)j.Spray=new SprayTracks(Path.Combine(Path.GetDirectoryName(filePath),"drops.nfxd"),tile,id);
                using (var br = new BinaryReader(new MemoryStream(all))) {
                    if (br.ReadUInt32() != 0x3156464EU) throw new IOException("volume signature");
                    int dim = br.ReadInt32();
                    int cnt = br.ReadInt32();
                    float stop = br.ReadSingle();
                    if (dim < 16 || dim > 96 || cnt < 2 || cnt > 128 || !(stop > 0f && stop < 60f)) throw new IOException("volume header");
                    var frames = new Frame[cnt];
                    int headerEnd = 16 + cnt * 36;
                    int payLen = all.Length - headerEnd;
                    if (payLen <= 0) throw new IOException("empty volume payload");
                    for (int k = 0; k < cnt; k++) {
                        float t = br.ReadSingle();
                        Vector3 lo = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        Vector3 sz = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        int off = br.ReadInt32(), len = br.ReadInt32();
                        if (!(sz.x > 0f && sz.y > 0f && sz.z > 0f) || off < 0 || len < 1 || off > payLen-len ||
                            !(t>=0 && t<=stop) || (k>0 && t<=frames[k-1].Time)) throw new IOException("bad volume keyframe " + k);
                        frames[k] = new Frame {
                            Time = t, Lo = lo, Size = sz,
                            InvSize = new Vector3(1f / sz.x, 1f / sz.y, 1f / sz.z),
                            Offset = headerEnd + off, Length = len
                        };
                    }
                    j.Dim = dim; j.StopSec = stop; j.Frames = frames; j.Payload = all;
                }
            } else {
                Frame f = j.Frames[j.Index];
                byte[] pay = j.Payload;
                Color32[] dst = j.Pixels;
                int total = j.Dim * j.Dim * j.Dim;
                Array.Clear(dst, 0, total);
                int pos = f.Offset, end = f.Offset + f.Length, vi = 0;
                // First field lookup precedes distortion in both blast shaders. A
                // texel with zero R and G cannot reach the lighting path. Do not
                // use this bound for spray (the water shader moves its first UV).
                bool water=Water;int dim=j.Dim;
                int left=dim,bottom=dim,front=dim,right=-1,top=-1,back=-1;
                while (pos < end) {
                    byte tag = pay[pos++];
                    int cnt = (tag & 0x7F) + 1;
                    if (vi + cnt > total) throw new IOException("volume RLE overflow");
                    if ((tag & 0x80) != 0) {
                        vi += cnt;
                    } else {
                        if (pos + cnt * 4 > end) throw new EndOfStreamException("volume RLE truncated");
                        for (int k = 0; k < cnt; k++) {
                            if(!water&&(pay[pos]!=0||pay[pos+1]!=0)){
                                int row=vi/dim,x=vi-row*dim,z=row/dim,y=row-z*dim;
                                if(x<left)left=x;if(x>right)right=x;
                                if(y<bottom)bottom=y;if(y>top)top=y;
                                if(z<front)front=z;if(z>back)back=z;
                            }
                            dst[vi++] = new Color32(pay[pos], pay[pos + 1], pay[pos + 2], pay[pos + 3]);
                            pos += 4;
                        }
                    }
                }
                if (vi != total) throw new IOException("volume RLE short decode");
                j.HasSignal=water||right>=0;
                if(!water&&j.HasSignal){
                    Vector3 cell=f.Size/dim;
                    j.SignalLo=f.Lo+Vector3.Scale(cell,new Vector3(left-1,bottom-1,front-1));
                    j.SignalHi=f.Lo+Vector3.Scale(cell,new Vector3(right+2,top+2,back+2));
                }
            }
        } catch (Exception ex) { j.Error = ex.Message; }
        finally { j.Done = true; }
    }

    // Only unpacked on the worker. Unity receives one immutable mesh per family,
    // and drops its CPU-side copy immediately after the upload.
    sealed class SprayTracks {
        readonly Vector3[] start, velocity;
        readonly Vector2[] birthDrag, stopSeed, corners;
        readonly int[] indices;
        internal SprayTracks(string path,int tier,int group){
            int count=tier==512?8192:3072;
            if(new FileInfo(path).Length!=8+40*count)throw new IOException("water tracks length");
            byte[] data=File.ReadAllBytes(path);
            using(var sha=SHA256.Create())
                if(Hex(sha.ComputeHash(data))!=AssetIdentity.GetDrops(tier,group))throw new IOException("water tracks checksum");
            start=new Vector3[count*4];velocity=new Vector3[count*4];
            birthDrag=new Vector2[count*4];stopSeed=new Vector2[count*4];corners=new Vector2[count*4];
            indices=new int[count*6];
            using(var br=new BinaryReader(new MemoryStream(data))){
                if(br.ReadUInt32()!=0x3144464EU||br.ReadInt32()!=count)throw new IOException("water tracks signature");
                for(int i=0;i<count;i++){
                    Vector3 p=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
                    float t=br.ReadSingle();
                    Vector3 vel=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
                    Vector2 life=new Vector2(t,br.ReadSingle()),end=new Vector2(br.ReadSingle(),br.ReadSingle());
                    int j=i*4,k=i*6;
                    for(int c=0;c<4;c++){
                        start[j+c]=p;velocity[j+c]=vel;birthDrag[j+c]=life;stopSeed[j+c]=end;
                        corners[j+c]=new Vector2((c&1)==0?-1:1,(c&2)==0?-1:1);
                    }
                    indices[k]=j;indices[k+1]=j+1;indices[k+2]=j+2;
                    indices[k+3]=j+2;indices[k+4]=j+1;indices[k+5]=j+3;
                }
            }
        }
        internal void Upload(Mesh mesh){
            mesh.vertices=start;mesh.normals=velocity;mesh.uv=birthDrag;mesh.uv2=stopSeed;mesh.uv3=corners;
            mesh.triangles=indices;
            mesh.bounds=new Bounds(new Vector3(.5f,.5f,.5f),Vector3.one*1.5f);
            mesh.UploadMeshData(true);
        }
    }
}
}
