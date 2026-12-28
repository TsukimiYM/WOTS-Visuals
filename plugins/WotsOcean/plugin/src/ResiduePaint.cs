using UnityEngine;

namespace WotsOcean
{
    internal static class Expand
    {
        internal static void Ensure<T>(ref T[] a,int count)
        {
            if(count>a.Length) System.Array.Resize(ref a,System.Math.Max(count,checked(a.Length*2)));
        }
    }
    // Unity 5.6 constant arrays pin the first upload length. Structured buffers
    // allocate only as needed and are rebound before publishing the live count.
    internal sealed class EventGpu : System.IDisposable
    {
        ComputeBuffer buffer;
        int capacity;
        internal void Upload(Material top,string name,Vector4[] values)
        {
            if(buffer==null||capacity<values.Length){
                var next=new ComputeBuffer(values.Length,16);
                try {next.SetData(values); Bind(top,name,next);}
                catch {next.Release();throw;}
                if(buffer!=null)buffer.Release();
                buffer=next;capacity=values.Length;
            }else{
                buffer.SetData(values);
                Bind(top,name,buffer);
            }
        }
        static void Bind(Material top,string name,ComputeBuffer b)
        {
            if(top)top.SetBuffer(name,b);else Shader.SetGlobalBuffer(name,b);
        }
        public void Dispose(){if(buffer!=null){buffer.Release();buffer=null;capacity=0;}}
    }
    internal sealed class PaintBatch
    {
        internal Vector4[] Pos,Data,Dir;
        internal readonly string Count;
        readonly string pos,data,dir;
        readonly EventGpu pGpu=new EventGpu(),dGpu=new EventGpu(),rGpu=new EventGpu();
        internal PaintBatch(int reserve,string count,string p,string d,string r)
        {
            Pos=new Vector4[reserve]; Data=new Vector4[reserve]; Dir=new Vector4[reserve];
            Count=count; pos=p; data=d; dir=r;
        }
        internal void Ensure(int n){Expand.Ensure(ref Pos,n);Expand.Ensure(ref Data,n);Expand.Ensure(ref Dir,n);}
        internal void Publish(Material top,int count)
        {
            if(count>0){
                Ensure(count);
                pGpu.Upload(top,pos,Pos);dGpu.Upload(top,data,Data);rGpu.Upload(top,dir,Dir);
            }
            top.SetFloat(Count,count);
        }
        internal void Release(){pGpu.Dispose();dGpu.Dispose();rGpu.Dispose();}
    }

    internal static class ResiduePaint
    {
        internal enum Kind { None, Ship, Shallow, Steep, Contact }
        internal const int ShipReserve=8, ImpactReserve=32;
        internal static readonly PaintBatch Ships=new PaintBatch(ShipReserve,"Wots_EventCount","Wots_EventSite","Wots_EventLife","Wots_EventAxis");
        internal static readonly PaintBatch Impacts=new PaintBatch(ImpactReserve,"Wots_ImpactCount","Wots_ImpactPos","Wots_ImpactData","Wots_ImpactDir");

        static float Ease(float t)
        {
            t=Mathf.Clamp01(t);
            return t*t*(3f-2f*t);
        }
        // Same two artistic controls as the existing shell pass.
        internal static Vector2 Shell(float tier)
        {
            float t=Mathf.Max(.04f,tier);
            return new Vector2(Mathf.Clamp(.24f+1.52f*Mathf.Pow(t,.86f),.25f,1.98f),
                               Mathf.Clamp(.26f+.96f*Mathf.Pow(t,.72f),.26f,1.28f));
        }
        static readonly Vector2 Large=Shell(1f);
        internal static bool Pack(int i,Kind kind,float x,float z,Vector2 heading,float seed,
            float size,float age,float duration,float opacity,float peakOpacity=1f)
        {
            if(i<0||kind==Kind.None||!(size>.02f&&size<256f&&duration>.01f&&duration<3600f
                &&age>=0f&&age<duration&&opacity>0f&&opacity<=4f&&heading.sqrMagnitude>.01f&&heading.sqrMagnitude<4f
                &&Mathf.Abs(x)<1e7f&&Mathf.Abs(z)<1e7f&&seed>=0f&&seed<=1f))return false;
            heading.Normalize();
            if(kind!=Kind.Ship){
                // Append to the existing shell batch. Broader, gentler, no flash.
                Impacts.Ensure(checked(i+1));
                float skew=kind==Kind.Shallow?.88f:kind==Kind.Steep?.10f:.45f;
                Impacts.Pos[i]=new Vector4(x,z,Large.x*1.24f,age);
                Impacts.Data[i]=new Vector4(Large.y*.74f,duration,0,seed);
                Impacts.Dir[i]=new Vector4(heading.x,heading.y,skew,0);
                return true;
            }
            Ships.Ensure(checked(i+1));
            float t=age/duration;
            float bloom=1f-Mathf.Exp(-age*.22f);
            float worn=.58f*(1f-Mathf.Exp(-age*.019f))+.42f*t;
            float strength=Ease(age/2.5f)*(1f-.77f*Ease((worn-.19f)/.74f))*(1f-Ease((t-.78f)/.22f));
            float radius=size*(.30f+.21f*bloom+.19f*worn);
            Ships.Pos[i]=new Vector4(x,z,1f/radius,worn);
            Ships.Dir[i]=new Vector4(heading.x,heading.y,.58f,seed);
            Ships.Data[i]=new Vector4(strength*Ease(opacity/Mathf.Max(.004f,peakOpacity)),.18f*age/(1f+.011f*age)+.9f*bloom,1f-Ease(worn*1.95f),0);
            return true;
        }
    }
}
