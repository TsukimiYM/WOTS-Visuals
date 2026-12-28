using System;
namespace Tsukimi.NavalFX {
// One sample per player frame. Never use simulation time, smoothed display FPS, or a rounded integer FPS.
internal sealed class FrameGuard {
    readonly long hz; long previous=-1, streak;
    internal bool Native {get;private set;}
    internal FrameGuard(long frequency){if(frequency<=0||frequency>long.MaxValue/5)throw new ArgumentOutOfRangeException("frequency");hz=frequency;}
    internal void Break(){previous=-1;streak=0;} // Preserve mode across pauses/scene loads; never count the gap.
    internal bool Step(long now){
        if(previous<0||now<=previous){previous=now;streak=0;return false;}
        long ticks=now-previous;previous=now;
        // Integer-tick rational comparisons; 5 FPS and exactly 5s never enter, 30 FPS and 5s do release.
        bool qualifies=Native?ticks<=hz/30:ticks>hz/5;
        if(!qualifies){streak=0;return false;}
        streak=ticks>long.MaxValue-streak?long.MaxValue:streak+ticks;
        if(Native?streak>=5*hz:streak>5*hz){Native=!Native;streak=0;return true;}
        return false;
    }
}
}
