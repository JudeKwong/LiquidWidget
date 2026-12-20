using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 玻璃通知：番茄钟结束、计时器到点、更新提示都走这里，
/// 出现在主屏右下角，4 秒后自己消失，不抢焦点。
/// </summary>
public sealed class ToastWindow : Window
{
    private readonly AppSettings _settings;
    private readonly GlassChrome _chrome;
    private readonly TextBlock _title = new();
    private readonly TextBlock _text = new();
    private readonly DispatcherTimer _timer;
    private readonly Queue<(string Title, string Text)> _queue = new();

    public ToastWindow(AppSettings settings)
    {
        _settings = settings;
        Width = 330;
        Height = 96;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;

        _chrome = new GlassChrome(this, settings, 20, new Thickness(18, 14, 18, 14));
        _chrome.Glass.IdleIntervalMs = 800;
        Content = _chrome.Root;

        _title.FontSize = 12.5;
        _title.FontWeight = FontWeights.SemiBold;
        _title.Foreground = _chrome.Ink.Primary;
        _text.FontSize = 10.5;
        _text.Foreground = _chrome.Ink.Tertiary;
        _text.TextWrapping = TextWrapping.Wrap;
        _text.Margin = new Thickness(0, 3, 0, 0);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(_title);
        stack.Children.Add(_text);
        _chrome.Content.Children.Add(stack);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Hide();
            ShowNext();
        };

        MouseLeftButtonUp += (_, _) =>
        {
            Hide();
            _timer.Stop();
            ShowNext();
        };

        Loaded += (_, _) => _chrome.Activate(_settings);
        Closed += (_, _) => _chrome.Deactivate();
    }

    public void Enqueue(string title, string text)
    {
        if (!_settings.NotifyEnabled) return;
        _queue.Enqueue((title, text));
        if (!IsVisible) ShowNext();
    }

    private void ShowNext()
    {
        if (_queue.Count == 0) return;
        var (title, text) = _queue.Dequeue();
        _title.Text = title;
        _text.Text = text;

        var area = Native.PrimaryMonitor().Work;
        Left = area.Right - Width - 22;
        Top = area.Bottom - Height - 22;
        Show();
        if (!IsLoaded) return;
        _chrome.Activate(_settings);
        _timer.Stop();
        _timer.Start();
    }
}
