using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lumina.Core;
public sealed class ClockSettings
{
    public bool Enabled { get; set; } = true;
    public bool Day { get; set; } = true;
    public bool Date { get; set; } = true;
    public bool Time { get; set; } = true;
    public bool Seconds { get; set; } = true;
    public bool H24 { get; set; } = true;
    public string Theme { get; set; } = "Eclipse";
    public string Language { get; set; } = "en";
    public string Tint { get; set; } = "#F5F3FF";
    public string Accent { get; set; } = "#A79BFF";
    public bool Glow { get; set; } = true;
    public int Opacity { get; set; } = 92;
    public int Scale { get; set; } = 100;
    public int DayScale { get; set; } = 100;
    public int DateScale { get; set; } = 100;
    public double[] DayPos { get; set; } = [.5,.135];
    public double[] TimePos { get; set; } = [.5,.230];
    public double[] DatePos { get; set; } = [.5,.315];
    public string FontName { get; set; } = "";
    // Independent, optional overrides; old scenes continue to inherit their selected theme.
    public string TimeStyle { get; set; } = "Theme";
    public string DayStyle { get; set; } = "Theme";
    public string DateStyle { get; set; } = "Theme";
    public string DayFormat { get; set; } = "Upper";
    public string DateFormat { get; set; } = "LongUpper";
    public string SecondsLayout { get; set; } = "Side";
    public string TimeSeparator { get; set; } = "Colon";
    public int TimeScale { get; set; } = 100;
    public int OutlineStrength { get; set; } = 70;
    public string TimeTint { get; set; } = "";
    public string DayTint { get; set; } = "";
    public string DateTint { get; set; } = "";
    public void Normalize()
    {
        Theme = Theme is "Eclipse" or "Axis" or "Minimal" or "Editorial" or "Bold" or "Classic" ? Theme : "Eclipse"; Language = Language=="tr"?"tr":"en";
        Tint = Store.ValidColor(Tint) ? Tint : "#F5F3FF"; Accent = Store.ValidColor(Accent) ? Accent : "#A79BFF";
        Opacity=Math.Clamp(Opacity,15,100); Scale=Math.Clamp(Scale,45,175);DayScale=Math.Clamp(DayScale,50,160);DateScale=Math.Clamp(DateScale,50,180);
        TimeStyle=Style(TimeStyle);DayStyle=Style(DayStyle);DateStyle=Style(DateStyle);
        DayFormat=DayFormat is "Upper" or "Title" or "Short" or "ShortUpper"?DayFormat:"Upper";
        DateFormat=DateFormat is "LongUpper" or "Long" or "Short" or "Numeric" or "ISO" or "MonthFirst" or "DayMonth"?DateFormat:"LongUpper";
        SecondsLayout=SecondsLayout is "Side" or "Inline"?SecondsLayout:"Side";
        TimeSeparator=TimeSeparator is "Colon" or "Dot"?TimeSeparator:"Colon";
        TimeScale=Math.Clamp(TimeScale,50,175);OutlineStrength=Math.Clamp(OutlineStrength,0,150);
        TimeTint=Store.ValidColor(TimeTint)?TimeTint:"";DayTint=Store.ValidColor(DayTint)?DayTint:"";DateTint=Store.ValidColor(DateTint)?DateTint:"";
        DayPos=Pos(DayPos,[.5,.135]); TimePos=Pos(TimePos,[.5,.23]);DatePos=Pos(DatePos,[.5,.315]);FontName=Store.Short(FontName,100);
    }
    static string Style(string? value)=>value is "Theme" or "Modern" or "Light" or "Mono" or "Serif" or "Condensed" or "Bold" or "Classic"?value:"Theme";
    static double[] Pos(double[]? p,double[] d)=>p is {Length:2} && p.All(double.IsFinite)? [Math.Clamp(p[0],.03,.97),Math.Clamp(p[1],.04,.96)]:d;
}
public sealed class SceneOptions
{
    public ClockSettings Clock { get; set; } = new();
    public bool Mouse { get; set; } = true;
    public bool Parallax { get; set; } = true;
    // Retain the old persisted fields for pack compatibility, but never enable removed effects.
    public bool Touch { get; set; } = false;
    public string Effect { get; set; } = "None";
    public int Intensity { get; set; } = 45;
    public string Fit { get; set; } = "Cover";
    // This is a parallax-update rate, not a decoder frame-rate cap.
    public int Fps { get; set; } = 30;
    // Smoothing blends adjacent source frames at the display refresh rate; optical-flow caches are separate.
    public bool SmoothVideo { get; set; }
    public string VideoQuality { get; set; } = "1080p";
    public int EnhancedFps { get; set; } = 0;
    public bool HardwareDecode { get; set; } = true;
    public bool Audio { get; set; }
    public int Volume { get; set; } = 35;
    public bool NowPlaying { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public bool MotionEnabled=>Mouse&&Parallax&&Fit=="Cover"&&Intensity>0;
    public void Normalize()
    {
        Clock??=new();Clock.Normalize();Effect="None";Touch=false;
        Fit=Fit is "Cover" or "Contain" or "Stretch"? Fit:"Cover";Fps=Math.Clamp(Fps,15,60);
        Intensity=Math.Clamp(Intensity,0,100);Volume=Math.Clamp(Volume,0,100);
        VideoQuality=VideoQuality is "Auto" or "1080p" or "720p" ? VideoQuality : "Auto"; EnhancedFps=EnhancedFps is 30 or 60 or 120?EnhancedFps:0;
    }
}
public sealed class Scene
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Filename { get; set; } = "";
    public SceneOptions Options { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public string Extension=>Path.GetExtension(Filename).ToLowerInvariant();
}
public sealed class CursorEntry
{
    public string Id { get; set; }=Guid.NewGuid().ToString("N");
    public string Name { get; set; }="";
    public string Filename { get; set; }="";
}
public sealed class Settings
{
    public string Language { get; set; } = "en";
    public string Selected { get; set; } = "";
    public Dictionary<string,string> Assignments { get; set; } = new();
    public bool PauseFullscreen { get; set; } = true;
    public bool PauseCovered { get; set; } = true;
    public bool HideIcons { get; set; } = true;
    public bool HideTaskbar { get; set; } = true;
    public string CursorId { get; set; } = "";
    public List<Scene> Scenes { get; set; } = new();
    public List<CursorEntry> Cursors { get; set; } = new();
}
public sealed class Store
{
    public const long MaxMedia=2L*1024*1024*1024;
    public static readonly HashSet<string> VideoExt = new(StringComparer.OrdinalIgnoreCase){".mp4",".m4v",".webm",".mkv",".mov",".avi",".wmv",".mpg",".mpeg"};
    public static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase){".png",".jpg",".jpeg",".bmp",".webp",".tif",".tiff"};
    public static bool ValidMedia(string ext)=>VideoExt.Contains(ext)||ImageExt.Contains(ext)||ext.Equals(".gif",StringComparison.OrdinalIgnoreCase);
    public static readonly JsonSerializerOptions Json = new(){PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower,PropertyNameCaseInsensitive=true,WriteIndented=true,MaxDepth=32};
    public static string Short(string? s,int max=120)=>s is null?"":s[..Math.Min(s.Length,max)];
    public static bool ValidColor(string? s)=>s!=null&&Regex.IsMatch(s,"^#[0-9a-fA-F]{6}$");
    public static bool ValidId(string? s)=>s!=null&&Regex.IsMatch(s,"^[a-f0-9]{32}$");
    public static bool SafeFilename(string? f)=>!string.IsNullOrWhiteSpace(f)&&f.Length<=255&&f.IndexOfAny(['/', '\\', ':','\0'])<0&&Path.GetFileName(f)==f&&f is not "." and not "..";
    public string Root {get;}
    public string MediaDir {get;}
    public string CursorDir {get;}
    public string FontDir {get;}
    public string SettingsPath {get;}
    public Settings State {get;private set;}=new();
    public string Warning {get;private set;}="";
    public Store(string? root=null)
    {
        Root=root??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LuminaEngine");
        MediaDir=Path.Combine(Root,"media");CursorDir=Path.Combine(Root,"cursors");FontDir=Path.Combine(Root,"fonts");
        foreach(var d in new[]{Root,MediaDir,CursorDir,FontDir})Directory.CreateDirectory(d);
        SettingsPath=Path.Combine(Root,"settings-native.json");Load();
    }
    public string MediaPath(Scene s)=>Path.Combine(MediaDir,s.Filename);
    public string CursorPath(CursorEntry c)=>Path.Combine(CursorDir,c.Filename);
    public Scene? Current=>State.Scenes.FirstOrDefault(x=>x.Id==State.Selected);
    public CursorEntry? CurrentCursor=>State.Cursors.FirstOrDefault(x=>x.Id==State.CursorId);
    public void Load()
    {
        var original=File.Exists(SettingsPath)?SettingsPath:Path.Combine(Root,"settings.json");
        if(!File.Exists(original))return;
        try
        {
            if(new FileInfo(original).Length>16*1024*1024)throw new InvalidDataException("Settings too large.");
            State=JsonSerializer.Deserialize<Settings>(File.ReadAllText(original),Json)??new();
            Normalize();
        }
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException or ArgumentException)
        {State=new();Warning="Settings could not be loaded; original file retained: "+e.Message;}
    }
    void Normalize()
    {
        State.Language=State.Language=="tr"?"tr":"en";State.Scenes??=new();State.Cursors??=new();State.Assignments??=new();
        State.Scenes=State.Scenes.Where(s=>s!=null&&ValidId(s.Id)&&SafeFilename(s.Filename)&&ValidMedia(s.Extension)&&File.Exists(MediaPath(s))).DistinctBy(s=>s.Id).ToList();
        foreach(var s in State.Scenes){s.Name=Short(s.Name);s.Options??=new();s.Options.Normalize();}
        State.Cursors=State.Cursors.Where(c=>c!=null&&ValidId(c.Id)&&SafeFilename(c.Filename)&&Path.GetExtension(c.Filename).ToLowerInvariant() is ".cur" or ".ani"&&File.Exists(CursorPath(c))).DistinctBy(c=>c.Id).ToList();
        var ids=State.Scenes.Select(s=>s.Id).ToHashSet();
        if(!ids.Contains(State.Selected))State.Selected=State.Scenes.FirstOrDefault()?.Id??"";
        State.Assignments=State.Assignments.Where(x=>ids.Contains(x.Value)).ToDictionary();
        if(!State.Cursors.Any(c=>c.Id==State.CursorId))State.CursorId="";
    }
    public void Save()
    {
        var tmp=Path.Combine(Root,"settings-"+Guid.NewGuid().ToString("N")+".tmp");
        try{File.WriteAllText(tmp,JsonSerializer.Serialize(State,Json));File.Move(tmp,SettingsPath,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public Scene AddMedia(string path,SceneOptions? options=null,string? name=null)
    {
        var ext=Path.GetExtension(path).ToLowerInvariant();if(!ValidMedia(ext))throw new InvalidDataException("Unsupported media type.");
        var fi=new FileInfo(path);if(!fi.Exists||fi.Length<=0||fi.Length>MaxMedia)throw new InvalidDataException("Media missing, empty or larger than 2 GiB.");
        Scene s=new(){Name=Short(name??Path.GetFileNameWithoutExtension(path)),Options=options??new()};
        s.Filename=s.Id+ext;s.Options.Normalize();
        try{File.Copy(path,MediaPath(s));State.Scenes.Add(s);State.Selected=s.Id;Save();return s;}
        catch{State.Scenes.Remove(s);if(File.Exists(MediaPath(s)))File.Delete(MediaPath(s));throw;}
    }
    public void Remove(Scene s)
    {
        State.Scenes.Remove(s);foreach(var k in State.Assignments.Where(x=>x.Value==s.Id).Select(x=>x.Key).ToList())State.Assignments.Remove(k);
        if(State.Selected==s.Id)State.Selected=State.Scenes.FirstOrDefault()?.Id??"";Save();
    }
    public static void ValidateCursor(string path)
    {
        var ext=Path.GetExtension(path).ToLowerInvariant();var fi=new FileInfo(path);
        if(ext is not (".cur" or ".ani")||!fi.Exists||fi.Length<16||fi.Length>8*1024*1024)throw new InvalidDataException("Expected a CUR or ANI under 8 MiB.");
        using var f=File.OpenRead(path);Span<byte> h=stackalloc byte[12];f.ReadExactly(h);
        if(ext==".cur"&&!(h[0]==0&&h[1]==0&&h[2]==2&&h[3]==0&&(h[4]!=0||h[5]!=0)))throw new InvalidDataException("Invalid CUR header.");
        if(ext==".ani"&&!(h[..4].SequenceEqual("RIFF"u8)&&h[8..12].SequenceEqual("ACON"u8)))throw new InvalidDataException("Invalid ANI header.");
    }
    public CursorEntry AddCursor(string path)
    {
        ValidateCursor(path);CursorEntry c=new(){Name=Short(Path.GetFileNameWithoutExtension(path))};c.Filename=c.Id+Path.GetExtension(path).ToLowerInvariant();
        File.Copy(path,CursorPath(c));State.Cursors.Add(c);State.CursorId=c.Id;Save();return c;
    }
    public string AddFont(string path)
    {
        var ext=Path.GetExtension(path).ToLowerInvariant();var fi=new FileInfo(path);
        if(ext is not (".ttf" or ".otf")||!fi.Exists||fi.Length<=0||fi.Length>25*1024*1024)throw new InvalidDataException("Expected TTF/OTF under 25 MiB.");
        var dst=Path.Combine(FontDir,Guid.NewGuid().ToString("N")+ext);File.Copy(path,dst);return dst;
    }
    sealed record PackManifest(int Format,string Name,string Media,SceneOptions Options);
    public void Export(Scene s,string path)
    {
        // Write next to the destination, then replace only after the complete archive is closed.
        var dest=Path.GetFullPath(path);var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var z=ZipFile.Open(tmp,ZipArchiveMode.Create)){var media="media"+s.Extension;z.CreateEntryFromFile(MediaPath(s),media,CompressionLevel.NoCompression);
                using var w=z.CreateEntry("manifest.json").Open();JsonSerializer.Serialize(w,new PackManifest(1,s.Name,media,s.Options),Json);}
            File.Move(tmp,dest,true);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public Scene Import(string path)
    {
        using var z=ZipFile.OpenRead(path);
        if(z.Entries.Count!=2||z.Entries.Select(e=>e.FullName).Distinct(StringComparer.Ordinal).Count()!=2)throw new InvalidDataException("Invalid pack structure.");
        var m=z.GetEntry("manifest.json")??throw new InvalidDataException("Manifest missing.");
        if(m.Length>65536)throw new InvalidDataException("Manifest too large.");
        PackManifest manifest;using(var f=m.Open())manifest=JsonSerializer.Deserialize<PackManifest>(f,Json)??throw new InvalidDataException("Invalid manifest.");
        if(manifest.Format!=1||!SafeFilename(manifest.Media)||!ValidMedia(Path.GetExtension(manifest.Media))||manifest.Media!="media"+Path.GetExtension(manifest.Media).ToLowerInvariant())throw new InvalidDataException("Unsafe pack manifest.");
        var file=z.GetEntry(manifest.Media)??throw new InvalidDataException("Missing media.");
        if(file.Length<=0||file.Length>MaxMedia)throw new InvalidDataException("Invalid media length.");
        var tmp=Path.Combine(Root,Guid.NewGuid().ToString("N")+Path.GetExtension(manifest.Media));
        try{using(var src=file.Open())using(var dst=File.Create(tmp)){byte[] b=new byte[131072];long total=0;int n;while((n=src.Read(b))>0){total+=n;if(total>file.Length||total>MaxMedia)throw new InvalidDataException("Media length mismatch.");dst.Write(b,0,n);}}
            return AddMedia(tmp,manifest.Options,manifest.Name);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
