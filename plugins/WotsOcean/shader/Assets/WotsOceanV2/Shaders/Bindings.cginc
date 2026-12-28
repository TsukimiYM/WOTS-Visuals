#ifndef V2_BINDINGS
#define V2_BINDINGS
// Ceto globals. None of these names may be material properties.
float4x4 Ceto_Interpolation, Ceto_ProjectorVP;
float4 Ceto_GridSizes, Ceto_Choppyness;
float3 Ceto_PosOffset;
float2 Ceto_GridScale, Ceto_ScreenGridSize;
float Ceto_MapSize, Ceto_MaxWaveHeight, Ceto_OceanLevel, Ceto_WaveSmoothing, Ceto_GridEdgeBorder;
sampler2D Ceto_DisplacementMap0, Ceto_DisplacementMap1, Ceto_DisplacementMap2, Ceto_DisplacementMap3;
sampler2D Ceto_Overlay_HeightMap, Ceto_Overlay_ClipMap, Ceto_Overlay_NormalMap;
UNITY_DECLARE_TEX2D(Ceto_Overlay_FoamMap);
UNITY_DECLARE_TEX2D(Wots_WakeMap); // VS owns a clamp sampler; PS shares the Ceto foam sampler.
float4 Wots_WakeControl, Wots_WakeMap_TexelSize, Wots_AerialCaps;
UNITY_DECLARE_TEX2D(Ceto_SlopeMap0);
UNITY_DECLARE_TEX2D_NOSAMPLER(Ceto_SlopeMap1);
sampler2D Ceto_FoamMap0;
UNITY_DECLARE_TEX2D(Ceto_FoamTexture0);
UNITY_DECLARE_TEX2D_NOSAMPLER(Ceto_FoamTexture1);
float4 Ceto_FoamTextureScale0, Ceto_FoamTextureScale1;
float Ceto_TextureWaveFoam;
float3 Ceto_FoamTint;
sampler2D Ceto_Reflections0, Ceto_Reflections1;
float Ceto_ReflectionDistortion;
float3 Ceto_ReflectionTint, Ceto_DefaultSkyColor, Ceto_DefaultOceanColor;
sampler2D Ceto_OceanDepth0, Ceto_OceanDepth1, Ceto_DepthBuffer, Ceto_NormalFade;
sampler2D Ceto_RefractionGrab, Ceto_CausticTexture;
float4x4 Ceto_Camera_IVP0, Ceto_Camera_IVP1;
float Ceto_MaxDepthDist, Ceto_AboveRefractionIntensity, Ceto_RefractionDistortion;
float Ceto_DepthBlend, Ceto_EdgeFade, Ceto_AboveInscatterScale;
float3 Ceto_AbsTint, Ceto_AboveInscatterMode, Ceto_CausticTint;
float4 Ceto_AbsCof, Ceto_AboveInscatterColor, Ceto_CausticTextureScale;
float2 Ceto_CausticDistortion;

// Local to the top material. See OceanTop.shader for defaults.
sampler2D Wots_WaveField;
float4 Wots_SurfaceTune;
float4 Wots_WindTime, Wots_Deep, Wots_WakeTint, Wots_SkySun, Wots_Horizon;
float4 Wots_Conditions, Wots_Break, Wots_InvGrid, Wots_Grade;
float Wots_Sea, Wots_Swell, Wots_Roughness, Wots_Sun;
float Wots_FoamGain, Wots_FoamOpacity, Wots_Air, Wots_SharedFog;
float4 Wots_RipRot, Wots_Front, Wots_Lace, Wots_Light, Wots_Caps, Wots_WaveMix;
float4 Wots_FoamLOD, Wots_Froth, Wots_BandScale, Wots_FarSlope;
float4 Wots_CrestLight, Wots_Clarity, Wots_Flight, Wots_Aeration, Wots_SeaAir;
float Wots_Inspect;
float4 Wots_BlastParams;
// Global analytical gun-blast ring buffer (set via Shader.SetGlobal*, zero extra samplers).
float Wots_BlastCount;
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_BlastPos[1];
#else
StructuredBuffer<float4> Wots_BlastPos;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_BlastDir[1];
#else
StructuredBuffer<float4> Wots_BlastDir;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_BlastFlash[1];
#else
StructuredBuffer<float4> Wots_BlastFlash;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_BlastHullPos[1];
#else
StructuredBuffer<float4> Wots_BlastHullPos;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_BlastHullDim[1];
#else
StructuredBuffer<float4> Wots_BlastHullDim;
#endif
// Global analytical ordnance water-impact ring buffer (32 slots, zero extra samplers).
float Wots_ImpactCount;
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_ImpactPos[1];
#else
StructuredBuffer<float4> Wots_ImpactPos;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_ImpactData[1];
#else
StructuredBuffer<float4> Wots_ImpactData;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_ImpactDir[1];
#else
StructuredBuffer<float4> Wots_ImpactDir;
#endif
#endif
