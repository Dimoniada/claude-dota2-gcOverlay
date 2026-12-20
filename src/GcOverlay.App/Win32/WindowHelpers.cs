using System.Diagnostics;
using GcOverlay.Presentation.Input;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.App.Win32;

/// <summary>GetAsyncKeyState: reads whether a key is down anywhere, without taking it away from Dota or Steam.</summary>
internal sealed class AsyncKeyStateReader : IKeyStateReader
{
    public bool IsDown(int virtualKey) => (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
}

/// <summary>Click-through and no-activate window styles.</summary>
internal static class WindowStyles
{
    /// <summary>A tool window (no taskbar button, no Alt+Tab entry) that never takes focus.</summary>
    public static void MakeOverlay(IntPtr hwnd) =>
        Update(hwnd, style => style | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow | NativeMethods.WsExLayered);

    /// <summary>A window that takes clicks but never focus (the details list): Dota stays the active window.</summary>
    public static void MakeNoActivate(IntPtr hwnd) =>
        Update(hwnd, style => style | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow);

    /// <summary>While click-through, mouse clicks go to the window below (the game).</summary>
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

/// <summary>Where Dota is: whether it is the window in front, and which monitor it is on.</summary>
internal static class DotaWindow
{
    private const string ProcessName = "dota2";
    private static uint _lastPid;
    private static bool _lastPidIsDota;

    /// <summary>True when the foreground window is one of gcOverlay's own (the Options window).</summary>
    public static bool OwnWindowIsForeground()
    {
        NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    /// <summary>True when the foreground window belongs to dota2.exe (cheap enough for 30 calls a second).</summary>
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

    /// <summary>The work area (physical pixels) of the monitor nearest to a screen point.</summary>
    public static ScreenRect WorkAreaNear(int x, int y)
    {
        var monitor = NativeMethods.MonitorFromPoint(new NativeMethods.Point { X = x, Y = y }, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        NativeMethods.GetMonitorInfo(monitor, ref info);
        var w = info.Work;
        return new ScreenRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top);
    }

    /// <summary>The work area of Dota's monitor in physical pixels, or of the primary monitor when Dota isn't running.</summary>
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
        var w = info.Work;
        return (new ScreenRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top), scale);
    }
}
