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
    static WaveOverlay Sample(int i,float angle,Texture tex){
        float theta=i*angle, r=angle==0?0:2.4f/angle;
        float x=r*(1-Mathf.Cos(theta)),z=angle==0?2.4f*i:r*Mathf.Sin(theta);
        float yaw=angle==0?0:theta+.24f;
        var n=new WaveOverlay { NormalizedAge=.14f-i*.016f };
        n.FoamTex.tex=tex;
        for(int k=0;k<4;k++){
            float u=k==1||k==2?1:-1, v=k>=2?1:-1;
            n.Corners[k]=new Vector4(x+u*Mathf.Cos(yaw)+v*Mathf.Sin(yaw),0,
                z-u*Mathf.Sin(yaw)+v*Mathf.Cos(yaw),1);
        }
        return n;
    }
    static void Turns(){
        var f=new WakeRendererHarness.Fixture();
        var nodes=new NativeWakeNodes();var aft=f.Ship.foamTrails[1];
        var source=new WakeRenderer.ShipNode{Ship=f.Ship,Emitter=aft,Part=WakeRenderer.FoamPart.Stern};
        var tex=new Texture2D();var path=new WaveOverlay[8];
        NativeWakeNodes.Stamp st;
        foreach(float bend in new[]{0f,.21f,-.21f}){
            for(int i=0;i<path.Length;i++){path[i]=Sample(i,bend,tex);aft.Enqueue(path[i]);}
            nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
            // Registration order and dictionary enumeration need not coincide.
            for(int i=7;i>=0;i--){source.Node=path[i];nodes.Add(source,out st);}
            nodes.Finish();var m=nodes.Batch(0).Mesh;
            if(bend==0){
                Check(m.vertexCount==32 && m.Indices.Count==48 && m.LongUV[3][0].y>0,
                    "straight track retains original quads, padding and batches");
            }else{
                Check(nodes.NodeCount==8 && nodes.BatchCount==1 && m.vertexCount==80 &&
                    m.Indices.Count==192 && m.Indices.TrueForAll(i=>i>=0&&i<80),"turn uses bounded private geometry "+bend);
                bool same=true;
                // In the fully bent interior the four overlapping supports use
                // the same cross sections and exactly quarter-offset UVs.
                for(int j=1;j<=5;j++)for(int u=0;u<2;u++){
                    int p=j*10+4+u,q=p+12;
                    same &= (m.Points[p]-m.Points[q]).magnitude<.00001f &&
                        m.UV[1][q].y-m.UV[1][p].y==.25f && m.LongUV[3][q].z==1;
                }
                Check(same,"matching interior rows and normalized B3 parameter "+bend);
                var copy=m.Points.GetRange(30,10);
                nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
                for(int i=0;i<8;i++){
                    GeometryUtility.Visible=i==4;source.Node=path[i];nodes.Add(source,out st);
                }
                GeometryUtility.Visible=true;nodes.Finish();
                bool stable=nodes.VertexCount==10;
                for(int j=0;j<10&&stable;j++)stable=(m.Points[j]-copy[j]).sqrMagnitude==0;
                Check(stable,"camera edge retains both neighbours without drawing them "+bend);
                nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
                path[4].Kill=true;
                for(int i=3;i<=5;i++){source.Node=path[i];nodes.Add(source,out st);}
                nodes.Finish();
                Check(nodes.VertexCount==8,"no bridge across missing station "+bend);
                path[4].Kill=false;
                nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
                for(int i=3;i<=4;i++){
                    source.Node=path[i];if(i==4)foreach(int k in new[]{0,1,2,3})path[i].Corners[k].z+=50;
                    nodes.Add(source,out st);
                }
                nodes.Finish();Check(nodes.VertexCount==8,"jump retains isolated native footprints "+bend);
            }
            foreach(var n in path)aft.Remove(n);
        }
        nodes.Dispose();
    }
    static void BowJoins(){
        foreach(float bend in new[]{0f,-.12f,.12f}){
            var f=new WakeRendererHarness.Fixture();var nodes=new NativeWakeNodes();
            var trail=f.Ship.foamTrails[0];var tex=new Texture2D();
            var src=new WakeRenderer.ShipNode{Ship=f.Ship,Emitter=trail,Part=WakeRenderer.FoamPart.Bow};
            var path=new WaveOverlay[3];
            for(int j=0;j<3;j++){
                path[j]=Sample(j,bend,tex);path[j].FoamTex.alpha=.6f+.1f*j;trail.Enqueue(path[j]);
            }
            Func<Mesh> draw=()=>{
                nodes.Begin(f.Camera,f.Engagement.allSeaUnits);
                for(int j=2;j>=0;j--){
                    NativeWakeNodes.Stamp st;src.Node=path[j];nodes.Add(src,out st);
                }
                nodes.Finish();return nodes.Batch(0).Mesh;
            };
            var m=draw();
            Check(nodes.NodeCount==3 && nodes.VertexCount==28 && nodes.BatchCount==1 &&
                m.Indices.Count==42,"three native Bow nodes, two spans in original texture batch "+bend);
            float sum=0;bool tags=true;
            for(int j=0;j<m.vertexCount;j+=4){
                float mode=m.LongUV[3][j].w;
                tags &= j<12 ? mode>=-.60f && mode<0 && m.LongUV[2][j].z==path[2-j/4].FoamTex.alpha :
                               mode==-1 && m.LongUV[3][j].z==0;
                sum+=m.LongUV[2][j].z*(mode<-.8f?1:1+mode);
            }
            Check(tags && Math.Abs(m.LongUV[3][4].w+.6f)<.00001f,
                "crest retains native alpha, gap is tagged without a new ridge "+bend);
            Check(Math.Abs(sum-2.1f)<.00001f && path[1].FoamTex.alpha==.6f+.1f,
                "shared plume conserves alpha without writing Ceto "+bend);
            var first=m.LongUV[2][12];
            Check(first.x<path[0].NormalizedAge && first.x>path[1].NormalizedAge &&
                first.w==m.LongUV[2][0].w && m.UV[0][14].y==1 &&
                Math.Abs(m.Points[12].z-Mathf.Lerp(path[0].Corners[0].z,path[1].Corners[0].z,1f/3f))<1e-6f,
                "original UVs, speed response and interpolated age and corners "+bend);
            var points=m.Points.ToArray();m=draw();
            Check(m.vertexCount==points.Length && m.LongUV[2][12].z==first.z &&
                (points[12]-m.Points[12]).sqrMagnitude==0,"frozen Bow redraw is independent of frame count "+bend);
            path[1].Kill=true;draw();Check(nodes.VertexCount==8 && m.LongUV[3][0].w==0 &&
                m.LongUV[3][4].w==0,"no retained Bow share across missing sample");
            path[1].Kill=false;path[1].FoamTex.mask=new Texture2D();draw();
            Check(nodes.VertexCount==12,"masked Bow stamp interrupts both spans");
            path[1].FoamTex.mask=null;path[1].FoamTex.tex=new Texture2D();draw();
            Check(nodes.VertexCount==12,"different texture interrupts both spans");
            path[1].FoamTex.tex=tex;path[2].NormalizedAge=0;draw();
            Check(nodes.VertexCount==20,"first frame of new Bow crest takes no weight");
            path[2].NormalizedAge=.108f;path[0].NormalizedAge=.95f;draw();
            Check(nodes.VertexCount==20,"retiring crest returns all weight before recycling");
            for(int k=0;k<4;k++)path[1].Corners[k].z+=30;
            draw();Check(nodes.VertexCount==12,"no Bow bridge across jumps or reverse travel");
            nodes.Dispose();
        }
    }
    static void LowSpeed(){
        var f=new WakeRendererHarness.Fixture();var nodes=new NativeWakeNodes();
        var src=new WakeRenderer.ShipNode{Ship=f.Ship,Emitter=f.Ship.foamTrails[0],Part=WakeRenderer.FoamPart.Bow,Node=f.Bow};
        NativeWakeNodes.Stamp st;
        foreach(float speed in new[]{-4f,0f,1f,5f,10f,15f,20f,21f,27f,35f}){
            f.Ship.currentSpeed=speed*.0514444f;
            nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(src,out st);nodes.Finish();
            var data=nodes.Batch(0).Mesh.LongUV[2][0];
            float extra=speed<=0?0:speed<=5?2.35f:speed==10?2f:speed==15?1.65f:
                speed==20?1.4054977f:speed==21?1.325f:1f;
            Check(data.x==f.Bow.NormalizedAge && data.z==f.Bow.FoamTex.alpha &&
                Math.Abs(data.w+extra)<.00001f && st.MaskAlpha==f.Bow.FoamTex.maskAlpha,
                "native age, alpha and stamp intact, outer V weight at "+speed+" kn");
        }
        f.Ship.currentSpeed=.2f;f.Bow.FoamTex.mask=new Texture2D();
        nodes.Begin(f.Camera,f.Engagement.allSeaUnits);nodes.Add(src,out st);nodes.Finish();
        Check(nodes.Batch(0).Mesh.LongUV[2][0].w==f.Bow.FoamTex.maskAlpha,"mask alpha never carries a white fade");
        nodes.Dispose();
    }
    static void FpsGuard(){
        var g=new OceanFrameGuard();int frame=0;float now=0;
        Action<float,int> run=(dt,n)=>{for(int j=0;j<n;j++){now+=dt;frame++;g.Sample(now,frame,dt);g.Sample(now,frame,dt);}};
        run(.2f,40);Check(!g.Native,"exact 5 FPS never falls back");
        run(.25f,20);Check(!g.Native,"five exact slow seconds not enough");
        run(.25f,1);Check(g.Native,"strictly >5 s of <5 FPS triggers");
        run(1f/29.9f,200);Check(g.Native,"29.9 FPS never restores");
        run(1f/30f,150);Check(g.Native,"exactly five fast seconds not enough");
        run(1f/30f,1);Check(!g.Native,"30 FPS and >5 seconds restores");
        run(.25f,19);run(.2f,1);run(.25f,2);Check(!g.Native,"neutral frame breaks slow sequence");
        g.Reset();Check(!g.Native,"battle/explicit native reset guard");
    }
    static void Main(string[] args){
        if(args.Length==1 && args[0]=="--outer-v"){
            LowSpeed();BowJoins();
            Console.WriteLine(count+" outer V checks passed");return;
        }
        FpsGuard();NativeGeometry();Turns();LowSpeed();BowJoins();WakeRendererHarness.Run();WotsOcean.OceanPlugin.Harness();
        Console.WriteLine(count+" Route A node/render/fallback checks passed");}
}
