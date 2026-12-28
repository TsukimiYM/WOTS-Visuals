using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Tsukimi.NavalFX {
public sealed partial class Plugin {
    bool gunTap;
    // Never create a metadata reference to Ammunition.calibre. It does not exist on Steam.
    static readonly FieldInfo sizeKey=typeof(Ammunition).GetField("calibre",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
    static int VisualSize(Ammunition ammo){
        if(sizeKey==null||sizeKey.FieldType!=typeof(int))return 0; // default impact_large_shell = Heavy
        try{return (int)sizeKey.GetValue(ammo);}catch(Exception){return 0;}
    }

    void BindGunVisual(){
        LogInfo("Shell impact visual key: "+(sizeKey!=null&&sizeKey.FieldType==typeof(int)?"optional calibre":"template default Heavy"));
        if(!muzzleCfg.Value)return;
        try{
            MethodInfo target=GunSite.Entry();
            if(target==null)throw new MissingMethodException("gun iterator");
            GunSite.Matched=false;
            hook.Patch(target,transpiler:new HarmonyMethod(typeof(GunSite),"Tap"));
            gunTap=GunSite.Matched;
            if(!gunTap)throw new MissingMethodException("unique muzzle offset site");
            LogInfo("Verified gun visual observer: "+target.DeclaringType.FullName+".MoveNext after muzzleFlashZOffset");
        }catch(Exception ex){LogWarning("Gun observer unavailable; muzzle flashes stay native. "+ex.Message);}
    }
    internal static void AtMuzzle(Transform placed,GameObject prefab){
        var p=instance;
        if(!p||!p.gunTap||p.view==null||p.paused||p.guard.Native||!placed||!prefab)return;
        try{p.view.Fire(prefab,placed.gameObject,Time.time);}
        catch(Exception ex){
            p.gunTap=false;
            p.LogWarning("Gun observer suspended; using original gun visuals. "+ex.Message);
        }
    }
}

// The shell branch uses fireFX -> CreatePooled -> Translate(forward * muzzleFlashZOffset).
// Steam and the extended game keep different values on the evaluation stack. Save a
// copy of the prefab and duplicate only the Translate receiver. Observe the result
// immediately after Translate. No original instruction, argument or return value changes.
internal static class GunSite {
    internal static bool Matched;
    internal static MethodInfo Entry(){
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var t=typeof(WeaponMount);
        var factory=t.GetMethod("SpawnAmmos",flags,null,new Type[]{typeof(int),typeof(int),typeof(bool),typeof(float),typeof(float)},null)
                 ?? t.GetMethod("SpawnAmmo",flags,null,new Type[]{typeof(int),typeof(int),typeof(bool),typeof(float)},null);
        // Follow the factory's actual newobj. Some hosts retain an unused iterator clone.
        return factory==null?null:AccessTools.EnumeratorMoveNext(factory);
    }
    static bool Member(CodeInstruction c,string owner,string name){
        var m=c.operand as MemberInfo;
        return m!=null&&m.DeclaringType!=null&&m.DeclaringType.FullName==owner&&m.Name==name;
    }
    static IEnumerable<CodeInstruction> Tap(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
        var code=new List<CodeInstruction>(instructions);
        Matched=false;
        int load=-1,pool=-1,forward=-1,offset=-1,end=-1;
        for(int i=0;i<code.Count;i++){
            if(code[i].opcode!=OpCodes.Ldfld||!Member(code[i],"WeaponMount","muzzleFlashZOffset"))continue;
            if(offset>=0)return code;
            offset=i;
        }
        if(offset<0)return code;
        for(int i=Math.Max(0,offset-36);i<offset;i++){
            var c=code[i];
            if(c.opcode==OpCodes.Ldfld&&Member(c,"MountData","fireFX")&&((FieldInfo)c.operand).FieldType==typeof(GameObject))load=i;
            if(c.opcode==OpCodes.Call&&Member(c,"ObjectPoolManager","CreatePooled"))pool=i;
            if(c.opcode==OpCodes.Call&&Member(c,"UnityEngine.Vector3","get_forward"))forward=i;
        }
        if(load<0||pool<=load||forward<=pool||offset+2>=code.Count)return code;
        if(!Member(code[offset+1],"UnityEngine.Vector3","op_Multiply"))return code;
        end=offset+2;
        if(!code[end].Calls(typeof(Transform).GetMethod("Translate",new Type[]{typeof(Vector3)})))return code;
        for(int i=load+1;i<=end;i++){
            var c=code[i];var flow=c.opcode.FlowControl;
            if(c.labels.Count!=0||c.blocks.Count!=0||flow==FlowControl.Branch||flow==FlowControl.Cond_Branch)return code;
        }
        var prefab=generator.DeclareLocal(typeof(GameObject));
        code.InsertRange(end+1,new[]{new CodeInstruction(OpCodes.Ldloc,prefab),new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Plugin),"AtMuzzle"))});
        code.Insert(forward,new CodeInstruction(OpCodes.Dup));
        code.InsertRange(load+1,new[]{new CodeInstruction(OpCodes.Dup),new CodeInstruction(OpCodes.Stloc,prefab)});
        Matched=true;
        return code;
    }
}
}
