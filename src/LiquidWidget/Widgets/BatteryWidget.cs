using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>电池卡片：电量、是否接电、充电状态与剩余时间。台式机没有电池时显示「无电池」。</summary>
public sealed class BatteryWidget : WidgetWindow
{
    private readonly ShadowText _percent = new() { TextSize = 44, Weight = FontWeights.Light };
    private readonly TextBlock _state = new();
    private readonly TextBlock _remaining = new();
    private readonly GlassProgress _bar = new() { Height = 6 };
    private readonly DispatcherTimer _timer;

    public BatteryWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Battery, settings, store, 340, 158)
    {
        _percent.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("电池", 11, Palette.Tertiary));
        _state.FontSize = 10;
        _state.HorizontalAlignment = HorizontalAlignment.Right;
        _state.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(_state);

        _remaining.FontSize = 10.5;
        _remaining.Margin = new Thickness(2, 0, 0, 0);

        _bar.Margin = new Thickness(0, 4, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(_percent, 1);
        Grid.SetRow(_bar, 2);
        Grid.SetRow(_remaining, 3);
        root.Children.Add(header);
        root.Children.Add(_percent);
        root.Children.Add(_bar);
        root.Children.Add(_remaining);

        SetContent(root);
        ApplyInk();
        Update();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) => Update();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Update(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk()
    {
        _percent.Foreground = Palette.Primary;
        _percent.Shadow = Palette.Shadow;
        _state.Foreground = Palette.Tertiary;
        _remaining.Foreground = Palette.Secondary;
        _bar.Fill = Palette.Accent;
    }

    private void Update()
    {
        var sample = BatteryService.Read();
        if (!sample.HasBattery)
        {
            _percent.Text = "交流电";
            _state.Text = sample.AcOnline ? "已接通电源" : "未接通电源";
            _remaining.Text = "这台设备没有可读的电池信息。";
            _bar.Value = 0;
            return;
        }

        _percent.Text = sample.Percent + "%";
        _state.Text = sample.Charging ? "充电中" : sample.AcOnline ? "已接通电源" : "使用电池";
        _remaining.Text = Settings.BatteryTime ? sample.RemainingText() : "";
        _bar.Value = sample.Percent / 100.0;
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("显示", "电量数字始终显示，这里控制附加信息。"));
        page.Children.Add(ui.Toggle("显示剩余可用时间", "使用电池时估算还能用多久，接电时显示充电状态。",
            Settings.BatteryTime, value =>
            {
                Settings.BatteryTime = value;
                Update();
            }));
    }
}