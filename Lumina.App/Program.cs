using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Lumina.Core;
namespace Lumina;
internal static class Program
{
    [STAThread] public static int Main(string[] args)
    {
        if(args.Length>0&&args[0]=="--guard")return Guard.Worker(args);
        if(args.Contains("--restore")){Native.EmergencyRestore();return 0;}
        using var mutex=new Mutex(true,"Local\\LuminaEngine.Native",out bool first);
        if(!first){if(!args.Contains("--tray"))MessageBox.Show("LUMINA is already running. Ctrl+Alt+O opens Studio.","LUMINA");return 0;}
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        try
        {
            var store=new Store();using var controller=new Controller(store);var studio=new Studio(controller);
            app.MainWindow=studio;app.Exit+=(_,_)=>{studio.Release();controller.Dispose();};
            // Show once to obtain a native HWND and register hotkeys, then hide for opt-in startup.
            studio.Show();if(args.Contains("--tray"))studio.HideToTray();
            var t=new DispatcherTimer(){Interval=TimeSpan.FromMilliseconds(550)};t.Tick+=(_,_)=>{t.Stop();controller.ResumeAssignments();};t.Start();
            return app.Run();
        }
        catch(Exception e){try{MessageBox.Show(e.ToString(),"LUMINA could not start",MessageBoxButton.OK,MessageBoxImage.Error);}catch{}return 1;}
    }
}
