using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Lumina.Core;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
namespace Lumina;
internal sealed class Studio:Window
{
    readonly Controller ctrl;readonly Store store;Settings state=>store.State;
    readonly CancellationTokenSource lifetime=new();CancellationTokenSource? posterJob,optimizationJob;bool preparing;
    readonly Stage preview;readonly Forms.NotifyIcon tray;readonly DispatcherTimer stats;
    Grid? layout,contentColumns;StackPanel? sidebar;Border? side,previewCard;AspectFrame? previewFrame;TextBlock title=null!,subtitle=null!,status=null!,active=null!,mediaStatus=null!,sceneName=null!,sceneDetails=null!,perfText=null!;
    Button applyBtn=null!,stopBtn=null!,previewBtn=null!,cleanBtn=null!;ComboBox monitor=null!;
    List<Button> nav=new();int page;bool exiting,previewPlaying,building;IntPtr hwnd;List<int> hotkeys=new();
    string lastStatus="Ready";long lastPerf;TimeSpan lastCpu;readonly Process process=Process.GetCurrentProcess();
    public Studio(Controller controller)
    {
        ctrl=controller;store=ctrl.Store;Title="Lumina";Width=1250;Height=800;MinWidth=980;MinHeight=650;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Theme.Bg;Foreground=Theme.Text;FontFamily=new FontFamily("Segoe UI");FontSize=13;Resources.MergedDictionaries.Add(Theme.Resources());
        Icon=new BitmapImage(new Uri("pack://application:,,,/assets/lumina.png",UriKind.Absolute));
        preview=new Stage(true,store.FontDir){Background=Paint.Brush("#181818")};
        preview.Status+=s=>{if(mediaStatus!=null)mediaStatus.Text=s.Length>100?s[..100]:s;ctrl.Report(s);};
        preview.Changed+=()=>{ctrl.Update(store.Current);};
        preview.PlaybackFailed+=()=>{previewPlaying=false;ctrl.SetPreviewExclusive(false);if(previewBtn!=null)previewBtn.Content=L("Play preview","Ön izlemeyi oynat");};
        ctrl.Status+=SetStatus;ctrl.Changed+=RefreshStatus;
        SourceInitialized+=(_,_)=>{hwnd=new WindowInteropHelper(this).Handle;var source=HwndSource.FromHwnd(hwnd);source?.AddHook(Hotkey);Theme.ApplyWindow(hwnd);hotkeys=Native.RegisterKeys(hwnd);if(hotkeys.Count<3)SetStatus("Some shortcuts are unavailable; use Studio or tray.");};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)StopPreview(false);preview.SetPreviewVisible(page<=3&&IsVisible&&WindowState!=WindowState.Minimized);};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)StopPreview(false);preview.SetPreviewVisible(page<=3&&IsVisible&&WindowState!=WindowState.Minimized);};
        Closing+=(_,e)=>{if(!exiting){e.Cancel=true;HideToTray();}};
        tray=new Forms.NotifyIcon(){Text="LUMINA Engine",Icon=new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory,"lumina.ico")),Visible=true};
        tray.DoubleClick+=(_,_)=>Dispatcher.BeginInvoke(new Action(OpenStudio));
        BuildTray();
        stats=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};stats.Tick+=(_,_)=>{if(IsVisible&&WindowState!=WindowState.Minimized)RefreshStatus();};stats.Start();
        Build();if(store.Warning.Length>0)SetStatus(store.Warning);
    }
    string L(string en,string tr)=>state.Language=="tr"?tr:en;
    static void Row(Grid g,UIElement e,int row,int col=0,int span=1){Grid.SetRow(e,row);Grid.SetColumn(e,col);Grid.SetColumnSpan(e,span);g.Children.Add(e);}
    static TextBlock Text(string value,double size=13,Brush? fg=null,FontWeight? weight=null)=>new(){Text=value,FontSize=size,Foreground=fg??Theme.Text,FontWeight=weight??FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    static Border Card(UIElement child,string background="#292929",Thickness? padding=null)=>new(){Child=child,Background=Paint.Brush(background),BorderBrush=Paint.Brush("#414141"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=padding??new Thickness(16)};
    static StackPanel Section(Panel parent,string label)
    {
        var p=Col();Header(p,label);Add(parent,Card(p,"#303030",new Thickness(14)),12);return p;
    }
    static StackPanel Advanced(Panel parent,string label,bool expanded=false)
    {
        var p=Col();p.Margin=new Thickness(2,12,2,0);
        var e=new Expander{Header=Text(label,13,Theme.Text,FontWeights.SemiBold),Content=p,Foreground=Theme.Text,IsExpanded=expanded};
        Add(parent,Card(e,"#303030",new Thickness(12)),12);return p;
    }
    static TextBlock IconText(string glyph)=>new(){Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,Width=29,VerticalAlignment=VerticalAlignment.Center,Foreground=Theme.Accent};
    sealed class AspectFrame:Decorator
    {
        public double Aspect=16.0/9;
        Size Fit(Size a)
        {
            double w=double.IsInfinity(a.Width)?640:Math.Max(0,a.Width),h=double.IsInfinity(a.Height)?w/Aspect:Math.Max(0,a.Height);
            if(w/Math.Max(1,h)>Aspect)w=h*Aspect;else h=w/Aspect;
            return new Size(Math.Max(0,w),Math.Max(0,h));
        }
        protected override Size MeasureOverride(Size availableSize){var fit=Fit(availableSize);Child?.Measure(fit);return fit;}
        protected override Size ArrangeOverride(Size finalSize){var fit=Fit(finalSize);Child?.Arrange(new Rect((finalSize.Width-fit.Width)/2,(finalSize.Height-fit.Height)/2,fit.Width,fit.Height));return finalSize;}
    }
    static StackPanel Col()=>new(){Orientation=Orientation.Vertical};
    static void Add(Panel p,FrameworkElement e,double space=8){e.Margin=new Thickness(0,0,0,space);p.Children.Add(e);}
    static void Divider(Panel p)=>Add(p,new Border{Height=1,Background=Paint.Brush("#424242")},11);
    static void Header(Panel p,string text)=>Add(p,Text(text,15,Theme.Text,FontWeights.SemiBold),12);
    Button Btn(string text,Action action,bool primary=false)
    {
        var b=new Button(){Content=text,MinHeight=37,HorizontalContentAlignment=HorizontalAlignment.Center};
        if(primary){b.Background=Theme.Accent;b.Foreground=Paint.Brush("#14222C");b.BorderBrush=Paint.Brush("#A4D9FF");}
        b.Click+=(_,_)=>{try{action();}catch(Exception e){SetStatus(e.Message);}};return b;
    }
    Button Nav(string text,string glyph,int index)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var tile=new Border{Width=35,Height=35,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,10,0),RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(1,1),ClipToBounds=true};
        string[] icons=["wallpapers","clock","effects","video","desktop","settings"];
        try
        {
            var img=new BitmapImage(new Uri("pack://application:,,,/assets/nav/"+icons[index]+".png",UriKind.Absolute));
            tile.Child=new Image{Source=img,Stretch=Stretch.UniformToFill,SnapsToDevicePixels=true};
        }
        catch{tile.Child=IconText(glyph);}
        row.Children.Add(tile);row.Children.Add(Text(text,13,Theme.Text,FontWeights.Medium));
        var b=Btn(text,()=>Goto(index));b.Content=row;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(9,6,8,6);
        b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.MinHeight=48;b.ToolTip=text;
        void Animate(double scale)
        {
            if(tile.RenderTransform is not ScaleTransform transform)return;
            var anim=new DoubleAnimation(scale,TimeSpan.FromMilliseconds(155)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            transform.BeginAnimation(ScaleTransform.ScaleXProperty,anim);transform.BeginAnimation(ScaleTransform.ScaleYProperty,anim);
        }
        b.MouseEnter+=(_,_)=>{Animate(1.18);if(index!=page)b.Background=Paint.Brush("#343D47");b.BorderBrush=Paint.Brush("#6DADD5");};
        b.MouseLeave+=(_,_)=>{Animate(1);b.Background=Paint.Brush(index==page?"#3E464D":"#252525");b.BorderBrush=index==page?Paint.Brush("#6898B9"):Brushes.Transparent;};
        nav.Add(b);return b;
    }
    public void Build()
    {
        building=true;
        if(preview.Parent is Panel old)old.Children.Remove(preview);if(preview.Parent is Decorator decor)decor.Child=null;
        layout=new Grid(){Background=Theme.Bg};layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(218)});layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});Content=layout;
        var rail=new Grid{Background=Paint.Brush("#252525")};rail.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});rail.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Row(layout,rail,0);
        sidebar=Col();sidebar.Margin=new Thickness(14,22,14,8);Row(rail,sidebar,0);
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};brand.Children.Add(new Image{Source=Icon,Width=34,Height=34,Margin=new Thickness(6,0,12,0)});brand.Children.Add(Text("Lumina",23,Theme.Text,FontWeights.SemiBold));Add(sidebar,brand,30);
        nav.Clear();
        Add(sidebar,Nav(L("Wallpapers","Duvar kâğıtları"),"\uE91B",0),4);
        Add(sidebar,Nav(L("Clock","Saat"),"\uE823",1),4);
        Add(sidebar,Nav(L("Motion","Hareket"),"\uE945",2),4);
        Add(sidebar,Nav(L("Video","Video"),"\uE714",3),4);
        Divider(sidebar);
        Add(sidebar,Nav(L("Desktop","Masaüstü"),"\uE7F4",4),4);
        Add(sidebar,Nav(L("Settings","Ayarlar"),"\uE713",5),4);
        var footer=Col();footer.Margin=new Thickness(16,4,16,16);Divider(footer);
        Add(footer,Text("Lumina 0.3.2",11,Theme.Muted),10);
        var exit=Btn(L("Exit Lumina","Lumina'dan çık"),Exit);exit.HorizontalContentAlignment=HorizontalAlignment.Left;Add(footer,exit,0);Row(rail,footer,1);
        var main=new Grid{Margin=new Thickness(26,21,24,14)};main.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});main.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});main.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});Row(layout,main,0,1);
        var heading=new Grid{Margin=new Thickness(0,0,0,21)};heading.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});heading.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});var words=Col();title=Text("",29,Theme.Text,FontWeights.SemiBold);Add(words,title,5);subtitle=Text("",13,Theme.Muted);words.Children.Add(subtitle);Row(heading,words,0);
        cleanBtn=Btn(L("Clean desktop","Temiz masaüstü"),ctrl.CleanToggle);cleanBtn.VerticalAlignment=VerticalAlignment.Center;Row(heading,cleanBtn,0,1);Row(main,heading,0);
        contentColumns=new Grid();contentColumns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});contentColumns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});contentColumns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(340),MinWidth=300});Row(main,contentColumns,1);
        var pgrid=new Grid();pgrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});pgrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});pgrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var previewHead=new Grid(){Margin=new Thickness(0,0,0,12)};previewHead.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});previewHead.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});Row(previewHead,Text(L("Preview","Ön izleme"),15,Theme.Text,FontWeights.SemiBold),0);
        mediaStatus=Text(L("Still preview","Sabit ön izleme"),11,Theme.Muted);mediaStatus.MaxWidth=210;mediaStatus.TextWrapping=TextWrapping.NoWrap;mediaStatus.TextTrimming=TextTrimming.CharacterEllipsis;Row(previewHead,mediaStatus,0,1);Row(pgrid,previewHead,0);
        previewFrame=new AspectFrame{Child=preview};var frame=Card(previewFrame,"#171717",new Thickness(0));frame.CornerRadius=new CornerRadius(6);frame.ClipToBounds=true;Row(pgrid,frame,1);
        var buttons=Col();buttons.Margin=new Thickness(0,16,0,0);sceneName=Text("",17,Theme.Text,FontWeights.SemiBold);sceneName.TextWrapping=TextWrapping.NoWrap;sceneName.TextTrimming=TextTrimming.CharacterEllipsis;Add(buttons,sceneName,5);sceneDetails=Text("",12,Theme.Muted);Add(buttons,sceneDetails,14);
        monitor=new ComboBox();FillMonitors();monitor.SelectionChanged+=(_,_)=>UpdateAspect();Add(buttons,monitor,10);UpdateAspect();
        var applyRow=new Grid();applyRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});applyRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});applyRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});applyRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});applyRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        applyBtn=Btn(L("Apply wallpaper","Duvar kâğıdı uygula"),Apply,true);Row(applyRow,applyBtn,0);previewBtn=Btn(L("Play preview","Ön izlemeyi oynat"),TogglePreview);Row(applyRow,previewBtn,0,2);stopBtn=Btn(L("Stop","Durdur"),Stop);Row(applyRow,stopBtn,0,4);Add(buttons,applyRow,0);Row(pgrid,buttons,2);
        previewCard=Card(pgrid);Row(contentColumns,previewCard,0);
        side=new Border{Padding=new Thickness(0),Background=Brushes.Transparent};Row(contentColumns,side,0,2);
        var bottom=new Grid{Margin=new Thickness(0,12,0,0)};bottom.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});bottom.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});status=Text(lastStatus,12,Theme.Muted);status.TextTrimming=TextTrimming.CharacterEllipsis;status.TextWrapping=TextWrapping.NoWrap;status.ToolTip=lastStatus;Row(bottom,status,0);active=Text("",11,Theme.Muted);active.Margin=new Thickness(12,0,0,0);Row(bottom,active,0,1);Row(main,bottom,2);
        building=false;SelectScene(store.Current,false);Goto(page);RefreshStatus();BuildTray();
    }
    void UpdateAspect()
    {
        if(previewFrame==null)return;
        var selected=(monitor?.SelectedItem as Choice)?.Value;
        var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==selected)??Forms.Screen.PrimaryScreen;
        if(screen!=null&&screen.Bounds.Height>0)previewFrame.Aspect=(double)screen.Bounds.Width/screen.Bounds.Height;
        previewFrame.InvalidateMeasure();
    }
    sealed record Choice(string Value,string Label){public override string ToString()=>Label;}
    ComboBox Choices(IEnumerable<Choice> items,string current,Action<string> change)
    {
        var cb=new ComboBox();foreach(var item in items)cb.Items.Add(item);
        cb.SelectedItem=cb.Items.Cast<Choice>().FirstOrDefault(i=>i.Value==current)??cb.Items.Cast<Choice>().FirstOrDefault();
        cb.SelectionChanged+=(_,_)=>{if(cb.SelectedItem is Choice item)change(item.Value);};return cb;
    }
    void FillMonitors()
    {
        if(monitor==null)return;string current=(monitor.SelectedItem as Choice)?.Value??"*";monitor.Items.Clear();monitor.Items.Add(new Choice("*",L("All displays","Tüm ekranlar")));
        int i=0;foreach(var s in Forms.Screen.AllScreens)monitor.Items.Add(new Choice(s.DeviceName,$"{++i} · {s.Bounds.Width}×{s.Bounds.Height}"));
        monitor.SelectedItem=monitor.Items.Cast<Choice>().FirstOrDefault(x=>x.Value==current)??monitor.Items[0];
    }
    void Goto(int index)
    {
        page=Math.Clamp(index,0,5);
        string[] names=[L("Wallpapers","Duvar kâğıtları"),L("Clock","Saat"),L("Motion","Hareket"),L("Video","Video"),L("Desktop","Masaüstü"),L("Settings","Ayarlar")];
        string[] desc=[L("Choose and personalize your desktop.","Duvar kâğıdını seç ve kişiselleştir."),L("Make the time your own.","Saatin görünümünü düzenle."),L("Gentle wallpaper motion that follows your mouse.","Fareyi takip eden yumuşak duvar kâğıdı hareketi."),L("Quality, playback and sound.","Kalite, oynatma ve ses."),L("Control desktop icons, taskbar and cursors.","Simgeleri, görev çubuğunu ve imleçleri yönet."),L("Performance, language and diagnostics.","Performans, dil ve tanılama.")];
        title.Text=names[page];subtitle.Text=desc[page];
        for(int i=0;i<nav.Count;i++){nav[i].Background=Paint.Brush(i==page?"#3E464D":"#252525");nav[i].BorderBrush=i==page?Paint.Brush("#6898B9"):Brushes.Transparent;}
        if(page!=1){preview.Clock.Editing=false;preview.Clock.InvalidateVisual();}
        bool visible=page<=3;if(!visible)StopPreview(false);
        if(previewCard!=null&&contentColumns!=null&&side!=null)
        {
            previewCard.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            contentColumns.ColumnDefinitions[0].Width=visible?new GridLength(1,GridUnitType.Star):new GridLength(0);
            contentColumns.ColumnDefinitions[1].Width=visible?new GridLength(16):new GridLength(0);
            contentColumns.ColumnDefinitions[2].Width=visible?new GridLength(340):new GridLength(1,GridUnitType.Star);
            Grid.SetColumn(side,visible?2:0);Grid.SetColumnSpan(side,visible?1:3);
        }
        preview.SetPreviewVisible(visible&&IsVisible&&WindowState!=WindowState.Minimized);
        RenderPage();
    }
    void RenderPage()
    {
        if(side==null)return;var list=Col();list.Margin=new Thickness(0,0,6,2);
        if(page==0)LibraryPage(list);else if(page==1)ClockPage(list);else if(page==2)MotionPage(list);else if(page==3)VideoPage(list);else if(page==4)SystemPage(list);else SettingsPage(list);
        if(page>=4){list.MaxWidth=800;list.HorizontalAlignment=HorizontalAlignment.Left;}
        side.Child=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    }
    void LibraryPage(StackPanel root)
    {
        var p=Section(root,L("Your library","Kütüphanen"));Add(p,Btn(L("+  Add wallpaper","+  Duvar kâğıdı ekle"),ImportMedia,true),10);
        var lb=new ListBox{MinHeight=100,MaxHeight=340,BorderThickness=new Thickness(0),Background=Brushes.Transparent};ScrollViewer.SetHorizontalScrollBarVisibility(lb,ScrollBarVisibility.Disabled);
        foreach(var s in state.Scenes)
        {
            var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(72)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            UIElement visual=Text("▶",24,Theme.Accent,FontWeights.SemiBold);
            try{
                string? path=Store.ImageExt.Contains(s.Extension)?store.MediaPath(s):ctrl.Compatibility.PosterPath(s);
                if(path!=null&&File.Exists(path)){var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=144;bmp.UriSource=new Uri(path,UriKind.Absolute);bmp.EndInit();bmp.Freeze();visual=new Image{Source=bmp,Stretch=Stretch.UniformToFill};}
            }catch{}
            var thumb=new Border{Background=Paint.Brush("#1D1D1D"),CornerRadius=new CornerRadius(5),ClipToBounds=true,Height=44,Width=65,HorizontalAlignment=HorizontalAlignment.Left,Child=visual};Row(row,thumb,0);
            var words=Col();words.Margin=new Thickness(6,0,0,0);var name=Text(s.Name,12,Theme.Text,FontWeights.Medium);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=s.Name;Add(words,name,4);words.Children.Add(Text(s.Extension.TrimStart('.').ToUpperInvariant(),11,Theme.Muted));Row(row,words,0,1);
            var item=new ListBoxItem{Content=row,Tag=s,ToolTip=s.Name};lb.Items.Add(item);if(s.Id==state.Selected)lb.SelectedItem=item;
        }
        lb.SelectionChanged+=(_,_)=>{if(lb.SelectedItem is ListBoxItem {Tag:Scene s})SelectScene(s,false);};Add(p,lb,8);
        if(state.Scenes.Count==0)Add(p,Text(L("Import a video or image to get started.","Başlamak için video veya görsel ekle."),12,Theme.Muted));
        var rowActions=new Grid();rowActions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});rowActions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});rowActions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});Row(rowActions,Btn(L("Rename","Ad değiştir"),Rename),0);Row(rowActions,Btn(L("Remove","Kaldır"),Remove),0,2);Add(p,rowActions,0);
        var workshop=Advanced(root,L("Local Workshop","Yerel Workshop"));Add(workshop,Btn(L("Import .lumina"," .lumina içe aktar"),ImportPack));Add(workshop,Btn(L("Export selected","Seçili olanı dışa aktar"),ExportPack),0);
    }
    void Check(StackPanel p,string name,bool value,Action<bool> change)
    {
        var b=new CheckBox{Content=Text(name,13),IsChecked=value,Margin=new Thickness(0,2,0,4)};
        b.Checked+=(_,_)=>change(true);b.Unchecked+=(_,_)=>change(false);Add(p,b,4);
    }
    void Combo(StackPanel p,string title,IEnumerable<Choice> items,string current,Action<string> change)
    {
        Add(p,Text(title,12,Theme.Accent,FontWeights.SemiBold),5);Add(p,Choices(items,current,change),12);
    }
    void Slider(StackPanel p,string name,int value,int min,int max,Action<int> change)
    {
        var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});Row(g,Text(name,12),0);var v=Text(value.ToString(),12,Theme.Muted);Row(g,v,0,1);Add(p,g,3);
        var s=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,Foreground=Theme.Accent,Margin=new Thickness(1,1,1,5)};
        s.ValueChanged+=(_,_)=>{v.Text=((int)s.Value).ToString();change((int)s.Value);};Add(p,s,8);
    }
    bool Selected(Panel p,out Scene scene)
    {
        if(store.Current is Scene current){scene=current;return true;}
        scene=null!;Add(p,Card(Text(L("Add a wallpaper first.","Önce bir duvar kâğıdı ekle."),14,Theme.Muted)));Add(p,Btn(L("Open library","Kütüphaneyi aç"),()=>Goto(0),true));return false;
    }
    Choice[] ClockStyles()=>[new("Theme",L("Follow preset","Hazır stili kullan")),new("Modern",L("Modern · Bahnschrift","Modern · Bahnschrift")),
        new("Light",L("Light · Segoe UI","İnce · Segoe UI")),new("Mono",L("Digital · Consolas","Dijital · Consolas")),
        new("Serif",L("Editorial · Georgia","Zarif · Georgia")),new("Condensed",L("Condensed · Bahnschrift","Dar · Bahnschrift")),new("Bold",L("Bold · Arial","Kalın · Arial")),new("Classic",L("Classic · Times","Klasik · Times"))];
    void ColorControl(StackPanel root,string label,Func<string> get,Action<string> set,string inherited)
    {
        var panel=new Grid();panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});panel.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Button? color=null;
        void Sample(){if(color!=null)color.BorderBrush=Paint.Brush(Store.ValidColor(get())?get():inherited);}
        color=Btn(label,()=>{using var dlg=new Forms.ColorDialog();var value=Paint.Color(Store.ValidColor(get())?get():inherited);dlg.Color=System.Drawing.Color.FromArgb(value.R,value.G,value.B);
            if(dlg.ShowDialog()==Forms.DialogResult.OK){set($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");Sample();Change();}});
        Sample();Row(panel,color,0);
        var reset=Btn(L("Default","Varsayılan"),()=>{set("");Sample();Change();});Row(panel,reset,0,2);Add(root,panel);
    }
    void ClockPage(StackPanel root)
    {
        if(!Selected(root,out var scene))return;var c=scene.Options.Clock;
        var p=Section(root,L("Clock appearance","Saat görünümü"));Check(p,L("Show clock","Saati göster"),c.Enabled,v=>{c.Enabled=v;Change();});
        Combo(p,L("Preset","Hazır stil"),[new("Eclipse",L("Eclipse · Modern","Eclipse · Modern")),new("Axis",L("Axis · Digital","Axis · Dijital")),new("Minimal",L("Minimal · Light","Minimal · İnce")),new("Editorial",L("Editorial · Serif","Editorial · Zarif")),new("Bold",L("Bold · High impact","Bold · Kalın")),new("Classic",L("Classic · Timeless","Classic · Klasik"))],c.Theme,v=>{c.Theme=v;Change();});
        Slider(p,L("Overall size","Genel boyut"),c.Scale,45,175,v=>{c.Scale=v;Change();});
        var presets=Choices([new Choice("custom",L("Custom position","Özel konum")),new Choice("top",L("Top center","Üst orta")),new Choice("center",L("Center","Orta")),new Choice("left",L("Top left","Üst sol")),new Choice("bottom",L("Bottom right","Alt sağ"))],"custom",v=>{
            if(v=="custom")return;double x=v=="left"?.25:v=="bottom"?.75:.5;
            double y=v=="center"?.5:v=="bottom"?.78:.23;c.DayPos=[x,y-.095];c.TimePos=[x,y];c.DatePos=[x,y+.085];Change();
        });Add(p,Text(L("Position presets","Konum düzenleri"),12,Theme.Accent,FontWeights.SemiBold),5);Add(p,presets);
        var move=Btn(preview.Clock.Editing?L("Finish positioning","Konumu kaydet"):L("Edit positions","Konumları düzenle"),()=>{if(previewPlaying)StopPreview(false);preview.Clock.Editing=!preview.Clock.Editing;preview.Clock.InvalidateVisual();RenderPage();});Add(p,move);
        if(preview.Clock.Editing)Add(p,Text(L("Drag the day, time or date in preview.","Ön izlemede gün, saat veya tarihi sürükle."),11,Theme.Muted));
        var time=Advanced(root,L("Time","Saat"),true);
        Check(time,L("Show time","Saati göster"),c.Time,v=>{c.Time=v;Change();});
        Combo(time,L("Typeface","Yazı tipi"),ClockStyles(),c.TimeStyle,v=>{c.TimeStyle=v;Change();});
        Check(time,L("24-hour clock","24 saat"),c.H24,v=>{c.H24=v;Change();});
        Check(time,L("Seconds","Saniye"),c.Seconds,v=>{c.Seconds=v;Change();});
        Combo(time,L("Seconds arrangement","Saniye düzeni"),[new("Side",L("Small · 12:34 56","Küçük · 12:34 56")),new("Inline","12:34:56")],c.SecondsLayout,v=>{c.SecondsLayout=v;Change();});
        Combo(time,L("Separator","Ayırıcı"),[new("Colon","12:34"),new("Dot","12.34")],c.TimeSeparator,v=>{c.TimeSeparator=v;Change();});
        Slider(time,L("Time size","Saat boyutu"),c.TimeScale,50,175,v=>{c.TimeScale=v;Change();});
        ColorControl(time,L("Time color","Saat rengi"),()=>c.TimeTint,v=>c.TimeTint=v,c.Tint);
        var day=Advanced(root,L("Weekday","Haftanın günü"));
        Check(day,L("Show weekday","Günü göster"),c.Day,v=>{c.Day=v;Change();});
        Combo(day,L("Typeface","Yazı tipi"),ClockStyles(),c.DayStyle,v=>{c.DayStyle=v;Change();});
        Combo(day,L("Format","Biçim"),[new("Upper",L("SATURDAY","CUMARTESİ")),new("Title",L("Saturday","Cumartesi")),new("ShortUpper",L("SAT","CMT")),new("Short",L("Sat","Cmt"))],c.DayFormat,v=>{c.DayFormat=v;Change();});
        Slider(day,L("Day size","Gün boyutu"),c.DayScale,50,160,v=>{c.DayScale=v;Change();});
        ColorControl(day,L("Day color","Gün rengi"),()=>c.DayTint,v=>c.DayTint=v,c.Tint);
        var date=Advanced(root,L("Date","Tarih"));
        Check(date,L("Show date","Tarihi göster"),c.Date,v=>{c.Date=v;Change();});
        Combo(date,L("Typeface","Yazı tipi"),ClockStyles(),c.DateStyle,v=>{c.DateStyle=v;Change();});
        Combo(date,L("Date format","Tarih biçimi"),[new("LongUpper",L("27 DECEMBER 2026","27 ARALIK 2026")),new("Long",L("27 December 2026","27 Aralık 2026")),new("Short",L("27 Dec 2026","27 Ara 2026")),new("Numeric","27.12.2026"),new("ISO","2026-12-27"),new("MonthFirst",L("December 27, 2026","Aralık 27, 2026")),new("DayMonth",L("27 December","27 Aralık"))],c.DateFormat,v=>{c.DateFormat=v;Change();});
        Slider(date,L("Date size","Tarih boyutu"),c.DateScale,50,180,v=>{c.DateScale=v;Change();});
        ColorControl(date,L("Date color","Tarih rengi"),()=>c.DateTint,v=>c.DateTint=v,c.Tint);
        var advanced=Advanced(root,L("Colors, language & readability","Renkler, dil ve okunabilirlik"));
        Combo(advanced,L("Language","Dil"),[new("en","English"),new("tr","Türkçe")],c.Language,v=>{c.Language=v;Change();});
        Check(advanced,L("Soft shadow","Yumuşak gölge"),c.Glow,v=>{c.Glow=v;Change();});
        Slider(advanced,L("Outline strength","Kontur kalınlığı"),c.OutlineStrength,0,150,v=>{c.OutlineStrength=v;Change();});
        Slider(advanced,L("Opacity","Opaklık"),c.Opacity,15,100,v=>{c.Opacity=v;Change();});
        ColorControl(advanced,L("Default text color","Genel yazı rengi"),()=>c.Tint,v=>c.Tint=Store.ValidColor(v)?v:"#F5F3FF","#F5F3FF");
        ColorControl(advanced,L("Accent color","Vurgu rengi"),()=>c.Accent,v=>c.Accent=Store.ValidColor(v)?v:"#A79BFF","#A79BFF");
        Add(advanced,Btn(L("Import TTF / OTF font","TTF / OTF yazı tipi ekle"),ImportFont));
        Add(advanced,Btn(L("Use preset fonts","Hazır yazı tiplerini kullan"),()=>{c.FontName="";c.TimeStyle=c.DayStyle=c.DateStyle="Theme";Change();RenderPage();}));
        Add(advanced,Btn(L("Reset positions","Konumları sıfırla"),()=>{c.DayPos=[.5,.135];c.TimePos=[.5,.23];c.DatePos=[.5,.315];Change();}));
    }
    void MotionPage(StackPanel root)
    {
        if(!Selected(root,out var scene))return;var o=scene.Options;
        var p=Section(root,L("Mouse parallax","Fare paralaksı"));
        Check(p,L("Follow mouse","Fareyi takip et"),o.Mouse&&o.Parallax,v=>{o.Mouse=o.Parallax=v;Change();});
        Slider(p,L("Movement strength","Hareket yoğunluğu"),o.Intensity,0,100,v=>{o.Intensity=v;Change();});
        if(o.Fit!="Cover")Add(p,Text(L("Parallax requires Fill screen in Video settings.","Paralaks için Video bölümünde Ekranı doldur seçili olmalı."),12,Theme.Muted));
        var advanced=Advanced(root,L("Performance","Performans"));
        Slider(advanced,L("Motion FPS","Hareket FPS"),OverlayCadence.EffectiveFps(o.Fps),15,20,v=>{o.Fps=v;Change();});
        Add(advanced,Text(L("Only wallpaper position is updated. Video FPS is unchanged.","Yalnızca duvar kâğıdının konumu güncellenir. Video FPS'i değişmez."),11,Theme.Muted));
    }
    void VideoPage(StackPanel root)
    {
        if(!Selected(root,out var scene))return;var o=scene.Options;
        var p=Section(root,L("Playback","Oynatma"));
        Combo(p,L("Fit","Sığdırma"),new[]{new Choice("Cover",L("Fill screen","Ekranı doldur")),new Choice("Contain",L("Fit inside","Ekrana sığdır")),new Choice("Stretch",L("Stretch","Esnet"))},o.Fit,v=>{o.Fit=v;Change();});
        Check(p,L("Hardware decoding","Donanım çözümleme"),o.HardwareDecode,v=>{o.HardwareDecode=v;Change();});
        Check(p,L("Live motion smoothing","Canlı hareket yumuşatma"),o.SmoothVideo,v=>{o.SmoothVideo=v;Change();});
        var quality=Section(root,L("Optimized copy","Optimize kopya"));
        Combo(quality,L("Resolution","Çözünürlük"),new[]{new Choice("Auto",L("Source","Kaynak")),new Choice("1080p","1920 × 1080"),new Choice("720p","1280 × 720")},o.VideoQuality,v=>{o.VideoQuality=v;Change();});
        Combo(quality,L("Target FPS","Hedef FPS"),new[]{new Choice("0",L("Source FPS","Kaynak FPS")),new Choice("30","30 FPS"),new Choice("60","60 FPS"),new Choice("120","120 FPS")},o.EnhancedFps.ToString(),v=>{o.EnhancedFps=int.Parse(v);Change();});
        Add(quality,Btn(preparing?L("Preparing video…","Video hazırlanıyor…"):L("Prepare video","Videoyu hazırla"),PrepareSelected,true),8);
        if(preparing)Add(quality,Btn(L("Cancel preparation","Hazırlamayı iptal et"),()=>optimizationJob?.Cancel()));
        Add(quality,Text(ctrl.Compatibility.OptimizedReady(scene)?L("Optimized copy ready.","Optimize kopya hazır."):L("The original plays until a copy is prepared.","Kopya hazırlanana kadar orijinal oynar."),11,Theme.Muted));
        var audio=Section(root,L("Audio & title","Ses ve başlık"));Check(audio,L("Video audio","Video sesi"),o.Audio,v=>{o.Audio=v;Change();});Slider(audio,L("Volume","Ses seviyesi"),o.Volume,0,100,v=>{o.Volume=v;Change();});Check(audio,L("Show media title","Medya adını göster"),o.NowPlaying,v=>{o.NowPlaying=v;Change();});
        var more=Advanced(root,L("About FPS options","FPS seçenekleri hakkında"));Add(more,Text(L("Live smoothing blends frames. Preparing a high-FPS copy uses optical flow to create intermediate frames and can take several minutes. 120 FPS requires a high-refresh monitor.","Canlı yumuşatma kareleri harmanlar. Yüksek FPS kopyası optik akışla ara kare üretir ve uzun sürebilir. 120 FPS için yüksek yenilemeli ekran gerekir."),12,Theme.Muted));
    }
    void SystemPage(StackPanel root)
    {
        var p=Section(root,L("Clean desktop","Temiz masaüstü"));Add(p,Text(L("Hide selected shell items without closing windows or deleting files.","Dosyaları silmeden ve pencere kapatmadan kabuk öğelerini gizle."),12,Theme.Muted));
        Check(p,L("Hide desktop icons","Masaüstü simgelerini gizle"),state.HideIcons,v=>{state.HideIcons=v;ctrl.Schedule();});Check(p,L("Hide taskbars","Görev çubuklarını gizle"),state.HideTaskbar,v=>{state.HideTaskbar=v;ctrl.Schedule();});
        Add(p,Btn(L("Toggle clean mode · Ctrl+Alt+L","Temiz mod · Ctrl+Alt+L"),ctrl.CleanToggle,true));Add(p,Btn(L("Restore desktop & cursor","Masaüstü ve imleci geri yükle"),ctrl.Restore));
        Add(p,Text(L("Use Win+D separately to show the desktop.","Masaüstünü göstermek için ayrıca Win+D kullan."),11,Theme.Muted));Divider(p);
        p=Section(root,L("Cursor collection","İmleç koleksiyonu"));Add(p,Text(L("Use your own CUR or ANI. Only the temporary system arrow changes.","Kendi CUR veya ANI dosyanı kullan. Yalnızca geçici sistem oku değişir."),12,Theme.Muted));
        Add(p,Btn(L("+  Add cursor","+  İmleç ekle"),ImportCursor,true));
        Combo(p,L("Selected cursor","Seçili imleç"),new[]{new Choice("",L("Choose a cursor","İmleç seç"))}.Concat(state.Cursors.Select(c=>new Choice(c.Id,c.Name+" · "+Path.GetExtension(c.Filename).ToUpperInvariant()))),state.CursorId,v=>{state.CursorId=v;ctrl.Schedule();});
        Add(p,Btn(L("Apply selected cursor","Seçili imleci uygula"),ctrl.CursorApply));Add(p,Btn(L("Restore original cursor","Özgün imleci geri yükle"),ctrl.CursorRestore));
        Add(p,Text(L("An independent process restores changes on exit or main process crash.","Bağımsız süreç çıkışta veya ana süreç çöktüğünde ayarları geri yüklemeye çalışır."),11,Theme.Muted));
    }
    void SettingsPage(StackPanel root)
    {
        var p=Section(root,L("Performance","Performans"));
        perfText=Text("",13,Theme.Text);var perfCard=Card(perfText,"#272727",new Thickness(12));Add(p,perfCard,14);
        Add(p,Text(L("MPV D3D11 surface · no managed video frame copies. Preview and desktop do not decode together.","MPV D3D11 yüzeyi · yönetilen video kare kopyalaması yok. Ön izleme ve masaüstü aynı anda çözümleme yapmaz."),12,Theme.Muted),11);
        Check(p,L("Pause for fullscreen apps","Tam ekranda duraklat"),state.PauseFullscreen,v=>{state.PauseFullscreen=v;ctrl.Schedule();});
        Check(p,L("Pause when a window covers desktop","Masaüstü pencereyle kaplanınca duraklat"),state.PauseCovered,v=>{state.PauseCovered=v;ctrl.Schedule();});
        Add(p,Btn(L("Low-power preset for this scene","Bu sahne için düşük güç modu"),()=>{if(store.Current is Scene s){s.Options.Mouse=false;s.Options.Parallax=false;s.Options.Fps=15;s.Options.Clock.Seconds=false;s.Options.SmoothVideo=false;s.Options.HardwareDecode=true;s.Options.VideoQuality="1080p";s.Options.EnhancedFps=0;Change();SetStatus(L("Low-power preset applied.","Düşük güç modu uygulandı."));}}));
        Add(p,Text(L("Video Decode GPU usage is available in Windows Task Manager. Rendering tier is not proof of hardware decoding.","Video Decode GPU kullanımını Görev Yöneticisi'nden kontrol et. Çizim katmanı donanımsal çözümlemeyi kanıtlamaz."),11,Theme.Muted));Divider(p);
        p=Section(root,L("Preferences","Tercihler"));Combo(p,L("Interface language","Arayüz dili"),new[]{new Choice("en","English"),new Choice("tr","Türkçe")},state.Language,v=>{if(v!=state.Language){StopPreview(false);state.Language=v;ctrl.Save();Build();}});
        Check(p,L("Launch at Windows sign-in","Windows oturumunda başlat"),Native.StartupEnabled(),v=>{try{Native.SetStartup(v);}catch(Exception e){SetStatus(e.Message);}});
        Add(p,Btn(L("Open storage folder","Depolama klasörünü aç"),()=>Process.Start(new ProcessStartInfo(store.Root){UseShellExecute=true})));Add(p,Text(store.Root,11,Theme.Muted));Divider(p);
        p=Advanced(root,L("Diagnostics & shortcuts","Tanılama ve kısayollar"));Add(p,Text("Ctrl + Alt + O  ·  Studio    Ctrl + Alt + L  ·  Desktop    Ctrl + Alt + R  ·  Restore",11,Theme.Muted));Add(p,Btn(L("Check desktop host","Masaüstü katmanını kontrol et"),()=>{var h=Native.FindDesktopTarget();SetStatus(h==null?"No safe Explorer host found.":"Safe desktop layer: "+h.Description);}));
        Add(p,Text(MpvSession.Find()==null?L("MPV missing — run MPV_KUR.bat and restart.","MPV eksik — MPV_KUR.bat çalıştır ve yeniden başlat."):"MPV: "+MpvSession.Find(),11,Theme.Muted));
        Add(p,Text("Lumina 0.3.2\n.NET 10 / WPF · Windows x64",11,Theme.Muted));
    }
    void SelectScene(Scene? s,bool rerender)
    {
        StopPreview(false);if(s!=null){state.Selected=s.Id;ctrl.Schedule();}
        preview.SetScene(s,s==null?null:ctrl.Compatibility.MpvPath(s),false);
        posterJob?.Cancel();posterJob?.Dispose();posterJob=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        if(s!=null&&Store.VideoExt.Contains(s.Extension))LoadPoster(s,posterJob.Token);
        sceneName.Text=s?.Name??L("No wallpaper selected","Duvar kâğıdı seçilmedi");sceneName.ToolTip=s?.Name;
        sceneDetails.Text=s==null?L("Add your own media to begin.","Başlamak için kendi medyanı ekle."):s.Extension.TrimStart('.').ToUpperInvariant()+"  ·  "+s.Options.Clock.Theme;
        mediaStatus.Text=L("Preview idle","Ön izleme boşta");UpdateBusy();previewBtn.Content=L("Play preview","Ön izlemeyi oynat");
        if(rerender)RenderPage();
    }
    void Change(){if(store.Current is Scene current)preview.SetPlaybackPath(ctrl.Compatibility.MpvPath(current));preview.Refresh();ctrl.Update(store.Current);if(store.Current is Scene s)sceneDetails.Text=s.Extension.TrimStart('.').ToUpperInvariant()+"  ·  "+s.Options.Clock.Theme;}
    void Apply()
    {
        if(preparing||store.Current is not Scene scene)return;
        StopPreview(false);var mon=(monitor.SelectedItem as Choice)?.Value??"*";
        if(mon=="*")ctrl.ApplyAll(scene);else ctrl.Apply(scene,mon);
    }
    void UpdateBusy()
    {
        if(applyBtn==null||previewBtn==null)return;var s=store.Current;
        applyBtn.IsEnabled=!preparing&&s!=null;previewBtn.IsEnabled=!preparing&&s!=null&&!Store.ImageExt.Contains(s.Extension);
    }
    async void LoadPoster(Scene scene,CancellationToken token)
    {
        try
        {
            var poster=await ctrl.Compatibility.MakePosterAsync(scene,token);
            if(poster!=null&&!token.IsCancellationRequested)
                await Dispatcher.InvokeAsync(()=>{if(!exiting&&store.Current?.Id==scene.Id){preview.SetPoster(poster);if(!previewPlaying)mediaStatus.Text=L("Still preview • play for motion","Sabit ön izleme • hareket için oynat");}});
        }catch(OperationCanceledException){}catch{}
    }
    async void PrepareSelected()
    {
        if(preparing||store.Current is not Scene scene||!Store.VideoExt.Contains(scene.Extension)){SetStatus(L("Choose a video first.","Önce bir video seç."));return;}
        if(scene.Options.VideoQuality=="Auto"&&scene.Options.EnhancedFps==0){SetStatus(L("Select a resolution or target FPS first.","Önce çözünürlük veya hedef FPS seç."));return;}
        if(MessageBox.Show(this,L("Prepare an optimized local copy? Original retained. Optical flow can take several minutes or longer. You can cancel in Video.","Optimize yerel kopya hazırlansın mı? Orijinal korunur. Optik akış birkaç dakika veya daha uzun sürebilir. Video bölümünden iptal edebilirsin."),"LUMINA",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
        var chosenQuality=scene.Options.VideoQuality;var chosenFps=scene.Options.EnhancedFps;StopPreview(false);preparing=true;UpdateBusy();RenderPage();optimizationJob=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);ctrl.SetPreviewExclusive(true);
        try{
            await ctrl.Compatibility.OptimizeAsync(scene,msg=>Dispatcher.BeginInvoke(new Action(()=>{if(!exiting)ctrl.Report(msg);})),optimizationJob.Token);
            if(!exiting&&store.Current?.Id==scene.Id){preview.SetPlaybackPath(ctrl.Compatibility.MpvPath(scene));ctrl.Update(scene);SetStatus(scene.Options.VideoQuality==chosenQuality&&scene.Options.EnhancedFps==chosenFps?L("Optimized copy ready. Click Play preview or Apply.","Optimize kopya hazır. Ön izlemeyi oynat veya Uygula."):L("Copy prepared for the previous resolution/FPS selection.","Kopya önceki çözünürlük/FPS seçimi için hazır."));RenderPage();}
        }catch(OperationCanceledException){SetStatus(L("Video preparation cancelled.","Video hazırlama iptal edildi."));}catch(Exception e){ctrl.Report(e.Message);}
        finally{preparing=false;optimizationJob?.Dispose();optimizationJob=null;if(!exiting){ctrl.SetPreviewExclusive(false);UpdateBusy();if(page==3)RenderPage();}}
    }
    void Stop(){var mon=(monitor.SelectedItem as Choice)?.Value??"*";if(mon=="*")ctrl.StopAll();else ctrl.Stop(mon);SetStatus(L("Wallpaper stopped.","Duvar kâğıdı durduruldu."));}
    void TogglePreview()
    {
        if(previewPlaying){StopPreview(true);return;}
        if(preparing||store.Current is not Scene scene)return;
        if(exiting||store.Current?.Id!=scene.Id)return;
        preview.SetPlaybackPath(ctrl.Compatibility.MpvPath(scene));
        ctrl.SetPreviewExclusive(true);preview.Start();previewPlaying=preview.MediaRunning;
        if(!previewPlaying)ctrl.SetPreviewExclusive(false);previewBtn.Content=previewPlaying?L("Stop preview","Ön izlemeyi durdur"):L("Play preview","Ön izlemeyi oynat");
    }
    void StopPreview(bool report)
    {
        preview.StopPreview();previewPlaying=false;ctrl.SetPreviewExclusive(false);
        if(previewBtn!=null)previewBtn.Content=L("Play preview","Ön izlemeyi oynat");
        if(mediaStatus!=null)mediaStatus.Text=L("Still preview","Sabit ön izleme");
        if(report)SetStatus(L("Preview stopped. Desktop resumes.","Ön izleme durdu. Masaüstü devam ediyor."));
    }
    void ImportMedia()
    {
        var f=new OpenFileDialog{Multiselect=true,Filter="Wallpapers|"+string.Join(";",Store.VideoExt.Concat(Store.ImageExt).Append(".gif").Select(e=>"*"+e))};
        if(f.ShowDialog(this)!=true)return;
        foreach(var path in f.FileNames){try{var s=store.AddMedia(path);s.Options.Clock.Language=state.Language;}catch(Exception e){SetStatus(e.Message);}}
        ctrl.Save();SelectScene(store.Current,true);SetStatus(L("Media imported locally.","Medya yerel olarak eklendi."));
    }
    void Rename()
    {
        if(store.Current is not Scene s)return;var dialog=new Window{Title=L("Rename","Yeniden adlandır"),Width=400,Height=165,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Theme.Panel,Foreground=Theme.Text};
        var panel=Col();panel.Margin=new Thickness(16);var box=new TextBox{Text=s.Name,Padding=new Thickness(7),MaxLength=100};Add(panel,box);Add(panel,Btn(L("Save","Kaydet"),()=>{if(!string.IsNullOrWhiteSpace(box.Text)){s.Name=box.Text.Trim();ctrl.Save();dialog.DialogResult=true;}} ,true));dialog.Content=panel;
        if(dialog.ShowDialog()==true)SelectScene(s,true);
    }
    void Remove()
    {
        if(store.Current is not Scene s)return;
        if(MessageBox.Show(this,L("Remove this entry? Original and imported files are retained.","Bu kaydı kaldır? Orijinal ve içe aktarılan dosyalar korunur."),"LUMINA",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        foreach(var v in ctrl.Wallpapers.Where(x=>x.Value.Scene.Id==s.Id).Select(x=>x.Key).ToArray())ctrl.Stop(v);
        store.Remove(s);SelectScene(store.Current,true);
    }
    void ImportPack(){var f=new OpenFileDialog{Filter="LUMINA pack|*.lumina"};if(f.ShowDialog(this)==true){var s=store.Import(f.FileName);SelectScene(s,true);SetStatus(L("Pack imported.","Paket eklendi."));}}
    void ExportPack(){if(store.Current is not Scene s)return;var f=new SaveFileDialog{Filter="LUMINA pack|*.lumina",DefaultExt=".lumina",FileName=string.Concat(s.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c))};if(f.ShowDialog(this)==true){store.Export(s,f.FileName);SetStatus(L("Pack exported.","Paket dışa aktarıldı."));}}
    void ImportCursor(){var f=new OpenFileDialog{Filter="Windows cursors|*.cur;*.ani"};if(f.ShowDialog(this)==true){store.AddCursor(f.FileName);RenderPage();SetStatus(L("Cursor added; apply to activate.","İmleç eklendi; Uygula ile etkinleştir."));}}
    void ImportFont(){if(store.Current is not Scene s)return;var f=new OpenFileDialog{Filter="Fonts|*.ttf;*.otf"};if(f.ShowDialog(this)==true){var dst=store.AddFont(f.FileName);var glyph=new GlyphTypeface(new Uri(dst));s.Options.Clock.FontName=glyph.FamilyNames.Values.FirstOrDefault()??"";Change();SetStatus("Font imported.");}}
    void ChooseColor(bool accent){if(store.Current is not Scene s)return;using var dlg=new Forms.ColorDialog();var c=Paint.Color(accent?s.Options.Clock.Accent:s.Options.Clock.Tint);dlg.Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B);if(dlg.ShowDialog()==Forms.DialogResult.OK){var hex=$"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";if(accent)s.Options.Clock.Accent=hex;else s.Options.Clock.Tint=hex;Change();RenderPage();}}
    void SetStatus(string s){if(string.IsNullOrWhiteSpace(s))return;lastStatus=s;if(status!=null){status.Text=s;status.ToolTip=s;}}
    void RefreshStatus()
    {
        if(building||active==null)return;var paused=ctrl.Wallpapers.Values.Count(w=>w.Paused);active.Text=$"{ctrl.Wallpapers.Values.Count(w=>w.Ready&&!w.Paused)} "+L("ready","hazır")+"  ·  "+paused+" "+L("paused","duraklatıldı")+"  ·  MPV D3D11";
        cleanBtn.Content=ctrl.CleanOn?L("Restore desktop","Masaüstünü geri yükle"):L("Clean desktop","Temiz masaüstü");
        if(page==5&&perfText!=null)
        {
            var now=Stopwatch.GetTimestamp();var cpu=process.TotalProcessorTime;double pct=lastPerf==0?0:Math.Max(0,(cpu-lastCpu).TotalSeconds/Math.Max(.01,Stopwatch.GetElapsedTime(lastPerf,now).TotalSeconds)/Environment.ProcessorCount*100);
            lastPerf=now;lastCpu=cpu;process.Refresh();perfText.Text=$"WPF render tier  {RenderCapability.Tier>>16}/2\n"+L("Studio CPU (MPV separate)","Stüdyo CPU (MPV ayrı)")+$"  {pct:0.0}%\nStudio RAM  {process.WorkingSet64/1048576.0:0} MB\n"+L("Active displays","Etkin ekranlar")+$"  {ctrl.Wallpapers.Count-paused} / {ctrl.Wallpapers.Count}";
        }
    }
    void BuildTray()
    {
        var menu=new Forms.ContextMenuStrip();menu.Items.Add(L("Open Studio","Stüdyoyu aç"),null,(_,_)=>Dispatcher.BeginInvoke(new Action(OpenStudio)));menu.Items.Add(L("Toggle clean desktop","Temiz masaüstü"),null,(_,_)=>Dispatcher.BeginInvoke(new Action(ctrl.CleanToggle)));menu.Items.Add(L("Restore desktop & cursor","Masaüstü ve imleci geri yükle"),null,(_,_)=>Dispatcher.BeginInvoke(new Action(ctrl.Restore)));menu.Items.Add(L("Stop wallpapers","Duvar kâğıtlarını durdur"),null,(_,_)=>Dispatcher.BeginInvoke(new Action(()=>ctrl.StopAll())));menu.Items.Add(L("Exit","Çıkış"),null,(_,_)=>Dispatcher.BeginInvoke(new Action(Exit)));var old=tray.ContextMenuStrip;tray.ContextMenuStrip=menu;old?.Dispose();
    }
    IntPtr Hotkey(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
    {
        if(msg==Native.WM_HOTKEY){handled=true;switch(w.ToInt32()){case Native.HotClean:ctrl.CleanToggle();break;case Native.HotStudio:OpenStudio();break;case Native.HotRestore:ctrl.Restore();break;}}return IntPtr.Zero;
    }
    void OpenStudio(){Show();WindowState=WindowState.Normal;Activate();preview.SetPreviewVisible(page<=3);FillMonitors();}
    public void HideToTray(){StopPreview(false);preview.SetPreviewVisible(false);Hide();}
    void Exit(){if(exiting)return;exiting=true;lifetime.Cancel();StopPreview(false);ctrl.Dispose();Application.Current.Shutdown();}
    public void Release(){exiting=true;lifetime.Cancel();posterJob?.Cancel();stats.Stop();foreach(var id in hotkeys)Native.UnregisterHotKey(hwnd,id);tray.Visible=false;tray.Dispose();preview.Dispose();process.Dispose();}
}
