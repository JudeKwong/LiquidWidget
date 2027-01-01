using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LiquidWidget.DockSystem.UI;

/// <summary>
/// WPF ContextMenu 在 WS_EX_NOACTIVATE 的菜单栏 / Dock 窗口上打开时不会收到真正的焦点变化，
/// 因此点击其他程序也不会自动关闭。这里统一监听新一次鼠标按下：点在菜单弹出层内不处理，
/// 点在菜单栏本体交给 MenuBarWindow 做悬停切换 / 再次点击关闭，其余位置全部收起。
/// </summary>
internal static class MenuDismissMonitor
{
    private const int GaRoot = 2;
    private const int VkLeft = 0x01;
    private const int VkRight = 0x02;
    private const int VkMiddle = 0x04;
    private static readonly List<ContextMenu> OpenMenus = new();
    private static DispatcherTimer? _timer;
    private static bool _leftDown, _rightDown, _middleDown;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    public static void Attach(ContextMenu menu)
    {
        menu.Opened += OnOpened;
        menu.Closed += OnClosed;
    }

    private static void OnOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;
        if (!OpenMenus.Contains(menu)) OpenMenus.Add(menu);
        // 打开菜单的那一次点击可能仍处于按下状态，不能把它当作“新一轮点击”。
        _leftDown = IsDown(VkLeft);
        _rightDown = IsDown(VkRight);
        _middleDown = IsDown(VkMiddle);
        EnsureTimer();
    }

    private static void OnClosed(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu) OpenMenus.Remove(menu);
        if (OpenMenus.Count == 0) _timer?.Stop();
    }

    private static void EnsureTimer()
    {
        if (_timer is not null)
        {
            if (!_timer.IsEnabled) _timer.Start();
            return;
        }
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private static void Tick()
    {
        if (OpenMenus.Count == 0) { _timer?.Stop(); return; }

        var left = IsDown(VkLeft);
        var right = IsDown(VkRight);
        var middle = IsDown(VkMiddle);
        var newPress = (left && !_leftDown) || (right && !_rightDown) || (middle && !_middleDown);
        _leftDown = left;
        _rightDown = right;
        _middleDown = middle;
        if (!newPress) return;

        OpenMenus.RemoveAll(menu => !menu.IsOpen);
        if (OpenMenus.Count == 0) return;
        if (!GetCursorPos(out var point)) return;

        var root = GetAncestor(WindowFromPoint(point), GaRoot);
        if (ShouldDismissForRoot(root)) CloseAll();
    }

    /// <summary>按下点所属顶层窗口是否应关闭菜单（弹层 / 菜单栏本体保留，其余全部收起）。</summary>
    internal static bool ShouldDismissForRoot(IntPtr root)
    {
        if (root == IntPtr.Zero) return true;
        GetWindowThreadProcessId(root, out var pid);
        if (IsMenuBarOwner(root)) return false;
        if (pid == (uint)Environment.ProcessId && !IsRegularAppWindow(root))
        {
            // 这一层的 HWND 不属于 Application.Current.Windows：它是 WPF 的菜单弹出层（或子菜单）。
            return false;
        }
        return true;
    }

    internal static void DismissAllForTest() => CloseAll();

    private static bool IsRegularAppWindow(IntPtr hwnd)
    {
        var app = Application.Current;
        if (app is null) return false;
        foreach (Window window in app.Windows)
        {
            if (!window.IsVisible) continue;
            var handle = new WindowInteropHelper(window).Handle;
            if (handle != IntPtr.Zero && handle == hwnd) return true;
        }
        return false;
    }

    private static bool IsMenuBarOwner(IntPtr hwnd)
    {
        foreach (var menu in OpenMenus.ToArray())
        {
            if (menu.PlacementTarget is not DependencyObject target) continue;
            if (Window.GetWindow(target) is not MenuBarWindow bar) continue;
            if (new WindowInteropHelper(bar).Handle == hwnd) return true;
        }
        return false;
    }

    private static void CloseAll()
    {
        foreach (var menu in OpenMenus.ToArray())
        {
            try { menu.IsOpen = false; } catch { /* 菜单可能已被关闭 */ }
        }
    }
}
