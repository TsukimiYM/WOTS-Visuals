using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UO=UnityEngine.Object;

public static partial class V11Proof {
    // Run the two real render planners with the same verified volume assets.
    // Render sequentially because 5.6 cannot load the same Cache1 bundle twice.
    static List<Color32[]> SliceFrames(Assembly asm,object bank,object heavy,object one,bool candidate){
        var frames=new List<Color32[]>();
        var battleId=new object();
        var selector=Make(asm.GetType("Tsukimi.NavalFX.MuzzleChoice"),(Func<bool>)(()=>true),(Func<object>)(()=>battleId),new System.Random(1));
        if(!(bool)Call(selector,"Set","1"))throw new Exception("Cache1 unavailable in slice proof");
        var events=new List<GameObject>();
        int skipped=0,rendered=0;
        for(int scene=0;scene<3;scene++){
            var v=Make(asm.GetType("Tsukimi.NavalFX.Visuals"),bank,0,0,0f,(Func<Vector3,float>)(p=>0),null,heavy,shaders.Volume,null);
            Call(v,"UseStyles",selector,one);
            try{
                for(int i=0;i<4;i++){
                    bool muzzle=false; // the replaced Cache1 art has an independent artist reference, not the previous artwork
                    var g=Src(5,new Vector3((i-1.5f)*.18f,1.2f,(i-1.5f)*.15f));
                    g.transform.rotation=Quaternion.Euler(-3,80,0);
                    events.Add(g);
                    if(muzzle){
                        g.name=i%3==0?"muzzleFlashLarge":i%3==1?"muzzleFlashMedium":"muzzleFlashSmall";
                        Call(v,"Fire",g,g,0f);
                    }else Call(v,"Spawn",g,g,0f,Activator.CreateInstance(asm.GetType("Tsukimi.NavalFX.FxAudit+Mark")));
                }
                if(N(v,"Live")!=4)throw new Exception("incomplete sample set");
                foreach(float t in new[]{.015f,.042f,.055f,.056f,.082f,.14f,.19f,.28f,.49f,.73f,1.12f,1.56f,2.2f,3.2f,4f}){
                    Call(v,"Tick",t);
                    for(int pose=0;pose<3;pose++){
                        var target=new Vector3(scene==0?1.5f:.55f,1.45f,0);
                        eye.transform.position=target+Quaternion.Euler(pose==0?7:pose==1?42:18,pose*41+2*t,0)*Vector3.back*8;
                        eye.transform.LookAt(target);
                        Call(v,"Pre",eye,true,false,t);eye.Render();Call(v,"Post",eye);
                        var pic=Read();frames.Add(pic.GetPixels32());UO.DestroyImmediate(pic);
                    }
                }
                rendered+=N(v,"Shown");
                if(candidate)skipped+=N(v,"EmptyPasses");
            }finally{
                Call(v,"Close");foreach(var g in events)UO.DestroyImmediate(g);events.Clear();
            }
        }
        Ok(rendered>400,"slice parity candidate="+candidate+" submitted="+rendered+" skipped transparent draws/slabs="+skipped);
        return frames;
    }
    static void PassParity(string root,string installed){
        eye.fieldOfView=42;eye.nearClipPlane=.1f;eye.farClipPlane=300;eye.cullingMask=1<<30;
        eye.backgroundColor=new Color(.21f,.32f,.4f,0);
        var after=SliceFrames(vt.Assembly,art,vols.GetValue(2),oneLib,true);
        string key=tile==512?"HQ":"Low";
        var old=Assembly.Load(File.ReadAllBytes(Path.Combine(root,"vendor/qa-prev/NavalFX-previous.dll")));
        var bank=Make(old.GetType("Tsukimi.NavalFX.Art"),folder,tile,shaders.Program,null);
        var heavy=Make(old.GetType("Tsukimi.NavalFX.VolumeArt"),folder,tile,null,2);
        object one=null;
        try{

            Call(bank,"WarmNoise");Call(heavy,"Want");
            for(int i=0;i<10000;i++){
                Call(bank,"Pump");Call(heavy,"Pump");
                bool ready=(bool)F(heavy,"Ready")&&((Texture3D)F(bank,"Noise")!=null);

                if(ready)break;Thread.Sleep(1);
            }
            var before=SliceFrames(old,bank,heavy,one,false);
            long changed=0;int peak=0;
            for(int j=0;j<before.Count;j++){
                for(int i=0;i<before[j].Length;i++){
                    var a=before[j][i];var b=after[j][i];int delta=RGB(a,b);
                    if(delta>0)changed++;peak=Math.Max(peak,delta);
                }
            }
            Ok(changed==0,"previous 4_4 vs new 4_4, unchanged overlapping non-muzzle groups: "+before.Count+" paired frames, changed="+changed+" max RGB sum="+peak);
        }finally{Call(heavy,"Close");Call(bank,"Close");}
    }
}
