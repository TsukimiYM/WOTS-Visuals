#ifndef V2_WATERIMPACT
#define V2_WATERIMPACT

// Analytical documentary-realism ordnance water impacts (shells, bombs, rockets, depth charges).
// Sea-space coordinates (worldXZ + Ceto_PosOffset.xz) stay invariant across FloatingOrigin rebases,
// pause, and time compression. Uses shared WotsOcean Lace/Froth fabric with zero extra samplers.

// Pure-visual capped crater/dome + dispersive gravity-wave ring displacement (vertex stage).
// Strictly capped (<= 65 cm); never touches CPU buoyancy or gameplay.
float EvaluateImpactDisplacement(float2 seaPos, float storm)
{
    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    return (Wots_ImpactPos[0].w + seaPos.x + storm) * 0.0;
    #else
    int count = (int)(Wots_ImpactCount + 0.5);
    if (count <= 0) return 0.0;
    float seaQuiet = 1.0 - 0.50 * storm;
    float dh = 0.0;
    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float strength = Wots_ImpactData[i].x;
        float t = Wots_ImpactPos[i].w;
        float life = max(1.0, Wots_ImpactData[i].y);
        if (strength <= 0.005 || t < 0.0 || t >= life) continue;

        float2 origin = Wots_ImpactPos[i].xy;
        float r0 = max(0.22, Wots_ImpactPos[i].z);
        float tSq = sqrt(max(1e-5, t));
        float t66 = tSq * (0.76 + 0.24 * tSq);
        float rFront = r0 * (0.58 + 2.05 * t66);
        float rMax = rFront + 1.8 * r0 + 1.0;
        float2 d = seaPos - origin;
        float r2 = dot(d, d);
        if (r2 > rMax * rMax) continue;

        float r = sqrt(r2 + 1e-4);
        float isDepthCharge = Wots_ImpactDir[i].w;

        // Phase A: initial impact crater + raised rim (shells/bombs) or upwelling dome (depth charge).
        float hCore = 0.0;
        if (t < 1.6)
        {
            float u = r / r0;
            if (isDepthCharge > 0.5)
            {
                float domeT = smoothstep(0.0, 0.24, t) * exp(-t * 1.45);
                hCore = 0.044 * strength * domeT * exp(-u * u * 1.55);
            }
            else
            {
                float cratT = smoothstep(0.0, 0.045, t) * exp(-t * 3.1);
                float rimT = smoothstep(0.03, 0.14, t) * exp(-t * 2.1);
                float crater = -0.056 * cratT * exp(-u * u * 3.6);
                float rimD = (u - 0.86) / 0.36;
                float rim = 0.032 * rimT * exp(-rimD * rimD);
                hCore = (crater + rim) * strength;
            }
        }

        // Phase B: expanding dispersive concentric gravity-wave ring train.
        float hWave = 0.0;
        float waveLife = clamp(2.8 + 2.4 * r0, 3.0, 9.5);
        if (t < waveLife)
        {
            float bandW = r0 * (0.55 + 0.38 * tSq) + 0.35;
            float diff = (r - rFront) / bandW;
            float pkt = exp(-diff * diff * (diff > 0.0 ? 2.2 : 0.52));
            if (pkt > 0.005)
            {
                float lambda = clamp(r0 * (0.52 + 0.22 * tSq), 0.42, 2.35);
                float k = 6.2831853 / lambda;
                float env = smoothstep(0.04, 0.28, t) * exp(-t / (0.48 * waveLife)) * (1.0 - smoothstep(0.68, 1.0, t / waveLife));
                hWave = 0.024 * strength * env * pkt * cos(k * (r - rFront));
            }
        }

        dh += (hCore + hWave) * seaQuiet;
    }
    return clamp(dh, -0.065, 0.048);
    #endif
}

struct ImpactSurface
{
    float2 slope;
    float2 foam;   // x = crisp world-space lacy surface foam, y = deep subsurface microbubble boil
    float slick;
    float rough;
};

// Fragment-stage dispersive concentric wave rings + column-collapse secondary ripple +
// unified WotsOcean two-layer impact foam (reuses live ocean wave fields + single crisp Lace tap).
ImpactSurface EvaluateImpactSurface(float2 seaPos, float footprint, float storm,
                                    float crest, float yarn, float eddy, float fragment,
                                    float4 waveNoise, float3 fineNoise)
{
    ImpactSurface o;
    o.slope = 0.0;
    o.foam = 0.0;
    o.slick = 0.0;
    o.rough = 0.0;

    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    o.slope = (seaPos + Wots_ImpactPos[0].xy) * 0.0;
    o.foam = float2(yarn, eddy) * 0.0;
    o.slick = (crest + fragment + footprint + storm + waveNoise.x + fineNoise.x) * 0.0;
    o.rough = 0.0;
    return o;
    #else
    int count = (int)(Wots_ImpactCount + 0.5);
    if (count <= 0) return o;

    float seaQuiet = 1.0 - 0.46 * storm;
    float laceLod = lerp(0.14, 1.02, smoothstep(0.18, 1.65, footprint));
    float2 windVel = Wots_WindTime.xy * Wots_BlastParams.y;
    float2 foldsRG = waveNoise.xy;

    float surfaceAcc = 0.0;
    float plumeAcc = 0.0;
    float slickAcc = 0.0;

    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float strength = Wots_ImpactData[i].x;
        float t = Wots_ImpactPos[i].w;
        float life = max(1.0, Wots_ImpactData[i].y);
        if (strength <= 0.005 || t < 0.0 || t >= life) continue;

        float2 origin = Wots_ImpactPos[i].xy;
        float r0 = max(0.22, Wots_ImpactPos[i].z);
        float seed = Wots_ImpactData[i].w;
        float isDepthCharge = Wots_ImpactDir[i].w;
        float2 inDir = Wots_ImpactDir[i].xy;
        float oblique = saturate(Wots_ImpactDir[i].z);

        float tSq = sqrt(max(1e-5, t));
        float t66 = tSq * (0.76 + 0.24 * tSq);
        float rFront = r0 * (0.58 + 2.05 * t66);
        float2 windShift = windVel * (t * 0.72);
        float rBoilMax = r0 * (isDepthCharge > 0.5 ? 2.65 : 2.10) + 0.45 * tSq + 0.8;
        float rMax = max(rFront + 1.8 * r0 + 1.2, rBoilMax + length(windShift) + 0.6);

        float2 d = seaPos - origin;
        float r2 = dot(d, d);
        if (r2 > rMax * rMax) continue;

        float r = sqrt(r2 + 1e-4);
        float2 rHat = d / r;

        // Seed-rotated projection of live ocean wave/eddy fields (zero texture reads, physically coupled!).
        float angS = seed * 6.2831853;
        float2 sc = float2(cos(angS), sin(angS));
        float wP0 = clamp(dot(waveNoise.zw, sc) * 0.14 + dot(foldsRG, sc.yx) * 0.06, -0.35, 0.35);
        float wP1 = clamp(dot(fineNoise.xy, sc) * 0.45 + fineNoise.z * 0.08, -0.35, 0.35);

        // 1. Expanding concentric dispersive gravity-wave ring train + secondary column-collapse ripple.
        float waveLife = clamp(2.8 + 2.4 * r0, 3.0, 9.5);
        if (t < waveLife)
        {
            float rOrg = r * (1.0 + 0.18 * wP0 + 0.10 * wP1);

            if (t < 1.5 && r < r0 * 2.2)
            {
                float u = rOrg / r0;
                if (isDepthCharge > 0.5)
                {
                    float domeT = smoothstep(0.0, 0.22, t) * exp(-t * 1.45) * seaQuiet;
                    o.slope += rHat * (-0.26 * strength * domeT * u * exp(-u * u * 1.55));
                }
                else
                {
                    float cratT = smoothstep(0.0, 0.045, t) * exp(-t * 3.0) * seaQuiet;
                    float rimT = smoothstep(0.03, 0.14, t) * exp(-t * 2.0) * seaQuiet;
                    float rimD = (u - 0.86) / 0.36;
                    float sCore = (0.28 * cratT * u * exp(-u * u * 3.5) - 0.22 * rimT * rimD * exp(-rimD * rimD)) * strength;
                    o.slope += rHat * sCore;
                }
            }

            // Primary expanding gravity wave packet (2-3 crisp damped concentric crests).
            float bandW = r0 * (0.55 + 0.38 * tSq) + 0.35;
            float diff = (rOrg - rFront) / bandW;
            float pkt = exp(-diff * diff * (diff > 0.0 ? 2.2 : 0.52));
            if (pkt > 0.005)
            {
                float lambda = clamp(r0 * (0.52 + 0.22 * tSq), 0.42, 2.35);
                float dispScale = 1.0 + 0.32 * saturate(-diff * 0.65);
                float k = (6.2831853 / lambda) * dispScale;
                float env = smoothstep(0.03, 0.22, t) * exp(-t / (0.46 * waveLife)) * (1.0 - smoothstep(0.68, 1.0, t / waveLife));
                float amp = clamp(0.18 + 0.08 * r0, 0.18, 0.32) * strength * env * pkt * seaQuiet * (0.85 + 0.42 * wP0);
                o.slope += rHat * (-amp * sin(k * (rOrg - rFront)));
                o.rough += pkt * env * strength * 0.016;
            }

            // Secondary column-collapse fallback ripple (t > 0.50s for shells/bombs).
            if (isDepthCharge < 0.5 && t > 0.50 && t < waveLife * 0.85)
            {
                float t2 = t - 0.50;
                float t2Sq = sqrt(max(1e-5, t2));
                float rFall = r0 * (0.90 + 1.25 * (t2Sq * (0.78 + 0.22 * t2Sq)));
                float wFall = r0 * (0.36 + 0.22 * t2Sq) + 0.24;
                float d2 = (rOrg - rFall) / wFall;
                float p2 = exp(-d2 * d2 * 1.35);
                if (p2 > 0.008)
                {
                    float k2 = 6.2831853 / clamp(r0 * 0.42, 0.36, 1.45);
                    float env2 = smoothstep(0.0, 0.22, t2) * exp(-t2 * 0.85);
                    o.slope += rHat * (-0.14 * strength * env2 * p2 * sin(k2 * (rOrg - rFall)) * seaQuiet);
                    o.rough += p2 * env2 * strength * 0.014;
                }
            }
        }

        // 2. Unified WotsOcean Two-Layer Impact Boil (wind-drifted subsurface bubble plume + crisp lacy surface web).
        float2 dBoil = (seaPos - windShift) - origin;
        float obWeight = oblique * (1.0 - isDepthCharge) * exp(-t * 0.45);
        float2 inSide = float2(-inDir.y, inDir.x);
        float2 dEllip = float2(dot(dBoil, inDir) / (1.0 + 0.32 * obWeight) - 0.14 * r0 * obWeight,
                               dot(dBoil, inSide) / (1.0 - 0.10 * obWeight));
        float rBoil = sqrt(dot(dEllip, dEllip) + 1e-4);

        float bloom = 1.0 - exp(-t * (isDepthCharge > 0.5 ? 1.45 : 1.15));
        float rPatch = r0 * (isDepthCharge > 0.5
            ? (0.85 + 1.05 * bloom + 0.14 * tSq)
            : (0.58 + 0.72 * bloom + 0.10 * tSq));

        if (rBoil < rPatch * 1.65)
        {
            float lifeRem = 1.0 - saturate(t / life);
            float uBoil = rBoil / max(0.18, rPatch);

            // Single crisp world-space Lace tap advected with wind + smooth radial boil expansion (zero center pinch!).
            float2 boilPos = seaPos - windShift;
            float2 bDir = dBoil * rsqrt(max(1e-4, dot(dBoil, dBoil)));
            float spreadFade = smoothstep(0.0, 0.55 * r0, rBoil);
            float2 advPos = boilPos - bDir * (r0 * 0.28 * (1.0 - exp(-t * 1.4)) * spreadFade) + 0.08 * foldsRG;
            float2 laceUV = advPos * 0.165 + seed * 2.1;
            #if defined(SHADER_API_D3D11)
                float lTex = Ceto_FoamTexture0.SampleLevel(samplerCeto_FoamTexture0, laceUV, laceLod).a;
            #else
                float lTex = tex2Dlod(Ceto_FoamTexture0, float4(laceUV, 0.0, laceLod)).a;
            #endif
            float impactYarn = saturate(lerp(0.42 + 1.18 * (lTex - 0.39), yarn, 0.40));
            float turb = saturate(0.50 + 0.70 * wP0 + 0.52 * wP1 + 0.24 * (fragment - 0.5));
            float impactEddy = saturate(0.50 + 0.48 * (impactYarn - 0.42) + 0.22 * (turb - 0.5));

            float raggedU = uBoil + 0.68 * wP0 + 0.36 * wP1 + 0.22 * (fragment - 0.50);
            float rise = smoothstep(0.0, 0.075, t);
            float crestBias = lerp(0.58, 1.24, smoothstep(0.15, 0.85, crest));

            // Layer 1: Deep subsurface microbubble boil (Pacific turquoise / North Atlantic muted slate-green).
            float plumeMask = (1.0 - smoothstep(0.14, 1.24, raggedU)) * (0.68 + 0.50 * turb);
            float plumeErode = smoothstep(lerp(0.62, 0.14, lifeRem), lerp(0.90, 0.62, lifeRem),
                                          0.52 * turb + 0.30 * impactEddy + 0.18 * fragment);
            float plumeFade = lifeRem * (0.85 + 0.15 * lifeRem) * (0.35 + 0.65 * smoothstep(0.0, 0.38, t));
            float plumeGain = (isDepthCharge > 0.5 ? 1.12 : 0.86) * saturate(0.42 + 0.65 * strength);
            plumeAcc += plumeMask * plumeErode * plumeFade * rise * plumeGain * (1.0 - 0.24 * storm);

            // Layer 2: Crisp world-space lacy surface foam (entry collar + fallback spray ring + persisting lace web).
            float coreAge = 1.0 - smoothstep(0.35, min(life * 0.72, 6.5), t);
            float coreMask = (1.0 - smoothstep(0.16, 0.92, raggedU)) * coreAge;
            float coreLace = smoothstep(lerp(0.46, 0.16, coreAge), lerp(0.84, 0.62, coreAge),
                                        impactYarn * 0.78 + impactEddy * 0.30);

            float fallRing = 0.0;
            if (isDepthCharge < 0.5 && t > 0.45 && t < 6.5)
            {
                float tf = t - 0.45;
                float fallEnv = smoothstep(0.0, 0.32, tf) * exp(-tf * 0.58);
                float ringU = (raggedU - (0.72 + 0.18 * smoothstep(0.0, 1.6, tf))) / 0.32;
                float ringBand = exp(-ringU * ringU);
                float ringLace = smoothstep(0.28, 0.78, impactYarn * 0.82 + turb * 0.26);
                fallRing = ringBand * fallEnv * ringLace * 0.78;
            }

            float webMask = 1.0 - smoothstep(0.10, 1.06, raggedU);
            float webRem = lifeRem * sqrt(lifeRem);
            float webLo = lerp(0.76, 0.34, webRem);
            float webHi = lerp(0.96, 0.76, webRem);
            float webLace = smoothstep(webLo, webHi, impactYarn * 0.86 + impactEddy * 0.24);
            float web = webMask * webLace * webRem * (0.48 + 0.52 * crestBias) * 0.78;

            float surfGain = (isDepthCharge > 0.5 ? 1.05 : 0.95) * saturate(0.38 + 0.68 * strength);
            surfaceAcc += (coreMask * coreLace * 1.15 + fallRing + web) * rise * surfGain * (1.0 - 0.22 * storm);

            slickAcc += (1.0 - smoothstep(0.20, 1.05, raggedU)) * smoothstep(0.25, 1.2, t) * lifeRem * saturate(strength * 0.68);
            o.rough += coreMask * rise * strength * 0.018;
        }
    }

    float sLen = length(o.slope);
    if (sLen > 0.36) o.slope *= 0.36 / sLen;
    o.foam.x = saturate(1.0 - exp(-surfaceAcc * 1.35)) * 0.90;
    o.foam.y = saturate(1.0 - exp(-plumeAcc * 1.25)) * 0.74;
    o.slick = saturate(slickAcc * 0.72);
    o.rough = min(0.042, o.rough);
    return o;
    #endif
}
#endif
