#ifndef V2_WAVES
#define V2_WAVES
// Seamless 1024x1024 Gaussian wave field: rg = surface derivatives, b = elevation, a = independent group field.
float4 Field(float2 uv)
{
    return (tex2D(Wots_WaveField, uv) - 0.5) * 7.96875;
}

float2 Turn(float2 p, float2 cs)
{
    return p.x * cs + p.y * float2(-cs.y, cs.x);
}

struct SeaSample
{
    float3 N, reflN, broad;
    float2 unmasked;
    float ridge, crest, bubbles, wake, slick, variance;
    float2 ship, blastFoam, impactFoam;
};

// Native Ceto overlay foam coverage (torpedoes, explosions, non-ship overlays). Unchanged.
float WakeCoverage(float2 overlay, float detail, float mipFade)
{
    float detailMip = saturate(detail * (1.0 + 0.91 * mipFade));
    return saturate(max(overlay.x * detailMip, overlay.y));
}

// Natural breaking foam driven strictly by native Ceto Jacobian compression.
// Calm seas (Wots_FoamGain == 0) and zero-compression fields strictly yield zero.
float Breaking(float2 j, float flank, float fineJ, float elevation, float group,
               float4 fabric, float pixel, float mask, float storm)
{
    float air = smoothstep(0.32, 3.7, pixel);
    float narrow = max(0.0, j.x - flank);
    float peak = lerp(max(0.0, j.x), min(max(0.0, j.x), 1.45 * narrow), 0.54);
    float mid = max(0.0, j.y) * lerp(0.85, Wots_Aeration.w, air);
    float energy = max(peak, mid) + 0.21 * min(peak, mid);
    float crossSea = smoothstep(-0.88, 0.21, j.y * Wots_FoamGain);
    float groupGate = smoothstep(-0.04, 1.52, group + 0.56 * (crossSea - 0.5));
    float height = smoothstep(-0.26, 0.81, elevation);
    float drive = energy * Wots_FoamGain;
    float aerial = min(drive * Wots_Aeration.x, lerp(0.68, 0.96, storm)) * (0.84 + 0.86 * groupGate) * (0.76 + 0.31 * crossSea);
    float tau = max(0.0, aerial - Wots_Aeration.y);
    float farCap = tau * tau / (tau * tau + 0.117) * lerp(0.45, 0.66, storm) * (0.07 + 0.93 * groupGate)
                 * (0.65 + 0.35 * crossSea) * (0.76 + 0.24 * height);

    float ridge = smoothstep(-0.08, 0.56, elevation);
    float local = max(0.0, fineJ);
    float signal = (energy + 0.22 * min(local, 0.46)) * Wots_FoamGain;
    float energyScale = lerp(1.0, 0.43, storm);
    float toe = max(0.0, signal * energyScale - lerp(0.132, 0.105, storm));
    float broken = toe * toe / (toe * toe + lerp(0.033, 0.25, storm));
    float shortSea = smoothstep(-0.26, 0.37, fineJ + 0.35 * clamp(j.y, -1.0, 1.0));
    float body = saturate(0.51 + 0.24 * fabric.x + 0.16 * fabric.y + 0.32 * (shortSea - 0.5));
    float front = smoothstep(0.27, 0.86, body);
    float fibre = lerp(0.58, 0.22 + 0.78 * fabric.z, Ceto_TextureWaveFoam);
    float spray = 0.075 + 0.82 * front * fibre + 0.105 * fabric.w;
    float nearCap = broken * (0.10 + 0.90 * ridge) * spray * (0.58 + 0.42 * shortSea) * (1.0 + 0.18 * storm);
    float cap = lerp(nearCap, farCap * Wots_Aeration.z, air);
    return saturate(cap * mask * Wots_FoamOpacity / (1.0 + 0.042 * pixel));
}

SeaSample ReadSea(float2 plane, float3 pos, float4 st, float4 fade, float2 strain)
{
    SeaSample o;
    float2 p = plane + Ceto_PosOffset.xz;
    float2 dx = ddx(p), dy = ddy(p);
    float footprint = 10.0 * sqrt(max(dot(dx, dx), dot(dy, dy)));
    float f1 = max(footprint, 0.0001);
    float f2 = 100.0 * abs(dx.x * dy.y - dx.y * dy.x) / f1;
    float effective = max(0.27 * f1, sqrt(f1 * max(f2, 0.00001)));

    float2 axis = Wots_WindTime.xy;
    float2 along = float2(axis.x, -axis.y);
    float2 q = Turn(p, along);
    float t = Wots_WindTime.z;
    const float2 rot = float2(0.8571673, 0.5150381);
    const float2 cs37 = float2(0.79863551, 0.60181502);
    const float2 inv37 = float2(0.79863551, -0.60181502);
    const float invPhi = 0.61803399;

    // Low-frequency aperiodic wave-group flow & macro swell (breaks grid periodicity cleanly).
    float2 flow = float2(Field((q - float2(0.46 * t, 0.0)) / 326.7).a,
                         Field(Turn(q - float2(0.31 * t, 0.0), rot) / 187.3 + 0.371).a);
    float2 s = q + flow * 1.45;
    float4 swell = Field((s - float2(1.25 * t, 0.0)) / 235.1);
    float4 chop = Field(Turn(s - float2(0.76 * t, 0.0), rot) / 91.37 + 0.153);
    float4 sets = Field((q - float2(0.73 * t, 0.0)) * float2(0.00131, 0.00062));
    float3 front = tex2D(Wots_WaveField, (q + flow * 0.38 - float2(0.63 * t, 0.0)) * float2(0.02933, 0.01076)).rgb - 0.5;
    float3 rip = tex2D(Wots_WaveField, Turn(q + flow * 0.74 - float2(0.29 * t, 0.0), float2(0.951057, -0.309017)) / 19.73).rgb - 0.5;

    float group = dot(flow, float2(0.67, -0.42)) + 0.53 * swell.a;
    float envelope = clamp(1.0 + 0.18 * group, 0.60, 1.45);
    float active = smoothstep(0.06, 0.39, Wots_Sea);
    float storm = smoothstep(0.40, 0.94, Wots_Sea);
    float distantSea = smoothstep(0.65, 4.4, effective);
    float air = smoothstep(0.28, 3.8, effective);

    // 1. Native Ceto 4-grid FFT slopes (variance-preserving rotated de-tiling; ZERO near blur!)
    float4 invGrid = Wots_InvGrid;
    float3 band = 0.1 * effective * invGrid.yzw;
    float3 cells = band * max(32.0, Ceto_MapSize);
    float3 resolved = 1.0 / (1.0 + cells * cells * float3(0.28, 0.30, 0.38));

    float2 flowW = Turn(flow, axis);
    float2 coarseRaw = UNITY_SAMPLE_TEX2D(Ceto_SlopeMap0, p * invGrid.x).xy;
    float2 midRaw = UNITY_SAMPLE_TEX2D(Ceto_SlopeMap0, p * invGrid.y).zw;

    // Variance-preserving 37-deg rotated + golden-ratio resample for macro grids at altitude.
    float2 pMacroRot = Turn(p, cs37) * invPhi + flowW * 12.0 + float2(83.1, 29.7);
    float2 coarseRot = Turn(UNITY_SAMPLE_TEX2D(Ceto_SlopeMap0, pMacroRot * invGrid.x).xy, inv37);
    float2 midRot = Turn(UNITY_SAMPLE_TEX2D(Ceto_SlopeMap0, pMacroRot * invGrid.y).zw, inv37);
    float macroAng = 0.78539816 * (0.72 * distantSea);
    float2 coarse = coarseRaw * cos(macroAng) + coarseRot * sin(macroAng);
    float2 mid = midRaw * cos(macroAng) + midRot * sin(macroAng);

    // Undistorted Jacobian foam sampling (100% locked to Ceto physical wave compression).
    float2 j = -float2(tex2D(Ceto_FoamMap0, p * invGrid.x).r,
                       tex2D(Ceto_FoamMap0, p * invGrid.y).g);
    float2 ds = axis * max(0.0045, invGrid.x * 0.056 * footprint);
    float flank = -0.5 * (tex2D(Ceto_FoamMap0, p * invGrid.x + ds).r +
                          tex2D(Ceto_FoamMap0, p * invGrid.x - ds).r);
    float fineJ = 0.0;
    float2 fine = 0.0, capillary = 0.0;
    #ifdef CETO_USE_4_SPECTRUM_GRIDS
        // Gentle low-frequency warp + variance-preserving rotated blend eliminates 4m/28m repeats
        // while retaining 100% of Vanilla Ceto's crisp short-wave slope amplitude!
        float2 bend = Turn(0.085 * flow + 0.025 * swell.rg + 0.018 * chop.rg, axis);
        float2 f0 = UNITY_SAMPLE_TEX2D_SAMPLER(Ceto_SlopeMap1, Ceto_SlopeMap0, (p + bend) * invGrid.z).xy;
        float2 c0 = UNITY_SAMPLE_TEX2D_SAMPLER(Ceto_SlopeMap1, Ceto_SlopeMap0, (p + 0.35 * bend) * invGrid.w).zw;
        float2 pShortRot = Turn(p + 0.55 * bend, cs37) * invPhi + float2(47.3, 113.7);
        float2 f1Rot = Turn(UNITY_SAMPLE_TEX2D_SAMPLER(Ceto_SlopeMap1, Ceto_SlopeMap0, pShortRot * invGrid.z).xy, inv37);
        float2 c1Rot = Turn(UNITY_SAMPLE_TEX2D_SAMPLER(Ceto_SlopeMap1, Ceto_SlopeMap0, pShortRot * invGrid.w).zw, inv37);
        float shortAng = 0.78539816 * lerp(0.56, 0.88, smoothstep(0.06, 0.55, effective));
        fine = f0 * cos(shortAng) + f1Rot * sin(shortAng);
        capillary = c0 * cos(shortAng) + c1Rot * sin(shortAng);
        fineJ = -tex2D(Ceto_FoamMap0, p * invGrid.z).b;
    #endif

    // 2. Clean Macro Swell Slope (preserves 3D wave structure from deck to 600m+ altitude)
    // A = 1.00 (untouched), B = +0.18 (untouched), new C Swell = sculpted heavier macro swell (+0.20).
    float presetSwell = 1.0 + 0.26 * saturate(Wots_SurfaceTune.w) + 0.24 * saturate(-Wots_SurfaceTune.w);
    float2 synth = Turn(swell.rg * 0.058 + Turn(chop.rg, float2(rot.x, -rot.y)) * 0.038, axis)
                 * (Wots_BandScale.z * envelope);
    float2 macroSlope = (coarse * (1.02 + 0.16 * storm)
                      + mid * (resolved.x * (1.00 + 0.12 * storm))
                      + synth * lerp(0.12, 0.65, distantSea)) * (Wots_Swell * presetSwell);

    // Bounded crest steepening along wind compression (matches displaced crest geometry).
    float squeeze = clamp(strain.x + strain.y * resolved.x, -0.45, 0.50);
    float steep = squeeze / (1.0 - squeeze);
    float deck = 1.0 - smoothstep(0.45, 3.6, effective);
    macroSlope += axis * (steep * dot(coarse + mid * resolved.x, axis) * 0.50 * deck);
    o.ridge = smoothstep(0.06, 0.45, squeeze) * deck;

    // 3. Crisp High-Frequency Facets + Aperiodic Wind Wavelets (NO calm-sea suppression!)
    const float2 a1 = float2(0.982004, 0.188859);
    const float2 a2 = float2(0.882948, -0.469472);
    float phase = t * lerp(0.48, 1.0, active);
    float2 w1UV = Turn(q + 0.15 * flow + 0.03 * swell.rg, a1) * float2(1.0, 0.66) - float2(0.17 * phase, 0.0);
    float2 w2UV = Turn(q + 0.09 * flow + 0.02 * chop.rg, a2) * float2(1.0, 0.76) - float2(0.11 * phase, 0.0);
    float2 w1Slope = Turn(Field(w1UV / 3.65).rg * float2(1.0, 0.66), float2(a1.x, -a1.y));
    float2 w2Slope = Turn(Field(w2UV / 1.38 + 0.411).rg * float2(1.0, 0.76), float2(a2.x, -a2.y));

    // Smooth Nyquist gates prevent aliasing without blurring resolved near facets.
    float w1Gate = 1.0 / (1.0 + effective * effective * 0.55);
    float w2Gate = 1.0 / (1.0 + effective * effective * 3.20);
    float waveletAmp = Wots_SurfaceTune.x * lerp(1.15, 0.55, storm);
    float2 windlets = Turn(0.72 * w1Gate * w1Slope + 0.54 * w2Gate * w2Slope, axis) * waveletAmp;

    // Preset crispness scales native short waves smoothly without ever destroying them.
    float shortScale = clamp(Wots_WaveMix.x, 0.50, 1.45);
    float2 microSlope = (fine * resolved.y * 0.96 + capillary * resolved.z * 0.90) * shortScale + windlets;

    // Sub-pixel variance for alias-free GGX broadening as short bands pass below pixel footprint.
    o.variance = dot(1.0 - resolved, float3(0.006, 0.008, 0.004)) * (0.45 + 0.55 * active)
               + 0.005 * (1.0 - w1Gate) * saturate(waveletAmp * 10.0);

    // 4. Private Ship Wake Field (Route A, unchanged sampling contract)
    float4 field = 0.0;
    float2 ridgeSlope = 0.0, dstX = ddx(st.xy), dstY = ddy(st.xy);
    float2 worldX = ddx(pos.xz), worldY = ddy(pos.xz);
    UNITY_BRANCH if (Wots_WakeControl.x > 0.5 && all(st.xy >= 0.0) && all(st.xy <= 1.0))
    {
        float2 texel = max(abs(Wots_WakeMap_TexelSize.xy), 1e-7);
        float2 uv = clamp(st.xy, 0.5 * texel, 1.0 - 0.5 * texel);
        #define WOTS_UV(v) clamp(v, 0.5 * texel, 1.0 - 0.5 * texel)
        #if defined(SHADER_API_D3D11)
            #define WOTS_TAP(v) Wots_WakeMap.SampleLevel(samplerCeto_Overlay_FoamMap, WOTS_UV(v), 0)
        #else
            #define WOTS_TAP(v) tex2Dlod(Wots_WakeMap, float4(WOTS_UV(v), 0, 0))
        #endif
        field = 1.0 - exp2(-max(0.0, WOTS_TAP(uv)) * float4(1.8, 1.45, 1.6, 1.55));
        UNITY_BRANCH if (field.b > 0.0001)
        {
            float2 e1 = float2(texel.x, 0.0), e2 = float2(0.0, texel.y);
            float4 raw = max(0.0, float4(WOTS_TAP(uv + e1).b, WOTS_TAP(uv - e1).b,
                                         WOTS_TAP(uv + e2).b, WOTS_TAP(uv - e2).b));
            float4 h = 1.0 - exp2(-1.6 * raw);
            float2 gradUV = 0.5 * float2(h.x - h.y, h.z - h.w) / texel;
            float hx = dot(gradUV, dstX), hy = dot(gradUV, dstY);
            float det = worldX.x * worldY.y - worldX.y * worldY.x;
            if (abs(det) > max(1e-10, 0.002 * length(worldX) * length(worldY)))
            {
                float2 worldGrad = float2(hx * worldY.y - hy * worldX.y, worldX.x * hy - worldY.x * hx) / det;
                ridgeSlope = 0.22 * worldGrad;
                ridgeSlope /= max(1.0, length(ridgeSlope) / 0.29);
                ridgeSlope *= 1.0 - smoothstep(3.0, 18.0, footprint);
            }
        }
        #undef WOTS_TAP
        #undef WOTS_UV
    }
    // 4b. Crest Elevation & Shared World-Space Foam Fabric (reused identically by ship wakes,
    // natural whitecaps, gun-blast spindrift, and shell/bomb water impacts for 100% visual unity).
    float heightM = (pos.y - Ceto_OceanLevel) * 10.0;
    float actual = clamp(heightM * Wots_BandScale.w, -2.0, 2.0);
    float optical = 0.78 * swell.b + 0.44 * chop.b;
    o.crest = smoothstep(-0.88, 1.48, lerp(actual, optical, 0.55 * fade.x));
    float relief = lerp(actual, 0.53 * optical + 0.26 * actual + 0.84 * storm * sets.b, air);
    o.crest = lerp(o.crest, smoothstep(-1.18, 1.43, relief), active);

    float2 fp = pos.xz + Ceto_PosOffset.xz;
    float detail = 0.5 * UNITY_SAMPLE_TEX2D(Ceto_FoamTexture0, (fp + Ceto_FoamTextureScale0.z) * Ceto_FoamTextureScale0.xy).a
                 + 0.5 * UNITY_SAMPLE_TEX2D_SAMPLER(Ceto_FoamTexture1, Ceto_FoamTexture0, (fp + Ceto_FoamTextureScale1.z) * Ceto_FoamTextureScale1.xy).a;
    #if defined(SHADER_API_D3D11)
        float4 overlay = Ceto_Overlay_FoamMap.SampleLevel(samplerCeto_Overlay_FoamMap, st.xy, 0);
    #else
        float4 overlay = tex2Dlod(Ceto_Overlay_FoamMap, st);
    #endif
    o.wake = WakeCoverage(overlay.xy, detail, fade.y);

    float porous = lerp(0.62 + 0.45 * smoothstep(0.10, 0.47, detail), 0.90, smoothstep(0.12, 0.85, footprint));
    float fragment = saturate(0.47 + 0.19 * chop.a + 0.16 * swell.a + 0.11 * rip.b * 7.96875);

    float2 foamQ = q - float2(0.23 * t, 0.0) + 0.22 * flow + 0.035 * chop.rg;
    float4 folds = Field(foamQ * float2(0.071, 0.027));
    float2 warp = foamQ + 0.031 * folds.rg + 0.018 * rip.rg * 7.96875;
    #if defined(SHADER_API_D3D11)
        float foamFoot = smoothstep(0.15, 1.2, footprint);
        float lace = Ceto_FoamTexture0.SampleBias(samplerCeto_FoamTexture0,
                        warp * float2(0.157, 0.081), lerp(0.15, 1.35, foamFoot)).a;
        float froth = Ceto_FoamTexture1.SampleBias(samplerCeto_FoamTexture0,
                        Turn(warp, rot) * float2(0.27, 0.15), lerp(0.10, 1.15, foamFoot)).a;
    #else
        float lace = detail, froth = detail;
    #endif
    float yarn = saturate(0.42 + 1.02 * (lace - 0.39) + 0.61 * (froth - 0.31));
    float eddy = saturate(0.5 + 0.10 * folds.b + 0.09 * chop.b + 0.48 * (yarn - 0.42));

    // Feed the existing wake lace, bubbles and regional lighting directly.
    UNITY_BRANCH if (Wots_EventCount > .5)
    {
        float2 residue = ReadSurfaceEvents(fp, footprint, yarn, o.crest, fragment);
        field.rg = max(field.rg, residue);
        field.a = max(field.a, .34 * residue.y);
    }
    float calm = field.a;
    float4 waveNoise = float4(folds.rg, chop.a, swell.a);
    float3 fineNoise = float3(rip.rg, folds.b);
    BlastSurface blast;
    blast.slope = 0.0; blast.foam = 0.0; blast.slick = 0.0; blast.rough = 0.0;
    UNITY_BRANCH if (Wots_BlastCount > 0.5 && Wots_BlastParams.x > 0.5)
    {
        blast = EvaluateBlastSurface(fp, footprint, storm, o.crest, yarn, eddy, fragment, waveNoise, fineNoise);
    }
    ImpactSurface impact;
    impact.slope = 0.0; impact.foam = 0.0; impact.slick = 0.0; impact.rough = 0.0;
    UNITY_BRANCH if (Wots_ImpactCount > 0.5 && Wots_BlastParams.z > 0.5)
    {
        impact = EvaluateImpactSurface(fp, footprint, storm, o.crest, yarn, eddy, fragment, waveNoise, fineNoise);
    }
    calm = saturate(max(calm, max(blast.slick, impact.slick)));
    o.slick = calm;
    o.blastFoam = blast.foam;
    o.impactFoam = impact.foam;
    o.variance += blast.rough + impact.rough;
    macroSlope += ridgeSlope + blast.slope * 0.55 + impact.slope * 0.65;
    microSlope = microSlope * (1.0 - 0.62 * calm) + blast.slope * 0.65 + impact.slope * 0.55;

    // 5. Final World Normals: broad (diffuse/refraction), reflN (crisp Fresnel & sky!), N (sun glints)
    float4 on = tex2Dlod(Ceto_Overlay_NormalMap, st);
    float mask = 1.0 - saturate(on.w);
    o.unmasked = -macroSlope;
    float reflDetail = saturate(Wots_SurfaceTune.y);
    o.broad = normalize(SlopeToWorldNormal(macroSlope * mask) + on.xyz);
    o.reflN = normalize(SlopeToWorldNormal((macroSlope + microSlope * reflDetail) * mask) + on.xyz);
    o.N     = normalize(SlopeToWorldNormal((macroSlope + microSlope) * mask) + on.xyz);

    // 6. Final Ship Wake & Breaking Whitecaps
    float wash = smoothstep(0.08, 0.76, field.r);
    field.g *= 0.78 + 0.44 * fragment;
    porous *= (0.83 + 0.32 * fragment) * lerp(0.55 + 0.90 * eddy, 0.90 + 0.25 * eddy, wash);
    o.ship = saturate(field.rg * float2(porous, 0.57) * Wots_WakeControl.zw);

    float4 fabric = float4(0.72 * front.b * 7.96875 + 0.41 * chop.b,
                           folds.b + 0.46 * rip.b * 7.96875, yarn, saturate(0.43 + 0.29 * folds.r));
    o.bubbles = Breaking(j, flank, fineJ, actual,
                         0.59 * group + 0.63 * sets.a + 0.39 * chop.b + 0.36 * swell.b,
                         fabric, footprint, (1.0 - saturate(overlay.w)) * (1.0 - 0.96 * calm), storm);

    // Subtle high-altitude wave-group modulation breaks 1372m repetition WITHOUT artificial deck sprayLight boost!
    float trains = smoothstep(-1.18, 0.91, 0.63 * sets.a + 0.42 * flow.x - 0.61 * flow.y + 0.32 * chop.a);
    o.bubbles = saturate(o.bubbles * lerp(1.0, 0.58 + 0.72 * trains, distantSea * storm));
    return o;
}
#endif
