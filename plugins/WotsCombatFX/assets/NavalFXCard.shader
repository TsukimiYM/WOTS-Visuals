Shader "Tsukimi/NavalFX/StraightAlpha" {
    Properties { _MainTex ("V9 sheet", 2D) = "white" {} }
    SubShader {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass {
            Cull Back ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            sampler2D _MainTex;
            fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex,i.uv); }
            ENDCG
        }
    }
    Fallback Off
}