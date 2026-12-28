using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using UO=UnityEngine.Object;
using P=NavalFX.Cache4_3b.C2Plume;
public static partial class V11Proof {
 static Shader sourceShader;
 static void PrimarySequence(Func<string,bool> set){
  const int frames=49;
  var rows=new List<string>();rows.Add("family,seconds,original_visible_px,packed_visible_px,rgb_mae,changed_px,source_steps,packed_steps,burn_delta");
  var camera=eye.transform;var oldPos=camera.position;var oldRot=camera.rotation;
  var depth0=eye.depthTextureMode;
  for(int f=0;f<3;f++){
   var g=Src(0,new Vector3(0,1.2f,0));g.name=new[]{"muzzleFlashLarge","muzzleFlashMedium","muzzleFlashSmall"}[f];
   g.transform.rotation=Quaternion.Euler(-2,72,3);
   view=NewView(1,1,true);Ok(set("4-3b"),"select 4-3b by new alias in sequential source proof");
   Call(view,"Fire",g,g,0f);
   var slot=Slot(g);var instance=F(slot,"Plume");var actual=F(instance,"Art");var packed=(Material)F(actual,"material");
   var typ=f==0?P.Size.Large:f==1?P.Size.Medium:P.Size.Small;
   var original=new P(sourceShader,(Texture3D)F(plumeLib,"Field"),typ,g.transform.position,g.transform.rotation,.1f,f==0?.92f:f==1?0:.39f,.151f,g.layer,true);
   var renderer=original.volume.GetComponent<MeshRenderer>();float life=P.Lifetime(typ);float clock=f==0?1f:f==1?.645f:.475f;
   var wind=new Vector3(1.36f,0,-3.26f);var sun=(Vector3)F(Call(view,"ReadLighting"),"SunDir");
   var times=new List<float>();for(int frame=0;frame<frames;frame++)times.Add((.015f+frame/30f)*clock);
   foreach(float portion in new[]{.18f,.30f,.45f,.65f,.82f,.94f,.985f})times.Add(life*portion);
   int exact=0,visible=0;double worst=0,largestBurn=0;
   try{
    // Compare every same-time sample under identical fixed or explicitly framed reference/host views.
    for(int i=0;i<times.Count;i++){
     age=times[i];original.SetSun(sun);original.Sample(age,wind,0);
     Vector3 centre=original.volume.transform.position;float extent=original.volume.transform.localScale.magnitude;
     var pos=centre+new Vector3(.22f,.23f,-1f).normalized*Mathf.Max(2.4f,extent*1.35f);
     camera.position=pos;camera.LookAt(centre);
     var pv=view;view=null;renderer.enabled=true;eye.depthTextureMode=depth0|DepthTextureMode.Depth;
     eye.Render();var refImg=Read();var b=refImg.GetPixels32();int refInk=Ink(refImg);
     renderer.enabled=false;if(original.bounce)original.bounce.enabled=false;eye.depthTextureMode=depth0;view=pv;
     eye.Render();var packImg=Read();var a=packImg.GetPixels32();int packInk=Ink(packImg);
     long sum=0;int changes=0;for(int k=0;k<a.Length;k++){int d=RGB(a[k],b[k]);sum+=d;if(d!=0)changes++;}
     double mae=sum/(3.0*a.Length);worst=Math.Max(worst,mae);if(changes==0)exact++;if(refInk>5)visible++;
     double burn=Math.Abs(packed.GetFloat("_Burn")-original.material.GetFloat("_Burn"));largestBurn=Math.Max(largestBurn,burn);
     var authored=original.material.GetFloat("_Steps");var runtime=packed.GetFloat("_Steps");
     Ok(mae<.35&&burn<.00002&&runtime==authored&&((bool)F(slot,"CacheOne"))==false,"4-3b source frame family="+f+" sec="+age.ToString("F4")+" MAE="+mae.ToString("F6")+" changed="+changes+" visible="+packInk+" burnDelta="+burn.ToString("F6"));
     rows.Add(f+","+age.ToString("F6",CultureInfo.InvariantCulture)+","+refInk+","+packInk+","+mae.ToString("F6",CultureInfo.InvariantCulture)+","+changes+","+authored+","+runtime+","+burn.ToString("F6",CultureInfo.InvariantCulture));
     if(i==4||i==30||i==frames+3){string p=Path.Combine(qa,"4-3b-"+tile+"-family"+f+"-sample"+i);File.WriteAllBytes(p+"-source.png",refImg.EncodeToPNG());File.WriteAllBytes(p+"-packed.png",packImg.EncodeToPNG());}
     UO.DestroyImmediate(refImg);UO.DestroyImmediate(packImg);
    }
    Ok(visible>frames*.85&&largestBurn<.00002,"4-3b source sequence family="+f+" matched "+times.Count+" frames ("+exact+" exact), peak MAE "+worst.ToString("F6")+", source lifetime "+life+", visible "+visible);
   }finally{
    original.Dispose();eye.depthTextureMode=depth0;Call(view,"Close");view=null;UO.DestroyImmediate(g);
   }
  }
  camera.position=oldPos;camera.rotation=oldRot;File.WriteAllLines(Path.Combine(qa,"4-3b-frames-"+tile+".csv"),rows.ToArray());
 }
}
