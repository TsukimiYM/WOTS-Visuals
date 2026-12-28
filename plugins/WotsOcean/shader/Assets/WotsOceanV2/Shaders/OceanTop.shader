Shader "WOTS/OceanTopSide_TFA"
{
	Properties
	{
		[HideInInspector] _CullFace ("__cf", Float) = 2.0
        [NoScaleOffset] Wots_WaveField ("Optical spectrum", 2D) = "gray" {}
        Wots_SurfaceTune ("Wavelets, refl detail, glint bias, tone shift", Vector) = (0.06,0.80,0,0)
        Wots_WindTime ("Wind XZ, wave seconds, sea relief", Vector) = (1,0,0,0)
        Wots_CrestLight ("Crest scatter RGB, gain", Vector) = (.020,.120,.130,.32)
        Wots_Clarity ("RGB extinction per metre, range m", Vector) = (.196,.080,.069,142)
        Wots_Flight ("Local light fade start/end m, far contrast, detail", Vector) = (350,1850,.30,1.12)
        Wots_Aeration ("Air drive, threshold, brightness, fine contribution", Vector) = (1,.16,1,.19)
        Wots_SeaAir ("Haze, foam warmth, airborne wake, twilight", Vector) = (.76,.29,.88,0)
        Wots_Inspect ("Bitmask: view 0..2, +4 no caps, +8 no glint, +16 no crest", Float) = 0
        Wots_Sea ("Sea weight", Range(0,1)) = 0.5
        Wots_Swell ("Swell relief", Range(0.5,1.4)) = 1
        Wots_Deep ("Deep water", Color) = (0.036,0.148,0.238,1)
        Wots_Roughness ("GGX alpha", Range(0.035,0.25)) = 0.085
        Wots_Sun ("Direct reflection", Range(0,1.4)) = 0.86
        Wots_FoamGain ("Break response", Range(0,1.5)) = 0.50
        Wots_FoamOpacity ("Foam opacity", Range(0,0.85)) = 0.68
        [NoScaleOffset] Wots_WakeMap ("Private projector RT", 2D) = "black" {}
        Wots_WakeControl ("Field valid, Atlantic, surface, bubbles", Vector) = (0,0,1,1)
        Wots_WakeTint ("Wake RGB, mix", Color) = (1,1,1,0)
        Wots_Air ("Twilight air distance factor", Range(0.45,1)) = 1
        Wots_SharedFog ("Match scene fog", Float) = 1
        Wots_BandScale ("Coarse and mid drift, wave scale, crest scale", Vector) = (1.95,.95,.605,.905)
        Wots_FarSlope ("Far slope XY deltas, fine and ripple scales", Vector) = (-.82,-.825,.135,.0235)
        Wots_RipRot ("Decoded ripple rotation", Vector) = (7.5787,2.4625,-2.4625,7.5787)
        Wots_Front ("Wind slopes XY, crest gate, daylight altitude", Vector) = (0,0,0,0)
        Wots_Lace ("Detail response, bias, far porosity, breakup", Vector) = (1.42,0,.79,0)
        Wots_Light ("Body, sky, rim extension, wetness", Vector) = (1,0,0,1)
        Wots_Caps ("Cap contrast, bias, close and far slope mix", Vector) = (1,0,0,0)
        Wots_WaveMix ("Near fine, phase, ripple weight, night", Vector) = (1,0,0,0)
        Wots_AerialCaps ("Aerial moderate and heavy cap gates", Vector) = (0,0,0,0)
        Wots_FoamLOD ("Foam warp RG, mid and fine weights", Vector) = (0,0,1,1)
        Wots_Froth ("Natural foam tint, optical crest blend", Vector) = (1,1,1,1)
        Wots_SkySun ("Toward sun XYZ, twilight", Vector) = (0,1,0,0)
        Wots_InvGrid ("Reciprocal grid periods", Vector) = (1,1,1,1)
        Wots_Grade ("Day shadow correction", Vector) = (0,0,0,0)
        Wots_Conditions ("Storm, night, trail weight, near ripple", Vector) = (0,0,0,.008)
        Wots_Break ("Group floor, crest floor, toe, knee", Vector) = (.14,.10,.16,.46)
        Wots_Horizon ("Twilight reflection", Color) = (0.86,0.58,0.41,1)
        [HideInInspector] Wots_ImpactCount ("Water impacts in this view", Float) = 0
        [HideInInspector] Wots_EventCount ("Visible surface residues", Float) = 0
        Wots_BlastParams ("Blast enable, wind speed, impact enable, reserved", Vector) = (1,0,1,0)
    }
	SubShader
	{
		Tags { "OceanMask"="Ceto_ProjectedGrid_Top" "RenderType"="Ceto_ProjectedGrid_Top" "IgnoreProjector"="True" "Queue"="AlphaTest+50" }
		LOD 200

		GrabPass { "Ceto_RefractionGrab" }

		zwrite on
		cull [_CullFace]

		CGPROGRAM
		#pragma surface OceanSurfTop OceanBRDF noforwardadd nolightmap nofog finalcolor:OceanFinalColor
		#pragma vertex OceanVert
		#pragma target 5.0
        #pragma only_renderers d3d11

		#pragma multi_compile_fog
		#pragma multi_compile __ CETO_REFLECTION_ON
		#pragma multi_compile __ CETO_UNDERWATER_ON
		#pragma multi_compile __ CETO_USE_OCEAN_DEPTHS_BUFFER
		#pragma multi_compile __ CETO_USE_4_SPECTRUM_GRIDS
		#pragma multi_compile __ CETO_STERO_CAMERA

		#define CETO_OCEAN_TOPSIDE
		#define CETO_OPAQUE_QUEUE

		#include "./Bindings.cginc"
		#include "./Projection.cginc"
		#include "./GunBlast.cginc"
		#include "./WaterImpact.cginc"
		#include "./Vertex.cginc"
		#include "./Refraction.cginc"
		#include "./SurfaceEvents.cginc"
		#include "./Waves.cginc"
		#include "./Optics.cginc"
		#include "./Surface.cginc"

		ENDCG

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }

			zwrite on
			ztest lequal
			cull [_CullFace]

			CGPROGRAM
			#pragma vertex OceanVertShadow
			#pragma fragment OceanFragShadow
			#pragma target 5.0
        #pragma only_renderers d3d11

			#pragma multi_compile_shadowcaster
			#pragma multi_compile __ CETO_USE_4_SPECTRUM_GRIDS
			#pragma multi_compile __ CETO_STERO_CAMERA

			#include "UnityCG.cginc"
			#include "./Bindings.cginc"
			#include "./Projection.cginc"
			#include "./Shadow.cginc"

			ENDCG
		}
	}

	FallBack Off
}
