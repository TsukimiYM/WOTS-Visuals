using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UO=UnityEngine.Object;

// Use both published plugin assemblies in one process. Do not benchmark the
// editor's source copies. This scene has no game time, random particles or UI.
public static class Gpu44 {
    const BindingFlags B=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Make(Type t,params object[] args){return Activator.CreateInstance(t,B,null,args,null);}
    static object Call(object o,string f,params object[] args){return o.GetType().GetMethod(f,B).Invoke(o,args);}
    static object Get(object o,string f){return o.GetType().GetField(f,B).GetValue(o);}
    static readonly CultureInfo ci=CultureInfo.InvariantCulture;
    static readonly Vector3 muzzle=new Vector3(1.2027f,1.3212f,6.6546f);
    static readonly Quaternion rot=Quaternion.Euler(0,78,0)*Quaternion.Euler(-16,0,0);
    static Camera cam;
    static RenderTexture rt;
    static Texture2D tiny,pixels;
    static string mode,dir,tag;
    static int tile;
    static CommandBuffer start,finish;
    static int rejects,sequence;static string proof;static Vector3 testWind=new Vector3(1.36f,0,-3.26f);

    sealed class Leg {
        internal readonly Assembly asm;
        internal readonly string label;
        internal readonly object art,lib;
        internal object view;
        internal List<GameObject> sources=new List<GameObject>();
        internal Leg(string id){
            label=id;
            string path=Path.Combine(dir,id+"/NavalFX/");
            asm=Assembly.Load(File.ReadAllBytes(path+(id=="b"?"NavalFXBaseline.dll":"NavalFX.dll")));
            art=Make(asm.GetType("Tsukimi.NavalFX.Art",true),path,tile,null,null);
            lib=Make(asm.GetType("Tsukimi.NavalFX.PlumeLibrary",true));
            string dir3=path+"Cache4_3c/"+tile;
            if(id=="b")Call(lib,"Open",dir3,tile);
            else{
                // Both delivered ZIPs embed the very same immutable 4-3c fallback. Unity cannot open
                // the identical AssetBundle twice. Share ONLY its verified shader and texture in A/B.
                foreach(var prop in new[]{"Shader","Field"})lib.GetType().GetField(prop,B).SetValue(lib,Get(a.lib,prop));
                Call(lib,"OpenOptimizations",dir3,tile);
                object fx=Get(lib,"Effects");if(fx==null||Get(fx,"Bank")==null||Get(fx,"Live")==null)throw new Exception("packaged 4_4 shader or bank not opened");
            }
            Debug.Log("[Gpu44] "+tag+" "+id+" "+asm.ManifestModule.ModuleVersionId+" "+((Shader)Get(lib,"Shader")).name);
        }
        internal int Count {get{return sources.Count;}}
        internal void Reset(int n,int size){
            if(view!=null)Call(view,"Close");
            foreach(var obj in sources)UO.DestroyImmediate(obj);
            sources.Clear();
            if(n==0){view=null;return;}
            view=Make(asm.GetType("Tsukimi.NavalFX.Visuals",true),art,0,0,0f,(Func<Vector3,float>)(p=>0),null);
            Call(view,"UsePlumes",lib,(Func<Vector3>)(()=>testWind));
            object audit=Get(view,"Audit");audit.GetType().GetField("serial",B).SetValue(audit,sequence);
            for(int j=0;j<n;j++){
                var g=new GameObject(new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[size]);
                g.layer=30;g.transform.rotation=rot;
                g.transform.position=muzzle+new Vector3(0,0,(j-(n-1)*.5f)*1.2f);
                var ps=g.AddComponent<ParticleSystem>();var em=ps.emission;em.enabled=false;ps.Stop(true);ps.Clear(true);
                sources.Add(g);
                Call(view,"Fire",g,g,0f);
            }
            if((int)Get(view,"Live")!=n)throw new Exception("count mismatch");
        }
        internal void Close(){Reset(0,0);if(label=="c"){lib.GetType().GetField("Field",B).SetValue(lib,null);}Call(lib,"Close");Call(art,"Close");}
        internal double Draw(float t,bool measure,bool capture){
            if(measure){start.Clear();finish.Clear();NavalGpuTimer.Begin(start);NavalGpuTimer.End(finish);Graphics.ExecuteCommandBuffer(start);}
            Call(view,"Tick",t);
            int submitted=(int)Get(view,"Shown");
            Call(view,"Pre",cam,true,false,t);
            if(measure){
                if((int)Get(view,"Shown")-submitted!=Count || (int)Get(view,"Live")!=Count)throw new Exception("not all effects submitted");
            }
            cam.Render();if(measure)Graphics.ExecuteCommandBuffer(finish);
            Call(view,"Post",cam);
            RenderTexture last=RenderTexture.active;RenderTexture.active=rt;
            var tex=capture?pixels:tiny;
            tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
            RenderTexture.active=last;
            if(!measure)return 0;
            double dt;
            if(!NavalGpuTimer.TryRead(out dt)){
                if(++rejects>3)throw new Exception("GPU query: "+NavalGpuTimer.Status);
                Debug.LogWarning("[Gpu44] invalid, repeat pair "+NavalGpuTimer.Status);
                return -1;
            }
            return dt;
        }
    }
    static Leg a,b;
    static void Pose(float t,bool fixedCam,float sweep){
        var tr=cam.transform;
        if(fixedCam){
            tr.position=new Vector3(5f,3.55f,22);tr.LookAt(new Vector3(5f,3.55f,7.3f));cam.fieldOfView=36;return;
        }
        float u=Mathf.Max(t,0),v=Mathf.Log(1+u);
        Vector3 target=new Vector3(4.1f+.96f*v+.136f*u,2.57f+.83f*v+.233f*u,7.26f-.326f*u+.24f*v);
        tr.position=target+Quaternion.Euler(0,sweep,0)*Vector3.forward*(12.10f+4.25f*v+.23f*u);
        tr.LookAt(target);cam.fieldOfView=32;
    }
    static object Fx(){return Get(b.lib,"Effects");}
    static long Number(object x,string key){return Convert.ToInt64(Get(x,key));}
    static void HeatPages(float time,int n){
        long whole=Number(Fx(),"PackedDraws");for(int j=0;j<260;j++){long old=Number(Fx(),"PackedDraws");b.Draw(time,false,false);
            if(Number(Fx(),"PackedDraws")-old==n)return;System.Threading.Thread.Sleep(2);}
        throw new Exception("pages did not arrive, rendered="+(Number(Fx(),"PackedDraws")-whole)+" faults="+Number(Get(Fx(),"Bank"),"Faults"));
    }
    static void Trial(StreamWriter rows,string scene,int n,float t,float angle,int id){sequence=id;
        a.Reset(n,0);b.Reset(n,0);Pose(t,false,angle);
        if(id==0&&t>1.3f&&t<10f)HeatPages(t,n);
        int reps=20;var fx=Fx();var live=Get(fx,"Live");long h0=Number(fx,"HeatDraws"),p0=Number(fx,"PackedDraws"),l0=Number(live,"Dispatches"),u0=Number(fx,"UnknownDraws");
        var left=new List<double>();var right=new List<double>();
        for(int j=-8;j<reps;j++){
            double x,y;
            if((j&1)==0){x=a.Draw(t,true,false);y=b.Draw(t,true,false);}
            else{y=b.Draw(t,true,false);x=a.Draw(t,true,false);}
            if(x<0||y<0){j--;continue;}
            if(j<0)continue;
            left.Add(x);right.Add(y);
            rows.WriteLine(string.Format(ci,"{0},{1},{2},{3:F4},{4},{5},{6},{7},{8},{9:F6},{10:F6}",tag,scene,n,t,angle,rt.width,rt.height,j,(j&1)==0?"AB":"BA",x,y));
        }
        rows.Flush();left.Sort();right.Sort();
        if(t==.45f&&Number(fx,"HeatDraws")-h0<reps*n)throw new Exception("inactive hot route");
        if(scene=="packed-smoke"&&Number(fx,"PackedDraws")-p0<reps*n)throw new Exception("inactive packed route");
        if(scene=="unseen-smoke"&&Number(live,"Dispatches")-l0<reps*n)throw new Exception("inactive unknown live route");
        Debug.Log("[Gpu44] actual "+scene+" hot="+(Number(fx,"HeatDraws")-h0)+" packed="+(Number(fx,"PackedDraws")-p0)+" unseen="+(Number(fx,"UnknownDraws")-u0)+" live="+(Number(live,"Dispatches")-l0));
        Debug.Log(string.Format(ci,"[Gpu44] {0} {1} {2:F3} -> {3:F3} ms",tag,scene,left[reps/2],right[reps/2]));
    }
    static void Compare(StreamWriter csv,string label,int count,int family,float[] ts,int seq,bool orbit,bool stationary,bool coldTest){
        sequence=seq;a.Reset(count,family);b.Reset(count,family);
        if(coldTest&&seq==0){Call(b.lib,"SuspendCache",true);Call(b.lib,"SuspendCache",false);}
        int j=0;foreach(float time in ts){
            Pose(time,stationary,orbit?Mathf.Sin(j*.21f)*67f:(-16));
            if(family!=0)cam.transform.position=muzzle+(cam.transform.position-muzzle)*(family==1?.59f:.345f);
            if(!coldTest&&seq==0&&time>1.3f)HeatPages(time,count);
            var fx=Fx();long h=Number(fx,"HeatDraws"),p=Number(fx,"PackedDraws"),l=Number(Get(fx,"Live"),"Dispatches");
            a.Draw(time,false,true);var rawA=pixels.GetPixels32();b.Draw(time,false,true);var rawB=pixels.GetPixels32();
            long sum=0,alpha=0;int changed=0,peak=0,ap=0,inter=0,union=0;var bg=rawA[0];
            for(int i=0;i<rawA.Length;i++){var x=rawA[i];var y=rawB[i];int dr=Math.Abs(x.r-y.r),dg=Math.Abs(x.g-y.g),db=Math.Abs(x.b-y.b),da=Math.Abs(x.a-y.a);
                sum+=dr+dg+db;alpha+=da;if(dr+dg+db!=0)changed++;peak=Math.Max(peak,Math.Max(dr,Math.Max(dg,db)));ap=Math.Max(ap,da);
                bool v=Math.Abs(x.r-bg.r)+Math.Abs(x.g-bg.g)+Math.Abs(x.b-bg.b)>12,w=Math.Abs(y.r-bg.r)+Math.Abs(y.g-bg.g)+Math.Abs(y.b-bg.b)>12;
                if(v||w)union++;if(v&&w)inter++;}
            double mae=sum/(3.0*rawA.Length),iou=union==0?1:(double)inter/union;long heat=Number(fx,"HeatDraws")-h,pack=Number(fx,"PackedDraws")-p,live=Number(Get(fx,"Live"),"Dispatches")-l;
            csv.WriteLine(string.Format(ci,"{0},{1},{2},{3},{4:F5},{5},{6},{7},{8},{9:F7},{10:F7},{11},{12},{13},{14:F7},{15}",tag,label,j,seq,time,heat,pack,live,rawA.Length,mae,alpha/(double)rawA.Length,peak,ap,changed,iou,union));csv.Flush();
            if(j==0&&coldTest&&(pack!=0||live!=0||changed!=0))throw new Exception("cold baseline not exact "+label+" "+seq+" "+changed);
            if(mae>1.0||(union>100&&iou<.97))throw new Exception("visible regression "+label+" "+j+" MAE="+mae+" IOU="+iou);
            if(j==0||j==ts.Length/2||j==ts.Length-1){
                string dir=Path.Combine(proof,"frames/"+tag);Directory.CreateDirectory(dir);string name=Path.Combine(dir,label+"-"+j.ToString("D3"));
                pixels.SetPixels32(rawA);File.WriteAllBytes(name+"-3c.png",pixels.EncodeToPNG());pixels.SetPixels32(rawB);File.WriteAllBytes(name+"-4_4.png",pixels.EncodeToPNG());}
            j++;
        }
    }
    static void ChangeSize(int w,int h){cam.targetTexture=null;rt.Release();UO.DestroyImmediate(rt);UO.DestroyImmediate(pixels);rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;pixels=new Texture2D(w,h,TextureFormat.RGBA32,false);}
    static float[] Range(float from,float to,int n){float[] t=new float[n];for(int i=0;i<n;i++)t[i]=Mathf.Lerp(from,to,(float)i/(n-1));return t;}
    static void Lifecycle(){
        object fx=Fx(),bank=Get(fx,"Bank"),live=Get(fx,"Live");sequence=1876;b.Reset(12,0);Pose(2.45f,false,-16);
        for(int i=0;i<3;i++)b.Draw(2.45f,false,false);
        if(Number(live,"Bytes")!=8*786432||Number(live,"Denied")<1||(int)Get(b.view,"Live")!=12)throw new Exception("pooled overflow removed an effect");
        // Verify the real guard callback releases both pools and resets source suppression. Re-enable, then end scene.
        MemoryEvidence.Snap(Path.Combine(proof,"memory.csv"),tag,"before-guard-clear");long livePeak=Number(live,"PeakBytes"),bankPeak=Number(bank,"PeakBytes");
        Call(b.view,"SetNativeOnly",true);if(Number(live,"Bytes")!=0||Number(bank,"Bytes")!=0||Get(fx,"Bank")!=null||(int)Get(b.view,"Live")!=0)throw new Exception("guard did not release resources");
        MemoryEvidence.Snap(Path.Combine(proof,"memory.csv"),tag,"after-native-guard");Call(b.view,"SetNativeOnly",false);if(Get(fx,"Bank")==null)throw new Exception("no bank after recovery");
        File.WriteAllText(Path.Combine(proof,tag+"-residency.txt"),"packedPeakBytes="+bankPeak+"\nlivePeakBytes="+livePeak+"\nliveOverflowFallbacks="+Number(live,"Denied")+"\npackedUploads="+Number(bank,"Uploads")+"\npackedEvictions="+Number(bank,"Evictions")+"\nqueuePeak="+Number(bank,"MaxQueue")+"\npostGuardBytes=0\nreopened=true\n");
    }
    static void Stress(string folder){
        ChangeSize(384,240);var fx=Fx();var bank=Get(fx,"Bank");long initialEv=Number(bank,"Evictions");MemoryEvidence.Snap(Path.Combine(proof,"memory.csv"),tag,"before-page-requests");
        // Force more distinct *actual* installed time pages than the graphics budget allows.
        for(int seed=0;seed<6;seed++){sequence=seed;b.Reset(1,0);
            foreach(float t in new float[]{1.48f,1.97f,2.47f,2.97f,3.47f,3.94f,4.99f,6.49f,7.99f,9.49f,10.99f,12.49f}){Pose(t,false,-16);HeatPages(t,1);}
        }
        MemoryEvidence.Snap(Path.Combine(proof,"memory.csv"),tag,"56-textures-live");if(Number(bank,"Bytes")!=56L*786432||Number(bank,"Evictions")<=initialEv)throw new Exception("packed LRU not exercised "+Number(bank,"Bytes"));
        // Nested overlay camera: two supported views and one rejected view, shared simulation state; then a missing Post recovered by Tick.
        sequence=3551;b.Reset(3,0);Pose(2.45f,false,-16);b.Draw(2.45f,false,false);var cam2=new GameObject("horizon fixture").AddComponent<Camera>();cam2.CopyFrom(cam);cam2.enabled=false;
        cam2.transform.position=cam.transform.position+new Vector3(0,1,-.5f);cam2.transform.LookAt(new Vector3(5,4,7));
        var old=cam.depthTextureMode;var old2=cam2.depthTextureMode;
        Call(b.view,"Tick",2.45f);Call(b.view,"Pre",cam,true,false,2.45f);Call(b.view,"Pre",cam2,false,true,2.45f);cam2.Render();Call(b.view,"Post",cam2);cam.Render();Call(b.view,"Post",cam);
        if(cam.GetCommandBuffers(CameraEvent.AfterForwardAlpha).Length!=0||cam2.GetCommandBuffers(CameraEvent.AfterForwardAlpha).Length!=0||cam.depthTextureMode!=old||cam2.depthTextureMode!=old2||Number(b.view,"SuppressedNow")!=0)throw new Exception("nested camera state not restored");
        Call(b.view,"Pre",cam,true,false,2.45f);Call(b.view,"Pre",cam2,false,false,2.45f);Call(b.view,"Tick",2.46f);
        if(cam.GetCommandBuffers(CameraEvent.AfterForwardAlpha).Length!=0||Number(b.view,"SuppressedNow")!=0)throw new Exception("interrupted camera state");
        cam2.targetTexture=null;UO.DestroyImmediate(cam2.gameObject);
        string bad=Path.Combine(dir,"bad-bank"),good=Path.Combine(dir,"c/NavalFX/Cache4_4/"+tile);Directory.CreateDirectory(bad);
        // QA staging only: a correct index but an unreadable compressed page; never edit the packages.
        File.Copy(Path.Combine(good,"pages.idx"),Path.Combine(bad,"pages.idx"),true);
        using(var f=File.Create(Path.Combine(bad,"pages.bin"))){f.SetLength(new FileInfo(Path.Combine(good,"pages.bin")).Length);}
        object fault=Make(bank.GetType(),bad,tile);fx.GetType().GetField("Bank",B).SetValue(fx,fault);sequence=0;a.Reset(1,0);b.Reset(1,0);Pose(2.45f,false,-16);
        for(int q=0;q<48&&Number(fault,"Faults")==0;q++){b.Draw(2.45f,false,false);System.Threading.Thread.Sleep(6);}
        if(Number(fault,"Faults")==0)throw new Exception("fault not detected");
        a.Draw(2.45f,false,true);var left=pixels.GetPixels32();b.Draw(2.45f,false,true);var right=pixels.GetPixels32();
        for(int k=0;k<left.Length;k++){if(!left[k].Equals(right[k]))throw new Exception("corrupt page did not draw original");}
        Call(fault,"Dispose");fx.GetType().GetField("Bank",B).SetValue(fx,bank);
        File.WriteAllText(Path.Combine(proof,tag+"-stress.txt"),"forcedLruPeak="+Number(bank,"PeakBytes")+"\nevictions="+Number(bank,"Evictions")+"\npageUploads="+Number(bank,"Uploads")+"\npageUploadMainThreadTotalMs="+(Number(bank,"WallTicks")*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("F3",ci)+"\nqueuePeak="+Number(bank,"MaxQueue")+"\ncorruptPage=originalRGBAexact\nnestedAndInterruptedCameras=restored\n");
        Lifecycle();
    }

    static void Moving(string folder){
        ChangeSize(960,720);
        using(var log=new StreamWriter(Path.Combine(proof,tag+"-moving.csv"))){
            log.WriteLine("tier,set,frame,t,base_gpu_ms,new_gpu_ms,base_wall_ms,new_wall_ms,uploads,dispatches");
            for(int path=0;path<2;path++){
                sequence=path==0?0:2111;a.Reset(4,0);b.Reset(4,0);
                Call(b.lib,"SuspendCache",true);Call(b.lib,"SuspendCache",false);
                var fx=Fx();var pages=Get(fx,"Bank");var live=Get(fx,"Live");
                for(int f=0;f<102;f++){float t=.025f+f/30f;Pose(t,false,-14+10*Mathf.Sin(f*.021f));long u=Number(pages,"Uploads"),v=Number(live,"Dispatches");
                    double x,y,wx,wy;var watch=System.Diagnostics.Stopwatch.StartNew();if((f&1)==0){x=a.Draw(t,true,false);wx=watch.Elapsed.TotalMilliseconds;watch.Reset();watch.Start();y=b.Draw(t,true,false);wy=watch.Elapsed.TotalMilliseconds;}
                    else{y=b.Draw(t,true,false);wy=watch.Elapsed.TotalMilliseconds;watch.Reset();watch.Start();x=a.Draw(t,true,false);wx=watch.Elapsed.TotalMilliseconds;}
                    if(x<0||y<0){f--;continue;}log.WriteLine(string.Format(ci,"{0},{1},{2},{3:F4},{4:F6},{5:F6},{6:F6},{7:F6},{8},{9}",tag,path==0?"packed-cold-start":"unknown-cold-start",f,t,x,y,wx,wy,Number(pages,"Uploads")-u,Number(live,"Dispatches")-v));
                }log.Flush();
            }
        }
    }

    static void Verify(){
        dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../obj/AB/"+tag));
        a=new Leg("b");b=new Leg("c");if(a.asm==b.asm)throw new Exception("DLL alias");ChangeSize(960,720);
        if(mode=="stress")Stress(dir);if(mode=="moving")Moving(dir);if(mode!="visual"&&mode!="stress"&&mode!="moving")using(var rows=new StreamWriter(Path.Combine(proof,tag+"-"+mode+".csv"))){
            rows.WriteLine("tier,scene,count,seconds,azimuth,width,height,pair,order,base_ms,candidate_ms");
            Trial(rows,"single-hot",1,.085f,0,0);Trial(rows,"four-side-hot",4,.45f,-16,0);
            Trial(rows,"unseen-four-side-hot",4,.45f,-16,2739);Trial(rows,"late-bright",4,.61f,23,1801);
            Trial(rows,"packed-smoke",4,2.45f,-16,0);Trial(rows,"unseen-smoke",4,2.45f,-16,3731);
            Trial(rows,"six-late-bright",6,.66f,25,1331);Trial(rows,"tail-unseen",1,12.6f,0,1079);}
        if(mode=="visual"){ChangeSize(512,320);
            using(var w=new StreamWriter(Path.Combine(proof,tag+"-visual.csv"))){
                w.WriteLine("tier,sequence,frame,firstPhase,time,hotDraws,packedDraws,liveDispatches,pixels,meanRGB,meanAlpha,maxRGB,maxAlpha,changedRGB,contourIoU,foreground");
                Compare(w,"fixed",1,0,Range(.015f,1.615f,49),0,false,true,false);
                Compare(w,"four-turn",4,0,Range(.075f,3.5f,59),0,true,false,false);
                Compare(w,"unseen-turn",4,0,Range(.06f,3.75f,59),3731,true,false,false);
                Compare(w,"medium",1,1,Range(.02f,5.8f,30),0,true,false,false);Compare(w,"small",1,2,Range(.02f,4.2f,27),0,true,false,false);
                Compare(w,"cold-page",4,0,new[]{2.45f,2.45f,2.45f,2.45f},0,false,false,true);
                Compare(w,"unseen-first",4,0,new[]{2.45f,2.45f,2.45f,2.45f},3911,false,false,true);
                foreach(int id in new[]{5,103,511,1023,2047,3071,4095})Compare(w,"phase"+id,1,0,new[]{.085f,.28f,.45f,.61f,.78f},id,true,false,false);
                testWind=new Vector3(-8,1,2);Compare(w,"wind-turn",4,0,new[]{.35f,.81f,1.18f,2.50f,4.25f,7.4f,12.6f,15.7f},979,true,false,false);testWind=new Vector3(1.36f,0,-3.26f);
            }
            Lifecycle();
        }
        b.Close();a.Close();
    }
    public static void Run(){
        try{
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            mode=Environment.GetEnvironmentVariable("AB_MODE");
            string tier=Environment.GetEnvironmentVariable("AB_TIER");
            cam=new GameObject("D3D11 A/B").AddComponent<Camera>();cam.enabled=false;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.175f,.135f,.124f,0);
            cam.depthTextureMode=DepthTextureMode.Depth;cam.renderingPath=RenderingPath.Forward;
            cam.nearClipPlane=.045f;cam.farClipPlane=540;cam.cullingMask=1<<30;
            rt=new RenderTexture(960,720,24,RenderTextureFormat.ARGB32);rt.Create();
            cam.targetTexture=rt;cam.aspect=(float)rt.width/rt.height;
            tiny=new Texture2D(1,1,TextureFormat.RGBA32,false);pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            proof=Path.GetFullPath(Path.Combine(Application.dataPath,"../../delivery/proof"));Directory.CreateDirectory(proof);start=new CommandBuffer();finish=new CommandBuffer();
            Debug.Log("[Gpu44] "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceVersion);
            foreach(string q in new[]{"HQ","Low"}){if(tier!="both"&&tier!=q)continue;tag=q;tile=q=="HQ"?512:256;Verify();}
            start.Release();finish.Release();cam.targetTexture=null;rt.Release();UO.DestroyImmediate(rt);
            UO.DestroyImmediate(tiny);UO.DestroyImmediate(pixels);UO.DestroyImmediate(cam.gameObject);
            Debug.Log("[Gpu44] PASS rejected="+rejects);
        }catch(Exception ex){Debug.LogError("[Gpu44] FAIL "+ex);EditorApplication.Exit(2);throw;}
    }
}
