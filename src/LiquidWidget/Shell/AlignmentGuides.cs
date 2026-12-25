using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 拖动卡片时的对齐参考线：一条全高的竖线 / 全宽的横线，只画不接收鼠标。
/// 一个复用的透明置顶窗口，坐标用设备像素换算。
/// </summary>
public static class AlignmentGuides
{
    private static Window? _window;
    private static Rectangle? _vertical;
    private static Rectangle? _horizontal;

    private static void Ensure()
    {
        if (_window is not null) return;
        _window = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual,
            IsHitTestVisible = false,
            Title = "Liquid Widget 对齐线",
        };
        _vertical = new Rectangle
        {
            Width = 1,
            Fill = new SolidColorBrush(Color.FromArgb(0xAA, 0xAE, 0xD7, 0xFF)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        _horizontal = new Rectangle
        {
            Height = 1,
            Fill = new SolidColorBrush(Color.FromArgb(0xAA, 0xAE, 0xD7, 0xFF)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        var canvas = new Canvas();
        canvas.Children.Add(_vertical);
        canvas.Children.Add(_horizontal);
        _window.Content = canvas;
        _window.SourceInitialized += (_, _) =>
        {
            Native.MakeToolWindow(_window);
            Native.SetClickThrough(_window, true);
        };
        _window.Show();
        _window.Hide();
    }

    /// <summary>x / y 是窗口坐标（DIP）下的参考线位置；null 表示这个方向没有吸附。</summary>
    public static void Show(double? guideX, double? guideY)
    {
        Ensure();
        if (_window is null || _vertical is null || _horizontal is null) return;

        var anchorDevice = Native.CursorPosition();
        var monitor = Native.MonitorOf(anchorDevice);
        double scale = Native.DpiScaleAt(anchorDevice);
        if (scale <= 0) scale = 1;

        double left = monitor.Work.Left / scale;
        double top = monitor.Work.Top / scale;
        double width = monitor.Work.Width / scale;
        double height = monitor.Work.Height / scale;

        _window.Left = left;
        _window.Top = top;
        _window.Width = width;
        _window.Height = height;

        if (guideX is { } gx)
        {
            _vertical.Visibility = Visibility.Visible;
            _vertical.Height = height;
            Canvas.SetLeft(_vertical, Math.Clamp(gx - left, 0, width - 1));
            Canvas.SetTop(_vertical, 0);
        }
        else
        {
            _vertical.Visibility = Visibility.Collapsed;
        }

        if (guideY is { } gy)
        {
            _horizontal.Visibility = Visibility.Visible;
            _horizontal.Width = width;
            Canvas.SetLeft(_horizontal, 0);
            Canvas.SetTop(_horizontal, Math.Clamp(gy - top, 0, height - 1));
        }
        else
        {
            _horizontal.Visibility = Visibility.Collapsed;
        }

        if (!_window.IsVisible) _window.Show();
    }

    public static void Hide()
    {
        if (_window is { IsVisible: true }) _window.Hide();
    }
}