#ifndef V2_SURFACE
#define V2_SURFACE
void OceanSurfTop(Input IN, inout SurfaceOutputOcean o)
{
    int insp = (int)(Wots_Inspect + 0.5);
    bool noCaps = (insp & 4) != 0;

    float3 P = IN.wPos.xyz;
    float4 st = WorldPosToProjectorSpace(P);
    OceanClip(st, P);
    float3 toEye = _WorldSpaceCameraPos - P;
    float dist = max(length(toEye), 0.0001);
    float3 V = toEye / dist;
    float4 screen = float4(IN.screenUV.xy / IN.screenUV.w, IN.grabUV.xy / IN.screenUV.w);
    SeaSample w = ReadSea(IN.texUV.xy, P, st, IN.rangeFade, IN.strain);

    // Keep optical and reflection normals facing the eye smoothly without sign flips.
    float3 N = normalize(w.N + V * max(0.001 - dot(w.N, V), 0.0));
    float3 R = normalize(w.reflN + V * max(0.004 - dot(w.reflN, V), 0.0));
    float3 dx = ddx(N), dy = ddy(N);
    float varN = min(0.045, 0.22 * (dot(dx, dx) + dot(dy, dy)));
    o.alpha2 = max(0.0008, (varN + w.variance + IN.screenUV.z) * (1.0 - 0.40 * w.slick));
    o.Normal = TangentSpaceNormal(N);
    o.reflN = R;
    o.broad = w.broad;
    o.crest = w.crest;
    o.ridge = w.ridge;
    o.window = 0;
    o.transmit = 0;
    o.bubbles = noCaps ? 0.0 : w.bubbles;
    o.wake = w.wake;
    o.ship = w.ship;
    o.blastFoam = w.blastFoam;
    o.impactFoam = w.impactFoam;
    o.wPos = P;
    // Crisp shattered sky reflection driven by high-frequency reflection normal R (not blurred broad!).
    o.sky = SkyRadiance(R, screen.xy, IN.rangeFade.w);
    o.glow = IN.texUV.w;
    o.sunScale = IN.grabUV.w;
    o.Alpha = 1;
    o.Emission = 0;
    o.edge = 1;
    o.edgeRGB = 0;

    float3 col = Ceto_DefaultOceanColor;
    float deep = 1;
    #ifdef CETO_UNDERWATER_ON
        // Terrain-only by default. Use the original ray for shoreline depth.
        float3 bottom;
        float2 depth = OceanDepth(screen.xy, P, IN.wPos.w, bottom);
        float2 metres = depth * Ceto_MaxDepthDist * 10;
        float range = max(metres.x, 0.48 * metres.y);
        float4 uv = DisortScreenUV(w.broad, screen, IN.wPos.w, dist, V);
        float3 shiftedBottom;
        float2 shifted = OceanDepth(uv.xy, P, IN.wPos.w, shiftedBottom) * Ceto_MaxDepthDist * 10;
        float trust = smoothstep(0.1, 3.8, range) * (1 - smoothstep(0.7, 3.4, abs(shifted.y - metres.y)));
        float2 hit = lerp(screen.zw, uv.zw, trust);
        float3 grab = tex2D(Ceto_RefractionGrab, hit).rgb;
        float3 caustics = CausticsFromAbove(screen.xy, float3(w.unmasked.x, 1, w.unmasked.y), P, bottom, dist);

        // Preserved N15 shallow/seabed transmission and 22 cm waterline edge fade.
        float rangeM = max(metres.x, 0.25 * metres.y);
        float path = max(metres.x, 0.45 * metres.y);
        float optical = rangeM / max(1, Wots_Clarity.w);
        float valid = smoothstep(0.002, 0.065, metres.y) * (1 - smoothstep(0.54, 1, optical));
        float shelf = smoothstep(3, 19, rangeM);
        float storm = smoothstep(0.28, 0.93, Wots_Sea);
        float3 nearT = exp(-Wots_Clarity.rgb * path) * lerp(0.90, 0.62, smoothstep(0.2, 12, rangeM));
        float3 bedT = float3(0.045, 0.24, 0.20) * exp(-1.42 * optical);
        float3 transmission = max(nearT, shelf * bedT) * valid * saturate(3.8 * Ceto_AboveRefractionIntensity) * (1 - 0.30 * storm);
        float y = dot(grab, float3(0.20, 0.62, 0.18));
        float3 bed = lerp(grab, lerp(grab, y, 0.22), shelf);
        o.window = float4(bed + caustics * 0.10, rangeM);
        o.transmit = transmission;
        deep = smoothstep(0.09, 0.74, optical);
        col = AddAboveInscatter(float3(0, 0, 0), 1);
        o.edge = max(EdgeFade(screen.xy, V, P, bottom), smoothstep(0, 0.22, metres.x));
        o.edgeRGB = tex2D(Ceto_RefractionGrab, screen.zw).rgb;
    #endif
    // At night, Night_Clear.txt sets aboveInscatter=(27,21,33) purple; rely fully on clean Wots_Deep.
    float deepMix = lerp(0.93, 1.0, saturate(Wots_Conditions.y));
    o.Albedo = lerp(col, Wots_Deep.rgb, deepMix);
    o.deep = deep;
}

void OceanFinalColor(Input IN, SurfaceOutputOcean o, inout fixed4 color)
{
    #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
        color.rgb = lerp(color.rgb, unity_FogColor.rgb, IN.texUV.z);
        float3 backdrop = tex2D(Ceto_RefractionGrab, IN.grabUV.xy / IN.screenUV.w).rgb;
        color.rgb = lerp(color.rgb, backdrop, IN.grabUV.z);
    #endif
    int viewMode = ((int)(Wots_Inspect + 0.5)) & 3;
    if (viewMode == 2) color.rgb = tex2D(Ceto_RefractionGrab, IN.grabUV.xy / IN.screenUV.w).rgb;
    else if (viewMode == 1)
    {
        #ifdef CETO_UNDERWATER_ON
            color.rgb = exp(-o.window.w * float3(0.105, 0.030, 0.014));
        #else
            color.rgb = float3(0.82, 0.13, 0.12);
        #endif
    }
}
#endif
