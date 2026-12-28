#ifndef V2_GUNBLAST
#define V2_GUNBLAST

// Analytical documentary-realism naval gunfire interaction on the ocean surface.
// Sea-space coordinates (worldXZ + Ceto_PosOffset.xz) stay invariant across FloatingOrigin
// rebases, pause, and time compression. Zero extra samplers; dynamic loop bounds keep
// Unity 5.6 Cg analysis & SM5.0 DXBC lean and GPU-fast.

float BlastHullKeepout(float2 seaPos, int idx)
{
    float2 dim = Wots_BlastHullDim[idx].xy;
    if (dim.x <= 0.01 || dim.y <= 0.01) return 1.0;
    float2 rel = seaPos - Wots_BlastHullPos[idx].xy;
    float2 hf = Wots_BlastHullPos[idx].zw;
    float along = abs(dot(rel, hf));
    float side = abs(rel.x * hf.y - rel.y * hf.x);
    float u = side / dim.x;
    float v = along / dim.y;
    // n=3 superellipse hugs warship parallel midbody and tapered bow/stern closely.
    float dist = pow(u * u * u + v * v * v + 1e-6, 0.33333334);
    return smoothstep(0.94, 1.18, dist);
}

// Pure-visual shallow pressure depression + gentle gravity rebound (vertex stage).
// Strictly capped (<= 42 cm) and zero inside ship hulls; never touches CPU buoyancy.
float EvaluateBlastDisplacement(float2 seaPos, float storm)
{
    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    return (Wots_BlastPos[0].w + seaPos.x + storm) * 0.0;
    #else
    int count = (int)(Wots_BlastCount + 0.5);
    if (count <= 0) return 0.0;
    float seaQuiet = 1.0 - 0.52 * storm;
    float dh = 0.0;
    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float strength = Wots_BlastDir[i].z;
        float t = Wots_BlastPos[i].w;
        float life = max(0.5, Wots_BlastFlash[i].z);
        if (strength <= 0.005 || t < 0.0 || t >= life) continue;

        float2 origin = Wots_BlastPos[i].xy;
        float2 dir = Wots_BlastDir[i].xy;
        float rFan = max(0.5, Wots_BlastDir[i].w);
        float rMax = rFan * 1.95 + 1.2;
        float2 d = seaPos - origin;
        if (dot(d, d) > rMax * rMax) continue;

        float hullMask = BlastHullKeepout(seaPos, i);
        if (hullMask <= 0.001) continue;

        float2 side = float2(-dir.y, dir.x);
        float along = dot(d, dir);
        float across = dot(d, side);
        float focus = 0.34 * rFan;
        float rWidth = max(0.35, Wots_BlastHullDim[i].z);
        float flare = 0.56 + 0.54 * smoothstep(-0.18 * rFan, 0.90 * rFan, along);
        float uA = (along - focus) / (0.64 * rFan);
        float uS = across / (rWidth * flare);
        float fanR2 = uA * uA + uS * uS;
        float fwdBias = smoothstep(-0.34 * rFan, 0.12 * rFan, along);

        // Phase A: brief saucer depression under peak muzzle overpressure (<= 38 cm).
        float depT = smoothstep(0.0, 0.055, t) * exp(-t * 4.4);
        float hDep = -0.030 * strength * depT * exp(-fanR2 * 2.15) * fwdBias;

        // Phase B: slow damped gravity rebound ripple radiating from impact focus.
        float2 fVec = d - dir * focus;
        float fDist = sqrt(dot(fVec, fVec) + 1e-4);
        float rGrav = 0.30 * rFan + t * (0.58 + 0.04 * rFan);
        float gWidth = 0.26 * rFan + 0.32;
        float gDiff = (fDist - rGrav) / gWidth;
        float gBand = exp(-gDiff * gDiff);
        float kGrav = 6.2831853 / clamp(0.22 * rFan, 0.55, 1.35);
        float gravT = smoothstep(0.12, 0.40, t) * exp(-max(0.0, t - 0.22) * 1.30);
        float hGrav = 0.013 * strength * gravT * gBand * cos(kGrav * (fDist - rGrav)) * (0.45 + 0.55 * fwdBias);

        dh += (hDep + hGrav) * hullMask * seaQuiet;
    }
    return clamp(dh, -0.042, 0.026);
    #endif
}

struct BlastSurface
{
    float2 slope;
    float2 foam;   // x = crisp world-space lacy spindrift, y = subtle fast-fading subsurface aeration
    float slick;
    float rough;
};

// Fragment-stage analytical shock-front ripple, gravity rebound slope, wind-scoured water sheen,
// and unified world-space lacy spindrift filaments (zero polar-UV speckles; reuses live ocean wave fields).
BlastSurface EvaluateBlastSurface(float2 seaPos, float footprint, float storm,
                                  float crest, float yarn, float eddy, float fragment,
                                  float4 waveNoise, float3 fineNoise)
{
    BlastSurface o;
    o.slope = 0.0;
    o.foam = 0.0;
    o.slick = 0.0;
    o.rough = 0.0;

    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    o.slope = (seaPos + Wots_BlastPos[0].xy) * 0.0;
    o.foam = float2(yarn, eddy) * 0.0;
    o.slick = (crest + fragment + footprint + storm + waveNoise.x + fineNoise.x) * 0.0;
    o.rough = 0.0;
    return o;
    #else
    int count = (int)(Wots_BlastCount + 0.5);
    if (count <= 0) return o;

    float seaQuiet = 1.0 - 0.50 * storm;
    float laceLod = lerp(0.14, 0.96, smoothstep(0.18, 1.65, footprint));
    float2 windVel = Wots_WindTime.xy * Wots_BlastParams.y;
    float2 foldsRG = waveNoise.xy;

    float surfaceAcc = 0.0;
    float plumeAcc = 0.0;
    float slickAcc = 0.0;

    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float strength = Wots_BlastDir[i].z;
        float t = Wots_BlastPos[i].w;
        float life = max(0.5, Wots_BlastFlash[i].z);
        if (strength <= 0.005 || t < 0.0 || t >= life) continue;

        float2 origin = Wots_BlastPos[i].xy;
        float2 dir = Wots_BlastDir[i].xy;
        float rFan = max(0.5, Wots_BlastDir[i].w);
        float rMax = rFan * 2.25 + 1.6;
        float2 d = seaPos - origin;
        if (dot(d, d) > rMax * rMax) continue;

        float hullMask = BlastHullKeepout(seaPos, i);
        if (hullMask <= 0.001) continue;

        float2 side = float2(-dir.y, dir.x);
        float seed = Wots_BlastFlash[i].w;
        float rWidth = max(0.35, Wots_BlastHullDim[i].z);
        float focus = 0.34 * rFan;

        // Seed-rotated projection of live ocean wave/eddy fields (zero texture reads, physically coupled!).
        float angS = seed * 6.2831853;
        float2 sc = float2(cos(angS), sin(angS));
        float wPert0 = clamp(dot(waveNoise.zw, sc) * 0.14 + dot(foldsRG, sc.yx) * 0.06, -0.35, 0.35);
        float wPert1 = clamp(dot(fineNoise.xy, sc) * 0.48 + fineNoise.z * 0.08, -0.35, 0.35);

        // 1. Fast expanding Mach shock-front optical ripple ring (Sedov-Taylor law).
        float tShock = 0.62 + 0.038 * rFan;
        if (t < tShock)
        {
            float uShock = saturate(t / tShock);
            float2 dS = d - dir * (0.22 * rFan);
            float sAlong = dot(dS, dir);
            float sAcross = dot(dS, side);
            float2 sEllip = float2(sAlong * 0.84, sAcross * 1.08);
            float rS = sqrt(dot(sEllip, sEllip) + 1e-4);
            float rSOrg = rS * (1.0 + 0.24 * wPert0 + 0.12 * wPert1);
            float uSqrt = sqrt(max(1e-5, uShock));
            float rFront = rFan * (0.20 + 1.48 * (uSqrt * (0.88 + 0.12 * uSqrt)));
            float widthS = (0.12 + 0.028 * rFan + 0.036 * uShock * rFan) * (1.0 + 0.22 * wPert1);
            float xS = (rSOrg - rFront) / max(0.08, widthS);
            float gauss = exp(-xS * xS);
            if (gauss > 0.004)
            {
                float shockEnv = smoothstep(0.0, 0.020, t) * (1.0 - smoothstep(0.14, 1.0, uShock)) * (1.0 - 0.58 * storm);
                float dirGain = lerp(0.22, 1.12, smoothstep(-0.25, 0.50, sAlong / max(0.25, rS)));
                float2 rHatS = dS * rsqrt(max(1e-5, dot(dS, dS)));
                float sMag = (-2.0 * xS * gauss) * shockEnv * strength * dirGain * 0.28 * hullMask;
                o.slope += rHatS * sMag;
                o.rough += gauss * shockEnv * strength * dirGain * 0.026 * hullMask;
                float earlySpray = (1.0 - smoothstep(0.04, 0.18, t)) * gauss * shockEnv * strength * max(0.0, dirGain - 0.35);
                surfaceAcc += earlySpray * smoothstep(0.32, 0.80, yarn) * lerp(0.35, 1.20, crest) * 0.10 * hullMask;
            }
        }

        // 2. Shallow saucer depression & slow gravity rebound slopes.
        float along = dot(d, dir);
        float across = dot(d, side);
        float flare = 0.56 + 0.54 * smoothstep(-0.18 * rFan, 0.90 * rFan, along);
        float uA = (along - focus) / (0.64 * rFan);
        float uS = across / (rWidth * flare);
        float fanR2 = uA * uA + uS * uS;
        float fwdBias = smoothstep(-0.34 * rFan, 0.12 * rFan, along);

        if (fanR2 < 2.2 && t < 0.95)
        {
            float depT = smoothstep(0.0, 0.055, t) * exp(-t * 4.4) * seaQuiet;
            float depG = exp(-fanR2 * 2.15) * fwdBias;
            float2 gradFan = dir * (uA / (0.64 * rFan)) + side * (uS / (rWidth * flare));
            o.slope += gradFan * (0.130 * strength * depT * depG * hullMask);
        }

        float2 fVec = d - dir * focus;
        float fDist = sqrt(dot(fVec, fVec) + 1e-4);
        float rGrav = 0.30 * rFan + t * (0.58 + 0.04 * rFan);
        float gWidth = 0.26 * rFan + 0.32;
        float gDiff = (fDist - rGrav) / gWidth;
        float gBand = exp(-gDiff * gDiff);
        if (gBand > 0.005 && t > 0.10)
        {
            float kGrav = 6.2831853 / clamp(0.22 * rFan, 0.55, 1.35);
            float gravT = smoothstep(0.12, 0.40, t) * exp(-max(0.0, t - 0.22) * 1.30) * seaQuiet;
            float2 fHat = fVec / fDist;
            float sGrav = -0.013 * strength * gravT * gBand * kGrav * sin(kGrav * (fDist - rGrav)) * (0.45 + 0.55 * fwdBias);
            o.slope += fHat * (sGrav * hullMask);
        }

        // 3. Documentary wind-scoured water-sheen fan + unified world-space lacy spindrift tendrils.
        float2 windShift = windVel * t;
        float2 dDrift = (seaPos - windShift) - origin;
        float dAlong = dot(dDrift, dir);
        float dAcross = dot(dDrift, side);
        float dFlare = 0.44 + 0.72 * smoothstep(-0.10 * rFan, 1.05 * rFan, dAlong);
        float duA = (dAlong - 0.44 * rFan) / (0.76 * rFan);
        float duS = dAcross / (rWidth * dFlare);
        float dFanR = sqrt(duA * duA + duS * duS + 1e-6);
        float dFwd = smoothstep(-0.18 * rFan, 0.18 * rFan, dAlong);

        if (dFanR < 1.42 && dFwd > 0.005)
        {
            float lifeRem = 1.0 - saturate(t / life);
            float rise = smoothstep(0.008, 0.060, t);

            // Inner pressurized blast eye shears capillary chop flatter (dark glassy depression pocket).
            float crater = exp(-dFanR * dFanR * 3.6) * dFwd;
            slickAcc += crater * rise * (1.0 - smoothstep(0.55, 2.6, t)) * saturate(strength * 0.90) * hullMask;

            // Directional wind-sheared micro-chop slope in the outer shear apron bends sky/sun reflections!
            float shearZone = (1.0 - smoothstep(0.38, 1.18, dFanR)) * smoothstep(0.14, 0.55, dFanR) * dFwd;
            float shearEnv = rise * lifeRem * sqrt(lifeRem) * saturate(strength * 0.85) * hullMask;
            float2 chopSlope = (dir * fineNoise.x + side * fineNoise.y * 0.65) * (0.20 * shearZone * shearEnv * seaQuiet);
            o.slope += chopSlope;
            o.rough += shearZone * shearEnv * 0.022;

            // Single crisp world-space Lace sample advected with wind + blast jet (ZERO polar distortion!).
            float pushDist = rFan * 0.24 * (1.0 - exp(-t * 3.3));
            float2 advPos = (seaPos - windShift) - dir * (0.40 * pushDist) + 0.08 * foldsRG;
            float2 laceUV = float2(dot(advPos, dir) * 0.125, dot(advPos, side) * 0.185) + seed * 2.3;
            #if defined(SHADER_API_D3D11)
                float lTex = Ceto_FoamTexture0.SampleLevel(samplerCeto_FoamTexture0, laceUV, laceLod).a;
            #else
                float lTex = tex2Dlod(Ceto_FoamTexture0, float4(laceUV, 0.0, laceLod)).a;
            #endif
            float blastYarn = saturate(lerp(0.42 + 1.18 * (lTex - 0.39), yarn, 0.42));
            float gust = saturate(0.50 + 0.72 * wPert0 + 0.55 * wPert1 + 0.25 * (fragment - 0.5));
            float blastEddy = saturate(0.48 + 0.48 * (blastYarn - 0.42) + 0.24 * (gust - 0.5));

            // Strong asymmetric gust breakup + ragged outer edge breaks symmetric donut/horseshoe shape.
            float raggedR = dFanR + 0.52 * wPert0 + 0.34 * wPert1;
            float outerApron = (1.0 - smoothstep(0.24, 1.16, raggedR)) * dFwd;
            float innerCarve = lerp(0.26, 1.0, smoothstep(0.14, 0.56, dFanR + 0.22 * wPert1));
            float patch = smoothstep(0.24, 0.80, gust);
            float crestGate = lerp(0.38, 1.32, smoothstep(0.16, 0.86, crest));

            // Layer 1: Restrained, fast-fading shallow subsurface aeration veil (Pacific turquoise / Atlantic slate).
            float aeroFade = exp(-t * 1.18) * lifeRem;
            float aero = outerApron * innerCarve * (0.55 + 0.60 * patch) * smoothstep(0.22, 0.78, 0.52 * blastEddy + 0.48 * gust)
                       * rise * aeroFade * saturate(strength * 0.52) * (1.0 - 0.26 * storm) * hullMask;
            plumeAcc += aero;

            // Layer 2: Crisp, broken lacy spindrift threads coupled to wave crests.
            float fade = lifeRem * sqrt(lifeRem);
            float erodeLo = lerp(0.74, 0.34, lifeRem);
            float erodeHi = lerp(0.96, 0.74, lifeRem);
            float wisp = smoothstep(erodeLo, erodeHi, blastYarn * 0.80 + blastEddy * 0.28);
            float surf = outerApron * innerCarve * (0.30 + 0.95 * patch) * wisp * crestGate
                       * rise * fade * saturate(strength * 0.78) * (1.0 - 0.24 * storm) * hullMask;
            surfaceAcc += surf;
        }
    }

    float sLen = length(o.slope);
    if (sLen > 0.34) o.slope *= 0.34 / sLen;
    o.foam.x = saturate(1.0 - exp(-surfaceAcc * 1.40)) * 0.82;
    o.foam.y = saturate(1.0 - exp(-plumeAcc * 1.15)) * 0.34;
    o.slick = saturate(slickAcc * 0.82);
    o.rough = min(0.042, o.rough);
    return o;
    #endif
}
#endif
