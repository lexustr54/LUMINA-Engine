using System.Globalization;
using System.Text;

namespace Lumina.Core;

// One shared, font-based clock layout for the WPF editor and MPV's libass OSD.
// Every line is a single centered text event; there are no per-stroke vector paths.
public sealed record ClockText(string Key,string Value,string Suffix,double X,double Y,double Size,double Spacing,
    double SuffixSize,string Font,bool Bold,string Color,string Accent,double Opacity,bool Shadow,int OutlineStrength=100);

public static class ClockTypography
{
    public static IReadOnlyList<ClockText> Layout(ClockSettings c,DateTime now,double width,double height)
    {
        if(!c.Enabled||width<5||height<5||!double.IsFinite(width)||!double.IsFinite(height))return Array.Empty<ClockText>();
        double scale=Math.Min(width/1920.0,height/1080.0)*c.Scale/100.0,opacity=c.Opacity/100.0;
        var culture=CultureInfo.GetCultureInfo(c.Language=="tr"?"tr-TR":"en-US");
        string inherited=c.Theme switch{"Axis"=>"Mono","Minimal"=>"Light","Editorial"=>"Serif","Bold"=>"Bold","Classic"=>"Classic",_=>"Modern"};
        (string Font,bool Bold,double Spacing) Face(string style,string key)
        {
            if(style=="Theme"&&!string.IsNullOrWhiteSpace(c.FontName))return (c.FontName,key!="time",key=="day"?4:key=="date"?2:0);
            var choice=style=="Theme"?inherited:style;
            return choice switch
            {
                "Light"=>("Segoe UI Light",false,key=="day"?3:1),
                "Mono"=>("Consolas",key=="time",key=="day"?4:1.5),
                "Serif"=>("Georgia",false,key=="day"?3:0.5),
                "Condensed"=>("Bahnschrift Condensed",false,key=="day"?4:0),
                "Bold"=>("Arial",true,key=="day"?4:0),
                "Classic"=>("Times New Roman",false,key=="day"?3:0),
                _=>(key=="time"?"Bahnschrift":"Segoe UI",key!="time",key=="day"?6:key=="date"?2:0)
            };
        }
        var rows=new List<ClockText>(3);
        ClockText Row(string key,string value,double[] pos,double size,string style,string tint,string suffix="",double suffixSize=0)
        {
            var face=Face(style,key);
            return new(key,value,suffix,pos[0]*width,pos[1]*height,size*scale,face.Spacing*scale,suffixSize*scale,face.Font,face.Bold,
                Store.ValidColor(tint)?tint:c.Tint,c.Accent,opacity,c.Glow,c.OutlineStrength);
        }
        if(c.Day)
        {
            var day=now.ToString(c.DayFormat is "Short" or "ShortUpper"?"ddd":"dddd",culture);
            if(c.DayFormat is "Upper" or "ShortUpper")day=day.ToUpper(culture);
            rows.Add(Row("day",day,c.DayPos,(inherited=="Light"?32:40)*c.DayScale/100.0,c.DayStyle,c.DayTint));
        }
        if(c.Time)
        {
            var time=now.ToString(c.H24?"HH:mm":"h:mm",CultureInfo.InvariantCulture);
            var extra=c.Seconds?now.ToString("ss",CultureInfo.InvariantCulture):"";
            if(c.Seconds&&c.SecondsLayout=="Inline"){time+=":"+extra;extra="";}
            if(c.TimeSeparator=="Dot")time=time.Replace(':','.');
            if(!c.H24)extra+=(extra.Length>0?"  ":"")+now.ToString("tt",culture);
            rows.Add(Row("time",time,c.TimePos,(inherited=="Light"?106:112)*c.TimeScale/100.0,c.TimeStyle,c.TimeTint,extra,38*c.TimeScale/100.0));
        }
        if(c.Date)
        {
            string fmt=c.DateFormat switch{"Short"=>"dd MMM yyyy","Numeric"=>"dd.MM.yyyy","ISO"=>"yyyy-MM-dd","MonthFirst"=>"MMMM d, yyyy","DayMonth"=>"dd MMMM",_=>"dd MMMM yyyy"};
            var date=now.ToString(fmt,culture);if(c.DateFormat=="LongUpper")date=date.ToUpper(culture);
            rows.Add(Row("date",date,c.DatePos,24*c.DateScale/100.0,c.DateStyle,c.DateTint));
        }
        return rows;
    }
    public static double Outline(double size,int strength=100)=>Math.Clamp(size*.030,0.75,5)*Math.Clamp(strength,0,150)/100.0;
    static string Num(double value)=>value.ToString("0.##",CultureInfo.InvariantCulture);
    static string Color(string hex)=>Store.ValidColor(hex)?"&H"+hex.Substring(5,2)+hex.Substring(3,2)+hex.Substring(1,2)+"&":"&HFFFFFF&";
    static string Alpha(double value)=>"&H"+((int)Math.Clamp(Math.Round(255*(1-value)),0,255)).ToString("X2",CultureInfo.InvariantCulture)+"&";
    static string SafeText(string text)=>text.Replace("\\","／").Replace("{","（").Replace("}","）").Replace("\r"," ").Replace("\n"," ");
    static string SafeFont(string name)
    {
        // Font names are data, never allow ASS control syntax.
        var s=new string(name.Where(c=>char.IsLetterOrDigit(c)||c==' '||c=='-'||c=='.'||c=='_').ToArray()).Trim();
        return s.Length>0?s:"Segoe UI";
    }
    public static string AssLine(ClockText r)
    {
        var t=new StringBuilder();
        t.Append(@"{\an5\pos(").Append(Num(r.X)).Append(',').Append(Num(r.Y)).Append(@")\fn").Append(SafeFont(r.Font))
          .Append(@"\fs").Append(Num(Math.Max(1,r.Size))).Append(@"\fsp").Append(Num(r.Spacing)).Append(@"\b").Append(r.Bold?'1':'0')
          .Append(@"\bord").Append(Num(Outline(r.Size,r.OutlineStrength))).Append(@"\shad").Append(r.Shadow?Num(Math.Max(1,r.Size*.025)):"0")
          .Append(@"\blur").Append(r.Shadow?"0.55":"0").Append(@"\1c").Append(Color(r.Color)).Append(@"\1a").Append(Alpha(r.Opacity))
          .Append(@"\3c&H101010&\3a").Append(Alpha(r.Opacity*.94)).Append(@"\4c&H000000&\4a").Append(Alpha(r.Opacity*.65)).Append('}')
          .Append(SafeText(r.Value));
        if(r.Suffix.Length>0)
        {
            t.Append(@"{\fs").Append(Num(Math.Max(1,r.SuffixSize))).Append(@"\fsp0\bord").Append(Num(Outline(r.SuffixSize,r.OutlineStrength)))
             .Append(@"\1c").Append(Color(r.Accent)).Append("}  ").Append(SafeText(r.Suffix));
        }
        return t.ToString();
    }
    public static string Ass(ClockSettings c,DateTime now,int width,int height)=>string.Join("\n",Layout(c,now,width,height).Select(AssLine));
}
