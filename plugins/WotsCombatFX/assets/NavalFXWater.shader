Shader "Tsukimi/NavalFX/WaterVolume" {
    Properties {
        _FieldA ("Spray A", 3D) = "" {}
        _FieldB ("Spray B", 3D) = "" {}
        _Noise ("Eddies", 3D) = "" {}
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
            float4 _UnionLo, _UnionSize, _SunLocal, _SunColor, _AmbColor, _FogParams;
            float _Blend, _Sec, _MeterScale, _Steps, _UseDepth;
            // x = inverse length scale, y = fine detail, z = end fade, w = cell width in UVW
            float4 _Water;

            struct vf {
                float4 pos : SV_POSITION;
                float4 sp : TEXCOORD0;
                float3 localPos : TEXCOORD1;
                float viewZ : TEXCOORD2;
            };

            vf vert(appdata_base v) {
                vf o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.sp = ComputeScreenPos(o.pos);
                o.localPos = v.vertex.xyz;
                o.viewZ = -mul(UNITY_MATRIX_MV, v.vertex).z;
                return o;
            }

            float4 frag(vf i) : SV_Target {
                if (i.viewZ <= _DepthSlice.x) discard;
                // March from box entry to the nearer of its exit and opaque scene depth.
                // Use fractional distance to the back face, also when inside the spray.
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos,1)).xyz;
                float3 dir = i.localPos - eye;
                float3 inv = rcp(lerp(dir, float3(1e-7,1e-7,1e-7), abs(dir) < 1e-7));
                float3 entry = min(-eye * inv, (1.0-eye) * inv);
                float invZ = rcp(max(i.viewZ,1e-5));
                float t0 = max(_ProjectionParams.y*invZ, max(entry.x, max(entry.y,entry.z)));
                if (_DepthSlice.y > 0 && t0 * i.viewZ >= _DepthSlice.y) discard;
                float t1 = 1;
                if (_UseDepth > .5) {
                    float raw = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.sp));
                    t1 = min(t1, LinearEyeDepth(raw) * invZ);
                }
                if (t1 <= t0) discard;
                float3 path = (t1-t0) * dir;
                float span = length(path * _UnionSize.xyz);
                float reach = max(abs(path.x),max(abs(path.y),abs(path.z)));
                // Continuous spacing. An extra fractional cell fades in at
                // the back instead of moving every sample on an LOD change.
                float steps = max(4.0, _Steps * saturate(reach));
                float2 cells = SliceCells(t0*i.viewZ, t1*i.viewZ, steps);
                int first = (int)floor(cells.x);
                int stop = (int)ceil(cells.y);
                float stepM = span / steps;
                float3 stride = path / steps;
                float jitter = frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))));
                float offset = .42 + .16*jitter;
                float3 start = eye + dir*t0;
                float3 light = _SunLocal.xyz;
                float3 shade = float3(.39,.505,.62) * _AmbColor.rgb;
                float3 shine = float3(.84,.795,.715) * _SunColor.rgb;
                float time = _Sec * sqrt(_Water.x);
                float3 drift = float3(2.5*_Sec, 12*time - 2.3*time*time, .65*_Sec);
                float3 sum = 0;
                float trans = 1.0;
                [loop] for (int k=first; k<stop; k++) {
                    if(trans<.012) break;
                    float3 loc = start + stride*(k + offset*saturate(steps-k));
                    float3 uvw = loc;
                    float variation = 0;
                    // Perturb in the spray's own coordinates. The pattern travels with
                    // the column and does not rotate with the camera.
                    if (_Water.y > .001) {
                        float3 p = (_UnionLo.xyz + loc*_UnionSize.xyz - drift) * _Water.x;
                        float3 q = p * float3(1.22,.46,1.22);
                        float3 lumps = tex3Dlod(_Noise,float4(q/64.,0)).rgb - .5;
                        float3 grain = tex3Dlod(_Noise,float4((q*3.37 + lumps*2.35)/64.,0)).rgb - .5;
                        uvw += (lumps + grain*.45)*(_Water.w * 1.31 * _Water.y);
                        variation = (grain.x + .46*lumps.y + .36*grain.z) * _Water.y;
                    }
                    // The animated proxy interpolates the bounds of both keys.
                    // Their one-voxel empty borders make Clamp safe at all edges.
                    float4 a = tex3Dlod(_FieldA, float4(uvw,0));
                    float4 b = tex3Dlod(_FieldB, float4(uvw,0));
                    float4 d = lerp(a,b,_Blend);
                    if(d.r < .006) continue;
                    float3 visibility = d.gba / d.r;
                    float sides = dot(visibility.xz - .5, light.xz);
                    float sunny = saturate(.15 + .48*visibility.y + 1.13*sides +
                        .21*visibility.y*light.y + .36*variation);
                    float3 color = shade * (.85 + .28*visibility.y) + shine*sunny;
                    float ext = 5.25*d.r*d.r * max(.05, 1.0 + 2.55*variation);
                    float alpha = 1 - exp(-ext*stepM*CellWeight(cells,k)*_Water.z);
                    sum += trans*alpha*color;
                    trans *= 1-alpha;
                }
                float opacity = 1-trans;
                if(opacity < .002) discard;
                if(_FogParams.w > 0) {
                    float distance = length(dir*_UnionSize.xyz)*_MeterScale*(t0+t1)*.5;
                    float fog = distance * _FogParams.w;
                    sum = lerp(_FogParams.rgb*opacity,sum,exp(-fog*fog));
                }
                return float4(sum,opacity);
            }
            ENDCG
        }
        // Close-up only. Each vertex references the same fixed trajectory for
        // the entire shot. No CPU emitter, camera-facing water sheet or sorting.
        Pass {
            Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex dropVert
            #pragma fragment dropFrag
            #include "UnityCG.cginc"
            sampler3D _FieldA;
            float4 _UnionLo, _UnionSize, _Water, _SunColor, _AmbColor, _FogParams;
            float _Sec, _DropFade, _MeterScale;
            struct drop {
                float4 start : POSITION;
                float3 velocity : NORMAL;
                float2 birthDrag : TEXCOORD0;
                float2 stopRandom : TEXCOORD1;
                float2 corner : TEXCOORD2;
            };
            struct dv {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 tint : COLOR0;
            };
            dv dropVert(drop v) {
                dv o;
                o.pos=float4(2,2,2,1);o.uv=v.corner;o.tint=0;
                float age=_Sec-v.birthDrag.x;
                float life=v.stopRandom.x-_Sec;
                if(age<=0 || life<=0)return o;
                float drag=v.birthDrag.y;
                float decay=exp(-drag*age);
                float3 air=float3(2.5,-9.81/drag,.65);
                float3 delta=v.velocity-air;
                float3 pos=v.start.xyz+air*age+delta*((1-decay)/drag);
                if(pos.y<0)return o;
                float3 speed=air+delta*decay;
                float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 uvw=(pos-_UnionLo.xyz)/_UnionSize.xyz;
                float3 toEye=(eye-uvw)*_UnionSize.xyz;
                float dist=max(.01,length(toEye));
                float3 ray=toEye/dist;
                float3 tangent=speed-dot(speed,ray)*ray;
                float projected=length(tangent);
                tangent/=max(.0001,projected);
                float rnd=v.stopRandom.y;
                float rad=(.036+.063*rnd*rnd)/_Water.x;
                float halfLen=rad+projected*.013;
                float3 offset=rad*v.corner.x*cross(ray,tangent)+halfLen*v.corner.y*tangent;
                o.pos=UnityObjectToClipPos(uvw+offset/_UnionSize.xyz);
                // Attenuate droplets embedded on the far side of dense water.
                float3 stride=ray/(_UnionSize.xyz*_Water.x);
                float d0=tex3Dlod(_FieldA,float4(uvw+stride*.75,0)).r;
                float d1=tex3Dlod(_FieldA,float4(uvw+stride*3.2,0)).r;
                float opacity=exp(-7*(d0*d0+d1*d1))*(.31+.45*rnd);
                opacity*=_DropFade*saturate(age*14)*saturate(life*12);
                float3 rgb=float3(.5,.6,.7)*_AmbColor.rgb+float3(.67,.63,.58)*_SunColor.rgb;
                float fog=dist*_MeterScale*_FogParams.w;
                o.tint=float4(lerp(_FogParams.rgb,rgb,exp(-fog*fog)),opacity);
                return o;
            }
            float4 dropFrag(dv i):SV_Target {
                float a=i.tint.a*saturate(1-dot(i.uv,i.uv));
                return float4(i.tint.rgb*a,a);
            }
            ENDCG
        }
    }
    Fallback Off
}
