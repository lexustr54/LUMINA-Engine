using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Lumina.Core;
namespace Lumina;
internal sealed class Guard
{
    readonly string root,mode;Process? process;string? token;
    public bool Active=>process!=null&&!process.HasExited;
    public Guard(string root,string mode){this.root=root;this.mode=mode;}
    public void Start(params string[] payload)
    {
        if(!Stop())throw new InvalidOperationException("Previous restore helper is still running.");
        token=Path.Combine(root,"guard-native-"+mode+"-"+Guid.NewGuid().ToString("N"));
        var p=new ProcessStartInfo(Environment.ProcessPath??throw new InvalidOperationException("App path unknown")){UseShellExecute=false,CreateNoWindow=true};
        p.ArgumentList.Add("--guard");p.ArgumentList.Add(Environment.ProcessId.ToString());p.ArgumentList.Add(mode);p.ArgumentList.Add(token);
        foreach(var a in payload)p.ArgumentList.Add(a);
        process=Process.Start(p)??throw new InvalidOperationException("Restore helper could not start.");
    }
    public string Status()
    {
        if(process==null||token==null)return "idle";
        try{if(File.Exists(token+".ready"))return File.ReadAllText(token+".ready");}catch(IOException){}
        return process.HasExited?"Restore helper exited.":"pending";
    }
    public bool Stop()
    {
        if(process==null||token==null)return true;
        try
        {
            if(!process.HasExited){File.WriteAllText(token+".stop","stop");if(!process.WaitForExit(1800))return false;}
            File.Delete(token+".stop");File.Delete(token+".ready");process.Dispose();process=null;token=null;return true;
        }
        catch{return false;}
    }
    public static int Worker(string[] args)
    {
        if(args.Length<4||!int.TryParse(args[1],out var pid)||!Path.IsPathFullyQualified(args[3]))return 2;
        var mode=args[2];var token=args[3];var hidden=new List<(IntPtr H,(string Class,uint Pid) Id)>();
        IntPtr backup=IntPtr.Zero;bool cursorChanged=false;
        try
        {
            using var parent=Process.GetProcessById(pid);
            if(parent.HasExited||File.Exists(token+".stop"))return 3;
            if(mode=="clean"&&args.Length==6)
            {
                var targets=(args[4]=="1"?Native.DesktopIcons():new List<IntPtr>()).Concat(args[5]=="1"?Native.Taskbars():new List<IntPtr>());
                foreach(var h in targets.Distinct())if(Native.IsWindowVisible(h)){hidden.Add((h,Native.Identity(h)));Native.ShowWindow(h,0);}
                File.WriteAllText(token+".ready",hidden.Count>0?"ok":"No visible shell items were found.");
            }
            else if(mode=="cursor"&&args.Length==5)
            {
                Store.ValidateCursor(args[4]);var old=Native.LoadCursor(IntPtr.Zero,new IntPtr(32512));if(old!=IntPtr.Zero)backup=Native.CopyIcon(old);
                var cursor=Native.LoadCursorFromFile(args[4]);
                if(cursor==IntPtr.Zero||backup==IntPtr.Zero){if(cursor!=IntPtr.Zero)Native.DestroyCursor(cursor);throw new InvalidOperationException("Windows could not load or back up the cursor.");}
                cursorChanged=Native.SetSystemCursor(cursor,32512);if(!cursorChanged){Native.DestroyCursor(cursor);throw new InvalidOperationException("Windows rejected the cursor.");}
                File.WriteAllText(token+".ready","ok");
            }
            else return 4;
            while(!parent.WaitForExit(200)&&!File.Exists(token+".stop")){}
            return 0;
        }
        catch(Exception e){try{File.WriteAllText(token+".ready",e.Message);}catch{}return 5;}
        finally
        {
            foreach(var v in hidden)if(Native.IsWindow(v.H)&&Native.Identity(v.H)==v.Id)Native.ShowWindow(v.H,5);
            if(cursorChanged)
            {
                if(backup==IntPtr.Zero||!Native.SetSystemCursor(backup,32512))Native.ReloadCursor();
                else backup=IntPtr.Zero;
            }
            if(backup!=IntPtr.Zero)Native.DestroyCursor(backup);
        }
    }
}
