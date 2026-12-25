using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace LiquidWidget.Core;

/// <summary>显示器工作区（已扣掉任务栏），坐标为虚拟桌面坐标。</summary>
public readonly record struct MonitorArea(string Device, Rect Bounds, Rect Work, bool Primary)
{
    public bool Contains(Point point) => Work.Contains(point) || Bounds.Contains(point);

    /// <summary>离得最近的边：left / right / top / bottom / none。</summary>
    public string NearestEdge(Rect window, double threshold = 6)
    {
        if (Math.Abs(window.Left - Work.Left) <= threshold) return "left";
        if (Math.Abs(window.Right - Work.Right) <= threshold) return "right";
        if (Math.Abs(window.Top - Work.Top) <= threshold) return "top";
        if (Math.Abs(window.Bottom - Work.Bottom) <= threshold) return "bottom";
        return "";
    }
}

/// <summary>窗口与系统层面需要的一点 P/Invoke。</summary>
public static class Native
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExAppWindow = 0x00040000;
    private const int WsExTransparent = 0x00000020;
    private const int WsExNoActivate = 0x08000000;

    /// <summary>从 Alt+Tab 与任务栏里拿掉，但保留正常的鼠标/键盘交互。</summary>
    public static void MakeToolWindow(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        try
        {
            long style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
            style |= WsExToolWindow;
            style &= ~WsExAppWindow;
            SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style));
        }
        catch
        {
            // 旧系统或句柄已失效时忽略。
        }
    }

    /// <summary>点击穿透：鼠标事件直接落到底下的窗口，卡片变成纯展示。</summary>
    public static void SetClickThrough(Window window, bool enabled)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        try
        {
            long style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
            if (enabled) style |= WsExTransparent | WsExNoActivate;
            else style &= ~(WsExTransparent | WsExNoActivate);
            SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style));
        }
        catch
        {
            // 句柄失效时忽略。
        }
    }

    /// <summary>只显示、永不抢焦点（用于子菜单，避免把父菜单挤到后台）。</summary>
    public static void MakeNoActivate(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        try
        {
            long style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
            style |= WsExNoActivate;
            SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style));
        }
        catch
        {
            // 句柄失效时忽略。
        }
    }

    /// <summary>枚举所有显示器的工作区，主屏排在最前。</summary>
    public static List<MonitorArea> Monitors()
    {
        var result = new List<MonitorArea>();
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr hdc, ref Rect32 rect, IntPtr data) =>
            {
                var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    bool primary = (info.dwFlags & 1) != 0;
                    result.Add(new MonitorArea(
                        info.szDevice ?? "",
                        ToRect(info.rcMonitor),
                        ToRect(info.rcWork),
                        primary));
                }
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // 枚举失败时退回 WPF 的主屏工作区。
        }

        if (result.Count == 0)
        {
            var work = SystemParameters.WorkArea;
            result.Add(new MonitorArea("", new Rect(0, 0, work.Width, work.Height), work, true));
        }
        result.Sort((a, b) => a.Primary == b.Primary ? string.CompareOrdinal(a.Device, b.Device) : a.Primary ? -1 : 1);
        return result;
    }

    public static MonitorArea MonitorOf(Point point)
    {
        var monitors = Monitors();
        foreach (var monitor in monitors)
            if (monitor.Bounds.Contains(point)) return monitor;
        return monitors[0];
    }

    public static MonitorArea PrimaryMonitor()
    {
        var monitors = Monitors();
        foreach (var monitor in monitors)
            if (monitor.Primary) return monitor;
        return monitors[0];
    }

    private static Rect ToRect(Rect32 r) => new(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top));

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "Liquid Widget";

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(RunValueName) is string value && value.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null) return false;
            if (enabled)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return false;
                key.SetValue(RunValueName, $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>当前前台窗口是否铺满整个显示器（用于全屏自动隐藏）。</summary>
    public static bool IsFullscreenForeground(int ownProcessId)
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero) return false;
            GetWindowThreadProcessId(foreground, out int pid);
            if (pid == ownProcessId) return false;

            var className = new System.Text.StringBuilder(64);
            GetClassName(foreground, className, className.Capacity);
            var name = className.ToString();
            if (name is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;

            if (!GetWindowRect(foreground, out var rect)) return false;
            var monitor = MonitorFromWindow(foreground, 2); // MONITOR_DEFAULTTONEAREST
            var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return false;

            var bounds = info.rcMonitor;
            return Math.Abs(rect.Left - bounds.Left) <= 2 &&
                   Math.Abs(rect.Top - bounds.Top) <= 2 &&
                   Math.Abs(rect.Right - bounds.Right) <= 2 &&
                   Math.Abs(rect.Bottom - bounds.Bottom) <= 2;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>当前会话是否已锁定（锁屏时暂停抓屏，省电也避免抓到黑屏）。</summary>
    public static bool IsSessionLocked()
    {
        try
        {
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 24 /* WTSConnectState */, out var buffer, out int size))
                return false;
            if (buffer == IntPtr.Zero || size < 4) return false;
            int state = Marshal.ReadInt32(buffer);
            WTSFreeMemory(buffer);
            return state == 4; // WTSDisconnected 视为不可见
        }
        catch
        {
            return false;
        }
    }

    /// <summary>光标位置（物理像素，虚拟桌面坐标）。</summary>
    public static Point CursorPosition()
    {
        try
        {
            return GetCursorPos(out var point) ? new Point(point.X, point.Y) : new Point(0, 0);
        }
        catch
        {
            return new Point(0, 0);
        }
    }

    /// <summary>某个物理像素点所在显示器的缩放（1.0 = 100%）。取不到时按 1.0。</summary>
    public static double DpiScaleAt(Point devicePoint)
    {
        try
        {
            var monitor = MonitorFromPoint(new Point32 { X = (int)Math.Round(devicePoint.X), Y = (int)Math.Round(devicePoint.Y) }, 2);
            if (monitor == IntPtr.Zero) return 1;
            if (GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out uint dpiX, out _) != 0) return 1;
            return dpiX <= 0 ? 1 : dpiX / 96.0;
        }
        catch
        {
            return 1;
        }
    }

    /// <summary>顶层窗口的 z 序：索引越小越靠上。用来判断"谁在谁下面"。</summary>
    public static Dictionary<IntPtr, int> WindowZOrder()
    {
        var map = new Dictionary<IntPtr, int>(256);
        try
        {
            IntPtr handle = GetTopWindow(IntPtr.Zero);
            int index = 0;
            while (handle != IntPtr.Zero && index < 4000)
            {
                map[handle] = index++;
                handle = GetWindow(handle, 2 /* GW_HWNDNEXT */);
            }
        }
        catch
        {
            // 枚举失败时返回空表，调用方按"不同时打补丁"处理。
        }
        return map;
    }

    /// <summary>当前虚拟桌面是否能看见这个窗口（Win10 虚拟桌面）。</summary>
    public static bool IsOnCurrentVirtualDesktop(IntPtr hwnd)
    {
        try
        {
            var manager = (IVirtualDesktopManager)new VirtualDesktopManagerComObject();
            return manager.IsWindowOnCurrentVirtualDesktop(hwnd, out bool visible) == 0 && visible;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>屏幕坐标点（物理像素）上的顶层窗口根句柄；没有窗口时返回 IntPtr.Zero。</summary>
    public static IntPtr RootWindowAt(int x, int y)
    {
        try
        {
            var child = WindowFromPoint(new Point32 { X = x, Y = y });
            if (child == IntPtr.Zero) return IntPtr.Zero;
            return GetAncestor(child, 2 /* GA_ROOT */);
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    /// <summary>前台窗口的进程名（不带 .exe），拿不到时返回空串。</summary>
    public static string ForegroundProcessName()
    {
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero) return "";
            GetWindowThreadProcessId(foreground, out int pid);
            if (pid <= 0) return "";
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch
        {
            return "";
        }
    }

    public static bool IsRemoteSession => GetSystemMetrics(0x1000 /* SM_REMOTESESSION */) != 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Rect32 rcMonitor;
        public Rect32 rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref Rect32 rect, IntPtr data);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect32 rect);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytesReturned);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point32 point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [ComImport, Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A")]
    private class VirtualDesktopManagerComObject { }

    [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVirtualDesktopManager
    {
        [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr topLevelWindow, out bool onCurrentDesktop);
        [PreserveSig] int GetWindowDesktopId(IntPtr topLevelWindow, out Guid desktopId);
        [PreserveSig] int MoveWindowToDesktop(IntPtr topLevelWindow, ref Guid desktopId);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point32 point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetTopWindow(IntPtr parent);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point32 point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
