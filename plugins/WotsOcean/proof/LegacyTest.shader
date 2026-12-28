// Offline proxy only. Simple soft mask, deliberately not a game decal.
Shader "Hidden/WOTS/LegacyTest" {
SubShader { Pass {
Cull Off ZTest Always ZWrite Off
CGPROGRAM
#pragma target 5.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float4x4 _VP;
float _Fade;
struct Vary {float4 pos:SV_POSITION; float2 xy:TEXCOORD0;};
Vary vert(float4 pos:POSITION) {
    Vary o;
    float4 p=mul(_VP,mul(unity_ObjectToWorld,pos));
    o.pos=float4(2*p.x-p.w,p.w-2*p.y,.5*p.w,p.w);
    o.xy=pos.xz*2;
    return o;
}
float4 frag(Vary i):SV_Target {
    float2 q=i.xy;
    float noise=.052*sin(q.x*13+q.y*9)+.041*cos(q.y*16-q.x*11)+.03*sin(23*q.x-32*q.y);
    float fill=1-smoothstep(.47,.97,length(q)+noise);
    return float4(fill*_Fade,0,0,0);
}
ENDCG
} }
FallBack Off
}
