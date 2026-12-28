Shader "Studio/Cache1_3c/VolumeBlast" {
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
            float4 _UnionLo, _UnionSize, _ArtRegister;
            float4 _LoA, _InvSizeA, _LoB, _InvSizeB;
            float4 _SunLocal, _SunColor, _AmbColor, _FogParams;
            float4 _BlastStyle; // spatial art frequency, underwater, land dust, implosion
            // V13g2 optional muzzle handoff uniform (defaults to 0, preserving 100% non-muzzle explosion parity):
            // x = isMuzzle (1 for WoWS V13g2 muzzle), y = fullSmokeHandoffSec, z = axialAdvectSpeed, w = reserved
            float4 _MuzzleV13;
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

            // WoWS 0.10.2 crimson-vermilion-amber blackbody for 3D muzzle smoke internal fire fissures!
            float3 muzzleBlackbody(float h) {
                float3 c = lerp(float3(0.26, 0.020, 0.003), float3(1.08, 0.20, 0.014), smoothstep(0.14, 0.38, h));
                c = lerp(c, float3(1.36, 0.56, 0.075), smoothstep(0.36, 0.64, h));
                c = lerp(c, float3(1.82, 1.56, 1.18), smoothstep(0.62, 0.92, h));
                return c;
            }

            float4 sampleField(float3 pm) {
                // Match the advancing brow between sparse legacy keys. The trailing
                // root keeps its local coordinates. At each key the warp vanishes.
                float farA=_LoA.z+1./_InvSizeA.z,farB=_LoB.z+1./_InvSizeB.z;
                float front=lerp(farA,farB,_Blend);
                float advance=(farB-farA)*smoothstep(.035,.81,pm.z/max(.1,front))*
                    (1.-smoothstep(.29,.58,_Sec))*saturate(_MuzzleV13.x);
                float3 za=float3(0,0,advance*_Blend),zb=float3(0,0,advance*(1.-_Blend));
                float3 uA = (pm - za - _LoA.xyz) * _InvSizeA.xyz;
                float3 uB = (pm + zb - _LoB.xyz) * _InvSizeB.xyz;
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
                float3 artInv=_ArtRegister.x>0 ? _ArtRegister.xyz : float3(1,1,1);
                float spanMeters = spanWorld*length(dir01*_UnionSize.xyz*artInv);
                float phaseAge=_Sec/max(.10,_MuzzleV13.y);
                float hand=_MuzzleV13.x>.5 ? 1.-smoothstep(1.55,2.48,phaseAge) : 0.;
                float maxSteps = max(8.0, _Steps)*(1+hand);
                int steps = (int)clamp(ceil(spanMeters / (0.55-.27*hand)), 8.0, maxSteps);
                float2 cells = SliceCells(tEnter*zPerDistance, tExit*zPerDistance, steps);
                int first = (int)floor(cells.x);
                int stop = (int)ceil(cells.y);
                float stepWorld = spanWorld / (float)steps;
                float stepM = spanMeters / (float)steps;

                float jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                float t = tEnter + stepWorld * (first + lerp(jitter,.5,hand*.93));

                bool isMuz = _MuzzleV13.x > 0.5;
                float axialSurge = isMuz ? (_MuzzleV13.z * (1.0 - exp(-_Sec * 3.8))) : 0.0;
                float3 drift = float3(2.18 * _Sec, 1.72 + 5.26 * _Sec, 0.65 * _Sec + axialSurge);
                float eddyScale = 1.0 + 0.56 * exp(-_Sec * 3.4);
                float stateMix = saturate(0.21 + 1.3 * _Sec);
                float3 sunDir = _SunLocal.xyz;

                // V13g2 early volumetric smoke co-presence:
                // Enters smoothly from 0.055s -> handoffT (0.14..0.24s) with rich cumulus body
                // so smoke-to-flame ratio matches WoWS Alabama/Official 0.10.2 and bridges into C5 without any size jump!
                float handoffT = max(0.10, _MuzzleV13.y);
                float muzSmokeRamp = isMuz ? smoothstep(0.055, handoffT, _Sec) * (1.0 + 0.24 * (1.0 - smoothstep(0.22, 0.88, _Sec))) : 1.0;
                float muzGlowRamp  = isMuz ? smoothstep(0.075, handoffT * 0.90, _Sec) : 1.0;
                // Rich warm-umber/charcoal cordite contrast during 0.08..0.58s -> crisp sunlit C5 gunsmoke after 0.68s!
                float corditePhase = isMuz ? (1.0 - smoothstep(0.26, 0.72, _Sec)) : 0.0;

                // Cache1. Vary the visible hot fraction only during the existing handoff.
                float phase = _Sec / handoffT;
                float reveal = handoffT > 0.22 ? 1.0 : 0.72 * smoothstep(0.80,1.24,phase);
                float release = isMuz ? reveal * smoothstep(0.40, 0.90, phase) * (1.0 - smoothstep(1.44, 2.10, phase)) : 0.0;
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

                    float3 origP=(p-float3(0,0,_ArtRegister.w))*artInv;
                    float3 q = (origP - drift) * eddyScale;
                    if (isMuz) q.z *= lerp(0.62, 1.0, saturate(_Sec * 1.6));
                    float3 coarse = tex3Dlod(_Noise, float4(q * (0.73 / 64.0), 0)).rgb - 0.5;
                    float3 mid = tex3Dlod(_Noise, float4((q * 2.27 + coarse * 1.9) * (1.0 / 64.0), 0)).rgb - 0.5;
                    float3 ed = coarse + 0.57 * mid;
                    if (isMuz) {
                        float early = exp(-_Sec * 3.8);
                        ed.xy *= (1.0 - 0.36 * early);
                        ed.z  *= (1.0 + 0.48 * early);
                    }
                    float outer = 1.0 - saturate(0.68 * d.r + 0.42 * d.g);
                    // Amplify 3D turbulent eddy sculpting during 0..0.7s on muzzle volumes so early 44^3 cloud has crisp cauliflower folds!
                    float muzTurbGain = isMuz ? (1.0 + 0.48 * exp(-_Sec * 2.2)) : 1.0;
                    d = sampleField(p + ed / artInv * (_BlastStyle.x * muzTurbGain) * (0.65 + 0.52 * outer));

                    if (d.r < 0.002 && d.g < 0.04) {
                        t += stepWorld;
                        continue;
                    }

                    float sd1 = sampleField(p + sunDir * (2.4 * _BlastStyle.x)).r;
                    float sd2 = sampleField(p + sunDir * (6.2 * _BlastStyle.x)).r;
                    float sunTrans = exp(-1.10 * (d.r * 0.7 + sd1 * 2.5 + sd2 * 4.0));
                    d.ba = saturate(d.ba / max(max(d.r,d.g), 1.0/255.0));
                    float sun = saturate(0.74 * sunTrans + 0.26 * d.b + 0.09 * ed.z) * (0.42 + 0.58 * d.a);

                    // Preserve strong sunlit cumulus top-dome relief while deepening shadowed crevices during corditePhase!
                    float3 litSoot = float3(0.42, 0.375, 0.33) * lerp(1.0, 0.84, corditePhase) * _SunColor.rgb;
                    float3 darkSoot = float3(0.045, 0.042, 0.043) * lerp(1.0, 0.62, corditePhase) * _AmbColor.rgb;
                    float3 soot = lerp(darkSoot, litSoot, sun) + float3(0.066, 0.081, 0.105) * d.b * _AmbColor.rgb;

                    // Deep crimson-red subsurface ember glow strictly inside dense smoke folds (+150..+520ms, zero outer rind!)
                    // The legacy smoke heat channel draws its own straight, glowing
                    // throat after the fast jet dies. Quench it behind an uneven
                    // moving boundary. No retiming, offset or scaling of the smoke grid.
                    float mz=handoffT>.22 ? 48.5 : (handoffT>.175 ? 29.5 : 16.2);
                    float along=origP.z/mz;
                    float wake=along+.042*ed.x+.039*ed.z+.023*ed.y;
                    float rear=1-smoothstep(.115,.49,wake);
                    float cold=1-smoothstep(.23,.58,wake-.17*smoothstep(.58,1.8,phase));
                    float roots=hand*smoothstep(.19,.69,phase);
                    d.g*=1-roots*(.95*cold+.046);
                    // Attenuate the late hot band before it shows through the closing ash.
                    float quench=smoothstep(.98,1.82,phase)*saturate(_MuzzleV13.x);
                    d.g*=1-quench*(.32+.12*saturate(.48+ed.y-.4*ed.z));
                    float innerMask = isMuz ? smoothstep(0.14, 0.42, d.r) : 1.0;
                    float bake = smoothstep(isMuz ? 0.14 : 0.133, isMuz ? 0.42 : 0.40, d.g) * muzGlowRamp * innerMask;
                    soot += (isMuz ? float3(0.46, 0.090, 0.012) : float3(0.28, 0.065, 0.012)) * bake;

                    float hotMix = saturate(d.g * (1.09 + stateMix * (0.45 * ed.y + 0.28 * ed.z)));
                    if (isMuz) {
                        // Reveal more of the original hot pockets before the outer soot closes over them.
                        float exposed = smoothstep(0.025, 0.31, d.g) * release;
                        hotMix *= lerp(smoothstep(0.10, 0.36, d.r), smoothstep(0.094, 0.320, d.r), exposed);
                        hotMix = saturate(hotMix + exposed * 0.32 * hotMix * (1.0-hotMix));
                    }
                    float dens = d.r * max(0.20, 1.0 + ed.x * 0.88 + ed.y * 0.42) * muzSmokeRamp;
                    dens *= 1.0 - release * 0.64;
                    // Open gaps in the tail as the head pushes out; keep the rolling crown.
                    float split=smoothstep(.05,.38,abs(coarse.y+.67*coarse.x+.45*coarse.z));
                    float thinning=lerp(.50,.78,split);
                    float taper=1.-smoothstep(2.8,4.5,phase);
                    float thinTail=1.-smoothstep(.21,.43,wake);
                    float soften=smoothstep(.19,.71,phase)*taper;
                    float thinned=lerp(.66,.877,split);
                    float trailCut=lerp(.964,thinned,smoothstep(.012,.215,wake));
                    float leftover=soften*thinTail*trailCut;
                    dens*=1-max(roots*rear*thinning,leftover);
                    dens*=1-hand*(.18+.23*split)*(1-smoothstep(.13,.43,d.r));
                    dens*=1-.067*hand*(1-smoothstep(.78,1.55,phase));
                    float burn = smoothstep(isMuz ? 0.20 : 0.304, isMuz ? 0.44 : 0.49, hotMix);
                    float3 bb = isMuz ? muzzleBlackbody(hotMix) : blackbody(hotMix);
                    float3 col = lerp(soot, bb * muzGlowRamp, burn);
                    col += (isMuz ? float3(0.92, 0.42, 0.09) : float3(0.77, 0.375, 0.067))
                         * pow(saturate((hotMix - 0.30) * 1.52), 2.6) * muzGlowRamp;

                    if (_BlastStyle.y > .5) {
                        float3 bubble = lerp(float3(.055,.16,.20),float3(.64,.86,.91),sun);
                        col = lerp(bubble, float3(.87,.97,1.0), burn * (1.0-_BlastStyle.w));
                    } else if (_BlastStyle.z > .5) col = lerp(col,col*float3(1.12,1.04,.86),1.0-burn);
                    float ext = dens * lerp(1.32, isMuz ? 0.56 : 0.73, burn)
                              + smoothstep(0.20, 0.60, hotMix) * (isMuz ? (0.28 * muzGlowRamp) : 0.32);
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
