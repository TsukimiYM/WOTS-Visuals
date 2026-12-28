Shader "WOTS/BlastMist"
{
    Properties
    {
        [NoScaleOffset] Wots_WakeCurl ("Turbulence curl", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "BLASTMIST"
            CGPROGRAM
            #pragma vertex MistVert
            #pragma fragment MistFrag
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D Wots_WakeCurl;
            float3 Ceto_PosOffset;
            float Ceto_OceanLevel;

            // Shared gun-blast globals for real-time muzzle-flash illumination on mist.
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

            // Physically-matched lighting globals pushed by OceanPlugin.
            // SunDir.w = dusk weight; SunColor.w = night weight; AmbColor.w = atlantic tint.
            float4 Wots_MistSunDir;
            float4 Wots_MistSunColor;
            float4 Wots_MistAmbColor;
            float4 Wots_MistHorizon;

            struct App
            {
                float4 vertex : POSITION;
                float4 uv0    : TEXCOORD0; // xy = quad UV, z = normalized age [0..1], w = seed
                float4 color  : COLOR;     // r = peak alpha, g = height fade scale, b = scroll, a = unused
            };

            struct Vary
            {
                float4 pos      : SV_POSITION;
                float4 uv       : TEXCOORD0; // xy = quad UV, z = age, w = seed
                float3 wPos     : TEXCOORD1;
                float4 meta     : TEXCOORD2; // r = peak alpha, g = scroll, b = fogCoord
                UNITY_FOG_COORDS(3)
            };

            Vary MistVert(App v)
            {
                Vary o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv0;
                o.meta = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 MistFrag(Vary i) : SV_Target
            {
                float2 q = i.uv.xy * 2.0 - 1.0;
                float r2 = dot(q, q);
                if (r2 >= 1.0) discard;

                float age = saturate(i.uv.z);
                float seed = i.uv.w;
                float scroll = i.meta.g;

                // Dual-octave wind-sheared turbulent curl sampling breaks any billboard silhouette into wisps.
                float2 p0 = float2(i.uv.x * 0.85, i.uv.y * 1.55) + float2(seed * 3.1 + scroll * 0.28, seed * 1.7 - scroll * 0.08);
                float2 p1 = float2(i.uv.y * 1.95 - i.uv.x * 0.55, i.uv.x * 1.25 + i.uv.y * 0.85)
                          + float2(-seed * 2.3 + scroll * 0.42, seed * 4.7);
                float4 c0 = tex2D(Wots_WakeCurl, p0);
                float4 c1 = tex2D(Wots_WakeCurl, p1 + 0.09 * (c0.rg - 0.5));
                float wispField = saturate(0.50 * c0.b + 0.50 * c1.a + 0.18 * (c0.r - 0.5));

                // Soft Gaussian radial mask + progressive wispy erosion over particle lifetime.
                float radial = exp(-r2 * 3.15) * (1.0 - smoothstep(0.62, 1.0, r2));
                float erodeLo = lerp(0.28, 0.66, age);
                float erodeHi = lerp(0.78, 0.96, age);
                float wisps = smoothstep(erodeLo, erodeHi, wispField * (0.70 + 0.44 * radial));
                float lifeEnv = smoothstep(0.0, 0.06, age) * pow(1.0 - age, 1.65);

                // Soft fade right at the water plane so quads never show hard intersection lines.
                float hAbove = i.wPos.y - Ceto_OceanLevel;
                float waterSoft = smoothstep(-0.04, 0.10, hAbove);

                float baseAlpha = saturate(radial * wisps * lifeEnv * waterSoft * i.meta.r);
                if (baseAlpha < 0.0025) discard;

                // Physical lighting in linear space (strictly dark & non-fluorescent at night!).
                float3 V = normalize(_WorldSpaceCameraPos - i.wPos);
                float3 L = normalize(Wots_MistSunDir.xyz + float3(0.0, 1e-4, 0.0));
                float dusk = saturate(Wots_MistSunDir.w);
                float night = saturate(Wots_MistSunColor.w);
                float atl = saturate(Wots_MistAmbColor.w);

                // Henyey-Greenstein forward scattering: sunlit spray catches crisp backlit translucency.
                float cosT = dot(-V, L);
                const float g = 0.52;
                float hgDenom = max(0.08, 1.0 + g * g - 2.0 * g * cosT);
                float hg = (1.0 - g * g) / (4.0 * 3.14159265 * hgDenom * sqrt(hgDenom));
                float scatter = lerp(0.30, 1.12, saturate(hg * 0.70));

                float3 sunLin = max(0.0, Wots_MistSunColor.rgb);
                float3 ambLin = max(0.0, Wots_MistAmbColor.rgb);
                float topShade = 0.78 + 0.28 * saturate(i.uv.y);
                // Night non-flash damping: prevents pale blue/white night puffs after flash extinguishes.
                float nightDim = lerp(1.0, 0.22, night);
                float3 irr = (ambLin * 0.56 + sunLin * (0.24 + 0.76 * scatter) * topShade) * nightDim;
                irr += Wots_MistHorizon.rgb * dusk * 0.14 * saturate(0.5 + 0.5 * cosT);

                // Transient warm muzzle-flash illumination from active blast slots (pure amber-orange, zero lavender).
                float3 flashIrr = 0.0;
                int count = (int)(Wots_BlastCount + 0.5);
                if (count > 0)
                {
                    float2 seaPos = i.wPos.xz + Ceto_PosOffset.xz;
                    float visGain = lerp(0.55, 1.75, night);
                    UNITY_LOOP
                    for (int k = 0; k < count; k++)
                    {
                        if (k >= count) break;
                        float flashInt = Wots_BlastFlash[k].x;
                        if (flashInt <= 0.0005) continue;
                        float2 origin = Wots_BlastPos[k].xy;
                        float2 dir = Wots_BlastDir[k].xy;
                        float rFan = max(0.5, Wots_BlastDir[k].w);
                        float maxR = 2.4 * rFan + 5.0;
                        float2 fXZ = origin + dir * (0.24 * rFan);
                        float fY = Ceto_OceanLevel + max(0.24, Wots_BlastPos[k].z);
                        float3 toF = float3(fXZ.x - seaPos.x, fY - i.wPos.y, fXZ.y - seaPos.y);
                        float d2 = dot(toF, toF);
                        if (d2 >= maxR * maxR) continue;
                        float rSoft = max(0.55, 0.38 * rFan);
                        float rf = saturate(1.0 - d2 / (maxR * maxR));
                        rf *= rf;
                        float att = flashInt * visGain * rf / (1.0 + d2 / (rSoft * rSoft * 2.0));
                        float temp = saturate(Wots_BlastFlash[k].y);
                        float3 fCol = lerp(float3(0.86, 0.14, 0.01), float3(1.00, 0.40, 0.05), temp);
                        flashIrr += fCol * att * 1.15;
                    }
                }
                float flashBoost = saturate(dot(flashIrr, float3(0.3, 0.6, 0.1)) * 1.8);
                // When muzzle flash illuminates night mist, let pure warm firelight dominate over cool night ambient.
                irr = irr * (1.0 - 0.90 * night * flashBoost) + flashIrr;

                float alpha = baseAlpha * lerp(1.0, lerp(0.45, 1.0, flashBoost), night);
                if (alpha < 0.0025) discard;

                // Mist albedo: cool neutral white-grey matching sea spindrift (slightly cooler in Atlantic).
                float3 mistAlbedo = lerp(float3(0.84, 0.88, 0.90), float3(0.76, 0.81, 0.84), atl);
                float3 col = sqrt(max(0.0, mistAlbedo * mistAlbedo * irr));

                fixed4 outCol = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
    FallBack Off
}
