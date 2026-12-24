using System;
using System.Collections.Generic;
using Ceto;
using UnityEngine;
using WotsOcean;

static class WakeTracksHarness
{
    static int count;
    internal static void Check(bool pass,string label){
        if(!pass)throw new Exception(label);Console.WriteLine("PASS: "+label);++count;
    }
    static void NativeGeometry(){
        var f=new WakeRendererHarness.Fixture();
        var nodes=new NativeWakeNodes();var ship=f.Ship;var bow=f.Bow;
        var source=new WakeRenderer.ShipNode{Ship=ship,Node=bow,Emitter=ship.foamTrails[0],Part=WakeRenderer.FoamPart.Bow};
        bow.FoamTex.scaleUV=new Vector2(-.68f,.7f);bow.FoamTex.offsetUV=new Vector2(.13f,.04f);
        bow.Corners[2]=new Vector4(2,0,3,1); // do not reconstruct corners from ship position
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
        NativeWakeNodes.Stamp st;
        Check(nodes.Add(source,out st),"a live bow decal needs no movement or invented first station");
        nodes.Finish();var m=nodes.Batch(0).Mesh;
        Check(m.vertexCount==4 && m.Indices.Count==6 && m.Points[2].x==2 && m.Points[2].z==3,"one native quad uses four exact, already-rotated corners");
        Check(Math.Abs(m.UV[0][1].x+.55f)<1e-6f && Math.Abs(m.UV[0][2].y-.74f)<1e-6f && m.UV[1][1].x==1,
            "source UV scale/offset, mirroring and unscaled mask UV match Ceto.Blit");
        Check(m.LongUV[2][2].x==bow.NormalizedAge && m.LongUV[2][2].z==bow.FoamTex.alpha &&
            ReferenceEquals(nodes.Batch(0).Props.Values["Wots_NodeTex"],bow.FoamTex.tex),"real source alpha and native normalized age/texture drive attenuation");
        var aft=new WakeRenderer.ShipNode{Ship=ship,Node=f.Tail,Emitter=ship.foamTrails[1],Part=WakeRenderer.FoamPart.Stern};
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(aft,out st);nodes.Finish();
        var axis=nodes.Batch(0).Mesh.LongUV[3][0];
        Check(axis.x==0 && axis.y>0 && axis.y<=4.81f && axis.z>0 &&
            nodes.Batch(0).Mesh.Points[0].z==0 && f.Tail.Corners[3].z==2,"cubic support only on the private longitudinal axis, original geometry untouched");
        // A camera edge must not become the end of the track. The same
        // emitter can have its oldest registered node outside the frustum.
        float last=nodes.Batch(0).Mesh.LongUV[2][0].z;
        Check(last>0 && last<.06f*f.Tail.FoamTex.alpha,"growing track fades at oldest live stamp");
        var older=aft;older.Node=new WaveOverlay();older.Node.NormalizedAge=.65f;
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
        nodes.Add(aft,out st);GeometryUtility.Visible=false;
        Check(!nodes.Add(older,out st),"off-camera endpoint never submitted");
        GeometryUtility.Visible=true;nodes.Finish();
        Check(nodes.Batch(0).Mesh.LongUV[2][0].z==f.Tail.FoamTex.alpha,"interior sample does not fade at camera boundary");
        var rival=older;rival.Emitter=new AddFoamTrail();
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(rival,out st);nodes.Add(aft,out st);nodes.Finish();
        Check(nodes.Batch(1).Mesh.LongUV[2][0].z==last,"same texture class cannot transfer endpoint between emitters");
        f.Tail.FoamTex.mask=new Texture2D();
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(aft,out st);nodes.Finish();
        Check(nodes.Batch(0).Mesh.LongUV[3][0].y==0,"masked stern decals never expand");
        f.Tail.FoamTex.mask=null;
        var neighbor=new UnitSea();neighbor.unitData.unitSubtype=UnitSubType.Submarine;
        f.Engagement.allSeaUnits.Add(neighbor);nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(source,out st);nodes.Finish();
        Check(nodes.Batch(0).Mesh.LongUV[3][0].z==0,"bow ripple near a second low hull has no height potential");
        f.Engagement.allSeaUnits.Remove(neighbor);
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits); bow.Kill=true;
        Check(!nodes.Add(source,out st),"killed nodes disappear immediately; no private trails linger");
        bow.Kill=false;bow.Hide=true;Check(!nodes.Add(source,out st),"hidden native nodes pass through");
        bow.Hide=false;bow.Corners[0].x=float.NaN;Check(!nodes.Add(source,out st),"nonfinite corner cannot publish a replacement");
        bow.Corners[0].x=-1;
        GeometryUtility.Visible=false;Check(!nodes.Add(source,out st),"off-frustum native decals are not replaced");GeometryUtility.Visible=true;
        ship.currentSpeed=0;source.Node=f.Hull;source.Part=WakeRenderer.FoamPart.Hull;source.Emitter=ship.overlay;
        Check(nodes.Add(source,out st)&&st.Silent&&nodes.NodeCount==0,"zero hull at rest is intentional silence, not a blank private proof");
        foreach(float k in new[]{0f,.5f,8f,15f,16f,21f,27f,35f,-21f}){
            float g=NativeWakeNodes.HullGain(k*.0514444f);
            Check(g>=0&&g<=.065001f&&(Math.Abs(k)>15?g>0:g<1e-7f),"bounded smooth hull disturbance at "+k+" kn");
        }
        var shared=new Texture2D();source.Node=bow;source.Part=WakeRenderer.FoamPart.Bow;source.Emitter=ship.foamTrails[0];
        var fleetNode=new WaveOverlay();fleetNode.FoamTex.tex=shared;source.Node=fleetNode;
        for(int i=0;i<16001;i++)if(!nodes.Add(source,out st))throw new Exception("fleet fixture");
        nodes.Finish();
        bool good=nodes.BatchCount==2 && nodes.VertexCount==64004;
        for(int i=0;i<nodes.BatchCount;i++){var b=nodes.Batch(i).Mesh; good &= b.vertexCount<65535&&b.Indices.TrueForAll(ix=>ix>=0&&ix<b.vertexCount);}
        Check(good,"16,001 decals sharing one texture split into two valid 16-bit batches without dropping nodes");
        Check(ReferenceEquals(nodes.Batch(0).Mesh,m),"upload buffers and meshes are reused");
        nodes.Dispose();Check(m.destroyed,"release disposes private uploads only");
    }
    static void Main(){ NativeGeometry();WakeRendererHarness.Run();WotsOcean.OceanPlugin.Harness();
        Console.WriteLine(count+" Route A node/render/fallback checks passed");}
}
