namespace Lumina.Core;

// Clock scheduling is based on local wall time, never on the frame or motion cadence.
public sealed class ClockRefreshGate
{
    long key=long.MinValue; int width,height;
    bool? live;
    public void Reset(){key=long.MinValue;live=null;}
    public bool ShouldRefresh(ClockSettings settings,DateTime now,int w,int h,bool ready)
    {
        if(w<5||h<5)return false;
        // Resend after the decoder reports its first frame, even if the initial time bucket is unchanged.
        var tick=now.Ticks/(settings.Time&&settings.Seconds?TimeSpan.TicksPerSecond:TimeSpan.TicksPerMinute);
        if(key==tick&&width==w&&height==h&&live==ready)return false;
        key=tick;width=w;height=h;live=ready;return true;
    }
}

public static class OverlayCadence
{
    public static int EffectiveFps(int requested)=>Math.Clamp(requested,15,20);
    // First tick always runs. Use the same capped FPS for the initial delta and the throttle.
    public static bool TryMotionStep(long last,long now,long frequency,int requested,out double elapsed)
    {
        var interval=1.0/EffectiveFps(requested);
        elapsed=last==0?interval:Math.Max(0,(double)(now-last)/frequency);
        return last==0||elapsed>=interval*.90;
    }
}
