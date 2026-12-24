using UnityEngine;
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
// Real cameras / RenderTexture pixels with types loaded from the shipping DLL. No WOTS process or game objects are patched.
[ExecuteInEditMode]
internal sealed class CetoNestedSurrogate : MonoBehaviour {
    internal Camera ReflCam, MaskCam, DepthCam;
    internal Shader MaskShader, DepthShader;
    internal bool EnabledSurrogate;
    internal int Calls;
    void OnWillRenderObject() {
        if (!EnabledSurrogate) return;
        Camera cur = Camera.current;
        if (cur == null || cur == ReflCam || cur == MaskCam || cur == DepthCam) return;
        Calls++;
        if (ReflCam != null) ReflCam.Render();
        if (MaskCam != null && MaskShader != null) MaskCam.RenderWithShader(MaskShader, "OceanMask");
        if (DepthCam != null && DepthShader != null) DepthCam.RenderWithShader(DepthShader, "RenderType");
    }
}
internal static partial class SalvoCheck {
    internal static int CheckLarge(Type vt,Func<object> make3D,int tile,string dir){
        checks=0;mark=Activator.CreateInstance(vt.Assembly.GetType("Tsukimi.NavalFX.FxAudit+Mark"));var all=new List<GameObject>();
        v=make3D();
        var audit=vt.GetField("Audit",B).GetValue(v);var large=audit.GetType().GetProperty("Item",B).GetValue(audit,new object[]{4});
        var eye=new GameObject("main compositor").AddComponent<Camera>();eye.enabled=false;eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=Color.black;
        eye.transform.position=new Vector3(0,500,-900);eye.transform.LookAt(Vector3.zero);eye.nearClipPlane=1;eye.farClipPlane=4000;eye.fieldOfView=5;
        eye.cullingMask=(1<<4)|(1<<30);eye.depthTextureMode=DepthTextureMode.Depth;var rt=new RenderTexture(1536,900,24);rt.Create();eye.targetTexture=rt;
        var other=new GameObject("horizon compositor").AddComponent<Camera>();other.CopyFrom(eye);other.enabled=false;other.transform.position=eye.transform.position;
        other.transform.rotation=eye.transform.rotation;other.cullingMask=unchecked((int)2147483904u);other.targetTexture=rt;other.farClipPlane=20000;
        var rtSub=new RenderTexture(256,256,16);rtSub.Create();
        var reflCam=new GameObject("ceto reflection").AddComponent<Camera>();reflCam.CopyFrom(eye);reflCam.enabled=false;reflCam.cullingMask=1<<30;reflCam.targetTexture=rtSub;
        var maskCam=new GameObject("ceto mask").AddComponent<Camera>();maskCam.CopyFrom(eye);maskCam.enabled=false;maskCam.cullingMask=1<<4;maskCam.targetTexture=rtSub;
        var depthCam=new GameObject("ceto depth").AddComponent<Camera>();depthCam.CopyFrom(eye);depthCam.enabled=false;depthCam.cullingMask=1<<30;depthCam.targetTexture=rtSub;
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.layer=4;floor.transform.localScale=new Vector3(260,.22f,300);floor.transform.position=new Vector3(0,-.11f,0);
        var mat=new Material(Shader.Find("Unlit/Color"));mat.color=Color.black;floor.GetComponent<Renderer>().sharedMaterial=mat;
        var ceto=floor.AddComponent<CetoNestedSurrogate>();
        ceto.ReflCam=reflCam;ceto.MaskCam=maskCam;ceto.DepthCam=depthCam;
        ceto.MaskShader=Shader.Find("Unlit/Color");ceto.DepthShader=Shader.Find("Unlit/Color");
        ceto.EnabledSurrogate=true;
        active=eye;Camera.onPreCull+=Pre;Camera.onPostRender+=Post;
        try{
            for(int j=0;j<6;j++)for(int i=0;i<6;i++)Spawn(Source(all,new Vector3((i-2.5f)*19,-.35f,(j-2.5f)*23)),0);
            Ok(Count(v,"Live")==36&&Count(v,"BudgetFallback")==0,"all 36 simultaneous large effects admitted before first image");
            now=0;eye.Render();Ok(Count(large,"First")==0&&Native(all),"blank first frame never replaces original");
            now=.62f;ceto.Calls=0;eye.Render();Debug.Log("[NavalFX salvo detail] first="+Count(large,"First")+" witness="+Count(large,"WillRender")+" native="+Native(all)+" cetoCalls="+ceto.Calls+" "+Call(v,"DirectSummary"));
            Ok(ceto.Calls>=1&&Count(large,"First")==36&&Count(large,"WillRender")==36&&Native(all)&&Count(v,"depth")==0,"36/36 submitted and rendered under active Ceto Render()+RenderWithShader() nested passes; stack clean");
            now=2.5f;ceto.Calls=0;eye.Render();Ok(ceto.Calls>=1&&Count(large,"CoreRendered")==36,"36/36 core-stage renders under Ceto nested passes");
            Ok(Count(v,"WaterDraws")==72&&Count(v,"PeakWaterSteps")<36&&Count(v,"DropDraws")==0,"both volleys used the 3D path without extra droplets at reduced sampling, peak="+Count(v,"PeakWaterSteps"));
            Ok(CountBright(rtSub,20)==0,"last nested depth target has no replacement cards");
            var pic=Read(rt);try{
                var pixels=pic.GetPixels32();int min=int.MaxValue,total=0;
                foreach(var g in all){
                    var pos=g.transform.position;pos.y=0;var s=eye.WorldToScreenPoint(pos);int n=0;
                    for(int k=-2;k<=34;k++)for(int j=-22;j<=22;j++){
                        int x=(int)s.x+j,y=(int)s.y+k;if(x<0||x>=rt.width||y<0||y>=rt.height)continue;
                        var c=pixels[y*rt.width+x];if(c.r>20||c.g>20||c.b>20)n++;}
                    min=Math.Min(min,n);total+=n;}
                Ok(min>12,"36 spatially separated readback regions each have visible spray under Ceto nesting: min="+min+" total="+total);
                File.WriteAllBytes(Path.Combine(dir,"salvo-36-"+tile+".png"),pic.EncodeToPNG());
            }finally{UnityEngine.Object.DestroyImmediate(pic);}
            ceto.EnabledSurrogate=false;
            int seen=Count(v,"Shown");other.Render();Ok(Count(v,"Shown")==seen&&Native(all),"nonplayer render target cannot claim a water effect");
            active=other;other.Render();Ok(Count(v,"Shown")==seen&&Native(all),"actual horizon-style camera mask excludes native layer 30");
            active=eye;eye.farClipPlane=800;eye.Render();Ok(Count(v,"Shown")==seen&&Native(all),"clip plane, not stale view, chooses all-native");
            eye.farClipPlane=4000;eye.fieldOfView=9;now=3.1f;ceto.EnabledSurrogate=true;eye.Render();Ok(Count(v,"Shown")==seen+36&&Native(all),"changed player lens resumes 36 existing effects under Ceto nesting");
            Call(v,"Pre",eye,true,false,now);Ok(!Native(all),"main pass really hides only visible native particle renderers");
            Call(v,"Pre",other,false,true,now);Ok(Native(all),"nested horizon pass preserves native in its own culling domain");
            Call(v,"Post",other);Ok(!Native(all),"outer view restored after nested horizon");Call(v,"Post",eye);Ok(Native(all),"post-render releases all flags");
            for(int q=0;q<70;q++)Spawn(Source(all,new Vector3((q%9-4)*11,-.4f,(q%7-3)*12)),2.8f);
            now=3.3f;eye.Render();Ok(Count(v,"PeakTracked")==96&&Count(v,"BudgetFallback")==10,"106-event overload: tracked bound 96; 10 native overflow");
            Ok(Count(v,"PeakDrawn")<=48&&Count(v,"PeakDrawn")>=36&&Count64(v,"PeakFill")<=(long)rt.width*rt.height*3L&&Native(all),
              "hard limits hold: peak draw="+Count(v,"PeakDrawn")+" cropped fill="+Count64(v,"PeakFill")+"; overflow left native");
            foreach(var g in all)Call(v,"NativeReturn",g,g);Call(v,"Tick",20f);Ok(Count(v,"Live")==0&&Native(all),"all 106 return/expire; no leaked suppression or retained active event");
            // Close-up 3D explosionLarge + 12-shell battleship salvo + FloatingOrigin shift under Ceto nesting!
            var blasts=new List<GameObject>();
            eye.transform.position=new Vector3(0,12,-28);eye.transform.LookAt(new Vector3(0,2,0));eye.fieldOfView=40;
            reflCam.transform.position=eye.transform.position;reflCam.transform.rotation=eye.transform.rotation;reflCam.fieldOfView=40;
            maskCam.transform.position=eye.transform.position;maskCam.transform.rotation=eye.transform.rotation;maskCam.fieldOfView=40;
            depthCam.transform.position=eye.transform.position;depthCam.transform.rotation=eye.transform.rotation;depthCam.fieldOfView=40;
            var big1=Source(blasts,new Vector3(-3,1,0),"explosionLarge");var big2=Source(blasts,new Vector3(0,1,0),"explosionLarge");var big3=Source(blasts,new Vector3(3,1,0),"explosionLarge");
            Spawn(big1,0f);Spawn(big2,0f);Spawn(big3,0f);
            now=.5f;ceto.Calls=0;eye.Render();
            int closePx=CountBright(rt,20);
            Ok(ceto.Calls>=1&&closePx>5000&&Native(blasts),"3 close-up 3D explosionLarge render under auto 3x budget + Ceto nesting: px="+closePx);
            int directBefore=Count(v,"DirectAccepted");
            for(int k=0;k<12;k++){var h=Source(blasts,new Vector3((k-5.5f)*1.5f,1.5f,0),"impact_large_shell");Spawn(h,0f);}
            Ok(Count(v,"DirectAccepted")==directBefore+12&&Count(v,"DirectBudget")==0,"12-shell battleship broadside accepted without DirectCap=4 bottleneck");
            // Independently time close-up compositing with identical camera and no game AI; synchronize GPU each three draws.
            var tm=new Texture2D(1,1,TextureFormat.RGB24,false);
            for(int mode=0;mode<2;mode++){
                active=mode==0?eye:null;
                var timings=new List<double>();var prev=RenderTexture.active;
                for(int batch=-1;batch<11;batch++){
                    var sw=System.Diagnostics.Stopwatch.StartNew();
                    for(int render=0;render<3;render++)eye.Render();
                    RenderTexture.active=rt;tm.ReadPixels(new Rect(0,0,1,1),0,0,false);
                    sw.Stop();RenderTexture.active=prev;if(batch>=0)timings.Add(sw.Elapsed.TotalMilliseconds/3);
                }
                timings.Sort();Debug.Log("[NavalFX bench] 1536x900 nested; 3 Mag + 12 Heavy; "+(mode==0?"plugin":"empty native fixture")+" median/p90 ms="+timings[5].ToString("0.000")+"/"+timings[9].ToString("0.000"));
            }
            active=eye;UnityEngine.Object.DestroyImmediate(tm);
            foreach(var bgo in blasts)Call(v,"NativeReturn",bgo,bgo);
            Call(v,"ShiftOrigin",new Vector3(100,0,0));
            eye.transform.position-=new Vector3(100,0,0);
            floor.transform.position-=new Vector3(100,0,0);
            now=.8f;eye.Render();
            int shiftedPx=CountBright(rt,20);
            Ok(shiftedPx>5000,"detached 3D volumes follow FloatingOrigin shift cleanly: px="+shiftedPx);
            floor.transform.position+=new Vector3(100,0,0);
            foreach(var bgo in blasts)UnityEngine.Object.DestroyImmediate(bgo);
            Call(v,"Close");
            return checks;
        }finally{
            Camera.onPreCull-=Pre;Camera.onPostRender-=Post;if(v!=null)Call(v,"Close");v=null;active=null;
            foreach(var g in all)UnityEngine.Object.DestroyImmediate(g);
            foreach(var c in new Camera[]{eye,other,reflCam,maskCam,depthCam}){c.targetTexture=null;UnityEngine.Object.DestroyImmediate(c.gameObject);}
            rt.Release();rtSub.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(rtSub);
            UnityEngine.Object.DestroyImmediate(floor);UnityEngine.Object.DestroyImmediate(mat);
        }
    }
}
