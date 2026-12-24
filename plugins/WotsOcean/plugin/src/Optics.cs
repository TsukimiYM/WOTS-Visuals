using System;
using Ceto;
using UnityEngine;
namespace WotsOcean {
 partial class OceanPlugin {
    bool firstSky;
    float skyW, seaWeight, gain, rough, air, sun, gradeFix;
    Vector3 liveSunDir=Vector3.up;
    Color liveHorizon=new Color(.86f,.58f,.41f,1f);
    static bool Good(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
    static bool Is(string s,string tag){return string.Equals(s,tag,StringComparison.OrdinalIgnoreCase);}
    static float FoamBand(float lo,float hi,float x)
    {
        float t=Mathf.Clamp01((x-lo)/(hi-lo));
        return t*t*(3f-2f*t);
    }
    static bool ValidOpticsInputs(Ocean ocean,EngagementData b)
    {
        if(!ocean || b==null || ocean.Spectrum==null || ocean.OceanTime==null)return false;
        var sp=ocean.Spectrum;
        var clock=(float)(ocean.OceanTime.Now*sp.waveSpeed);
        var periods=sp.GridSizes;
        return b.currentSeaState>=0 && b.currentSeaState<=8 && Good(clock) && Good(sp.foamAmount) &&
            Good(sp.gridScale) && sp.gridScale>0f && Good(periods.x+periods.y+periods.z+periods.w) &&
            periods.x>0f && periods.y>0f;
    }
    bool ApplyOptics(Ocean ocean,bool cold,int cloud) {
        var b=boundBattle;
        if(!ValidOpticsInputs(ocean,b))return false;
        var sp=ocean.Spectrum;
        float clock=(float)(ocean.OceanTime.Now*sp.waveSpeed), A=sp.foamAmount;
        Vector3 wind=ocean.WindDirVector;
        Vector2 w=new Vector2(wind.x,wind.z);
        w=!Good(w.sqrMagnitude)||w.sqrMagnitude<1e-8f ? Vector2.right : w.normalized;
        seaWeight=stateWeight[b.currentSeaState];
        float sea=b.currentSeaState;
        float storm=FoamBand(5f,6f,sea)*Mathf.Clamp01((A-2f)/2.2f);
        float nativeExcess=FoamBand(2f,4.2f,A);
        float heavy=FoamBand(5.9f,7.1f,sea);
        var p=paramsByRegion[cold?1:0];
        float mid=deckGain[b.currentSeaState]*
            (1f-.09f*nativeExcess*FoamBand(4.6f,7f,sea));
        // Keep Sea 7-8 whitecap density monotonically rising above Sea 5 without neon blowout.
        float heavyGain=Mathf.Lerp(1.04f,.78f,nativeExcess);
        float trim=p[Gain];
        if(trim>1f) trim=1f+(trim-1f)*(1f-.70f*heavy);
        gain=sp.disableFoam?0f:Mathf.Clamp(Mathf.Lerp(mid,heavyGain,heavy)*FoamBand(0f,.5f,A)*trim,0f,1.60f);

        // Crisp water base roughness scaled cleanly by style preset (A Natural / B Crisp / C Soft).
        float baseRough=cold ? .072f+.048f*seaWeight : .068f+.040f*seaWeight;
        rough=Mathf.Clamp(baseRough*PresetRoughScale(b.currentSeaState,cold)+p[Rough],.042f,.24f);
        float foamOpacity=p[Opacity]-.45f*heavy*nativeExcess*Mathf.Max(0f,p[Opacity]-.68f);

        bool night=Is(b.environmentTime,"Night");
        bool twilight=Is(b.environmentTime,"Dawn")||Is(b.environmentTime,"Dusk");
        ApplyWaterLook(b.currentSeaState,cold,twilight,night);
        if(b.isRaining||b.isSnowing||b.isStorm)cloud=-1;
        bool legacyAir=twilight && FairWeather(b);
        float localAir=legacyAir?Mathf.Lerp(p[Air],1f,Is(b.environmentWeather,"Clear")?0f:.2f):1f;
        air=legacyAir?localAir:DayFogFactor(b);
        top.SetFloat("Wots_SharedFog",legacyAir||night?0f:1f);

        var env=EnvironmentManager.instance;
        var light=env?env.primaryLight:null;
        Vector3 s=light&&light.isActiveAndEnabled?-light.transform.forward:Vector3.zero;
        bool lit=Good(s.sqrMagnitude)&&s.sqrMagnitude>.00001f;
        s=lit?s.normalized:Vector3.up;
        liveSunDir=s;
        liveHorizon=new Color(p[HorizonR],p[HorizonG],p[HorizonB],1f);
        float target=twilight&&lit?p[Warm]*(cloud==0?1f:cloud==1?.65f:cloud==2?.18f:0f):0f;
        skyW=night||!lit?0f:firstSky?target:Mathf.MoveTowards(skyW,target,Time.unscaledDeltaTime*.5f);
        firstSky=false;
        if(night) rough=Mathf.Max(.048f,rough*.88f);
        sun=p[Sun]*PresetSunScale(b.currentSeaState,cold)*(night?.36f:1f);

        // Smooth Blockbuster 15 plum-shadow compensation active in BOTH Day and Night.
        gradeFix=DaylightGradeWeight(cold);
        top.SetVector("Wots_Grade",night
            ? new Vector4(gradeFix,32f,cold?.0048f:.0042f,cold?.0030f:.0026f)
            : new Vector4(gradeFix,cold?22f:26f,cold?.0092f:.0075f,cold?.0072f:.0055f));

        float height=ThirdPersonCamera.instance.thisCamera.transform.position.y-ocean.level;
        float h=Mathf.Clamp01((height-75f)/115f);
        float high=h*h*(3f-2f*h);
        float dayHigh=Is(b.environmentTime,"Day")?high:0f;
        float capsHigh=night?high:dayHigh;
        float remnant=night?0f:.32f*storm*(1f-.92f*high);

        const float decode=7.96875f;
        float broadScale=1f-.25f*dayHigh;
        float windScale=dayHigh/broadScale;
        top.SetVector("Wots_Front",new Vector4(.041f*windScale*decode,.014f*windScale*decode,.66f*capsHigh*decode,dayHigh));
        top.SetVector("Wots_Lace",new Vector4(1.42f,.18f*storm,.79f-.13f*dayHigh,.34f*dayHigh*decode));
        top.SetVector("Wots_Light",new Vector4(1f,0f,Mathf.Clamp01((.35f-DayFogFactor(b))/.23f),1f+.28f*storm));
        top.SetVector("Wots_Caps",new Vector4(1f,0f,.42f*storm,.62f*dayHigh));
        float rx=decode*(.951057f*w.x-.309017f*w.y), ry=decode*(.309017f*w.x+.951057f*w.y);
        top.SetVector("Wots_RipRot",new Vector4(rx,ry,-ry,rx));
        top.SetVector("Wots_WaveMix",new Vector4(PresetShortWaveScale(b.currentSeaState,cold),twilight?.4f:0f,closeDetail[b.currentSeaState],night?1f:0f));
        top.SetVector("Wots_Conditions",new Vector4(storm,night?1f:0f,remnant,.008f+.025f*storm));
        // Single proportional night foam calibration (keeps moonlit silver-grey caps visible).
        top.SetVector("Wots_Froth",night?new Vector4(.90f,.92f,.95f,high):new Vector4(1f,1f,1f,high));

        Vector4 gridPeriods=sp.GridSizes;
        float scale=sp.gridScale;
        if(!Good(scale)||scale<=0f||!Good(gridPeriods.x+gridPeriods.y+gridPeriods.z+gridPeriods.w)
            ||gridPeriods.x<=0f||gridPeriods.y<=0f)return false;
        top.SetVector("Wots_BandScale",new Vector4(2.2f-.5f*seaWeight,1.1f-.3f*seaWeight,
            (.21f+.79f*seaWeight)*p[Swell]*broadScale,1f/(.28f+1.65f*seaWeight)));
        top.SetVector("Wots_FarSlope",new Vector4((.025f+.31f*seaWeight)*(1f-.28f*dayHigh)-1f,
            (.025f+.30f*seaWeight)*(1f-.15f*dayHigh)-1f,(.035f+.20f*seaWeight)*(1f-.35f*dayHigh),
            .019f+.009f*seaWeight+.018f*dayHigh*(.35f+.65f*seaWeight)));
        float midAir=high*FoamBand(3f,4f,sea)*(1f-FoamBand(4.35f,5.8f,sea));
        float heavyAir=high*FoamBand(6.25f,7.85f,sea);
        top.SetVector("Wots_AerialCaps",new Vector4(midAir,heavyAir,0,0));
        top.SetVector("Wots_FoamLOD",new Vector4((twilight?5f:1.25f)*high/(scale*gridPeriods.x),
            (twilight?1.9f:.30f)*high/(scale*gridPeriods.y),
            1f-.32f*high+.20f*midAir,1f-.86f*high+.36f*midAir));
        top.SetVector("Wots_InvGrid",new Vector4(1f/(scale*gridPeriods.x),1f/(scale*gridPeriods.y),
            gridPeriods.z>0f?1f/(scale*gridPeriods.z):0f,gridPeriods.w>0f?1f/(scale*gridPeriods.w):0f));
        top.SetVector("Wots_Break",new Vector4(.14f+.16f*storm,Mathf.Lerp(.10f+.16f*storm,.045f,dayHigh),
            .16f-.095f*storm-.065f*midAir,.46f-.13f*storm));
        top.SetVector("Wots_WindTime",new Vector4(w.x,w.y,clock,seaWeight*p[Swell]));
        top.SetFloat("Wots_Sea",seaWeight); top.SetFloat("Wots_Swell",p[Swell]);
        top.SetColor("Wots_Deep",new Color(p[DeepR],p[DeepG],p[DeepB],1f));
        top.SetFloat("Wots_Roughness",rough); top.SetFloat("Wots_Sun",sun);
        top.SetFloat("Wots_FoamGain",gain); top.SetFloat("Wots_FoamOpacity",foamOpacity*(night?.88f:1f));
        top.SetColor("Wots_WakeTint",new Color(1f,1f,1f,0f));
        top.SetFloat("Wots_Air",localAir); top.SetVector("Wots_SkySun",new Vector4(s.x,s.y,s.z,skyW));
        top.SetColor("Wots_Horizon",new Color(p[HorizonR],p[HorizonG],p[HorizonB],1f));
        return true;
    }
 }
}
