Shader "Tsukimi/NavalFX/MuzzleRig" {
    Properties {
        _PyroTex ("WoWS 8x8 Cauliflower Pyro Atlas (BC3)", 2D) = "black" {}
        _JetTex ("Source core texture", 2D) = "black" {}
        _AxialField ("Fixed 3D axial frame bank", 3D) = "" {}
        _LobeField ("Fixed 3D lobe frame bank", 3D) = "" {}
    }
    SubShader {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }

        CGINCLUDE
        #include "UnityCG.cginc"

        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        sampler2D _PyroTex;
        sampler2D _JetTex;
        sampler3D _AxialField,_LobeField;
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
            float raw = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(screenPos));
            float sceneZ = LinearEyeDepth(raw);
            return saturate((sceneZ - viewZ) * invFadeWorld);
        }

        float3 ApplySceneFog(float3 premulRGB, float alpha, float worldDist) {
            if (_FogParams.w <= 0.0) return premulRGB;
            float f = worldDist * _FogParams.w;
            return lerp(_FogParams.rgb * alpha, premulRGB, saturate(exp(-f * f)));
        }

        float2 AtlasUV8x8(int frameIdx, float2 localUV) {
            int col = frameIdx & 7;
            int row = (frameIdx >> 3) & 7;
            float2 safeUV = clamp(localUV, 0.006, 0.994);
            float u = ((float)col + safeUV.x) * 0.125;
            float v = ((float)(7 - row) + safeUV.y) * 0.125;
            return float2(u, v);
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
        // PASS 1: L2 WoWS Cauliflower Cumulus-Pyro Plume & Multi-Lobe Cloud
        // Self-Occluding Premultiplied Plasma + Heavy Sunlit Dark Cordite Smoke!
        // =====================================================================
        Pass {
            Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.0
            #pragma only_renderers d3d11
            #pragma vertex vertPyro
            #pragma fragment fragPyro

            struct appdata_pyro {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 corner : TEXCOORD0;
                float2 meta : TEXCOORD1;
            };

            struct v2f_pyro {
                float4 pos : SV_POSITION;
                float4 sp : TEXCOORD0;
                float4 uvFrame : TEXCOORD1;   // xy = localUV (0..1), z = frameFloat (0..31), w = rowOffset (0 or 32)
                float3 cube : TEXCOORD3;
                float3 eyeU : TEXCOORD4;
                float4 mapping : TEXCOORD5;
                float4 fadePos : TEXCOORD2;   // x = lifeWeight, y = smokeWeight, z = viewZ, w = worldDist
            };

            v2f_pyro vertPyro(appdata_pyro v) {
                v2f_pyro o;
                UNITY_INITIALIZE_OUTPUT(v2f_pyro, o);

                float stagger=0;
                float delay = v.normal.z * _MuzzleTime.z;
                float age = _MuzzleTime.x - stagger - delay;
                float life = max(0.06, _MuzzleTime.z * (1.0 - v.normal.z * 0.30));
                if (age < 0.0 || age >= life) {
                    o.pos = float4(2, 2, 2, 1);
                    return o;
                }

                float uAge = saturate(age / life);
                // Ballistic frame progression: fast burst through ignition -> rich dwell in smoke-wrapped crimson fire!
                float mainGun = step(38.0, _MuzzleGeom.z);
                float mediumGun = step(23.0, _MuzzleGeom.z) - mainGun;
                // Keep the side guns compact early, then preserve their existing ember lobes.
                // Ease into a bounded delay. Its derivative is below the atlas advance rate.
                float offset = max(0.0, uAge - (0.336 - 0.003 * mediumGun));
                float toe = min(offset, 0.080);
                float sideHold = min(0.198, 0.772 * (offset - toe + 6.25 * toe * toe));
                float mainHold = (0.228 + 0.034 * smoothstep(0.51, 0.77, uAge)) * smoothstep(0.11, 0.72, uAge);
                float frameCurve = pow(uAge, 0.72) - (mainGun > 0.5 ? mainHold : sideHold) * (1.0 - smoothstep(0.75, 1.0, uAge));
                float frameF = clamp(frameCurve * 31.0, 0.0, 30.999);

                float scaleU = _MuzzleTime.w; // 0.1 * gain
                float compact = -(0.157 + 0.066 * mediumGun) * (1.0 - smoothstep(0.30,0.50,uAge));
                float openLobe = 1.0 + (mainGun > 0.5 ? 0.155 : compact + 0.042 * smoothstep(0.39,0.55,uAge)) * smoothstep(0.06, mainGun > 0.5 ? 0.38 : 0.29, uAge) * (1.0 - smoothstep(0.67, 0.96, uAge));
                float grow=.50+.50*(1-pow(1-uAge,2.5));
                float3 center,radii;float rowOff=0,angleW=1;
                if(v.meta.x<.5){
                    float l=_MuzzleGeom.z*grow, h=openLobe*_MuzzleGeom.w*(.60+.48*pow(uAge,.42));
                    center=float3(0,0,l*.512);radii=float3(h*.41,h*.44,l*.50);
                }else{
                    float surge=v.vertex.z*_MuzzleGeom.z*(.46+.62*(1-pow(1-uAge,2.2)));
                    float rad=.5*openLobe*_MuzzleGeom.w*v.normal.x*(.52+.56*pow(uAge,.45));
                    center=float3(v.vertex.y*_MuzzleGeom.w*.42,
                       (v.vertex.x+abs(v.vertex.y)*.085)*_MuzzleGeom.w+.046*uAge*_MuzzleGeom.w,surge+.068*_MuzzleGeom.z);
                    // Only the wide crest is biased outward; the hot neck still starts at the supplied origin.
                    radii=float3(rad*1.07,rad*.99,min(rad*.90,max(.06,center.z-.018*_MuzzleGeom.z)));rowOff=32;
                }
                float3 c=float3(v.corner,v.meta.y);
                float3 local=(center+radii*c)*scaleU;
                float3 worldPos=mul(unity_ObjectToWorld,float4(local,1)).xyz;
                float3 wp0=mul(unity_ObjectToWorld,float4(center*scaleU,1)).xyz;
                float3 dx=normalize(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                float3 dy=normalize(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
                float3 dz=normalize(mul((float3x3)unity_ObjectToWorld,float3(0,0,1)));
                float3 toEye=_WorldSpaceCameraPos-wp0;
                float3 denom=max(radii*scaleU,float3(.0001,.0001,.0001));
                o.eyeU=float3(dot(toEye,dx),dot(toEye,dy),dot(toEye,dz))/denom;
                o.cube=c;o.mapping=float4(cos(v.normal.y),sin(v.normal.y),v.meta.x,0);
                float2 localUV=0;
                // Crisp ignition; 2D smoke rim suppressed on overlapping billboards so 3D NFV1 volume provides seamless outer smoke without concentric ring seams!
                float lifeEnv = smoothstep(0.0, 0.03, uAge) * (1.0 - smoothstep(0.75, 1.0, uAge));
                float modeIsAxial = (v.meta.x < 0.5) ? 1.0 : 0.42;
                float smokeWeight = modeIsAxial * smoothstep(0.14, 0.42, uAge) * (1.0 - smoothstep(0.58, 0.96, uAge)) * 0.72;

                float4 clipPos = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                o.pos = clipPos;
                o.sp = ComputeScreenPos(clipPos);
                o.uvFrame = float4(localUV, frameF, rowOff);
                float viewZ = -mul(UNITY_MATRIX_V, float4(worldPos, 1.0)).z;
                o.fadePos = float4(lifeEnv * angleW, smokeWeight, viewZ, length(worldPos - _WorldSpaceCameraPos));
                return o;
            }

            float4 FixedSample(float3 p,float f,float bank){
                p=saturate(.5+.5*p);
                // 48^3 samples + two replicated slices per frame, 32 keys.
                // Frame interpolation never crosses into unrelated keys.
                float lo=floor(f),hi=min(31,lo+1);
                float2 xy=(.5+47*p.xy)/48;
                float z=.5+1+47*p.z;
                float3 uv0=float3(xy,(lo*50+z)/1600),uv1=float3(xy,(hi*50+z)/1600);
                float4 a,b;
                if(bank<.5){a=tex3Dlod(_AxialField,float4(uv0,0));b=tex3Dlod(_AxialField,float4(uv1,0));}
                else{a=tex3Dlod(_LobeField,float4(uv0,0));b=tex3Dlod(_LobeField,float4(uv1,0));}
                return lerp(a,b,frac(f));
            }
            float4 fragPyro(v2f_pyro i) : SV_Target {
                float3 d=i.cube-i.eyeU;float len=max(length(d),1.e-5);float3 ray=d/len;
                float along=-dot(i.eyeU,ray);float3 foot=i.eyeU+ray*along;
                float disc=1-dot(foot,foot);if(disc<=0)discard;float chord=sqrt(disc);
                float near=max(0,along-chord),far=along+chord; if(far<=near)discard;
                int count=(int)_FieldSamples;float ds=(far-near)/max(1,count);
                float progress=i.uvFrame.z/31.;
                float flameErode=lerp(.04,.26,smoothstep(.25,.90,progress));
                float smokeErode=lerp(.22,.10,smoothstep(.15,.65,progress));
                float3 darkCordite=float3(.048,.041,.040)*_AmbColor.rgb;
                float3 litCordite=float3(.36,.315,.285)*_SunColor.rgb;
                float trans=1;float3 accum=0;
                [loop]for(int k=0;k<count;k++){
                    float f=near+(k+.5)*ds;
                    float3 p=i.eyeU+ray*f;
                    // Rotate the fixed field around the local longitudinal direction,
                    // once per authored lobe, never according to the camera.
                    p.xy=float2(p.x*i.mapping.x-p.y*i.mapping.y,p.x*i.mapping.y+p.y*i.mapping.x);
                    float zz=i.fadePos.z*f/len;
                    float w=i.fadePos.x*SoftDepthFade(i.sp,zz,_SeaBlast.z*.42)*SlabWeight(zz)*ds;
                    if(w<=.0001)continue;
                    float4 s=FixedSample(p,i.uvFrame.z,i.mapping.z);
                    float fireMask=smoothstep(flameErode,.86,s.a)*(1-smoothstep(.66,.96,progress));
                    float temp=saturate(pow(s.r,.92)*(1.18-.40*progress));
                    float smokeShape=smoothstep(smokeErode,.88,s.g)*lerp(smoothstep(.02,.30,s.a),1,smoothstep(.32,.72,progress));
                    float smokeOp=smokeShape*i.fadePos.y;
                    float3 smokeCol=lerp(darkCordite,litCordite,pow(saturate(s.b),1.05));
                    smokeCol+=float3(.68,.15,.018)*pow(temp,1.3)*fireMask*(1.10-.45*s.b);
                    float plasmaOcc=fireMask*lerp(.64,.40,progress);
                    // Extinction integrates actual distance through an authored volume,
                    // not a camera-rotated stamp. Keep opacity/radiance premultiplied.
                    float a=1-exp(-max(smokeOp,plasmaOcc)*w*2.55);
                    float3 fireCol=WowsBlackbody(temp,1);
                    float fireBlend=saturate(fireMask*(.62+.38*smoothstep(.08,.62,temp)));
                    float3 bodyRGB=lerp(smokeCol,fireCol,fireBlend)*a;
                    float coreGlow=smoothstep(.52,.90,temp)*fireMask*(1-.50*progress)*.52*w;
                    float warmHalo=smoothstep(.18,.72,temp)*fireMask*(1-smoothstep(0,.48,progress))*.255*w;
                    accum+=(bodyRGB+float3(1,.95,.82)*coreGlow+float3(.96,.40,.06)*warmHalo)*trans;
                    trans*=1-a;
                }
                float alpha=1-trans;if(alpha<.002&&max(accum.x,max(accum.y,accum.z))<.002)discard;
                return float4(ApplySceneFog(accum,alpha,i.fadePos.w),alpha);
            }
            ENDCG
        }

        // =====================================================================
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
