#ifndef WOTS_SURFACE_EVENTS
#define WOTS_SURFACE_EVENTS
// Private to the projected top material. One entry per accepted Ceto foam draw.
// The same mipmapped wave field also supplies two independent bands of curl.
// Explicit LOD keeps derivatives valid across the bounds test and the loop.
float Wots_EventCount;
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_EventSite[1];
#else
StructuredBuffer<float4> Wots_EventSite;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_EventAxis[1];
#else
StructuredBuffer<float4> Wots_EventAxis;
#endif
#if defined(SHADER_TARGET_SURFACE_ANALYSIS)
float4 Wots_EventLife[1];
#else
StructuredBuffer<float4> Wots_EventLife;
#endif
float4 BoilField(float2 uv, float lod)
{
    return (tex2Dlod(Wots_WaveField,float4(uv,0,lod))-.5)*7.96875;
}
float2 ReadSurfaceEvents(float2 world, float footprint, float yarn, float crest, float fragment)
{
    #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
        return (world+Wots_EventSite[0].xy)*0.0;
    #else
    float2 cover = 0;
    UNITY_LOOP for(int i=0;i<(int)Wots_EventCount;i++)
    {
        float4 site=Wots_EventSite[i];
        float2 rel=(world-site.xy)*site.z;
        UNITY_BRANCH if(dot(rel,rel)>1.52) continue;
        float4 axis=Wots_EventAxis[i], life=Wots_EventLife[i];
        float age=site.w, fresh=life.z;
        float2 q=float2(dot(rel,axis.xy),dot(rel,float2(-axis.y,axis.x)));
        float drift=life.y;
        q.x+=.21*fresh;
        float width=lerp(axis.z,1.0,age*.42);
        q.y/=width;
        float2 uv=q*float2(.104,.096)+float2(axis.w,axis.w*.73);
        float px=footprint*.1*site.z;
        float lod=max(0,log2(max(.01,px*95)));
        float4 current=BoilField(uv+float2(-.012,.007)*drift,lod);
        // Cross the grain of each octave so one wind direction cannot
        // comb the whole footprint into a row of parallel white bands.
        float2 crossUV=float2(.6*uv.x-.8*uv.y,.8*uv.x+.6*uv.y);
        float4 fold=BoilField(crossUV*3.1+float2(.013,.008)*drift+.008*current.rg,lod+1.6);
        float4 fizz=BoilField(uv.yx*9.2+float2(.022,-.027)*drift+.010*fold.rg,lod+3.2);
        // A wide old lobe, the torn bridge and a narrower, freshly boiling tip.
        // Shear is fixed in the emitter frame. No polar UV seam or circular stamp.
        float2 p=q+.051*current.rg+.042*fold.rg+.018*fizz.rg;
        p.y+=.12*p.x*p.x+.055*current.a;
        float r0=length((p+float2(.265,.055))*float2(1.51,1.23));
        float r1=length((p-float2(.26,.11))*float2(1.98,1.55));
        float r2=length((p-float2(.67,-.052))*float2(3.54,2.55));
        float rim=min(r0,min(r1,r2+age*.41));
        rim+=.052*fold.b+.038*fizz.a+.11*(fragment-.5);
        float outer=(1-smoothstep(.48,1.22,rim))*(1-smoothstep(.93,1.21,length(rel)));
        float boil=1-smoothstep(.18,.95,min(r1+.23,r2));
        float web=.19*current.b+.26*fold.a+.13*fold.b+.16*fizz.b+.18*(crest-.5);
        float grain=saturate(.47+.75*(yarn-.42)+.12*fizz.a+.09*fold.b);
        float lip=1-smoothstep(.03,.24,abs(rim-.76));
        float windows=smoothstep(-.42,.29,web+.25*boil+.12*lip-.42*age);
        // Soft, connected subsurface bubbles. Only broken surface threads
        // share the crest response of rough seas. Keep the wake palette.
        float veil=outer*(.42+.57*windows)*(.78+.21*grain)*(1-.36*age);
        float gaps=smoothstep(.31,.85,grain+.20*web-.20*age);
        float lace=gaps*(.12+.25*lip+.24*boil+.14*fresh)*(1-.75*age);
        float foam=outer*windows*lace*(1+Wots_Conditions.x*(.95+1.05*crest));
        cover=max(cover,saturate(float2(foam,veil)*life.x));
    }
    return cover;
    #endif
}
#endif
