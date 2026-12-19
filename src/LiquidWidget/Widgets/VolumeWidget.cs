using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;

namespace LiquidWidget.Widgets;

/// <summary>音量卡片：系统主音量与静音。拖动时写入 CoreAudio，外部改动会在 1 秒内同步回来。</summary>
public sealed class VolumeWidget : WidgetWindow
{
    private readonly VolumeService _service = new();
    private readonly ShadowText _percent = new() { TextSize = 44, Weight = FontWeights.Light };
    private readonly GlassSlider _slider = new() { Minimum = 0, Maximum = 1, SmallChange = 0.01, LargeChange = 0.1 };
    private readonly GlassButton _mute = new() { Icon = IconKind.Volume, Width = 34, Height = 34, Pad = 7, Variant = GlassButtonVariant.Ghost };
    private readonly TextBlock _device = new();
    private readonly DispatcherTimer _poll;
    private bool _syncing;
    private bool _available;

    public VolumeWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Volume, settings, store, 340, 178)
    {
        Glass.IdleIntervalMs = 250;
        _available = _service.TryInitialize();

        _percent.VerticalAlignment = VerticalAlignment.Bottom;
        _mute.VerticalAlignment = VerticalAlignment.Bottom;
        _mute.HorizontalAlignment = HorizontalAlignment.Right;
        _mute.Click += (_, _) => ToggleMute();
        System.Windows.Automation.AutomationProperties.SetName(_mute, "静音");

        _device.FontSize = 10;
        _device.HorizontalAlignment = HorizontalAlignment.Right;
        _device.VerticalAlignment = VerticalAlignment.Center;
        _device.Text = _available ? "系统主音量" : "无法读取音频设备";

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("音量", 11, Palette.Tertiary));
        header.Children.Add(_device);

        var top = new Grid { Height = 62, Margin = new Thickness(0, 2, 0, 0) };
        top.Children.Add(_percent);
        top.Children.Add(_mute);

        _slider.Height = 30;
        _slider.Margin = new Thickness(0, 4, 0, 0);
        _slider.ValueChanged += (_, e) =>
        {
            if (_syncing) return;
            _service.SetVolume(e.NewValue);
            UpdatePercent();
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(top, 1);
        Grid.SetRow(_slider, 2);
        root.Children.Add(header);
        root.Children.Add(top);
        root.Children.Add(_slider);

        SetContent(root);
        ApplyInk();
        SyncFromSystem();

        _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _poll.Tick += (_, _) => SyncFromSystem();
        _poll.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { SyncFromSystem(); _poll.Start(); } else _poll.Stop(); };
    }

    private void ApplyInk()
    {
        _device.Foreground = Palette.Tertiary;
        _percent.Foreground = Palette.Primary;
        _percent.Shadow = Palette.Shadow;
    }

    private void ToggleMute()
    {
        if (!_available) return;
        bool muted = _service.GetMute();
        _service.SetMute(!muted);
        SyncFromSystem();
    }

    private void SyncFromSystem()
    {
        if (!_available) return;
        double volume = _service.GetVolume();
        bool muted = _service.GetMute();

        _syncing = true;
        _slider.Value = volume;
        _syncing = false;

        _mute.Icon = muted ? IconKind.VolumeMute : IconKind.Volume;
        _percent.Text = muted ? "静音" : $"{(int)Math.Round(volume * 100)}%";
        _device.Text = muted ? "已静音" : "系统主音量";
        ApplyInk();
    }

    private void UpdatePercent()
    {
        double volume = _service.GetVolume();
        _percent.Text = $"{(int)Math.Round(volume * 100)}%";
    }

    protected override void OnSettingsApplied() => ApplyInk();

    public override void Shutdown()
    {
        _poll.Stop();
        base.Shutdown();
    }
}
