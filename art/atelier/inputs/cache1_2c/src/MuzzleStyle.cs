using System;
namespace Tsukimi.NavalFX {
// Runs on Unity's main thread only. Never touches gameplay RNG or an already-created effect.
internal sealed class MuzzleChoice {
 readonly Func<bool> ocean;
 readonly Func<object> battle;
 readonly Random rng;
 object currentBattle;
 // The Ocean UI expects this wire token for the primary artwork (4-3c).
 const string Primary="4-3a";
 string mode=Primary;
 internal MuzzleChoice(Func<bool> present,Func<object> engagement,Random rand){ocean=present;battle=engagement;rng=rand;}
 internal void Reset(){currentBattle=null;mode=Primary;}
 // Check before the first draw or selection, even on a same-scene restart.
 internal bool Enabled{
  get{
   object active=battle();
   if(!ReferenceEquals(currentBattle,active)){currentBattle=active;mode=Primary;}
   return active!=null && ocean();
  }
 }
 internal static bool Valid(string s){return s==Primary||s=="4-3b"||s=="4-3c"||s=="1"||s=="random";}
 // Default draws do not need a plugin registry lookup. Set always checks the current battle.
 internal string Current(){return mode==Primary||!Enabled?Primary:mode;}
 internal bool WantsCache1 {get{return Current()!=Primary;}}
 internal bool Set(string s){if(!Enabled||!Valid(s))return false;mode=s=="1"||s=="random"?s:Primary;return true;}
 internal bool ChooseOne(){string s=Current();return s=="1"||(s=="random"&&rng.Next(2)==1);}
}
/// Optional integration point. No dependency on any WotsOcean assembly.
public static class MuzzleStyleApi {
 internal static MuzzleChoice policy;
 public static int ApiVersion {get{return 2;}}
 public static bool CanSwitch {get{return policy!=null&&policy.Enabled;}}
 public static string GetMode(){return policy==null?"4-3a":policy.Current();}
 public static bool TrySetMode(string mode){return policy!=null&&policy.Set(mode);}
}
}
