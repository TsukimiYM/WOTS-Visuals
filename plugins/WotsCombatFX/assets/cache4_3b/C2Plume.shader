Shader "NavalFX/Cache4_3b/Plume" {
 Properties { _Eddy("Flow", 3D) = "white" {} }
 SubShader {
 Tags {"Queue"="Transparent+12" "RenderType"="Transparent" "DisableBatching"="True"}
 Pass {
 Cull Front ZTest Always ZWrite Off Blend One OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 4.0
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler3D _Eddy;
 UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
 float4 _Shape,_TimeC2,_World;
 float _Steps, _Burn;
 struct Vertex {float4 pos:SV_POSITION; float3 local:TEXCOORD0; float4 proj:TEXCOORD1;};
 Vertex vert(float4 v:POSITION){
   Vertex o;o.pos=UnityObjectToClipPos(v);o.local=v.xyz;o.proj=ComputeScreenPos(o.pos);return o;
 }
 float3 _KeyC4, _Drift;
 // The fourth channel is metric distance to overlapping spheres in the tile.
 float4 ed(float3 p){return (tex3Dlod(_Eddy,float4(p,0))-.5)*float4(5.79,5.79,5.79,6.2);}
 float hull(float3 q,float3 c,float3 scale){
    float3 v=(q-c)*scale;return (1-length(v))/scale.y;
 }
 float skin(float3 p,float3 ofs,float phase,float tail,float merge,out float4 heat){
    // Bend and roll the front in the same material coordinates used by heat and extinction.
    float split=smoothstep(.118,.88,tail);
    float dissolve=smoothstep(.12,.77,_TimeC2.y);
    float3 trail=p;
    float head=smoothstep(.34,.78,p.z);
    float differential=(head-.5)*split;
    p-=float3(.18*sin(32*_Shape.w),.17,.068)*differential;
    p-=_Drift*(trail.y+.55*differential)*float3(1,1,.32);
    float3 r=float3(p.xy,(p.z-.727)*3.12);
    float rho=length(r.xy);
    float spin=(1-exp(-2.6*tail))*exp(-3.7*((rho-.55)*(rho-.55)+r.z*r.z));
    p.xy+=r.xy*spin*r.z*.48;
    p.z-=.115*spin*(rho-.43);
    // Keep the fine eddies from stretching across the gap between lobes.
    float3 u=lerp(p,trail,.68*split)*float3(.24,.24,.77)+ofs;
    u.z+=.024*tail*dot(p.xy,p.xy);
    u.y+=.017*tail*sin(6.5*trail.z+phase);
    float4 a=ed(u);
    float3 g=u+.011*a.xyz;
    float4 b=ed(g.yzx*2.37+float3(.024*phase,0,.13));
    float4 c=ed(g.zxy*5.93+.024*b.yxz);
    float4 f=ed(g*15.3+.029*c.xyz);
    float3 q=p+(.075*a.xyz+.023*b.xyz+.009*c.xyz+.003*f.xyz)*float3(1,1,.31)*(.66+.34*merge+.45*tail);
    q.z-=tail*(.068*q.y-.035*q.x);
    q.x-=.108*sin(_Shape.w*57+q.z*6)*merge;
    float h=hull(q,float3(.04,.085,.720+.081*split),float3(1.26+.08*split,1.27+.05*split,3.42+.37*split));
    h=max(h,hull(q,float3(-.25,-.079,.455-.116*split),float3(1.57+.12*split,1.49+.31*split,4.04+.51*split)));
    h=max(h,hull(q,float3(.19,-.055,.253),float3(2.18+1.16*split,2.22+1.58*split,5.72-.7*split)));
    h=max(h,hull(q,float3(.49,.19,.574+.105*split),float3(1.98+.68*split,1.81+.77*split,4.64+1.24*split)));
    h=max(h,hull(q,float3(-.29,.43,.594+.074*split),float3(2.29+.55*split,2.39+.61*split,5.91+1.1*split)));
    float folds=.148*a.w+.078*b.w+.037*c.w+.018*f.w;
    float fray=.0085*f.z+.009*c.x-.006*abs(f.x);
    // Limit disconnected islands beyond the large rolling front.
    folds=(folds+fray)*(1-.84*smoothstep(.117,.34,-h));
    heat=float4(.258*a.x+.165*b.z+.166*c.y+.118*f.z,
                a.w*.59+b.w*.78+c.w*.5+f.w*.32,a.y,.52*b.x+.57*c.z+.46*f.y);
    // The throat is stretched and mixed away sooner than the leading cap.
    float neck=exp(-49*(trail.z-.499)*(trail.z-.499));
    float entrain=.088*tail*a.z+.056*tail*b.y+.07*dissolve*c.x;
    return h+folds*(.55+.45*merge)+entrain-.205*split*neck-.167*dissolve;
 }
 float3 fire(float u){
    float3 c=lerp(float3(.15,.026,.008),float3(.735,.086,.005),smoothstep(.015,.36,u));
    c=lerp(c,float3(1.106,.405,.025),smoothstep(.26,.62,u));
    c=lerp(c,float3(1.22,.92,.13),smoothstep(.52,.87,u));
    return lerp(c,float3(1.2,1.105,.965),smoothstep(.87,1.395,u));
 }
 float4 frag(Vertex i):SV_Target{
    float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
    float3 ray=i.local-eye;
    float3 a=(-.5-eye)/(ray+1e-8),b=(.5-eye)/(ray+1e-8);
    float3 entry=min(a,b);
    float lo=max(0,max(entry.x,max(entry.y,entry.z)));
    float back=-UnityObjectToViewPos(float4(i.local,1)).z;
    float opaque=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.proj)));
    float hi=min(1,opaque/max(.00001,back));
    clip(hi-lo-.000001);
    float3 stretch=float3(_Shape.xx,_Shape.y)*2;
    float3 p=(eye+ray*lo)*stretch+float3(0,0,.5);
    float3 seg=ray*stretch*(hi-lo);
    float travel=length(seg*float3(1,1,3.1));
    float t=_TimeC2.x,age=_TimeC2.y,tail=_TimeC2.w,seed=_Shape.w;
    float late=smoothstep(.087,.59,age);
    float steps=_Steps*(1-.64*late);
    int count=(int)clamp(ceil(travel*steps*.34),10,steps*1.55);
    float3 dp=seg/count;
    float dl=travel/count;
    float jitter=.405+.19*frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
    p+=dp*jitter;
    float merge=smoothstep(0,.13,t);
    float phase=log(1+3*t);
    float3 offset=float3(seed,.47*seed-.040*phase,seed*1.79-.042*phase);
    float hot=1-smoothstep(.28,1.01,_Burn);
    float mixIn=smoothstep(.23,.90,t);
    float disperse=smoothstep(.078,.47,age);
    float3 total=0;float trans=1;
    float3 axisY=unity_ObjectToWorld[1].xyz/stretch;
    float bottom=unity_ObjectToWorld[1].w-_World.x;
    float3 sun=normalize(_KeyC4.xyz+1e-6)*float3(1,1,.322);
    [loop] for(int k=0;k<count;k++,p+=dp){
       float sea=bottom+dot(axisY,p-float3(0,0,.5));
       if(sea<0)continue;
       float z=p.z;
       if(z<-.04-tail*.43 || z>1.30+tail*.29 || dot(p.xy,p.xy)>2.44+_Shape.z*_Shape.z)continue;
       float4 h;
       float d=skin(p,offset,phase,tail,merge,h);
       float root=smoothstep(-.01-tail*.39,.095-tail*.22,z);
       float edge=1-smoothstep(1.32,1.57,max(abs(p.x),abs(p.y)));
       edge*=1-smoothstep(.70+tail*.19,_Shape.y,abs(p.z-.5));
       float jetWidth=.068+.22*saturate(z*1.38);
       float2 barrel=float2(abs(p.x+.019*h.w)-_Shape.z,p.y+.024*h.z);
       float jet=exp(-dot(barrel,barrel)/(jetWidth*jetWidth))*smoothstep(-.009,.016,z)*(1-smoothstep(.44,.87,z))*(1-smoothstep(.082,.37,_Burn));
       float body=smoothstep(-.013-.18*late-.014*mixIn,.043+.26*late+.021*mixIn,d);
       float veil=smoothstep(-.19,.028,d);
       float lee=1-smoothstep(.26,.72,z);
       float bridge=exp(-36*(z-.498)*(z-.498));
       float thin=1-(.82*lee+.14)*smoothstep(.044,.396,age);
       thin*=1-.91*bridge*smoothstep(.095,.259,age);
       float mass=lerp(38,25,mixIn)*exp(-2.82*disperse);
       float mist=veil*(.27+.47*mixIn+.68*tail)*(1-.76*late);
       float cloud=(body*mass+mist)*root*thin*smoothstep(.004,.056,t);
       float density=(cloud*_TimeC2.z+jet*30)*edge*saturate(sea/(_World.y*.65));
       float glow=exp(9*min(d,0))*root*edge*hot;
       if(density+glow<.001)continue;
       float3 radiance=0;
       if(density>.002){
          float4 temp;
          float nearD=skin(p+sun*.048,offset,phase,tail,merge,temp);
          float midD=skin(p+sun*.168,offset,phase,tail,merge,temp);
          float farD=skin(p+sun*.434,offset,phase,tail,merge,temp);
          float normal=saturate(.29+8.8*(d-nearD));
          float lit=exp(-_TimeC2.z*(.78*smoothstep(-.04,.056,nearD)+.98*smoothstep(-.06,.07,midD)+1.27*smoothstep(-.105,.08,farD)));
          float shade=.037+.072*saturate(.48+p.y*.54)+.147*normal+(.178+.465*normal)*lit+.084*saturate(.52+h.y)+.055*saturate(.5+h.x);
          float3 soot=lerp(float3(.031,.023,.026),float3(.498,.46,.433),shade);
          soot+=float3(.182,.211,.247)*smoothstep(.083,.65,age);
          // A material parcel first loses its yellow core, then glows red through soot.
          // Front, bridge and muzzle trail each carry their own cooling delay.
          float centre=smoothstep(.09,.68,z);
          float cooling=_Burn+.207*(1-centre)*smoothstep(.10,.42,_Burn)
                      +.095*h.y-.09*h.x-.045*h.z-.22*min(d,.32);
          float flame=1.09-.29*smoothstep(.055,.43,cooling)
                         -.694*smoothstep(.28,.865,cooling);
          float wrinkle=.346*h.x-.13*h.y+.079*h.w+.076*(normal-.5);
          float incandescence=1-smoothstep(.53,1.22,cooling);
          float temperature=max(0,flame+wrinkle*(1-.504*smoothstep(.23,.90,_Burn))+.67*(d-.08));
          float3 emission=fire(temperature)*incandescence;
          float red= (1-smoothstep(.74,1.26,cooling))*smoothstep(.44,.89,_Burn);
          emission+=float3(.54,.009,.002)*red*saturate(.66+.29*h.x+.55*d);
          float smoke=smoothstep(.29,.86,cooling+.114*h.y-.19*d);
          float transmit=exp(-smoke*max(.06,1.13-.96*saturate(5.8*d)+.45*h.y));
          float3 ember=float3(.146,.034,.008)*incandescence*(.31+.69*smoke);
          float3 reflected=soot*(.08+.92*smoke)+ember;
          radiance=reflected+transmit*emission;
          radiance=lerp(radiance,float3(1.42,1.22,.97),saturate(2.7*jet));
       }
       float opacity=1-exp(-dl*density);
       total+=trans*(radiance*opacity+float3(1,.38,.068)*glow*dl*.22);
       trans*=1-opacity;
       if(trans<.007)break;
    }
    return float4(total,1-trans);
 }
 ENDCG
 }
 }
}

