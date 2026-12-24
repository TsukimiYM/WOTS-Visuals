Shader "NavalFX/TransportV10" {
SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Pass {
 Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 5.0
 #pragma only_renderers d3d11
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
 sampler3D _Field, _Noise;
 sampler2D _Sea, _ImpulseMap;
 float4 _Origin,_Lo,_Size,_Sun,_Eye,_Right,_Up,_Forward;
 float _Sec,_Dx,_Scale,_Gas,_Density,_Isolated;
 struct vf { float4 pos:SV_POSITION; float4 sp:TEXCOORD0; float3 ray:TEXCOORD1; };
 vf vert(appdata_base v){
    vf o;
    float2 q=v.texcoord.xy*2.-1.;
    o.pos=float4(q.x,q.y*_ProjectionParams.x,.5,1.);
    o.sp=ComputeScreenPos(o.pos);
    o.ray=_Forward.xyz+q.x*_Right.xyz+q.y*_Up.xyz;
    return o;
 }
 float3 noise3(float3 q){return tex3Dlod(_Noise,float4(q/64.,0)).rgb-.5;}
 float n(float3 q){return noise3(q).x;}
 float wash(float2 p,float time) {
    float3 v=float3(p.x,p.y,.43*time);
    return n(v*.54)+.59*n(v*1.6)+.36*n(v*4.82)+.25*n(v*11.4);
 }
 float3 blackbody(float h){
    // Approximate incandescent chromaticity in the Gamma preview.
    float3 c=lerp(float3(.22,.025,.006),float3(.93,.14,.012),smoothstep(.22,.426,h));
    c=lerp(c,float3(1.16,.398,.04),smoothstep(.36,.565,h));
    c=lerp(c,float3(1.36,.81,.177),smoothstep(.50,.76,h));
    return lerp(c,float3(1.52,1.29,.91),smoothstep(.68,1.0,h));
 }
 float4 frag(vf f):SV_Target {
    float depth=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(f.sp)));
    float3 eye=_Eye.xyz,dir=normalize(f.ray);
    float endT=depth*10*length(f.ray);
    if(_Isolated>.5) {
        endT=3000;
        if(_Gas<.5 && dir.y<-.0001) {
            endT=-eye.y/dir.y;
            [unroll]for(int j=0;j<3;j++){
                float2 hit=(eye.xz+dir.xz*endT)/(_Scale*80.)+.5;
                endT=(tex2Dlod(_ImpulseMap,float4(hit,0,0)).r-eye.y)/dir.y;
            }
        }
    }
    float3 scene=eye+dir*endT;
    float3 a=(_Lo.xyz-eye)/dir,b=(_Lo.xyz+_Size.xyz-eye)/dir;
    float3 mn=min(a,b),mx=max(a,b);
    float t=max(max(mn.x,mn.y),max(mn.z,0.));
    float last=min(min(mx.x,mx.y),min(mx.z,endT));
    float3 uvw=1./_Size.xyz;
    float time=max(0,_Sec);
    float3 C=0;
    float T=1.;
    float jitter=frac(52.982*.999*frac(dot(f.pos.xy,float2(.06711056,.00583715))));
    bool hot=_Gas>.5;
    float stepM=_Dx*.76;
    t+=stepM*jitter;
    if(_Sec>=0 && last>t) {
        [loop]for(int i=0;i<690;i++){
            if(t>=last || T<.006)break;
            float3 p=eye+t*dir;
            float3 uv=(p-_Lo.xyz)*uvw;
            float4 d=tex3Dlod(_Field,float4(uv,0));
            if(d.r<.00013 && (!hot||d.g<.09)){ t+=stepM*(hot?1.65:1.47); continue;}
            float dens=d.r;
            float3 col;
            float ext;
            [branch] if(hot){
                // Fine eddies follow the approximate dilation and translation of
                // the rising parcel. The full outline is defined by the solved grid.
                float age=time;
                float3 drift=float3(2.18*time,1.72+5.26*time,.65*time);
                float3 s=p-drift;
                float scale=1.0+.56*exp(-time*3.4);
                float3 q=s*scale;
                float3 coarse=noise3(q*.73);
                float3 mid=noise3(q*2.27+coarse*1.9);
                float3 small=noise3(q*5.48+mid*1.7+coarse*2.6);
                float3 ed=coarse+.57*mid+.36*small+.19*noise3(q*12.4+mid*2.8);
                float outer=1.-saturate(.68*d.r+.42*d.g);
                float3 nu=uv+ed*(.49+.29*outer)*uvw;
                d=tex3Dlod(_Field,float4(nu,0));
                float stateMix=saturate(.21+1.3*time);
                float hotMix=saturate(d.g*(1.087+stateMix*(.48*ed.y+.3*ed.z+.13*small.x)));
                dens=d.r*max(.18,1.+ed.x*.86+ed.y*.4+.29*small.y);
                float sun=saturate(.79*d.b+.24*d.a+.11*ed.z);
                float3 soot=lerp(float3(.045,.042,.043),float3(.42,.375,.33),sun);
                soot+=float3(.066,.081,.105)*d.a;
                // Warm scattering on cooler soot near the reacting core.
                float bake=smoothstep(.133,.4,d.g);
                soot+=float3(.243,.054,.008)*bake;
                float burn=smoothstep(.304,.49,hotMix);
                col=lerp(soot,blackbody(hotMix),burn);
                col+=float3(.77,.375,.067)*pow(saturate((hotMix-.34)*1.49),3.2);
                ext=dens*lerp(1.28,.73,burn)+smoothstep(.225,.63,hotMix)*.32;
            }else{
                // Whitewater: diffuse blue skylight, forward scattering and
                // direct solar attenuation from the same droplet field.
                float air=saturate(d.g/max(.0001,d.r));
                float3 l=(p-float3(2.5,-1.25,.65)*time)/_Scale;
                float fine=n(l*float3(4.7,1.6,4.7));
                float curl=n(l*.94)+fine*.56;
                float light=saturate(.83*d.b+.17*d.a);
                float3 shadow=float3(.377,.478,.591)+float3(.105,.115,.133)*d.a;
                col=lerp(shadow,float3(1.044,1.036,1.008),pow(light,.79));
                col+=.056*fine+.035*curl;
                col=lerp(col,float3(.892,.925,.964),.19*air);
                ext=dens*_Density*max(.25,1.+curl*(.7+.62*air));
            }
            float op=1.-exp(-ext*stepM);
            C+=T*op*col;
            T*=1.-op;
            t+=stepM;
        }
    }
    // Receive the shadow on opaque geometry, only where the sun ray can
    // traverse the box. This also keeps the surface attached in a high shot.
    float shadow=0;
    if(_Isolated<.5 && _Sec>=0 && T>.006 && endT<2400){
        float3 s0=(_Lo.xyz-scene)/_Sun.xyz,s1=(_Lo.xyz+_Size.xyz-scene)/_Sun.xyz;
        float3 smin=min(s0,s1),smax=max(s0,s1);
        float enter=max(max(smin.x,smin.y),max(0.,smin.z));
        float leave=min(min(smax.x,smax.y),smax.z);
        if(leave>enter) {
            float dd=(leave-enter)/36.;
            float tau=0;
            [loop]for(int k=0;k<36;k++){
                float3 loc=scene+_Sun.xyz*(enter+(k+.5)*dd);
                tau+=tex3Dlod(_Field,float4((loc-_Lo.xyz)*uvw,0)).r*dd;
                if(tau>6)break;
            }
            shadow=(1.-exp(-.57*tau))*(hot?.39:.33);
        }
    }
    if(!hot && _Sec>=0 && abs(scene.y)<2.45 && T>.004) {
        float2 p=scene.xz/_Scale;
        float r=length(p);
        if(r<33) {
            float u=time/sqrt(_Scale);
            float2 d=p/max(.1,r);
            float2 drift=p-d*(.71*u)*smoothstep(0.,2.+6.5*sqrt(u+.01),r);
            float rough=wash(drift,time);
            float2 def=float2(rough,noise3(float3(drift*.79,time*.26)).y);
            float ringR=2.2+6.2*sqrt(u+.007)+.71*u;
            float x=r-ringR+.72*rough+1.46*n(float3(d*4.55,.04*u));
            float4 wave=tex2Dlod(_ImpulseMap,float4((p+def*.42)/80.+.5,0,0));
            // A mild gravity ripple cannot entrain as much air as a steep breaker.
            float breaker=smoothstep(.042,.48,wave.a+.19*length(wave.gb))
                         *smoothstep(.05,.34,length(wave.gb)+.19*wave.a);
            float front=.68*exp(-x*x/(.65+.44*u))*smoothstep(-.31,.25,rough+.09);
            float foam=tex2Dlod(_Sea,float4((p+def*.73)/66.+.5,0,0)).r;
            float foot=smoothstep(0.,.13,u)*(1.-smoothstep(.66,3.9,u))*(1.-smoothstep(2.,4.8+5.1*sqrt(u+.01),r+rough));
            float trail=smoothstep(.0,.17,u)*exp(-.37*u)*(front+.38*saturate(-x*.38)*smoothstep(-.15,.26,rough));
            float A=(1.-exp(-.45*foam-foot*2.25-trail*2.1-1.31*breaker))*saturate(1.+.94*rough);
            A*=1.-smoothstep(28.,32.8,r);
            float3 col=lerp(float3(.62,.746,.81),float3(1.,1.,.985),saturate(.57+rough*.92));
            col*=1.-.66*shadow;
            C+=T*col*A; T*=1.-A;
        }
    }
    T*=1.-shadow;
    return float4(C,1.-T);
 }
 ENDCG
 }
}
}

