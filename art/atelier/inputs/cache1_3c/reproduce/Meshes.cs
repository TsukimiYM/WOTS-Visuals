// Editor-only mesh and texture readers from Cache1_1, GPL-3.0-only.
using UnityEngine;
using System.IO;
using System.Collections.Generic;
public static partial class Table {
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
    static Mesh BuildPyroClusterMesh() {
        var verts=new List<Vector3>();var norms=new List<Vector3>();var corners=new List<Vector2>();var metas=new List<Vector2>();var tris=new List<int>();
        // One axial relief and five authored lobes. No synthesized barrel spacing.
        AddPyroQuad(verts,norms,corners,metas,tris,Vector3.zero,new Vector3(1,0,0),new Vector2(0,0));
        float[,] l={{-.20f,.22f,.66f,.42f,0f},{.22f,.30f,.74f,-1.25f,.02f},{.03f,.46f,.96f,2.05f,.04f},
                     {-.26f,.64f,1.06f,-2.35f,.07f},{.18f,.80f,1.08f,1.15f,.10f}};
        float[] shoulderY={-.016f,.035f,-.045f,.066f,-.033f}; // baked composition, not camera orientation
        for(int k=0;k<5;k++)AddPyroQuad(verts,norms,corners,metas,tris,new Vector3(shoulderY[k],l[k,0],l[k,1]),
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
