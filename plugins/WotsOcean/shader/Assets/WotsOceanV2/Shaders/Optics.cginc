#ifndef V2_OPTICS
#define V2_OPTICS
struct SurfaceOutputOcean
{
    fixed3 Albedo;
    half3 Normal;
    fixed3 Emission;
    fixed Alpha;
    float3 reflN, broad, sky, edgeRGB, transmit, wPos;
    float2 ship, blastFoam, impactFoam;
    float4 window;
    float ridge, crest, bubbles, wake, alpha2, glow, deep, sunScale;
    float edge;
};

float WaterF(float cosine)
{
    float x = 1.0 - saturate(cosine);
    return 0.0204 + 0.9796 * x * x * x * x * x;
}

float3 SkyRadiance(float3 N, float2 uv, float skyWeight)
{
    #ifdef CETO_REFLECTION_ON
        uv = saturate(uv + N.xz * Ceto_ReflectionDistortion * (1.0 - 0.72 * skyWeight));
        float3 rgb;
        #if UNITY_VERSION >= 540 && defined(CETO_STERO_CAMERA)
            if (unity_StereoEyeIndex > 0)
                rgb = tex2Dlod(Ceto_Reflections1, float4(uv, 0, 0)).rgb;
            else
        #endif
            rgb = tex2Dlod(Ceto_Reflections0, float4(uv, 0, 0)).rgb;
        return lerp(rgb, Ceto_DefaultSkyColor, skyWeight) * Ceto_ReflectionTint;
    #else
        return Ceto_DefaultSkyColor;
    #endif
}

// Clean isotropic/mildly wind-stretched GGX with height-correlated Smith visibility.
float SunBRDF(float3 V, float3 N, float3 L, float alpha2, float sunScale)
{
    float3 H = (V + L) * rsqrt(max(1e-6, dot(V + L, V + L)));
    float nv = max(0.001, dot(N, V));
    float nl = saturate(dot(N, L));
    float nh = saturate(dot(N, H));
    float d = 1.0 + nh * nh * (alpha2 - 1.0);
    float3 T = normalize(float3(Wots_WindTime.x, 0.0, Wots_WindTime.y) + float3(1e-5, 0.0, 0.0));
    float3 B = cross(N, T);
    B *= rsqrt(max(1e-5, dot(B, B)));
    T = cross(B, N);
    float stretch = 1.45 - 0.30 * Wots_Sea;
    float u = dot(T, H), v = dot(B, H);
    float elliptical = u * u / stretch + v * v * stretch + nh * nh * alpha2;
    d = lerp(d, elliptical, 0.78 * smoothstep(0.05, 0.35, nh));
    float D = alpha2 / (3.14159265 * d * d);
    float gv = nl * sqrt(alpha2 + (1.0 - alpha2) * nv * nv);
    float gl = nv * sqrt(alpha2 + (1.0 - alpha2) * nl * nl);
    float power = D * WaterF(dot(V, H)) * 0.5 * nl / max(0.0001, gv + gl);
    power *= sunScale;
    return power / (1.0 + power * 0.95);
}

// Lean isotropic GGX for transient muzzle/HE water reflections (avoids 4x inlining SunBRDF inside loops).
float FlashGGX(float3 V, float3 N, float3 L, float alpha2)
{
    float3 H = (V + L) * rsqrt(max(1e-6, dot(V + L, V + L)));
    float nl = saturate(dot(N, L));
    float nh = saturate(dot(N, H));
    float d = 1.0 + nh * nh * (alpha2 - 1.0);
    float D = alpha2 / (3.14159265 * d * d);
    float power = D * WaterF(dot(V, H)) * nl * 0.25;
    return power / (1.0 + power * 0.95);
}

// Transient 3D muzzle-flash water reflection and warm diffuse bounce (noforwardadd safe).
void EvaluateBlastFlashLight(float3 worldPos, float3 V, float3 N, float3 B,
                             float sharpA2, float broadA2, float night,
                             out float3 waterFlash, out float3 foamFlash)
{
    waterFlash = 0.0;
    foamFlash = 0.0;
    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    waterFlash = (worldPos + V + N + B) * ((Wots_BlastFlash[0].x + sharpA2 + broadA2 + night) * 0.0);
    foamFlash = waterFlash;
    return;
    #else
    int count = (int)(Wots_BlastCount + 0.5);
    if (count <= 0) return;

    float2 seaPos = worldPos.xz + Ceto_PosOffset.xz;
    float visGain = lerp(0.52, 1.45, night);

    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float flashInt = Wots_BlastFlash[i].x;
        if (flashInt <= 0.0005) continue;

        float2 origin = Wots_BlastPos[i].xy;
        float2 dir = Wots_BlastDir[i].xy;
        float rFan = max(0.5, Wots_BlastDir[i].w);
        float maxRange = 3.1 * rFan + 8.5;
        float2 flashXZ = origin + dir * (0.24 * rFan);
        float flashY = Ceto_OceanLevel + max(0.24, Wots_BlastPos[i].z);
        float3 toL = float3(flashXZ.x - seaPos.x, flashY - worldPos.y, flashXZ.y - seaPos.y);
        float dist2 = dot(toL, toL);
        if (dist2 >= maxRange * maxRange) continue;

        float dist = sqrt(max(1e-4, dist2));
        float3 Lf = toL / dist;
        float rSoft = max(0.65, 0.42 * rFan);
        float rangeFade = saturate(1.0 - dist2 / (maxRange * maxRange));
        rangeFade *= rangeFade;
        float att = flashInt * visGain * rangeFade / (1.0 + dist2 / (rSoft * rSoft * 2.3));

        float temp = saturate(Wots_BlastFlash[i].y);
        float3 flashCol = lerp(float3(0.86, 0.13, 0.01), float3(1.00, 0.36, 0.05), temp);

        float spec = FlashGGX(V, N, Lf, sharpA2) * 0.92 + FlashGGX(V, B, Lf, broadA2) * 0.32;
        float nlB = saturate(dot(B, Lf));
        waterFlash += flashCol * att * (spec * 1.18 + nlB * 0.048);
        foamFlash += flashCol * att * (0.32 + 0.68 * nlB) * 0.92;
    }
    #endif
}

// Brief localized HE/bomb surface-detonation water reflection & collar bounce (noforwardadd safe).
void EvaluateImpactFlashLight(float3 worldPos, float3 V, float3 N, float3 B,
                              float sharpA2, float broadA2, float night,
                              out float3 waterFlash, out float3 foamFlash)
{
    waterFlash = 0.0;
    foamFlash = 0.0;
    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
    waterFlash = (worldPos + V + N + B) * ((Wots_ImpactData[0].z + sharpA2 + broadA2 + night) * 0.0);
    foamFlash = waterFlash;
    return;
    #else
    int count = (int)(Wots_ImpactCount + 0.5);
    if (count <= 0) return;

    float2 seaPos = worldPos.xz + Ceto_PosOffset.xz;
    float visGain = lerp(0.45, 1.38, night);

    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float flashInt = Wots_ImpactData[i].z;
        if (flashInt <= 0.0005) continue;

        float2 origin = Wots_ImpactPos[i].xy;
        float r0 = max(0.25, Wots_ImpactPos[i].z);
        float maxRange = 4.2 * r0 + 5.0;
        float flashY = Ceto_OceanLevel + clamp(0.35 * r0, 0.25, 1.10);
        float3 toL = float3(origin.x - seaPos.x, flashY - worldPos.y, origin.y - seaPos.y);
        float dist2 = dot(toL, toL);
        if (dist2 >= maxRange * maxRange) continue;

        float dist = sqrt(max(1e-4, dist2));
        float3 Lf = toL / dist;
        float rSoft = max(0.45, 0.65 * r0);
        float rangeFade = saturate(1.0 - dist2 / (maxRange * maxRange));
        rangeFade *= rangeFade;
        float att = flashInt * visGain * rangeFade / (1.0 + dist2 / (rSoft * rSoft * 1.9));

        float3 flashCol = float3(1.00, 0.34, 0.045);
        float spec = FlashGGX(V, N, Lf, sharpA2) * 0.85 + FlashGGX(V, B, Lf, broadA2) * 0.28;
        float nlB = saturate(dot(B, Lf));
        waterFlash += flashCol * att * (spec * 1.05 + nlB * 0.042);
        foamFlash += flashCol * att * (0.34 + 0.66 * nlB) * 0.88;
    }
    #endif
}

inline fixed4 LightingOceanBRDF(SurfaceOutputOcean s, half3 viewDir, UnityGI gi)
{
    int insp = (int)(Wots_Inspect + 0.5);
    bool noGlint = (insp & 8) != 0;
    bool noCrest = (insp & 16) != 0;

    float3 V = normalize(viewDir);
    float3 L = gi.light.dir;
    float3 N = normalize(s.Normal);
    float3 R = normalize(s.reflN);
    float3 B = normalize(s.broad);

    float night = saturate(Wots_Conditions.y);
    float dusk = Wots_SeaAir.w;
    float altitude = max(0.0, _WorldSpaceCameraPos.y - Ceto_OceanLevel) * 10.0;
    float aerial = smoothstep(Wots_Flight.x, Wots_Flight.y, altitude);

    float3 main = max(0.0, gi.light.color);
    float3 ambient = max(0.0, gi.indirect.diffuse);
    // Neutralize Night_Clear.txt purple equator tint (29,25,51) on the nocturnal sea surface.
    ambient.r = lerp(ambient.r, min(ambient.r, ambient.g * 0.96), night);

    float3 direct = main * main;
    float3 ambLin = ambient * ambient;

    // 1. Clean Deep-Ocean Body (pure deep ocean blue, zero cyan crest strips, zero trough blackening)
    float nlBroad = saturate(dot(B, L));
    float nlRefl = saturate(dot(R, L));
    float nlBody = lerp(nlBroad, nlRefl, 0.40 * (1.0 - aerial));
    float3 diffuse = ambLin * 0.46 + direct * (0.18 + 0.82 * nlBody);

    float3 base = s.Albedo * s.Albedo;
    float3 body = base * diffuse;

    // Preset tonal differentiation (A Natural & B Crisp untouched; C Swell = cinematic sculpted deep-teal swell)
    float cinema = saturate(Wots_SurfaceTune.w);
    float contrastBoost = saturate(-Wots_SurfaceTune.w);
    float swellShade = lerp(0.70, 1.34, smoothstep(0.22, 0.80, nlBroad));
    body *= lerp(float3(1.0, 1.0, 1.0), float3(0.68, 1.14, 1.08) * swellShade, cinema * s.deep);
    body *= lerp(float3(1.0, 1.0, 1.0), float3(0.80, 0.94, 1.08), contrastBoost * s.deep);

    // 2. Single Strictly-Gated Backlit Crest Translucency (off when No crest checked or at night/overhead)
    float trans = saturate(-dot(V, L));
    float lowSun = smoothstep(0.06, 0.34, L.y) * (1.0 - smoothstep(0.55, 0.85, L.y));
    float slope = saturate(1.5 * length(B.xz));
    float thinCrest = s.ridge * smoothstep(0.45, 0.92, s.crest) * slope * (1.0 - aerial);
    float sssMask = (noCrest ? 0.0 : 1.0) * thinCrest * (trans * trans * trans) * lowSun
                    * Wots_CrestLight.w * s.deep * (1.0 - night);
    float directLuma = dot(direct, float3(0.26, 0.61, 0.13));
    float3 filteredSun = lerp(direct, directLuma, 0.65);
    float3 sssTint = body + Wots_CrestLight.rgb * filteredSun * 0.18;
    body = lerp(body, min(body * 1.35 + 0.008, sssTint), sssMask);

    // 3. Underwater / Shallow Seabed Transmission (preserved)
    float3 through = lerp(body, s.window.rgb * s.window.rgb, s.transmit);

    // 4. Crisp Dielectric Fresnel + Shattered Sky Reflection (uses crisp reflN!)
    float viewCos = saturate(dot(R, V));
    float overheadGuard = saturate(V.y) * smoothstep(0.55, 0.95, V.y) * 0.22;
    float fresnel = WaterF(max(viewCos, overheadGuard));

    float3 sky = s.sky * s.sky;
    float reflElev = saturate(2.0 * viewCos * R.y - V.y);
    sky *= lerp(1.06, 0.70, smoothstep(0.10, 0.88, reflElev) * (1.0 - 0.50 * aerial));

    float3 water = lerp(through, sky, fresnel);

    // 5. Smooth Threshold-Free Blockbuster-15 Plum-Shadow Neutralizer (Day & Night)
    // Counteracts Blockbuster 15's [30,8,21] plum shadow lift smoothly without contour bands.
    // Scaled by lightPresence so zero scene light strictly produces zero output.
    float lightPresence = saturate(dot(direct + ambLin, 1.0) * 80.0);
    float waterLuma = dot(water, float3(0.26, 0.60, 0.14));
    float darkW = s.deep * Wots_Grade.x * exp(-waterLuma * Wots_Grade.y) * lightPresence;
    water.r = max(0.0, water.r * (1.0 - 0.25 * darkW));
    water.gb += darkW * Wots_Grade.zw;

    // 6. Twilight Horizon Warmth
    water += Wots_Horizon.rgb * Wots_Horizon.rgb * s.glow * (0.026 + 0.20 * fresnel);

    // 7. Single Clean Dual-Lobe GGX Sun Glint (crisp near sparkles, smooth far sheen)
    float glintBias = clamp(Wots_SurfaceTune.z, -0.6, 0.6);
    float sharpFactor = lerp(0.50, 0.20, saturate(glintBias + 0.5));
    float sharpA2 = max(0.0005, s.alpha2 * sharpFactor);
    float broadA2 = max(sharpA2 * 3.8, s.alpha2 * 2.1);
    #if defined(DIRECTIONAL)
    if (!noGlint && s.sunScale > 0.0001)
    {
        float glintSharp = SunBRDF(V, N, L, sharpA2, s.sunScale);
        float glintBroad = SunBRDF(V, B, L, broadA2, s.sunScale);
        float nearMix = (1.0 - smoothstep(0.025, 0.085, s.alpha2)) * (1.0 - 0.72 * aerial);
        float spec = lerp(glintBroad * 0.58, glintSharp * 0.86 + glintBroad * 0.13, nearMix);
        spec *= (1.0 + 0.35 * glintBias) * (1.0 - 0.32 * night);
        water += direct * spec;
    }
    #endif

    // 7b. Transient Muzzle-Flash & HE Water-Impact Reflections (noforwardadd safe)
    float3 blastWaterFlash = 0.0, blastFoamFlash = 0.0;
    UNITY_BRANCH if (Wots_BlastCount > 0.5 && Wots_BlastParams.x > 0.5)
    {
        EvaluateBlastFlashLight(s.wPos, V, N, B, sharpA2, broadA2, night, blastWaterFlash, blastFoamFlash);
        water += blastWaterFlash;
    }
    float3 impactWaterFlash = 0.0, impactFoamFlash = 0.0;
    UNITY_BRANCH if (Wots_ImpactCount > 0.5 && Wots_BlastParams.z > 0.5)
    {
        EvaluateImpactFlashLight(s.wPos, V, N, B, sharpA2, broadA2, night, impactWaterFlash, impactFoamFlash);
        water += impactWaterFlash;
    }
    float3 transientFoamFlash = blastFoamFlash + impactFoamFlash;

    // 8. Physical Non-Fluorescent Whitecaps (directional sun shading + proportional night foam)
    float3 foamN = normalize(lerp(B, R, 0.35));
    float nlFoam = saturate(dot(foamN, L));
    float3 foamLight = ambLin * lerp(0.32, 0.92, night)
                     + direct * (lerp(0.14, 0.28, night) + lerp(0.86, 0.72, night) * nlFoam)
                     + transientFoamFlash;
    float3 foamSun = lerp(direct, filteredSun, 0.28 * dusk);
    float3 skinLight = lerp(foamLight, ambLin * 0.58 + foamSun * (0.20 + 0.58 * nlFoam) + transientFoamFlash, dusk * Wots_SeaAir.y);
    skinLight *= lerp(1.0, Wots_SeaAir.z, aerial);

    float3 white = saturate(Ceto_FoamTint);
    float foamDense = smoothstep(0.06, 0.52, s.bubbles);
    float3 foamAlbedo = white * lerp(float3(0.50, 0.56, 0.60), float3(0.85, 0.88, 0.90), foamDense) * Wots_Froth.rgb;
    float foamCov = saturate(s.bubbles * (1.0 - 0.24 * cinema + 0.28 * contrastBoost));
    float3 color = lerp(water, foamAlbedo * foamAlbedo * skinLight, foamCov);

    // 9. Unified Subsurface Microbubble Plume (Ship Wake + Gun Blast Aeration + Shell/Bomb Impact Boil)
    // Shared Pacific clear turquoise vs North Atlantic muted cold slate-green optical language!
    float atl = saturate(Wots_WakeControl.y);
    float3 scatter = lerp(float3(0.24, 0.52, 0.54), float3(0.32, 0.39, 0.41), atl);
    float3 irradiance = (0.72 * ambLin + foamSun * (0.22 + 0.55 * nlBroad))
                        * lerp(1.0, 0.85, atl) * lerp(1.0, 0.24, night) * lerp(1.0, Wots_SeaAir.z, aerial) * (1.0 - 0.16 * dusk)
                        + transientFoamFlash * 0.36;
    float3 suspended = scatter * scatter * irradiance * (0.92 + 0.12 * s.crest);
    float combinedPlume = saturate(1.0 - (1.0 - s.ship.y) * (1.0 - s.blastFoam.y) * (1.0 - s.impactFoam.y));
    color = lerp(color, suspended, combinedPlume * (1.0 - 0.78 * fresnel));

    // 9b. Unified Crisp Surface Lace Foam (Ship Wake + Gun Blast Spindrift + Shell/Bomb Impact Lace)
    float3 milk = lerp(float3(0.91, 0.95, 0.96), float3(0.82, 0.87, 0.89), atl);
    float3 washLight = skinLight * lerp(1.0, 0.52, night) + transientFoamFlash * (0.48 * night);
    #if defined(SHADOWS_SCREEN) && defined(DIRECTIONAL)
        float3 missing = max(0.0, _LightColor0.rgb * _LightColor0.rgb - direct);
        washLight += missing * (0.16 + 0.16 * nlBroad) * (1.0 - night);
    #endif
    color = lerp(color, milk * milk * washLight, s.ship.x);

    float surfaceEventFoam = saturate(1.0 - (1.0 - s.blastFoam.x) * (1.0 - s.impactFoam.x));
    if (surfaceEventFoam > 0.001)
    {
        // Crisp WotsOcean lace-foam albedo: wet sea-foam fringe -> bright regional milk core, strictly non-fluorescent at night.
        float3 wetTint = lerp(float3(0.60, 0.67, 0.71), float3(0.56, 0.62, 0.65), atl);
        float3 eventAlb = lerp(wetTint, milk, smoothstep(0.14, 0.62, surfaceEventFoam));
        float3 eventLit = ambLin * lerp(0.40, 0.36, night)
                        + foamSun * (0.18 + 0.82 * nlFoam) * lerp(1.0, 0.22, night)
                        + transientFoamFlash * 1.25;
        eventLit *= lerp(1.0, Wots_SeaAir.z, aerial);
        color = lerp(color, eventAlb * eventAlb * eventLit, surfaceEventFoam);
    }

    // Unmodified native overlay foam (torpedoes, splashes, non-ship overlays) drawn last.
    float3 wake = white * lerp(1.0, Wots_WakeTint.rgb, saturate(Wots_WakeTint.a));
    color = lerp(color, wake * wake * foamLight, s.wake);

    // Directional ship shadow contrast on water (preserved)
    #if defined(SHADOWS_SCREEN) && defined(DIRECTIONAL)
        float source = dot(_LightColor0.rgb, float3(0.26, 0.61, 0.13));
        float occulted = saturate(1.0 - dot(main, float3(0.26, 0.61, 0.13)) / max(0.0001, source));
        float shade = occulted * smoothstep(0.065, 0.36, source) * (1.0 - night);
        float whiteWater = saturate(max(s.ship.x, 0.54 * s.ship.y) * (1.0 - s.wake));
        color *= 1.0 - shade * (1.0 - 0.83 * whiteWater) * float3(0.60, 0.57, 0.53);
    #endif

    color = sqrt(max(0.0, color));
    return fixed4(lerp(s.edgeRGB, color, s.edge), s.Alpha);
}

inline void LightingOceanBRDF_GI(SurfaceOutputOcean s, UnityGIInput data, inout UnityGI gi)
{
    gi = UnityGlobalIllumination(data, 1.0, 1.0, s.broad, false);
}
#endif
