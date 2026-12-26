using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Lumina;
internal static class Native
{
    public const int WM_HOTKEY=0x0312, WM_NCHITTEST=0x84, WM_MOUSEACTIVATE=0x21;
    public const int HotClean=0x4c01, HotStudio=0x4c02, HotRestore=0x4c03;
    public const int WS_CHILD=0x40000000, WS_VISIBLE=0x10000000, WS_CLIPSIBLINGS=0x04000000;
    public const int WS_EX_LAYERED=0x80000, WS_CLIPCHILDREN=0x02000000;
    const int WS_EX_NOPARENTNOTIFY=0x4, WS_POPUP=unchecked((int)0x80000000);
    public const int WS_EX_NOACTIVATE=0x08000000, WS_EX_TRANSPARENT=0x20, WS_EX_TOOLWINDOW=0x80;
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y;public POINT(int x,int y){X=x;Y=y;} }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; public int Width=>Right-Left;public int Height=>Bottom-Top; }
    public static RECT ToRect(System.Drawing.Rectangle r)=>new(){Left=r.Left,Top=r.Top,Right=r.Right,Bottom=r.Bottom};
    delegate bool EnumWindowProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowProc cb,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string? cls,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string? cls,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool ScreenToClient(IntPtr h,ref POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr wp,IntPtr lp,uint flags,uint timeout,out UIntPtr result);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr LoadCursor(IntPtr h,IntPtr name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr LoadCursorFromFile(string path);
    [DllImport("user32.dll")] public static extern IntPtr CopyIcon(IntPtr h);
    [DllImport("user32.dll")] public static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetSystemCursor(IntPtr h,uint id);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,IntPtr p,uint flags);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromPoint(POINT p,[MarshalAs(UnmanagedType.Interface)]out Accessibility.IAccessible obj,[MarshalAs(UnmanagedType.Struct)]out object child);
    public static string Class(IntPtr h){var s=new StringBuilder(256);GetClassName(h,s,s.Capacity);return s.ToString();}
    public static List<IntPtr> TopWindows(){List<IntPtr> a=new();EnumWindows((h,p)=>{a.Add(h);return true;},IntPtr.Zero);return a;}
    public static List<(IntPtr Top,IntPtr View)> ShellViews()=>TopWindows().Select(h=>(Top:h,View:FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null))).Where(x=>x.View!=IntPtr.Zero).ToList();
    public static List<IntPtr> DesktopIcons()=>ShellViews().Select(x=>FindWindowEx(x.View,IntPtr.Zero,"SysListView32",null)).Where(h=>h!=IntPtr.Zero).ToList();
    public static List<IntPtr> Taskbars()=>TopWindows().Where(h=>Class(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd").ToList();
    public sealed record DesktopTarget(IntPtr Parent,IntPtr Icons,IntPtr Background,bool Raised)
    {
        public bool Valid=>IsWindow(Parent)&&IsWindow(Icons)&&IsWindow(Background)&&
            (Raised?GetParent(Icons)==Parent&&GetParent(Background)==Parent:Class(Parent)=="WorkerW"&&FindWindowEx(Parent,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero);
        public string Description=>Raised?"Windows 11 raised Progman":"classic WorkerW";
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] public static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr h,IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);
    static string WinError(int code)=>$"Win32 {code}: {new System.ComponentModel.Win32Exception(code).Message}";
    static InvalidOperationException SurfaceError(string step,int code)=>new($"{step} ({WinError(code)})");
    static void SetStyle(IntPtr hwnd,int index,IntPtr value,string step)
    {
        var previous=SetWindowLongPtr(hwnd,index,value);int error=Marshal.GetLastWin32Error();
        if(previous==IntPtr.Zero&&error!=0)throw SurfaceError(step,error);
        if(GetWindowLongPtr(hwnd,index)!=value)throw new InvalidOperationException(step+": Windows did not retain requested window style.");
    }
    public static string TargetDiagnostic(DesktopTarget target)
    {
        GetWindowThreadProcessId(target.Parent,out var pid);
        return $"{target.Description}; host=0x{target.Parent.ToInt64():X}, icons=0x{target.Icons.ToInt64():X}, background=0x{target.Background.ToInt64():X}, host PID={pid}, ex=0x{GetWindowLongPtr(target.Parent,-20).ToInt64():X}";
    }
    static bool SafeHost(IntPtr h)=>h!=IntPtr.Zero&&Class(h)=="WorkerW"&&IsWindowVisible(h)&&FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero;
    static DesktopTarget? Probe(IntPtr prog)
    {
        var view=FindWindowEx(prog,IntPtr.Zero,"SHELLDLL_DefView",null);
        if(view!=IntPtr.Zero)
        {
            var bg=FindWindowEx(prog,view,"WorkerW",null);
            if(SafeHost(bg))return new(prog,view,bg,true);
        }
        if((GetWindowLongPtr(prog,-20).ToInt64()&0x00200000)!=0)return null; // raised desktop: do not mistake a legacy WorkerW for the wallpaper.
        foreach(var row in ShellViews())
        {
            var h=FindWindowEx(IntPtr.Zero,row.Top,"WorkerW",null);
            if(SafeHost(h))return new(h,row.View,h,false);
        }
        return null;
    }
    public static DesktopTarget? FindDesktopTarget()
    {
        var prog=FindWindow("Progman",null);if(prog==IntPtr.Zero)return null;
        var existing=Probe(prog);if(existing!=null)return existing;
        SendMessageTimeout(prog,0x052c,new IntPtr(0xd),new IntPtr(1),2,700,out _);
        SendMessageTimeout(prog,0x052c,IntPtr.Zero,IntPtr.Zero,2,700,out _);
        existing=Probe(prog);if(existing!=null)return existing;
        SendMessageTimeout(prog,0x052c,new IntPtr(0xd),IntPtr.Zero,2,700,out _);
        SendMessageTimeout(prog,0x052c,new IntPtr(0xd),new IntPtr(1),2,700,out _);
        return Probe(prog);
    }
    public static IntPtr FindHost()=>FindDesktopTarget()?.Parent??IntPtr.Zero;
    public static IntPtr CreateSurface(IntPtr parent,int w,int h,bool desktop=false,bool raised=false)
    {
        const int childStyle=WS_CHILD|WS_CLIPSIBLINGS|WS_CLIPCHILDREN;
        if(!desktop)
        {
            var preview=CreateWindowEx(0,"STATIC","LUMINA preview surface",childStyle|WS_VISIBLE,0,0,w,h,parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(preview==IntPtr.Zero)throw SurfaceError("CreateWindowEx preview",Marshal.GetLastWin32Error());
            return preview;
        }
        if(!IsWindow(parent))throw new InvalidOperationException("Explorer host vanished before native window creation.");
        // Create in Explorer's DPI context to avoid a cross-process mixed-DPI reset.
        var context=GetWindowDpiAwarenessContext(parent);var oldContext=context!=IntPtr.Zero?SetThreadDpiAwarenessContext(context):IntPtr.Zero;
        IntPtr hwnd=IntPtr.Zero;
        try
        {
            // Keep the surface hidden until its parent and Z-order are proven safe.
            int ex=WS_EX_NOPARENTNOTIFY|WS_EX_TRANSPARENT;
            hwnd=CreateWindowEx(ex,"STATIC","LUMINA desktop surface",childStyle,0,0,w,h,parent,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(hwnd==IntPtr.Zero)
            {
                int directError=Marshal.GetLastWin32Error();
                // Some Explorer builds reject cross-process CreateWindowEx. Create our
                // own hidden popup first, convert only our window to WS_CHILD and parent it.
                hwnd=CreateWindowEx(ex|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,"STATIC","LUMINA hidden desktop surface",WS_POPUP|WS_CLIPCHILDREN|WS_CLIPSIBLINGS,0,0,w,h,IntPtr.Zero,IntPtr.Zero,GetModuleHandle(null),IntPtr.Zero);
                if(hwnd==IntPtr.Zero)throw new InvalidOperationException($"Direct child creation failed ({WinError(directError)}); hidden popup creation failed ({WinError(Marshal.GetLastWin32Error())}).");
                try
                {
                    SetStyle(hwnd,-16,new IntPtr(childStyle),"Convert hidden popup to child");
                    SetStyle(hwnd,-20,new IntPtr(ex),"Set hidden child extended style");
                    SetParent(hwnd,parent);int parentError=Marshal.GetLastWin32Error();
                    if(GetParent(hwnd)!=parent)throw SurfaceError("SetParent to Explorer",parentError);
                }
                catch(Exception e){throw new InvalidOperationException($"Direct child creation failed ({WinError(directError)}); fallback: {e.Message}",e);}
            }
            if(GetParent(hwnd)!=parent)throw new InvalidOperationException("New surface has unexpected Explorer parent.");
            if(raised)
            {
                // Windows 8+ compatibility is declared in app.manifest. Apply
                // layering separately from creation so failure has a precise cause.
                var current=GetWindowLongPtr(hwnd,-20).ToInt64();
                SetStyle(hwnd,-20,new IntPtr(current|WS_EX_LAYERED),"Enable layered child HWND");
                if(!SetLayeredWindowAttributes(hwnd,0,255,2))throw SurfaceError("SetLayeredWindowAttributes",Marshal.GetLastWin32Error());
            }
            var result=hwnd;hwnd=IntPtr.Zero;return result;
        }
        finally
        {
            if(hwnd!=IntPtr.Zero)DestroyWindow(hwnd);
            if(oldContext!=IntPtr.Zero)SetThreadDpiAwarenessContext(oldContext);
        }
    }
    // Verify position beneath icons and above the static wallpaper before showing.
    public static bool PlaceSurface(IntPtr h,DesktopTarget target,System.Drawing.Rectangle rect)=>PlaceSurface(h,target,rect,out _);
    public static bool PlaceSurface(IntPtr h,DesktopTarget target,System.Drawing.Rectangle rect,out string reason)
    {
        reason="";
        if(!target.Valid||!IsWindow(h)||GetParent(h)!=target.Parent){reason="Explorer host changed or parent mismatch.";return false;}
        var pt=new POINT(rect.Left,rect.Top);
        if(!ScreenToClient(target.Parent,ref pt)){reason="ScreenToClient: "+WinError(Marshal.GetLastWin32Error());return false;}
        var anchor=target.Raised?target.Icons:new IntPtr(1);
        // Only move our own child; never modify Explorer's sibling windows.
        if(!SetWindowPos(h,anchor,pt.X,pt.Y,rect.Width,rect.Height,0x0010)){reason="SetWindowPos: "+WinError(Marshal.GetLastWin32Error());return false;}
        bool CorrectOrder()
        {
            if(!target.Raised)return true;
            bool seen=false;for(var x=GetWindow(target.Icons,2);x!=IntPtr.Zero;x=GetWindow(x,2))
            {if(x==h)seen=true;if(x==target.Background)return seen;}
            return false;
        }
        if(!CorrectOrder()){ShowWindow(h,0);reason="Z-order: surface is not between DefView and the wallpaper WorkerW.";return false;}
        if(!GetWindowRect(h,out var actual)||Math.Abs(actual.Width-rect.Width)>2||Math.Abs(actual.Height-rect.Height)>2||Math.Abs(actual.Left-rect.Left)>2||Math.Abs(actual.Top-rect.Top)>2)
        {ShowWindow(h,0);reason=$"Window rectangle mismatch: expected {rect.X},{rect.Y} {rect.Width}x{rect.Height}; actual {actual.Left},{actual.Top} {actual.Width}x{actual.Height}.";return false;}
        if(!IsWindowVisible(h))
        {
            // Reuse the exact verified Z-order while showing; never activate or
            // move the surface to the front.
            if(!SetWindowPos(h,anchor,pt.X,pt.Y,rect.Width,rect.Height,0x0010|0x0040)){reason="Show surface: "+WinError(Marshal.GetLastWin32Error());return false;}
            if(!CorrectOrder()){ShowWindow(h,0);reason="Explorer reordered surface while showing.";return false;}
        }
        return true;
    }
    public static bool ShellPoint(POINT p)
    {
        var h=WindowFromPoint(p);if(h==IntPtr.Zero)return false;
        var root=GetAncestor(h,2);return Class(root) is "Progman" or "WorkerW";
    }
    public static bool EmptyDesktop(POINT p)
    {
        if(!ShellPoint(p))return false;
        var icons=DesktopIcons();if(icons.Count>0&&icons.All(h=>!IsWindowVisible(h)))return true;
        Accessibility.IAccessible? obj=null;
        try
        {
            if(AccessibleObjectFromPoint(p,out obj,out var child)<0||obj==null||child is not int i||i!=0)return false;
            var role=obj.get_accRole(child);return role is int r && (r==0x21||r==0x0a);
        }
        catch{return false;}
        finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    }
    public static bool IsCovered(Forms.Screen screen,bool covered)
    {
        var h=GetForegroundWindow();if(h==IntPtr.Zero||IsIconic(h)||Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
        if(!GetWindowRect(h,out var r))return false;
        var target=covered?screen.WorkingArea:screen.Bounds;
        return r.Left<=target.Left+4&&r.Top<=target.Top+4&&r.Right>=target.Right-4&&r.Bottom>=target.Bottom-4;
    }
    public static (string Class,uint Pid) Identity(IntPtr h){GetWindowThreadProcessId(h,out var p);return(Class(h),p);}
    public static List<int> RegisterKeys(IntPtr h)
    {
        var list=new List<int>();foreach(var k in new[]{(HotClean,(uint)'L'),(HotStudio,(uint)'O'),(HotRestore,(uint)'R')})
            if(RegisterHotKey(h,k.Item1,0x4003,k.Item2))list.Add(k.Item1);return list;
    }
    public static void ReloadCursor()=>SystemParametersInfo(0x57,0,IntPtr.Zero,0);
    public static void EmergencyRestore(){foreach(var h in DesktopIcons().Concat(Taskbars()))if(IsWindow(h))ShowWindow(h,5);ReloadCursor();}
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";const string Value="LUMINA Engine Native";
    public static bool StartupEnabled(){try{using var k=Registry.CurrentUser.OpenSubKey(RunPath);return k?.GetValue(Value)!=null;}catch{return false;}}
    public static void SetStartup(bool enabled)
    {
        using var k=Registry.CurrentUser.CreateSubKey(RunPath);if(k==null)throw new InvalidOperationException("Windows registry unavailable.");
        if(enabled)k.SetValue(Value,"\""+Environment.ProcessPath+"\" --tray");
        else k.DeleteValue(Value,false);
    }
}
