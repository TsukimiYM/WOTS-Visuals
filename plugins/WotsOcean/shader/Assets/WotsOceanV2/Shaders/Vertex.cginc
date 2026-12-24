#ifndef WOTS_OCEAN_SURFACESHADER_BODY_INCLUDED
#define WOTS_OCEAN_SURFACESHADER_BODY_INCLUDED

struct appdata_ceto
{
	float4 vertex : POSITION;
	float4 tangent : TANGENT;
	float3 normal : NORMAL;
	float2 texcoord : TEXCOORD0;
};

struct Input
{
	float4 wPos;
	float4 screenUV;
	float4 grabUV;
	float4 texUV;
    float4 rangeFade;
    float2 strain;
	
};

// Fog coefficients operate on scene units. Low-frequency factors are
// interpolated on the projected grid, not recomputed for every fragment.
float3 OceanAir(float3 position, float4 clipPos)
{
    #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
        float3 ray = position-_WorldSpaceCameraPos;
        float d = max(.001,length(ray));
        float horizontal = length(ray.xz);
        float altitude = max(0.0,_WorldSpaceCameraPos.y-Ceto_OceanLevel);
        float clear = smoothstep(20,260,altitude);
        // Match the Unity 5.6 opaque geometry fog coordinate, including reversed Z.
        float path = lerp(d*lerp(1.0,clamp(Wots_Air,.45,1.0),clear),
                          UNITY_Z_0_FAR_FROM_CLIPSPACE(clipPos.z), Wots_SharedFog);
        UNITY_CALC_FOG_FACTOR_RAW(path);
        float fog = saturate(1.0-unityFogFactor);
        float angle = 1.0-smoothstep(.10,.36,altitude/d);
        float farBand = angle*smoothstep(420.0,2090.0,horizontal);
        float3 sun = Wots_SkySun.xyz;
        float az = dot(ray.xz,sun.xz)/max(.001,horizontal*length(sun.xz));
        float facing = smoothstep(-.14,.96,az);
        float dusk = saturate(Wots_SkySun.w)*(1.0-smoothstep(.45,.62,sun.y));
        // Grazing, sunward reflection starts before dense haze. It never tints fog.
        float grazing = 1.0-smoothstep(.14,.56,altitude/d);
        float warm = dusk*facing*facing*grazing*smoothstep(55,480,horizontal);
        // Avoid a solid slab even when exp2 underflows. Recover only a small
        // amount of local contrast at high altitude, down to zero at the rim.
        fog *= 1.0-.22*clear*(1.0-farBand)*(1.0-Wots_SharedFog);
        float rim = smoothstep(.84-.075*Wots_Light.z,.996-.012*Wots_Light.z,clipPos.w*_ProjectionParams.w)*lerp(angle,1.0,Wots_SharedFog);
        // At twilight the native scene fog can be much bluer than
        // the horizon in the grab. Blend to that background only at the rim.
        float duskAir=dusk*(1-Wots_SharedFog)*angle*smoothstep(265,1470,horizontal);
        // Avoid strong blue bands under a warm sky even if cloud cover
        // reduces the directional sun lobe. Preserve opaque foreground fog.
        float blend=angle*smoothstep(380,1850,horizontal)*smoothstep(.24,.97,fog);
        float haze=lerp(.21,.96,Wots_SeaAir.w)*Wots_SeaAir.x;
        rim=max(rim,max(duskAir*smoothstep(.12,.95,fog)*.85,blend*haze));
        return float3(fog,warm,rim);
    #else
        return 0.0;
    #endif
}

// Along-wind stretch of each long FFT grid. Estimate it on the
// undisplaced sheet, before interpolation. Sample the same phase as Ceto.
float BandStrain(sampler2D map, float2 p, float invPeriod, float lambda)
{
    float stepUV=.72/max(16.,Ceto_MapSize);
    float2 d=Wots_WindTime.xy*stepUV;
    float2 a=tex2Dlod(map,float4(p*invPeriod-d,0,0)).xz;
    float2 b=tex2Dlod(map,float4(p*invPeriod+d,0,0)).xz;
    float scale=Ceto_GridScale.y*lambda*invPeriod/(2*stepUV);
    return clamp(dot(a-b,Wots_WindTime.xy)*scale,-.54,.63);
}

void OceanVert(inout appdata_ceto v, out Input OUT)
{
	UNITY_INITIALIZE_OUTPUT(Input, OUT);

	float4 uv = float4(v.vertex.xy, v.texcoord.xy);

	float4 oceanPos;
	float3 displacement;
	OceanPositionAndDisplacement(uv, oceanPos, displacement);

    v.vertex.xyz = oceanPos.xyz + displacement;
    #ifndef CETO_DISABLE_SPECTRUM_DISPLACEMENT
    float2 rest=oceanPos.xz+Ceto_PosOffset.xz;
    OUT.strain=float2(BandStrain(Ceto_DisplacementMap0,rest,Wots_InvGrid.x,Ceto_Choppyness.x),
                      BandStrain(Ceto_DisplacementMap1,rest,Wots_InvGrid.y,Ceto_Choppyness.y));
    #endif
    // Only the rendered topside moves. The native displacement and CPU queries
    // are never changed. Positions already include native horizontal displacement.
    UNITY_BRANCH if(Wots_WakeControl.x>.5) {
        float2 st=WorldPosToProjectorSpace(v.vertex.xyz).xy;
        float2 px,py; OceanDerivatives(uv,oceanPos,px,py);
        // Wider triangles cannot resolve the silhouette and must remain planar.
        float cell=max(length(px+py),length(px-py));
        float gate=(1-smoothstep(.14,.42,cell))*
                   (1-smoothstep(24.,60.,length(v.vertex.xyz-_WorldSpaceCameraPos)));
        UNITY_BRANCH if(gate>0 && all(st>0) && all(st<1)) {
            float2 edge=.5*abs(Wots_WakeMap_TexelSize.xy);
            st=clamp(st,edge,1-edge);
            #if defined(SHADER_API_D3D11)
                float r=Wots_WakeMap.SampleLevel(samplerWots_WakeMap,st,0).b;
            #else
                float r=tex2Dlod(Wots_WakeMap,float4(st,0,0)).b;
            #endif
            v.vertex.y+=.012*(1-exp2(-1.6*max(r,0)))*gate; // absolute ceiling 12 cm
        }
    }
    // Pure-visual capped muzzle-blast shallow depression/rebound (<= 42 cm, hull-masked).
    UNITY_BRANCH if (Wots_BlastCount > 0.5 && Wots_BlastParams.x > 0.5) {
        float2 pxB, pyB; OceanDerivatives(uv, oceanPos, pxB, pyB);
        float cellB = max(length(pxB + pyB), length(pxB - pyB));
        float gateB = (1.0 - smoothstep(0.35, 1.45, cellB)) *
                      (1.0 - smoothstep(45.0, 140.0, length(v.vertex.xyz - _WorldSpaceCameraPos)));
        UNITY_BRANCH if (gateB > 0.001) {
            float stormB = smoothstep(0.40, 0.94, Wots_Sea);
            v.vertex.y += EvaluateBlastDisplacement(v.vertex.xz + Ceto_PosOffset.xz, stormB) * gateB;
        }
    }
    // Pure-visual capped ordnance water-impact crater/dome & concentric gravity wave rings (<= 65 cm).
    UNITY_BRANCH if (Wots_ImpactCount > 0.5 && Wots_BlastParams.z > 0.5) {
        float2 pxI, pyI; OceanDerivatives(uv, oceanPos, pxI, pyI);
        float cellI = max(length(pxI + pyI), length(pxI - pyI));
        float gateI = (1.0 - smoothstep(0.35, 1.65, cellI)) *
                      (1.0 - smoothstep(65.0, 220.0, length(v.vertex.xyz - _WorldSpaceCameraPos)));
        UNITY_BRANCH if (gateI > 0.001) {
            float stormI = smoothstep(0.40, 0.94, Wots_Sea);
            v.vertex.y += EvaluateImpactDisplacement(v.vertex.xz + Ceto_PosOffset.xz, stormI) * gateI;
        }
    }

	v.tangent = float4(1, 0, 0, 1);

	#ifdef CETO_OCEAN_TOPSIDE
		v.normal = float3(0, 1, 0);
	#else
		v.normal = float3(0, -1, 0);
	#endif

	OUT.wPos = float4(v.vertex.xyz, COMPUTE_DEPTH_01);
	OUT.texUV.xy = oceanPos.xz;

	float4 screenPos = UnityObjectToClipPos(v.vertex);

	float4 screenUV = ComputeScreenPos(screenPos);
	screenUV = UNITY_PROJ_COORD(screenUV);

	float4 grabUV = ComputeGrabScreenPos(screenPos);
	grabUV = UNITY_PROJ_COORD(grabUV);

	OUT.screenUV = screenUV;
    // Preserve the v2.0.3 projected-grid range weights.
    float m = 10.0*length(v.vertex.xyz-_WorldSpaceCameraPos);
    OUT.rangeFade = smoothstep(float4(60,45,60,60),float4(490,420,330,1500),m);
    // Use the rendering camera's vertical projection. No screen-Y or zoom step.
    // A narrow airborne grazing view can magnify a discontinuity inside the
    // reflection RT, so fade the entire projected sample, including its edges.
    float h = max(0.0,_WorldSpaceCameraPos.y-Ceto_OceanLevel);
    float zoom = smoothstep(2.6,6.3,abs(UNITY_MATRIX_P._m11));
    float guard = zoom * smoothstep(7,38,h);
    // Vertical projected pixel footprint in HUD metres. Leave the accepted
    // grazing guard, normal zoom detail and low viewpoints intact.
    float pixel = 2.0*m/max(1.0,_ScreenParams.y*abs(UNITY_MATRIX_P._m11));
    float aerial = Wots_Front.w*smoothstep(.23,.66,10.0*h/max(m,.001))*smoothstep(.22,1.85,pixel);
    OUT.rangeFade.w = lerp(.20*OUT.rangeFade.w+.23*aerial,1.0,guard);
    OUT.rangeFade.z = lerp(OUT.rangeFade.z,smoothstep(350,1000,m),Wots_WaveMix.w);
    OUT.screenUV.z = Wots_Roughness*Wots_Roughness+.005*smoothstep(120,3600,m)+.014*aerial;
	OUT.grabUV.xy = grabUV.xy;
	float3 air = OceanAir(v.vertex.xyz,screenPos);
	OUT.texUV.zw = air.xy;
	OUT.grabUV.z = air.z;
    OUT.grabUV.w = Wots_Sun*smoothstep(0,.075,_WorldSpaceLightPos0.y)*(1.0-.37*aerial);
	
}

#endif
