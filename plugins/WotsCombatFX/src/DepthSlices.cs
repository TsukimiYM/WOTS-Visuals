using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tsukimi.NavalFX {
internal sealed partial class Visuals {
    const int MaxLayers=8;
    internal int SlicedVolumes,PeakVolumePasses;
    readonly Group[] groups;
    readonly Pass[] passes;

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
        internal bool DrawDrops;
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
    void Submit(CommandBuffer buffer,int drawn){
        // Only admitted volumes can affect a cluster. Cards keep their centre
        // sort. All planning storage is fixed at construction and contains no
        // references to cameras, objects, parameter blocks or GPU resources.
        for(int i=0;i<drawn;i++){
            Projection box=drawList[i].Bounds;
            groups[i]=new Group{Parent=i,Count=1,Near=box.Near,Far=box.Far};
            if(drawList[i].Params==null)continue;
            for(int j=0;j<i;j++)
                if(drawList[j].Params!=null && box.Overlaps(drawList[j].Bounds))Join(i,j);
        }
        int count=0,volumes=0;
        for(int i=0;i<drawn;i++){
            var item=drawList[i];
            Group g=groups[Root(i)];
            if(g.Count==1){
                passes[count++]=new Pass{Item=i,Id=item.Id,Depth=item.Depth,DrawDrops=item.Drops!=null};
                if(item.Params!=null)volumes++;
                continue;
            }

            SlicedVolumes++;
            int layers=g.Count>8?4:(art.Tile==512?MaxLayers:6);
            float width=(g.Far-g.Near)/layers;
            float lo=g.Near;
            bool first=true;
            for(int k=0;k<layers;k++){
                float hi=k+1==layers?g.Far:g.Near+width*(k+1);
                if(lo<item.Bounds.Far && hi>item.Bounds.Near && hi>lo){
                    // Use the same sort key and boundaries even for members
                    // spanning only part of this slab. Draw spray streaks once,
                    // after the nearest occupied slab of their parent volume.
                    passes[count++]=new Pass{Item=i,Id=item.Id,Depth=(lo+hi)*.5f,
                        Near=lo,Far=hi,DrawDrops=first && item.Drops!=null};
                    first=false;volumes++;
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
            buffer.DrawMesh(item.Mesh,item.Matrix,item.Mat,0,0,item.Params);
            if(p.DrawDrops)buffer.DrawMesh(item.Drops,item.Matrix,item.Mat,0,1,item.Params);
        }
    }
}
}
