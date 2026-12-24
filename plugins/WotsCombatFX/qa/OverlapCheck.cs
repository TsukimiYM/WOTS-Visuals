using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal static partial class SalvoCheck {
    // Fixed age and event identity remove simulation motion from the camera test.
    // Y values match the checkout log. X/Z and ages are controlled fixture inputs.
    static void OverlapSource(List<GameObject> all,int id,int key,float x,float y,float z,float age){
        var g=Source(all,new Vector3(x,y,z),new[]{"splashLarge","impact_large_shell","explosionSecondary"}[key-4]);
        var t=mark.GetType();object plan=Activator.CreateInstance(t);
        t.GetField("Id",B).SetValue(plan,id);t.GetField("Key",B).SetValue(plan,key);
        Call(v,"Spawn",g,g,now-age,plan);
    }
    static void OverlapFixture(List<GameObject> all,int test,int tile){
        if(test==2){
            OverlapSource(all,11,5,-.22f,.861f,0,.54f);
            // The two water grids have different empty margins. Put the old
            // nearest-corner crossover within the same arc in both tiers.
            OverlapSource(all,12,4,.16f,0,tile==512?-.302f:-.2083f,.94f);
        }else{
            OverlapSource(all,19,5,-.13f,.578f,0,1.12f);
            OverlapSource(all,11,5,.13f,.861f,test==3?-.1159f:-.1949f,.54f);
            if(test==1){
                OverlapSource(all,12,5,-.52f,1.681f,.11f,.75f);
                OverlapSource(all,16,6,.64f,.83f,.15f,.86f);
            }
        }
    }
    // Add a second volume with blank density to force slicing without
    // changing the visible medium. Read both outcomes back from the actual GPU.
    static void Recompose(Camera eye,Func<object> make3D,bool water){
        var sources=new List<GameObject>();v=make3D();now=2;
        var dummy=new Texture3D(2,2,2,TextureFormat.RGBA32,false);
        dummy.SetPixels32(new Color32[8]);dummy.Apply(false,true);
        var cache=v.GetType().GetField(water?"volArt":"bomb",B).GetValue(v);
        var tex=cache.GetType().GetField("Tex",B);var drops=cache.GetType().GetField("Drops",B);
        var saved=(Texture3D[])tex.GetValue(cache);var tracks=drops.GetValue(cache);
        var empty=new Texture3D[saved.Length];
        for(int k=0;k<empty.Length;k++)empty[k]=dummy;
        try{
            eye.fieldOfView=43;eye.transform.position=new Vector3(0,4,-8);
            eye.transform.LookAt(new Vector3(0,1.4f,0));
            OverlapSource(sources,11,water?4:5,0,water?0:.861f,0,water?1.25f:.54f);
            eye.Render();var a=Read(eye.targetTexture);
            Color32[] single=a.GetPixels32();UnityEngine.Object.DestroyImmediate(a);
            Ok(Count(v,"PeakVolumePasses")==1 && Count(v,"SlicedVolumes")==0,"isolated single pass water="+water);
            tex.SetValue(cache,empty);drops.SetValue(cache,null);
            OverlapSource(sources,12,water?5:4,0,water?.861f:0,.1f,water?.54f:1.25f);
            eye.Render();var b=Read(eye.targetTexture);
            Color32[] sliced=b.GetPixels32();UnityEngine.Object.DestroyImmediate(b);
            long delta=0;int changed=0,visible=0;
            for(int i=0;i<single.Length;i++){
                var p=single[i];var q=sliced[i];
                if(p.r>135)visible++;
                int d=Math.Abs(p.r-q.r)+Math.Abs(p.g-q.g)+Math.Abs(p.b-q.b);
                delta+=d;if(d>=48)changed++;
            }
            Ok(visible>100 && changed<40 && delta<single.Length*2 && Count(v,"SlicedVolumes")==2 &&
               Count(v,"DropDraws")==(water?2:0) && Native(sources),
               "blank peer water="+water+" changed48="+changed+" sum="+delta+" visible="+visible+" drops="+Count(v,"DropDraws"));
        }finally{
            tex.SetValue(cache,saved);drops.SetValue(cache,tracks);
            Call(v,"Close");v=null;
            UnityEngine.Object.DestroyImmediate(dummy);
            foreach(var g in sources)UnityEngine.Object.DestroyImmediate(g);
        }
    }

    static void ClipAndRelease(Camera eye,Func<object> make3D){
        var sources=new List<GameObject>();v=make3D();now=2;
        var hook=CameraEvent.AfterForwardAlpha;int baseCount=eye.GetCommandBuffers(hook).Length;
        var mat=new Material(Shader.Find("Diffuse"));mat.color=Color.black;
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.layer=30;
        wall.GetComponent<Renderer>().sharedMaterial=mat;wall.transform.position=new Vector3(0,1,-4);
        wall.transform.localScale=new Vector3(40,40,.1f);wall.SetActive(false);
        try{
            eye.backgroundColor=Color.black;eye.transform.position=new Vector3(0,1.4f,0);
            eye.transform.rotation=Quaternion.identity;eye.fieldOfView=40;
            OverlapSource(sources,11,5,200,.861f,0,.54f);
            eye.Render();
            Ok(Count(v,"Shown")==0 && Native(sources) && eye.depthTextureMode==Off,
               "offscreen box crossing camera plane does not claim budget");
            sources[0].transform.position=new Vector3(0,.861f,.65f);
            eye.Render();
            Ok(Count(v,"Shown")==1 && CountBright(eye.targetTexture,20)>100,
               "near plane through a volume still produces pixels");
            sources[0].transform.position=new Vector3(0,.861f,0);
            OverlapSource(sources,12,4,0,0,-.3f,1.2f);
            eye.transform.position=new Vector3(0,1.4f,-9);
            eye.Render();int lit=CountBright(eye.targetTexture,20);
            wall.SetActive(true);eye.Render();int leak=CountBright(eye.targetTexture,20);
            Ok(Count(v,"SlicedVolumes")==4 && lit>1000 && leak==0 && Native(sources),
               "sliced water and fire behind opaque hull lit="+lit+" leak="+leak);
            MainPass(eye);
            Ok(Count(v,"SuppressedNow")==2 && eye.GetCommandBuffers(hook).Length==baseCount+1,
               "sliced pass holds one camera buffer and two native slots");
            Call(v,"Tick",now);
            Ok(Count(v,"SuppressedNow")==0 && eye.depthTextureMode==Off && Native(sources) &&
               eye.GetCommandBuffers(hook).Length==baseCount,"missed sliced post restores both slots and depth");
            MainPass(eye);Call(v,"Close");
            Ok(Count(v,"Live")==0 && Native(sources) && eye.depthTextureMode==Off &&
               eye.GetCommandBuffers(hook).Length==baseCount,"sliced close reclaims active buffer and both slots");
            v=null;
        }finally{
            if(v!=null)Call(v,"Close");v=null;
            UnityEngine.Object.DestroyImmediate(wall);UnityEngine.Object.DestroyImmediate(mat);
            foreach(var g in sources)UnityEngine.Object.DestroyImmediate(g);
        }
    }

    static void OverlapCheck(Type vt,Camera eye,Func<object> make3D,int tile,string dir){
        var original=eye.targetTexture;var clear=eye.backgroundColor;var prev=RenderTexture.active;
        var oldMask=eye.cullingMask;float fov=eye.fieldOfView;var oldPos=eye.transform.position;var oldRot=eye.transform.rotation;
        const int w=512,h=384;
        var rt=new RenderTexture(w,h,24);rt.Create();
        var pic=new Texture2D(w,h,TextureFormat.RGB24,false);
        bool old=Environment.GetEnvironmentVariable("NAVALFX_BASELINE")=="1";
        bool capture=Environment.GetEnvironmentVariable("NAVALFX_CAPTURE")=="1";
        string[] names={"pair","four","mixed","centers"};
        var hook=CameraEvent.AfterForwardAlpha;
        try{
            eye.targetTexture=rt;eye.fieldOfView=23;eye.backgroundColor=new Color(.25f,.34f,.43f);
            eye.cullingMask=1<<30;active=eye;eye.depthTextureMode=Off;
            int bindings=eye.GetCommandBuffers(hook).Length;
            for(int test=0;test<4;test++){
                v=make3D();now=2;eye.fieldOfView=test==1?31f:23f;
                var all=new List<GameObject>();string label=names[test]+"-"+tile;
                try{
                    OverlapFixture(all,test,tile);
                    int peak=0,at=0,visible=0;long maxSum=0;
                    Color32[] last=null;
                    using(var raw=capture?File.Create(Path.Combine(dir,label+".rgb")):null)
                    using(var csv=new StreamWriter(Path.Combine(dir,label+".csv"))){
                        csv.WriteLine("pitchTenths,changedPixels48,totalRgbDelta");
                        for(int frame=0;frame<=60;frame++){
                            float pitch=(300+frame)*.1f;
                            Vector3 center=new Vector3(0,test==1?1.66f:1.36f,0);
                            eye.transform.position=center+Quaternion.Euler(pitch,0,0)*new Vector3(0,0,-8.5f);
                            eye.transform.LookAt(center);
                            int before=Count(v,"Shown");
                            eye.Render();
                            if(Count(v,"Shown")-before!=all.Count||!Native(all)||Count(v,"SuppressedNow")!=0||
                               Count(v,"depth")!=0||eye.depthTextureMode!=Off||eye.GetCommandBuffers(hook).Length!=bindings)
                                throw new Exception("incomplete overlap pass "+label+" frame="+frame);
                            RenderTexture.active=rt;pic.ReadPixels(new Rect(0,0,w,h),0,0,false);
                            if(raw!=null){var b=pic.GetRawTextureData();raw.Write(b,0,b.Length);}
                            var pixels=pic.GetPixels32();
                            if(last!=null){
                                int changed=0;long sum=0;
                                for(int i=0;i<pixels.Length;i++){
                                    var p=last[i];var q=pixels[i];
                                    int delta=Math.Abs(p.r-q.r)+Math.Abs(p.g-q.g)+Math.Abs(p.b-q.b);
                                    if(delta>=48)changed++;
                                    sum+=delta;
                                }
                                if(changed>peak){peak=changed;at=frame;}
                                maxSum=Math.Max(sum,maxSum);
                                csv.WriteLine((300+frame)+","+changed+","+sum);
                            }else foreach(var p in pixels)if(p.r>135&&p.r>p.b+45)visible++;
                            last=pixels;
                        }
                    }
                    Debug.Log("[NavalFX overlap] "+label+" peakChanged48="+peak+" peakTotal="+maxSum+" toFrame="+at+" fire="+visible+" "+Call(v,"DirectSummary"));
                    Ok(visible>100&&Count(v,"Shown")==61*all.Count,label+" all 61 images submitted and restored");
                    if(!old){
                        Ok(Count(v,"SlicedVolumes")==61*all.Count && Count(v,"PeakVolumePasses")>all.Count &&
                           Count(v,"PeakVolumePasses")<=all.Count*(tile==512?8:6),label+" every member sliced within limits");
                        Ok(peak<(test==2?1500:128),label+" no wholesale layer swap, changed pixels="+peak);
                    }else if(test!=3)Ok(peak>1000,label+" old package exhibits a visible discontinuity");
                    foreach(var g in all)Call(v,"NativeReturn",g,g);
                    Call(v,"Tick",20f);
                    Ok(Count(v,"Live")==0&&Native(all),label+" all tails returned");
                }finally{
                    Call(v,"Close");v=null;
                    foreach(var g in all)UnityEngine.Object.DestroyImmediate(g);
                }
            }
            if(!old){
                Recompose(eye,make3D,false);
                Recompose(eye,make3D,true);
                ClipAndRelease(eye,make3D);
            }
        }finally{
            eye.cullingMask=oldMask;eye.fieldOfView=fov;eye.transform.position=oldPos;eye.transform.rotation=oldRot;
            eye.targetTexture=original;eye.backgroundColor=clear;RenderTexture.active=prev;rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pic);
        }
    }
}
