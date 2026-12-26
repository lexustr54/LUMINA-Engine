using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Lumina.Core;

namespace Lumina;
internal sealed class MpvSurface : HwndHost
{
    public IntPtr Surface {get;private set;}
    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        Surface=Native.CreateSurface(hwndParent.Handle,Math.Max(1,(int)ActualWidth),Math.Max(1,(int)ActualHeight));
        return new HandleRef(this,Surface);
    }
    protected override void DestroyWindowCore(HandleRef hwnd){if(Native.IsWindow(hwnd.Handle))Native.DestroyWindow(hwnd.Handle);Surface=IntPtr.Zero;}
}
internal sealed class MpvSession:IDisposable
{
    readonly Process process;readonly Dispatcher dispatcher;readonly CancellationTokenSource stop=new();
    readonly Channel<string> commands=Channel.CreateBounded<string>(new BoundedChannelOptions(96){SingleReader=true,FullMode=BoundedChannelFullMode.DropOldest});
    readonly Action<string> status;readonly Action failed;
    readonly string pipeName="lumina-"+Guid.NewGuid().ToString("N");
    readonly DispatcherTimer watchdog;
    readonly NativeJob? job;
    bool disposed,ready,frameSeen,paused,hasMotion,motionReported;long lastAdvance;double lastPos=-1;string decode="auto";double sourceFps;string lastReadySize="";
    public bool Ready=>ready;
    public static string? Find()
    {
        var configured=Environment.GetEnvironmentVariable("LUMINA_MPV_PATH");if(!string.IsNullOrWhiteSpace(configured)&&File.Exists(configured))return configured;
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dirs=new List<string>{Path.Combine(AppContext.BaseDirectory,"tools"),AppContext.BaseDirectory,Path.Combine(local,"Microsoft","WinGet","Links"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"mpv")};
        dirs.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries).Select(p=>p.Trim('"')));
        foreach(var dir in dirs){try{var p=Path.Combine(dir,"mpv.exe");if(File.Exists(p))return p;}catch{}}
        foreach(var root in new[]{Path.Combine(local,"Microsoft","WinGet","Packages"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Path.Combine(local,"Programs")})
        {try{if(Directory.Exists(root))foreach(var folder in Directory.EnumerateDirectories(root,"*mpv*"))
            foreach(var f in Directory.EnumerateFiles(folder,"mpv.exe",new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=3,IgnoreInaccessible=true}))return f;}catch{}}
        return null;
    }
    public MpvSession(IntPtr hwnd,string path,Scene scene,bool preview,string root,Action<string> report,Action failed,string? logId=null)
    {
        dispatcher=Dispatcher.CurrentDispatcher;status=report;this.failed=failed;hasMotion=!Store.ImageExt.Contains(scene.Extension);
        var exe=Find()??throw new InvalidOperationException("MPV not installed. Run MPV_KUR.bat, then restart LUMINA.");
        if(hwnd==IntPtr.Zero||!Native.IsWindow(hwnd)||!File.Exists(path))throw new InvalidOperationException("Missing native surface or media file.");
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
        string pipe=@"\\.\pipe\"+pipeName;
        string log=Path.Combine(root,preview?"mpv-preview.log":"mpv-desktop-"+new string((logId??"display").Where(char.IsLetterOrDigit).ToArray())+".log");
        var options=new List<string>{"--no-config","--load-scripts=no","--ytdl=no","--osc=no","--input-default-bindings=no","--input-vo-keyboard=no","--input-media-keys=no","--input-cursor=no","--input-terminal=no","--input-builtin-drag-and-drop=no","--window-dragging=no","--input-builtin-dragging=no","--stop-screensaver=no","--cursor-autohide=no","--no-terminal","--keep-open=yes","--loop-file=inf","--image-display-duration=inf","--force-window=yes","--wid="+unchecked((uint)hwnd.ToInt64()),"--vo=gpu","--gpu-context=d3d11","--gpu-api=d3d11","--hwdec-extra-frames=12","--hwdec="+(scene.Options.HardwareDecode?"d3d11va":"no"),"--audio-display=no","--sid=no","--osd-level=0","--log-file="+log,"--msg-level=all=warn","--input-ipc-server="+pipe,"--mute="+(preview||!scene.Options.Audio?"yes":"no"),"--volume="+scene.Options.Volume,"--panscan="+(scene.Options.Fit=="Cover"?"1":"0"),"--keepaspect="+(scene.Options.Fit=="Stretch"?"no":"yes"),"--video-sync="+(scene.Options.SmoothVideo?"display-resample":"audio"),"--interpolation="+(scene.Options.SmoothVideo?"yes":"no"),"--tscale=oversample","--"};
        if(!preview)options.Insert(0,"--input-cursor-passthrough=yes");
        foreach(var a in options)psi.ArgumentList.Add(a);psi.ArgumentList.Add(path);
        process=Process.Start(psi)??throw new InvalidOperationException("MPV did not start.");
        job=NativeJob.TryCreate(process);
        watchdog=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
        lastAdvance=Stopwatch.GetTimestamp();watchdog.Tick+=(_,_)=>{if(disposed)return;if(!frameSeen||hasMotion&&!paused&&Stopwatch.GetElapsedTime(lastAdvance).TotalSeconds>20) {if(Stopwatch.GetElapsedTime(lastAdvance).TotalSeconds>20)Fail("MPV did not produce or advance video. See "+Path.GetFileName(log));}};watchdog.Start();
        _=Task.Run(Connect);
        report("MPV D3D11 starting • "+(scene.Options.HardwareDecode?"hardware decode requested":"software decode"));
    }
    public void Send(params object[] args){if(!disposed)commands.Writer.TryWrite(JsonSerializer.Serialize(new {command=args}));}
    public void SetPaused(bool value){if(paused==value)return;paused=value;lastAdvance=Stopwatch.GetTimestamp();Send("set_property","pause",value);}
    public void Refresh(SceneOptions o,bool preview)
    {
        Send("set_property","mute",preview||!o.Audio);Send("set_property","volume",o.Volume);Send("set_property","panscan",o.Fit=="Cover"?1:0);Send("set_property","keepaspect",o.Fit!="Stretch");
        Send("set_property","video-sync",o.SmoothVideo?"display-resample":"audio");Send("set_property","interpolation",o.SmoothVideo);
        Send("set_property","hwdec",o.HardwareDecode?"d3d11va":"no");
    }
    public void Overlay(int id,string text,int width,int height,int z=0)=>Send("osd-overlay",id,"ass-events",text,width,height,z);
    async Task Connect()
    {
        var token=stop.Token;
        try{
            using var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut,PipeOptions.Asynchronous);
            await pipe.ConnectAsync(12000,token);
            using var writer=new StreamWriter(pipe,new System.Text.UTF8Encoding(false),4096,true){AutoFlush=true};
            using var reader=new StreamReader(pipe,System.Text.Encoding.UTF8,false,4096,true);
            async Task Write(){await foreach(var command in commands.Reader.ReadAllAsync(token))await writer.WriteLineAsync(command.AsMemory(),token);}
            var write=Write();
            Send("observe_property",1,"time-pos");Send("observe_property",2,"video-params");Send("observe_property",3,"hwdec-current");Send("observe_property",4,"container-fps");
            while(!token.IsCancellationRequested)
            {
                var line=await reader.ReadLineAsync(token);if(line==null)break;
                using var doc=JsonDocument.Parse(line);var e=doc.RootElement;
                if(!e.TryGetProperty("event",out var ev))continue;
                var name=ev.GetString();
                if(name=="property-change"&&e.TryGetProperty("name",out var prop)&&e.TryGetProperty("data",out var data))
                {
                    if(prop.GetString()=="time-pos"&&data.ValueKind==JsonValueKind.Number){var pos=data.GetDouble();Post(()=>{if(pos!=lastPos){if(lastPos>=0&&pos>lastPos+.02&&!motionReported){motionReported=true;status("MPV playback clock advancing • "+(sourceFps>0?$"{sourceFps:0.##} source FPS":"video"));}lastPos=pos;lastAdvance=Stopwatch.GetTimestamp();}});}
                    if(prop.GetString()=="video-params"&&data.ValueKind==JsonValueKind.Object&&data.TryGetProperty("w",out var w)&&data.TryGetProperty("h",out var h)){var size=w.GetInt32()+"×"+h.GetInt32();Post(()=>{frameSeen=true;lastAdvance=Stopwatch.GetTimestamp();if(!ready){ready=true;lastReadySize=size;status("MPV video initialized • "+size+" • "+decode+(sourceFps>0?$" • {sourceFps:0.##} FPS":""));}});}
                    if(prop.GetString()=="container-fps"&&data.ValueKind==JsonValueKind.Number){var fps=data.GetDouble();Post(()=>{if(Math.Abs(sourceFps-fps)>.01){sourceFps=fps;status($"MPV source FPS: {sourceFps:0.##}"+(lastReadySize.Length>0?" • "+lastReadySize:""));}});}
                    if(prop.GetString()=="hwdec-current"&&data.ValueKind==JsonValueKind.String){var decoder=data.GetString()??"no";Post(()=>{if(decode!=decoder){decode=decoder;status("MPV decoder: "+(decode=="no"?"software":decode));}});}
                }
                if(name=="end-file"&&e.TryGetProperty("reason",out var reason)&&reason.GetString()=="error"){Post(()=>Fail("MPV could not play this file. Check MPV log."));break;}
            }
            if(!token.IsCancellationRequested)Post(()=>Fail("MPV player disconnected."));
            // Stop the write loop when the reader ends.
            commands.Writer.TryComplete();try{await write;}catch(OperationCanceledException){}
        }catch(OperationCanceledException){}catch(Exception e){if(!token.IsCancellationRequested)Post(()=>Fail("MPV connection: "+e.Message));}
    }
    void Post(Action a){if(!stop.IsCancellationRequested)dispatcher.BeginInvoke(new Action(()=>{if(!disposed)a();}));}
    void Fail(string message){if(disposed)return;status(message);Dispose();failed();}
    public void Dispose(){if(disposed)return;disposed=true;watchdog.Stop();stop.Cancel();commands.Writer.TryComplete();try{if(!process.HasExited)process.Kill(true);}catch{}job?.Dispose();process.Dispose();}
}
