Shader "Studio/Cache1_3c/Muzzle" {
    Properties {
        _JetTex ("Source core texture", 2D) = "black" {}
        _Roll ("Cache1_3c / 32 volumes", 3D) = "" {}
    }
    SubShader {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }

        CGINCLUDE
        #include "UnityCG.cginc"

        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        
        sampler2D _JetTex;
        sampler3D _Roll, _Noise;
        float _FieldSamples;

        // Shared per-instance uniforms (MaterialPropertyBlock compatible, zero GC)
        float4 _DepthSlice;
        // Adjacent slabs share a short optical ramp. Thin moving sheets never
        // abruptly gain/lose a whole layer as the camera crosses a cut.
        float SlabWeight(float z){
            if(_DepthSlice.y<=0)return 1;
            float f=max(1.e-5,(_DepthSlice.y-_DepthSlice.x)*0.12);
            float a=smoothstep(_DepthSlice.x-f,_DepthSlice.x+f,z);
            float b=smoothstep(_DepthSlice.y-f,_DepthSlice.y+f,z);
            return saturate(a-b);
        }
        float4 Layer(float3 rgb,float alpha,float w){
            if(w<=0)discard;
            if(w>.99999)return float4(rgb,alpha);
            float a=1-pow(max(.000001,1-alpha),w);
            return float4(rgb*(alpha>.00001?a/max(alpha,.00001):w),a);
        }
        float4 _MuzzleTime;     // x = sec, y = spearLife, z = pyroLife, w = gainScale (0.1 * gain)
        float4 _MuzzleGeom;     // x = spearLenM, y = spearRadM, z = pyroLenM, w = pyroWidthM
        float4 _BarrelStagger;  // x = barrelOffsetM, y = stagger1Sec, z = stagger2Sec, w = barrelCount (2 or 3)
        float4 _SunColor;       // scene directional sun RGB
        float4 _AmbColor;       // scene ambient RGB
        float4 _FogParams;      // rgb = fogColor, w = fogDensity
        float4 _FlashLight;     // xyz = flashWorldPos, w = flashRadiusWorld
        float4 _FlashColor;     // rgb = warm light tint * intensity, w = seaLevelWorld
        float4 _SeaBlast;       // x = blastProgress (0..1), y = blastOpacity, z = invSoftFadeWorld, w = useDepth
        float4 _SeaBlastCenter; // xy = seaCenterWorld.xz, z = invHalfWidthWorld, w = invHalfLenWorld
        float4 _SeaBlastAxes;   // xy = seaRightWorld.xz, zw = seaFwdWorld.xz

        // Gamma-calibrated WoWS 0.10.2 blackbody curve:
        // Deep mahogany ember -> rich blood-orange/vermilion -> luminous golden-amber -> expansive blazing cream-white core!
        float3 WowsBlackbody(float temp, float boost) {
            float3 c0 = float3(0.24, 0.020, 0.003);
            float3 c1 = float3(0.96, 0.24,  0.018);
            float3 c2 = float3(1.00, 0.70,  0.120);
            float3 c3 = float3(1.00, 0.980, 0.900);
            float3 c = lerp(c0, c1, smoothstep(0.05, 0.34, temp));
            c = lerp(c, c2, smoothstep(0.32, 0.64, temp));
            c = lerp(c, c3, smoothstep(0.62, 0.90, temp));
            return c * boost;
        }

        float SoftDepthFade(float4 screenPos, float viewZ, float invFadeWorld) {
            if (_SeaBlast.w < 0.5) return 1.0;
            float raw = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(screenPos.xy/screenPos.w,0,0));
            float sceneZ = LinearEyeDepth(raw);
            return saturate((sceneZ - viewZ) * invFadeWorld);
        }

        float3 ApplySceneFog(float3 premulRGB, float alpha, float worldDist) {
            if (_FogParams.w <= 0.0) return premulRGB;
            float f = worldDist * _FogParams.w;
            return lerp(_FogParams.rgb * alpha, premulRGB, saturate(exp(-f * f)));
        }

        ENDCG

        // =====================================================================
        // PASS 0: L1 High-Pressure Bulbous Conical Muzzle Emergence & Vapour Collar
        // =====================================================================
        Pass {
            Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex vertJet
            #pragma fragment fragJet

            struct appdata_jet {
                float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float2 meta:TEXCOORD1;
            };
            struct v2f_jet {
                float4 pos:SV_POSITION;float4 sp:TEXCOORD0;float3 cube:TEXCOORD1;
                float3 eyeU:TEXCOORD2;float4 radii:TEXCOORD3;float4 ageData:TEXCOORD4;float2 eyeZ:TEXCOORD5;
            };
            v2f_jet vertJet(appdata_jet v){
                v2f_jet o; UNITY_INITIALIZE_OUTPUT(v2f_jet,o);
                float age=_MuzzleTime.x,life=max(.025,_MuzzleTime.y);
                if(age<0 || age>=life){o.pos=float4(2,2,2,1);return o;}
                float u=saturate(age/life);float grow=saturate(u/.25);grow=.34+.66*(1-(1-grow)*(1-grow));
                float r=_MuzzleGeom.y*(.78+.34*sin(u*3.14159))*(1-.30*smoothstep(.55,1,u));
                float L=_MuzzleGeom.x*grow;
                float collar=_MuzzleGeom.y*(1.10+2.25*pow(u,.58));
                float outer=max(1.35*r,collar);
                float3 center=float3(0,0,L*.5),rad=float3(outer,outer,L*.58+.10*_MuzzleGeom.x);
                float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz/max(.0001,_MuzzleTime.w);
                o.eyeU=(eye-center)/rad;
                o.cube=float3(v.uv,v.meta.y);
                float4 local=float4((center+o.cube*rad)*_MuzzleTime.w,1);
                float3 world=mul(unity_ObjectToWorld,local).xyz;
                o.pos=UnityObjectToClipPos(local);o.sp=ComputeScreenPos(o.pos);
                o.radii=float4(rad,L);o.ageData=float4(u,r,collar,center.z);
                o.eyeZ=float2(-mul(UNITY_MATRIX_MV,local).z,length(world-_WorldSpaceCameraPos));return o;
            }
            float4 fragJet(v2f_jet i):SV_Target{
                float3 dr=i.cube-i.eyeU;float dl=max(length(dr),1.e-5);float3 ray=dr/dl;
                float along=-dot(i.eyeU,ray);float3 foot=i.eyeU+ray*along;
                float disc=1-dot(foot,foot);if(disc<=0)discard;
                float chord=sqrt(disc),near=max(0,along-chord),far=along+chord;if(far<=near)discard;
                float u=i.ageData.x,r=i.ageData.y,L=i.radii.w,rc=i.ageData.z;
                float env=sin(saturate(u/.16)*1.5707963)*pow(1-u,1.45);
                float3 accum=0;float trans=1;float stepLen=(far-near)/8;
                [loop]for(int k=0;k<8;k++){
                    float f=near+(k+.5)*stepLen;float zz=i.eyeZ.x*f/dl;
                    float w=SlabWeight(zz)*SoftDepthFade(i.sp,zz,_SeaBlast.z*2)*stepLen*1.7;
                    if(w<=.0001)continue;
                    float3 p=(i.eyeU+ray*f)*i.radii.xyz;p.z+=i.ageData.w;
                    float axial=p.z/max(L,1.e-5),rpos=length(p.xy)/max(r,1.e-5);
                    float width=(.50+.56*sin(saturate(axial)*2.53));
                    float mk=(1-smoothstep(width*.63,width*1.25,rpos))*smoothstep(-.07,.13,axial)*(1-smoothstep(.78,1.05,axial));
                    // Fixed local angular modulation; no view-facing card/normal blending.
                    float swirl=.09*sin(6*p.x/max(r,1.e-5)+9*p.z/max(L,1.e-5))*cos(5*p.y/max(r,1.e-5));
                    float2 uv=float2(clamp(axial,.008,.992)*.5,clamp(.5+.41*p.y/max(r,1.e-5)+swirl,.008,.992));
                    float4 j=tex2Dlod(_JetTex,float4(uv,0,0));float temp=saturate(j.r*(1.18-.36*u)+.12);
                    float density=mk*(.30+.70*j.a)*env*w;
                    float3 core=WowsBlackbody(temp,1.12)*density*1.09;
                    // Existing collar/star source with 3D thickness about the aperture.
                    float2 uv2=float2(.75+.245*p.x/max(rc,1.e-5),.5+.49*p.y/max(rc,1.e-5));float4 c=tex2Dlod(_JetTex,float4(clamp(uv2,float2(.505,.01),float2(.995,.99)),0,0));
                    float rz=length(p.xy)/max(rc,1.e-5);float z0=(.08+.24*u)*_MuzzleGeom.x;
                    float th=max(.15*r,.10*_MuzzleGeom.y);float ring=exp(-pow((p.z-z0)/th,2))* (1-smoothstep(.86,1.08,rz))*c.g*env*w*.50;
                    float throat=exp(-pow((p.z-.04*_MuzzleGeom.x)/max(th,.08*_MuzzleGeom.x),2))*c.r*(1-smoothstep(.45,1.2,rpos))*env*w*.62;
                    float3 vapor=lerp(float3(1,.78,.44),float3(.82,.86,.90)*(_SunColor.rgb*.75+_AmbColor.rgb*.45),smoothstep(.12,.68,u));
                    float a=1-exp(-(density*.90+ring+throat*.65));float3 rgb=core+vapor*ring+WowsBlackbody(saturate(c.r*1.12),1.03)*throat;
                    accum+=rgb*trans;trans*=1-a;
                }
                float outA=1-trans;if(outA<.002&&max(accum.x,max(accum.y,accum.z))<.002)discard;
                return float4(ApplySceneFog(accum,outA,i.eyeZ.y),outA);
            }
            ENDCG
        }

        // =====================================================================
        // One connected pressure front. Texture coordinates are emitter-local.
        Pass {
            Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex vert
            #pragma fragment frag
            struct app {float4 pos:POSITION;float3 n:NORMAL;float2 corner:TEXCOORD0;float2 meta:TEXCOORD1;};
            struct vf {float4 pos:SV_POSITION;float4 sp:TEXCOORD0;float3 p:TEXCOORD1;float3 eye:TEXCOORD2;float3 data:TEXCOORD3;};
            vf vert(app v){
                vf o; UNITY_INITIALIZE_OUTPUT(vf,o);
                float t=saturate(_MuzzleTime.x/_MuzzleTime.z);
                if(t>=1 || t<=0 || v.meta.x>.5){o.pos=float4(2,2,2,1);return o;}
                // Expand the shorter rear shoulder first. The crest continues travelling
                // to the original 2c smoke front as the root cools.
                float big=step(38.,_MuzzleGeom.z),mid=step(23.,_MuzzleGeom.z)-big;
                float unfurl=smoothstep(.004,.103,t);
                float len=_MuzzleGeom.z*(.342+.69*(1-exp(-5.45*t)))*lerp(.44,1.,unfurl);
                len*=1+(-.022+.134*big+.044*mid)*smoothstep(.31,.78,t);
                float w=_MuzzleGeom.w*(.455+.774*(1-exp(-6.45*t)))*lerp(.25,1.,smoothstep(.005,.108,t));
                w*=1-(.18-.18*big-.074*mid)*smoothstep(.15,.56,t);
                float3 size=float3(w,w,len)*_MuzzleTime.w;
                o.p=.5+.5*float3(v.corner,v.meta.y);
                float3 origin=float3(-.5,-.5,0);
                float4 local=float4((o.p+origin)*size,1);
                o.eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz/size-origin;
                o.pos=UnityObjectToClipPos(local);o.sp=ComputeScreenPos(o.pos);
                o.data=float3(t,-mul(UNITY_MATRIX_MV,local).z,len/w);return o;
            }
            float4 readKey(float3 p,float key){
                float3 tile=float3(fmod(key,2),fmod(floor(key*.5),2),floor(key*.25));
                float3 uv=(.5+saturate(p)*float3(95,95,143)+tile*float3(96,96,144))/float3(192,192,1152);
                return tex3Dlod(_Roll,float4(uv,0));
            }
            float4 frag(vf i):SV_Target{
                float3 delta=i.p-i.eye;
                float3 b=max(i.p/(delta+1e-8),(i.p-1)/(delta+1e-8));
                float span=min(1,min(b.x,min(b.y,b.z)));
                if(span<=0)discard;
                float t=i.data.x, frame=31*sqrt(t),key=floor(frame);
                float dist=length(delta*float3(1,1,i.data.z))*span;
                int steps=(int)clamp(ceil(dist*_FieldSamples),10,140);
                float ds=span/steps;
                float lo=1-span;
                float life=smoothstep(.007,.044,t)*(1-smoothstep(.65,1,t));
                float gain=lerp(1.131,.897,smoothstep(.05,.46,t))-.318*smoothstep(.39,.91,t);
                float3 color=0;float trans=1;
                int first=0,last=steps;
                if(_DepthSlice.y>0){
                    float pad=.12*(_DepthSlice.y-_DepthSlice.x);
                    first=(int)max(0.,floor(((_DepthSlice.x-pad)/i.data.y-lo)/ds));
                    last=(int)min((float)steps,ceil(((_DepthSlice.y+pad)/i.data.y-lo)/ds));
                }
                [loop]for(int k=first;k<last;k++){
                    float f=lo+(k+.5)*ds;
                    float zz=i.data.y*f;
                    float weight=SlabWeight(zz)*SoftDepthFade(i.sp,zz,_SeaBlast.z*.42)*life;
                    if(weight<.00001)continue;
                    float3 p=i.eye+delta*f;
                    float3 q=(p*float3(26,26,37)-float3(0,0,t*6));
                    float3 v=tex3Dlod(_Noise,float4(q/64,0)).xyz-.5;
                    float3 fine=tex3Dlod(_Noise,float4((q*2.24+v*.92)/64,0)).xyz-.5;
                    p+=float3(.029,.029,.019)*(v+.45*fine);
                    float4 a=lerp(readKey(p,key),readKey(p,min(31,key+1)),frac(frame));
                    if(a.a+a.g<.002)continue;
                    float heat=saturate(a.r*gain+.136*v.y+.115*fine.z);
                    float fire=a.a*(1+.70*v.x+.45*fine.y)*(1-.7*smoothstep(.37,.87,t));
                    float ash=a.g*(.076+.583*smoothstep(.14,.67,t));
                    float3 plasma=lerp(float3(.36,.027,.004),float3(1.16,.225,.011),smoothstep(.12,.47,heat));
                    plasma=lerp(plasma,float3(1.29,.72,.103),smoothstep(.39,.69,heat));
                    plasma=lerp(plasma,float3(1.35,1.14,.83),smoothstep(.66,.97,heat));
                    plasma+=float3(.13,.115,.12)*smoothstep(.60,.99,heat);
                    float3 soot=lerp(float3(.055,.034,.023),float3(.31,.24,.205),a.b);
                    float dens=fire+ash;
                    float alpha=1-exp(-dens*weight*dist/steps*12.2);
                    color+=trans*alpha*(plasma*fire+soot*ash)/max(dens,1e-4);
                    trans*=1-alpha;if(trans<.003)break;
                }
                if(trans>.999)discard;
                return float4(ApplySceneFog(color,1-trans,i.data.y),1-trans);
            }
            ENDCG
        }
        // PASS 2: L3 Curated Short-Lived Muzzle-Throat Propellant Sparks
        // (Drawn BEFORE Pass 1 so dark cordite smoke naturally occludes sparks!)
        // =====================================================================
        Pass {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex vertSpark
            #pragma fragment fragSpark

            struct appdata_spark {
                float4 start : POSITION;
                float3 velocity : NORMAL;
                float2 birthDrag : TEXCOORD0;
                float2 stopSeed : TEXCOORD1;
                float2 corner : TEXCOORD2;
            };

            struct v2f_spark {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 tint : COLOR0;
                float viewZ : TEXCOORD1;
            };

            v2f_spark vertSpark(appdata_spark v) {
                v2f_spark o;
                o.pos = float4(2, 2, 2, 1);
                o.uv = v.corner; o.viewZ=0;
                o.tint = 0;

                float sec = _MuzzleTime.x;
                float age = sec - v.birthDrag.x;
                float rem = v.stopSeed.x - sec;
                if (age <= 0.0 || rem <= 0.0) return o;

                float drag = max(0.5, v.birthDrag.y);
                float decay = exp(-drag * age);
                float3 worldUpInLocal = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
                float3 air = worldUpInLocal * (-9.81 / drag) + float3(0.0, 0.0, 1.2);
                float3 delta = v.velocity - air;
                float3 posM = v.start.xyz + air * age + delta * ((1.0 - decay) / drag);
                float3 velM = air + delta * decay;

                float scaleU = _MuzzleTime.w; // 0.1 * gain
                float3 worldPos = mul(unity_ObjectToWorld, float4(posM * scaleU, 1.0)).xyz;
                if (worldPos.y < _FlashColor.w) return o;

                float3 worldVel = mul((float3x3)unity_ObjectToWorld, velM * scaleU);
                float3 toCam = _WorldSpaceCameraPos - worldPos;
                float dist = max(0.02, length(toCam));
                float3 ray = toCam / dist;

                float3 tang = worldVel - dot(worldVel, ray) * ray;
                float projSpd = length(tang);
                tang = (projSpd > 1e-4) ? (tang / projSpd) : UNITY_MATRIX_V[0].xyz;
                float3 side = normalize(cross(ray, tang));

                float seed = v.stopSeed.y;
                float dur = max(0.015, v.stopSeed.x - v.birthDrag.x);
                float uLife = saturate(age / dur);

                // Compact, crisp incandescent propellant flecks at muzzle throat (never long fireworks sparkler lines!)
                float baseRadW = (0.024 + 0.030 * frac(seed * 17.3)) * scaleU;
                float radW=baseRadW;
                float speed=length(worldVel);float trueLength=max(radW*1.75,min(radW*6.5,radW+speed*.0072));
                float st=projSpd/max(speed,1.e-5);
                float halfLenW=sqrt(radW*radW+(trueLength*trueLength-radW*radW)*st*st);

                float3 quadW = worldPos + side * (v.corner.x * radW) + tang * (v.corner.y * halfLenW);
                o.pos = mul(UNITY_MATRIX_VP, float4(quadW, 1.0));o.viewZ=-mul(UNITY_MATRIX_V,float4(quadW,1)).z;

                float flicker = 0.82 + 0.18 * sin(sec * (55.0 + 30.0 * frac(seed * 91.7)) + seed * 60.0);
                float sparkTemp = saturate(lerp(0.55, 0.96, smoothstep(0.20, 0.95, seed)) * (1.0 - 0.50 * uLife));
                float3 col = WowsBlackbody(sparkTemp, 0.95) * flicker;
                float fade = saturate(age * 65.0) * pow(1.0 - uLife, 1.35);
                col = ApplySceneFog(col * fade, 0.0, dist);
                o.tint = float4(col, fade);
                return o;
            }

            float4 fragSpark(v2f_spark i) : SV_Target {
                float r2 = dot(i.uv, i.uv);
                if (r2 >= 1.0) discard;
                float spine = exp(-i.uv.x * i.uv.x * 6.0) * (1.0 - r2);
                return Layer(i.tint.rgb*spine,0,SlabWeight(i.viewZ));
            }
            ENDCG
        }

        // =====================================================================
        // Pass 3: draw registered opaque hull submeshes at their existing depth.
        // No screenspace plane, sea/specular or native wave replacement.
        Pass {
            Cull Back ZWrite Off ZTest Equal Blend One One
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex HullVert
            #pragma fragment HullFrag
            struct H { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
            H HullVert(appdata_base v){H o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);return o;}
            float4 HullFrag(H i):SV_Target{
                float3 l=_FlashLight.xyz-i.world;
                float d=length(l),u=d/max(.001,_FlashLight.w);if(u>=1||i.world.y<_FlashColor.w-.04)discard;
                float a=pow(1-u*u,2)/(1+2.4*u*u);
                float lam=saturate(.28+.72*dot(normalize(i.normal),l/max(d,.001)));
                float3 c=_FlashColor.rgb*(a*lam*.56);return float4(ApplySceneFog(c,0,length(i.world-_WorldSpaceCameraPos)),0);
            }
            ENDCG
        }
    }
    Fallback Off
}


