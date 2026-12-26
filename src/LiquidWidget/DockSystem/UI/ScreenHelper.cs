using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace LiquidWidget.DockSystem.UI;

/// <summary>Dock / 菜单栏用的 DPI 与显示器尺寸适配（与原实现同算法）。</summary>
public static class ScreenHelper
{
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MDT_EFFECTIVE_DPI = 0;

    public static double GetDpiScale(System.Windows.Forms.Screen screen)
    {
        try
        {
            var b = screen.Bounds;
            var pt = new POINT { X = b.X + b.Width / 2, Y = b.Y + b.Height / 2 };
            var hmon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
            if (hmon == IntPtr.Zero) return 1.0;
            if (GetDpiForMonitor(hmon, MDT_EFFECTIVE_DPI, out var dpiX, out _) != 0) return 1.0;
            return dpiX / 96.0;
        }
        catch { return 1.0; }
    }

    public static Rect DpiBounds(System.Windows.Forms.Screen screen)
    {
        var scale = Math.Max(0.25, GetDpiScale(screen));
        var b = screen.Bounds;
        return new Rect(b.X / scale, b.Y / scale, b.Width / scale, b.Height / scale);
    }
}
