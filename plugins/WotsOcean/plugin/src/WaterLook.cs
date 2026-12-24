using UnityEngine;
namespace WotsOcean {
 partial class OceanPlugin {
    // Single tuning table. Regional rows are Pacific then North Atlantic.
    // Existing saved panel values always take priority over the defaults.
    // Swell, roughness bias, sun, deep RGB, gain, opacity, air, warm, horizon RGB, clarity.
    const int Clarity=13;
    static readonly float[][] defaults={
        new float[]{1,0,.92f,.036f,.148f,.238f,1,.68f,.66f,.82f,.86f,.58f,.41f,1},
        new float[]{1,0,.76f,.050f,.152f,.198f,1,.64f,.70f,.74f,.76f,.56f,.46f,1}};

    // RGB extinction per HUD metre (gamma project, applied in linear light),
    // followed by the maximum distance. Keep blue more transmissive than red.
    static readonly Vector4[] clarity={
        new Vector4(.196f,.080f,.069f,142f),
        new Vector4(.230f,.098f,.082f,116f)};
    static readonly float[] closeDetail={0,.45f,.65f,1.05f,1.20f,1.25f,1.15f,.95f,.88f};

    // Per-region map in order Sea 1..8: A Natural, B Crisp, C Swell.
    // Legacy 'R' from N15 configs migrates cleanly to 'A'.
    const string DefaultLooks="AAAAAAAA", LookCodes="ABC";
    readonly string[] seaLooks={DefaultLooks,DefaultLooks};
    static string ReadLooks(string value)
    {
        if(value==null || value.Length!=8)return DefaultLooks;
        char[] outRow=value.ToUpperInvariant().ToCharArray();
        for(int j=0;j<8;j++)
        {
            if(outRow[j]=='R') outRow[j]='A';
            if(LookCodes.IndexOf(outRow[j])<0)return DefaultLooks;
        }
        return new string(outRow);
    }
    static int SeaIndex(int state) { return System.Math.Max(1,System.Math.Min(8,state))-1; }
    void ChooseLook(int region,int state,int selection,bool entire)
    {
        char code=LookCodes[Mathf.Clamp(selection,0,LookCodes.Length-1)];
        if(entire)seaLooks[region]=new string(code,8);
        else {
            char[] row=seaLooks[region].ToCharArray();
            row[SeaIndex(state)]=code;
            seaLooks[region]=new string(row);
        }
    }
    char CurrentLook(int state,bool cold)
    {
        return seaLooks[cold?1:0][SeaIndex(state)];
    }

    // Distinct optical preset profiles visible from deck level AND 600 m altitude.
    // A Natural & B Crisp remain untouched; C Swell provides sculpted deep-ocean swell with satin glints.
    // x: aperiodic wavelet slope RMS, y: high-freq reflection/Fresnel normal weight,
    // z: sun glint sharpness/gain bias, w: tonal shift (<0 crisp deep contrast, >0 cinematic sculpted swell).
    Vector4 SurfaceTune(int state,bool cold,bool twilight,bool night)
    {
        char mode=CurrentLook(state,cold);
        float light=night?.65f:twilight?.80f:1f;
        if(mode=='B') return new Vector4(.118f*light,1.00f,.48f,-.75f);
        if(mode=='C') return new Vector4(.044f*light,.80f,-.22f,.75f);
        return new Vector4(.078f*light,.90f,.06f,0f);
    }
    float PresetRoughScale(int state,bool cold)
    {
        char mode=CurrentLook(state,cold);
        return mode=='B'?.64f:mode=='C'?1.08f:.86f;
    }
    float PresetSunScale(int state,bool cold)
    {
        char mode=CurrentLook(state,cold);
        return mode=='B'?1.24f:mode=='C'?.84f:1.02f;
    }
    float PresetShortWaveScale(int state,bool cold)
    {
        char mode=CurrentLook(state,cold);
        return mode=='B'?1.45f:mode=='C'?.82f:1.15f;
    }

    // Single subtle backlit thin-crest translucency (disabled at night or by No crest toggle).
    static readonly Vector4[] crestLight={
        new Vector4(.020f,.120f,.130f,.30f),
        new Vector4(.025f,.095f,.105f,.24f)};
    // Altitude fade endpoints in metres, residual contrast, resolved detail.
    static readonly Vector4 flight=new Vector4(350,1850,.35f,1.10f);
    // Horizon mix, low sun fill mix, high altitude foam light. w is twilight flag.
    static readonly Vector4[] seaAir={
        new Vector4(.91f,.66f,.84f,0),
        new Vector4(.85f,.72f,.82f,0)};
    static readonly float[] stateWeight={0,0,.055394f,.198251f,.393586f,.606414f,.801749f,.944606f,1};
    static readonly float[] deckGain={0,0,0,.48f,.96f,1.08f,1.08f,1.08f,1.08f};
    // Air drive, threshold, coverage scale, mid-band contribution.
    static readonly Vector4[] airBreak={
        new Vector4(0,.17f,0,.19f), new Vector4(0,.17f,0,.19f), new Vector4(0,.17f,0,.19f),
        new Vector4(3.2f,.055f,.82f,.51f),
        new Vector4(2.10f,.085f,1.12f,.28f),
        new Vector4(1.18f,.148f,.95f,.15f),
        new Vector4(1.22f,.138f,1.02f,.14f),
        new Vector4(1.36f,.118f,1.12f,.14f),
        new Vector4(1.56f,.098f,1.28f,.14f)};
    static void UpgradePacificDeep(float[] pac)
    {
        if((pac[DeepR]==.026f && pac[DeepG]==.116f && pac[DeepB]==.225f) ||
           (pac[DeepR]==.045f && pac[DeepG]==.122f && pac[DeepB]==.205f) ||
           (pac[DeepR]==.042f && pac[DeepG]==.145f && pac[DeepB]==.245f))
            System.Array.Copy(defaults[0],DeepR,pac,DeepR,3);
        if(pac[Sun]==.86f) pac[Sun]=defaults[0][Sun];
    }
    static void UpgradeAtlanticDeep(float[] atl)
    {
        if((atl[DeepR]==.075f && atl[DeepG]==.135f && atl[DeepB]==.172f) ||
           (atl[DeepR]==.070f && atl[DeepG]==.160f && atl[DeepB]==.200f) ||
           (atl[DeepR]==.063f && atl[DeepG]==.139f && atl[DeepB]==.184f) ||
           (atl[DeepR]==.056f && atl[DeepG]==.148f && atl[DeepB]==.202f))
            System.Array.Copy(defaults[1],DeepR,atl,DeepR,3);
        if(atl[Sun]==.72f) atl[Sun]=defaults[1][Sun];
    }
    void ApplyWaterLook(int state,bool cold,bool twilight,bool night)
    {
        int i=cold?1:0;
        top.SetVector("Wots_SurfaceTune",SurfaceTune(state,cold,twilight,night));
        var a=seaAir[i];
        top.SetVector("Wots_SeaAir",new Vector4(a.x,a.y,a.z,twilight?1:0));
        var k=clarity[i];
        float length=Mathf.Clamp(paramsByRegion[i][Clarity],.55f,1.55f);
        top.SetVector("Wots_Clarity",new Vector4(k.x/length,k.y/length,k.z/length,k.w*length));
        var crest=crestLight[i];
        top.SetVector("Wots_CrestLight",new Vector4(crest.x,crest.y,crest.z,night?0f:crest.w));
        top.SetVector("Wots_Flight",flight);
        top.SetVector("Wots_Aeration",airBreak[state]);
        top.SetFloat("Wots_Inspect",inspect);
    }
 }
}
