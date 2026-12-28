using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tsukimi.NavalFX {
internal sealed partial class Visuals {
    const int MaxLayers=8;
    internal int SlicedVolumes,PeakVolumePasses;
    internal int EmptyPasses;
    Group[] groups;
    Pass[] passes;

    // Conservative bounds in this camera only. A shared screen rectangle alone
    // is insufficient: if the Z intervals are disjoint, one draw each is exact.
    struct Projection {
        internal float Center,Near,Far;
        internal Vector4 Screen;
        internal bool Overlaps(Projection other){
            return Near<other.Far && other.Near<Far &&
                Screen.x<other.Screen.z && other.Screen.x<Screen.z &&
                Screen.y<other.Screen.w && other.Screen.y<Screen.w;
        }
    }
    struct Group {
        internal int Parent,Count;
        internal float Near,Far;
    }
    struct Pass {
        internal int Item,Id;
        internal float Depth,Near,Far;
        internal bool DrawDrops,DrawBody,DrawRig;
    }
    sealed class ByLayer:IComparer<Pass> {
        internal static readonly ByLayer Instance=new ByLayer();
        public int Compare(Pass a,Pass b){
            int order=b.Depth.CompareTo(a.Depth);
            // Never sort a shared layer by either member's changing box depth.
            return order!=0?order:a.Id.CompareTo(b.Id);
        }
    }

    int Root(int i){
        while(groups[i].Parent!=i){
            groups[i].Parent=groups[groups[i].Parent].Parent;
            i=groups[i].Parent;
        }
        return i;
    }
    void Join(int i,int j){
        int a=Root(i),b=Root(j);
        if(a==b)return;
        if(groups[a].Count<groups[b].Count){int tmp=a;a=b;b=tmp;}
        groups[b].Parent=a;
        groups[a].Count+=groups[b].Count;
        groups[a].Near=Mathf.Min(groups[a].Near,groups[b].Near);
        groups[a].Far=Mathf.Max(groups[a].Far,groups[b].Far);
    }
    // Preserve the original overlap graph, slab cuts, sort keys, and ray grid.
    // Remove only slabs which cannot contain the initial, unwarped RG lookup.
    // Expanding by a *whole* march cell covers both jitter and fractional cuts.
    static void SignalDepth(ref DrawCmd item,Candidate z,float scale,float steps,Vector3 normal,float cameraMagnitude,bool multiple){
        Slot s=z.Slot;
        var a=s.Volume.Frames[z.Ka];var b=s.Volume.Frames[z.Kb];
        if((!a.HasSignal&&!b.HasSignal)||(s.CacheOne&&z.Sec<=.055f)){
            // The Cache1 jets have their own pass. At <=55 ms both volume
            // handoff ramps are zero, even with an emissive frame.
            item.Mesh=null;return;
        }
        if(s.CacheOne||!multiple||Mathf.Abs(normal.sqrMagnitude-1)>.001f)return; // registered art warps smoke sampling; conservatively keep its whole real proxy
        Vector3 lo=a.HasSignal?a.SignalLo:b.SignalLo,hi=a.HasSignal?a.SignalHi:b.SignalHi;
        if(b.HasSignal){lo=Vector3.Min(lo,b.SignalLo);hi=Vector3.Max(hi,b.SignalHi);}
        Vector3 axis=Quaternion.Inverse(s.Rotation)*normal;
        float center=z.Bounds.Center+Vector3.Dot(axis,(lo+hi)*.5f-(z.UnionLo+z.UnionSize*.5f))*scale;
        Vector3 size=hi-lo;
        float half=(Mathf.Abs(axis.x)*size.x+Mathf.Abs(axis.y)*size.y+Mathf.Abs(axis.z)*size.z)*scale*.5f;
        float pad=Mathf.Max(.55f,z.UnionSize.magnitude/steps)*scale*1.01f+.003f+
            .00005f*(Mathf.Abs(center)+s.Pos.magnitude+cameraMagnitude);
        item.SignalNear=center-half-pad;item.SignalFar=center+half+pad;
    }
    void Submit(CommandBuffer buffer,int drawn,Camera camera,float now,LightingState lit,Vector4 fog){
        // Only admitted volumes can affect a cluster. Cards keep their centre
        // sort. All planning storage is grown when the event array expands and contains no
        // references to cameras, objects, parameter blocks or GPU resources.
        for(int i=0;i<drawn;i++){
            if(drawList[i].WithRig)RecordRig(buffer,drawList[i],camera,now,lit,fog,Vector4.zero,true);
            Projection box=drawList[i].Bounds;
            groups[i]=new Group{Parent=i,Count=1,Near=box.Near,Far=box.Far};
            if(drawList[i].Params==null)continue;
            for(int j=0;j<i;j++)
                if(drawList[j].Params!=null && box.Overlaps(drawList[j].Bounds))Join(i,j);
        }
        int count=0,volumes=0;
        for(int i=0;i<drawn;i++){
            var item=drawList[i];
            if(!item.Mesh&&!item.WithRig){EmptyPasses++;continue;}
            Group g=groups[Root(i)];
            if(g.Count==1 && !(item.WithRig&&item.Mesh)){
                passes[count++]=new Pass{Item=i,Id=item.Id,Depth=item.Depth,DrawBody=item.Mesh!=null,DrawRig=item.WithRig,DrawDrops=item.Drops!=null};
                if(item.Params!=null&&item.Mesh)volumes++;
                continue;
            }
            SlicedVolumes++;
            bool singleArt=g.Count==1&&item.WithRig&&item.Mesh!=null;
            int layers=singleArt?MaxLayers:(g.Count>8?4:(art.Tile==512?MaxLayers:6));
            // The artist used a fixed-width depth interval during the fire-smoke handoff.
            // A tight per-frame AABB changes the integral and briefly brightens the interior.
            // Use an emitter-local axis anchor and width, independent of camera zoom/frustum.
            // An orthographic or overlapping group still owns its ordinary sorting interval.
            if(singleArt){
                var z=item.Rig;var slot=z.Slot;
                float len=MuzzleFlashRig.Presets[slot.Family-10].PyroLenM*.1f*slot.Gain;
                Vector3 center=slot.Pos+slot.Rotation*new Vector3(0,.13f*len,.65f*len);
                float centerZ=Vector3.Dot(center-camera.transform.position,camera.transform.forward);
                float half=1.1f*len;
                // Widen only at an endpoint when necessary for the measured combined proxy.
                g.Near=Mathf.Min(g.Near,centerZ-half);g.Far=Mathf.Max(g.Far,centerZ+half);
            }
            float width=(g.Far-g.Near)/layers,lo=g.Near;
            bool first=true;
            for(int k=0;k<layers;k++){
                float hi=k+1==layers?g.Far:g.Near+width*(k+1);
                if(lo<item.Bounds.Far && hi>item.Bounds.Near && hi>lo){
                    Projection body=item.WithRig?item.Rig.VolumeBounds:item.Bounds;
                    bool volume=item.Mesh!=null&&hi>body.Near&&lo<body.Far&&
                        !(item.SignalFar>item.SignalNear&&(hi<item.SignalNear||lo>item.SignalFar));
                    Projection rig=item.Rig.RigBounds;
                    bool hasRig=item.WithRig&&hi+width*.12f>rig.Near&&lo-width*.12f<rig.Far;
                    if(volume||hasRig){
                        passes[count++]=new Pass{Item=i,Id=item.Id,Depth=(lo+hi)*.5f,Near=lo,Far=hi,DrawBody=volume,DrawRig=hasRig,DrawDrops=volume&&first&&item.Drops!=null};
                        if(volume){first=false;volumes++;}
                    }else EmptyPasses++;
                }
                lo=hi;
            }
        }
        PeakVolumePasses=Math.Max(PeakVolumePasses,volumes);
        if(count>1)Array.Sort(passes,0,count,ByLayer.Instance);
        for(int k=0;k<count;k++){
            Pass p=passes[k];
            var item=drawList[p.Item];
            // DrawMesh records a snapshot of the block. The next slice reuses
            // it, and Apply clears it before this slot is used in another view.
            if(item.Params!=null)item.Params.SetVector(Property.DepthSlice,new Vector4(p.Near,p.Far,0,0));
            if(p.DrawBody)buffer.DrawMesh(item.Mesh,item.Matrix,item.Mat,0,0,item.Params);
            if(p.DrawRig)RecordRig(buffer,item,camera,now,lit,fog,new Vector4(p.Near,p.Far,0,0),false);
            if(p.DrawDrops)buffer.DrawMesh(item.Drops,item.Matrix,item.Mat,0,1,item.Params);
        }
    }
}
}
