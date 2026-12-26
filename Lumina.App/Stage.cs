using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Lumina.Core;
namespace Lumina;

internal sealed class Stage:Grid,IDisposable
{
    readonly bool preview;readonly string root;
    readonly Image image;readonly TextBlock hint,playing;readonly DispatcherTimer timer;
    MpvSurface? surface;MpvSession? player;MpvOverlay? overlay;long lastTick;int generation;
    Scene? scene;string? path,posterPath;bool running,paused,disposed;Point? pointer;
    public ClockLayer Clock{get;}
    public Scene? Scene=>scene;
    public bool MediaRunning=>running;
    public event Action<string>? Status;
    public event Action? PlaybackFailed;
    public event Action? Changed;
    public Stage(bool preview,string fontDir)
    {
        this.preview=preview;root=Path.GetDirectoryName(fontDir)??fontDir;ClipToBounds=true;Background=Paint.Brush("#141827");
        image=new Image(){Stretch=Stretch.UniformToFill,Visibility=Visibility.Collapsed};Children.Add(image);
        Clock=new ClockLayer(preview,fontDir);Clock.Changed+=()=>Changed?.Invoke();Children.Add(Clock);
        hint=new TextBlock(){Text="Import media to preview",Foreground=Paint.Brush("#A8ACCA"),FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(15,0,15,28),IsHitTestVisible=false,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};Children.Add(hint);
        playing=new TextBlock(){Margin=new Thickness(24,0,24,18),Foreground=Paint.Brush("#EAE6FF"),FontSize=14,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,Visibility=Visibility.Collapsed};Children.Add(playing);
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
        timer.Tick+=(_,_)=>{
            if(!running||paused)return;
            var now=Stopwatch.GetTimestamp();
            var dt=lastTick==0?.05:Stopwatch.GetElapsedTime(lastTick,now).TotalSeconds;lastTick=now;
            pointer=null;
            if(scene?.Options.MotionEnabled==true&&Native.GetCursorPos(out var p)){
                try{var q=PointFromScreen(new Point(p.X,p.Y));pointer=ActualWidth>0&&ActualHeight>0&&q.X>=0&&q.Y>=0&&q.X<ActualWidth&&q.Y<ActualHeight?new Point(q.X/ActualWidth,q.Y/ActualHeight):null;}
                catch{pointer=null;}
            }
            Advance(pointer,dt);
        };
    }
    public void SetScene(Scene? s,string? filename,bool start)
    {
        CloseMedia();scene=s;path=filename;posterPath=null;image.Source=null;image.Visibility=Visibility.Collapsed;Clock.Editing=false;Refresh();
        if(s==null){hint.Text="Import your own video or image";hint.Visibility=Visibility.Visible;return;}
        if(Store.ImageExt.Contains(s.Extension)){OpenImage(filename);hint.Visibility=Visibility.Collapsed;}
        else if(start)Start();else{hint.Text="Play preview";hint.Visibility=Visibility.Visible;}
    }
    public void SetPlaybackPath(string filename){if(!running)path=filename;}
    public void SetPoster(string? filename){posterPath=filename;if(!running&&!Store.ImageExt.Contains(scene?.Extension??"")){OpenImage(filename);if(image.Source!=null)hint.Visibility=Visibility.Collapsed;}}
    void OpenImage(string? filename)
    {
        if(filename==null||!File.Exists(filename))return;
        try{var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.UriSource=new Uri(filename,UriKind.Absolute);bmp.EndInit();bmp.Freeze();image.Source=bmp;image.Visibility=Visibility.Visible;}
        catch(Exception e){Status?.Invoke("Image error: "+e.Message);}
    }
    void Fail(string message){CloseMedia();OpenImage(posterPath);hint.Text="Playback failed • check status";hint.Visibility=Visibility.Visible;Status?.Invoke(message);PlaybackFailed?.Invoke();}
    public void Start()
    {
        if(running||scene==null||path==null||Store.ImageExt.Contains(scene.Extension))return;
        if(MpvSession.Find()==null){Fail("MPV not found. Run MPV_KUR.bat and restart LUMINA.");return;}
        running=true;paused=false;Clock.Editing=false;Clock.Suspend(true);hint.Visibility=Visibility.Collapsed;
        var current=++generation;var host=new MpvSurface();surface=host;Children.Add(host);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(disposed||!running||current!=generation)return;
            try{
                if(host.Surface==IntPtr.Zero)throw new InvalidOperationException("Preview native surface was not created.");
                player=new MpvSession(host.Surface,path,scene,true,root,s=>Status?.Invoke(s),()=>Fail("MPV preview stopped. See mpv-preview.log."));
                overlay=new MpvOverlay(player,scene);Advance(null,0);lastTick=0;timer.Start();
            }catch(Exception e){Fail(e.Message);}
        }));
    }
    public void StopPreview(){if(!preview||scene==null||Store.ImageExt.Contains(scene.Extension))return;CloseMedia();OpenImage(posterPath);hint.Text="Play preview";hint.Visibility=image.Source==null?Visibility.Visible:Visibility.Collapsed;}
    public void Refresh()
    {
        var o=scene?.Options??new SceneOptions();image.Stretch=o.Fit switch{"Contain"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,_=>Stretch.UniformToFill};
        Clock.Apply(o.Clock);playing.Text="♫  "+(scene?.Name??"");playing.Visibility=o.NowPlaying&&scene!=null?Visibility.Visible:Visibility.Collapsed;
        player?.Refresh(o,true);overlay?.Reset();timer.Interval=TimeSpan.FromMilliseconds(o.MotionEnabled?1000.0/OverlayCadence.EffectiveFps(o.Fps):200);
        if(running)Clock.Suspend(true);
    }
    public void SetPreviewVisible(bool v){if(!preview)return;if(v){Clock.Suspend(running);lastTick=0;if(running)timer.Start();else timer.Stop();}else{StopPreview();Clock.Suspend(true);timer.Stop();pointer=null;}}
    public void Suspend(bool v){paused=v;player?.SetPaused(v);Clock.Suspend(v||running);}
    public void Advance(Point? pt,double dt){if(disposed||paused||scene==null)return;if(running)overlay?.Advance(pt,dt,(int)ActualWidth,(int)ActualHeight);}
    void CloseMedia(){generation++;running=false;timer.Stop();player?.Dispose();player=null;overlay=null;if(surface!=null){Children.Remove(surface);surface.Dispose();surface=null;}Clock.Suspend(false);}
    public void Dispose(){if(disposed)return;disposed=true;timer.Stop();CloseMedia();Clock.Dispose();}
}
