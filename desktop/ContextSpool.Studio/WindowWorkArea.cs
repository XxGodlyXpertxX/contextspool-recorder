using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ContextSpool.Studio;

/// <summary>Keep borderless maximized windows inside the current monitor's work area.</summary>
internal sealed class WindowWorkArea
{
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X,Y; }
    [StructLayout(LayoutKind.Sequential)] struct MinMax { public Point Reserved,MaxSize,MaxPosition,MinTrackSize,MaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Rect Monitor,Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct Placement {
        public int Length,Flags,Show; public Point Min,Max; public Rect Normal;
    }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr hwnd,ref Placement placement);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr hwnd,ref Placement placement);
    readonly Window window;
    HwndSource? source;
    internal WindowWorkArea(Window window) { this.window=window; }
    internal void Attach(int[]? saved)
    {
        var hwnd=new WindowInteropHelper(window).Handle;
        source=HwndSource.FromHwnd(hwnd); source?.AddHook(Hook);
        if(saved is { Length:4 } && saved[2]>saved[0] && saved[3]>saved[1] &&
            (long)saved[2]-saved[0] is >= 760 and <= 20000 && (long)saved[3]-saved[1] is >= 540 and <= 20000)
        {
            var p=new Placement { Length=Marshal.SizeOf<Placement>(),Show=1,
                Normal=new Rect { Left=saved[0],Top=saved[1],Right=saved[2],Bottom=saved[3] } };
            SetWindowPlacement(hwnd,ref p);
        }
    }
    internal int[]? Capture()
    {
        var p=new Placement { Length=Marshal.SizeOf<Placement>() };
        return GetWindowPlacement(new WindowInteropHelper(window).Handle,ref p)
            ? [p.Normal.Left,p.Normal.Top,p.Normal.Right,p.Normal.Bottom] : null;
    }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
    {
        const int GetMinMaxInfo=0x24;
        if(msg!=GetMinMaxInfo) return IntPtr.Zero;
        var monitor=MonitorFromWindow(hwnd,2);
        var info=new MonitorInfo { Size=Marshal.SizeOf<MonitorInfo>() };
        if(monitor==IntPtr.Zero || !GetMonitorInfo(monitor,ref info)) return IntPtr.Zero;
        var m=Marshal.PtrToStructure<MinMax>(l);
        m.MaxPosition=new Point { X=info.Work.Left-info.Monitor.Left,Y=info.Work.Top-info.Monitor.Top };
        m.MaxSize=new Point { X=info.Work.Right-info.Work.Left,Y=info.Work.Bottom-info.Work.Top };
        Marshal.StructureToPtr(m,l,false); handled=true; return IntPtr.Zero;
    }
}
