Shader "Tsukimi/NavalFX/VolumeBlast" {
    Properties {
        _FieldA ("Volume A", 3D) = "" {}
        _FieldB ("Volume B", 3D) = "" {}
        _Noise ("3D Noise", 3D) = "" {}
    }
    SubShader {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass {
            Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "NavalFXSlice.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler3D _FieldA, _FieldB, _Noise;
            float4 _UnionLo, _UnionSize;
            float4 _LoA, _InvSizeA, _LoB, _InvSizeB;
            float4 _SunLocal, _SunColor, _AmbColor, _FogParams;
            float4 _BlastStyle; // spatial art frequency, underwater, land dust, implosion
            float _Blend, _Sec, _MeterScale, _Steps, _UseDepth;

            struct vf {
                float4 pos : SV_POSITION;
                float4 sp : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 localPos : TEXCOORD2;
                float viewZ : TEXCOORD3;
            };

            vf vert(appdata_base v) {
                vf o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.sp = ComputeScreenPos(o.pos);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.localPos = v.vertex.xyz;
                o.viewZ = -mul(UNITY_MATRIX_MV, v.vertex).z;
                return o;
            }

            float3 blackbody(float h) {
                float3 c = lerp(float3(0.22, 0.025, 0.006), float3(0.93, 0.14, 0.012), smoothstep(0.22, 0.426, h));
                c = lerp(c, float3(1.16, 0.398, 0.04), smoothstep(0.36, 0.565, h));
                c = lerp(c, float3(1.36, 0.81, 0.177), smoothstep(0.50, 0.76, h));
                return lerp(c, float3(1.52, 1.29, 0.91), smoothstep(0.68, 1.0, h));
            }

            float4 sampleField(float3 pm) {
                float3 uA = (pm - _LoA.xyz) * _InvSizeA.xyz;
                float3 uB = (pm - _LoB.xyz) * _InvSizeB.xyz;
                float4 a = (all(uA > 0.0) && all(uA < 1.0)) ? tex3Dlod(_FieldA, float4(uA, 0)) : float4(0, 0, 0, 0);
                float4 b = (all(uB > 0.0) && all(uB < 1.0)) ? tex3Dlod(_FieldB, float4(uB, 0)) : float4(0, 0, 0, 0);
                return lerp(a, b, _Blend);
            }

            float4 frag(vf i) : SV_Target {
                if (i.viewZ <= _DepthSlice.x) discard;
                float3 eyeWorld = _WorldSpaceCameraPos;
                float3 rayWorld = i.worldPos - eyeWorld;
                float distWorld = length(rayWorld);
                if (distWorld < 1e-4) discard;

                float3 eye01 = mul(unity_WorldToObject, float4(eyeWorld, 1.0)).xyz;
                float3 dir01 = (i.localPos - eye01) / distWorld;
                float3 safeDir = float3(
                    abs(dir01.x) < 1e-6 ? (dir01.x < 0 ? -1e-6 : 1e-6) : dir01.x,
                    abs(dir01.y) < 1e-6 ? (dir01.y < 0 ? -1e-6 : 1e-6) : dir01.y,
                    abs(dir01.z) < 1e-6 ? (dir01.z < 0 ? -1e-6 : 1e-6) : dir01.z);
                float3 invDir = 1.0 / safeDir;
                float3 t0 = (0.0 - eye01) * invDir;
                float3 t1 = (1.0 - eye01) * invDir;
                float3 tMin = min(t0, t1);
                float3 tMax = max(t0, t1);
                float zPerDistance = max(i.viewZ, 1e-4) / distWorld;
                float tEnter = max(_ProjectionParams.y / zPerDistance, max(0.0, max(tMin.x, max(tMin.y, tMin.z))));
                float tExit = min(distWorld, min(tMax.x, min(tMax.y, tMax.z)));
                if (_DepthSlice.y > 0 && tEnter * zPerDistance >= _DepthSlice.y) discard;

                if (_UseDepth > 0.5) {
                    float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.sp));
                    float sceneEyeZ = LinearEyeDepth(rawDepth);
                    float sceneDistWorld = distWorld * (sceneEyeZ / max(i.viewZ, 1e-4));
                    tExit = min(tExit, sceneDistWorld);
                }
                if (tExit <= tEnter) discard;

                float spanWorld = tExit - tEnter;
                float invScale = 1.0 / max(_MeterScale, 1e-4);
                float spanMeters = spanWorld * invScale;
                float maxSteps = max(8.0, _Steps);
                int steps = (int)clamp(ceil(spanMeters / 0.55), 8.0, maxSteps);
                float2 cells = SliceCells(tEnter*zPerDistance, tExit*zPerDistance, steps);
                int first = (int)floor(cells.x);
                int stop = (int)ceil(cells.y);
                float stepWorld = spanWorld / (float)steps;
                float stepM = spanMeters / (float)steps;

                float jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                float t = tEnter + stepWorld * (first + jitter);
                float3 drift = float3(2.18 * _Sec, 1.72 + 5.26 * _Sec, 0.65 * _Sec);
                float eddyScale = 1.0 + 0.56 * exp(-_Sec * 3.4);
                float stateMix = saturate(0.21 + 1.3 * _Sec);
                float3 sunDir = _SunLocal.xyz;

                float3 C = 0;
                float T = 1.0;

                [loop]
                for (int s = first; s < stop; s++) {
                    if (T < 0.01) break;
                    float3 p01 = eye01 + dir01 * t;
                    float3 p = _UnionLo.xyz + p01 * _UnionSize.xyz;
                    float4 d = sampleField(p);
                    if (d.r < 0.003 && d.g < 0.04) {
                        t += stepWorld;
                        continue;
                    }

                    // 3D drifting turbulent eddies matching V10 Open solver aesthetics
                    float3 q = (p - drift) * eddyScale;
                    float3 coarse = tex3Dlod(_Noise, float4(q * (0.73 / 64.0), 0)).rgb - 0.5;
                    float3 mid = tex3Dlod(_Noise, float4((q * 2.27 + coarse * 1.9) * (1.0 / 64.0), 0)).rgb - 0.5;
                    float3 ed = coarse + 0.57 * mid;
                    float outer = 1.0 - saturate(0.68 * d.r + 0.42 * d.g);
                    d = sampleField(p + ed * _BlastStyle.x * (0.65 + 0.45 * outer));

                    if (d.r < 0.002 && d.g < 0.04) {
                        t += stepWorld;
                        continue;
                    }

                    // Real-time directional sun self-shadowing + rotation-invariant sky & crevice AO
                    float sd1 = sampleField(p + sunDir * (2.4 * _BlastStyle.x)).r;
                    float sd2 = sampleField(p + sunDir * (6.2 * _BlastStyle.x)).r;
                    float sunTrans = exp(-1.10 * (d.r * 0.7 + sd1 * 2.5 + sd2 * 4.0));
                    d.ba = saturate(d.ba / max(max(d.r,d.g), 1.0/255.0));
                    float sun = saturate(0.74 * sunTrans + 0.26 * d.b + 0.09 * ed.z) * (0.42 + 0.58 * d.a);

                    float3 litSoot = float3(0.42, 0.375, 0.33) * _SunColor.rgb;
                    float3 darkSoot = float3(0.045, 0.042, 0.043) * _AmbColor.rgb;
                    float3 soot = lerp(darkSoot, litSoot, sun) + float3(0.066, 0.081, 0.105) * d.b * _AmbColor.rgb;
                    float bake = smoothstep(0.133, 0.40, d.g);
                    soot += float3(0.28, 0.065, 0.012) * bake;

                    float hotMix = saturate(d.g * (1.09 + stateMix * (0.45 * ed.y + 0.28 * ed.z)));
                    float dens = d.r * max(0.18, 1.0 + ed.x * 0.82 + ed.y * 0.38);
                    float burn = smoothstep(0.304, 0.49, hotMix);
                    float3 col = lerp(soot, blackbody(hotMix), burn);
                    col += float3(0.77, 0.375, 0.067) * pow(saturate((hotMix - 0.34) * 1.49), 3.2);

                    if (_BlastStyle.y > .5) {
                        float3 bubble = lerp(float3(.055,.16,.20),float3(.64,.86,.91),sun);
                        col = lerp(bubble, float3(.87,.97,1.0), burn * (1.0-_BlastStyle.w));
                    } else if (_BlastStyle.z > .5) col = lerp(col,col*float3(1.12,1.04,.86),1.0-burn);
                    float ext = dens * lerp(1.28, 0.73, burn) + smoothstep(0.225, 0.63, hotMix) * 0.32;
                    float op = 1.0 - exp(-ext * stepM * CellWeight(cells, s));
                    C += T * op * col;
                    T *= (1.0 - op);
                    t += stepWorld;
                }

                float alpha = 1.0 - T;
                if (alpha < 0.002) discard;

                if (_FogParams.w > 0.0) {
                    float midDist = 0.5 * (tEnter + tExit);
                    float f = midDist * _FogParams.w;
                    float fogFactor = exp(-f * f);
                    C = lerp(_FogParams.rgb * alpha, C, saturate(fogFactor));
                }
                return float4(C, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
