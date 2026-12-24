#ifndef WOTS_OCEAN_DISPLACEMENT_INCLUDED
#define WOTS_OCEAN_DISPLACEMENT_INCLUDED

/*
* Find the world position on the projection plane by interpolating the frustum's
* projected corner points. Bit-identical to Ceto v1.1.3 for strict physics parity.
*/
float4 OceanPos(float4 uv)
{
	uv.xy = saturate(uv.xy);

	float4 p = lerp(lerp(Ceto_Interpolation[0], Ceto_Interpolation[1], uv.x), lerp(Ceto_Interpolation[3], Ceto_Interpolation[2], uv.x), uv.y);
	p = p / p.w;

	float4 c = lerp(lerp(Ceto_Interpolation[0], Ceto_Interpolation[1], 0.5), lerp(Ceto_Interpolation[3], Ceto_Interpolation[2], 0.5), 0.5);
	c = c / c.w;

	float3 worldDir = normalize(p.xyz - c.xyz);
	worldDir = clamp(worldDir, -1, 1);

	float mask = saturate(uv.z + uv.w);
	p.xz += worldDir.xz * mask * Ceto_GridEdgeBorder;

	return p;
}

float4 OceanPosNoBorder(float4 uv)
{
	uv.xy = saturate(uv.xy);

	float4 p = lerp(lerp(Ceto_Interpolation[0], Ceto_Interpolation[1], uv.x), lerp(Ceto_Interpolation[3], Ceto_Interpolation[2], uv.x), uv.y);
	p = p / p.w;

	return p;
}

void OceanDerivatives(float4 uv, float4 oceanPos, out float2 dux, out float2 duy)
{
	float4 uv0 = uv;
	float4 uv1 = uv;

	uv0.xy += float2(Ceto_ScreenGridSize.x, 0);
	uv1.xy += float2(0, Ceto_ScreenGridSize.y);

	dux = OceanPosNoBorder(uv0).xz - oceanPos.xz;
	duy = OceanPosNoBorder(uv1).xz - oceanPos.xz;
}

half3 TangentSpaceNormal(half3 worldNormal)
{
	worldNormal.z *= -1.0;
	return worldNormal.xzy;
}

half3 SlopeToWorldNormal(half2 slope)
{
	half3 norm;
	norm.xz = slope * -1.0;
	norm.y = 1.0;
	return norm;
}

void OceanClip(float4 st, float3 worldPos)
{
	clip(0.5 - saturate(tex2Dlod(Ceto_Overlay_ClipMap, st).r));
}

float4 WorldPosToProjectorSpace(float3 worldPos)
{
	float4 oceanPos = float4(worldPos, 1);
	oceanPos.y = Ceto_OceanLevel;

	float4 screenPos = mul(Ceto_ProjectorVP, oceanPos);
	float4 st = float4(screenPos.xy / screenPos.w, 0, 0);

	#ifndef UNITY_UV_STARTS_AT_TOP
		st.y = 1.0 - st.y;
	#endif

	return st;
}

float4 tex2DGrad(sampler2D tex, float2 uv, float2 dx, float2 dy)
{
	float2 px = Ceto_MapSize.x * dx;
	float2 py = Ceto_MapSize.x * dy;
	float lod = 0.5 * log2(max(dot(px, px), dot(py, py)));
	return tex2Dlod(tex, float4(uv, 0, lod));
}

/*
* Ceto displacement and horizontal chop. The visible middle band can
* recover a bounded amount of the detail lost to the grid smoothing filter.
*/
float3 SampleDisplacement(float2 uv, float2 dux, float2 duy)
{
	float3 h = float3(0, 0, 0);
	float3 d = float3(0, 0, 0);

	#ifndef CETO_DISABLE_SPECTRUM_DISPLACEMENT
		#if SHADER_TARGET > 20
			uv += Ceto_PosOffset.xz;

			float4 gridSizes = Ceto_GridSizes * Ceto_GridScale.x;
			float4 igridSizes = 1.0f / gridSizes;

			d = tex2DGrad(Ceto_DisplacementMap0, uv * igridSizes.x, dux * igridSizes.x, duy * igridSizes.x).xyz;
			// Estimate local curvature against a broader, phase-matched
            // copy of the long band. Only positive local maxima are lifted.
            float cell0=max(length(dux),length(duy))*igridSizes.x*Ceto_MapSize;
            float baseline=tex2Dlod(Ceto_DisplacementMap0,float4(uv*igridSizes.x,0,1.56)).y;
            float crown=smoothstep(.40,.98,Wots_Sea)*(1-smoothstep(1.1,2.75,cell0));
            float local=d.y-baseline;
            float rise=smoothstep(-.35,2.9,d.y)*smoothstep(.04,1.48,local);
            d.y+=.31*rise*crown;
            d.xz *= Ceto_Choppyness.x;
			h += d;

			d = tex2DGrad(Ceto_DisplacementMap1, uv * igridSizes.y, dux * igridSizes.y, duy * igridSizes.y).xyz;
			// Reduce filtering only where the grid can represent that band.
            // Keep all horizontal motion and the low frequency heave intact.
            float strength=smoothstep(.18,.95,Wots_Sea);
            float cell=max(length(dux),length(duy))*igridSizes.y*Ceto_MapSize;
            float resolved=strength*smoothstep(.88,1.65,cell)*(1-smoothstep(4.0,8.0,cell));
            float finer=tex2DGrad(Ceto_DisplacementMap1,uv*igridSizes.y,
                    dux*(igridSizes.y*.61),duy*(igridSizes.y*.61)).y;
            float shape=lerp(d.y,finer,resolved);
            float cap=smoothstep(-.035,.54,shape)*(1-smoothstep(.72,2.9,cell));
            float excess=(shape-d.y)+strength*cap*max(0,shape)*.46;
            d.y+=clamp(excess,-.17,.17);
            d.xz *= Ceto_Choppyness.y;
			h += d;

			#ifdef CETO_USE_4_SPECTRUM_GRIDS
				d = tex2DGrad(Ceto_DisplacementMap2, uv * igridSizes.z, dux * igridSizes.z, duy * igridSizes.z).xyz;
				d.xz *= Ceto_Choppyness.z;
				h += d;

                // v2.0.3 D3D11 VS uses displacement 0..2 even with four spectra.
                // Keep Map3 out when moving the program target to SM5.
			#endif
		#endif
	#endif

	return h * Ceto_GridScale.y;
}

void OceanPositionAndDisplacement(float4 uv, out float4 oceanPos, out float3 displacement)
{
	oceanPos = OceanPos(uv);
	displacement = float3(0, 0, 0);

	#if SHADER_TARGET > 20
		float2 dux, duy;
		OceanDerivatives(uv, oceanPos, dux, duy);

		displacement = SampleDisplacement(oceanPos.xz, dux * Ceto_WaveSmoothing, duy * Ceto_WaveSmoothing);
		displacement.y = clamp(displacement.y, -Ceto_MaxWaveHeight, Ceto_MaxWaveHeight);

		float2 height = float2(0, 0);
		#ifndef CETO_DISABLE_HEIGHT_OVERLAYS
			float2 st = uv.xy;
			#ifndef UNITY_UV_STARTS_AT_TOP
				st.y = 1.0 - st.y;
			#endif
			height = tex2Dlod(Ceto_Overlay_HeightMap, float4(st, 0, 0)).xy;
		#endif

		float displacementMask = 1.0 - saturate(height.y);
		displacement *= displacementMask;
		displacement.y += height.x;

		float fade = length((_WorldSpaceCameraPos - oceanPos.xyz) * float3(1, 0, 1)) * 0.80 * _ProjectionParams.w;
		fade = saturate(1.0 - fade * fade);
		displacement *= fade;
	#endif
}

#endif
