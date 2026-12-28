using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tsukimi.NavalFX {
/// <summary>
/// NavalFX R2 v13g2 — World of Warships 0.10.2 Aesthetic Overhaul 3-Tier Muzzle Flash Rig.
/// Zero-GC CommandBuffer submission for Unity 5.6.6f2 (D3D11 SM4.0/5.0, Gamma).
/// Preserves exact BB-62 / C5 total durations (12.0s / 7.2s / 5.15s) and late smoke tails,
/// while delivering authentic WoWS smoke-wrapped cauliflower fire & concussion waves:
///   L1 (Pass 0): Short, punchy high-pressure bulbous conical muzzle emergence & vapour shock collar
///   L2 (Pass 1): Self-occluding OpenCL cauliflower cumulus-Pyro plume + thick sunlit dark cordite smoke
///   L3 (Pass 2): Curated ultra-short muzzle-throat propellant flecks (drawn BEFORE Pass 1 smoke occlusion; zero fireworks!)
///   L4 (Pass 3): positive-identification opaque hull mesh illumination only.
///   Cache1_1 does not submit water effects.
/// </summary>
public enum MuzzleTier {
    Large = 0,
    Medium = 1,
    Small = 2
}

public struct MuzzleTierSpec {
    public float TotalSmokeSec;
    public float TailDiffuseSec;
    public float SpearLifeSec;
    public float SpearLenM;
    public float SpearRadM;
    public float PyroLifeSec;
    public float PyroLenM;
    public float PyroWidthM;
    public float SparkMaxSec;
    public float FlashPeakIntensity;
    public float FlashFastDecay;
    public float FlashSlowIntensity;
    public float FlashSlowLife;
    public float FlashRadiusM;
    public float FlashOffsetZM;
    public float SeaBlastLifeSec;
    public float SeaBlastRadiusM;
    public float SeaBlastMaxHeightM;
    public float SeaBlastOpacity;
    public int BarrelCount;
    public float BarrelSpacingM;
    public float Stagger1Sec;
    public float Stagger2Sec;
    public float VolHandoffSec;
    public float VolAxialSurgeM;
    public float VolBlastStyleX;
    public float ActiveRigMaxSec;
}

public sealed class MuzzleFlashRig : IDisposable {
    static class Prop {
        internal static readonly int Slice=Shader.PropertyToID("_DepthSlice");
        internal static readonly int PyroTex = Shader.PropertyToID("_PyroTex");
        internal static readonly int JetTex = Shader.PropertyToID("_JetTex");
        internal static readonly int MuzzleTime = Shader.PropertyToID("_MuzzleTime");
        internal static readonly int MuzzleGeom = Shader.PropertyToID("_MuzzleGeom");
        internal static readonly int BarrelStagger = Shader.PropertyToID("_BarrelStagger");
        internal static readonly int SunColor = Shader.PropertyToID("_SunColor");
        internal static readonly int AmbColor = Shader.PropertyToID("_AmbColor");
        internal static readonly int FogParams = Shader.PropertyToID("_FogParams");
        internal static readonly int FlashLight = Shader.PropertyToID("_FlashLight");
        internal static readonly int FlashColor = Shader.PropertyToID("_FlashColor");
        internal static readonly int SeaBlast = Shader.PropertyToID("_SeaBlast");
        internal static readonly int SeaBlastCenter = Shader.PropertyToID("_SeaBlastCenter");
        internal static readonly int SeaBlastAxes = Shader.PropertyToID("_SeaBlastAxes");
        internal static readonly int MuzzleV13 = Shader.PropertyToID("_MuzzleV13");
    }

    public static readonly MuzzleTierSpec[] Presets = new MuzzleTierSpec[] {
        // 0: Large (305mm - 510mm Battleship Main Battery, 12.00s total)
        new MuzzleTierSpec {
            TotalSmokeSec = 12.00f, TailDiffuseSec = 1.12f,
            SpearLifeSec = 0.098f, SpearLenM = 15.6f, SpearRadM = 3.45f,
            PyroLifeSec = 0.480f, PyroLenM = 48.5f, PyroWidthM = 34.0f,
            SparkMaxSec = 0.245f,
            FlashPeakIntensity = 2.25f, FlashFastDecay = 21.0f,
            FlashSlowIntensity = 0.78f, FlashSlowLife = 0.44f,
            FlashRadiusM = 62.0f, FlashOffsetZM = 10.5f,
            SeaBlastLifeSec = 0.920f, SeaBlastRadiusM = 44.0f, SeaBlastMaxHeightM = 28.0f, SeaBlastOpacity = 0.90f,
            BarrelCount = 1, BarrelSpacingM = 0f, Stagger1Sec = 0f, Stagger2Sec = 0f,
            VolHandoffSec = 0.24f, VolAxialSurgeM = 4.2f, VolBlastStyleX = 0.55f,
            ActiveRigMaxSec = 1.00f
        },
        // 1: Medium (140mm - 254mm Cruiser Main Battery, 7.20s total)
        new MuzzleTierSpec {
            TotalSmokeSec = 7.20f, TailDiffuseSec = 0.96f,
            SpearLifeSec = 0.078f, SpearLenM = 9.8f, SpearRadM = 2.15f,
            PyroLifeSec = 0.390f, PyroLenM = 29.5f, PyroWidthM = 20.5f,
            SparkMaxSec = 0.195f,
            FlashPeakIntensity = 1.72f, FlashFastDecay = 25.0f,
            FlashSlowIntensity = 0.56f, FlashSlowLife = 0.35f,
            FlashRadiusM = 38.0f, FlashOffsetZM = 6.2f,
            SeaBlastLifeSec = 0.720f, SeaBlastRadiusM = 27.0f, SeaBlastMaxHeightM = 20.0f, SeaBlastOpacity = 0.72f,
            BarrelCount = 1, BarrelSpacingM = 0f, Stagger1Sec = 0f, Stagger2Sec = 0f,
            VolHandoffSec = 0.19f, VolAxialSurgeM = 2.8f, VolBlastStyleX = 0.38f,
            ActiveRigMaxSec = 0.78f
        },
        // 2: Small (76mm - 139mm Destroyer / Secondary Battery, 5.15s total)
        new MuzzleTierSpec {
            TotalSmokeSec = 5.15f, TailDiffuseSec = 0.74f,
            SpearLifeSec = 0.058f, SpearLenM = 5.5f, SpearRadM = 1.25f,
            PyroLifeSec = 0.290f, PyroLenM = 16.2f, PyroWidthM = 11.2f,
            SparkMaxSec = 0.150f,
            FlashPeakIntensity = 1.20f, FlashFastDecay = 31.0f,
            FlashSlowIntensity = 0.35f, FlashSlowLife = 0.26f,
            FlashRadiusM = 22.0f, FlashOffsetZM = 3.4f,
            SeaBlastLifeSec = 0.480f, SeaBlastRadiusM = 14.5f, SeaBlastMaxHeightM = 12.5f, SeaBlastOpacity = 0.34f,
            BarrelCount = 1, BarrelSpacingM = 0f, Stagger1Sec = 0f, Stagger2Sec = 0f,
            VolHandoffSec = 0.15f, VolAxialSurgeM = 1.5f, VolBlastStyleX = 0.22f,
            ActiveRigMaxSec = 0.54f
        }
    };

    public static MuzzleTier TierFromName(string tierSlug) {
        if (string.Equals(tierSlug, "small", StringComparison.OrdinalIgnoreCase)) return MuzzleTier.Small;
        if (string.Equals(tierSlug, "medium", StringComparison.OrdinalIgnoreCase)) return MuzzleTier.Medium;
        return MuzzleTier.Large;
    }

    public static MuzzleTier TierFromArtFamily(int familyId) {
        if (familyId == 12) return MuzzleTier.Small;
        if (familyId == 11) return MuzzleTier.Medium;
        return MuzzleTier.Large;
    }

    Texture2D jetTex;
    Material rigMat;
    Mesh jetClusterMesh;
    Mesh pyroClusterMesh; Mesh threeProxy;
    readonly Mesh[] sparkMeshes = new Mesh[3];
    bool disposed; bool borrowed;

    public bool IsReady { get { return !disposed && rigMat != null && jetTex != null; } }
    public Material SharedMaterial { get { return rigMat; } }

    public MuzzleFlashRig(string runtimeArtDir, int tileQuality, Shader muzzleShader, Texture3D roll, Texture3D noise) {
        if (muzzleShader == null || !muzzleShader.isSupported)
            throw new InvalidOperationException("NavalFXMuzzle shader missing or unsupported");

        int q = 512; // 2ccc authored one exact registered atlas for both release quality packs.
        int jetW = q == 512 ? 1024 : 512;
        int jetH = q == 512 ? 512 : 256;

        jetTex = LoadBc3Texture(Path.Combine(runtimeArtDir, "muzzle_jet_" + q + ".bc3"), jetW, jetH, "NavalFX/MuzzleJet" + q);

        sparkMeshes[0] = LoadSparkTracksMesh(Path.Combine(runtimeArtDir, "muzzle_large_" + q + ".nfxd"), "NavalFX/MuzzleSparksLarge");
        sparkMeshes[1] = LoadSparkTracksMesh(Path.Combine(runtimeArtDir, "muzzle_medium_" + q + ".nfxd"), "NavalFX/MuzzleSparksMedium");
        sparkMeshes[2] = LoadSparkTracksMesh(Path.Combine(runtimeArtDir, "muzzle_small_" + q + ".nfxd"), "NavalFX/MuzzleSparksSmall");

        jetClusterMesh = BuildJetClusterMesh();
        pyroClusterMesh = BuildPyroClusterMesh();

        rigMat = new Material(muzzleShader);
        rigMat.name = "NavalFX/MuzzleRigMat";
        rigMat.renderQueue = 3002;
        rigMat.SetTexture(Prop.JetTex, jetTex);
        if(!roll||!noise||roll.width!=192||roll.height!=192||roll.depth!=1152)throw new IOException("Missing 2ccc registered fire atlas/noise");
        rigMat.SetTexture("_Roll",roll);rigMat.SetTexture("_Noise",noise);rigMat.SetFloat("_FieldSamples",90f);
    }

    internal MuzzleFlashRig(MuzzleFlashRig owner,Shader shader,Texture3D roll,Texture3D noise) {
        if(owner==null||!owner.IsReady||!shader||!shader.isSupported||!roll||roll.width!=192||roll.height!=192||roll.depth!=1152||!noise)throw new IOException("Incomplete paired fire variant");
        borrowed=true;jetTex=owner.jetTex;jetClusterMesh=owner.jetClusterMesh;
        if(!owner.threeProxy)owner.threeProxy=BuildPyroClusterMesh(true);pyroClusterMesh=owner.threeProxy;
        for(int j=0;j<3;j++)sparkMeshes[j]=owner.sparkMeshes[j];
        rigMat=new Material(shader);rigMat.renderQueue=3002;rigMat.SetTexture(Prop.JetTex,jetTex);
        rigMat.SetTexture("_Roll",roll);rigMat.SetTexture("_Noise",noise);rigMat.SetFloat("_FieldSamples",90f);
    }
    public static void ApplyVolumeHandoff(MaterialPropertyBlock volBlock, MuzzleTier tier) {
        if (volBlock == null) return;
        MuzzleTierSpec s = Presets[(int)tier];
        volBlock.SetVector(Prop.MuzzleV13, new Vector4(1f, s.VolHandoffSec, s.VolAxialSurgeM, 0f));
    }

    public static bool IsActiveAt(MuzzleTier tier, float sec) {
        return sec >= 0f && sec < Presets[(int)tier].PyroLifeSec;
    }

    /// <summary>
    /// Records all active WoWS v13g2 muzzle flash layers into a per-camera CommandBuffer (zero GC).
    /// </summary>
    internal readonly HullReceivers Receivers=new HullReceivers();
    internal void RecordLayer(CommandBuffer cb,MuzzleTier tier,Vector3 muzzleWorldPos,Quaternion muzzleWorldRot,float sec,float gain,float seaLevelWorld,Color sunColor,Color ambColor,Vector4 fogParams,Camera camera,MaterialPropertyBlock mpb,Vector4 slice,bool onlyLight){
        if(!IsReady||cb==null||mpb==null||!camera)return;
        var spec=Presets[(int)tier];
        if(sec<0 ||sec>=spec.ActiveRigMaxSec)return;
        float scaleU=.1f*Mathf.Max(.1f,gain);
        mpb.Clear();
        mpb.SetVector(Prop.Slice,slice);
        mpb.SetVector(Prop.MuzzleTime,new Vector4(sec,spec.SpearLifeSec,spec.PyroLifeSec,scaleU));
        mpb.SetVector(Prop.MuzzleGeom,new Vector4(spec.SpearLenM,spec.SpearRadM,spec.PyroLenM,spec.PyroWidthM));
        mpb.SetVector(Prop.BarrelStagger,new Vector4(0,0,0,1));
        mpb.SetColor(Prop.SunColor,sunColor);mpb.SetColor(Prop.AmbColor,ambColor);mpb.SetVector(Prop.FogParams,fogParams);
        mpb.SetVector(Prop.SeaBlast,new Vector4(0,0,2f/Mathf.Max(.1f,gain),1));
        mpb.SetVector(Prop.FlashColor,new Vector4(0,0,0,seaLevelWorld));
        if(onlyLight){
            float fast=spec.FlashPeakIntensity*Mathf.Exp(-sec*spec.FlashFastDecay)*Mathf.Clamp01(sec/.012f+.35f);
            float u=Mathf.Clamp01(sec/spec.FlashSlowLife);
            float power=fast+spec.FlashSlowIntensity*Mathf.Sin(Mathf.Clamp01(u/.26f)*1.5707963f)*(1-u)*(1-u);
            if(power>.015f){
                var c=muzzleWorldPos+muzzleWorldRot*(new Vector3(0,.26f,1)*spec.FlashOffsetZM*scaleU);
                float r=spec.FlashRadiusM*scaleU;
                mpb.SetVector(Prop.FlashLight,new Vector4(c.x,c.y,c.z,r));
                mpb.SetVector(Prop.FlashColor,new Vector4(power,.67f*power,.32f*power,seaLevelWorld));
                Receivers.Draw(cb,camera,c,r,rigMat,mpb);
            }
            return;
        }
        Matrix4x4 muzzleLocalToWorld=Matrix4x4.TRS(muzzleWorldPos,muzzleWorldRot,Vector3.one);
        // 3. Pass 2 — L3 Curated short-lived muzzle-throat propellant flecks
        // Drawn BEFORE Pass 1 Pyro+Smoke so expanding dark cordite smoke naturally occludes sparks!
        Mesh sparks = sparkMeshes[(int)tier];
        if (sparks != null && sec < spec.PyroLifeSec) {
            cb.DrawMesh(sparks, muzzleLocalToWorld, rigMat, 0, 2, mpb);
        }

        // 4. Pass 1 — L2 Self-occluding cauliflower cumulus-Pyro plume & thick sunlit dark cordite smoke
        if (sec < spec.PyroLifeSec) {
            cb.DrawMesh(pyroClusterMesh, muzzleLocalToWorld, rigMat, 0, 1, mpb);
        }

        // 5. Pass 0 — L1 Short high-pressure bulbous conical muzzle emergence & vapour shock collar
        if (sec < spec.SpearLifeSec + spec.Stagger2Sec) {
            cb.DrawMesh(jetClusterMesh, muzzleLocalToWorld, rigMat, 0, 0, mpb);
        }
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        ReleaseObj(rigMat); rigMat = null;
        if(borrowed){jetTex=null;jetClusterMesh=null;pyroClusterMesh=null;Array.Clear(sparkMeshes,0,sparkMeshes.Length);return;}
        ReleaseObj(jetTex); jetTex = null;
        ReleaseObj(jetClusterMesh); jetClusterMesh = null;
        ReleaseObj(pyroClusterMesh); pyroClusterMesh = null;ReleaseObj(threeProxy);threeProxy=null;
        for (int i = 0; i < sparkMeshes.Length; i++) {
            ReleaseObj(sparkMeshes[i]);
            sparkMeshes[i] = null;
        }
    }

    static void ReleaseObj(UnityEngine.Object obj) {
        if (!obj) return;
        if (Application.isEditor && !Application.isPlaying) UnityEngine.Object.DestroyImmediate(obj);
        else UnityEngine.Object.Destroy(obj);
    }

    static Texture2D LoadBc3Texture(string path, int width, int height, string texName) {
        byte[] raw = File.ReadAllBytes(path);
        int expected = width * height;
        if (raw.Length != expected)
            throw new IOException("BC3 size mismatch for " + path + ": got " + raw.Length + ", expected " + expected);
        var tex = new Texture2D(width, height, TextureFormat.DXT5, false, false);
        tex.name = texName;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.anisoLevel = 0;
        tex.LoadRawTextureData(raw);
        tex.Apply(false, true);
        return tex;
    }

    static Mesh LoadSparkTracksMesh(string path, string meshName) {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 8)
            throw new IOException("NFD1 spark file truncated: " + path);

        using (var br = new BinaryReader(new MemoryStream(data))) {
            uint magic = br.ReadUInt32();
            int count = br.ReadInt32();
            if (magic != 0x3144464EU || count < 1 || count > 16384 || data.Length != 8 + 40 * count)
                throw new IOException("Bad NFD1 header or size: " + path);

            var start = new Vector3[count * 4];
            var vel = new Vector3[count * 4];
            var birthDrag = new Vector2[count * 4];
            var stopSeed = new Vector2[count * 4];
            var corners = new Vector2[count * 4];
            var indices = new int[count * 6];

            for (int i = 0; i < count; i++) {
                var p = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float tBirth = br.ReadSingle();
                var v = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var bd = new Vector2(tBirth, br.ReadSingle());
                var ss = new Vector2(br.ReadSingle(), br.ReadSingle());
                int j = i * 4, k = i * 6;
                for (int c = 0; c < 4; c++) {
                    start[j + c] = p;
                    vel[j + c] = v;
                    birthDrag[j + c] = bd;
                    stopSeed[j + c] = ss;
                    corners[j + c] = new Vector2((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f);
                }
                indices[k] = j; indices[k + 1] = j + 1; indices[k + 2] = j + 2;
                indices[k + 3] = j + 2; indices[k + 4] = j + 1; indices[k + 5] = j + 3;
            }

            var m = new Mesh();
            m.name = meshName;
            m.vertices = start;
            m.normals = vel;
            m.uv = birthDrag;
            m.uv2 = stopSeed;
            m.uv3 = corners;
            m.triangles = indices;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 30f);
            m.UploadMeshData(true);
            return m;
        }
    }

    static Mesh BuildJetClusterMesh(){
        var v=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var meta=new List<Vector2>();var idx=new List<int>();
        AddPyroQuad(v,n,uv,meta,idx,Vector3.zero,Vector3.zero,Vector2.zero);
        var m=new Mesh();m.name="NavalFX/SpatialCoreProxy";m.vertices=v.ToArray();m.normals=n.ToArray();m.uv=uv.ToArray();m.uv2=meta.ToArray();m.triangles=idx.ToArray();m.bounds=new Bounds(Vector3.zero,Vector3.one*45);m.UploadMeshData(true);return m;
    }
    static Mesh BuildPyroClusterMesh(bool three=false) {
        var verts=new List<Vector3>();var norms=new List<Vector3>();var corners=new List<Vector2>();var metas=new List<Vector2>();var tris=new List<int>();
        // One axial relief and five authored lobes. No synthesized barrel spacing.
        AddPyroQuad(verts,norms,corners,metas,tris,Vector3.zero,new Vector3(1,0,0),new Vector2(0,0));
        float[,] l={{-.20f,.22f,.66f,.42f,0f},{.22f,.30f,.74f,-1.25f,.02f},{.03f,.46f,.96f,2.05f,.04f},
                     {-.26f,.64f,1.06f,-2.35f,.07f},{.18f,.80f,1.08f,1.15f,.10f}};
        float[] shoulder={-.016f,.035f,-.045f,.066f,-.033f}; // 3-series original authored proxy, borrowed by all three siblings
        for(int k=0;k<5;k++)AddPyroQuad(verts,norms,corners,metas,tris,new Vector3(three?shoulder[k]:0f,l[k,0],l[k,1]),
            new Vector3(l[k,2],l[k,3],l[k,4]),new Vector2(1,0));
        var m = new Mesh();
        m.name = "NavalFX/MuzzlePyroCluster";
        m.vertices = verts.ToArray();
        m.normals = norms.ToArray();
        m.uv = corners.ToArray();
        m.uv2 = metas.ToArray();
        m.triangles = tris.ToArray();
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 45f);
        m.UploadMeshData(true);
        return m;
    }

    static void AddPyroQuad(
        List<Vector3> verts, List<Vector3> norms, List<Vector2> corners, List<Vector2> metas, List<int> tris,
        Vector3 anchor, Vector3 sizeRollDelay, Vector2 meta)
    {
        int i=verts.Count;
        int[,] xyz={{-1,-1,-1},{1,-1,-1},{1,1,-1},{-1,1,-1},{-1,-1,1},{1,-1,1},{1,1,1},{-1,1,1}};
        for(int j=0;j<8;j++){verts.Add(anchor);norms.Add(sizeRollDelay);corners.Add(new Vector2(xyz[j,0],xyz[j,1]));metas.Add(new Vector2(meta.x,xyz[j,2]));}
        int[] ids={0,3,2,0,2,1,5,6,7,5,7,4,4,7,3,4,3,0,1,2,6,1,6,5,4,0,1,4,1,5,3,7,6,3,6,2};
        foreach(int k in ids)tris.Add(i+k);
    }

}
}
