using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Lumina.Core;

namespace Lumina;
internal static class Paint
{
    public static Color Color(string s)=> (Color)ColorConverter.ConvertFromString(s)!;
    public static SolidColorBrush Brush(string s)=>Brush(Color(s));
    public static SolidColorBrush Brush(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
    public static Pen Pen(Color c,double width){var p=new Pen(Brush(c),width){StartLineCap=PenLineCap.Flat,EndLineCap=PenLineCap.Flat,LineJoin=PenLineJoin.Bevel};p.Freeze();return p;}
    public static Color Alpha(Color c,byte a)=>System.Windows.Media.Color.FromArgb(a,c.R,c.G,c.B);
    public static FormattedText Text(string text,double size,Brush b,double dpi,FontFamily? family=null,FontWeight? weight=null)=>
        new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(family??new FontFamily("Segoe UI"),FontStyles.Normal,weight??FontWeights.Medium,FontStretches.Normal),Math.Max(6,size),b,dpi);
    public static StreamGeometry Poly(IEnumerable<Point> points,bool closed)
    {
        var a=points.ToArray();var g=new StreamGeometry();if(a.Length>0)using(var c=g.Open()){c.BeginFigure(a[0],closed,closed);c.PolyLineTo(a.Skip(1).ToArray(),true,false);}g.Freeze();return g;
    }
}
internal sealed class ClockLayer:FrameworkElement,IDisposable
{
    readonly DispatcherTimer timer;
    readonly Dictionary<string,Rect> boxes=new();
    readonly bool preview;readonly string fontDir;ClockSettings config=new();long stamp=-1;string? drag;bool suspended;
    public bool Editing {get;set;}
    public event Action? Changed;
    public ClockLayer(bool preview,string fontDir)
    {
        this.preview=preview;this.fontDir=fontDir;IsHitTestVisible=preview;
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(400)};
        timer.Tick+=(_,_)=>{var now=DateTime.Now;long key=config.Seconds&&config.Time?now.Ticks/TimeSpan.TicksPerSecond:now.Ticks/TimeSpan.TicksPerMinute;if(key!=stamp){stamp=key;InvalidateVisual();}};
        MouseLeftButtonDown+=OnDown;MouseMove+=OnMove;MouseLeftButtonUp+=OnUp;SizeChanged+=(_,_)=>InvalidateVisual();
    }
    public void Apply(ClockSettings c)
    {
        config=c;stamp=-1;UpdateTimer();InvalidateVisual();
    }
    public void Suspend(bool value){suspended=value;UpdateTimer();if(!value)InvalidateVisual();}
    void UpdateTimer(){if(!suspended&&config.Enabled&&(config.Day||config.Date||config.Time))timer.Start();else timer.Stop();}
    public void Dispose(){timer.Stop();}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);boxes.Clear();double w=ActualWidth,h=ActualHeight;
        if(preview)dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
        if(!config.Enabled||w<10||h<10)return;
        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach(var row in ClockTypography.Layout(config,DateTime.Now,w,h))
        {
            FontFamily family;
            try{family=!string.IsNullOrWhiteSpace(config.FontName)&&row.Font==config.FontName?
                new FontFamily(new Uri(fontDir.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar),"./#"+row.Font):new FontFamily(row.Font);}
            catch{family=new FontFamily("Segoe UI");}
            var tint=Paint.Color(row.Color);var accent=Paint.Color(row.Accent);
            var weight=row.Bold?FontWeights.SemiBold:FontWeights.Normal;
            var glyphs=row.Value.Select(ch=>Paint.Text(ch.ToString(),row.Size,Paint.Brush(tint),dpi,family,weight)).ToArray();
            var suffix=row.Suffix.Length>0?Paint.Text("  "+row.Suffix,row.SuffixSize,Paint.Brush(accent),dpi,family,weight):null;
            double mainWidth=glyphs.Sum(g=>g.WidthIncludingTrailingWhitespace)+Math.Max(0,glyphs.Length-1)*row.Spacing;
            double width=mainWidth+(suffix?.WidthIncludingTrailingWhitespace??0),x=row.X-width*.5;
            dc.PushOpacity(row.Opacity);
            void Draw(FormattedText f,Point at,Color color,double size)
            {
                var g=f.BuildGeometry(at);var outline=Paint.Color("#101010");double stroke=ClockTypography.Outline(size,row.OutlineStrength);
                if(row.Shadow){dc.PushTransform(new TranslateTransform(0,Math.Max(.5,size*.025)));dc.DrawGeometry(Paint.Brush(Paint.Alpha(Colors.Black,125)),stroke>0?Paint.Pen(Paint.Alpha(Colors.Black,110),stroke*2.4):null,g);dc.Pop();}
                dc.DrawGeometry(Paint.Brush(color),stroke>0?Paint.Pen(outline,stroke*2):null,g);
                dc.DrawGeometry(Paint.Brush(color),null,g);
            }
            double top=row.Y-(glyphs.Length>0?glyphs.Max(f=>f.Height):row.Size)/2,xx=x;
            foreach(var f in glyphs){Draw(f,new Point(xx,top),tint,row.Size);xx+=f.WidthIncludingTrailingWhitespace+row.Spacing;}
            if(suffix!=null){double mainBaseline=glyphs.Length>0?glyphs.Max(f=>f.Baseline):row.Size;
                Draw(suffix,new Point(x+mainWidth,top+mainBaseline-suffix.Baseline),accent,row.SuffixSize);}
            dc.Pop();
            boxes[row.Key]=new Rect(x,top,Math.Max(1,width),Math.Max(1,row.Size*1.35));
        }
        if(preview&&Editing){var pen=new Pen(Paint.Brush("#78BFFF"),1){DashStyle=DashStyles.Dash};foreach(var b in boxes.Values){var r=b;r.Inflate(6,5);dc.DrawRoundedRectangle(null,pen,r,4,4);}}
    }
    void OnDown(object sender,MouseButtonEventArgs e)
    {
        if(!preview||!Editing)return;var pt=e.GetPosition(this);
        foreach(var (key,box) in boxes){var b=box;b.Inflate(8,8);if(!b.Contains(pt))continue;drag=key;CaptureMouse();e.Handled=true;return;}
    }
    void OnMove(object sender,MouseEventArgs e)
    {
        if(drag==null||e.LeftButton!=MouseButtonState.Pressed||ActualWidth<=0||ActualHeight<=0)return;
        var p=e.GetPosition(this);double[] v=[Math.Clamp(p.X/ActualWidth,.03,.97),Math.Clamp(p.Y/ActualHeight,.04,.96)];
        if(drag=="day")config.DayPos=v;else if(drag=="time")config.TimePos=v;else config.DatePos=v;
        InvalidateVisual();Changed?.Invoke();e.Handled=true;
    }
    void OnUp(object sender,MouseButtonEventArgs e){if(drag==null)return;drag=null;ReleaseMouseCapture();e.Handled=true;}
}
