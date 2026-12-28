using System;
using UnityEngine;
using UnityEngine.Rendering;

// Candidate-specific. Each volume keeps its arbitrary seed, wind, age, light and exact primary field.
// No projection / angle atlas. Updates can be reused for all cameras observing one simulation state.
public sealed class ShadowLayer : IDisposable {
 public const int NX=64, NY=64, NZ=48;
 readonly ComputeShader cs;readonly int kernel; public readonly RenderTexture grid;
 public const int BytesPerGrid=4*NX*NY*NZ;
 public ShadowLayer(ComputeShader gen){cs=gen;kernel=cs.FindKernel("Bake");
  grid=new RenderTexture(NX,NY,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear);
  grid.dimension=TextureDimension.Tex3D;grid.volumeDepth=NZ;grid.enableRandomWrite=true;grid.filterMode=FilterMode.Bilinear;grid.wrapMode=TextureWrapMode.Clamp;grid.useMipMap=false;
  if(!grid.Create())throw new Exception("Cannot allocate light-classification field");
 }
 bool pending,valid;Vector4 lastShape,lastTime,lastDrift;Texture lastFlow;
 public bool Record(CommandBuffer cb,Material m,Texture3D flow,float guard,bool force){
  m.SetTexture("_Grid",grid);m.SetFloat("_Guard",guard);
  Vector4 sh=m.GetVector("_Shape"),t=m.GetVector("_TimeC2"),w=m.GetVector("_Drift");
  if(!force&&valid&&lastFlow==flow&&lastShape.Equals(sh)&&lastTime.Equals(t)&&lastDrift.Equals(w))return false;
  lastShape=sh;lastTime=t;lastDrift=w;lastFlow=flow;pending=true;valid=false;
  cb.SetComputeIntParam(cs,"_X",NX);cb.SetComputeIntParam(cs,"_Y",NY);cb.SetComputeIntParam(cs,"_Z",NZ);
  foreach(string n in new[]{"_Shape","_TimeC2","_Drift","_World"})cb.SetComputeVectorParam(cs,n,m.GetVector(n));
  cb.SetComputeFloatParam(cs,"_Burn",m.GetFloat("_Burn"));
  cb.SetComputeTextureParam(cs,kernel,"_Eddy",new RenderTargetIdentifier(flow));
  cb.SetComputeTextureParam(cs,kernel,"_Out",new RenderTargetIdentifier(grid));
  cb.DispatchCompute(cs,kernel,(NX+3)/4,(NY+3)/4,(NZ+3)/4);
  return true;
 }
 public void CommitAfterDraw(){if(pending){pending=false;valid=true;}}
 public void Dispose(){grid.Release();UnityEngine.Object.DestroyImmediate(grid);}
}