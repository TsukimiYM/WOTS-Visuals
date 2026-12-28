using System;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UO=UnityEngine.Object;
public static partial class V11Proof {
 static int RGB(Color32 a,Color32 b){return Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);}
 static void IndependentProof(string installed){
  var a=vt.Assembly;var api=a.GetType("Tsukimi.NavalFX.MuzzleStyleApi",true);var pf=api.GetField("policy",BindingFlags.Static|BindingFlags.NonPublic);
  Ok(a.GetType("Tsukimi.NavalFX.MixWorld")==null&&vt.GetMethod("UseMix",B)==null&&!File.Exists(Path.Combine(installed,"navalfx_mix3.bundle")),"no shared world type, entry point, or compute bundle in installed candidate");
  var rt0=rt;var col=eye.backgroundColor;var items=new List<GameObject>();var rows=new List<string>();
  rt=new RenderTexture(768,512,24);rt.Create();eye.targetTexture=rt;eye.backgroundColor=new Color(.23f,.33f,.41f);
  var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);ocean=true;battle=new object();pf.SetValue(null,policy);
  view=NewView(48,0,true);
  rows.Add("renderer,tile,scenario,events,width,height,median_ms,p20_ms,p80_ms,min_ms,max_ms,drawn,shared_groups_per_render");
  Action retire=delegate{foreach(var g in items){Call(view,"NativeReturn",g,g);UO.DestroyImmediate(g);}items.Clear();Call(view,"Tick",45f);};
  Action<int,Vector3,float> add=delegate(int key,Vector3 pos,float born){var g=Src(key,pos);items.Add(g);Spawn(g,born);};
  Action<string> gold=delegate(string label){
   if(label.StartsWith("pair-"))return; // optional compared to frozen baseline by PrimarySequence; replacement 2ccc compared to its accepted artist preview by ArtCompare.
   eye.Render();var snap=Read();var pixels=snap.GetPixels32();UO.DestroyImmediate(snap);
   var expected=new Texture2D(2,2,TextureFormat.RGB24,false);if(!expected.LoadImage(File.ReadAllBytes(Path.Combine(qa,"independent-reference/"+tile+"-"+label+".png"))))throw new Exception("broken golden");
   var b=expected.GetPixels32();UO.DestroyImmediate(expected);long sum=0;int changed=0,max=0;
   for(int i=0;i<b.Length;i++){int d=RGB(pixels[i],b[i]);if(d!=0)changed++;sum+=d;max=Math.Max(max,d);}
   double mad=sum/(3.0*b.Length);
   Ok(b.Length==pixels.Length&&mad<.10&&changed<b.Length*.03,"independent golden "+label+" changed="+changed+"/"+b.Length+" RGB_MAE="+mad.ToString("F5")+" maxRGBsum="+max);
  };
  Action<string> measure=delegate(string label){var time=new List<double>();
   for(int k=-3;k<11;k++){
    var sw=System.Diagnostics.Stopwatch.StartNew();eye.Render();var rb=RenderTexture.active;RenderTexture.active=rt;pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=rb;sw.Stop();
    if(k>=0)time.Add(sw.Elapsed.TotalMilliseconds);
   }
   int groups=0;
   time.Sort();string[] vals=new string[5];int[] pick={5,2,8,0,10};for(int i=0;i<5;i++)vals[i]=time[pick[i]].ToString("F4",CultureInfo.InvariantCulture);
   int drawn=N(view,"PeakDrawn");rows.Add("independent-4-3c"+","+tile+","+label+","+items.Count+","+rt.width+","+rt.height+","+String.Join(",",vals)+","+drawn+","+groups);
   Debug.Log("[NavalFX timing] "+rows[rows.Count-1]);
  };
  Action<string> sweep=delegate(string label){
   Quaternion orig=eye.transform.rotation;Color32[] prev=null,basePixels=null;
   double worst=0;int edge=0;
   for(int i=0;i<17;i++){
    eye.transform.rotation=orig*Quaternion.Euler(0,(i-8)*.025f,0);eye.Render();var pic=Read();var p=pic.GetPixels32();UO.DestroyImmediate(pic);
    if(i==8)basePixels=p;
    if(prev!=null){int changed=0,ink=0;long sum=0;for(int j=0;j<p.Length;j++){
      int d=RGB(prev[j],p[j]);if(RGB(prev[j],prev[0])>20||RGB(p[j],p[0])>20)ink++;
      if(d>90)changed++;sum+=d;
     }
     edge=Math.Max(edge,changed);worst=Math.Max(worst,changed/(double)Math.Max(1,ink));
    }prev=p;
   }
   eye.transform.rotation=orig;eye.Render();var end=Read();var q=end.GetPixels32();UO.DestroyImmediate(end);int det=0;
   for(int i=0;i<q.Length;i++)if(RGB(basePixels[i],q[i])!=0)det++;
   Ok(worst<.035&&det==0,"small camera sweep "+label+" 17 views step=.025deg maxStrongChangedFraction="+worst.ToString("F6")+" maxPixels="+edge+" returnPoseChanged="+det);
  };
  try{
   eye.transform.position=new Vector3(0,.9f,-3.8f);eye.transform.rotation=Quaternion.identity;
   age=.54f;add(5,new Vector3(0,.57f,0),0);add(5,new Vector3(0,.57f,5),0);gold("separate");
   items[1].transform.position=items[0].transform.position;add(6,new Vector3(.39f,.65f,.04f),.19f);
   gold("dense");measure("near-three");sweep("near-three");
   eye.transform.position=new Vector3(1.3f,4f,-1.35f);eye.transform.LookAt(new Vector3(0,.9f,0));gold("high");
   items[2].transform.position=new Vector3(40,0,0);items[1].transform.position=new Vector3(0,.57f,5);
   eye.transform.position=new Vector3(0,.9f,-3.8f);eye.transform.rotation=Quaternion.identity;gold("split");retire();
   eye.transform.position=new Vector3(-.5f,1.7f,-4.2f);eye.transform.LookAt(new Vector3(0,1.08f,0));age=.94f;
   add(5,new Vector3(-.22f,.64f,0),.40f);add(4,new Vector3(.15f,0,.02f),0);gold("spray");retire();
   foreach(string mode in new[]{"4-3a","1"}){
    Ok((bool)api.GetMethod("TrySetMode").Invoke(null,new object[]{mode}),"paired muzzle scene uses "+mode);
    for(int i=0;i<2;i++){
     var g=Src(0,new Vector3(0,1.2f,(i-.5f)*.38f));items.Add(g);g.name="muzzleFlashLarge";g.transform.rotation=Quaternion.Euler(-2,82,0);Call(view,"Fire",g,g,0f);
    }
    eye.transform.position=new Vector3(2.2f,4,-9);eye.transform.LookAt(new Vector3(2.4f,1.95f,.25f));age=.6f;gold("pair-"+mode+"-060");
    age=1.5f;gold("pair-"+mode+"-150");measure("paired-"+mode);sweep("paired-"+mode);retire();
   }
   // Four separate visible contact clusters give the old per-cluster GPU work a fair, bounded comparison.
   eye.transform.position=new Vector3(0,2.1f,-8);eye.transform.LookAt(new Vector3(0,1.0f,0));age=.61f;
   for(int j=0;j<4;j++)for(int k=0;k<2;k++)add(5,new Vector3((j-1.5f)*1.62f,.60f,.03f*k),.06f*k);
   measure("eight-overlapping");sweep("eight-overlapping");retire();
   {
    // Explicit native marker pixels for both torpedo origins and unmarked/wrong-selection checkouts.
    // QA reflection uses the real installed DLL classification; no game simulation runs here.
    var f=a.GetType("Tsukimi.NavalFX.FxAudit",true).GetMethod("OtherPlumeOrigin",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
    var names=new[]{"Torpedo","Aerial_Torpedo","Unknown","Depth_Charge","Aerial_Depth_Charge","Shell","Rocket"};var enums=new[]{1,2,-1,3,4,0,6};
    for(int h=0;h<names.Length;h++){string name=names[h];bool want=h>=3;bool accept=(bool)f.Invoke(null,new object[]{enums[h]});
     var g=Src(15,Vector3.zero);items.Add(g);var gp=g.GetComponent<ParticleSystem>();var rend=g.GetComponent<ParticleSystemRenderer>();
     var mat=new Material(Shader.Find("Particles/Additive"));mat.SetColor("_TintColor",Color.magenta);rend.sharedMaterial=mat;
     var ep=new ParticleSystem.EmitParams();ep.position=new Vector3(0,.65f,0);ep.startSize=.65f;ep.startColor=Color.white;ep.startLifetime=3;ep.velocity=Vector3.zero;gp.Play();gp.Emit(ep,1);gp.Simulate(.02f,false,false);
     var m=Call(F(view,"Audit"),"New",15,"visual-source-qa",false);mark.GetField("OtherPlumeOwner",B).SetValue(m,accept);
     Aim(new Vector3(0,1.6f,-5.2f));age=.91f;player=false;eye.Render();var b0=Read();var pix0=b0.GetPixels32();UO.DestroyImmediate(b0);player=true;
     Call(view,"Spawn",g,g,0f,m);eye.Render();var b1=Read();var pix1=b1.GetPixels32();UO.DestroyImmediate(b1);
     int changed=0,marker=0;for(int i=0;i<pix0.Length;i++){if(RGB(pix0[i],pix1[i])>0)changed++;if(pix0[i].r>130&&pix0[i].b>130&&pix0[i].g<85)marker++;}
     Ok(accept==want&&(Slot(g)!=null)==want&&marker>10&&(want?changed>50:changed==0)&&rend.enabled,"torpedoPlume origin "+name+" nativeMarker="+marker+" changed="+changed+" custom="+(Slot(g)!=null));retire();UO.DestroyImmediate(mat);
    }
   }
   File.WriteAllLines(Path.Combine(qa,"independent-bench-"+tile+"-"+"current"+".csv"),rows.ToArray());
  }finally{
   if(view!=null)Call(view,"Close");view=null;foreach(var g in items)UO.DestroyImmediate(g);UO.DestroyImmediate(pixel);
   eye.targetTexture=rt0;rt.Release();UO.DestroyImmediate(rt);rt=rt0;eye.backgroundColor=col;battle=null;ocean=false;pf.SetValue(null,null);player=true;
  }
 }
}
