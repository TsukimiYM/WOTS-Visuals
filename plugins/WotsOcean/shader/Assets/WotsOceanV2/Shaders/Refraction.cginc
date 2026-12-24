#ifndef V2_REFRACTION
#define V2_REFRACTION
float4x4 GetIVPMatrix()
{
	return Ceto_Camera_IVP0;
}

float3 WorldPosFromDepth(float2 uv, float depth)
{
	#if defined(UNITY_REVERSED_Z)
		depth = 1.0 - depth;
	#endif

	float4 ndc = float4(uv.x * 2.0 - 1.0, uv.y * 2.0 - 1.0, depth * 2.0 - 1.0, 1);
	float4 worldPos = mul(GetIVPMatrix(), ndc);
	worldPos /= worldPos.w;

	return worldPos.xyz;
}

float SampleDepthBuffer(float2 screenUV)
{
	float depth = tex2D(Ceto_DepthBuffer, screenUV).x;
	return Linear01Depth(depth);
}

float4 SampleOceanDepthTexture(float2 uv)
{
	#if UNITY_VERSION >= 540 && defined(CETO_STERO_CAMERA)
		if (unity_StereoEyeIndex > 0)
			return tex2D(Ceto_OceanDepth1, uv);
		else
			return tex2D(Ceto_OceanDepth0, uv);
	#else
		return tex2D(Ceto_OceanDepth0, uv);
	#endif
}

float4 SampleOceanDepth(float2 screenUV)
{
	float4 oceanDepth = SampleOceanDepthTexture(screenUV);
	float ld = oceanDepth.y;

	oceanDepth.x *= Ceto_MaxDepthDist;
	oceanDepth.y = ld * _ProjectionParams.z / Ceto_MaxDepthDist;
	oceanDepth.z = ld;
	oceanDepth.w = 0;

	return oceanDepth;
}

float2 OceanDepth(float2 screenUV, float3 worldPos, float depth, out float3 bottom)
{
	float2 surfaceDepth;
	bottom = 0;
	surfaceDepth.x = (worldPos.y - Ceto_OceanLevel) * -1.0;
	surfaceDepth.y = depth * _ProjectionParams.z / Ceto_MaxDepthDist;

	#ifdef CETO_USE_OCEAN_DEPTHS_BUFFER
		float2 oceanDepth = SampleOceanDepth(screenUV).xy;
	#else
		float raw = tex2D(Ceto_DepthBuffer, screenUV).x;
        bottom = WorldPosFromDepth(screenUV, raw);
        float2 oceanDepth = float2(Ceto_OceanLevel-bottom.y,
            Linear01Depth(raw)*_ProjectionParams.z / Ceto_MaxDepthDist);
	#endif

	oceanDepth.x = max(0.0, oceanDepth.x - surfaceDepth.x) / Ceto_MaxDepthDist;
	oceanDepth.y = max(0.0, oceanDepth.y - surfaceDepth.y);

	return oceanDepth;
}

float4 DisortScreenUV(half3 normal, float4 screenUV, float surfaceDepth, float dist, half3 view)
{
	float distortionFade = 1.0 - clamp(dist * 0.01, 0.0001, 1.0);
	float3 distortion = normal * Ceto_RefractionDistortion * distortionFade * distortionFade;

	distortion.z *= dot(view, normal);
	float4 distortedUV = saturate(screenUV + distortion.xzxz);

	#ifdef CETO_USE_OCEAN_DEPTHS_BUFFER
		float depth = SampleOceanDepth(distortedUV.xy).z;
	#else
		float depth = SampleDepthBuffer(distortedUV.xy);
	#endif

	// Nonpositive depth differences already give zero distortion below.

	float distortionMultiplier = saturate((depth - surfaceDepth) * _ProjectionParams.z * 0.25);
	distortedUV = lerp(screenUV, distortedUV, distortionMultiplier);

	return distortedUV;
}

fixed3 AboveRefractionColor(float2 grabUV, float3 surfacePos, float depth, fixed3 caustics)
{
	fixed3 grab = tex2D(Ceto_RefractionGrab, grabUV).rgb * Ceto_AboveRefractionIntensity;
	grab += caustics;

	fixed3 col = grab * Ceto_AbsTint * exp(-Ceto_AbsCof.rgb * depth * Ceto_MaxDepthDist * Ceto_AbsCof.a);
	return col;
}

fixed3 AddAboveInscatter(fixed3 col, float depth)
{
	half3 inscatterScale;
	inscatterScale.x = saturate(depth * Ceto_AboveInscatterScale);
	inscatterScale.y = saturate(1.0 - exp(-depth * Ceto_AboveInscatterScale));
	inscatterScale.z = saturate(1.0 - exp(-depth * depth * Ceto_AboveInscatterScale));

	half a = dot(inscatterScale, Ceto_AboveInscatterMode);
	return lerp(col, Ceto_AboveInscatterColor.rgb, a * Ceto_AboveInscatterColor.a);
}

float EdgeFade(float2 screenUV, float3 view, float3 surfacePos, float3 worldDepthPos)
{
	float edgeFade = 1.0;

	#ifdef CETO_UNDERWATER_ON
	#ifndef CETO_DISABLE_EDGE_FADE
		#ifdef CETO_USE_OCEAN_DEPTHS_BUFFER
			float surfaceDepth = (surfacePos.y - Ceto_OceanLevel) * -1.0;
			float oceanDepth = SampleOceanDepthTexture(screenUV).x * Ceto_MaxDepthDist;
			float dist = oceanDepth - surfaceDepth;
		#else
			float dist = surfacePos.y - worldDepthPos.y;
		#endif

		dist = max(0.0, dist);
		edgeFade = 1.0 - saturate(exp(-dist * Ceto_EdgeFade) * 2.0);

		float viewMaskStr = 10.0;
		float viewMask = saturate(dot(view, fixed3(0, 1, 0)) * viewMaskStr);
		edgeFade = lerp(1.0, edgeFade, viewMask);
	#endif
	#endif

	return edgeFade;
}

fixed3 CausticsFromAbove(float2 disortionUV, half3 unmaskedNorm, float3 surfacePos, float3 distortedWorldDepthPos, float dist)
{
	fixed3 col = fixed3(0, 0, 0);

	#ifdef CETO_UNDERWATER_ON
	#ifndef CETO_USE_OCEAN_DEPTHS_BUFFER
	#ifndef CETO_DISABLE_CAUSTICS
		float2 uv = distortedWorldDepthPos.xz * Ceto_CausticTextureScale.xy + unmaskedNorm.xz * Ceto_CausticDistortion.x;

		float depthFadeScale = Ceto_CausticTextureScale.w * Ceto_CausticTextureScale.w;
		float depthFade = exp(-max(0.0, surfacePos.y - distortedWorldDepthPos.y) * depthFadeScale);

		fixed3 caustic = tex2D(Ceto_CausticTexture, uv);
		float nf = tex2D(Ceto_NormalFade, disortionUV).x;
		float distFade = 1.0 - saturate(dist * 0.001);

		col = caustic * Ceto_CausticTint * nf * distFade * depthFade;
	#endif
	#endif
	#endif

	return col;
}

#endif
