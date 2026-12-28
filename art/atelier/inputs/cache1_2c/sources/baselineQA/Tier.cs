using System.IO;
namespace Tsukimi.NavalFX {
internal static class Tier {
    // An old optional pack on disk is not proof it was used in the previous run.
    // If both standalone installs have been overlaid, prefer the lower GPU budget by default.
    internal static int Select(string art,int requested){
        bool low=Layouts(art,"256"),high=Layouts(art,"512");
        if(requested==512 && high)return 512;
        if(low)return 256;
        return high?512:0;
    }
    static bool Layouts(string root,string tier){
        string d=Path.Combine(root,tier);
        foreach(string kind in new string[]{"Shell","Bomb","Heavy"})
            if(!File.Exists(Path.Combine(Path.Combine(d,kind),"layout.nfx")))return false;
        return true; // Art.Read still validates every loaded page and fails closed, per group.
    }
}
}