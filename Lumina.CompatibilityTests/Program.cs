using System.Diagnostics;
using System.Security.Cryptography;
using Lumina;
using Lumina.Core;
var root=Path.Combine(Path.GetTempPath(),"lumina-compat-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
void Assert(bool b,string m){if(!b)throw new Exception(m);}
static void Run(string command,params string[] args)
{
    var p=new ProcessStartInfo(command){UseShellExecute=false};
    foreach(var arg in args)p.ArgumentList.Add(arg);
    using var child=Process.Start(p)??throw new Exception("fixture command failed");child.WaitForExit();if(child.ExitCode!=0)throw new Exception("Fixture failed");
}
try
{
    var store=new Store(Path.Combine(root,"state"));var c=new VideoCompatibility(store);
    string ff=VideoCompatibility.FindTool("ffmpeg")??throw new Exception("FFmpeg fixture tool absent");
    var p=Path.Combine(root,"vp9-opus.mp4");
    Run(ff,"-hide_banner","-loglevel","error","-y","-f","lavfi","-i","testsrc2=s=320x180:r=60","-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-t","1","-c:v","libvpx-vp9","-c:a","libopus",p);
    var scene=store.AddMedia(p);var src=store.MediaPath(scene);
    var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(src)));
    var probe=await c.ProbeAsync(scene,CancellationToken.None);
    Assert(probe.Known&&!probe.Compatible&&probe.Video=="vp9"&&probe.Audio=="opus","VP9/Opus identification failed");
    Console.WriteLine("PASS VP9/Opus in MP4 detected as incompatible");
    var poster=await c.MakePosterAsync(scene,CancellationToken.None);
    Assert(poster!=null&&File.Exists(poster),"Still preview was not created");
    Console.WriteLine("PASS still preview extracted");
    var dest=await c.ConvertAsync(scene,Console.WriteLine,CancellationToken.None);
    Assert(dest!=src&&File.Exists(dest)&&c.HasCompatibleCopy(scene)&&c.PlaybackPath(scene)==dest,"Compatibility cache not active");
    Console.WriteLine("PASS compatibility copy selected");
    Assert(hash==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(src))),"Original media changed");
    Console.WriteLine("PASS original SHA-256 unchanged");
    var outScene=store.AddMedia(dest);var outProbe=await c.ProbeAsync(outScene,CancellationToken.None);
    Assert(outProbe.Known&&outProbe.Compatible&&outProbe.Video=="h264"&&outProbe.Audio=="aac"&&outProbe.Width==320&&outProbe.Height==180,"Output incompatible");
    Console.WriteLine("PASS H.264/AAC output verified at original dimensions");
    var cache=await c.ConvertAsync(scene,_=>throw new Exception("Redundant conversion"),CancellationToken.None);
    Assert(cache==dest,"Cache not reused");Console.WriteLine("PASS cache reused without conversion");
    var source24=Path.Combine(root,"source24.mp4");
    Run(ff,"-hide_banner","-loglevel","error","-y","-f","lavfi","-i","testsrc2=s=320x180:r=24:d=1.5","-c:v","libx264","-pix_fmt","yuv420p",source24);
    var scene24=store.AddMedia(source24);scene24.Options.EnhancedFps=60;scene24.Options.VideoQuality="1080p";
    var original24=store.MediaPath(scene24);var before=SHA256.HashData(File.ReadAllBytes(original24));
    Assert(c.MpvPath(scene24)==original24,"mpv should use original before optional preparation");
    var high=await c.OptimizeAsync(scene24,Console.WriteLine,CancellationToken.None);
    Assert(c.OptimizedReady(scene24)&&high!=original24&&c.MpvPath(scene24)==high,"optimized path missing");
    Assert(before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(original24))),"optimized source changed");
    var start=new ProcessStartInfo(VideoCompatibility.FindTool("ffprobe")!) {UseShellExecute=false,RedirectStandardOutput=true};
    foreach(var a in new[]{"-v","error","-select_streams","v:0","-show_entries","stream=avg_frame_rate","-of","default=nw=1:nk=1",high})start.ArgumentList.Add(a);
    using var proc=Process.Start(start)!;var actualFps=proc.StandardOutput.ReadToEnd().Trim();proc.WaitForExit();Assert(proc.ExitCode==0&&actualFps=="60/1","actual output frame rate is "+actualFps);
    Assert((await c.OptimizeAsync(scene24,_=>throw new Exception("Unexpected redundant optical flow"),CancellationToken.None))==high,"optimized cache not reused");
    Console.WriteLine("PASS optical flow 24→60 FPS, optimized path and cache reuse, SHA-256 unchanged");
    return 0;
}
finally{Directory.Delete(root,true);}
