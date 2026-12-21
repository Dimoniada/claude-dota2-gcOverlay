using System.Diagnostics;
using GcOverlay.Presentation.Input;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.App.Win32;

internal sealed class AsyncKeyStateReader : IKeyStateReader
{
    public bool IsDown(int virtualKey) => (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
}

internal static class WindowStyles
{
    public static void MakeOverlay(IntPtr hwnd) =>
        Update(hwnd, style => style | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow | NativeMethods.WsExLayered);

    public static void MakeNoActivate(IntPtr hwnd) =>
        Update(hwnd, style => style | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow);

    public static void SetClickThrough(IntPtr hwnd, bool clickThrough) =>
        Update(hwnd, style => clickThrough ? style | NativeMethods.WsExTransparent : style & ~NativeMethods.WsExTransparent);

    private static void Update(IntPtr hwnd, Func<long, long> change)
    {
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
        var next = change(style);
        if (next != style)
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new IntPtr(next));
        }
    }
}

internal static class DotaWindow
{
    private const string ProcessName = "dota2";
    private static uint _lastPid;
    private static bool _lastPidIsDota;

    public static bool OwnWindowIsForeground()
    {
        NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    public static bool IsForeground()
    {
        NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out var pid);
        if (pid == _lastPid)
        {
            return _lastPidIsDota;
        }

        _lastPid = pid;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            _lastPidIsDota = string.Equals(process.ProcessName, ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            _lastPidIsDota = false;
        }

        return _lastPidIsDota;
    }

    public static ScreenRect WorkAreaNear(int x, int y)
    {
        var monitor = NativeMethods.MonitorFromPoint(new NativeMethods.Point { X = x, Y = y }, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        NativeMethods.GetMonitorInfo(monitor, ref info);
        var w = info.Work;
        return new ScreenRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top);
    }

    public static (ScreenRect WorkArea, double Scale) Monitor()
    {
        var dota = Process.GetProcessesByName(ProcessName);
        var hwnd = dota.Select(p => p.MainWindowHandle).FirstOrDefault(h => h != IntPtr.Zero);
        foreach (var p in dota)
        {
            p.Dispose();
        }

        var monitor = hwnd != IntPtr.Zero
            ? NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest)
            : NativeMethods.MonitorFromPoint(default, NativeMethods.MonitorDefaultToPrimary);
        var info = new NativeMethods.MonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        NativeMethods.GetMonitorInfo(monitor, ref info);
        var scale = NativeMethods.GetDpiForMonitor(monitor, 0, out var dpiX, out _) == 0 ? dpiX / 96.0 : 1.0;
        ScreenRect? dotaRect = null;
        if (hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(hwnd, out var d))
        {
            dotaRect = ToRect(d);
        }

        return (OverlayPlacement.UsableArea(ToRect(info.Work), ToRect(info.Monitor), dotaRect), scale);
    }

    private static ScreenRect ToRect(NativeMethods.Rect r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
}
