using System;
using System.Reflection;
using Ceto;
using UnityEngine;
using R=WakeRendererHarness;

namespace WotsOcean
{
    public sealed partial class OceanPlugin
    {
        static void TestSurfaceEvents()
        {
            var f=new R.Fixture();
            var plugin=Ready(f);
            var mat=plugin.top;
            var lib=Library.instance=new Library();
            var texture=new Texture2D();
            var post=typeof(WaterImpact).GetMethod("AfterCreatePooled",BindingFlags.NonPublic|BindingFlags.Static);
            Action<GameObject,GameObject> checkout=(a,b)=>post.Invoke(null,new object[]{a,b});
            Action<bool,string> test=WakeTracksHarness.Check;
            Func<float> count=()=>mat.GetFloat(ResiduePaint.Ships.Count)+mat.GetFloat(ResiduePaint.Impacts.Count);
            Func<string,GameObject> source=key=>{
                var go=new GameObject{name=key};
                go.Components.Add(new FoamFadeOverlay{foamTexture=texture});
                return go;
            };
            var template=source("sinkingFoam");
            lib.sinkingFoamObject=template;
            var clone=source("copy-with-arbitrary-name");
            var fade=clone.GetComponent<FoamFadeOverlay>();
            var n=new FoamOverlay{Age=8,Duration=500,Position=new Vector3(4,0,6)};
            n.FoamTex.tex=texture;
            fade.Enqueue(n);f.Ocean.OverlayManager.Enqueue(n);
            f.Ocean.PositionOffset=new Vector3(100,0,-25);
            checkout(source("sinkingFoam"),clone);
            checkout(source("largeFoam"),clone);
            test(SurfaceEvents.Tracked==0,"same name, shared texture and unrelated largeFoam excluded");
            checkout(template,clone);
            fade.size=24;
            f.Ocean.OceanTime.Now=5; plugin.LateUpdate();
            f.Camera.Begin();var call=R.Enter(f,f.Camera);
            test(count()==0&&R.Native(f,n,0)&&R.Native(f,n,5,new RenderTexture(2,2,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)),
                "only actual main foam pass on exact target can opt in");
            test(!R.Native(f,n)&&count()==1&&!R.Native(f,n,5)&&count()==1,"ship accepted once across repeated foam draws");
            var site=mat.GetVectorArray("Wots_EventSite")[0];
            test(site.x==104&&site.y==-19&&site.z<.09f&&site.z>.06f,"floating origin + size read after checkout");
            test(n.FoamTex.tex==texture&&n.FoamTex.alpha==.73f&&!n.Hide&&!n.Kill&&fade.size==24,"no native mutation");
            f.Child.Begin();var nested=R.Enter(f,f.Child);
            test(count()==0&&R.Native(f,n),"nested camera sees only native foam");
            R.Leave(nested); f.Child.End();Camera.current=f.Camera;
            test(count()==1&&!R.Native(f,n),"resumes parent only");
            R.Leave(call);test(count()==1&&R.Native(f,n),"material stays active until camera ends; gate closes immediately");
            f.Camera.End();test(count()==0,"camera ends with zero active events");
            Action<bool,string> pass=(native,label)=>{
                ++Time.frameCount;f.Camera.Begin();var c=R.Enter(f,f.Camera);
                test(R.Native(f,n)==native&&count()==(native?0:1),label);
                R.Leave(c);f.Camera.End();
            };
            pass(false,"paused replay");
            test(mat.GetVectorArray("Wots_EventSite")[0].Equals(site),"fixed clock keeps paint stable");
            n.Hide=true;pass(true,"hidden node");n.Hide=false;
            n.Kill=true;pass(true,"dead node");n.Kill=false;
            mat.RejectArrays=true;pass(true,"failed upload falls back before suppression");mat.RejectArrays=false;test(WakeRenderer.TakeFault()!=null,"buffer upload fault reported");
            n.FoamTex.mask=texture;pass(true,"unrecognized masked fade");n.FoamTex.mask=null;
            n.FoamTex.tex=new Texture2D();pass(true,"external texture change");n.FoamTex.tex=texture;
            f.Ocean.OverlayManager.Remove(n);pass(true,"deregistered");f.Ocean.OverlayManager.Enqueue(n);
            f.Ocean.OverlayManager.Enqueue(n);pass(true,"ambiguous registration");f.Ocean.OverlayManager.Remove(n);
            f.Ocean.FindCameraData(f.Camera).settings.disableAllOverlays=true;
            pass(true,"disabled camera overlays");f.Ocean.FindCameraData(f.Camera).settings.disableAllOverlays=false;
            // The dedicated hull overlay can keep drawing after normal wakes stop.
            var owner=f.Ship.damageableSea=new DamageableSea{parentUnitSea=f.Ship,sinkingFoam=clone};
            f.Ship.isDestroyed=true;f.Ship.isActiveAndEnabled=false;
            var phase=mat.GetVectorArray("Wots_EventAxis")[0];
            n.Age=148;
            ++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(!R.Native(f,f.Hull)&&!R.Native(f,f.Bow)&&!R.Native(f,f.Tail)&&!R.Native(f,n),"sinking hull and residue suppressed; native history continuously replaced");
            test(f.Hull.FoamTex.alpha==.73f,"no alpha writes to sinking hull");
            R.Leave(call);f.Camera.End();
            float oldAlpha=2f;
            foreach(int sec in new[]{0,5,15,30}){
                f.Bow.NormalizedAge=.08f+sec/60f;f.Tail.NormalizedAge=.05f+sec/60f;
                f.Bow.FoamTex.alpha=f.Tail.FoamTex.alpha=.6f*(1-sec/60f);
                n.Age=148+sec;n.FoamTex.alpha=.73f*(1-sec/59f);
                ++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
                test(!R.Native(f,f.Bow)&&!R.Native(f,f.Tail)&&!R.Native(f,n),"history remains claimed at battle second "+sec);
                float alpha=mat.GetVectorArray("Wots_EventLife")[0].x;
                test(alpha<=oldAlpha,"sinking residue alpha monotonic at "+sec);oldAlpha=alpha;
                R.Leave(call);f.Camera.End();
            }
            ++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(!R.Native(f,n)&&Math.Abs(mat.GetVectorArray("Wots_EventLife")[0].x-oldAlpha)<1e-6,"paused sinking stays at last simulated phase");
            f.Bow.FoamTex.alpha=f.Tail.FoamTex.alpha=.73f;n.FoamTex.alpha=.73f;

            R.Leave(call);f.Camera.End();
            EnvironmentSwitch.instance.isUnderwater=true;plugin.LateUpdate();
            test(!plugin.ownsTop&&SurfaceEvents.Tracked==0,"dive releases ship and camera state");
            EnvironmentSwitch.instance.isUnderwater=false;plugin.LateUpdate();mat=plugin.top;
            pass(false,"long ship residue recovered after camera rebind without pool checkout");
            test(phase.Equals(mat.GetVectorArray("Wots_EventAxis")[0]),"same pool object resumes the same phase");
            owner.parentUnitSea=new UnitSea();
            ++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(R.Native(f,f.Hull),"different parent cannot suppress an unrelated hull");
            R.Leave(call);f.Camera.End();
            owner.parentUnitSea=f.Ship;f.Ship.isDestroyed=false;f.Ship.isActiveAndEnabled=true;
            ++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(mat.GetTexture("Wots_WakeMap")!=null&&!call.Silent.ContainsKey(f.Hull.Corners),"stale sinking reference cannot silence a reused live ship");
            R.Leave(call);f.Camera.End();f.Ship.damageableSea=null;
            n.Age=500;pass(true,"expired node");n.Age=2;n.Duration=12;
            lib.sinkingFoamObject=null;
            pass(true,"library turnover");
            plugin.LateUpdate();test(SurfaceEvents.Tracked==0,"lost library ownership cleared");
            plugin.waterImpactEnabled=false;
            var aliased=source("aliased");
            lib.particleEffectsDictionary["airSplashShallow"]=aliased;
            lib.particleEffectsDictionary["largeFoam"]=aliased;
            checkout(aliased,clone);
            test(SurfaceEvents.Tracked==0,"ambiguous non-target prefab alias stays native");
            foreach(string key in new[]{"airSplashShallow","airSplashSteep","airHitSea"}){
                var src=source(key);lib.particleEffectsDictionary[key]=src;
                checkout(src,clone);checkout(src,clone);plugin.LateUpdate();
                test(SurfaceEvents.Tracked==1,"recheckout dedup "+key);
                pass(false,"independent of water-impact toggle "+key);
                var pos=mat.GetVectorArray("Wots_ImpactPos")[0];
                var data=mat.GetVectorArray("Wots_ImpactData")[0];
                var dir=mat.GetVectorArray("Wots_ImpactDir")[0];
                var large=WaterImpact.ComputeProfile(AmmoType.Shell,ShellType.AP,245,0,"large",0,false);
                test(mat.GetFloat(ResiduePaint.Ships.Count)==0&&pos.x==104&&pos.y==-19&&pos.w==2&&
                     pos.z>large.BaseRadiusScene&&data.x<large.Strength&&data.y==12&&data.z==0&&dir.w==0,
                     "shared impact pass, broader softer AP profile, no flash "+key);
                test(dir.z==(key=="airSplashShallow"?.88f:key=="airSplashSteep"?.1f:.45f),"profile "+key);
                clone.activeInHierarchy=false;plugin.LateUpdate();
                test(SurfaceEvents.Tracked==0,"pool return "+key);clone.activeInHierarchy=true;
            }
            checkout(lib.particleEffectsDictionary["airHitSea"],clone);
            pass(true,"checkout after disabled impact gate waits for next material update");
            plugin.waterImpactEnabled=true;plugin.LateUpdate();
            checkout(lib.particleEffectsDictionary["airHitSea"],clone);
            WaterImpact.RecordImpactInternal(5,23,32,1,0,.3f,AmmoType.Shell,ShellType.AP,245,0,"large",0,false,Vector2.zero);
            plugin.LateUpdate();++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(!R.Native(f,n)&&!R.Native(f,n,5)&&count()==2&&mat.GetVectorArray("Wots_ImpactPos")[0].x==23&&
                 mat.GetVectorArray("Wots_ImpactPos")[1].x==104,"aircraft appends once after real shell prefix");
            f.Child.Begin();nested=R.Enter(f,f.Child);
            test(count()==1&&R.Native(f,n),"auxiliary view keeps only original impact batch");
            R.Leave(nested);f.Child.End();Camera.current=f.Camera;
            test(count()==2&&!R.Native(f,n),"nested view restores mixed batch");
            R.Leave(call);f.Camera.End();test(count()==1,"camera end removes only aircraft");
            for(int j=1;j<32;j++)WaterImpact.RecordImpactInternal(5,j,32,1,0,0,AmmoType.Shell,ShellType.AP,245,0,"large",0,false,Vector2.zero);
            plugin.LateUpdate();++Time.frameCount;f.Camera.Begin();call=R.Enter(f,f.Camera);
            test(!R.Native(f,n)&&count()==33,"full old impact capacity grows to retain both shells and aircraft");
            R.Leave(call);f.Camera.End();
            clone.activeInHierarchy=false;plugin.waterImpactEnabled=false;plugin.LateUpdate();clone.activeInHierarchy=true;
            var many=new FoamOverlay[45];
            for(int j=0;j<many.Length;j++){
                var go=source("arbitrary");var em=go.GetComponent<FoamFadeOverlay>();
                var node=many[j]=new FoamOverlay();node.FoamTex.tex=texture;
                em.Enqueue(node);f.Ocean.OverlayManager.Enqueue(node);
                checkout(lib.particleEffectsDictionary["airHitSea"],go);
            }
            plugin.LateUpdate(); ++Time.frameCount; f.Camera.Begin(); call=R.Enter(f,f.Camera);
            for(int j=0;j<many.Length;j++)test(!R.Native(f,many[j]),"bounded draw "+j);
            test(count()==many.Length,"every registered surface event above old cap replaced");
            R.Leave(call);f.Camera.End();
            for(int j=0;j<30;j++)checkout(lib.particleEffectsDictionary["airHitSea"],source("pooled"));
            test(SurfaceEvents.Tracked>32,"source capacity grows");
            f.Ocean.OceanTime.Now=1;plugin.LateUpdate();
            test(SurfaceEvents.Tracked==0,"rewind drops stale checkouts");
            checkout(lib.particleEffectsDictionary["airHitSea"],clone);
            EnvironmentSwitch.instance.isUnderwater=true;plugin.LateUpdate();
            test(SurfaceEvents.Tracked==0&&!plugin.ownsTop&&count()==0,"dive releases render references");
            plugin.OnDisable();plugin.OnDestroy();
            test(RenderTexture.Live==0&&SurfaceEvents.Tracked==0,"shutdown balanced");
            Library.instance=null;
        }
    }
}
