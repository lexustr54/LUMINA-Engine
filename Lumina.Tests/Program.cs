using System.IO.Compression;
using System.Text.Json;
using Lumina.Core;
if(args.Length==2&&args[0]=="--export-clock-ass")
{
    var c=new ClockSettings();var text=ClockTypography.Ass(c,new DateTime(2026,12,26,1,2,3),1920,1080);
    string header="[Script Info]\nScriptType: v4.00+\nPlayResX: 1920\nPlayResY: 1080\nScaledBorderAndShadow: yes\n\n[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\nStyle: Default,Segoe UI,36,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,0,5,0,0,0,1\n\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n";
    File.WriteAllText(args[1],header+string.Join("\n",text.Split('\n').Select(line=>"Dialogue: 0,0:00:00.00,0:00:05.00,Default,,0,0,0,,"+line))+"\n");
    return 0;
}
int passed=0,failed=0;
void Test(string name,Action<Store,string> action)
{
    var root=Path.Combine(Path.GetTempPath(),"lumina-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
    try{var s=new Store(Path.Combine(root,"data"));action(s,root);Console.WriteLine("PASS "+name);passed++;}
    catch(Exception e){Console.WriteLine("FAIL "+name+": "+e);failed++;}
    finally{Directory.Delete(root,true);}
}
void Assert(bool cond,string message="Assertion failed"){if(!cond)throw new Exception(message);}
void Reject(Action a){try{a();}catch(InvalidDataException){return;}throw new Exception("Expected invalid data rejection.");}
string Media(string root,string file="sample.mp4"){var p=Path.Combine(root,file);File.WriteAllBytes(p,[1,2,3,4,5]);return p;}
Test("defaults",(s,r)=>{Assert(s.State.Language=="en");Assert(s.State.PauseFullscreen&&s.State.PauseCovered);Assert(new ClockSettings().Theme=="Eclipse"&&!new SceneOptions().Audio);});
Test("import copies original",(s,r)=>{var p=Media(r);var sc=s.AddMedia(p);Assert(File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(s.MediaPath(sc))));});
Test("settings persistence",(s,r)=>{var sc=s.AddMedia(Media(r));sc.Options.Clock.Scale=150;s.State.Assignments["display"]=sc.Id;s.Save();var reload=new Store(s.Root);Assert(reload.Current!.Options.Clock.Scale==150&&reload.State.Assignments["display"]==sc.Id);});
Test("legacy migration without overwriting settings.json",(s,r)=>{var sc=s.AddMedia(Media(r));var original=File.ReadAllText(s.SettingsPath);File.Move(s.SettingsPath,Path.Combine(s.Root,"settings.json"));var migrated=new Store(s.Root);Assert(migrated.Current!.Id==sc.Id);migrated.State.Language="tr";migrated.Save();Assert(File.ReadAllText(Path.Combine(s.Root,"settings.json"))==original);Assert(new Store(s.Root).State.Language=="tr");});
Test("remove entry preserves files",(s,r)=>{var p=Media(r);var sc=s.AddMedia(p);s.State.Assignments["x"]=sc.Id;s.Remove(sc);Assert(s.Current==null&&s.State.Assignments.Count==0&&File.Exists(p)&&File.Exists(s.MediaPath(sc)));});
Test("unknown file type rejected",(s,r)=>Reject(()=>s.AddMedia(Media(r,"a.exe"))));
Test("HTML rejected",(s,r)=>Reject(()=>s.AddMedia(Media(r,"a.html"))));
Test("empty video rejected",(s,r)=>{var p=Path.Combine(r,"zero.mp4");File.WriteAllBytes(p,[]);Reject(()=>s.AddMedia(p));});
Test("roundtrip pack",(s,r)=>{var sc=s.AddMedia(Media(r));sc.Options.Clock.DayPos=[.7,.4];sc.Options.Effect="Stars";sc.Options.Touch=true;var dst=Path.Combine(r,"a.lumina");s.Export(sc,dst);var imported=s.Import(dst);Assert(imported.Id!=sc.Id&&imported.Options.Clock.DayPos.SequenceEqual(new[]{.7,.4})&&imported.Options.Effect=="None"&&!imported.Options.Touch);});
Test("path traversal pack rejected",(s,r)=>{var dst=Path.Combine(r,"a.lumina");using(var z=ZipFile.Open(dst,ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("manifest.json").Open()))w.Write("{\"format\":1,\"media\":\"../media.mp4\"}");using var f=z.CreateEntry("../media.mp4").Open();f.WriteByte(1);}Reject(()=>s.Import(dst));Assert(!File.Exists(Path.Combine(r,"media.mp4")));});
Test("extra files rejected",(s,r)=>{var dst=Path.Combine(r,"a.lumina");using(var z=ZipFile.Open(dst,ZipArchiveMode.Create)){z.CreateEntry("manifest.json");z.CreateEntry("media.mp4");z.CreateEntry("evil.exe");}Reject(()=>s.Import(dst));});
Test("wrong pack version rejected",(s,r)=>{var dst=Path.Combine(r,"a.lumina");using(var z=ZipFile.Open(dst,ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("manifest.json").Open()))w.Write("{\"format\":99,\"media\":\"media.mp4\"}");using var f=z.CreateEntry("media.mp4").Open();f.WriteByte(1);}Reject(()=>s.Import(dst));});
Test("invalid options sanitized",(s,r)=>{var o=new SceneOptions{Fps=800,Volume=-1,Intensity=10000,Effect="??",Clock=new(){Theme="bad",Opacity=-1,DayPos=[-5,8],Tint="wrong"}};o.Normalize();Assert(o.Fps==60&&o.Volume==0&&o.Intensity==100&&o.Effect=="None"&&!o.Touch&&o.Clock.Opacity==15&&o.Clock.Theme=="Eclipse"&&o.Clock.Tint=="#F5F3FF"&&o.Clock.DayPos.SequenceEqual(new[]{.03,.96}));});
Test("invalid state JSON retained",(s,r)=>{File.WriteAllText(s.SettingsPath,"{\"selected\":[]}");var invalid=new Store(s.Root);Assert(invalid.Warning.Length>0&&invalid.State.Selected==""&&File.ReadAllText(s.SettingsPath)=="{\"selected\":[]}");});
Test("missing media filtered",(s,r)=>{var sc=s.AddMedia(Media(r));File.Delete(s.MediaPath(sc));var reload=new Store(s.Root);Assert(reload.State.Scenes.Count==0&&reload.Current==null);});
Test("cursor header import/persistence",(s,r)=>{var p=Path.Combine(r,"arrow.cur");File.WriteAllBytes(p,[0,0,2,0,1,0,0,0,0,0,0,0,0,0,0,0]);var c=s.AddCursor(p);Assert(new Store(s.Root).CurrentCursor!.Id==c.Id);});
Test("invalid cursor rejected",(s,r)=>{var p=Path.Combine(r,"a.ani");File.WriteAllBytes(p,new byte[30]);Reject(()=>s.AddCursor(p));});
Test("font extension rejected",(s,r)=>{var p=Media(r,"fake.exe");Reject(()=>s.AddFont(p));});
Test("unsafe storage filenames rejected",(s,r)=>{Assert(!Store.SafeFilename("../media.mp4")&&!Store.SafeFilename("..\\media.mp4")&&!Store.SafeFilename("C:media.mp4")&&Store.SafeFilename("local.mp4"));});
Test("per-scene settings independent",(s,r)=>{var a=s.AddMedia(Media(r,"a.mp4"));var b=s.AddMedia(Media(r,"b.mp4"));a.Options.Mouse=false;a.Options.Clock.Scale=150;Assert(b.Options.Mouse&&b.Options.Clock.Scale==100);});
Test("1080p and video FPS options persist",(s,r)=>{var sc=s.AddMedia(Media(r));Assert(sc.Options.VideoQuality=="1080p");sc.Options.EnhancedFps=60;sc.Options.SmoothVideo=true;sc.Options.HardwareDecode=false;s.Save();var copy=new Store(s.Root).Current!.Options;Assert(copy.EnhancedFps==60&&copy.SmoothVideo&&!copy.HardwareDecode);});
Test("video settings normalized",(s,r)=>{var o=new SceneOptions{EnhancedFps=999,VideoQuality="bad"};o.Normalize();Assert(o.EnhancedFps==0&&o.VideoQuality=="Auto");});
Test("clock typography uses single centered text events",(s,r)=>{var c=new ClockSettings();var now=new DateTime(2026,12,26,1,2,3);var rows=ClockTypography.Layout(c,now,1920,1080);Assert(rows.Count==3);Assert(rows[0].Value=="SATURDAY"&&rows[1].Value=="01:02"&&rows[1].Suffix=="03"&&rows[2].Value=="26 DECEMBER 2026");var ass=ClockTypography.Ass(c,now,1920,1080);Assert(ass.Split('\n').Length==3&&!ass.Contains(@"\p1")&&ass.Contains(@"\an5")&&ass.Contains(@"\3c&H101010&"));});
Test("clock typography Turkish and 12-hour format",(s,r)=>{var c=new ClockSettings{Language="tr",H24=false,Seconds=false};var rows=ClockTypography.Layout(c,new DateTime(2026,12,26,13,2,5),1920,1080);Assert(rows[0].Value=="CUMARTESİ"&&rows[1].Value=="1:02"&&rows[2].Value=="26 ARALIK 2026"&&rows[1].Suffix.Length>0);});
Test("clock position scales with display and independently moved date",(s,r)=>{var c=new ClockSettings{DatePos=[.7,.8],Day=false,Seconds=false};var rows=ClockTypography.Layout(c,new DateTime(2026,12,26,1,2,3),1280,720);Assert(rows.Count==2&&rows[0].X==640&&Math.Abs(rows[1].X-896)<.001&&Math.Abs(rows[1].Y-576)<.001&&rows[0].Suffix=="");c.Enabled=false;Assert(ClockTypography.Ass(c,DateTime.Now,1920,1080)=="");});
Test("clock font and text cannot insert ASS markup",(s,r)=>{var run=new ClockText("test","hello{\\p1}\nworld","",100,100,40,0,0,"Bad{\\p1}",false,"#FFFFFF","#000000",1,true);var ass=ClockTypography.AssLine(run);Assert(!ass.Contains(@"\p1")&&!ass.Contains('\n')&&ass.Contains(@"\fnBadp1"));});
Test("desktop startup runs at 15, 20, 30 and 60 requested FPS",(s,r)=>{
    foreach(int fps in new[]{15,20,30,60}){
        Assert(OverlayCadence.TryMotionStep(0,1000,1000,fps,out var dt));
        Assert(dt>=.90/OverlayCadence.EffectiveFps(fps));
        Assert(!OverlayCadence.TryMotionStep(1000,1001,1000,fps,out _));
        Assert(OverlayCadence.TryMotionStep(1000,1100,1000,fps,out _));
    }
});
Test("desktop wall clock updates independently of skipped motion ticks",(s,r)=>{
    var c=new ClockSettings();var gate=new ClockRefreshGate();var start=new DateTime(2026,12,26,21,0,2);
    string previous="";int renders=0;
    for(int tick=0;tick<=60;tick++){
        var now=start.AddMilliseconds(tick*200);
        if(!gate.ShouldRefresh(c,now,1920,1080,true))continue;
        var text=ClockTypography.Ass(c,now,1920,1080);
        Assert(text!=previous);previous=text;renders++;
    }
    Assert(renders==13);Assert(previous.Contains("14"));
});
Test("clock refresh at midnight and when resuming or decoder becomes ready",(s,r)=>{
    var c=new ClockSettings{Seconds=false};var gate=new ClockRefreshGate();var now=new DateTime(2026,12,26,23,59,59);
    Assert(gate.ShouldRefresh(c,now,1920,1080,false));
    Assert(!gate.ShouldRefresh(c,now,1920,1080,false));
    Assert(gate.ShouldRefresh(c,now,1920,1080,true));
    Assert(gate.ShouldRefresh(c,now.AddSeconds(1),1920,1080,true));
    Assert(ClockTypography.Ass(c,now.AddSeconds(1),1920,1080).Contains("SUNDAY"));
    gate.Reset();Assert(gate.ShouldRefresh(c,now.AddSeconds(1),1920,1080,true));
    Assert(gate.ShouldRefresh(c,now.AddSeconds(-3600),1920,1080,true));
});
Test("clock independent styles, sizes, tints and formats persist",(s,r)=>{
    var sc=s.AddMedia(Media(r));var c=sc.Options.Clock;
    c.TimeStyle="Mono";c.DayStyle="Serif";c.DateStyle="Light";c.TimeTint="#123456";c.DateTint="#FF7733";c.DayTint="#EECCBB";c.TimeScale=125;c.DayFormat="Title";c.DateFormat="ISO";c.SecondsLayout="Inline";c.TimeSeparator="Dot";c.OutlineStrength=0;s.Save();
    var reload=new Store(s.Root).Current!.Options.Clock;var rows=ClockTypography.Layout(reload,new DateTime(2026,12,27,0,12,30),1920,1080);
    Assert(rows[0].Value=="Sunday"&&rows[0].Font=="Georgia"&&rows[0].Color=="#EECCBB");
    Assert(rows[1].Value=="00.12.30"&&rows[1].Suffix==""&&rows[1].Font=="Consolas"&&rows[1].Size==140&&rows[1].Color=="#123456");
    Assert(rows[2].Value=="2026-12-27"&&rows[2].Font=="Segoe UI Light"&&rows[2].Color=="#FF7733");
    Assert(ClockTypography.Ass(reload,DateTime.Now,1920,1080).Contains(@"\bord0"));
});
Test("new clock options normalized safely",(s,r)=>{
    var c=new ClockSettings{TimeStyle="bad",DayStyle="bad",DateFormat="bad",TimeTint="bad",TimeScale=9999,OutlineStrength=-40,TimeSeparator="bad",SecondsLayout="bad"};c.Normalize();
    Assert(c.TimeStyle=="Theme"&&c.DayStyle=="Theme"&&c.DateFormat=="LongUpper"&&c.TimeTint==""&&c.TimeScale==175&&c.OutlineStrength==0&&c.TimeSeparator=="Colon"&&c.SecondsLayout=="Side");
});
Test("all six clock presets and independent override combinations render",(s,r)=>{
    var now=new DateTime(2026,12,27,15,12,30);
    foreach(var theme in new[]{"Eclipse","Axis","Minimal","Editorial","Bold","Classic"}){
        var c=new ClockSettings{Theme=theme,DateStyle="Condensed",DayStyle="Mono"};c.Normalize();
        var rows=ClockTypography.Layout(c,now,1920,1080);Assert(rows.Count==3&&rows[0].Font=="Consolas"&&rows[2].Font=="Bahnschrift Condensed");
        Assert(ClockTypography.Ass(c,now,1920,1080).Split('\n').Length==3);
    }
});
Test("legacy effects are disabled on reload without changing mouse motion",(s,r)=>{
    var sc=s.AddMedia(Media(r));sc.Options.Effect="Rain";sc.Options.Touch=true;sc.Options.Intensity=72;sc.Options.Mouse=true;sc.Options.Parallax=true;sc.Options.Fps=60;s.Save();
    var loaded=new Store(s.Root).Current!.Options;
    Assert(loaded.Effect=="None"&&!loaded.Touch&&loaded.MotionEnabled&&loaded.Intensity==72&&loaded.Fps==60);
});
Test("motion enabled only for active parallax and cover fit",(s,r)=>{
    var o=new SceneOptions();Assert(o.MotionEnabled&&!o.Touch&&o.Effect=="None");
    o.Fit="Contain";Assert(!o.MotionEnabled);o.Fit="Cover";
    o.Intensity=0;Assert(!o.MotionEnabled);o.Intensity=45;
    o.Mouse=false;Assert(!o.MotionEnabled);o.Mouse=true;
    o.Parallax=false;Assert(!o.MotionEnabled);o.Parallax=true;Assert(o.MotionEnabled);
});
Console.WriteLine($"Checks: {passed} passed, {failed} failed.");return failed==0?0:1;
