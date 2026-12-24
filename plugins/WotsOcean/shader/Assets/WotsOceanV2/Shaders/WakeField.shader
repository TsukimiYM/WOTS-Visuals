// Route A: only copies of Ceto ship decal corners and native alpha/mask UVs.
// The four positive optical depths accumulate in a linear floating-point RT.
Shader "WOTS/WakeField"
{
    Properties
    {
        [NoScaleOffset] Wots_WakeCurl ("Native 09 eddies", 2D) = "gray" {}
        [NoScaleOffset] Wots_NodeTex ("Native ship decal", 2D) = "black" {}
        [NoScaleOffset] Wots_NodeMask ("Native mask", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Name "WAKEFIELD"
            Cull Off ZTest Always ZWrite Off
            Blend One One
            BlendOp Add
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex WakeVert
            #pragma fragment WakeFrag
            #include "UnityCG.cginc"
            sampler2D Wots_NodeTex, Wots_NodeMask, Wots_WakeCurl;
            float3 Ceto_PosOffset;
            float4x4 Wots_WakeVP;
            struct Node { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 raw:TEXCOORD1;
                          float4 params:TEXCOORD2; float4 hull:TEXCOORD3; };
            struct Vary { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float4 params:TEXCOORD1;
                          float4 hull:TEXCOORD2; float2 sea:TEXCOORD3; };
            Vary WakeVert(Node n) {
                Vary o;
                if(n.params.y>.5 && n.params.y<1.5)
                    n.pos.xz+=n.hull.xy*(2*n.raw.y-1);
                float4 h=mul(Wots_WakeVP,float4(n.pos.xyz,1));
                o.pos=float4(2*h.x-h.w,h.w-2*h.y,.5*h.w,h.w);
                o.sea=n.pos.xz+Ceto_PosOffset.xz;
                o.uv=float4(n.uv,n.raw); o.params=n.params; o.hull=n.hull; return o;
            }
            float4 WakeFrag(Vary i):SV_Target {
                float2 uv=i.uv.xy, local=i.uv.zw;
                float coverage=tex2D(Wots_NodeTex,uv).a;
                // The ridge uses low-frequency native shape, not fine white flecks,
                // nor a radial disc invented inside the native rectangle.
                float smoothShape=tex2Dbias(Wots_NodeTex,float4(uv,0,3.5)).a;
                float mask=saturate(tex2D(Wots_NodeMask,local).a*i.params.w);
                float maskMode=i.hull.w;
                float k=(maskMode<.5)?1 : (maskMode>1.5 && maskMode<2.5)?1-mask:mask;
                float density=max(0,i.params.z)*k;
                float age=saturate(i.params.x), part=i.params.y;
                float edge=min(min(local.x,local.y),min(1-local.x,1-local.y));
                float soft=smoothstep(0,.045,edge);
                float opacity=saturate(coverage)*density;
                float gauze=saturate(.62*smoothShape+.38*coverage)*density*soft;
                if(part>1.5) { // Hull: gain is the small, speed-dependent CPU weight.
                    return float4(.52*opacity*soft,.50*gauze,0,.23*gauze);
                }
                if(part>.5 && part<1.5 && i.hull.z>0) {
                    // B3 at t = distance / local sample interval. A repeated
                    // one-sided propeller decal must not modulate the DC term.
                    // Use the original 09 curl asset in a continuous water frame.
                    // Its phase survives every quad boundary and floating origin.
                    float4 ed=tex2D(Wots_WakeCurl,i.sea*float2(.041,.033));
                    float2 spun=float2(.857*i.sea.x-.515*i.sea.y,.515*i.sea.x+.857*i.sea.y);
                    float4 foam=tex2D(Wots_WakeCurl,spun*float2(.115,.079)+.096*ed.rg);
                    float x0=2*local.x-1, u=abs(4*local.y-2);
                    float warp=.29*(ed.r-.5)+.16*(foam.g-.5);
                    float x=abs(x0+warp)*(1+.32*(ed.g-.5));
                    float side=1-smoothstep(.78,1,abs(x0));
                    float k3=max(0,2-u), k1=max(0,1-u);
                    float weight=(k3*k3*k3-4*k1*k1*k1)*(1.0/6.0)*i.hull.z*density;
                    float core=(1-smoothstep(.106,.72,x));
                    float rim=1-smoothstep(.12,.99,x);
                    float fibre=clamp(coverage-smoothShape,-.42,.42);
                    float hot=1-smoothstep(.014,.167,age);
                    float bloom=1-smoothstep(.034,.204,age);
                    float churn=lerp(.77,1.34,smoothstep(.27,.72,.52*ed.b+.48*foam.a));
                    float white=max(0,core*(2.72*hot*hot+.145*bloom)*churn+
                                  rim*(1.22*fibre+.068*coverage+.53*(foam.b-.5))*bloom);
                    float gas=(.86*core+1.14*rim+.075*smoothShape*rim)*
                              (1-smoothstep(.15,.96,age))*(1-.27*age);
                    gas*=.60+.48*ed.r+.32*foam.g;
                    return weight*side*float4(white,gas,0,.44*rim*(1-.55*age));
                }
                // The private map sums optical depth. A permanent white floor
                // on every expanding node turns the far wake into a grey sheet.
                // Use Ceto's existing alpha, age, footprint and UV exclusively.
                float prop=step(.5,part);
                float hot=1-smoothstep(.008,lerp(.135,.175,prop),age);
                float spray=1-smoothstep(.018,lerp(.185,.235,prop),age);
                float surface=opacity*soft*(lerp(.82,3.55,prop)*hot*hot+
                               lerp(.09,.17,prop)*spray*smoothstep(.38,.93,coverage));
                float dying=(1-smoothstep(.10,lerp(.46,.98,prop),age))*(1-.42*age);
                float plume=gauze*dying*lerp(.28,2.35,prop);
                float gap=smoothstep(1.0,1.13,max(abs(i.hull.x),abs(i.hull.y)));
                float ridge=part<.5?smoothShape*smoothShape*density*soft*gap*i.hull.z
                              *smoothstep(.035,.12,age)*(1-smoothstep(.15,.36,age)):0;
                float slick=gauze*(part>.5?.93:.26)*(.52+.48*smoothstep(.015,.22,age))*(1-smoothstep(.25,.65,age)*(1-prop));
                return float4(surface,plume,ridge,slick);
            }
            ENDCG
        }
    }
    FallBack Off
}
