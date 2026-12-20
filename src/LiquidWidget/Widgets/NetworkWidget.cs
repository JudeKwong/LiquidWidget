using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>网络延迟：对固定主机发 ICMP，画一条 60 点曲线，同时统计超时次数。</summary>
public sealed class NetworkWidget : WidgetWindow
{
    private readonly NetworkProbe _probe = new();
    private readonly ShadowText _latency = new() { TextSize = 40, Weight = FontWeights.Light };
    private readonly TextBlock _quality = new();
    private readonly TextBlock _host = new();
    private readonly TextBlock _loss = new();
    private readonly Sparkline _spark = new() { Height = 28 };
    private readonly Queue<double> _history = new();
    private readonly DispatcherTimer _timer;
    private int _sent;
    private int _lost;

    public NetworkWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Network, settings, store, 340, 196)
    {
        Glass.IdleIntervalMs = 200;

        _host.FontSize = 10;
        _host.HorizontalAlignment = HorizontalAlignment.Right;
        _host.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("网络延迟", 11, Palette.Tertiary));
        header.Children.Add(_host);

        _latency.VerticalAlignment = VerticalAlignment.Bottom;
        _quality.FontSize = 10.5;
        _quality.HorizontalAlignment = HorizontalAlignment.Right;
        _quality.VerticalAlignment = VerticalAlignment.Bottom;
        _quality.Margin = new Thickness(0, 0, 0, 8);

        var top = new Grid { Height = 54, Margin = new Thickness(0, 2, 0, 0) };
        top.Children.Add(_latency);
        top.Children.Add(_quality);

        _loss.FontSize = 9.5;
        _loss.HorizontalAlignment = HorizontalAlignment.Right;
        _loss.Margin = new Thickness(0, 2, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(top, 1);
        Grid.SetRow(_spark, 2);
        Grid.SetRow(_loss, 3);
        root.Children.Add(header);
        root.Children.Add(top);
        root.Children.Add(_spark);
        root.Children.Add(_loss);

        SetContent(root);
        ApplyInk();
        _ = ProbeAsync();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Clamp(Settings.ProbeSeconds, 5, 300)) };
        _timer.Tick += (_, _) => _ = ProbeAsync();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { _ = ProbeAsync(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk()
    {
        _latency.Foreground = Palette.Primary;
        _latency.Shadow = Palette.Shadow;
        _quality.Foreground = Palette.Secondary;
        _host.Foreground = Palette.Tertiary;
        _loss.Foreground = Palette.Tertiary;
        _spark.Stroke = Palette.Accent;
    }

    private async System.Threading.Tasks.Task ProbeAsync()
    {
        _host.Text = Settings.ProbeHost;
        int latency = await _probe.PingAsync(Settings.ProbeHost);
        _sent++;
        if (latency < 0) _lost++;

        _latency.Text = latency < 0 ? "—" : latency + " ms";
        _quality.Text = NetworkProbe.Describe(latency);

        _history.Enqueue(latency < 0 ? 0 : latency);
        while (_history.Count > 60) _history.Dequeue();
        _spark.Values = _history.ToArray();

        _loss.Text = _sent == 0 ? "" : $"超时 {_lost}/{_sent}";
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("探测", "默认探测阿里公共 DNS，不扫端口、不发载荷。"));
        page.Children.Add(ui.Text("目标主机", Settings.ProbeHost, value =>
        {
            Settings.ProbeHost = value.Length == 0 ? "223.5.5.5" : value;
            _sent = 0;
            _lost = 0;
            _history.Clear();
            _ = ProbeAsync();
        }, "223.5.5.5 或 www.baidu.com"));
        page.Children.Add(ui.Number("探测间隔", 5, 120, Settings.ProbeSeconds, "秒", value =>
        {
            Settings.ProbeSeconds = value;
            _timer.Interval = TimeSpan.FromSeconds(value);
        }));
    }

    public override void Shutdown()
    {
        _timer.Stop();
        base.Shutdown();
    }
}