using System;using System.IO;using System.Threading;using System.Runtime.InteropServices;using UnityEngine;
namespace Tsukimi.NavalFX {
// No filesystem probes/allocations in the constructor. Only an explicit optional-family request
// does disk IO; premultiplication/validation/paged index preparation all run off Unity's thread.
internal sealed class HotResidency {
 readonly string dir;readonly int tile;internal PlumeLibrary Ready;Prep pending;bool fault,closed,drew;int idle;
 internal int Loads,Releases;internal bool Available{get{return Ready!=null&&Ready.Shader&&Ready.Field&&Ready.Effects!=null;}}
 internal HotResidency(string root,int quality){dir=root;tile=quality;}
 sealed class Prep{
   internal string error;internal Color32[] colors;internal PageBank bank;internal volatile bool done,cancel;
   internal void Run(string path,int q){
    try{if(cancel)return;bool low=q==256;int n=low?80:128;string raw=Path.Combine(path,low?"roll80.rgba":"roll128.rgba");
     PlumeLibrary.Check(Path.Combine(path,"navalfx_cache4_3c.bundle"),"4CC1E4C426FD773946DC4734D545C4327965A066C4A6D4E77368FA53A04E0D2E");
     PlumeLibrary.Check(raw,low?"3214F8A7F1DE7B4AD1872F2FADF38168F1BBAD2CACB59961C29CB712CEA9E7DA":"499641327C0F3B85010AFF33566EF0901E2EA6543B92BC0B4280E12BDBCEC28A");
     string opt=Hot44.Root(path);PlumeLibrary.Check(Path.Combine(opt,"navalfx_hot44.bundle"),Hot44.ExpectedHash);
     if(cancel)return;byte[] b=File.ReadAllBytes(raw);if(b.Length!=n*n*n*4)throw new IOException("Optional field size");
     if(!cancel){var c=new Color32[n*n*n];var pin=GCHandle.Alloc(c,GCHandleType.Pinned);try{Marshal.Copy(b,0,pin.AddrOfPinnedObject(),b.Length);}finally{pin.Free();}colors=c;}
     if(!cancel)bank=new PageBank(opt,q);
    }catch(Exception e){error=e.Message;}finally{lock(this){if(cancel){if(bank!=null)bank.Dispose();bank=null;colors=null;}done=true;}}
   }
   internal void Cancel(){lock(this){cancel=true;if(done){if(bank!=null)bank.Dispose();bank=null;colors=null;}}}
 }
 internal void MarkSubmitted(){drew=true;idle=0;}
 // Unity 5.6 has no public GraphicsFence. Only at the retirement boundary, issue a single
 // ordered 1x1 readback AFTER all camera buffers are detached; this is a real same-device
 // completion, not just "wait N frames". Never executed while hot emits or smoke is visible.
 internal static void Fence(){
   var previous=RenderTexture.active;RenderTexture rt=null;Texture2D pixel=null;
   try{rt=RenderTexture.GetTemporary(1,1,0,RenderTextureFormat.ARGB32);Graphics.Blit(Texture2D.blackTexture,rt);
     RenderTexture.active=rt;pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);
   }finally{RenderTexture.active=previous;if(rt)RenderTexture.ReleaseTemporary(rt);if(pixel)FxResources.Release(pixel);}
 }
 void Release(){
   if(Ready==null)return;if(drew){Fence();drew=false;}
   Ready.Close();Ready=null;Releases++;idle=0;
 }
 internal void StandDown(){if(pending!=null){pending.Cancel();pending=null;}fault=false;if(Ready!=null)Release();}
 internal string Tick(bool requested,int live,bool clean){
   if(closed)return null;
   if(!requested){fault=false;
     if(pending!=null){pending.Cancel();if(pending.done)pending=null;}
     if(Ready!=null&&live==0&&clean){if(++idle>=2){try{Release();}catch(Exception ex){return "GPU retirement deferred: "+ex.Message;}}}else idle=0;
     return null;
   }
   idle=0;if(Available||fault)return null;
   // A canceled worker is cheap to ignore but must retire before another begins.
   // Rapid repeated panel toggles cannot create an unbounded pile of 8-MiB readers.
   if(pending!=null&&pending.cancel){if(!pending.done)return null;pending=null;}
   if(pending==null){var j=pending=new Prep();string p=dir;int t=tile;
    if(!ThreadPool.QueueUserWorkItem(delegate(object ignored){j.Run(p,t);})){fault=true;pending=null;return "Cannot queue prep worker";}return null;}
   if(!pending.done)return null;
   var v=pending;pending=null;PlumeLibrary lib=null;
   try{if(v.error!=null)throw new IOException(v.error);lib=new PlumeLibrary();
      lib.OpenPrepared(dir,tile,v.colors,ref v.bank);Ready=lib;Loads++;
   }catch(Exception e){if(lib!=null)lib.Close();fault=true;return e.Message;}
   finally{v.Cancel();}
   return null;
 }
 internal void Close(){if(closed)return;closed=true;StandDown();}
}
}