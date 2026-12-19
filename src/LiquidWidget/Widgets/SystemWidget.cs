using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;

namespace LiquidWidget.Widgets;

/// <summary>系统监控卡片：CPU / 内存 / 磁盘占用 + 网络速率与一条 60 秒折线。</summary>
public sealed class SystemWidget : WidgetWindow
{
    private readonly SystemMonitor _monitor = new();
    private readonly TextBlock _uptime = new();
    private readonly MetricRow _cpu = new("处理器");
    private readonly MetricRow _memory = new("内存");
    private readonly MetricRow _disk = new("磁盘");
    private readonly TextBlock _down = new();
    private readonly TextBlock _up = new();
    private readonly Sparkline _sparkline = new();
    private readonly Queue<double> _history = new();
    private readonly DispatcherTimer _timer;
    private double _smoothedCpu;

    public SystemWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.System, settings, store, 340, 226)
    {
        var header = new Grid { Height = 16 };
        var title = Ui.Label("系统状态", 11, Palette.Tertiary);
        header.Children.Add(title);
        _uptime.FontSize = 10.5;
        _uptime.HorizontalAlignment = HorizontalAlignment.Right;
        _uptime.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(_uptime);

        var metrics = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        metrics.Children.Add(_cpu);
        metrics.Children.Add(_memory);
        metrics.Children.Add(_disk);

        var netRow = new Grid { Height = 16, Margin = new Thickness(0, 6, 0, 0) };
        _down.FontSize = 11;
        _up.FontSize = 11;
        _up.HorizontalAlignment = HorizontalAlignment.Right;
        netRow.Children.Add(_down);
        netRow.Children.Add(_up);

        _sparkline.Height = 24;
        _sparkline.Margin = new Thickness(0, 2, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(metrics, 1);
        root.Children.Add(header);
        root.Children.Add(metrics);

        var net = new StackPanel();
        net.Children.Add(netRow);
        net.Children.Add(_sparkline);
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(net, 2);
        root.Children.Add(net);

        SetContent(root);
        ApplyInk();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateSample();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { UpdateSample(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk()
    {
        _uptime.Foreground = Palette.Tertiary;
        _down.Foreground = Palette.Secondary;
        _up.Foreground = Palette.Secondary;
        _sparkline.Stroke = Palette.Accent;
        _cpu.Bind(Palette);
        _memory.Bind(Palette);
        _disk.Bind(Palette);
    }

    private void UpdateSample()
    {
        var sample = _monitor.Sample();
        _smoothedCpu = _smoothedCpu <= 0 ? sample.Cpu : _smoothedCpu * 0.6 + sample.Cpu * 0.4;

        _cpu.Set(_smoothedCpu);
        _memory.Set(sample.Memory);
        _disk.Set(sample.Disk);

        _down.Text = "↓ " + FormatRate(sample.NetDownBytesPerSecond);
        _up.Text = "↑ " + FormatRate(sample.NetUpBytesPerSecond);

        var span = TimeSpan.FromSeconds(sample.UptimeSeconds);
        _uptime.Text = span.Days > 0
            ? $"已运行 {span.Days} 天 {span.Hours:00}:{span.Minutes:00}"
            : $"已运行 {span.Hours:00}:{span.Minutes:00}";

        _history.Enqueue(sample.NetDownBytesPerSecond + sample.NetUpBytesPerSecond);
        while (_history.Count > 60) _history.Dequeue();
        _sparkline.Values = _history.ToArray();
    }

    private static string FormatRate(double bytesPerSecond)
    {
        if (bytesPerSecond < 1024) return $"{bytesPerSecond:0} B/s";
        if (bytesPerSecond < 1024 * 1024) return (bytesPerSecond / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
        return (bytesPerSecond / 1024 / 1024).ToString("0.00", CultureInfo.InvariantCulture) + " MB/s";
    }

    /// <summary>一行指标：名称 + 百分比 + 玻璃进度条。</summary>
    private sealed class MetricRow : Grid
    {
        private readonly TextBlock _name;
        private readonly TextBlock _value;
        private readonly GlassProgress _bar = new() { Height = 4, Margin = new Thickness(0, 3, 0, 0) };

        public MetricRow(string name)
        {
            Height = 34;
            _name = Ui.Label(name, 11.5, Brushes.White, FontWeights.Normal, 0.7);
            _value = Ui.Label("—", 12, Brushes.White, FontWeights.SemiBold);
            _value.HorizontalAlignment = HorizontalAlignment.Right;

            var top = new Grid { Height = 16 };
            top.Children.Add(_name);
            top.Children.Add(_value);

            RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Children.Add(top);
            Grid.SetRow(_bar, 1);
            Children.Add(_bar);
        }

        public void Bind(InkPalette ink)
        {
            _name.Foreground = ink.Secondary;
            _value.Foreground = ink.Primary;
            _bar.Fill = ink.Accent;
        }

        public void Set(double fraction)
        {
            fraction = Math.Clamp(fraction, 0, 1);
            _bar.Value = fraction;
            _value.Text = (fraction * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
