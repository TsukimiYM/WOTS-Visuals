Shader "NavalFX/LayeredCandidate/Plume" {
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
 // Common to every sample, including the three shadow probes.
 struct Field {
    float3 bend,ofs;
    float split,dissolve,roll,phase,tail,merge;
    float3 shape0,shape1,shape2,shape3,shape4;
 };
 Field prepareField(float3 ofs,float phase,float tail,float merge){
    Field s;
    s.ofs=ofs;s.phase=phase;s.tail=tail;s.merge=merge;
    float split=smoothstep(.118,.88,tail);
    s.split=split;s.dissolve=smoothstep(.12,.77,_TimeC2.y);
    s.bend=float3(.18*sin(32*_Shape.w),.17,.068);
    s.roll=1-exp(-2.6*tail);
    s.shape0=float3(1.26+.08*split,1.27+.05*split,3.42+.37*split);
    s.shape1=float3(1.57+.12*split,1.49+.31*split,4.04+.51*split);
    s.shape2=float3(2.18+1.16*split,2.22+1.58*split,5.72-.7*split);
    s.shape3=float3(1.98+.68*split,1.81+.77*split,4.64+1.24*split);
    s.shape4=float3(2.29+.55*split,2.39+.61*split,5.91+1.1*split);
    return s;
 }
 // Conservative support after the first octave. For the other three
 // displacements, xyz are in [-2.895,2.895]. Form the component-wise
 // closest point in their uncertainty box, not an approximate density.
 bool outside(float3 q,float3 center,float3 e,float3 scale,float pad){
    float3 v=max(abs(q-center)-e,0)*scale;
    float limit=1+scale.y*pad;
    return dot(v,v)>limit*limit;
 }
 bool emptyAt(float3 p,float3 trail,float4 a,Field s){
    // Bound argument roundoff for all 4096 authored seed values. Keep
    // the complete sampler under extreme external wind or coordinate input.
    if(any(abs(p)>16))return false;
    float amount=.66+.34*s.merge+.45*s.tail;
    float3 q=p+.075*a.xyz*float3(1,1,.31)*amount;
    q.z-=s.tail*(.068*q.y-.035*q.x);
    q.x-=.108*sin(_Shape.w*57+q.z*6)*s.merge;
    // .035*2.895 = .101325, Z also includes shear (<=.103).
    // The last sinusoid is .648-Lipschitz in Z. Include seed rounding.
    float3 e=float3(.137,.103,.043)*amount+float3(.004,.001,.001);
    // For h<=-.34 the folds weight is .16. The three remaining
    // octaves add <=.133*3.1 and fray <=.0175*2.895. Include max
    // positive entrainment and the exact dissolution subtraction.
    float upper=.16*max(0,.148*a.w+.465)+s.tail*(.088*a.z+.163)+.037*s.dissolve;
    // The hot shell survives outside the density support. Below -.82
    // its glow is <.000625. The two barrel offsets are bounded by
    // .019*1.55*2.895 and .024*2.895 even before the other octaves.
    // Cold body starts no lower than -.207, veil no lower than -.19.
    float pad=max(.342,(_Burn<1.02?.82:.212)+upper);
    if(_Burn<.38){
        float width=.068+.22*saturate(trail.z*1.38);
        float2 r=max(abs(float2(abs(trail.x)-_Shape.z,trail.y))-float2(.086,.070),0);
        if(dot(r,r)<12.25*width*width)return false; // jet*30 < .000145 otherwise
    }
    float split=s.split;
    return outside(q,float3(.04,.085,.720+.081*split),e,s.shape0.xyz,pad)
        && outside(q,float3(-.25,-.079,.455-.116*split),e,s.shape1.xyz,pad)
        && outside(q,float3(.19,-.055,.253),e,s.shape2.xyz,pad)
        && outside(q,float3(.49,.19,.574+.105*split),e,s.shape3.xyz,pad)
        && outside(q,float3(-.29,.43,.594+.074*split),e,s.shape4.xyz,pad);
 }
 float3 materialUV(inout float3 p,Field s){
    // Bend and roll the front in the same material coordinates used by heat and extinction.
    float split=s.split,dissolve=s.dissolve,tail=s.tail,merge=s.merge,phase=s.phase;
    float3 trail=p;
    float head=smoothstep(.34,.78,p.z);
    float differential=(head-.5)*split;
    p-=s.bend*differential;
    p-=_Drift*(trail.y+.55*differential)*float3(1,1,.32);
    float3 r=float3(p.xy,(p.z-.727)*3.12);
    float rho=length(r.xy);
    float spin=s.roll*exp(-3.7*((rho-.55)*(rho-.55)+r.z*r.z));
    p.xy+=r.xy*spin*r.z*.48;
    p.z-=.115*spin*(rho-.43);
    // Keep the fine eddies from stretching across the gap between lobes.
    float3 u=lerp(p,trail,.68*split)*float3(.24,.24,.77)+s.ofs;
    u.z+=.024*tail*dot(p.xy,p.xy);
    u.y+=.017*tail*sin(6.5*trail.z+phase);
    return u;
 }
 float finishSkin(float3 trail,float3 p,Field s,float3 u,float4 a,out float4 heat){
    float split=s.split,dissolve=s.dissolve,tail=s.tail,merge=s.merge,phase=s.phase;
    float3 g=u+.011*a.xyz;
    float4 b=ed(g.yzx*2.37+float3(.024*phase,0,.13));
    float4 c=ed(g.zxy*5.93+.024*b.yxz);
    float4 f=ed(g*15.3+.029*c.xyz);
    float3 q=p+(.075*a.xyz+.023*b.xyz+.009*c.xyz+.003*f.xyz)*float3(1,1,.31)*(.66+.34*merge+.45*tail);
    q.z-=tail*(.068*q.y-.035*q.x);
    q.x-=.108*sin(_Shape.w*57+q.z*6)*merge;
    float h=hull(q,float3(.04,.085,.720+.081*split),s.shape0);
    h=max(h,hull(q,float3(-.25,-.079,.455-.116*split),s.shape1));
    h=max(h,hull(q,float3(.19,-.055,.253),s.shape2));
    h=max(h,hull(q,float3(.49,.19,.574+.105*split),s.shape3));
    h=max(h,hull(q,float3(-.29,.43,.594+.074*split),s.shape4));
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
 float shadowProbe(float3 p,Field s){
    float3 trail=p;
    float3 u=materialUV(p,s);
    float4 unused;
    return finishSkin(trail,p,s,u,ed(u),unused);
 }
 sampler3D _Grid,_Pack;float4 _Weights; float _UseFile,_Mode;
 float sampleLayer(float3 uv){
  [branch] if(_UseFile>.5){
  float3 p=uv*float3(4.2,4.2,2.55)+float3(-2.1,-2.1,-.68);
  float split=smoothstep(.118,.88,_TimeC2.w);
  float diff=(smoothstep(.34,.78,p.z)-.5)*split;
  uv-=_Drift*(p.y+.55*diff)*float3(1./4.2,1./4.2,.32/2.55);
  return dot(tex3Dlod(_Pack,float4(uv,0)),_Weights)*4-2;}
  return tex3Dlod(_Grid,float4(uv,0)).r;
 }
 
 float _Guard;
 float3 gridUV(float3 p){return (p-float3(-2.1,-2.1,-.68))/float3(4.2,4.2,2.55);}
 // A classification hint only. In the transition region evaluate the original function.
 // When an estimated probe lies well beyond every saturation threshold, either representative
 // produces exactly the same normal/smoothstep. Guard is an empirical spatial safety margin.
 // No probe influences density, emission shape, jitter, depth, primary heat, or lifetime.
 float gated(float3 p,Field s,float low,float high,float role){
    float3 uv=gridUV(p);
    [branch]if(any(uv<.025)||any(uv>.975))return shadowProbe(p,s);
    float guard=_Guard+(role<.5?.02:0);float guess=sampleLayer(uv);
    // Mode 1 allows interpolation of medium/far probes only; mode 2 also allows near lighting.
    [branch]if((_Mode>.5 && role>.5)||_Mode>1.5)return guess;
    [branch]if(guess<low-guard)return -16;
    [branch]if(guess>high+guard)return 16;
    return shadowProbe(p,s);
 }
 float3 fire(float u){
    float3 c=lerp(float3(.15,.026,.008),float3(.735,.086,.005),smoothstep(.015,.36,u));
    c=lerp(c,float3(1.106,.405,.025),smoothstep(.26,.62,u));
    c=lerp(c,float3(1.22,.92,.13),smoothstep(.52,.87,u));
    return lerp(c,float3(1.2,1.105,.965),smoothstep(.87,1.395,u));
 }
 float _UseHull;float4 _HullMin[8],_HullMax[8];
 // Opaque/depth clipping remains on the exact original rays. Octagonal sections only reject transparent work.
 float4 slabInv(float4 q){return 1/(sign(q)*max(abs(q),1e-8)+(q==0)*1e-8);}
 float4 signedCross(float3 p){return float4(p.x,p.y,p.x+p.y,p.x-p.y);}
 void trimHull(float3 p,float3 dp,inout float first,inout float last){
  float4 o=signedCross(p);
  float4 ri=slabInv(signedCross(dp));float iz=1/(abs(dp.z)>1e-8?dp.z:(dp.z<0?-1e-8:1e-8));
  float lo=1e7,hi=-1e7;
  [unroll]for(int j=0;j<8;j++){
    float zl=-.46+j*.26375,zh=zl+.26375;
    float2 z=(float2(zl,zh)-p.z)*iz;
    float4 aa=(_HullMin[j]-o)*ri,bb=(_HullMax[j]-o)*ri;float4 a=min(aa,bb),b=max(aa,bb);
    float enter=max(first,max(min(z.x,z.y),max(max(a.x,a.y),max(a.z,a.w))));
    float leave=min(last,min(max(z.x,z.y),min(min(b.x,b.y),min(b.z,b.w))));
    if(enter<=leave){lo=min(lo,enter);hi=max(hi,leave);}
  }
  first=max(first,lo-1.01);last=min(last,hi+1.01);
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
    // Trim only work, never the original ray length, count, jitter or phase.
    // root and jet are both zero below rootStart. edge is exactly zero at 1.57.
    float rootStart=-.01-tail*.39, zMax=1.30+tail*.29;
    float radial2=2.44+_Shape.z*_Shape.z;
    float3 ext=float3(1.57,1.57,(zMax-rootStart)*.5);
    float3 rel=p-float3(0,0,(zMax+rootStart)*.5);
    // Pad against accumulated FP32 addition error. For parallel axes the
    // displacement caused by the replacement divisor is < 0.00004 in 323 steps.
    float3 inv=1/(sign(dp)*max(abs(dp),1e-7)+(dp==0)*1e-7);
    float3 ac=(-ext-.003-rel)*inv,bc=(ext+.003-rel)*inv;
    float3 enter=min(ac,bc),leave=max(ac,bc);
    float first=max(0,max(enter.x,max(enter.y,enter.z)));
    float last=min(count-1,min(leave.x,min(leave.y,leave.z)));
    [branch]if(_UseHull>.5)trimHull(p,dp,first,last);
    float2 xy=dp.xy;
    float closest=clamp(-dot(p.xy,xy)/max(dot(xy,xy),1e-14),first,last);
    float2 touch=p.xy+xy*closest;
    [branch] if(first>last || dot(touch,touch)>radial2+.016) return 0;
    int begin=(int)floor(first),stop=min(count,(int)ceil(last)+1);
    // Keep the exact recurrence even in the empty prefix. p+dp*begin can move
    // trilinear lookups across a texel boundary during small camera motions.
    [loop] for(int skip=0;skip<begin;skip++)p+=dp;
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
    Field field=prepareField(offset,phase,tail,merge);
    float mass=lerp(38,25,mixIn)*exp(-2.82*disperse);
    float jetPower=1-smoothstep(.082,.37,_Burn);
    float growth=smoothstep(.004,.056,t);
    float fade=smoothstep(.044,.396,age),neckFade=smoothstep(.095,.259,age);
    float3 sootLift=float3(.182,.211,.247)*smoothstep(.083,.65,age);
    [loop] for(int k=begin;k<stop;k++,p+=dp){
       float sea=bottom+dot(axisY,p-float3(0,0,.5));
       if(sea<0)continue;
       float z=p.z;
       [branch] if(z<rootStart || z>zMax || dot(p.xy,p.xy)>radial2 || max(abs(p.x),abs(p.y))>=1.57)continue;
       [branch] if(_Burn>=.38 && sampleLayer(gridUV(p)) < (_Burn>=1.02 ? -.212:-.82)-max(.28,_Guard))continue;
       float4 h;
       float3 bent=p;
       float3 uv=materialUV(bent,field);
       float4 octave=ed(uv);
       [branch] if(emptyAt(bent,p,octave,field))continue;
       float d=finishSkin(p,bent,field,uv,octave,h);
       float root=smoothstep(rootStart,.095-tail*.22,z);
       float edge=1-smoothstep(1.32,1.57,max(abs(p.x),abs(p.y)));
       edge*=1-smoothstep(.70+tail*.19,_Shape.y,abs(p.z-.5));
       float jet=0;
       [branch] if(jetPower>0){
          float jetWidth=.068+.22*saturate(z*1.38);
          float2 barrel=float2(abs(p.x+.019*h.w)-_Shape.z,p.y+.024*h.z);
          jet=exp(-dot(barrel,barrel)/(jetWidth*jetWidth))*smoothstep(-.009,.016,z)*(1-smoothstep(.44,.87,z))*jetPower;
       }
       float body=smoothstep(-.013-.18*late-.014*mixIn,.043+.26*late+.021*mixIn,d);
       float veil=smoothstep(-.19,.028,d);
       float lee=1-smoothstep(.26,.72,z);
       float bridge=exp(-36*(z-.498)*(z-.498));
       float thin=1-(.82*lee+.14)*fade;
       thin*=1-.91*bridge*neckFade;
       float mist=veil*(.27+.47*mixIn+.68*tail)*(1-.76*late);
       float cloud=(body*mass+mist)*root*thin*growth;
       float density=(cloud*_TimeC2.z+jet*30)*edge*saturate(sea/(_World.y*.65));
       float glow=exp(9*min(d,0))*root*edge*hot;
       if(density+glow<.001)continue;
       float3 radiance=0;
       [branch] if(density>.002){
          [branch] if(jet>=1./2.7){radiance=float3(1.42,1.22,.97);}else{
          float nearD=gated(p+sun*.048,field,min(-.04,d-(1-.29)/8.8),max(.056,d+.29/8.8),0);
          float midD=gated(p+sun*.168,field,-.06,.07,1);
          float farD=gated(p+sun*.434,field,-.105,.08,2);
          float normal=saturate(.29+8.8*(d-nearD));
          float lit=exp(-_TimeC2.z*(.78*smoothstep(-.04,.056,nearD)+.98*smoothstep(-.06,.07,midD)+1.27*smoothstep(-.105,.08,farD)));
          float shade=.037+.072*saturate(.48+p.y*.54)+.147*normal+(.178+.465*normal)*lit+.084*saturate(.52+h.y)+.055*saturate(.5+h.x);
          float3 soot=lerp(float3(.031,.023,.026),float3(.498,.46,.433),shade);
          soot+=sootLift;
          // For RGBA8 ed(), |h.x|<=2.047, |h.y|<=6.79, |h.z|<=2.895
          // and d<2.34. At Burn>=3.4 emission is zero and smoke is exactly one.
          radiance=soot;
          [branch] if(_Burn<3.4){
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
       }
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

