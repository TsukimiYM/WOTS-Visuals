using System;using UnityEngine;using UnityEngine.Rendering;
namespace Tsukimi.NavalFX {
// Eight transient spatial classification volumes MAX, shared scene budget; overflow remains original
// 4-3c, not an effect cap. Each borrowed slot belongs to a single existing visual until release.
// No stale volume can be sampled: the dispatch is immediately ahead of the draw in its own camera buffer.
internal sealed class Live44:IDisposable{
    internal const int Count=8,BytesPerGrid=64*64*48*4;
    internal long Frame=1,Dispatches,Denied,Bytes,PeakBytes;
    readonly bool[] used=new bool[Count];readonly RenderTexture[] grid=new RenderTexture[Count];
    ComputeShader shader;int kernel;internal Live44(ComputeShader shader){this.shader=shader;kernel=shader.FindKernel("Bake");}
    internal int Take(){
        if(!shader)return -1;
        for(int i=0;i<Count;i++)if(!used[i]){if(!grid[i]){var t=new RenderTexture(64,64,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear);
              t.dimension=TextureDimension.Tex3D;t.volumeDepth=48;t.enableRandomWrite=true;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;t.useMipMap=false;
              if(!t.Create()){FxResources.Release(t);Denied++;return -1;}grid[i]=t;Bytes+=BytesPerGrid;PeakBytes=Math.Max(PeakBytes,Bytes);}
            used[i]=true;return i;}
        Denied++;return -1;
    }
    internal void Give(int i){if(i>=0&&i<Count)used[i]=false;}
    internal bool Record(int i,CommandBuffer cb,Material src,Material dst){if(!shader||i<0||!used[i]||!grid[i]||!grid[i].IsCreated())return false;
        cb.SetComputeIntParam(shader,"_X",64);cb.SetComputeIntParam(shader,"_Y",64);cb.SetComputeIntParam(shader,"_Z",48);
        cb.SetComputeVectorParam(shader,"_Shape",src.GetVector("_Shape"));cb.SetComputeVectorParam(shader,"_TimeC2",src.GetVector("_TimeC2"));
        cb.SetComputeVectorParam(shader,"_Drift",src.GetVector("_Drift"));cb.SetComputeVectorParam(shader,"_World",src.GetVector("_World"));
        cb.SetComputeFloatParam(shader,"_Burn",src.GetFloat("_Burn"));
        cb.SetComputeTextureParam(shader,kernel,"_Eddy",new RenderTargetIdentifier(src.GetTexture("_Eddy")));
        cb.SetComputeTextureParam(shader,kernel,"_Out",new RenderTargetIdentifier(grid[i]));cb.DispatchCompute(shader,kernel,16,16,12);
        dst.SetTexture("_Grid",grid[i]);dst.SetFloat("_UseFile",0);dst.SetFloat("_UseHull",0);dst.SetFloat("_Mode",0);dst.SetFloat("_Guard",.30f);Dispatches++;return true;
    }
    internal void Clear(){for(int i=0;i<Count;i++){used[i]=false;if(grid[i]){grid[i].Release();FxResources.Release(grid[i]);grid[i]=null;}}Bytes=0;}
    public void Dispose(){Clear();shader=null;}
}
}