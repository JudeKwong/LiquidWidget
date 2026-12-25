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
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 系统监控：CPU / 内存 / 磁盘占用、网络速率与 60 秒折线，
/// 可选每核占用条与「占用最高的进程」。
/// </summary>
public sealed class SystemWidget : WidgetWindow
{
    private readonly SystemMonitor _monitor = new();
    private readonly ProcessMonitor _processes = new();
    private readonly TextBlock _uptime = new();
    private readonly MetricRow _cpu = new("处理器");
    private readonly MetricRow _memory = new("内存");
    private readonly MetricRow _disk = new("磁盘");
    private readonly MetricRow _gpu = new("显卡");
    private readonly GpuMonitor _gpuMonitor = new();
    private readonly ThermalMonitor _thermalMonitor = new();
    private readonly TextBlock _thermalText = new() { FontSize = 10.5, Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Collapsed };
    private readonly TextBlock _down = new();
    private readonly TextBlock _up = new();
    private readonly Sparkline _sparkline = new();
    private readonly Grid _cores = new() { Height = 24, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Grid _coreHost = new();
    private readonly StackPanel _processList = new();
    private readonly Border _processHost = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly Queue<double> _history = new();
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _processTimer;
    private readonly List<Border> _coreBars = new();
    private double _smoothedCpu;

    public SystemWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.System, settings, store, 340, 320)
    {
        var header = new Grid { Height = 16 };
        header.Children.Add(Ui.Label("系统状态", 11, Palette.Tertiary));
        _uptime.FontSize = 10.5;
        _uptime.HorizontalAlignment = HorizontalAlignment.Right;
        _uptime.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(_uptime);

        var metrics = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        metrics.Children.Add(_cpu);
        metrics.Children.Add(_memory);
        metrics.Children.Add(_disk);
        metrics.Children.Add(_gpu);
        metrics.Children.Add(_thermalText);

        _coreHost.Children.Add(new TextBlock
        {
            Text = "每核",
            FontSize = 9.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Tertiary,
            VerticalAlignment = VerticalAlignment.Top,
        });
        _coreHost.Children.Add(_cores);
        _coreHost.Visibility = Visibility.Collapsed;

        var netRow = new Grid { Height = 16, Margin = new Thickness(0, 6, 0, 0) };
        _down.FontSize = 11;
        _up.FontSize = 11;
        _up.HorizontalAlignment = HorizontalAlignment.Right;
        netRow.Children.Add(_down);
        netRow.Children.Add(_up);

        _sparkline.Height = 24;
        _sparkline.Margin = new Thickness(0, 2, 0, 0);

        _processHost.Visibility = Visibility.Collapsed;
        _processHost.Child = _processList;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(metrics, 1);
        Grid.SetRow(_coreHost, 2);
        Grid.SetRow(netRow, 3);
        Grid.SetRow(_sparkline, 4);
        Grid.SetRow(_processHost, 5);
        root.Children.Add(header);
        root.Children.Add(metrics);
        root.Children.Add(_coreHost);
        root.Children.Add(netRow);
        root.Children.Add(_sparkline);
        root.Children.Add(_processHost);

        SetContent(root);
        ApplyInk();
        ApplyOptions();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateSample();
        _timer.Start();

        _processTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _processTimer.Tick += (_, _) => UpdateProcesses();
        _processTimer.Start();

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { UpdateSample(); UpdateProcesses(); _timer.Start(); _processTimer.Start(); }
            else { _timer.Stop(); _processTimer.Stop(); }
        };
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
        _gpu.Bind(Palette);
        _thermalText.Foreground = Palette.Secondary;
    }

    private void ApplyOptions()
    {
        _coreHost.Visibility = Settings.SystemCores ? Visibility.Visible : Visibility.Collapsed;
        _processHost.Visibility = Settings.SystemProcesses ? Visibility.Visible : Visibility.Collapsed;
        _gpu.Visibility = Settings.SystemGpu ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateSample()
    {
        var sample = _monitor.Sample();
        _smoothedCpu = _smoothedCpu <= 0 ? sample.Cpu : _smoothedCpu * 0.6 + sample.Cpu * 0.4;

        _cpu.Set(_smoothedCpu);
        _memory.Set(sample.Memory);
        _disk.Set(sample.Disk);
        if (Settings.SystemGpu && _gpuMonitor.Sample() is { } gpu) _gpu.Set(gpu / 100.0);
        if (_thermalMonitor.Sample() is { } celsius)
        {
            _thermalText.Text = $"热区温度 {celsius:0.0}°C（ACPI 热区，不是每核传感器）";
            _thermalText.Visibility = Visibility.Visible;
        }
        else
        {
            _thermalText.Visibility = Visibility.Collapsed;
        }

        _down.Text = "↓ " + FormatRate(sample.NetDownBytesPerSecond);
        _up.Text = "↑ " + FormatRate(sample.NetUpBytesPerSecond);

        var span = TimeSpan.FromSeconds(sample.UptimeSeconds);
        _uptime.Text = span.Days > 0
            ? $"已运行 {span.Days} 天 {span.Hours:00}:{span.Minutes:00}"
            : $"已运行 {span.Hours:00}:{span.Minutes:00}";

        _history.Enqueue(sample.NetDownBytesPerSecond + sample.NetUpBytesPerSecond);
        while (_history.Count > 60) _history.Dequeue();
        _sparkline.Values = _history.ToArray();

        if (Settings.SystemCores) UpdateCores();
    }

    private void UpdateCores()
    {
        var usage = _monitor.CoreUsage();
        if (usage.Length == 0) return;

        if (_coreBars.Count != usage.Length)
        {
            _cores.Children.Clear();
            _coreBars.Clear();
            _cores.ColumnDefinitions.Clear();
            for (int i = 0; i < usage.Length; i++)
            {
                _cores.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var track = new Border
                {
                    Background = Palette.Track,
                    CornerRadius = new CornerRadius(2),
                    Margin = new Thickness(1, 0, 1, 0),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = 18,
                };
                var bar = new Border
                {
                    Background = Palette.Accent,
                    CornerRadius = new CornerRadius(2),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = 2,
                    Margin = new Thickness(1, 0, 1, 0),
                };
                var cell = new Grid { Height = 20, Margin = new Thickness(0, 2, 0, 0) };
                cell.Children.Add(track);
                cell.Children.Add(bar);
                Grid.SetColumn(cell, i);
                _cores.Children.Add(cell);
                _coreBars.Add(bar);
            }
        }

        for (int i = 0; i < usage.Length && i < _coreBars.Count; i++)
        {
            _coreBars[i].Height = Math.Max(2, 18 * usage[i]);
            _coreBars[i].Background = usage[i] > 0.85 ? Palette.Danger : Palette.Accent;
        }
    }

    private void UpdateProcesses()
    {
        if (!Settings.SystemProcesses) return;
        _processList.Children.Clear();
        var top = _processes.Sample(3);
        if (top.Count == 0)
        {
            _processList.Children.Add(Ui.Label("采样中…", 9.5, Palette.Tertiary));
            return;
        }

        foreach (var usage in top)
        {
            var row = new Grid { Height = 15 };
            var name = Ui.Label(usage.Name.Length > 16 ? usage.Name[..16] : usage.Name, 9.5, Palette.Secondary);
            var percent = Ui.Label(usage.CpuPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%", 9.5, Palette.Tertiary);
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(name);
            row.Children.Add(percent);
            _processList.Children.Add(row);
        }
    }

    private static string FormatRate(double bytesPerSecond)
    {
        if (bytesPerSecond < 1024) return $"{bytesPerSecond:0} B/s";
        if (bytesPerSecond < 1024 * 1024) return (bytesPerSecond / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
        return (bytesPerSecond / 1024 / 1024).ToString("0.00", CultureInfo.InvariantCulture) + " MB/s";
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        ApplyOptions();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("显示项", "卡片会随内容自动长高，尺寸档仍然生效。"));
        page.Children.Add(ui.Toggle("每核 CPU 占用", "每个逻辑核心一根细条，超过 85% 变红。",
            Settings.SystemCores, value =>
            {
                Settings.SystemCores = value;
                ApplyOptions();
            }));
        page.Children.Add(ui.Toggle("占用最高的进程", "每 2 秒采样一次，取 CPU 占用前三名。",
            Settings.SystemProcesses, value =>
            {
                Settings.SystemProcesses = value;
                ApplyOptions();
            }));
        page.Children.Add(ui.Toggle("GPU 总占用", "通过 PDH 英文计数器汇总所有 GPU 引擎利用率；读不到时这一行不显示。",
            Settings.SystemGpu, value =>
            {
                Settings.SystemGpu = value;
                ApplyOptions();
            }));
        page.Children.Add(ui.Note("温度与显卡占用需要额外的驱动/WMI 组件，本版本不引入第三方依赖，所以没有做。"));
    }

    public override void Shutdown()
    {
        _timer.Stop();
        _processTimer.Stop();
        _gpuMonitor.Dispose();
        _thermalMonitor.Dispose();
        base.Shutdown();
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
