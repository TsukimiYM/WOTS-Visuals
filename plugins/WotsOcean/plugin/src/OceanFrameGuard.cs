namespace WotsOcean
{
    internal sealed class OceanFrameGuard
    {
        internal bool Native {get;private set;}
        float previous=-1f;
        double elapsed;
        int frame=-1;
        internal void Reset(){Native=false;previous=-1f;elapsed=0;frame=-1;}
        internal void Sample(float now,int renderedFrame,float unscaledDt)
        {
            if(renderedFrame==frame)return;
            if(float.IsNaN(now)||float.IsInfinity(now)||now<0){Reset();return;}
            float dt=now-previous;int passed=renderedFrame-frame;
            bool valid=previous>=0&&dt>=0&&passed==1&&unscaledDt>0&&!float.IsNaN(unscaledDt)&&!float.IsInfinity(unscaledDt);
            frame=renderedFrame;previous=now;
            if(!valid){elapsed=0;return;}
            // <5 exactly excludes dt=.2; >=30 includes dt=1/30.
            bool eligible=Native?unscaledDt<=1f/30f:unscaledDt>.2f;
            if(!eligible){elapsed=0;return;}
            elapsed+=unscaledDt;
            if(elapsed>5.000001){Native=!Native;elapsed=0;}
        }
    }
}
