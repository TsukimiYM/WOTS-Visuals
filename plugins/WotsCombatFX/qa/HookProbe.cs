using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

// Runs only inside this isolated console process. No game startup, Unity calls or file patching.
static class HookProbe {
    static string[] dirs;
    public static int Main(string[] args){
        dirs=args;
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs e){
            var name=new AssemblyName(e.Name).Name+".dll";
            foreach(var dir in dirs){
                string path=Path.Combine(dir,name);
                if(File.Exists(path))return Assembly.LoadFrom(path);
            }
            return null;
        };
        try{return Run();}catch(Exception e){
            for(;e!=null;e=e.InnerException)Console.WriteLine(e.GetType().Name+" "+e.Message);
            return 1;
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(){
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        var asm=Assembly.LoadFrom(Path.Combine(dirs[0],"NavalFX.dll"));
        var gun=asm.GetType("Tsukimi.NavalFX.GunSite",true);
        var t=(MethodInfo)gun.GetMethod("Entry",flags).Invoke(null,null);
        var host=t.DeclaringType.Assembly;
        Console.WriteLine("factory selects "+t.DeclaringType+" from "+host.Location);
        if(!String.Equals(Path.GetFullPath(host.Location),Path.GetFullPath(Path.Combine(dirs[1],"Assembly-CSharp.dll")),StringComparison.OrdinalIgnoreCase))throw new Exception("wrong host");
        var h=new Harmony("test.navalfx.v12c1.isolated");
        try{
            var tap=gun.GetMethod("Tap",flags);
            var body=PatchProcessor.GetOriginalInstructions(t);
            var g=new System.Reflection.Emit.DynamicMethod("Probe",typeof(void),Type.EmptyTypes).GetILGenerator();
            var after=(System.Collections.Generic.List<CodeInstruction>)tap.Invoke(null,new object[]{body,g});
            var match=gun.GetField("Matched",flags);
            int count=0;
            foreach(var c in after)if(c.operand is MethodInfo&&((MethodInfo)c.operand).Name=="AtMuzzle")count++;
            if(!(bool)match.GetValue(null)||count!=1)throw new Exception("missing or duplicate observer");
            var unknown=PatchProcessor.GetOriginalInstructions(t);
            unknown.RemoveAll(c=>c.operand is FieldInfo&&((FieldInfo)c.operand).Name=="muzzleFlashZOffset");
            int len=unknown.Count;
            tap.Invoke(null,new object[]{unknown,g});
            if((bool)match.GetValue(null)||unknown.Count!=len)throw new Exception("modified unknown gun site");
            Console.WriteLine("observer count=1, unrecognized shape unchanged");
            h.Patch(t,transpiler:new HarmonyMethod(tap));
            if(!(bool)match.GetValue(null))throw new Exception("patch did not match");
            var plugin=asm.GetType("Tsukimi.NavalFX.Plugin",true);
            var pool=host.GetType("ObjectPool",true);
            var ammo=host.GetType("Ammunition",true);
            const BindingFlags bp=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            h.Patch(pool.GetMethod("Instanciate",bp),postfix:new HarmonyMethod(plugin,"Out"));
            h.Patch(pool.GetMethod("Recycle",bp),prefix:new HarmonyMethod(plugin,"Back"));
            h.Patch(ammo.GetMethod("CheckWaterHit",bp),prefix:new HarmonyMethod(plugin,"WaterBegin"),finalizer:new HarmonyMethod(plugin,"WaterEnd"));
            h.Patch(ammo.GetMethod("ExplodeAmmunition",bp),prefix:new HarmonyMethod(plugin,"SelectBegin"),finalizer:new HarmonyMethod(plugin,"SelectEnd"));
            int n=0;foreach(var m in h.GetPatchedMethods())n++;
            if(n!=5)throw new Exception("expected 5 patches, found "+n);
            Console.WriteLine("isolated Harmony patches OK: "+n);
        }finally{h.UnpatchSelf();}
        foreach(var m in h.GetPatchedMethods())throw new Exception("retained patch "+m);
        Console.WriteLine("unpatched, no retained hooks");
        return 0;
    }
}
