using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Tsukimi.NavalFX {
// Records only a small fixed set of rendering templates. No lookup by projectile parameters.
internal sealed class FxAudit {
    internal static readonly string[] Names={"splashMicro","splashTiny","splashSmall","splashMedium","splashLarge","impact_large_shell","explosionSecondary","explosionLarge","explosionVerySmall","explosionMagazine","airHitSea","landSmall","landLarge","underwaterExplosion","implosion","torpedoPlume","depthChargeSurface","airSplashShallow","airSplashSteep","flakBurst","muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"};
    internal static int Index(string name){switch(name){
        case "splashMicro":return 0;
        case "splashTiny":return 1;
        case "splashSmall":return 2;
        case "splashMedium":return 3;
        case "splashLarge":return 4;
        case "impact_large_shell":return 5;
        case "explosionSecondary":return 6;
        case "explosionLarge":return 7;
        case "explosionVerySmall":return 8;
        case "explosionMagazine":return 9;
        case "airHitSea":return -1;
        case "landSmall":return 11;
        case "landLarge":return 12;
        case "underwaterExplosion":return 13;
        case "implosion":return 14;
        case "torpedoPlume":return 15;
        case "depthChargeSurface":return 16;
        case "airSplashShallow":return -1;
        case "airSplashSteep":return -1;
        case "flakBurst":return 19;
        case "muzzleFlashLarge":return Large;
        case "muzzleFlashMedium":return Medium;
        case "muzzleFlashSmall":return Small;
        default:return -1;}}
    // Visual-only provenance from the game's AmmoType; every accepted host enum is verified by qa/HostChecks.ps1.
    // 1 Torpedo / 2 Aerial_Torpedo and any unknown value keep native plume particles.
    internal static bool OtherPlumeOrigin(int kind){switch(kind){case 0:case 3:case 4:case 5:case 6:case 7:case 8:return true;default:return false;}}
    internal const int Large=20,Medium=21,Small=22;
    internal static bool MuzzleKey(int k){return k>=Large&&k<=Small;}
    internal enum Why{None,Original,Cold,Pool,DirectCap,NoRenderer,OtherCamera,Projection,Layer,TooFar,Angle,Frustum,Blank,TooSmall,TooBig,Pixels,Material,NativeOff,DrawLimit,ClipDepth}
    internal sealed class Count{internal int Plan,NoPool,Out,Accepted,First,Recycled,NoView,WillRender,CoreRendered;internal readonly int[] Reasons=new int[(int)Why.ClipDepth+1];}
    readonly Count[] list=new Count[Names.Length];readonly int[] samples=new int[Names.Length];readonly Action<string> log;
    readonly GameObject[] tracked=new GameObject[27];readonly Mark[] stamp=new Mark[27];int nt;
    internal void Watch(Mark m,GameObject g){
        if(!m.Trace||nt==tracked.Length)return;tracked[nt]=g;stamp[nt++]=m;
    }
    internal void ClearTracked(){Array.Clear(tracked,0,nt);Array.Clear(stamp,0,nt);nt=0;}
    internal void Returned(int key,GameObject g){
        if(key<0)return;list[key].Recycled++;
        for(int i=0;i<nt;i++)if(tracked[i]==g){Log(stamp[i],"actual native pool return");nt--;tracked[i]=tracked[nt];stamp[i]=stamp[nt];tracked[nt]=null;return;}
    }
    int serial,shellWaterCalls,shellWaterNoSelection;
    internal void BeginShellWater(){shellWaterCalls++;}
    internal void MissShellWater(){shellWaterNoSelection++;}
    internal FxAudit(Action<string> write){log=write;for(int i=0;i<list.Length;i++)list[i]=new Count();}
    internal Count this[int k]{get{return list[k];}}
    internal static string F(float x){return x.ToString("0.###",CultureInfo.InvariantCulture);}
    internal struct Mark{internal int Key,Id,VisualSize;internal bool Trace,Shell,OtherPlumeOwner;internal string Origin;}
    internal Mark New(int k,string origin,bool shell){return new Mark{Key=k,Id=++serial,Origin=origin,Shell=shell,Trace=log!=null&&samples[k]++<3};}
    internal void Log(Mark m,string text){if(m.Trace)log("FX#"+m.Id+" "+Names[m.Key]+" ["+m.Origin+"] "+text);}
    internal Mark Plan(int k,string origin,bool shell,float y){var m=New(k,origin,shell);list[k].Plan++;if(m.Trace)Log(m,"native-selected rawY="+F(y));return m;}
    internal void NoPool(Mark m){list[m.Key].NoPool++;if(m.Trace)Log(m,"native-selected but no matching pool checkout; no synthetic effect created");}
    internal void Route(Mark m,Why why){list[m.Key].Reasons[(int)why]++;if(m.Trace)Log(m,"native:"+why);}
    internal string Summary(){var b=new StringBuilder(" shellWater(entries="+shellWaterCalls+", noNativeSelection="+shellWaterNoSelection+")");
        for(int i=0;i<list.Length;i++){var c=list[i];b.Append("\n ").Append(Names[i]).Append(": selected=").Append(c.Plan).Append(" selectedNoPool=").Append(c.NoPool).Append(" pool=").Append(c.Out).Append(" accepted=").Append(c.Accepted).Append(" firstSubmit=").Append(c.First).Append(" cameraRender=").Append(c.WillRender).Append(" coreRender=").Append(c.CoreRendered).Append(" recycle=").Append(c.Recycled).Append(" endedWithoutSubmit=").Append(c.NoView);
            for(int j=1;j<c.Reasons.Length;j++)if(c.Reasons[j]!=0)b.Append(" ").Append((Why)j).Append("=").Append(c.Reasons[j]);}return b.ToString();}
}
}
