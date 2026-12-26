using System;
using System.Windows;
using Lumina.Core;

namespace Lumina;
// MPV renders the clock directly. The only movement is its native video pan/zoom.
internal sealed class MpvOverlay(MpvSession player,Scene scene)
{
    readonly ClockRefreshGate clockGate=new();
    double px,py,lastX=999,lastY=999,lastZoom=999;
    public void Reset(){clockGate.Reset();}
    public void Advance(Point? pointer,double dt,int width,int height)
    {
        if(width<5||height<5)return;
        var o=scene.Options;
        bool enabled=o.MotionEnabled;
        double amount=enabled?.026*o.Intensity/100.0:0;
        var desired=pointer??new Point(.5,.5);
        double a=1-Math.Exp(-6*Math.Clamp(dt,.01,.2));
        if(enabled)
        {
            px+=((desired.X-.5)*amount*2-px)*a;
            py+=((desired.Y-.5)*amount*2-py)*a;
        }
        else px=py=0;
        var zoom=enabled?Math.Log2(1+amount*2):0;
        if(Math.Abs(px-lastX)>.0005||Math.Abs(py-lastY)>.0005||Math.Abs(zoom-lastZoom)>.001||!enabled&&(lastX!=0||lastY!=0||lastZoom!=0))
        {
            lastX=px;lastY=py;lastZoom=zoom;
            player.Send("set_property","video-zoom",zoom);
            player.Send("set_property","video-pan-x",px);
            player.Send("set_property","video-pan-y",py);
        }
        RefreshClock(width,height);
    }
    public void RefreshClock(int width,int height)
    {
        if(width<5||height<5)return;
        int h=1080,w=(int)Math.Clamp(Math.Round(h*(double)width/height),360,7680);
        var now=DateTime.Now;
        if(clockGate.ShouldRefresh(scene.Options.Clock,now,w,h,player.Ready))DrawClock(w,h,now);
    }
    void DrawClock(int w,int h,DateTime now)
    {
        var c=scene.Options.Clock;var text=ClockTypography.Ass(c,now,w,h);
        if(scene.Options.NowPlaying)
        {
            var s=Math.Min(w/1920.0,h/1080.0);
            var title=new ClockText("media","♪ "+Store.Short(scene.Name,100),"",w*.5,h*.95,22*s,0,0,"Segoe UI",false,c.Tint,c.Accent,c.Opacity/100.0,c.Glow);
            text+=(text.Length>0?"\n":"")+ClockTypography.AssLine(title);
        }
        player.Overlay(1,text,w,h,0);
    }
}
