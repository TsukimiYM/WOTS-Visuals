using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tsukimi.NavalFX {
// Whitelist actual opaque ship meshes. A depth value alone cannot distinguish a
// tall displaced wave from a deck. Never lights a water mesh or invents a flat sea.
internal sealed class HullReceivers {
    struct Entry { internal MeshRenderer R; internal MeshFilter F; internal Mesh Mesh; internal int Sub; }
    readonly List<Transform> roots=new List<Transform>();
    readonly List<Entry> entries=new List<Entry>();
    readonly List<MeshRenderer> temp=new List<MeshRenderer>();
    internal Action<List<Transform>> Roots;
    double refreshed=double.NegativeInfinity;
    internal void Invalidate(){refreshed=double.NegativeInfinity;}
    internal int Commands;
    internal void Draw(CommandBuffer cb,Camera camera,Vector3 center,float radius,Material mat,MaterialPropertyBlock props) {
        if(Roots==null||!camera||!mat||radius<=0)return;
        double now=Time.realtimeSinceStartup;
        if(now<refreshed || now-refreshed>2.0){
            refreshed=now; entries.Clear(); roots.Clear(); Roots(roots);
            foreach(var t in roots) {
                if(!t)continue;
                temp.Clear();t.GetComponentsInChildren<MeshRenderer>(true,temp);
                foreach(var r in temp) {
                    if(!r)continue;
                    var f=r.GetComponent<MeshFilter>(); if(!f||!f.sharedMesh)continue;
                    var m=f.sharedMesh;var materials=r.sharedMaterials;
                    for(int j=0;j<Math.Min(materials.Length,m.subMeshCount);j++){
                        var receiver=materials[j];
                        if(!receiver||!receiver.shader||receiver.renderQueue>2450||
                           receiver.GetTag("RenderType",true,"")!="Opaque")continue;
                        entries.Add(new Entry{R=r,F=f,Mesh=m,Sub=j});
                    }
                }
            }
        }
        float rr=radius*radius;int layers=camera.cullingMask;
        foreach(var e in entries) {
            if(!e.R||!e.F||!e.Mesh||!e.R.enabled||!e.R.gameObject.activeInHierarchy ||
               (layers&(1<<e.R.gameObject.layer))==0 || e.R.bounds.SqrDistance(center)>rr ||
               e.F.sharedMesh!=e.Mesh)continue;
            cb.DrawMesh(e.Mesh,e.R.localToWorldMatrix,mat,e.Sub,3,props);Commands++;
        }
    }
}}
