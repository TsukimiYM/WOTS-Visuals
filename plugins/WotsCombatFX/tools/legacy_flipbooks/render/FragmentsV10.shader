Shader "NavalFX/V10Debris" {
 SubShader {
  Tags {"Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   ZWrite Off ZTest LEqual Cull Off Blend One OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 5.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma only_renderers d3d11
   #include "UnityCG.cginc"
   StructuredBuffer<float4> _Tracks;
   sampler3D _Field;
   float4 _Lo,_Size,_Origin,_Eye,_Right,_Up;
   float _Sec,_Scale;
   struct vf {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 col:COLOR0;};
   vf vert(appdata_base v){
     vf o;
     o.pos=float4(2,2,2,1);o.uv=v.texcoord.xy;o.col=0;
     uint id=(uint)v.vertex.x;
     float4 p=_Tracks[id*3],b=_Tracks[id*3+1],c=_Tracks[id*3+2];
     float t=_Sec-p.w;
     if(t<0 || _Sec>=c.x || c.z==2 || c.y==0)return o;
     float u=t/(c.x-p.w);
     float3 air=float3(2.5,-9.81/b.w,.65);
     float3 speed=air+(b.xyz-air)*exp(-b.w*t);
     float3 center=p.xyz+air*t+(b.xyz-air)*(1-exp(-b.w*t))/b.w;
     float3 ray=normalize(_Eye.xyz-center);
     float3 dir=speed-ray*dot(ray,speed)+_Up.xyz*.00001;
     float hash=frac(52.982*frac(float(id)*.000329193));
     float rad=(.018+.043*hash*hash)*_Scale;
     float len=length(dir)*.009+rad;
     float transmission=1;
     float3 duv=1./_Size.xyz;
     float3 rgb=1;
     float alpha;
     bool hot=c.z>3;
     float3 coord=(center-_Lo.xyz)*duv;
     float4 d=tex3Dlod(_Field,float4(coord,0));
     // Self-occlude through the illuminated volume along the line of sight.
     [unroll]for(int j=0;j<9;j++){
        float ds=(.4+.55*j)*_Scale;
        coord+=ray*ds*duv;
        float2 l=tex3Dlod(_Field,float4(coord,0)).rg;
        transmission*=exp(-ds*(l.x*.74+(hot?.46*l.y:0)));
     }
     if(hot){
        float fire=1-smoothstep(.13,.98,u);
        rad=c.y*(c.z>4.5?.074:.04);
        len=length(dir)*.010+rad;
        if(c.z>4.5){
            rgb=float3(.093,.078,.072)+float3(.66,.19,.024)*exp(-_Sec*3.2);alpha=.76*(1-smoothstep(.8,1.,u));
        }else{
            rgb=lerp(float3(.52,.067,.002),float3(1.8,.93,.26),fire);
            alpha=.96*fire;
        }
     }else{
        float occ=saturate(.48*d.b+.25*d.a+.27);
        rgb=lerp(float3(.64,.733,.82),float3(1.08,1.08,1.06),occ);
        alpha=(.14+.32*hash)*smoothstep(0,.08,t)*saturate((c.x-_Sec)*18);
     }
     float3 tangent=normalize(dir);
     float3 q=center+tangent*len*o.uv.y+cross(tangent,ray)*rad*o.uv.x;
     o.pos=UnityWorldToClipPos(_Origin.xyz+q*.1);
     o.col=float4(rgb,alpha*transmission);
     return o;
   }
   float4 frag(vf f):SV_Target{
       float a=f.col.a*saturate(1.-dot(f.uv,f.uv));
       return float4(f.col.rgb*a,a);
   }
   ENDCG
  }
 }
}


