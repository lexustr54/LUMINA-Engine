using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Lumina;
internal sealed class NativeJob:IDisposable
{
    IntPtr handle;
    [StructLayout(LayoutKind.Sequential)] struct Basic { public long PerProcessUserTimeLimit,PerJobUserTimeLimit;public uint LimitFlags;public UIntPtr MinimumWorkingSetSize,MaximumWorkingSetSize;public uint ActiveProcessLimit;public UIntPtr Affinity;public uint PriorityClass,SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] struct IO {public ulong ReadOperationCount,WriteOperationCount,OtherOperationCount,ReadTransferCount,WriteTransferCount,OtherTransferCount;}
    [StructLayout(LayoutKind.Sequential)] struct Extended {public Basic BasicLimitInformation;public IO IoInfo;public UIntPtr ProcessMemoryLimit,JobMemoryLimit,PeakProcessMemoryUsed,PeakJobMemoryUsed;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attributes,string? name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int type,ref Extended info,uint length);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    public static NativeJob? TryCreate(Process p)
    {
        IntPtr h=IntPtr.Zero;try{h=CreateJobObject(IntPtr.Zero,null);if(h==IntPtr.Zero)return null;var info=new Extended{BasicLimitInformation=new Basic{LimitFlags=0x2000}};
        if(!SetInformationJobObject(h,9,ref info,(uint)Marshal.SizeOf<Extended>())||!AssignProcessToJobObject(h,p.Handle)){CloseHandle(h);return null;}return new NativeJob{handle=h};}
        catch{if(h!=IntPtr.Zero)CloseHandle(h);return null;}
    }
    public void Dispose(){if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}}
}
