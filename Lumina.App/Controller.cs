using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Lumina.Core;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

namespace Lumina;
internal sealed class Wallpaper:IDisposable
{
    public Forms.Screen Screen{get;}
    public Scene Scene{get;}
    public Native.DesktopTarget Target{get;}
    public IntPtr Handle{get;private set;}
    public long LastMotionTick;
    public bool Paused;
    public bool Ready=>player.Ready;
    readonly MpvSession player;readonly MpvOverlay overlay;readonly string playbackPath;
    public Wallpaper(Native.DesktopTarget target,Forms.Screen screen,Scene scene,Store store,string path,Action<string> status,Action failed)
    {
        Target=target;Screen=screen;Scene=scene;playbackPath=path;var b=screen.Bounds;
        status("Desktop host detected: "+Native.TargetDiagnostic(target));
        Handle=Native.CreateSurface(target.Parent,b.Width,b.Height,true,target.Raised);
        try
        {
            if(!Native.PlaceSurface(Handle,target,b,out var reason))throw new InvalidOperationException("Windows rejected desktop position: "+reason+" "+Native.TargetDiagnostic(target));
            status($"Desktop layer: {target.Description} • {b.Width}×{b.Height} • {screen.DeviceName}");
            player=new MpvSession(Handle,path,scene,false,store.Root,status,failed,screen.DeviceName);overlay=new MpvOverlay(player,scene);Advance(null,0);
        }
        catch{Native.DestroyWindow(Handle);Handle=IntPtr.Zero;throw;}
    }
    public bool Maintain()=>Native.PlaceSurface(Handle,Target,Screen.Bounds);
    public bool Uses(string path)=>string.Equals(playbackPath,path,StringComparison.OrdinalIgnoreCase);
    public void Refresh(){player.Refresh(Scene.Options,false);overlay.Reset();if(!Paused)Advance(null,0);}
    public void SetPaused(bool value){if(Paused==value)return;Paused=value;player.SetPaused(value);LastMotionTick=0;if(!value){overlay.Reset();RefreshClock();}}
    public void RefreshClock(){if(!Paused)overlay.RefreshClock(Screen.Bounds.Width,Screen.Bounds.Height);}
    public void Advance(Point? p,double dt)
    {
        if(Paused)return;
        overlay.Advance(p,dt,Screen.Bounds.Width,Screen.Bounds.Height);
    }
    public void Dispose(){player.Dispose();if(Handle!=IntPtr.Zero&&Native.IsWindow(Handle))Native.DestroyWindow(Handle);Handle=IntPtr.Zero;}
}
internal sealed class Controller:IDisposable
{
    public Store Store{get;}
    public VideoCompatibility Compatibility{get;}
    readonly System.Threading.CancellationTokenSource lifetime=new();
    public Dictionary<string,Wallpaper> Wallpapers{get;}=new(StringComparer.OrdinalIgnoreCase);
    public event Action<string>? Status;
    public event Action? Changed;
    public bool PreviewExclusive{get;private set;}
    public bool CleanOn{get;private set;}
    public bool CursorOn{get;private set;}
    public bool Exiting{get;private set;}
    readonly DispatcherTimer timer,saveTimer;readonly Guard clean,cursor;readonly Dispatcher dispatcher;
    long lastCheck,lastHost,lastGuard;bool reapplyScheduled;
    public Controller(Store store)
    {
        Store=store;Compatibility=new VideoCompatibility(store);dispatcher=Dispatcher.CurrentDispatcher;clean=new Guard(store.Root,"clean");cursor=new Guard(store.Root,"cursor");
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(200)};timer.Tick+=Tick;timer.Start();
        saveTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(300)};saveTimer.Tick+=(_,_)=>{saveTimer.Stop();Save();};
        SystemEvents.DisplaySettingsChanged+=DisplayChanged;
    }
    public void Report(string s)
    {
        Status?.Invoke(s);
        try{var log=System.IO.Path.Combine(Store.Root,"playback.log");if(System.IO.File.Exists(log)&&new System.IO.FileInfo(log).Length>512000)System.IO.File.Move(log,log+".old",true);
            System.IO.File.AppendAllText(log,DateTime.Now.ToString("s")+"  "+s.Replace(Environment.NewLine," ") + Environment.NewLine);}
        catch{}
    }
    public void Schedule(){saveTimer.Stop();saveTimer.Start();}
    public void Save(){try{Store.Save();}catch(Exception e){Report("Settings save failed: "+e.Message);}}
    public bool Apply(Scene? scene,string monitor,bool save=true)
    {
        if(scene==null){Report("Choose a wallpaper first.");return false;}
        var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName.Equals(monitor,StringComparison.OrdinalIgnoreCase));if(screen==null){Report("Display not found.");return false;}
        if(MpvSession.Find()==null){Report("MPV is missing. Run MPV_KUR.bat, then restart LUMINA.");return false;}
        var host=Native.FindDesktopTarget();if(host==null){Report("No safe Explorer desktop layer found. Nothing was placed over your icons.");return false;}
        Stop(monitor,false);
        try
        {
            Wallpaper? wall=null;wall=new Wallpaper(host,screen,scene,Store,Compatibility.MpvPath(scene),Report,()=>dispatcher.BeginInvoke(new Action(()=>{
                if(Wallpapers.TryGetValue(monitor,out var current)&&ReferenceEquals(current,wall)){Stop(monitor,true);Report("MPV playback failed; wallpaper surface removed. Check mpv-desktop log.");}
            })));Wallpapers[monitor]=wall;
            if(save){Store.State.Assignments[monitor]=scene.Id;Save();}
            UpdatePauses();AdjustTimer();Changed?.Invoke();Report("Desktop surface attached to "+monitor+" • waiting for MPV frames");return true;
        }
        catch(Exception e){Report("Desktop placement failed: "+e.Message);return false;}
    }
    public void ApplyAll(Scene? scene){foreach(var s in Forms.Screen.AllScreens)Apply(scene,s.DeviceName);}
    public void Stop(string mon,bool forget=true)
    {
        if(Wallpapers.Remove(mon,out var w))w.Dispose();if(forget){Store.State.Assignments.Remove(mon);Save();}AdjustTimer();Changed?.Invoke();
    }
    public void StopAll(bool forget=true)
    {
        foreach(var w in Wallpapers.Values.ToArray())w.Dispose();Wallpapers.Clear();
        if(forget){Store.State.Assignments.Clear();Save();}AdjustTimer();Changed?.Invoke();
    }
    public void ResumeAssignments()
    {
        if(Exiting)return;
        foreach(var (mon,id) in Store.State.Assignments.ToArray())
        {
            var scene=Store.State.Scenes.FirstOrDefault(x=>x.Id==id);
            if(scene!=null&&Forms.Screen.AllScreens.Any(s=>s.DeviceName.Equals(mon,StringComparison.OrdinalIgnoreCase))&&!Wallpapers.ContainsKey(mon))Apply(scene,mon,false);
        }
    }
    void DisplayChanged(object? s,EventArgs e){if(!Exiting)dispatcher.BeginInvoke(new Action(()=>{if(!Exiting)Reapply();}));}
    void Reapply()
    {
        if(reapplyScheduled)return;reapplyScheduled=true;StopAll(false);Report("Desktop configuration changed; reconnecting…");
        var t=new DispatcherTimer(){Interval=TimeSpan.FromMilliseconds(1100)};t.Tick+=(_,_)=>{t.Stop();reapplyScheduled=false;if(!Exiting)ResumeAssignments();Changed?.Invoke();};t.Start();
    }
    public void Update(Scene? scene)
    {
        if(scene!=null)foreach(var w in Wallpapers.Values.Where(w=>w.Scene.Id==scene.Id).ToArray()){if(!w.Uses(Compatibility.MpvPath(scene)))Apply(scene,w.Screen.DeviceName,false);else w.Refresh();}
        AdjustTimer();Schedule();Changed?.Invoke();
    }
    void AdjustTimer()
    {
        var active=Wallpapers.Values.Where(w=>!w.Paused).ToArray();
        var max=active.Where(w=>w.Scene.Options.MotionEnabled).Select(w=>OverlayCadence.EffectiveFps(w.Scene.Options.Fps)).DefaultIfEmpty(0).Max();
        var ms=max==0?200:1000.0/max;
        if(Math.Abs(timer.Interval.TotalMilliseconds-ms)>.1)timer.Interval=TimeSpan.FromMilliseconds(ms);
    }
    public void SetPreviewExclusive(bool value){if(PreviewExclusive==value)return;PreviewExclusive=value;UpdatePauses();Changed?.Invoke();}
    void UpdatePauses()
    {
        foreach(var w in Wallpapers.Values)
        {
            bool covered=(Store.State.PauseFullscreen||Store.State.PauseCovered)&&Native.IsCovered(w.Screen,Store.State.PauseCovered);
            w.SetPaused(PreviewExclusive||covered);
        }
        AdjustTimer();
    }
    void Tick(object? sender,EventArgs e)
    {
        if(Exiting)return;var now=Stopwatch.GetTimestamp();
        if(lastGuard==0||Stopwatch.GetElapsedTime(lastGuard,now).TotalMilliseconds>=250)
        {
            lastGuard=now;
            if(CleanOn){var s=clean.Status();if(!clean.Active||s!="ok"&&s!="pending"){clean.Stop();CleanOn=false;Report(s=="ok"?"Restore helper exited.":s);Changed?.Invoke();}}
            if(CursorOn){var s=cursor.Status();if(!cursor.Active||s!="ok"&&s!="pending"){cursor.Stop();CursorOn=false;Report(s=="ok"?"Cursor restore helper exited.":s);Changed?.Invoke();}}
        }
        if(Wallpapers.Count==0)return;
        if(lastHost==0||Stopwatch.GetElapsedTime(lastHost,now).TotalSeconds>=1)
        {
            lastHost=now;if(Wallpapers.Values.Any(w=>!w.Maintain())){Reapply();return;}
        }
        if(lastCheck==0||Stopwatch.GetElapsedTime(lastCheck,now).TotalMilliseconds>=450)
        {
            lastCheck=now;var before=Wallpapers.Values.Count(w=>w.Paused);UpdatePauses();if(before!=Wallpapers.Values.Count(w=>w.Paused))Changed?.Invoke();
        }
        if(Wallpapers.Values.All(w=>w.Paused))return;
        var needsPointer=Wallpapers.Values.Any(w=>!w.Paused&&w.Scene.Options.MotionEnabled);
        Native.POINT pointer=default;bool got=needsPointer&&Native.GetCursorPos(out pointer);bool shell=got&&Native.ShellPoint(pointer);
        foreach(var w in Wallpapers.Values)
        {
            if(w.Paused)continue;
            w.RefreshClock(); // Unconditional wall-clock refresh, even if motion is throttled.
            var opts=w.Scene.Options;var r=w.Screen.Bounds;Point? point=null;
            if(opts.MotionEnabled&&shell&&r.Contains(pointer.X,pointer.Y))
            {
                point=new Point((pointer.X-r.Left)/(double)r.Width,(pointer.Y-r.Top)/(double)r.Height);
            }
            if(!OverlayCadence.TryMotionStep(w.LastMotionTick,now,Stopwatch.Frequency,opts.Fps,out var dt))continue;
            w.LastMotionTick=now;w.Advance(point,dt);
        }
    }
    public void CleanToggle()
    {
        try
        {
            if(CleanOn){if(!clean.Stop()){Report("Restore helper is still working.");return;}CleanOn=false;Report("Desktop restored.");}
            else{if(!Store.State.HideIcons&&!Store.State.HideTaskbar){Report("Choose what to hide.");return;}clean.Start(Store.State.HideIcons?"1":"0",Store.State.HideTaskbar?"1":"0");CleanOn=true;Report("Clean desktop requested. Ctrl+Alt+L restores.");}
        }catch(Exception e){Report(e.Message);}
        Changed?.Invoke();
    }
    public void CursorApply()
    {
        try{var c=Store.CurrentCursor??throw new InvalidOperationException("Select a cursor first.");cursor.Start(Store.CursorPath(c));CursorOn=true;Report("Temporary cursor requested.");}
        catch(Exception e){Report(e.Message);}Changed?.Invoke();
    }
    public void CursorRestore(){if(cursor.Stop()){CursorOn=false;Report("Cursor restored.");}else Report("Cursor helper still working.");Changed?.Invoke();}
    public void Restore()
    {
        bool a=clean.Stop(),b=cursor.Stop();if(a)CleanOn=false;if(b)CursorOn=false;Report(a&&b?"Temporary changes restored.":"Restore helper still working.");Changed?.Invoke();
    }
    public void Dispose()
    {
        if(Exiting)return;Exiting=true;lifetime.Cancel();timer.Stop();saveTimer.Stop();SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        Restore();StopAll(false);Save();
    }
}
