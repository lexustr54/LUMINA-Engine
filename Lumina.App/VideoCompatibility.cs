using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Lumina.Core;

namespace Lumina;
internal sealed record VideoProbe(bool Known,bool Compatible,string Video,string Audio,int Width,int Height);
internal sealed class VideoCompatibility
{
    readonly Store store;
    readonly string cacheDir,posterDir;
    readonly Dictionary<string,VideoProbe> known=new(StringComparer.OrdinalIgnoreCase);
    public VideoCompatibility(Store store)
    {
        this.store=store;cacheDir=Path.Combine(store.Root,"compatible");posterDir=Path.Combine(store.Root,"posters");
        Directory.CreateDirectory(cacheDir);Directory.CreateDirectory(posterDir);
    }
    string Key(Scene s)
    {
        var f=new FileInfo(store.MediaPath(s));
        return s.Id+"-"+f.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+"-"+f.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    string CachedVideo(Scene s)=>Path.Combine(cacheDir,Key(s)+".mp4");
    string CachedPoster(Scene s)=>Path.Combine(posterDir,Key(s)+".jpg");
    public string PlaybackPath(Scene s)
    {
        var original=store.MediaPath(s);if(!Store.VideoExt.Contains(s.Extension)||!File.Exists(original))return original;
        var cache=CachedVideo(s);return ExistsNonempty(cache)?cache:original;
    }
    string OptimizedPath(Scene s,string quality,int fps)=>Path.Combine(cacheDir,Key(s)+"-opt-"+quality+"-"+fps+".mp4");
    public string MpvPath(Scene s)
    {
        var opts=s.Options;var dest=OptimizedPath(s,opts.VideoQuality,opts.EnhancedFps);
        return Store.VideoExt.Contains(s.Extension)&&ExistsNonempty(dest)?dest:store.MediaPath(s);
    }
    public bool OptimizedReady(Scene s)=>ExistsNonempty(OptimizedPath(s,s.Options.VideoQuality,s.Options.EnhancedFps));
    public async Task<string> OptimizeAsync(Scene scene,Action<string> report,CancellationToken token)
    {
        if(!Store.VideoExt.Contains(scene.Extension))throw new InvalidOperationException("Choose a video.");
        var quality=scene.Options.VideoQuality;var fps=scene.Options.EnhancedFps;var dest=OptimizedPath(scene,quality,fps);
        if(ExistsNonempty(dest))return dest;
        var ff=FindTool("ffmpeg")??throw new InvalidOperationException("FFmpeg not found.");
        var probe=FindTool("ffprobe")??throw new InvalidOperationException("FFprobe not found.");
        var source=store.MediaPath(scene);var rate=await RunAsync(probe,["-v","error","-select_streams","v:0","-show_entries","stream=avg_frame_rate","-of","default=nw=1:nk=1",source],token,null);
        var parts=rate.Output.Trim().Split('/');double native=0;
        if(parts.Length==2&&double.TryParse(parts[0],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)&&double.TryParse(parts[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var d)&&d>0)native=n/d;
        var scale=quality=="720p"?"scale=w=min(1280\\,iw):h=min(720\\,ih):force_original_aspect_ratio=decrease:force_divisible_by=2":quality=="1080p"||fps>0?"scale=w=min(1920\\,iw):h=min(1080\\,ih):force_original_aspect_ratio=decrease:force_divisible_by=2":"pad=ceil(iw/2)*2:ceil(ih/2)*2";
        string filter=scale;
        if(fps>0)filter+=","+((native>0&&native>=fps-.05)?"fps="+fps:"minterpolate=fps="+fps+":mi_mode=mci:mc_mode=aobmc:me_mode=bidir:vsbmc=1");
        var tmp=Path.Combine(cacheDir,Guid.NewGuid().ToString("N")+".mp4");
        try
        {
            string[] Args(bool gpu)
            {
                var a=new List<string>{"-hide_banner","-loglevel","warning","-nostdin","-y","-progress","pipe:1","-nostats","-i",source,"-map","0:v:0","-map","0:a:0?","-vf",filter};
                a.AddRange(gpu?["-c:v","h264_nvenc","-preset","p4","-rc","vbr","-cq","20","-b:v","0"]:["-c:v","libx264","-preset","veryfast","-crf","21"]);
                a.AddRange(["-pix_fmt","yuv420p","-c:a","aac","-b:a","160k","-movflags","+faststart",tmp]);return a.ToArray();
            }
            report(fps>0&&native<fps?"Preparing optical-flow intermediate frames (CPU filter; NVENC encode where available)…":"Preparing optimized video copy…");
            var result=await RunAsync(ff,Args(true),token,report);
            if(result.Code!=0||!ExistsNonempty(tmp)){token.ThrowIfCancellationRequested();File.Delete(tmp);report("NVENC unavailable; using CPU encoder.");result=await RunAsync(ff,Args(false),token,report);}
            if(result.Code!=0||!ExistsNonempty(tmp))throw new InvalidOperationException("Optimization failed: "+Tail(result.Error,450));
            token.ThrowIfCancellationRequested();File.Move(tmp,dest,true);report("Optimized video ready • original retained.");return dest;
        }
        finally{try{File.Delete(tmp);}catch{}}
    }
    public bool HasCompatibleCopy(Scene s)=>Store.VideoExt.Contains(s.Extension)&&File.Exists(store.MediaPath(s))&&ExistsNonempty(CachedVideo(s));
    static bool ExistsNonempty(string path){try{return new FileInfo(path).Length>0;}catch{return false;}}
    public string? PosterPath(Scene s)
    {
        if(!Store.VideoExt.Contains(s.Extension)||!File.Exists(store.MediaPath(s)))return null;
        var p=CachedPoster(s);return ExistsNonempty(p)?p:null;
    }
    public static string? FindTool(string name)
    {
        string exe=name+".exe";var dirs=new List<string>{Path.Combine(AppContext.BaseDirectory,"tools"),AppContext.BaseDirectory};
        dirs.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries).Select(p=>p.Trim('"')));
        foreach(var d in dirs){try{var file=Path.Combine(d,exe);if(File.Exists(file))return Path.GetFullPath(file);}catch{}}
        // WinGet may have been installed after Explorer inherited its PATH. Search only FFmpeg packages.
        var pkg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Packages");
        try
        {
            if(Directory.Exists(pkg))foreach(var folder in Directory.EnumerateDirectories(pkg,"*FFmpeg*"))
                foreach(var f in Directory.EnumerateFiles(folder,exe,new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=4,IgnoreInaccessible=true}))
                    if(File.Exists(f))return f;
        }catch{}
        return null;
    }
    public bool ToolAvailable=>FindTool("ffmpeg")!=null;
    public async Task<VideoProbe> ProbeAsync(Scene s,CancellationToken token)
    {
        if(!Store.VideoExt.Contains(s.Extension))return new(true,true,"image","",0,0);
        if(HasCompatibleCopy(s))return new(true,true,"h264 (cached)","aac",0,0);
        var k=Key(s);if(known.TryGetValue(k,out var p))return p;
        var tool=FindTool("ffprobe");if(tool==null)return new(false,false,"unknown","unknown",0,0);
        try
        {
            var run=await RunAsync(tool,["-v","error","-show_entries","stream=codec_name,codec_type,pix_fmt,width,height","-of","json",store.MediaPath(s)],token,null);
            if(run.Code!=0)return new(false,false,"unknown","unknown",0,0);
            using var doc=JsonDocument.Parse(run.Output);var streams=doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
            string Get(JsonElement v,string key)=>v.ValueKind==JsonValueKind.Object&&v.TryGetProperty(key,out var x)?x.GetString()??"":"";
            int Int(JsonElement v,string key)=>v.ValueKind==JsonValueKind.Object&&v.TryGetProperty(key,out var x)&&x.TryGetInt32(out var z)?z:0;
            var video=streams.FirstOrDefault(x=>Get(x,"codec_type")=="video");
            var audio=streams.Where(x=>Get(x,"codec_type")=="audio").Select(x=>Get(x,"codec_name")).ToArray();
            var vname=Get(video,"codec_name");var pix=Get(video,"pix_fmt");
            bool compatible=(s.Extension is ".mp4" or ".m4v")&&vname=="h264"&&(pix is "yuv420p" or "yuvj420p")&&audio.All(x=>x is "aac" or "mp3");
            p=new VideoProbe(vname.Length>0,compatible,vname,string.Join(", ",audio),Int(video,"width"),Int(video,"height"));
            known[k]=p;return p;
        }
        catch(OperationCanceledException){throw;}
        catch{return new(false,false,"unknown","unknown",0,0);}
    }
    public async Task<string?> MakePosterAsync(Scene s,CancellationToken token)
    {
        if(!Store.VideoExt.Contains(s.Extension)||!File.Exists(store.MediaPath(s)))return null;
        var dest=CachedPoster(s);if(ExistsNonempty(dest))return dest;
        var ff=FindTool("ffmpeg");if(ff==null)return null;
        var tmp=Path.Combine(posterDir,Guid.NewGuid().ToString("N")+".jpg");
        try
        {
            var run=await RunAsync(ff,["-hide_banner","-loglevel","error","-nostdin","-y","-ss","0.15","-i",PlaybackPath(s),"-map","0:v:0","-frames:v","1","-vf","scale=960:-2","-q:v","3",tmp],token,null);
            if(run.Code!=0||!ExistsNonempty(tmp))return null;
            File.Move(tmp,dest,true);return dest;
        }
        catch(OperationCanceledException){throw;}catch{return null;}
        finally{try{File.Delete(tmp);}catch{}}
    }
    public async Task<string> ConvertAsync(Scene s,Action<string> report,CancellationToken token)
    {
        if(!Store.VideoExt.Contains(s.Extension))return store.MediaPath(s);
        var dest=CachedVideo(s);if(ExistsNonempty(dest))return dest;
        var ff=FindTool("ffmpeg")??throw new InvalidOperationException("FFmpeg is not installed or could not be found in PATH.");
        var tmp=Path.Combine(cacheDir,Guid.NewGuid().ToString("N")+".mp4");
        try
        {
            var input=store.MediaPath(s);
            string[] Args(bool gpu)
            {
                var a=new List<string>{"-hide_banner","-loglevel","warning","-nostdin","-y","-progress","pipe:1","-nostats"};
                if(gpu)a.AddRange(["-hwaccel","cuda"]);a.AddRange(["-i",input,"-map","0:v:0","-map","0:a:0?","-vf","pad=ceil(iw/2)*2:ceil(ih/2)*2"]);
                if(gpu)a.AddRange(["-c:v","h264_nvenc","-preset","p4","-tune","hq","-rc","vbr","-cq","19","-b:v","0"]);
                else a.AddRange(["-c:v","libx264","-preset","veryfast","-crf","20"]);
                a.AddRange(["-pix_fmt","yuv420p","-c:a","aac","-b:a","192k","-movflags","+faststart",tmp]);return a.ToArray();
            }
            report("Preparing H.264/AAC compatible copy • NVIDIA NVENC…");
            var result=await RunAsync(ff,Args(true),token,report);
            if(result.Code!=0||!ExistsNonempty(tmp))
            {
                token.ThrowIfCancellationRequested();
                report("NVIDIA conversion unavailable; converting once using CPU…");
                File.Delete(tmp);result=await RunAsync(ff,Args(false),token,report);
            }
            if(result.Code!=0||!ExistsNonempty(tmp))throw new InvalidOperationException("Conversion failed: "+Tail(result.Error,450));
            token.ThrowIfCancellationRequested();File.Move(tmp,dest,true);
            report("Compatible H.264/AAC copy ready. Original preserved.");return dest;
        }
        finally{try{File.Delete(tmp);}catch{}}
    }
    static string Tail(string s,int n)=>s.Length>n?s[^n..]:s;
    sealed record Result(int Code,string Output,string Error);
    static async Task<Result> RunAsync(string exe,IEnumerable<string> args,CancellationToken token,Action<string>? report)
    {
        var p=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in args)p.ArgumentList.Add(a);
        using var process=Process.Start(p)??throw new InvalidOperationException("Could not start FFmpeg.");
        using var cancel=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch{}});
        var errors=process.StandardError.ReadToEndAsync();
        var output=ReadOutputAsync();await process.WaitForExitAsync(token);
        return new(process.ExitCode,await output,await errors);
        async Task<string> ReadOutputAsync()
        {
            if(report==null)return await process.StandardOutput.ReadToEndAsync(token);
            string? line;long last=0;
            while((line=await process.StandardOutput.ReadLineAsync(token))!=null)
            {
                if(line.StartsWith("out_time=")&&Stopwatch.GetTimestamp()-last>=Stopwatch.Frequency)
                {last=Stopwatch.GetTimestamp();report("Converting compatible copy • "+line["out_time=".Length..]);}
            }
            return "";
        }
    }
}
